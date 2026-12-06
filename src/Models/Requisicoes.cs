using Models.Enumeracoes;

namespace Models.Requisicoes;

// Corpos das chamadas da API REST. Não há autenticação: o usuário vai no corpo e o serviço confere o perfil (RN10).

public record EventoRequisicao(long Sequencia, DateTime InstanteOrigem, TipoEvento Tipo,
    EstadoMaquina? EstadoInformado, long? ContadorAcumulado);

public record ClassificacaoRequisicao(int CausaId, int UsuarioId, string? Observacao);

public record UsuarioRequisicao(int UsuarioId);

public record ContagemRequisicao(int OrdemProducaoId, DateTime PeriodoInicio, DateTime PeriodoFim,
    int QuantidadeAprovada, int QuantidadeRefugada, int QuantidadeRetrabalhada, decimal? ToleranciaPercentual);

public record TratamentoRequisicao(int UsuarioId, string Causa);

public record ApuracaoRequisicao(int MaquinaId, DateTime Inicio, DateTime Fim, int? TurnoId, int? OrdemProducaoId);

public record ChamadoRequisicao(int MaquinaId, long? PeriodoParadaId, string Sintoma, int Criticidade, int UsuarioId);

public record AtendimentoRequisicao(int UsuarioId, string Diagnostico, string AcaoRealizada, string? PecasSubstituidas);

public record CorrecaoOrdemRequisicao(int? OrdemProducaoId, int UsuarioId, string Justificativa);

public record CorrecaoTurnoRequisicao(int? TurnoId, int UsuarioId, string Justificativa);

public record LancamentoManualRequisicao(int MaquinaId, DateTime Inicio, DateTime Fim, EstadoMaquina Estado,
    int UsuarioId, string Justificativa);

public record RegistroQualidadeRequisicao(int OrdemProducaoId, TipoRegistroQualidade Tipo, int Quantidade,
    string Motivo, int UsuarioId);
