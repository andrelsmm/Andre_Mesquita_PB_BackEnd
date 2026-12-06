using System.Globalization;
using Interfaces;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;
using Models.Operacao;

namespace Services;

/// <summary>UC09: Corrigir atribuição retroativa (RF12, RF18, RN03, RN09).</summary>
public sealed class ServicoCorrecoes : ServicoBase, IServicoCorrecoes
{
    private readonly IServicoIndicadores _indicadores;

    public ServicoCorrecoes(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes, IServicoIndicadores indicadores)
        : base(ctx, relogio, opcoes) => _indicadores = indicadores;

    public IReadOnlyList<PeriodoMaquina> PeriodosDoIntervalo(int maquinaId, DateTime inicio, DateTime fim) =>
        Ctx.Periodos.Where(p => p.MaquinaId == maquinaId && p.Vigente && p.Inicio < fim && (p.Fim ?? DateTime.MaxValue) > inicio)
            .OrderBy(p => p.Inicio).ToList();

    public CorrecaoRetroativa CorrigirOrdemDoPeriodo(long periodoId, int? ordemId, int usuarioId, string justificativa)
    {
        var u = ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var p = PeriodoVigente(periodoId);
        if (ordemId is int oid)
        {
            var o = Exigir(Ctx.Ordens, oid, "Ordem de produção");
            var m = Exigir(Ctx.Maquinas, p.MaquinaId, "Máquina");
            Validar(o.LinhaId == m.LinhaId, $"A ordem {o.Numero} é de outra linha (UC09 E1).");
            Validar(o.Situacao != SituacaoOrdem.Cancelada, $"A ordem {o.Numero} está cancelada.");
        }
        Validar(p.OrdemProducaoId != ordemId, "O período já está atribuído a essa ordem.");
        var c = CorrecaoRetroativa.Registrar(p, "ordem", Texto(p.OrdemProducaoId), Texto(ordemId), usuarioId, justificativa, Agora);
        return Processar(c, p, u);
    }

    public CorrecaoRetroativa CorrigirTurnoDoPeriodo(long periodoId, int? turnoId, int usuarioId, string justificativa)
    {
        var u = ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var p = PeriodoVigente(periodoId);
        if (turnoId is int tid) Exigir(Ctx.Turnos, tid, "Turno");
        Validar(p.TurnoId != turnoId, "O período já está atribuído a esse turno.");
        var c = CorrecaoRetroativa.Registrar(p, "turno", Texto(p.TurnoId), Texto(turnoId), usuarioId, justificativa, Agora);
        return Processar(c, p, u);
    }

    /// <summary>UC09 A3: lançamento manual de intervalo sem coleta, sem lacuna nem sobreposição (RN01, E1).</summary>
    public CorrecaoRetroativa LancarManual(int maquinaId, DateTime inicio, DateTime fim, EstadoMaquina estado, int usuarioId, string justificativa)
    {
        var u = ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        Validar(fim > inicio, "O fim deve ser posterior ao início.");
        Validar(fim <= Agora, "Não é possível lançar intervalo futuro.");
        var conflito = PeriodosDoIntervalo(maquinaId, inicio, fim).FirstOrDefault();
        Validar(conflito is null, $"Sobreposição com o período {conflito?.Id} ({conflito?.Estado} desde {conflito?.Inicio:dd/MM HH:mm}): lançamento recusado (UC09 E1).");
        Validar(!string.IsNullOrWhiteSpace(justificativa), "A justificativa é obrigatória (UC09).");
        var c = new CorrecaoRetroativa
        {
            PeriodoMaquinaId = 0, UsuarioId = usuarioId, Instante = Agora, Justificativa = justificativa.Trim(),
            CampoAlterado = "lancamento", ValorAnterior = "sem coleta",
            ValorNovo = $"{maquinaId};{estado};{inicio:yyyy-MM-dd HH:mm:ss};{fim:yyyy-MM-dd HH:mm:ss}"
        };
        var encerrado = fim < Agora.Date.AddDays(-Opcoes.DiasParaFechamento);
        if (encerrado && u.Perfil != PerfilUsuario.Pcp) { Ctx.Correcoes.Adicionar(c); return c; }
        if (encerrado) c.LiberarPorPcp(u.Id);
        Ctx.Correcoes.Adicionar(c);
        Aplicar(c);
        return c;
    }

