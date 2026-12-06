using System.Globalization;
using System.Text;

namespace Repositories.Csv;

/// <summary>Acesso tipado aos campos de uma linha pelo nome da coluna. Todo erro vira CampoInvalidoException.</summary>
public sealed class RegistroCsv
{
    private static readonly string[] FormatosData =
        { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm" };

    private readonly LinhaCsv _linha;
    private readonly IReadOnlyDictionary<string, int> _indice;
    private readonly OpcoesCsv _opcoes;

    public RegistroCsv(LinhaCsv linha, IReadOnlyDictionary<string, int> indice, OpcoesCsv? opcoes = null)
    {
        _linha = linha;
        _indice = indice;
        _opcoes = opcoes ?? OpcoesCsv.Padrao;
    }

    public int Numero => _linha.Numero;
    public bool TemColuna(string coluna) => _indice.ContainsKey(coluna);

    public string Bruto(string coluna)
    {
        if (!_indice.TryGetValue(coluna, out var pos)) throw new CampoInvalidoException(coluna, null, "uma coluna do arquivo");
        if (pos >= _linha.Campos.Count) throw new CampoInvalidoException(coluna, null, "presente (a linha tem menos campos)");
        return _linha.Campos[pos];
    }

    public string Texto(string coluna) => Bruto(coluna).Trim();

    public string TextoObrigatorio(string coluna)
    {
        var v = Texto(coluna);
        if (v.Length == 0) throw new CampoInvalidoException(coluna, v, "um texto preenchido");
        return v;
    }

    public string? TextoOpcional(string coluna)
    {
        var v = Texto(coluna);
        return v.Length == 0 ? null : v;
    }

    public int Inteiro(string coluna)
    {
        var v = Texto(coluna);
        if (!int.TryParse(v, NumberStyles.Integer, _opcoes.Cultura, out var r))
            throw new CampoInvalidoException(coluna, v, "um número inteiro");
        return r;
    }

    public int? InteiroOpcional(string coluna) => Texto(coluna).Length == 0 ? null : Inteiro(coluna);

    public long Longo(string coluna)
    {
        var v = Texto(coluna);
        if (!long.TryParse(v, NumberStyles.Integer, _opcoes.Cultura, out var r))
            throw new CampoInvalidoException(coluna, v, "um número inteiro");
        return r;
    }

    public long? LongoOpcional(string coluna) => Texto(coluna).Length == 0 ? null : Longo(coluna);

    public decimal Decimal(string coluna)
    {
        var v = Texto(coluna);
        if (!decimal.TryParse(v, NumberStyles.Number, _opcoes.Cultura, out var r))
            throw new CampoInvalidoException(coluna, v, "um número decimal (ex.: 1.234,56)");
        return r;
    }

    public decimal? DecimalOpcional(string coluna) => Texto(coluna).Length == 0 ? null : Decimal(coluna);

    public DateTime DataHora(string coluna)
    {
        var v = Texto(coluna);
        if (!DateTime.TryParseExact(v, FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var r))
            throw new CampoInvalidoException(coluna, v, "uma data no formato yyyy-MM-dd HH:mm:ss");
        return r;
    }

    public DateTime? DataHoraOpcional(string coluna) => Texto(coluna).Length == 0 ? null : DataHora(coluna);

    public TimeSpan Duracao(string coluna)
    {
        var v = Texto(coluna);
        if (!TimeSpan.TryParse(v, CultureInfo.InvariantCulture, out var r))
            throw new CampoInvalidoException(coluna, v, "uma duração (hh:mm:ss)");
        return r;
    }

    public TimeSpan? DuracaoOpcional(string coluna) => Texto(coluna).Length == 0 ? null : Duracao(coluna);

    public bool Booleano(string coluna)
    {
        var v = Texto(coluna).ToLowerInvariant();
        return v switch
        {
            "1" or "s" or "sim" or "true" or "verdadeiro" or "v" => true,
            "0" or "n" or "nao" or "não" or "false" or "falso" or "f" or "" => false,
            _ => throw new CampoInvalidoException(coluna, v, "um valor lógico (1/0, S/N, sim/não)")
        };
    }

    public T Enumeracao<T>(string coluna) where T : struct, Enum =>
        EnumeracaoOpcional<T>(coluna) ?? throw new CampoInvalidoException(coluna, "", $"um valor de {typeof(T).Name}");

    public T? EnumeracaoOpcional<T>(string coluna) where T : struct, Enum
    {
        var v = Texto(coluna);
        if (v.Length == 0) return null;
        if (v.All(char.IsDigit) || !Enum.TryParse<T>(v, true, out var r) || !Enum.IsDefined(r))
            throw new CampoInvalidoException(coluna, v, $"um valor de {typeof(T).Name} ({string.Join(", ", Enum.GetNames<T>())})");
        return r;
    }

    public object? EnumeracaoOpcional(Type tipo, string coluna)
    {
        var v = Texto(coluna);
        if (v.Length == 0) return null;
        if (v.All(char.IsDigit) || !Enum.TryParse(tipo, v, true, out var r) || !Enum.IsDefined(tipo, r!))
            throw new CampoInvalidoException(coluna, v, $"um valor de {tipo.Name} ({string.Join(", ", Enum.GetNames(tipo))})");
        return r;
    }
}

/// <summary>Formatadores da escrita, simétricos às conversões da leitura.</summary>
public static class FormatoCsv
{
    public static string Logico(bool v) => v ? "1" : "0";
    public static string DataHora(DateTime? v) => v?.ToString(OpcoesCsv.Padrao.FormatoDataHora, CultureInfo.InvariantCulture) ?? "";
    public static string Numero(decimal? v) => v?.ToString(OpcoesCsv.Padrao.Cultura) ?? "";
    public static string Numero(long? v) => v?.ToString(CultureInfo.InvariantCulture) ?? "";
    public static string Duracao(TimeSpan? v) => v?.ToString("c", CultureInfo.InvariantCulture) ?? "";
    public static string Nome(Enum? v) => v?.ToString() ?? "";
}

/// <summary>Contrato de conversão entre linha e entidade.</summary>
public interface IMapeadorCsv<T>
{
    IReadOnlyList<string> Cabecalho { get; }
    T Montar(RegistroCsv registro);
    IReadOnlyList<string?> Desmontar(T item);
}

/// <summary>Combina leitor, escritor e mapeador.</summary>
public sealed class ArquivoCsv<T>
{
    private readonly IMapeadorCsv<T> _mapeador;
    private readonly OpcoesCsv _opcoes;
    private readonly CsvLeitor _leitor;
    private readonly CsvEscritor _escritor;

