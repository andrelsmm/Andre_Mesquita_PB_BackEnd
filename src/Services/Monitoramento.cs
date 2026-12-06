using Interfaces;
using Models.Operacao;
using Models.Resultados;

namespace Services;

/// <summary>UC02: Acompanhar a produção em tempo real (RF01, RF02, RF03).</summary>
public sealed class ServicoMonitoramento : ServicoBase, IServicoMonitoramento
{
    public ServicoMonitoramento(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public PainelMaquina Situacao(int maquinaId)
    {
        var m = Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        var linha = Ctx.Linhas.Obter(m.LinhaId);
        var agora = Agora;
        var atual = Ctx.Periodos.Where(p => p.MaquinaId == maquinaId && p.Vigente).MaxBy(p => p.Inicio);
        var ordem = OrdemEmExecucaoNaLinha(m.LinhaId);

        int quantidade = 0;
        decimal? ritmo = null, esperado = null;
        if (ordem is not null)
        {
            var producao = Ctx.Periodos.OfType<PeriodoProducao>()
                .Where(p => p.MaquinaId == maquinaId && p.Vigente && p.OrdemProducaoId == ordem.Id).ToList();
            quantidade = producao.Sum(p => p.QuantidadeProduzida);
            var horas = producao.Sum(p => ((p.Fim ?? agora) - p.Inicio).TotalHours);
            if (horas > 0) ritmo = Math.Round((decimal)(quantidade / horas), 1);
            var tc = Ctx.TemposCiclo.FirstOrDefault(t => t.ProdutoId == ordem.ProdutoId && t.MaquinaId == maquinaId && t.VigenteEm(agora));
            if (tc is { SegundosPorPeca: > 0 }) esperado = Math.Round(3600m / tc.SegundosPorPeca, 1);
        }

        // RF03: destaca o que exige atenção
        string? motivo = null;
        var semColeta = Ctx.Dispositivos.Where(d => d.MaquinaId == maquinaId).ToList();
        if (m.Ativa && semColeta.Count > 0 && semColeta.All(d => d.EmSilencio(agora))) motivo = "Sem coleta: dispositivo em silêncio (UC01 E2)";
        else if (atual is PeriodoParada { Planejada: false, ForaDeTurno: false } pp && pp.EstaAberto)
            motivo = linha is not null && linha.EhParadaProlongada(agora - pp.Inicio)
                ? $"Parada prolongada há {Minutos(agora - pp.Inicio)}"
                : "Parada não planejada em andamento";
        else if (ritmo is not null && esperado is > 0 && ritmo < esperado * Opcoes.FracaoRitmoAtencao)
            motivo = $"Ritmo abaixo do esperado ({ritmo:0.#} de {esperado:0.#} pç/h)";

        return new PainelMaquina(m.Id, m.Codigo, m.Nome, m.LinhaId, atual?.Estado, atual?.Inicio, ordem?.Numero, quantidade,
            ordem?.QuantidadePrevista ?? 0, ritmo, esperado, motivo is not null, motivo);
    }

    public IReadOnlyList<PainelMaquina> VisaoDaLinha(int linhaId) =>
        Ctx.Maquinas.Where(m => m.LinhaId == linhaId && m.Ativa).OrderBy(m => m.PosicaoNaLinha).Select(m => Situacao(m.Id)).ToList();

    public IReadOnlyList<PainelMaquina> VisaoGeral() =>
        Ctx.Linhas.Where(l => l.Ativa).OrderBy(l => l.Codigo).SelectMany(l => VisaoDaLinha(l.Id)).ToList();
}