    /// <summary>RN09: o PCP libera a correção pendente em período encerrado, e ela é aplicada.</summary>
    public CorrecaoRetroativa LiberarPeriodoEncerrado(long correcaoId, int usuarioPcpId)
    {
        ExigirPerfil(usuarioPcpId, PerfilUsuario.Pcp);
        var c = Exigir(Ctx.Correcoes, correcaoId, "Correção");
        c.LiberarPorPcp(usuarioPcpId);
        Ctx.Correcoes.Salvar(c);
        Aplicar(c);
        return c;
    }

    public IReadOnlyList<CorrecaoRetroativa> AguardandoLiberacao() =>
        Ctx.Correcoes.Where(c => !c.Aplicada).OrderBy(c => c.Instante).ToList();

    private bool EmFechamentoEncerrado(PeriodoMaquina p) =>
        p.Fim is DateTime f && f < Agora.Date.AddDays(-Opcoes.DiasParaFechamento);

    private CorrecaoRetroativa Processar(CorrecaoRetroativa c, PeriodoMaquina p, Usuario u)
    {
        if (EmFechamentoEncerrado(p))
        {
            if (u.Perfil != PerfilUsuario.Pcp)
            {
                Ctx.Correcoes.Adicionar(c); // A1: fica pendente de liberação do PCP
                return c;
            }
            c.LiberarPorPcp(u.Id);
        }
        Ctx.Correcoes.Adicionar(c);
        Aplicar(c);
        return c;
    }

    /// <summary>Grava a correção como nova versão do período (RN03) e reapura os indicadores afetados (RF18, RN08).</summary>
    private void Aplicar(CorrecaoRetroativa c)
    {
        PeriodoMaquina resultante;
        if (c.CampoAlterado == "lancamento")
        {
            var partes = c.ValorNovo.Split(';');
            var estado = Enum.Parse<EstadoMaquina>(partes[1]);
            resultante = estado switch
            {
                EstadoMaquina.Produzindo => new PeriodoProducao(),
                EstadoMaquina.Preparacao => new PeriodoPreparacao(),
                EstadoMaquina.ParadaPlanejada => new PeriodoParada { Planejada = true },
                EstadoMaquina.ForaDeTurno => new PeriodoParada { Planejada = true, ForaDeTurno = true },
                _ => new PeriodoParada()
            };
            resultante.MaquinaId = int.Parse(partes[0]);
            resultante.Inicio = DateTime.Parse(partes[2], CultureInfo.InvariantCulture);
            resultante.Fim = DateTime.Parse(partes[3], CultureInfo.InvariantCulture);
            resultante.Origem = OrigemRegistro.Manual;
            var linhaId = Ctx.Maquinas.Obter(resultante.MaquinaId)!.LinhaId;
            resultante.TurnoId = Ctx.Turnos.Where(t => t.LinhaId == linhaId).FirstOrDefault(t => t.Atende(resultante.Inicio))?.Id;
            Ctx.Periodos.Adicionar(resultante);
            c.PeriodoMaquinaId = resultante.Id;
        }
        else
        {
            var p = PeriodoVigente(c.PeriodoMaquinaId);
            resultante = p.NovaVersao();
            int? valor = int.TryParse(c.ValorNovo, out var v) ? v : null;
            if (c.CampoAlterado == "ordem") resultante.OrdemProducaoId = valor; else resultante.TurnoId = valor;
            Ctx.Periodos.Adicionar(resultante);
            p.SubstituirPor(resultante);
            Ctx.Periodos.Salvar(p);
        }
        c.Aplicada = true;
        c.PeriodoResultanteId = resultante.Id;
        Ctx.Correcoes.Salvar(c);
        Ctx.ReconstituirRelacoes();
        _indicadores.ReapurarAfetadas(resultante.MaquinaId, resultante.Inicio, resultante.Fim ?? Agora);
    }

    private static string Texto(int? v) => v?.ToString(CultureInfo.InvariantCulture) ?? "";
}
