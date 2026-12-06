using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Enumeracoes;
using Models.Resultados;

namespace Web.Pages;

/// <summary>UC13: Analisar perdas por causa (RF17, RF19); UC14: Comparar desempenho (RF20). Nada é agrupado por operador (RN10).</summary>
public sealed class AnaliseModel(IContextoDados ctx, IServicoAnalise analise, IRelogio relogio) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public DateTime? Inicio { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? Fim { get; set; }
    [BindProperty(SupportsGet = true)] public int? LinhaId { get; set; }
    [BindProperty(SupportsGet = true)] public CriterioComparacao Criterio { get; set; } = CriterioComparacao.Maquina;

    public IReadOnlyList<PerdaPorCausa> Ranking { get; private set; } = [];
    public Comparativo? Comparativo { get; private set; }
    public IReadOnlyList<DivergenciaPorCausa> Divergencias { get; private set; } = [];
    public string? Erro { get; private set; }

    public void OnGet()
    {
        Inicio ??= relogio.Agora.Date.AddDays(-14);
        Fim ??= relogio.Agora;
        Ranking = analise.RankingDeCausas(LinhaId, Inicio.Value, Fim.Value);
        Divergencias = analise.DivergenciasPorCausa();
        try { Comparativo = analise.Comparar(Criterio, Inicio.Value, Fim.Value); }
        catch (Models.RegraDeNegocioException e) { Erro = e.Message; }
    }
}
