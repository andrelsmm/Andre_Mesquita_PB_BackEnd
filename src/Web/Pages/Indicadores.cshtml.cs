using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Analise;

namespace Web.Pages;

/// <summary>UC12: Apurar indicadores de eficiência (RF14, RF15, RN08).</summary>
[IgnoreAntiforgeryToken] // o botão Apurar reaproveita o formulário GET dos filtros
public sealed class IndicadoresModel(IContextoDados ctx, IServicoIndicadores indicadores, IRelogio relogio) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public int? MaquinaId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Inicio { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Fim { get; set; }
    [BindProperty(SupportsGet = true)] public int? TurnoId { get; set; }
    [BindProperty(SupportsGet = true)] public int? OrdemId { get; set; }

    public IReadOnlyList<ApuracaoIndicador> Historico { get; private set; } = [];
    public IReadOnlyList<ApuracaoIndicador> Recentes { get; private set; } = [];

    public void OnGet()
    {
        Inicio ??= relogio.Agora.Date.AddDays(-14);
        Fim ??= relogio.Agora;
        if (MaquinaId is int m) Historico = indicadores.Historico(m, Inicio.Value, Fim.Value, TurnoId, OrdemId);
        Recentes = Ctx.Apuracoes.OrderByDescending(a => a.Id).Take(15).ToList();
    }

    private object Rota => new { MaquinaId, Inicio = Inicio?.ToString("s"), Fim = Fim?.ToString("s"), TurnoId, OrdemId };

    public IActionResult OnPostApurar() => Executar(() =>
    {
        var a = indicadores.Apurar(MaquinaId ?? 0, Inicio!.Value, Fim!.Value, TurnoId, OrdemId);
        return $"Apuração {a.Id} (versão {a.VersaoDados}): OEE {Fmt.Pct(a.EficienciaGlobal)}" + (a.Ressalva is null ? "." : $" - {a.Ressalva}");
    }, Rota);

    public IActionResult OnPostRecalcular(long id) =>
        Executar(() => $"Recalculada: nova versão {indicadores.Recalcular(id).VersaoDados}; a anterior foi preservada (RN08).", Rota);
}
