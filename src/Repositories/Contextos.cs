using Interfaces;
using Models;
using Models.Analise;
using Models.Cadastro;
using Models.Calendario;
using Models.Manutencao;
using Models.Operacao;
using Models.Qualidade;
using Repositories.Csv;
using Repositories.Csv.Mapeadores;

namespace Repositories;

/// <summary>Base comum dos contextos: os repositórios e a reconstituição das relações em memória.</summary>
public abstract class ContextoDadosBase : IContextoDados
{
    private readonly Dictionary<Type, object> _porTipo = new();

    protected abstract IRepositorio<T> Criar<T>(string arquivo, IMapeadorCsv<T> mapeador) where T : class, IEntidade;

    private IRepositorio<T> R<T>(string arquivo, IMapeadorCsv<T>? mapeador = null) where T : class, IEntidade, new()
    {
        var repo = Criar(arquivo, mapeador ?? new MapeadorReflexao<T>());
        _porTipo[typeof(T)] = repo;
        return repo;
    }

    protected void Inicializar()
    {
        Linhas = R<Linha>("linhas");
        Maquinas = R("maquinas", new MapeadorMaquina());
        Dispositivos = R<DispositivoColeta>("dispositivos");
        Produtos = R<Produto>("produtos");
        TemposCiclo = R<TempoCiclo>("tempos-ciclo");
        Causas = R("causas", new MapeadorCausaParada());
        Usuarios = R<Usuario>("usuarios");
        Turnos = R<Turno>("turnos");
        ParadasProgramadas = R<ParadaProgramada>("paradas-programadas");
        Eventos = R("eventos", new MapeadorEventoColeta());
        Periodos = Criar("periodos", new MapeadorPeriodo());
        _porTipo[typeof(PeriodoMaquina)] = Periodos;
        Ordens = R("ordens", new MapeadorOrdemProducao());
        Apontamentos = R<Apontamento>("apontamentos");
        Correcoes = R<CorrecaoRetroativa>("correcoes");
        RegistrosQualidade = R<RegistroQualidade>("registros-qualidade");
        ContagensConferidas = R<ContagemConferida>("contagens-conferidas");
        Conciliacoes = R<Conciliacao>("conciliacoes");
        Chamados = R<ChamadoManutencao>("chamados");
        Intervencoes = R<Intervencao>("intervencoes");
        Notificacoes = R<Notificacao>("notificacoes");
        Apuracoes = R<ApuracaoIndicador>("apuracoes");
        ReconstituirRelacoes();
    }

    public IRepositorio<Linha> Linhas { get; private set; } = null!;
    public IRepositorio<Maquina> Maquinas { get; private set; } = null!;
    public IRepositorio<DispositivoColeta> Dispositivos { get; private set; } = null!;
    public IRepositorio<Produto> Produtos { get; private set; } = null!;
    public IRepositorio<TempoCiclo> TemposCiclo { get; private set; } = null!;
    public IRepositorio<CausaParada> Causas { get; private set; } = null!;
    public IRepositorio<Usuario> Usuarios { get; private set; } = null!;
    public IRepositorio<Turno> Turnos { get; private set; } = null!;
    public IRepositorio<ParadaProgramada> ParadasProgramadas { get; private set; } = null!;
    public IRepositorio<EventoColeta> Eventos { get; private set; } = null!;
    public IRepositorio<PeriodoMaquina> Periodos { get; private set; } = null!;
    public IRepositorio<OrdemProducao> Ordens { get; private set; } = null!;
    public IRepositorio<Apontamento> Apontamentos { get; private set; } = null!;
    public IRepositorio<CorrecaoRetroativa> Correcoes { get; private set; } = null!;
    public IRepositorio<RegistroQualidade> RegistrosQualidade { get; private set; } = null!;
    public IRepositorio<ContagemConferida> ContagensConferidas { get; private set; } = null!;
    public IRepositorio<Conciliacao> Conciliacoes { get; private set; } = null!;
    public IRepositorio<ChamadoManutencao> Chamados { get; private set; } = null!;
    public IRepositorio<Intervencao> Intervencoes { get; private set; } = null!;
    public IRepositorio<Notificacao> Notificacoes { get; private set; } = null!;
    public IRepositorio<ApuracaoIndicador> Apuracoes { get; private set; } = null!;

