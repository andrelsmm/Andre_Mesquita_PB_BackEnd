using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models;
using Models.Enumeracoes;

namespace Web.Pages;

/// <summary>UC17: Emitir relatórios exportáveis em CSV (RF22).</summary>
public sealed class RelatoriosModel(IContextoDados ctx, IServicoRelatorios relatorios, IRelogio relogio) : PaginaBase(ctx)
{
    public DateTime Inicio => relogio.Agora.Date.AddDays(-30);
    public DateTime Fim => relogio.Agora;

    public void OnGet() { }

    public IActionResult OnGetExportar(TipoRelatorio tipo, DateTime inicio, DateTime fim)
    {
        try { return File(relatorios.Exportar(tipo, inicio, fim), "text/csv", $"relatorio-{tipo.ToString().ToLowerInvariant()}-{inicio:yyyyMMdd}-{fim:yyyyMMdd}.csv"); }
        catch (RegraDeNegocioException e) { TempData["erro"] = e.Message; return RedirectToPage(); }
    }
}
