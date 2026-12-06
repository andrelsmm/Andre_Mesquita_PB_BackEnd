using Interfaces;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Resultados;

namespace Web.Pages;

/// <summary>UC02: Acompanhar a produção em tempo real (RF01, RF02, RF03).</summary>
public sealed class IndexModel(IContextoDados ctx, IServicoMonitoramento monitoramento, IServicoParadas paradas,
    IServicoManutencao manutencao, IServicoCorrecoes correcoes, IServicoConciliacao conciliacao) : PaginaBase(ctx)
{
    public IReadOnlyList<PainelMaquina> Painel { get; private set; } = [];
    public int ParadasPendentes { get; private set; }
    public int ChamadosAbertos { get; private set; }
    public int CorrecoesPendentes { get; private set; }
    public int Divergencias { get; private set; }

    public void OnGet()
    {
        Painel = monitoramento.VisaoGeral();
        ParadasPendentes = paradas.ParadasPendentes().Count;
        ChamadosAbertos = manutencao.Chamados(somenteAbertos: true).Count;
        CorrecoesPendentes = correcoes.AguardandoLiberacao().Count;
        Divergencias = conciliacao.Divergentes().Count(c => c.Situacao == SituacaoConciliacao.Divergente);
    }
}
