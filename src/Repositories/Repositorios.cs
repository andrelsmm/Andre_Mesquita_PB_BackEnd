using System.Collections;
using System.Text;
using Interfaces;
using Models;
using Repositories.Csv;

namespace Repositories;

/// <summary>Guarda a versão mais recente de cada Id. Thread-safe por bloqueio; as enumerações devolvem uma cópia.</summary>
public class RepositorioMemoria<T> : IRepositorio<T> where T : class, IEntidade
{
    protected readonly object Trava = new();
    private readonly SortedDictionary<long, T> _itens = new();
    private long _ultimoId;

    public int Count { get { lock (Trava) return _itens.Count; } }

    public T? Obter(long id) { lock (Trava) return _itens.GetValueOrDefault(id); }

    public long ProximoId() { lock (Trava) return _ultimoId + 1; }

    public T Adicionar(T entidade)
    {
        lock (Trava)
        {
            if (entidade.Chave == 0) entidade.Chave = ++_ultimoId;
            else if (_itens.ContainsKey(entidade.Chave))
                throw new InvalidOperationException($"{typeof(T).Name} {entidade.Chave} já existe.");
            _ultimoId = Math.Max(_ultimoId, entidade.Chave);
            _itens[entidade.Chave] = entidade;
            AoGravar(entidade);
            return entidade;
        }
    }

    public void Salvar(T entidade)
    {
        lock (Trava)
        {
            if (!_itens.ContainsKey(entidade.Chave)) { Adicionar(entidade); return; }
            _itens[entidade.Chave] = entidade;
            AoGravar(entidade);
        }
    }

    public virtual IReadOnlyList<T> Historico(long id)
    {
        var atual = Obter(id);
        return atual is null ? Array.Empty<T>() : new[] { atual };
    }

    /// <summary>Carga inicial (sem disparar gravação).</summary>
    protected void Carregar(T entidade)
    {
        _itens[entidade.Chave] = entidade;
        _ultimoId = Math.Max(_ultimoId, entidade.Chave);
    }

    protected virtual void AoGravar(T entidade) { }

    public IEnumerator<T> GetEnumerator()
    {
        List<T> copia;
        lock (Trava) copia = _itens.Values.ToList();
        return copia.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// Repositório CSV append-only: cada Adicionar ou Salvar com mudança acrescenta uma linha; salvar sem mudança não grava.
/// Ao abrir, vale a última linha de cada Id; Historico relê o arquivo e devolve todas as versões.
/// </summary>
public class RepositorioCsv<T> : RepositorioMemoria<T> where T : class, IEntidade
{
    private static readonly Encoding Utf8SemBom = new UTF8Encoding(false);
    private readonly string _caminho;
    private readonly IMapeadorCsv<T> _mapeador;
    private readonly OpcoesCsv _opcoes;
    private readonly CsvEscritor _escritor;
    private readonly IReadOnlyList<string> _colunas;
    private readonly Dictionary<long, string> _ultimaLinha = new();

    public string Caminho => _caminho;

    public RepositorioCsv(string caminho, IMapeadorCsv<T> mapeador, OpcoesCsv? opcoes = null)
    {
        _caminho = caminho;
        _mapeador = mapeador;
        _opcoes = opcoes ?? OpcoesCsv.Padrao;
        _escritor = new CsvEscritor(_opcoes);

        if (!File.Exists(caminho) || new FileInfo(caminho).Length == 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(caminho))!);
            _colunas = mapeador.Cabecalho;
            File.WriteAllText(caminho, _escritor.MontarLinha(_colunas) + "\r\n", new UTF8Encoding(true));
            return;
        }

        var (colunas, registros) = LerArquivo();
        _colunas = colunas;
        foreach (var (item, linha) in registros)
        {
            Carregar(item);
            _ultimaLinha[item.Chave] = linha;
        }
    }

    private (IReadOnlyList<string> Colunas, List<(T Item, string Linha)> Registros) LerArquivo()
    {
        using var r = new StreamReader(_caminho, Encoding.UTF8, true);
        var linhas = new CsvLeitor(_opcoes).Ler(r).ToList();
        if (linhas.Count == 0) throw new CabecalhoInvalidoException(_mapeador.Cabecalho.ToList());
        var colunas = linhas[0].Campos.Select(c => c.Trim()).ToList();
        // recusa arquivo a que falte alguma coluna do mapeador
        var indice = ArquivoCsv<T>.MontarIndice(colunas, _mapeador.Cabecalho);
        var registros = new List<(T, string)>();
        foreach (var l in linhas.Skip(1))
        {
            T item;
            try { item = _mapeador.Montar(new RegistroCsv(l, indice, _opcoes)); }
            catch (Exception e) { throw new InvalidDataException($"{Path.GetFileName(_caminho)}, linha {l.Numero}: {e.Message}", e); }
            registros.Add((item, _escritor.MontarLinha(l.Campos)));
        }
        return (colunas, registros);
    }

    protected override void AoGravar(T entidade)
    {
        var valores = _mapeador.Cabecalho.Zip(_mapeador.Desmontar(entidade))
            .ToDictionary(x => x.First, x => x.Second, StringComparer.OrdinalIgnoreCase);
        // escreve na ordem de colunas do arquivo existente
        var linha = _escritor.MontarLinha(_colunas.Select(c => valores.GetValueOrDefault(c) ?? ""));
        if (_ultimaLinha.TryGetValue(entidade.Chave, out var anterior) && anterior == linha) return; // sem mudança
        File.AppendAllText(_caminho, linha + "\r\n", Utf8SemBom);
        _ultimaLinha[entidade.Chave] = linha;
    }

    public override IReadOnlyList<T> Historico(long id)
    {
        lock (Trava) return LerArquivo().Registros.Where(x => x.Item.Chave == id).Select(x => x.Item).ToList();
    }
}
