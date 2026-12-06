using Models.Cadastro;
using Models.Enumeracoes;

namespace Models.Operacao;

/// <summary>Registro bruto recebido do dispositivo, preservado como chegou.</summary>
public class EventoColeta : EntidadeLong
{
    public int DispositivoId { get; set; }
    public long Sequencia { get; set; }
    public DateTime InstanteOrigem { get; set; }
    public DateTime InstanteRecepcao { get; set; }
    public TipoEvento Tipo { get; set; }
    public EstadoMaquina? EstadoInformado { get; set; }
    public long? ContadorAcumulado { get; set; }
    public SituacaoEvento Situacao { get; set; }
    public long? PeriodoMaquinaId { get; set; }
}

/// <summary>Trecho contínuo da linha do tempo de uma máquina em um único estado (RN01).</summary>
public abstract class PeriodoMaquina : EntidadeLong
{
    public int MaquinaId { get; set; }
    public int? OrdemProducaoId { get; set; }
    public int? TurnoId { get; set; }
    public long? SubstituidoPorId { get; set; }
    public DateTime Inicio { get; set; }
    public DateTime? Fim { get; set; }
    public OrigemRegistro Origem { get; set; }
    public int Versao { get; set; } = 1;

    public TimeSpan? Duracao => Fim - Inicio;
    public bool EstaAberto => Fim is null;
    public bool Vigente => SubstituidoPorId is null;
    public abstract EstadoMaquina Estado { get; }

    public void Encerrar(DateTime fim)
    {
        Regra.Exigir(EstaAberto, "O período já está encerrado.");
        Regra.Exigir(fim >= Inicio, "O fim do período não pode ser anterior ao início.");
        Fim = fim;
    }

    /// <summary>Tempo do período dentro de [de, ate); período aberto vai até "agora".</summary>
    public TimeSpan SobreposicaoCom(DateTime de, DateTime ate, DateTime agora)
    {
        var fim = Fim ?? (agora > Inicio ? agora : Inicio);
        var ini = Inicio > de ? Inicio : de;
        var f = fim < ate ? fim : ate;
        return f > ini ? f - ini : TimeSpan.Zero;
    }

    /// <summary>RN03/RN05: cria a versão seguinte sem apagar esta. O chamador grava as duas.</summary>
    public PeriodoMaquina NovaVersao()
    {
        var nova = (PeriodoMaquina)MemberwiseClone();
        nova.Id = 0;
        nova.SubstituidoPorId = null;
        nova.Versao = Versao + 1;
        return nova;
    }

    public void SubstituirPor(PeriodoMaquina nova)
    {
        Regra.Exigir(Vigente, "O período já foi substituído.");
        Regra.Exigir(nova.Id != 0, "A nova versão precisa estar gravada.");
        SubstituidoPorId = nova.Id;
    }

    /// <summary>Conteúdo que, se mudar, gera nova versão de período fechado.</summary>
    public virtual string Assinatura() => $"{Inicio:O}|{Fim:O}|{Estado}";

    public virtual void CopiarConteudoDe(PeriodoMaquina outro) => Fim = outro.Fim;
}

public class PeriodoProducao : PeriodoMaquina
{
    public int QuantidadeProduzida { get; set; }
    public long ContadorInicial { get; set; }
    public long ContadorFinal { get; set; }
    public bool HouveDescontinuidade { get; set; }

    public override EstadoMaquina Estado => EstadoMaquina.Produzindo;
    public override string Assinatura() =>
        base.Assinatura() + $"|{QuantidadeProduzida}|{ContadorInicial}|{ContadorFinal}|{HouveDescontinuidade}";

    public override void CopiarConteudoDe(PeriodoMaquina outro)
    {
        base.CopiarConteudoDe(outro);
        var p = (PeriodoProducao)outro;
        QuantidadeProduzida = p.QuantidadeProduzida;
        ContadorInicial = p.ContadorInicial;
        ContadorFinal = p.ContadorFinal;
        HouveDescontinuidade = p.HouveDescontinuidade;
    }
}

public class PeriodoParada : PeriodoMaquina
{
    public bool Planejada { get; set; }
    public bool Microparada { get; set; }
    public long? AgrupadorMicroparada { get; set; }
    public bool Notificada { get; set; }
    public bool ForaDeTurno { get; set; }

    public override EstadoMaquina Estado =>
        ForaDeTurno ? EstadoMaquina.ForaDeTurno : Planejada ? EstadoMaquina.ParadaPlanejada : EstadoMaquina.ParadaNaoPlanejada;

    /// <summary>UC04: parada não planejada, dentro do turno e que não é microparada.</summary>
    public bool ExigeClassificacao => !Planejada && !ForaDeTurno && !Microparada;

    public override string Assinatura() => base.Assinatura() + $"|{Microparada}|{AgrupadorMicroparada}";

    public override void CopiarConteudoDe(PeriodoMaquina outro)
    {
        base.CopiarConteudoDe(outro);
        var p = (PeriodoParada)outro;
        Microparada = p.Microparada;
        AgrupadorMicroparada = p.AgrupadorMicroparada;
    }
}

public class PeriodoPreparacao : PeriodoMaquina
{
    public int? ProdutoAnteriorId { get; set; }
    public int? ProdutoSeguinteId { get; set; }
    public string? DescricaoTroca { get; set; }

