using Models;
using Models.Analise;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;
using Models.Manutencao;
using Models.Operacao;
using Models.Qualidade;
using Models.Resultados;

namespace Interfaces;

/// <summary>Relógio injetável (RelogioSistema em produção, RelogioFixo nos testes).</summary>
public interface IRelogio
{
    DateTime Agora { get; }
}

/// <summary>Coleção de entidades. Nada é removido: Salvar registra uma nova versão (RN03, RN08).</summary>
public interface IRepositorio<T> : IEnumerable<T> where T : class, IEntidade
{
    int Count { get; }
    T? Obter(long id);
    long ProximoId();
    T Adicionar(T entidade);
    void Salvar(T entidade);
    IReadOnlyList<T> Historico(long id);
}

/// <summary>Reúne os repositórios. Os serviços só conhecem esta interface.</summary>
public interface IContextoDados
{
    IRepositorio<Linha> Linhas { get; }
    IRepositorio<Maquina> Maquinas { get; }
    IRepositorio<DispositivoColeta> Dispositivos { get; }
    IRepositorio<Produto> Produtos { get; }
    IRepositorio<TempoCiclo> TemposCiclo { get; }
    IRepositorio<CausaParada> Causas { get; }
    IRepositorio<Usuario> Usuarios { get; }
    IRepositorio<Turno> Turnos { get; }
    IRepositorio<ParadaProgramada> ParadasProgramadas { get; }
    IRepositorio<EventoColeta> Eventos { get; }
    IRepositorio<PeriodoMaquina> Periodos { get; }
    IRepositorio<OrdemProducao> Ordens { get; }
    IRepositorio<Apontamento> Apontamentos { get; }
    IRepositorio<CorrecaoRetroativa> Correcoes { get; }
    IRepositorio<RegistroQualidade> RegistrosQualidade { get; }
    IRepositorio<ContagemConferida> ContagensConferidas { get; }
    IRepositorio<Conciliacao> Conciliacoes { get; }
    IRepositorio<ChamadoManutencao> Chamados { get; }
    IRepositorio<Intervencao> Intervencoes { get; }
    IRepositorio<Notificacao> Notificacoes { get; }
    IRepositorio<ApuracaoIndicador> Apuracoes { get; }

    /// <summary>Repositório pelo tipo da entidade (usado pelo cadastro genérico, UC15/UC16).</summary>
    IRepositorio<T> Repositorio<T>() where T : class, IEntidade;

    /// <summary>Reconstitui as relações em memória: Linha.Maquinas e OrdemProducao.PeriodosProducao.</summary>
    void ReconstituirRelacoes();
}

// ---------------------------------------------------------------- serviços (TP4)

public interface IServicoColeta
{
    ResultadoLote ReceberLote(int dispositivoId, IEnumerable<EventoColeta> lote);
    IReadOnlyList<DispositivoColeta> DispositivosSemColeta();
    EstadoMaquina EstadoDe(PeriodoMaquina periodo);
    void ReconstruirLinhaDoTempo(int maquinaId);
}

public interface IServicoParadas
{
    IReadOnlyList<PeriodoParada> ParadasPendentes(int? maquinaId = null);
    Apontamento? ApontamentoVigente(long periodoParadaId);
    IReadOnlyList<Apontamento> HistoricoDoApontamento(long periodoParadaId);
    Apontamento Classificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
    Apontamento Reclassificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
    ChamadoManutencao? AbrirChamadoSeNecessario(PeriodoParada parada, CausaParada causa);
    IReadOnlyList<Notificacao> NotificarParadasProlongadas();
}

public interface IServicoOrdens
{
    IReadOnlyList<OrdemProducao> Listar(int? linhaId = null);
    int ImportarDoErp(IEnumerable<OrdemProducao> ordensErp);
    OrdemProducao? OrdemEmExecucao(int linhaId);
    ResultadoAbertura Abrir(int ordemId, int usuarioId);
    OrdemProducao Encerrar(int ordemId, int usuarioId);
    OrdemProducao Cancelar(int ordemId, int usuarioId);
    ApontamentoConsolidado Consolidar(int ordemId);
}

public interface IServicoConciliacao
{
    Conciliacao Conciliar(ContagemConferida contagem, decimal? toleranciaPercentual = null);
    Conciliacao Tratar(long conciliacaoId, int usuarioId, string causa);
    IReadOnlyList<Conciliacao> Divergentes();
}

public interface IServicoIndicadores
{
    /// <summary>Calcula sem gravar (usado pela comparação do UC14).</summary>
    ApuracaoIndicador Calcular(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    ApuracaoIndicador Apurar(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    ApuracaoIndicador Recalcular(long apuracaoId);
    IReadOnlyList<ApuracaoIndicador> Historico(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    int ReapurarAfetadas(int maquinaId, DateTime inicio, DateTime fim);
}

// ---------------------------------------------------------------- serviços (TP5)

public interface IServicoMonitoramento
{
    PainelMaquina Situacao(int maquinaId);
    IReadOnlyList<PainelMaquina> VisaoDaLinha(int linhaId);
    IReadOnlyList<PainelMaquina> VisaoGeral();
}

public interface IServicoManutencao
{
    ChamadoManutencao AbrirChamado(int maquinaId, long? periodoParadaId, string sintoma, int criticidade, int usuarioId);
    Intervencao RegistrarAtendimento(int chamadoId, int usuarioId, string diagnostico, string acao, string? pecas);
    ChamadoManutencao Encerrar(int chamadoId, int usuarioId);
    IReadOnlyList<ChamadoManutencao> Chamados(bool somenteAbertos = false);
    IReadOnlyList<Intervencao> Intervencoes(int chamadoId);
    Notificacao EntregarNotificacao(long notificacaoId, bool sucesso);
}

public interface IServicoCorrecoes
{
    IReadOnlyList<PeriodoMaquina> PeriodosDoIntervalo(int maquinaId, DateTime inicio, DateTime fim);
    CorrecaoRetroativa CorrigirOrdemDoPeriodo(long periodoId, int? ordemId, int usuarioId, string justificativa);
    CorrecaoRetroativa CorrigirTurnoDoPeriodo(long periodoId, int? turnoId, int usuarioId, string justificativa);
    CorrecaoRetroativa LancarManual(int maquinaId, DateTime inicio, DateTime fim, EstadoMaquina estado, int usuarioId, string justificativa);
    CorrecaoRetroativa LiberarPeriodoEncerrado(long correcaoId, int usuarioPcpId);
    IReadOnlyList<CorrecaoRetroativa> AguardandoLiberacao();
}

public interface IServicoQualidade
{
    RegistroQualidade Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId);
    IReadOnlyList<RegistroQualidade> DaOrdem(int ordemId);
}

public interface IServicoAnalise
{
    IReadOnlyList<PerdaPorCausa> RankingDeCausas(int? linhaId, DateTime inicio, DateTime fim);
    IReadOnlyList<DivergenciaPorCausa> DivergenciasPorCausa();
    Comparativo Comparar(CriterioComparacao criterio, DateTime inicio, DateTime fim);
}

public interface IServicoCadastros
{
    T Salvar<T>(T entidade, int usuarioId) where T : class, IEntidade;
    IReadOnlyList<T> Listar<T>() where T : class, IEntidade;
}

public interface IServicoRelatorios
{
    byte[] Exportar(TipoRelatorio tipo, DateTime inicio, DateTime fim);
    IReadOnlyList<EntradaHistorico> HistoricoDoEquipamento(int maquinaId);
}
