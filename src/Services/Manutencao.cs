using Interfaces;
using Models.Analise;
using Models.Enumeracoes;
using Models.Manutencao;

namespace Services;

/// <summary>UC06 (abertura manual) e UC07: chamados e intervenções de manutenção.</summary>
public sealed class ServicoManutencao : ServicoBase, IServicoManutencao
{
    public ServicoManutencao(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public ChamadoManutencao AbrirChamado(int maquinaId, long? periodoParadaId, string sintoma, int criticidade, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao);
        var maquina = Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        Validar(!string.IsNullOrWhiteSpace(sintoma), "Descreva o sintoma.");
        Validar(criticidade is >= 1 and <= 5, "A criticidade vai de 1 a 5.");
        if (periodoParadaId is long pid) Validar(PeriodoVigente(pid).MaquinaId == maquinaId, "A parada é de outra máquina.");
        // A1: chamado já aberto para o equipamento é reaproveitado
        var aberto = Ctx.Chamados.FirstOrDefault(c => c.MaquinaId == maquinaId && c.EmAberto);
        if (aberto is not null) return aberto;

        var c = new ChamadoManutencao
        {
            MaquinaId = maquinaId, PeriodoParadaId = periodoParadaId, Abertura = Agora, Sintoma = sintoma.Trim(),
            Criticidade = criticidade, Situacao = SituacaoChamado.Aberto
        };
        Ctx.Chamados.Adicionar(c);
        c.Numero = $"CH-{c.Id:00000}";
        Ctx.Chamados.Salvar(c);
        Ctx.Notificacoes.Adicionar(new Notificacao
        {
            ChamadoManutencaoId = c.Id, PeriodoParadaId = periodoParadaId, CriadaEm = Agora, Destinatario = "manutencao",
            Assunto = $"Chamado {c.Numero} - {maquina.Codigo}", Mensagem = $"Criticidade {criticidade}: {c.Sintoma}"
        });
        return c;
    }

    public Intervencao RegistrarAtendimento(int chamadoId, int usuarioId, string diagnostico, string acao, string? pecas)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Manutencao);
        var c = Exigir(Ctx.Chamados, chamadoId, "Chamado");
        var agora = Agora;
        var inicio = c.Situacao == SituacaoChamado.Aberto ? agora : Ctx.Intervencoes
            .Where(i => i.ChamadoManutencaoId == chamadoId).Select(i => i.Fim ?? i.Inicio).DefaultIfEmpty(agora).Max();
        // a intervenção é validada antes de o chamado mudar de situação: recusa não deixa estado pela metade
        var i = Intervencao.Registrar(c, usuarioId, diagnostico, acao, pecas, inicio, agora);
        if (c.Situacao == SituacaoChamado.Aberto) c.IniciarAtendimento(agora);
        Ctx.Intervencoes.Adicionar(i);
        Ctx.Chamados.Salvar(c);
        return i;
    }

    public ChamadoManutencao Encerrar(int chamadoId, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Manutencao, PerfilUsuario.LiderProducao);
        var c = Exigir(Ctx.Chamados, chamadoId, "Chamado");
        Validar(Ctx.Intervencoes.Any(i => i.ChamadoManutencaoId == chamadoId),
            "Registre ao menos uma intervenção antes de encerrar o chamado (UC07).");
        c.Encerrar(Agora);
        Ctx.Chamados.Salvar(c);
        return c;
    }

    public IReadOnlyList<ChamadoManutencao> Chamados(bool somenteAbertos = false) =>
        Ctx.Chamados.Where(c => !somenteAbertos || c.EmAberto).OrderByDescending(c => c.Abertura).ToList();

    public IReadOnlyList<Intervencao> Intervencoes(int chamadoId) =>
        Ctx.Intervencoes.Where(i => i.ChamadoManutencaoId == chamadoId).OrderBy(i => i.Inicio).ToList();

    /// <summary>Retorno do Serviço de Notificação: entregue, ou falha registrada para nova tentativa (UC06 E1).</summary>
    public Notificacao EntregarNotificacao(long notificacaoId, bool sucesso)
    {
        var n = Exigir(Ctx.Notificacoes, notificacaoId, "Notificação");
        if (sucesso) n.MarcarEntregue(Agora); else n.RegistrarFalha();
        Ctx.Notificacoes.Salvar(n);
        return n;
    }
}
