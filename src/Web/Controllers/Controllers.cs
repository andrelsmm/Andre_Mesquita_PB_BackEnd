using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Qualidade;
using Models.Requisicoes;
using Web.Pages;

namespace Web.Controllers;

// Prefixo /api. Não há autenticação nesta etapa: o usuarioId vai no corpo e o serviço confere o perfil (RN10).

[ApiController, Route("api/coleta")]
public sealed class ColetaController(IServicoColeta coleta) : ControllerBase
{
    /// <summary>UC01: recebe um lote de eventos do dispositivo.</summary>
    [HttpPost("{dispositivoId:int}/eventos")]
    public IActionResult Receber(int dispositivoId, [FromBody] List<EventoRequisicao> lote) =>
        Ok(coleta.ReceberLote(dispositivoId, lote.Select(e => new EventoColeta
        {
            Sequencia = e.Sequencia, InstanteOrigem = e.InstanteOrigem, Tipo = e.Tipo,
            EstadoInformado = e.EstadoInformado, ContadorAcumulado = e.ContadorAcumulado
        })));

    [HttpGet("sem-coleta")]
    public IActionResult SemColeta() => Ok(coleta.DispositivosSemColeta());
}

[ApiController, Route("api/paradas")]
public sealed class ParadasController(IServicoParadas paradas) : ControllerBase
{
    [HttpGet("pendentes")] public IActionResult Pendentes(int? maquinaId) => Ok(paradas.ParadasPendentes(maquinaId));

    [HttpPost("{id:long}/classificacao")]
    public IActionResult Classificar(long id, ClassificacaoRequisicao r) => Ok(paradas.Classificar(id, r.CausaId, r.UsuarioId, r.Observacao));

    [HttpPut("{id:long}/classificacao")]
    public IActionResult Reclassificar(long id, ClassificacaoRequisicao r) => Ok(paradas.Reclassificar(id, r.CausaId, r.UsuarioId, r.Observacao));

    [HttpGet("{id:long}/apontamentos")] public IActionResult Historico(long id) => Ok(paradas.HistoricoDoApontamento(id));

    [HttpPost("notificacoes-prolongadas")] public IActionResult Notificar() => Ok(paradas.NotificarParadasProlongadas());
}

[ApiController, Route("api/ordens")]
public sealed class OrdensController(IServicoOrdens ordens, IServicoQualidade qualidade) : ControllerBase
{
    [HttpGet] public IActionResult Listar(int? linhaId) => Ok(ordens.Listar(linhaId));
    [HttpPost("{id:int}/abertura")] public IActionResult Abrir(int id, UsuarioRequisicao r) => Ok(ordens.Abrir(id, r.UsuarioId));
    [HttpPost("{id:int}/encerramento")] public IActionResult Encerrar(int id, UsuarioRequisicao r) => Ok(ordens.Encerrar(id, r.UsuarioId));
    [HttpGet("{id:int}/consolidado")] public IActionResult Consolidado(int id) => Ok(ordens.Consolidar(id));

    /// <summary>UC10: refugo e retrabalho da ordem.</summary>
    [HttpPost("{id:int}/registros-qualidade")]
    public IActionResult RegistrarQualidade(int id, RegistroQualidadeRequisicao r) =>
        Ok(qualidade.Registrar(id, r.Tipo, r.Quantidade, r.Motivo, r.UsuarioId));

    [HttpGet("{id:int}/registros-qualidade")] public IActionResult RegistrosQualidade(int id) => Ok(qualidade.DaOrdem(id));
}

[ApiController, Route("api/conciliacoes")]
public sealed class ConciliacoesController(IServicoConciliacao conciliacao) : ControllerBase
{
    [HttpPost]
    public IActionResult Conciliar(ContagemRequisicao r) => Ok(conciliacao.Conciliar(new ContagemConferida
    {
        OrdemProducaoId = r.OrdemProducaoId, PeriodoInicio = r.PeriodoInicio, PeriodoFim = r.PeriodoFim,
        QuantidadeAprovada = r.QuantidadeAprovada, QuantidadeRefugada = r.QuantidadeRefugada,
        QuantidadeRetrabalhada = r.QuantidadeRetrabalhada
    }, r.ToleranciaPercentual));

    [HttpPost("{id:long}/tratamento")] public IActionResult Tratar(long id, TratamentoRequisicao r) => Ok(conciliacao.Tratar(id, r.UsuarioId, r.Causa));
    [HttpGet("divergentes")] public IActionResult Divergentes() => Ok(conciliacao.Divergentes());
}

[ApiController, Route("api/indicadores")]
public sealed class IndicadoresController(IServicoIndicadores indicadores) : ControllerBase
{
    [HttpPost("apuracoes")]
    public IActionResult Apurar(ApuracaoRequisicao r) => Ok(indicadores.Apurar(r.MaquinaId, r.Inicio, r.Fim, r.TurnoId, r.OrdemProducaoId));

    [HttpPost("apuracoes/{id:long}/recalculo")] public IActionResult Recalcular(long id) => Ok(indicadores.Recalcular(id));

    [HttpGet("historico")]
    public IActionResult Historico(int maquinaId, DateTime inicio, DateTime fim, int? turnoId, int? ordemProducaoId) =>
        Ok(indicadores.Historico(maquinaId, inicio, fim, turnoId, ordemProducaoId));
}

// ------------------------------------------------------------------ TP5

[ApiController, Route("api/monitoramento")]
public sealed class MonitoramentoController(IServicoMonitoramento monitoramento) : ControllerBase
{
    [HttpGet] public IActionResult Geral() => Ok(monitoramento.VisaoGeral());
    [HttpGet("linhas/{id:int}")] public IActionResult Linha(int id) => Ok(monitoramento.VisaoDaLinha(id));
    [HttpGet("maquinas/{id:int}")] public IActionResult Maquina(int id) => Ok(monitoramento.Situacao(id));
}

