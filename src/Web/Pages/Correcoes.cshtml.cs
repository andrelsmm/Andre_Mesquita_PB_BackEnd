using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Enumeracoes;
using Models.Operacao;

namespace Web.Pages;

/// <summary>UC09: Corrigir atribuição retroativa (RF12, RF18, RN03, RN09).</summary>
public sealed class CorrecoesModel(IContextoDados ctx, IServicoCorrecoes correcoes, IRelogio relogio) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public int? MaquinaId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Inicio { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Fim { get; set; }

    public IReadOnlyList<PeriodoMaquina> Periodos { get; private set; } = [];
    public IReadOnlyList<CorrecaoRetroativa> Pendentes { get; private set; } = [];
    public IReadOnlyList<CorrecaoRetroativa> Aplicadas { get; private set; } = [];
    public DateTime Agora => relogio.Agora;

    public void OnGet()
    {
        Inicio ??= Agora.Date.AddDays(-14);
        Fim ??= Agora;
        if (MaquinaId is int m) Periodos = correcoes.PeriodosDoIntervalo(m, Inicio.Value, Fim.Value);
        Pendentes = correcoes.AguardandoLiberacao();
        Aplicadas = Ctx.Correcoes.Where(c => c.Aplicada).OrderByDescending(c => c.Instante).Take(15).ToList();
    }

    private object Rota => new { MaquinaId, Inicio = Inicio?.ToString("s"), Fim = Fim?.ToString("s") };

    private static string Resultado(CorrecaoRetroativa c) => c.Aplicada
        ? $"Correção {c.Id} aplicada: nova versão do período ({c.PeriodoResultanteId}) e indicadores afetados reapurados."
        : $"Correção {c.Id} registrada em período encerrado: aguarda liberação do PCP (RN09).";

    public IActionResult OnPostOrdem(long periodoId, int? ordemId, string justificativa) =>
        Executar(() => Resultado(correcoes.CorrigirOrdemDoPeriodo(periodoId, ordemId, UsuarioId, justificativa)), Rota);

    public IActionResult OnPostTurno(long periodoId, int? turnoId, string justificativa) =>
        Executar(() => Resultado(correcoes.CorrigirTurnoDoPeriodo(periodoId, turnoId, UsuarioId, justificativa)), Rota);

    public IActionResult OnPostLancar(int maquina, DateTime de, DateTime ate, EstadoMaquina estado, string justificativa) =>
        Executar(() => Resultado(correcoes.LancarManual(maquina, de, ate, estado, UsuarioId, justificativa)), Rota);

    public IActionResult OnPostLiberar(long id) =>
        Executar(() => Resultado(correcoes.LiberarPeriodoEncerrado(id, UsuarioId)), Rota);
}