    public ArquivoCsv(IMapeadorCsv<T> mapeador, OpcoesCsv? opcoes = null)
    {
        _mapeador = mapeador;
        _opcoes = opcoes ?? OpcoesCsv.Padrao;
        _leitor = new CsvLeitor(_opcoes);
        _escritor = new CsvEscritor(_opcoes);
    }

    public ResultadoImportacao<T> ImportarArquivo(string caminho)
    {
        using var r = new StreamReader(caminho, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return Importar(r);
    }

    public ResultadoImportacao<T> Importar(Stream fluxo)
    {
        using var r = new StreamReader(fluxo, Encoding.UTF8, true, leaveOpen: true);
        return Importar(r);
    }

    public ResultadoImportacao<T> ImportarTexto(string texto) => Importar(new StringReader(texto));

    public ResultadoImportacao<T> Importar(TextReader leitor) => Importar(_leitor.Ler(leitor));

    private ResultadoImportacao<T> Importar(IEnumerable<LinhaCsv> linhas)
    {
        var resultado = new ResultadoImportacao<T>();
        IReadOnlyDictionary<string, int>? indice = null;
        foreach (var linha in linhas)
        {
            if (indice is null && _opcoes.PrimeiraLinhaECabecalho)
            {
                indice = MontarIndice(linha.Campos, _mapeador.Cabecalho); // valida uma única vez
                continue;
            }
            indice ??= _mapeador.Cabecalho.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i, StringComparer.OrdinalIgnoreCase);
            try
            {
                resultado.Aceitar(_mapeador.Montar(new RegistroCsv(linha, indice, _opcoes)));
            }
            catch (Exception e) // qualquer exceção numa linha a rejeita, sem interromper as demais
            {
                resultado.Rejeitar(linha.Numero, e.Message, string.Join(_opcoes.Separador, linha.Campos));
            }
        }
        return resultado;
    }

    public static IReadOnlyDictionary<string, int> MontarIndice(IReadOnlyList<string> cabecalho, IEnumerable<string> exigidas)
    {
        var indice = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < cabecalho.Count; i++) indice.TryAdd(cabecalho[i].Trim(), i);
        var ausentes = exigidas.Where(c => !indice.ContainsKey(c)).ToList();
        if (ausentes.Count > 0) throw new CabecalhoInvalidoException(ausentes);
        return indice;
    }

    public void Escrever(TextWriter escritor, IEnumerable<T> itens)
    {
        _escritor.EscreverLinha(escritor, _mapeador.Cabecalho);
        foreach (var item in itens) _escritor.EscreverLinha(escritor, _mapeador.Desmontar(item));
    }

    public void Escrever(Stream fluxo, IEnumerable<T> itens)
    {
        using var w = new StreamWriter(fluxo, new UTF8Encoding(true), leaveOpen: true);
        Escrever(w, itens);
    }

    public void EscreverArquivo(string caminho, IEnumerable<T> itens)
    {
        using var f = File.Create(caminho);
        Escrever(f, itens);
    }

    public byte[] Exportar(IEnumerable<T> itens)
    {
        using var ms = new MemoryStream();
        Escrever(ms, itens);
        return ms.ToArray();
    }
}
