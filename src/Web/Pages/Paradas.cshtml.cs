using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Cadastro;
using Models.Operacao;

namespace Web.Pages;

/// <summary>UC04 Classificar parada, UC05 Reclassificar (líder), UC03 Notificar parada prolongada.</summary>
public sealed class ParadasModel(IContextoDados ctx, IServicoParadas paradas) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public int? MaquinaId { get; set; }
    [BindProperty(SupportsGet = true)] public long? Historico { get; set; }

    public IReadOnlyList<PeriodoParada> Pendentes { get; private set; } = [];
    public IReadOnlyList<PeriodoParada> Recentes { get; private set; } = [];
    public IReadOnlyList<CausaParada> Causas { get; private set; } = [];
    public IReadOnlyList<Apontamento> HistoricoApontamento { get; private set; } = [];

    public Apontamento? Vigente(long id) => paradas.ApontamentoVigente(id);
    public string Causa(int id) => Ctx.Causas.Obter(id) is { } c ? $"{c.Codigo} - {c.Descricao}" : $"#{id}";

    public void OnGet()
    {
        Causas = Ctx.Causas.Where(c => c.Ativa).OrderBy(c => c.Codigo).ToList();
        Pendentes = paradas.ParadasPendentes(MaquinaId);
        Recentes = Ctx.Periodos.OfType<PeriodoParada>()
            .Where(p => p.Vigente && !p.Planejada && !p.ForaDeTurno && (MaquinaId == null || p.MaquinaId == MaquinaId))
            .Where(p => paradas.ApontamentoVigente(p.Id) is not null)
            .OrderByDescending(p => p.Inicio).Take(30).ToList();
        if (Historico is long h) HistoricoApontamento = paradas.HistoricoDoApontamento(h);
    }

    public IActionResult OnPostClassificar(long id, int causaId, string? observacao) =>
        Executar(() =>
        {
            var a = paradas.Classificar(id, causaId, UsuarioId, observacao);
            return $"Parada {id} classificada como {Causa(a.CausaParadaId)}.";
        }, new { MaquinaId });

    public IActionResult OnPostReclassificar(long id, int causaId, string? observacao) =>
        Executar(() =>
        {
            var a = paradas.Reclassificar(id, causaId, UsuarioId, observacao);
            return $"Parada {id} reclassificada (versão {a.Versao} do apontamento; a anterior foi preservada).";
        }, new { MaquinaId, Historico = id });

    public IActionResult OnPostNotificar() =>
        Executar(() => $"{paradas.NotificarParadasProlongadas().Count} notificação(ões) de parada prolongada gerada(s).", new { MaquinaId });
}