    public override EstadoMaquina Estado => EstadoMaquina.Preparacao;
}

/// <summary>Compromisso de produzir uma quantidade de um produto em uma linha (UC08).</summary>
public class OrdemProducao : EntidadeInt
{
    public int ProdutoId { get; set; }
    public int LinhaId { get; set; }
    public string Numero { get; set; } = "";
    public int QuantidadePrevista { get; set; }
    public DateTime? Abertura { get; set; }
    public DateTime? Encerramento { get; set; }
    public SituacaoOrdem Situacao { get; set; } = SituacaoOrdem.Liberada;
    public bool EnviadaAoErp { get; set; }
    public List<PeriodoProducao> PeriodosProducao { get; } = new();

    public int QuantidadeProduzida => PeriodosProducao.Where(p => p.Vigente).Sum(p => p.QuantidadeProduzida);

    public void Iniciar(DateTime instante)
    {
        Regra.Exigir(Situacao == SituacaoOrdem.Liberada, $"A ordem {Numero} não está liberada (situação: {Situacao}).");
        Abertura = instante;
        Situacao = SituacaoOrdem.EmExecucao;
    }

    public void Encerrar(DateTime instante)
    {
        Regra.Exigir(Situacao == SituacaoOrdem.EmExecucao, $"A ordem {Numero} não está em execução.");
        Regra.Exigir(Abertura is null || instante >= Abertura, "Encerramento anterior à abertura.");
        Encerramento = instante;
        Situacao = SituacaoOrdem.Encerrada;
    }

    public void Cancelar()
    {
        Regra.Exigir(Situacao != SituacaoOrdem.Encerrada, $"A ordem {Numero} já foi encerrada.");
        Situacao = SituacaoOrdem.Cancelada;
    }

    public void AdicionarPeriodo(PeriodoProducao periodo)
    {
        Regra.Exigir(periodo.OrdemProducaoId is null || periodo.OrdemProducaoId == Id, "O período pertence a outra ordem.");
        periodo.OrdemProducaoId = Id;
        if (!PeriodosProducao.Contains(periodo)) PeriodosProducao.Add(periodo);
    }
}

/// <summary>Classificação de uma parada; cada correção cria um novo apontamento (RN03).</summary>
public class Apontamento : EntidadeLong
{
    public long PeriodoParadaId { get; set; }
    public int CausaParadaId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime Instante { get; set; }
    public string? Observacao { get; set; }
    public int Versao { get; set; } = 1;
    public bool Vigente { get; set; } = true;

    private static void Validar(CausaParada causa, string? observacao)
    {
        Regra.Exigir(causa.Ativa, $"A causa {causa.Codigo} está desativada (UC04 E2).");
        Regra.Exigir(!causa.ExigeObservacao || !string.IsNullOrWhiteSpace(observacao),
            $"A causa {causa.Codigo} exige observação complementar.");
    }

    public static Apontamento Classificar(long periodoParadaId, CausaParada causa, int usuarioId, DateTime instante, string? observacao)
    {
        Validar(causa, observacao);
        return new Apontamento
        {
            PeriodoParadaId = periodoParadaId, CausaParadaId = causa.Id, UsuarioId = usuarioId,
            Instante = instante, Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim(),
            Versao = 1, Vigente = true
        };
    }

    /// <summary>RN03: a nova versão torna esta não vigente, sem apagá-la.</summary>
    public Apontamento Reclassificar(CausaParada nova, int usuarioId, DateTime instante, string? observacao)
    {
        Regra.Exigir(Vigente, "Só o apontamento vigente pode ser reclassificado.");
        var novo = Classificar(PeriodoParadaId, nova, usuarioId, instante, observacao);
        novo.Versao = Versao + 1;
        Vigente = false;
        return novo;
    }
}

/// <summary>Registro de auditoria de uma correção aplicada a período já gravado (UC09, RN09).</summary>
public class CorrecaoRetroativa : EntidadeLong
{
    public long PeriodoMaquinaId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime Instante { get; set; }
    public string Justificativa { get; set; } = "";
    public string CampoAlterado { get; set; } = "";
    public string ValorAnterior { get; set; } = "";
    public string ValorNovo { get; set; } = "";
    public bool LiberadaPorPcp { get; set; }
    // Estado da aplicação da correção
    public bool Aplicada { get; set; }
    public int? LiberadaPorUsuarioId { get; set; }
    public long? PeriodoResultanteId { get; set; }

    public static CorrecaoRetroativa Registrar(PeriodoMaquina periodo, string campo, string valorAnterior,
        string valorNovo, int usuarioId, string justificativa, DateTime instante)
    {
        Regra.Exigir(!string.IsNullOrWhiteSpace(justificativa), "A justificativa é obrigatória (UC09).");
        return new CorrecaoRetroativa
        {
            PeriodoMaquinaId = periodo.Id, CampoAlterado = campo, ValorAnterior = valorAnterior,
            ValorNovo = valorNovo, UsuarioId = usuarioId, Justificativa = justificativa.Trim(), Instante = instante
        };
    }

    /// <summary>RN09: liberação expressa do PCP para período encerrado.</summary>
    public void LiberarPorPcp(int usuarioPcpId)
    {
        Regra.Exigir(!Aplicada, "A correção já foi aplicada.");
        LiberadaPorPcp = true;
        LiberadaPorUsuarioId = usuarioPcpId;
    }
}
