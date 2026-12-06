using System.Globalization;
using System.Text;
using Interfaces;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Resultados;

namespace Services;

/// <summary>UC17: Emitir relatórios exportáveis (RF22) e UC18: Histórico do equipamento (RF23).</summary>
public sealed class ServicoRelatorios : ServicoBase, IServicoRelatorios
{
    private static readonly CultureInfo Br = CriarCultura();

    public ServicoRelatorios(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    private static CultureInfo CriarCultura()
    {
        var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        c.NumberFormat.NumberDecimalSeparator = ",";
        c.NumberFormat.NumberGroupSeparator = ".";
        return c;
    }

    public byte[] Exportar(TipoRelatorio tipo, DateTime inicio, DateTime fim)
    {
        Validar(fim > inicio, "O fim do período deve ser posterior ao início.");
        var linhas = tipo switch
        {
            TipoRelatorio.Indicadores => Indicadores(inicio, fim),
            TipoRelatorio.Paradas => Paradas(inicio, fim),
            TipoRelatorio.Producao => Producao(inicio, fim),
            _ => Manutencao(inicio, fim)
        };
        var sb = new StringBuilder();
        foreach (var l in linhas) sb.Append(string.Join(';', l.Select(Citar))).Append("\r\n");
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Citar(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        return v.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    private static string D(DateTime? d) => d?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
    private static string N(decimal? v) => v?.ToString("0.####", Br) ?? "";
    private static string Min(TimeSpan? t) => t is null ? "" : t.Value.TotalMinutes.ToString("0.#", Br);
    private string Maq(int id) => Ctx.Maquinas.Obter(id)?.Codigo ?? id.ToString();

    private IEnumerable<string?[]> Indicadores(DateTime inicio, DateTime fim)
    {
        yield return new[] { "maquina", "turno", "ordem", "intervaloInicio", "intervaloFim", "versaoDados", "disponibilidade", "desempenho", "qualidade", "eficienciaGlobal", "provisoria", "ressalva", "apuradaEm" };
        foreach (var a in Ctx.Apuracoes.Where(a => a.IntervaloInicio < fim && a.IntervaloFim > inicio).OrderBy(a => a.IntervaloInicio))
            yield return new[]
            {
                Maq(a.MaquinaId), a.TurnoId is int t ? Ctx.Turnos.Obter(t)?.Codigo : "", a.OrdemProducaoId is int o ? Ctx.Ordens.Obter(o)?.Numero : "",
                D(a.IntervaloInicio), D(a.IntervaloFim), a.VersaoDados.ToString(), N(a.Disponibilidade), N(a.Desempenho), N(a.Qualidade),
                N(a.EficienciaGlobal), a.Provisoria ? "1" : "0", a.Ressalva, D(a.ApuradaEm)
            };
    }

    private IEnumerable<string?[]> Paradas(DateTime inicio, DateTime fim)
    {
        yield return new[] { "maquina", "inicio", "fim", "duracaoMin", "estado", "microparada", "causa", "observacao", "origem" };
        var apontamento = ApontamentosVigentes();
        foreach (var p in Ctx.Periodos.OfType<PeriodoParada>().Where(p => p.Vigente && p.Inicio < fim && (p.Fim ?? DateTime.MaxValue) > inicio).OrderBy(p => p.Inicio))
        {
            var a = apontamento(p.Id);
            yield return new[]
            {
                Maq(p.MaquinaId), D(p.Inicio), D(p.Fim), Min(p.Duracao), p.Estado.ToString(), p.Microparada ? "1" : "0",
                a is null ? "" : Ctx.Causas.Obter(a.CausaParadaId)?.Descricao, a?.Observacao, p.Origem.ToString()
            };
        }
    }

    private IEnumerable<string?[]> Producao(DateTime inicio, DateTime fim)
    {
        yield return new[] { "ordem", "produto", "linha", "situacao", "abertura", "encerramento", "prevista", "produzida", "refugo", "retrabalho", "enviadaAoErp" };
        Ctx.ReconstituirRelacoes();
        foreach (var o in Ctx.Ordens.Where(o => o.Abertura is not null && o.Abertura < fim && (o.Encerramento ?? DateTime.MaxValue) > inicio))
        {
            var reg = Ctx.RegistrosQualidade.Where(r => r.OrdemProducaoId == o.Id).ToList();
            yield return new[]
            {
                o.Numero, Ctx.Produtos.Obter(o.ProdutoId)?.Codigo, Ctx.Linhas.Obter(o.LinhaId)?.Codigo, o.Situacao.ToString(), D(o.Abertura),
                D(o.Encerramento), o.QuantidadePrevista.ToString(), o.QuantidadeProduzida.ToString(),
                reg.Where(r => r.Tipo == TipoRegistroQualidade.Refugo).Sum(r => r.Quantidade).ToString(),
                reg.Where(r => r.Tipo == TipoRegistroQualidade.Retrabalho).Sum(r => r.Quantidade).ToString(), o.EnviadaAoErp ? "1" : "0"
            };
        }
    }

    private IEnumerable<string?[]> Manutencao(DateTime inicio, DateTime fim)
    {
        yield return new[] { "chamado", "maquina", "abertura", "encerramento", "tempoAtendimentoMin", "criticidade", "situacao", "sintoma", "intervencoes", "automatico" };
        foreach (var c in Ctx.Chamados.Where(c => c.Abertura < fim && (c.Encerramento ?? DateTime.MaxValue) > inicio).OrderBy(c => c.Abertura))
            yield return new[]
            {
                c.Numero, Maq(c.MaquinaId), D(c.Abertura), D(c.Encerramento), Min(c.TempoAtendimento), c.Criticidade.ToString(),
                c.Situacao.ToString(), c.Sintoma, Ctx.Intervencoes.Count(i => i.ChamadoManutencaoId == c.Id).ToString(),
                c.AberturaAutomatica ? "1" : "0"
            };
    }

    /// <summary>UC18: falhas, paradas e intervenções do equipamento, com tempo de atendimento e intervalo entre falhas.</summary>
    public IReadOnlyList<EntradaHistorico> HistoricoDoEquipamento(int maquinaId)
    {
        Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        var apontamento = ApontamentosVigentes();
        var entradas = new List<EntradaHistorico>();
        DateTime? ultimaFalha = null;
        foreach (var p in Ctx.Periodos.OfType<PeriodoParada>().Where(p => p.MaquinaId == maquinaId && p.Vigente && !p.Planejada && !p.ForaDeTurno).OrderBy(p => p.Inicio))
        {
            var a = apontamento(p.Id);
            var causa = a is null ? null : Ctx.Causas.Obter(a.CausaParadaId);
            var falha = causa?.Categoria == CategoriaCausa.FalhaEquipamento;
            entradas.Add(new EntradaHistorico(p.Inicio, falha ? "Falha" : p.Microparada ? "Microparada" : "Parada",
                causa is null ? "Sem apontamento" : causa.Descricao + (a!.Observacao is null ? "" : $" - {a.Observacao}"),
                p.Duracao, falha && ultimaFalha is not null ? p.Inicio - ultimaFalha : null));
            if (falha) ultimaFalha = p.Inicio;
        }
        foreach (var c in Ctx.Chamados.Where(c => c.MaquinaId == maquinaId))
        {
            entradas.Add(new EntradaHistorico(c.Abertura, "Chamado", $"{c.Numero} ({c.Situacao}): {c.Sintoma}", c.TempoAtendimento, null));
            foreach (var i in Ctx.Intervencoes.Where(i => i.ChamadoManutencaoId == c.Id))
                entradas.Add(new EntradaHistorico(i.Inicio, "Intervenção",
                    $"{c.Numero}: {i.Diagnostico} → {i.AcaoRealizada}" + (i.PecasSubstituidas is null ? "" : $" (peças: {i.PecasSubstituidas})"),
                    i.Fim - i.Inicio, null));
        }
        return entradas.OrderByDescending(e => e.Instante).ToList();
    }
}
