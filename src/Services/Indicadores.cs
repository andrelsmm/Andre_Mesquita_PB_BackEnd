using Interfaces;
using Models;
using Models.Analise;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;
using Models.Operacao;

namespace Services;

/// <summary>UC12: Apurar indicadores de eficiência (RF15, RF18, RN08).</summary>
public sealed class ServicoIndicadores : ServicoBase, IServicoIndicadores
{
    public ServicoIndicadores(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public ApuracaoIndicador Apurar(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null)
    {
        var a = Calcular(maquinaId, inicio, fim, turnoId, ordemProducaoId);
        // RN08: cada apuração é uma nova versão; as anteriores ficam no histórico
        a.VersaoDados = MesmaChave(a).Select(x => x.VersaoDados).DefaultIfEmpty(0).Max() + 1;
        Ctx.Apuracoes.Adicionar(a);
        return a;
    }

    public ApuracaoIndicador Recalcular(long apuracaoId)
    {
        var a = Exigir(Ctx.Apuracoes, apuracaoId, "Apuração");
        return Apurar(a.MaquinaId, a.IntervaloInicio, a.IntervaloFim, a.TurnoId, a.OrdemProducaoId);
    }

    public IReadOnlyList<ApuracaoIndicador> Historico(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null,
        int? ordemProducaoId = null) =>
        Ctx.Apuracoes.Where(a => a.MaquinaId == maquinaId && a.IntervaloInicio < fim && a.IntervaloFim > inicio
                                 && (turnoId is null || a.TurnoId == turnoId)
                                 && (ordemProducaoId is null || a.OrdemProducaoId == ordemProducaoId))
            .OrderBy(a => a.IntervaloInicio).ThenBy(a => a.VersaoDados).ToList();

    /// <summary>RF18: após correção retroativa, reapura a última versão de cada apuração afetada.</summary>
    public int ReapurarAfetadas(int maquinaId, DateTime inicio, DateTime fim)
    {
        var ultimas = Ctx.Apuracoes.Where(a => a.MaquinaId == maquinaId && a.IntervaloInicio < fim && a.IntervaloFim > inicio)
            .GroupBy(a => (a.IntervaloInicio, a.IntervaloFim, a.TurnoId, a.OrdemProducaoId))
            .Select(g => g.MaxBy(a => a.VersaoDados)!).ToList();
        var n = 0;
        foreach (var a in ultimas)
        {
            try { Recalcular(a.Id); n++; }
            catch (RegraDeNegocioException) { /* calendário removido: mantém a versão anterior */ }
        }
        return n;
    }

    private IEnumerable<ApuracaoIndicador> MesmaChave(ApuracaoIndicador a) =>
        Ctx.Apuracoes.Where(x => x.MaquinaId == a.MaquinaId && x.IntervaloInicio == a.IntervaloInicio
                                 && x.IntervaloFim == a.IntervaloFim && x.TurnoId == a.TurnoId
                                 && x.OrdemProducaoId == a.OrdemProducaoId);

    /// <summary>Calcula a apuração sem gravá-la.</summary>
    public ApuracaoIndicador Calcular(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null)
    {
        Validar(fim > inicio, "O fim do intervalo deve ser posterior ao início.");
        var maquina = Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        var linha = Exigir(Ctx.Linhas, maquina.LinhaId, "Linha");
        if (turnoId is int tid) Exigir(Ctx.Turnos, tid, "Turno");
        if (ordemProducaoId is int oid) Exigir(Ctx.Ordens, oid, "Ordem de produção");

        // 1. Calendário = turnos da linha no intervalo menos paradas programadas
        var turnos = Ctx.Turnos.Where(t => t.LinhaId == linha.Id && (turnoId is null || t.Id == turnoId)).ToList();
        var calendario = Intervalos.Uniao(turnos.SelectMany(t => t.IntervalosEntre(inicio, fim)));
        calendario = Intervalos.Subtrair(calendario,
            Ctx.ParadasProgramadas.Where(p => p.LinhaId == linha.Id).Select(p => (p.Inicio, p.Fim)));
        var tempoCalendario = Intervalos.Soma(calendario);
        Validar(tempoCalendario > TimeSpan.Zero,
            $"Sem calendário para a linha {linha.Codigo} no intervalo: não é possível distinguir parada planejada de não planejada (UC12 E1). O PCP precisa cadastrar os turnos.");

        // 2. Separação do tempo (RN01)
        var agora = Agora;
        var apontamento = ApontamentosVigentes();
        var periodos = Ctx.Periodos.Where(p => p.MaquinaId == maquinaId && p.Vigente
                                               && (ordemProducaoId is null || p.OrdemProducaoId == ordemProducaoId)).ToList();
        TimeSpan Dentro(PeriodoMaquina p) => calendario.Aggregate(TimeSpan.Zero, (s, iv) => s + p.SobreposicaoCom(iv.Inicio, iv.Fim, agora));
        TimeSpan produzindo = TimeSpan.Zero, preparacao = TimeSpan.Zero, planejada = TimeSpan.Zero, naoPlanejada = TimeSpan.Zero, semApontamento = TimeSpan.Zero;
        foreach (var p in periodos)
        {
            var t = Dentro(p);
            if (t <= TimeSpan.Zero) continue;
            switch (p)
            {
                case PeriodoProducao: produzindo += t; break;
                case PeriodoPreparacao: preparacao += t; break;
                case PeriodoParada pp when EhPlanejada(pp, apontamento): planejada += t; break;
                case PeriodoParada pp:
                    naoPlanejada += t;
                    if (apontamento(pp.Id) is null) semApontamento += t;
                    break;
            }
        }
        var programado = tempoCalendario - planejada;
        if (programado < TimeSpan.Zero) programado = TimeSpan.Zero;

        // 3. Quantidades: proporcionais à parte do período dentro do intervalo
        var producao = periodos.OfType<PeriodoProducao>().Where(p => p.SobreposicaoCom(inicio, fim, agora) > TimeSpan.Zero).ToList();
        int Quantidade(PeriodoProducao p)
        {
            var duracao = (p.Fim ?? agora) - p.Inicio;
            var dentro = p.SobreposicaoCom(inicio, fim, agora);
            return duracao <= TimeSpan.Zero || dentro >= duracao
                ? p.QuantidadeProduzida
                : (int)Math.Round(p.QuantidadeProduzida * (decimal)(dentro.TotalSeconds / duracao.TotalSeconds));
        }
        var produzida = producao.Sum(Quantidade);

        // 4. Desempenho: esperado = tempo produzindo / segundos por peça vigente (UC12 A3: sem tempo de ciclo, incompleto)
        decimal esperada = 0;
        var incompleto = false;
        foreach (var p in producao)
        {
            var t = Dentro(p);
            if (t <= TimeSpan.Zero) continue;
            var ordem = p.OrdemProducaoId is int o ? Ctx.Ordens.Obter(o) : null;
            var tc = ordem is null ? null
                : Ctx.TemposCiclo.FirstOrDefault(x => x.ProdutoId == ordem.ProdutoId && x.MaquinaId == maquinaId && x.VigenteEm(p.Inicio));
            if (tc is null || tc.SegundosPorPeca <= 0) { incompleto = true; continue; }
            esperada += (decimal)t.TotalSeconds / tc.SegundosPorPeca;
        }

        // 5. Qualidade: contagem conferida quando existe; senão, descontando o refugo apontado
        var ressalvas = new List<string>();
        var aprovada = 0;
        foreach (var g in producao.GroupBy(p => p.OrdemProducaoId))
        {
            var qtd = g.Sum(Quantidade);
            if (g.Key is not int ordemId) { aprovada += qtd; continue; }
            var conferidas = Ctx.ContagensConferidas
                .Where(c => c.OrdemProducaoId == ordemId && c.PeriodoInicio < fim && c.PeriodoFim > inicio).ToList();
            var total = conferidas.Sum(c => c.Total);
            if (total > 0)
                aprovada += (int)Math.Round(qtd * (decimal)conferidas.Sum(c => c.QuantidadeAprovada) / total);
            else
            {
                var refugo = Ctx.RegistrosQualidade.Where(r => r.OrdemProducaoId == ordemId && r.Tipo == TipoRegistroQualidade.Refugo
                                                               && r.Instante >= inicio && r.Instante < fim).Sum(r => r.Quantidade);
                aprovada += Math.Max(0, qtd - refugo);
            }
            var contagens = conferidas.Select(c => c.Id).ToHashSet();
            var todasDaOrdem = Ctx.ContagensConferidas.Where(c => c.OrdemProducaoId == ordemId).Select(c => c.Id).ToHashSet();
            if (Ctx.Conciliacoes.Any(c => c.Situacao == SituacaoConciliacao.Divergente && todasDaOrdem.Contains(c.ContagemConferidaId)))
                ressalvas.Add($"Divergência de contagem não tratada na ordem {Ctx.Ordens.Obter(ordemId)?.Numero} (UC11).");
        }

        if (incompleto) ressalvas.Add("Desempenho não calculado: falta ordem ou tempo de ciclo de referência (UC12 A3).");
        if (semApontamento > TimeSpan.Zero) ressalvas.Add($"Provisória: {Minutos(semApontamento)} de parada sem apontamento (UC12 A1).");

        return new ApuracaoIndicador
        {
            MaquinaId = maquinaId, TurnoId = turnoId, OrdemProducaoId = ordemProducaoId,
            IntervaloInicio = inicio, IntervaloFim = fim,
            TempoProgramado = programado, TempoProduzindo = produzindo, TempoPreparacao = preparacao,
            TempoParadaNaoPlanejada = naoPlanejada,
            QuantidadeProduzida = produzida, QuantidadeAprovada = Math.Min(aprovada, produzida),
            QuantidadeEsperada = (int)Math.Floor(esperada),
            DesempenhoIncompleto = incompleto, Provisoria = semApontamento > TimeSpan.Zero,
            Ressalva = ressalvas.Count == 0 ? null : string.Join(" ", ressalvas),
            ApuradaEm = agora
        };
    }

    /// <summary>Soma apurações (usado no comparativo do UC14).</summary>
    public static ApuracaoIndicador Somar(IEnumerable<ApuracaoIndicador> partes)
    {
        var lista = partes.ToList();
        return new ApuracaoIndicador
        {
            TempoProgramado = lista.Aggregate(TimeSpan.Zero, (s, a) => s + a.TempoProgramado),
            TempoProduzindo = lista.Aggregate(TimeSpan.Zero, (s, a) => s + a.TempoProduzindo),
            TempoPreparacao = lista.Aggregate(TimeSpan.Zero, (s, a) => s + a.TempoPreparacao),
            TempoParadaNaoPlanejada = lista.Aggregate(TimeSpan.Zero, (s, a) => s + a.TempoParadaNaoPlanejada),
            QuantidadeProduzida = lista.Sum(a => a.QuantidadeProduzida),
            QuantidadeAprovada = lista.Sum(a => a.QuantidadeAprovada),
            QuantidadeEsperada = lista.Sum(a => a.QuantidadeEsperada),
            DesempenhoIncompleto = lista.Any(a => a.DesempenhoIncompleto),
            Provisoria = lista.Any(a => a.Provisoria)
        };
    }
}

/// <summary>Aritmética de intervalos [início, fim).</summary>
public static class Intervalos
{
    public static List<(DateTime Inicio, DateTime Fim)> Uniao(IEnumerable<(DateTime Inicio, DateTime Fim)> itens)
    {
        var r = new List<(DateTime Inicio, DateTime Fim)>();
        foreach (var iv in itens.Where(i => i.Fim > i.Inicio).OrderBy(i => i.Inicio))
        {
            if (r.Count > 0 && iv.Inicio <= r[^1].Fim)
                r[^1] = (r[^1].Inicio, iv.Fim > r[^1].Fim ? iv.Fim : r[^1].Fim);
            else r.Add(iv);
        }
        return r;
    }

    public static List<(DateTime Inicio, DateTime Fim)> Subtrair(List<(DateTime Inicio, DateTime Fim)> baseIv,
        IEnumerable<(DateTime Inicio, DateTime Fim)> remover)
    {
        var atual = baseIv;
        foreach (var (ri, rf) in remover)
        {
            var prox = new List<(DateTime, DateTime)>();
            foreach (var (i, f) in atual)
            {
                if (rf <= i || ri >= f) { prox.Add((i, f)); continue; }
                if (ri > i) prox.Add((i, ri));
                if (rf < f) prox.Add((rf, f));
            }
            atual = prox;
        }
        return atual;
    }

    public static TimeSpan Soma(IEnumerable<(DateTime Inicio, DateTime Fim)> itens) =>
        itens.Aggregate(TimeSpan.Zero, (s, i) => s + (i.Fim - i.Inicio));
}
