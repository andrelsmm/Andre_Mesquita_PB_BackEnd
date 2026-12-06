using Interfaces;
using Models;
using Models.Analise;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Resultados;

namespace Services;

/// <summary>UC13 e UC14: análise de perdas e comparação. RN10: nada é agrupado por operador.</summary>
public sealed class ServicoAnalise : ServicoBase, IServicoAnalise
{
    private readonly IServicoIndicadores _indicadores;

    public ServicoAnalise(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes, IServicoIndicadores indicadores)
        : base(ctx, relogio, opcoes) => _indicadores = indicadores;

    public IReadOnlyList<PerdaPorCausa> RankingDeCausas(int? linhaId, DateTime inicio, DateTime fim)
    {
        var maquinas = Ctx.Maquinas.Where(m => linhaId is null || m.LinhaId == linhaId).Select(m => m.Id).ToHashSet();
        var apontamento = ApontamentosVigentes();
        var agora = Agora;
        var perdas = Ctx.Periodos.OfType<PeriodoParada>()
            .Where(p => p.Vigente && maquinas.Contains(p.MaquinaId) && !p.Planejada && !p.ForaDeTurno)
            .Select(p => (Parada: p, Tempo: p.SobreposicaoCom(inicio, fim, agora), Causa: apontamento(p.Id) is { } a ? Ctx.Causas.Obter(a.CausaParadaId) : null))
            .Where(x => x.Tempo > TimeSpan.Zero && x.Causa?.Planejada != true)
            .GroupBy(x => x.Causa?.Id)
            .Select(g => (Causa: g.First().Causa, Ocorrencias: g.Count(), Tempo: g.Aggregate(TimeSpan.Zero, (s, x) => s + x.Tempo)))
            .ToList();
        var total = perdas.Aggregate(TimeSpan.Zero, (s, x) => s + x.Tempo);
        return perdas.OrderByDescending(x => x.Tempo)
            .Select(x => new PerdaPorCausa(x.Causa is null ? "Sem apontamento" : $"{x.Causa.Codigo} - {x.Causa.Descricao}",
                x.Causa?.Categoria.ToString() ?? "-", x.Ocorrencias, x.Tempo,
                total == TimeSpan.Zero ? 0 : Math.Round(100m * (decimal)(x.Tempo.TotalSeconds / total.TotalSeconds), 1)))
            .ToList();
    }

    public IReadOnlyList<DivergenciaPorCausa> DivergenciasPorCausa() =>
        Ctx.Conciliacoes.Where(c => c.Situacao != SituacaoConciliacao.Conciliada)
            .GroupBy(c => c.CausaDivergencia ?? "Não tratada")
            .Select(g => new DivergenciaPorCausa(g.Key, g.Count(), g.Sum(c => Math.Abs(c.DiferencaAbsoluta))))
            .OrderByDescending(d => d.DiferencaTotal).ToList();

    public Comparativo Comparar(CriterioComparacao criterio, DateTime inicio, DateTime fim)
    {
        var partes = new List<(string Grupo, ApuracaoIndicador Apuracao)>();
        void Somar(string grupo, int maquinaId, int? turnoId = null, int? ordemId = null)
        {
            try { partes.Add((grupo, _indicadores.Calcular(maquinaId, inicio, fim, turnoId, ordemId))); }
            catch (RegraDeNegocioException) { /* sem calendário: fica de fora da comparação */ }
        }

        var maquinas = Ctx.Maquinas.Where(m => m.Ativa).ToList();
        switch (criterio)
        {
            case CriterioComparacao.Maquina:
                foreach (var m in maquinas) Somar($"{m.Codigo} - {m.Nome}", m.Id);
                break;
            case CriterioComparacao.Linha:
                foreach (var m in maquinas) Somar(Ctx.Linhas.Obter(m.LinhaId)?.Nome ?? $"Linha {m.LinhaId}", m.Id);
                break;
            case CriterioComparacao.Turno:
                foreach (var m in maquinas)
                foreach (var t in Ctx.Turnos.Where(t => t.LinhaId == m.LinhaId))
                    Somar($"{t.Codigo} ({t.HoraInicio:hh\\:mm}–{t.HoraFim:hh\\:mm})", m.Id, t.Id);
                break;
            case CriterioComparacao.Produto:
                var agora = Agora;
                foreach (var o in Ctx.Ordens.Where(o => o.Abertura is not null && o.Situacao != SituacaoOrdem.Cancelada
                                                       && o.Abertura < fim && (o.Encerramento ?? agora) > inicio))
                {
                    var produto = Ctx.Produtos.Obter(o.ProdutoId);
                    foreach (var m in maquinas.Where(m => m.LinhaId == o.LinhaId))
                        Somar(produto is null ? $"Produto {o.ProdutoId}" : $"{produto.Codigo} - {produto.Descricao}", m.Id, null, o.Id);
                }
                break;
        }

        var itens = partes.GroupBy(p => p.Grupo).Select(g =>
        {
            var s = ServicoIndicadores.Somar(g.Select(x => x.Apuracao));
            return new ItemComparativo(g.Key, s.TempoProgramado, s.TempoProduzindo, s.QuantidadeProduzida, s.QuantidadeAprovada,
                s.Disponibilidade, s.Desempenho, s.Qualidade, s.EficienciaGlobal);
        }).OrderByDescending(i => i.EficienciaGlobal ?? -1).ThenByDescending(i => i.Disponibilidade).ToList();
        return new Comparativo(criterio, inicio, fim, itens);
    }
}
