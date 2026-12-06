namespace Models.Enumeracoes;

public enum PerfilUsuario { Operador, LiderProducao, Pcp, Manutencao, Gerencia }

public enum EstadoMaquina { Produzindo, Preparacao, ParadaPlanejada, ParadaNaoPlanejada, ForaDeTurno }

public enum CategoriaCausa
{
    FalhaEquipamento, FaltaMaterial, TrocaDeProduto, QualidadeDeProcesso,
    FaltaDeOperador, Organizacional, Externa
}

public enum OrigemRegistro { Automatica, Manual }

public enum TipoEvento { MudancaEstado, Contagem }

public enum SituacaoEvento { Incorporado, Duplicado, Retido }

public enum SituacaoOrdem { Liberada, EmExecucao, Encerrada, Cancelada }

public enum TipoRegistroQualidade { Refugo, Retrabalho }

public enum SituacaoConciliacao { Conciliada, Divergente, Tratada }

public enum SituacaoChamado { Aberto, EmAtendimento, Encerrado }

public enum SituacaoNotificacao { Pendente, Entregue, Falha }

// Enumerações dos objetos de leitura (UC14, UC17)
public enum CriterioComparacao { Maquina, Linha, Turno, Produto }

public enum TipoRelatorio { Indicadores, Paradas, Producao, Manutencao }
