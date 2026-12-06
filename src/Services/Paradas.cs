using Interfaces;
using Models;
using Models.Analise;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Manutencao;
using Models.Operacao;

namespace Services;

/// <summary>UC03 a UC06: paradas, apontamentos, chamado automático e notificação de parada prolongada.</summary>
public sealed class ServicoParadas : ServicoBase, IServicoParadas
{
    public ServicoParadas(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public IReadOnlyList<PeriodoParada> ParadasPendentes(int? maquinaId = null)
    {
        var apontamento = ApontamentosVigentes();
        return Ctx.Periodos.OfType<PeriodoParada>()
            .Where(p => p.Vigente && !p.Planejada && !p.ForaDeTurno && (maquinaId is null || p.MaquinaId == maquinaId))
            .Where(p => apontamento(p.Id) is null)
            .OrderBy(p => p.Inicio).ToList();
    }

    public Apontamento? ApontamentoVigente(long periodoParadaId) => ApontamentosVigentes()(periodoParadaId);

    public IReadOnlyList<Apontamento> HistoricoDoApontamento(long periodoParadaId)
    {
        var ids = Cadeias()(periodoParadaId);
        return Ctx.Apontamentos.Where(a => ids.Contains(a.PeriodoParadaId)).OrderBy(a => a.Versao).ThenBy(a => a.Id).ToList();
    }

    private PeriodoParada ObterParada(long id) =>
        PeriodoVigente(id) as PeriodoParada ?? throw new Models.RegraDeNegocioException($"O período {id} não é uma parada.");

    /// <summary>UC04: o operador (ou o líder) classifica a parada; microparadas agrupadas são classificadas em conjunto (A1).</summary>
    public Apontamento Classificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Operador, PerfilUsuario.LiderProducao);
        var parada = ObterParada(periodoParadaId);
        Validar(!parada.Planejada && !parada.ForaDeTurno, "Parada planejada não exige classificação.");
        var vigente = ApontamentosVigentes();
        Validar(vigente(parada.Id) is null, "A parada já está classificada: use a reclassificação (UC05), que preserva o registro anterior.");
        var causa = Exigir(Ctx.Causas, causaId, "Causa de parada");

        var apontamento = Apontamento.Classificar(parada.Id, causa, usuarioId, Agora, observacao);
        Ctx.Apontamentos.Adicionar(apontamento);

        if (parada is { Microparada: true, AgrupadorMicroparada: long grupo })
        {
            var irmas = Ctx.Periodos.OfType<PeriodoParada>()
                .Where(p => p.Vigente && p.Id != parada.Id && p.MaquinaId == parada.MaquinaId && p.AgrupadorMicroparada == grupo);
            foreach (var p in irmas.Where(p => vigente(p.Id) is null))
                Ctx.Apontamentos.Adicionar(Apontamento.Classificar(p.Id, causa, usuarioId, Agora, observacao));
        }
        AbrirChamadoSeNecessario(parada, causa);
        return apontamento;
    }

    /// <summary>UC05: só o líder reclassifica; a versão anterior fica, não vigente (RN03).</summary>
    public Apontamento Reclassificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao);
        var parada = ObterParada(periodoParadaId);
        var atual = ApontamentoVigente(parada.Id)
                    ?? throw new Models.RegraDeNegocioException("A parada ainda não foi classificada (use a classificação, UC04).");
        var causa = Exigir(Ctx.Causas, causaId, "Causa de parada");
        var novo = atual.Reclassificar(causa, usuarioId, Agora, observacao);
        Ctx.Apontamentos.Salvar(atual);
        Ctx.Apontamentos.Adicionar(novo);
        AbrirChamadoSeNecessario(parada, causa);
        return novo;
    }

    /// <summary>UC06 A2: causa de falha de equipamento com abertura automática abre chamado; A1: reaproveita o aberto.</summary>
    public ChamadoManutencao? AbrirChamadoSeNecessario(PeriodoParada parada, CausaParada causa)
    {
        if (causa.Categoria != CategoriaCausa.FalhaEquipamento || !causa.AbreChamadoAutomatico) return null;
        var aberto = Ctx.Chamados.FirstOrDefault(c => c.MaquinaId == parada.MaquinaId && c.EmAberto);
        if (aberto is not null) return aberto;

        var chamado = new ChamadoManutencao
        {
            MaquinaId = parada.MaquinaId, PeriodoParadaId = parada.Id, Abertura = Agora, Sintoma = causa.Descricao,
            Criticidade = 3, Situacao = SituacaoChamado.Aberto, AberturaAutomatica = true
        };
        Ctx.Chamados.Adicionar(chamado);
        chamado.Numero = $"CH-{chamado.Id:00000}";
        Ctx.Chamados.Salvar(chamado);
        var maquina = Ctx.Maquinas.Obter(parada.MaquinaId);
        Ctx.Notificacoes.Adicionar(new Notificacao
        {
            ChamadoManutencaoId = chamado.Id, PeriodoParadaId = parada.Id, CriadaEm = Agora, Destinatario = "manutencao",
            Assunto = $"Chamado {chamado.Numero} aberto automaticamente",
            Mensagem = $"Máquina {maquina?.Codigo}: {causa.Descricao} (parada desde {parada.Inicio:dd/MM HH:mm})."
        });
        return chamado;
    }

    /// <summary>UC03: paradas abertas, vigentes e não planejadas acima do limite da linha geram uma notificação única.</summary>
    public IReadOnlyList<Notificacao> NotificarParadasProlongadas()
    {
        var geradas = new List<Notificacao>();
        var agora = Agora;
        var abertas = Ctx.Periodos.OfType<PeriodoParada>()
            .Where(p => p.Vigente && p.EstaAberto && !p.Planejada && !p.ForaDeTurno && !p.Notificada).ToList();
        foreach (var p in abertas)
        {
            var maquina = Ctx.Maquinas.Obter(p.MaquinaId);
            var linha = maquina is null ? null : Ctx.Linhas.Obter(maquina.LinhaId);
            if (linha is null || !linha.EhParadaProlongada(agora - p.Inicio)) continue;
            p.Notificada = true;
            Ctx.Periodos.Salvar(p);
            var n = new Notificacao
            {
                PeriodoParadaId = p.Id, CriadaEm = agora, Destinatario = $"lideres-linha-{linha.Codigo}",
                Assunto = $"Parada prolongada em {maquina!.Codigo}",
                Mensagem = $"{maquina.Nome} parada desde {p.Inicio:dd/MM HH:mm} ({Minutos(agora - p.Inicio)}); limite da linha: {linha.LimiteParadaProlongadaMinutos} min."
            };
            Ctx.Notificacoes.Adicionar(n);
            geradas.Add(n);
        }
        return geradas;
    }
}
