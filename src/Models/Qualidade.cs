using Models.Enumeracoes;

namespace Models.Qualidade;

/// <summary>Refugo ou retrabalho informado pelo operador (UC10).</summary>
public class RegistroQualidade : EntidadeLong
{
    public int OrdemProducaoId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime Instante { get; set; }
    public TipoRegistroQualidade Tipo { get; set; }
    public int Quantidade { get; set; }
    public string Motivo { get; set; } = "";

    public static RegistroQualidade Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo,
        int usuarioId, DateTime instante)
    {
        Regra.Exigir(quantidade > 0, "A quantidade deve ser maior que zero.");
        Regra.Exigir(!string.IsNullOrWhiteSpace(motivo), "O motivo é obrigatório.");
        return new RegistroQualidade
        {
            OrdemProducaoId = ordemId, Tipo = tipo, Quantidade = quantidade, Motivo = motivo.Trim(),
            UsuarioId = usuarioId, Instante = instante
        };
    }
}

/// <summary>Contagem informada pelo Sistema da Qualidade; convive com a automática.</summary>
public class ContagemConferida : EntidadeLong
{
    public int OrdemProducaoId { get; set; }
    public DateTime PeriodoInicio { get; set; }
    public DateTime PeriodoFim { get; set; }
    public int QuantidadeAprovada { get; set; }
    public int QuantidadeRefugada { get; set; }
    public int QuantidadeRetrabalhada { get; set; }
    public DateTime RecebidaEm { get; set; }

    public int Total => QuantidadeAprovada + QuantidadeRefugada + QuantidadeRetrabalhada;
}

/// <summary>Confronto entre a contagem automática e a conferida (RF19, UC11).</summary>
public class Conciliacao : EntidadeLong
{
    public long ContagemConferidaId { get; set; }
    public int? TratadaPorUsuarioId { get; set; }
    public int QuantidadeAutomatica { get; set; }
    public int QuantidadeConferida { get; set; }
    public decimal ToleranciaPercentual { get; set; }
    public SituacaoConciliacao Situacao { get; set; }
    public string? CausaDivergencia { get; set; }

    public int DiferencaAbsoluta => QuantidadeConferida - QuantidadeAutomatica;
    public decimal DiferencaRelativa =>
        QuantidadeAutomatica == 0 ? 0 : Math.Round((decimal)DiferencaAbsoluta / QuantidadeAutomatica, 4);

    public static Conciliacao Comparar(ContagemConferida conferida, int quantidadeAutomatica, decimal toleranciaPercentual)
    {
        Regra.Exigir(toleranciaPercentual >= 0, "Tolerância negativa.");
        var c = new Conciliacao
        {
            ContagemConferidaId = conferida.Id, QuantidadeAutomatica = quantidadeAutomatica,
            QuantidadeConferida = conferida.Total, ToleranciaPercentual = toleranciaPercentual
        };
        var dentro = quantidadeAutomatica == 0
            ? c.QuantidadeConferida == 0
            : Math.Abs(c.DiferencaRelativa) * 100 <= toleranciaPercentual;
        c.Situacao = dentro ? SituacaoConciliacao.Conciliada : SituacaoConciliacao.Divergente;
        return c;
    }

    public void Tratar(int usuarioId, string causa)
    {
        Regra.Exigir(Situacao == SituacaoConciliacao.Divergente, "Só conciliação divergente pode ser tratada.");
        Regra.Exigir(!string.IsNullOrWhiteSpace(causa), "Informe a causa da divergência.");
        TratadaPorUsuarioId = usuarioId;
        CausaDivergencia = causa.Trim();
        Situacao = SituacaoConciliacao.Tratada;
    }
}