    public IRepositorio<T> Repositorio<T>() where T : class, IEntidade =>
        _porTipo.TryGetValue(typeof(T), out var r) ? (IRepositorio<T>)r
            : throw new NotSupportedException($"Sem repositório para {typeof(T).Name}.");

    public void ReconstituirRelacoes()
    {
        foreach (var l in Linhas)
        {
            l.Maquinas.Clear();
            l.Maquinas.AddRange(Maquinas.Where(m => m.LinhaId == l.Id).OrderBy(m => m.PosicaoNaLinha));
        }
        var producao = Periodos.OfType<PeriodoProducao>().Where(p => p.Vigente && p.OrdemProducaoId is not null)
            .ToLookup(p => p.OrdemProducaoId!.Value);
        foreach (var o in Ordens)
        {
            o.PeriodosProducao.Clear();
            o.PeriodosProducao.AddRange(producao[o.Id].OrderBy(p => p.Inicio));
        }
    }
}

/// <summary>Todos os repositórios em memória (testes).</summary>
public sealed class ContextoDadosMemoria : ContextoDadosBase
{
    public ContextoDadosMemoria() => Inicializar();
    protected override IRepositorio<T> Criar<T>(string arquivo, IMapeadorCsv<T> mapeador) => new RepositorioMemoria<T>();
}

/// <summary>Um arquivo CSV por coleção na pasta indicada (o "banco").</summary>
public sealed class ContextoDadosCsv : ContextoDadosBase
{
    public string Pasta { get; }

    public ContextoDadosCsv(string pasta)
    {
        Pasta = pasta;
        Directory.CreateDirectory(pasta);
        Inicializar();
    }

    protected override IRepositorio<T> Criar<T>(string arquivo, IMapeadorCsv<T> mapeador) =>
        new RepositorioCsv<T>(Path.Combine(Pasta, arquivo + ".csv"), mapeador);
}

/// <summary>Copia os CSV de exemplo para a pasta do banco se ela ainda não existir.</summary>
public static class PreparadorBanco
{
    public static bool Preparar(string pastaDados, string pastaBanco)
    {
        if (Directory.Exists(pastaBanco) && Directory.EnumerateFiles(pastaBanco, "*.csv").Any()) return false;
        Directory.CreateDirectory(pastaBanco);
        foreach (var arquivo in Directory.EnumerateFiles(pastaDados, "*.csv"))
            File.Copy(arquivo, Path.Combine(pastaBanco, Path.GetFileName(arquivo)), overwrite: false);
        return true;
    }
}

/// <summary>Validação de arquivos enviados pelo site (/Importar). Devolve o resumo e os itens aceitos.</summary>
public sealed class ImportadorCsv
{
    public static readonly IReadOnlyDictionary<string, string> Tipos = new Dictionary<string, string>
    {
        ["maquinas"] = "máquinas", ["causas"] = "causas de parada", ["ordens"] = "ordens de produção", ["eventos"] = "eventos de coleta"
    };

    public sealed record Resumo(int Aceitas, int Total, decimal Percentual, IReadOnlyList<LinhaRejeitada> Rejeitadas,
        IReadOnlyList<object> Aceitos);

    public Resumo Validar(string tipo, Stream arquivo) => tipo switch
    {
        "maquinas" => Resumir(new ArquivoCsv<Maquina>(new MapeadorMaquina()).Importar(arquivo)),
        "causas" => Resumir(new ArquivoCsv<CausaParada>(new MapeadorCausaParada()).Importar(arquivo)),
        "ordens" => Resumir(new ArquivoCsv<OrdemProducao>(new MapeadorOrdemProducao()).Importar(arquivo)),
        "eventos" => Resumir(new ArquivoCsv<EventoColeta>(new MapeadorEventoColeta()).Importar(arquivo)),
        _ => throw new ArgumentException($"Tipo de arquivo desconhecido: {tipo}")
    };

    private static Resumo Resumir<T>(ResultadoImportacao<T> r) where T : class =>
        new(r.Aceitos.Count, r.TotalLidas, r.PercentualAproveitado, r.Rejeitadas, r.Aceitos.Cast<object>().ToList());
}
