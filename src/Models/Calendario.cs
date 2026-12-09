namespace Models.Calendario;

/// Faixa de horário de trabalho de uma linha. DiasDaSemana em números ISO (1 = segunda … 7 = domingo).
public class Turno : EntidadeInt
{
    public int LinhaId { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public TimeSpan HoraInicio { get; set; }
    public TimeSpan HoraFim { get; set; }
    public string DiasDaSemana { get; set; } = "1,2,3,4,5";

    /// RN07: turno que termina antes de começar cruza a meia-noite.
    public bool CruzaMeiaNoite => HoraFim < HoraInicio;

    public IReadOnlySet<int> Dias() =>
        DiasDaSemana.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse).ToHashSet();

    private static int DiaIso(DateTime d) => d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;

    private (DateTime Inicio, DateTime Fim)? Ocorrencia(DateTime dia)
    {
        if (!Dias().Contains(DiaIso(dia))) return null;
        var inicio = dia.Date + HoraInicio;
        var fim = (CruzaMeiaNoite ? dia.Date.AddDays(1) : dia.Date) + HoraFim;
        return (inicio, fim);
    }

    /// RN07: devolve o dia de início do turno que contém o instante, ou null se o instante está fora do turno.
    public DateTime? DiaDoTurno(DateTime instante)
    {
        foreach (var dia in new[] { instante.Date, instante.Date.AddDays(-1) })
        {
            var o = Ocorrencia(dia);
            if (o is { } oc && instante >= oc.Inicio && instante < oc.Fim) return dia;
        }
        return null;
    }

    public bool Atende(DateTime instante) => DiaDoTurno(instante) is not null;

    /// Ocorrências do turno recortadas ao intervalo [de, ate).
    public IEnumerable<(DateTime Inicio, DateTime Fim)> IntervalosEntre(DateTime de, DateTime ate)
    {
        for (var dia = de.Date.AddDays(-1); dia <= ate.Date; dia = dia.AddDays(1))
        {
            if (Ocorrencia(dia) is not { } o) continue;
            var ini = o.Inicio < de ? de : o.Inicio;
            var fim = o.Fim > ate ? ate : o.Fim;
            if (fim > ini) yield return (ini, fim);
        }
    }
}

/// Intervalo previsto de não produção (manutenção planejada, refeição, feriado).
public class ParadaProgramada : EntidadeInt
{
    public int LinhaId { get; set; }
    public string Descricao { get; set; } = "";
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public string Tipo { get; set; } = "manutencao";
}