[ApiController, Route("api")]
public sealed class ManutencaoController(IServicoManutencao manutencao, IServicoRelatorios relatorios) : ControllerBase
{
    [HttpGet("chamados")] public IActionResult Chamados(bool abertos = false) => Ok(manutencao.Chamados(abertos));

    [HttpPost("chamados")]
    public IActionResult Abrir(ChamadoRequisicao r) => Ok(manutencao.AbrirChamado(r.MaquinaId, r.PeriodoParadaId, r.Sintoma, r.Criticidade, r.UsuarioId));

    [HttpPost("chamados/{id:int}/intervencoes")]
    public IActionResult Atender(int id, AtendimentoRequisicao r) =>
        Ok(manutencao.RegistrarAtendimento(id, r.UsuarioId, r.Diagnostico, r.AcaoRealizada, r.PecasSubstituidas));

    [HttpGet("chamados/{id:int}/intervencoes")] public IActionResult Intervencoes(int id) => Ok(manutencao.Intervencoes(id));
    [HttpPost("chamados/{id:int}/encerramento")] public IActionResult Encerrar(int id, UsuarioRequisicao r) => Ok(manutencao.Encerrar(id, r.UsuarioId));
    [HttpPost("notificacoes/{id:long}/entrega")] public IActionResult Entrega(long id, bool sucesso = true) => Ok(manutencao.EntregarNotificacao(id, sucesso));

    /// <summary>UC18: histórico do equipamento.</summary>
    [HttpGet("maquinas/{id:int}/historico")] public IActionResult Historico(int id) => Ok(relatorios.HistoricoDoEquipamento(id));
}

[ApiController, Route("api/correcoes")]
public sealed class CorrecoesController(IServicoCorrecoes correcoes) : ControllerBase
{
    [HttpGet("periodos")]
    public IActionResult Periodos(int maquinaId, DateTime inicio, DateTime fim) =>
        Ok(correcoes.PeriodosDoIntervalo(maquinaId, inicio, fim).Cast<object>()); // object: serializa o tipo concreto

    [HttpPost("periodos/{id:long}/ordem")]
    public IActionResult Ordem(long id, CorrecaoOrdemRequisicao r) => Ok(correcoes.CorrigirOrdemDoPeriodo(id, r.OrdemProducaoId, r.UsuarioId, r.Justificativa));

    [HttpPost("periodos/{id:long}/turno")]
    public IActionResult Turno(long id, CorrecaoTurnoRequisicao r) => Ok(correcoes.CorrigirTurnoDoPeriodo(id, r.TurnoId, r.UsuarioId, r.Justificativa));

    [HttpPost("lancamentos")]
    public IActionResult Lancar(LancamentoManualRequisicao r) =>
        Ok(correcoes.LancarManual(r.MaquinaId, r.Inicio, r.Fim, r.Estado, r.UsuarioId, r.Justificativa));

    [HttpPost("{id:long}/liberacao")] public IActionResult Liberar(long id, UsuarioRequisicao r) => Ok(correcoes.LiberarPeriodoEncerrado(id, r.UsuarioId));
    [HttpGet("pendentes")] public IActionResult Pendentes() => Ok(correcoes.AguardandoLiberacao());
}

[ApiController, Route("api/analise")]
public sealed class AnaliseController(IServicoAnalise analise) : ControllerBase
{
    [HttpGet("causas")] public IActionResult Causas(int? linhaId, DateTime inicio, DateTime fim) => Ok(analise.RankingDeCausas(linhaId, inicio, fim));
    [HttpGet("comparativo")] public IActionResult Comparar(CriterioComparacao criterio, DateTime inicio, DateTime fim) => Ok(analise.Comparar(criterio, inicio, fim));
    [HttpGet("divergencias")] public IActionResult Divergencias() => Ok(analise.DivergenciasPorCausa());
}

[ApiController, Route("api/relatorios")]
public sealed class RelatoriosController(IServicoRelatorios relatorios) : ControllerBase
{
    /// <summary>UC17: relatório exportado em CSV.</summary>
    [HttpGet("{tipo}")]
    public IActionResult Exportar(TipoRelatorio tipo, DateTime inicio, DateTime fim) =>
        File(relatorios.Exportar(tipo, inicio, fim), "text/csv", $"{tipo.ToString().ToLowerInvariant()}.csv");
}

[ApiController, Route("api/cadastros")]
public sealed class CadastrosController(IServicoCadastros cadastros) : ControllerBase
{
    [HttpGet("{tipo}")]
    public IActionResult Listar(string tipo) => Ok(Invocar(nameof(IServicoCadastros.Listar), TiposCadastro.Tipo(tipo)));

    /// <summary>UC15/UC16: inclui ou altera (com Id) uma entidade de cadastro; exige perfil PCP.</summary>
    [HttpPost("{tipo}")]
    public IActionResult Salvar(string tipo, int usuarioId, [FromBody] JsonElement corpo)
    {
        var t = TiposCadastro.Tipo(tipo);
        var opcoes = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        var entidade = corpo.Deserialize(t, opcoes) ?? throw new RegraDeNegocioException("Corpo vazio.");
        return Ok(Invocar(nameof(IServicoCadastros.Salvar), t, entidade, usuarioId));
    }

    private object? Invocar(string metodo, Type tipo, params object[] args)
    {
        try { return typeof(IServicoCadastros).GetMethod(metodo)!.MakeGenericMethod(tipo).Invoke(cadastros, args.Length == 0 ? null : args); }
        catch (TargetInvocationException e) when (e.InnerException is not null) { throw e.InnerException; }
    }
}
