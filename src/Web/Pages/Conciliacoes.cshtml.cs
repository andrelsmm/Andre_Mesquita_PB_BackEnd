using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Qualidade;

namespace Web.Pages;

/// <summary>UC11: Conciliar contagem automática com a conferida (RF16, RN04).</summary>
public sealed class ConciliacoesModel(IContextoDados ctx, IServicoConciliacao conciliacao) : PaginaBase(ctx)
{
    public IReadOnlyList<Conciliacao> Todas { get; private set; } = [];

    public ContagemConferida? Contagem(long id) => Ctx.ContagensConferidas.Obter(id);

    public void OnGet() => Todas = Ctx.Conciliacoes.OrderByDescending(c => c.Id).ToList();

    public IActionResult OnPostConciliar(int ordemId, DateTime inicio, DateTime fim, int aprovada, int refugada, int retrabalhada, decimal? tolerancia) =>
        Executar(() =>
        {
            var c = conciliacao.Conciliar(new ContagemConferida
            {
                OrdemProducaoId = ordemId, PeriodoInicio = inicio, PeriodoFim = fim,
                QuantidadeAprovada = aprovada, QuantidadeRefugada = refugada, QuantidadeRetrabalhada = retrabalhada
            }, tolerancia);
            return $"Conciliação {c.Id}: automática {c.QuantidadeAutomatica} × conferida {c.QuantidadeConferida} → {c.Situacao}.";
        });

    public IActionResult OnPostTratar(long id, string causa) =>
        Executar(() => $"Divergência {conciliacao.Tratar(id, UsuarioId, causa).Id} tratada.");
}
