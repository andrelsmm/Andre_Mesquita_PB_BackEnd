using System.Reflection;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;

namespace Repositories.Csv.Mapeadores;

public sealed class MapeadorMaquina : IMapeadorCsv<Maquina>
{
    public IReadOnlyList<string> Cabecalho { get; } = new[] { "id", "codigo", "nome", "linhaId", "posicaoNaLinha", "ativa" };

    public Maquina Montar(RegistroCsv r)
    {
        var m = new Maquina
        {
            Id = r.Inteiro("id"), Codigo = r.TextoObrigatorio("codigo"), Nome = r.TextoObrigatorio("nome"),
            LinhaId = r.Inteiro("linhaId"), PosicaoNaLinha = r.Inteiro("posicaoNaLinha"), Ativa = r.Booleano("ativa")
        };
        if (m.PosicaoNaLinha < 1) throw new CampoInvalidoException("posicaoNaLinha", m.PosicaoNaLinha.ToString(), "maior ou igual a 1");
        return m;
    }

    public IReadOnlyList<string?> Desmontar(Maquina m) => new[]
    {
        m.Id.ToString(), m.Codigo, m.Nome, m.LinhaId.ToString(), m.PosicaoNaLinha.ToString(), FormatoCsv.Logico(m.Ativa)
    };
}

public sealed class MapeadorCausaParada : IMapeadorCsv<CausaParada>
{
    public IReadOnlyList<string> Cabecalho { get; } =
        new[] { "id", "codigo", "descricao", "categoria", "planejada", "exigeObservacao", "abreChamadoAutomatico", "ativa" };

    public CausaParada Montar(RegistroCsv r) => new()
    {
        Id = r.Inteiro("id"), Codigo = r.TextoObrigatorio("codigo"), Descricao = r.TextoObrigatorio("descricao"),
        Categoria = r.Enumeracao<CategoriaCausa>("categoria"), Planejada = r.Booleano("planejada"),
        ExigeObservacao = r.Booleano("exigeObservacao"), AbreChamadoAutomatico = r.Booleano("abreChamadoAutomatico"),
        Ativa = r.Booleano("ativa")
    };

    public IReadOnlyList<string?> Desmontar(CausaParada c) => new[]
    {
        c.Id.ToString(), c.Codigo, c.Descricao, FormatoCsv.Nome(c.Categoria), FormatoCsv.Logico(c.Planejada),
        FormatoCsv.Logico(c.ExigeObservacao), FormatoCsv.Logico(c.AbreChamadoAutomatico), FormatoCsv.Logico(c.Ativa)
    };
}

public sealed class MapeadorOrdemProducao : IMapeadorCsv<OrdemProducao>
{
    public IReadOnlyList<string> Cabecalho { get; } = new[]
        { "id", "numero", "produtoId", "linhaId", "quantidadePrevista", "abertura", "encerramento", "situacao", "enviadaAoErp" };

    public OrdemProducao Montar(RegistroCsv r)
    {
        var o = new OrdemProducao
        {
            Id = r.Inteiro("id"), Numero = r.TextoObrigatorio("numero"), ProdutoId = r.Inteiro("produtoId"),
            LinhaId = r.Inteiro("linhaId"), QuantidadePrevista = r.Inteiro("quantidadePrevista"),
            Abertura = r.DataHoraOpcional("abertura"), Encerramento = r.DataHoraOpcional("encerramento"),
            Situacao = r.Enumeracao<SituacaoOrdem>("situacao"), EnviadaAoErp = r.Booleano("enviadaAoErp")
        };
        if (o.QuantidadePrevista <= 0)
            throw new CampoInvalidoException("quantidadePrevista", o.QuantidadePrevista.ToString(), "maior que zero");
        if (o.Abertura is not null && o.Encerramento < o.Abertura)
            throw new CampoInvalidoException("encerramento", FormatoCsv.DataHora(o.Encerramento), "posterior à abertura");
        return o;
    }

    public IReadOnlyList<string?> Desmontar(OrdemProducao o) => new[]
    {
        o.Id.ToString(), o.Numero, o.ProdutoId.ToString(), o.LinhaId.ToString(), o.QuantidadePrevista.ToString(),
        FormatoCsv.DataHora(o.Abertura), FormatoCsv.DataHora(o.Encerramento), FormatoCsv.Nome(o.Situacao),
        FormatoCsv.Logico(o.EnviadaAoErp)
    };
}

public sealed class MapeadorEventoColeta : IMapeadorCsv<EventoColeta>
{
    public IReadOnlyList<string> Cabecalho { get; } = new[]
    {
        "id", "dispositivoId", "sequencia", "instanteOrigem", "instanteRecepcao", "tipo", "estadoInformado",
        "contadorAcumulado", "situacao", "periodoMaquinaId"
    };

    private static readonly TimeSpan ToleranciaRelogio = TimeSpan.FromMinutes(5);

    public EventoColeta Montar(RegistroCsv r)
    {
        var e = new EventoColeta
        {
            Id = r.Longo("id"), DispositivoId = r.Inteiro("dispositivoId"), Sequencia = r.Longo("sequencia"),
            InstanteOrigem = r.DataHora("instanteOrigem"), InstanteRecepcao = r.DataHora("instanteRecepcao"),
            Tipo = r.Enumeracao<TipoEvento>("tipo"), EstadoInformado = r.EnumeracaoOpcional<EstadoMaquina>("estadoInformado"),
            ContadorAcumulado = r.LongoOpcional("contadorAcumulado"), Situacao = r.Enumeracao<SituacaoEvento>("situacao"),
            PeriodoMaquinaId = r.TemColuna("periodoMaquinaId") ? r.LongoOpcional("periodoMaquinaId") : null
        };
        // Regras de consistência do UC01: o conteúdo esperado depende do tipo.
        if (e.Tipo == TipoEvento.MudancaEstado && e.EstadoInformado is null)
            throw new CampoInvalidoException("estadoInformado", null, "obrigatório quando tipo = MudancaEstado");
        if (e.Tipo == TipoEvento.Contagem && e.ContadorAcumulado is null)
            throw new CampoInvalidoException("contadorAcumulado", null, "obrigatório quando tipo = Contagem");
        // Evento incorporado não pode vir "do futuro" além da tolerância de relógio (5 min); o retido (UC01 E3) é justamente esse caso.
        if (e.Situacao == SituacaoEvento.Incorporado && e.InstanteOrigem - e.InstanteRecepcao > ToleranciaRelogio)
            throw new CampoInvalidoException("instanteRecepcao", FormatoCsv.DataHora(e.InstanteRecepcao),
                "posterior ao instante de origem (menos a tolerância de 5 min) em evento incorporado");
        return e;
    }

    public IReadOnlyList<string?> Desmontar(EventoColeta e) => new[]
    {
        e.Id.ToString(), e.DispositivoId.ToString(), e.Sequencia.ToString(), FormatoCsv.DataHora(e.InstanteOrigem),
        FormatoCsv.DataHora(e.InstanteRecepcao), FormatoCsv.Nome(e.Tipo), FormatoCsv.Nome(e.EstadoInformado),
        FormatoCsv.Numero(e.ContadorAcumulado), FormatoCsv.Nome(e.Situacao), FormatoCsv.Numero(e.PeriodoMaquinaId)
    };
}

/// <summary>Leitura e escrita de propriedades simples por reflexão (base dos mapeadores genéricos).</summary>
internal static class Reflexao
{
    private static readonly HashSet<Type> Simples = new()
    {
        typeof(string), typeof(int), typeof(long), typeof(decimal), typeof(bool), typeof(DateTime), typeof(TimeSpan)
    };

    public static bool EhSimples(Type t)
    {
        var b = Nullable.GetUnderlyingType(t) ?? t;
        return Simples.Contains(b) || b.IsEnum;
    }

    public static IReadOnlyList<PropertyInfo> Propriedades(Type tipo, bool somenteDeclaradas = false)
    {
        var flags = BindingFlags.Public | BindingFlags.Instance | (somenteDeclaradas ? BindingFlags.DeclaredOnly : 0);
        var props = tipo.GetProperties(flags)
            .Where(p => p.CanRead && p.CanWrite && p.SetMethod!.IsPublic && EhSimples(p.PropertyType)).ToList();
        // id primeiro; depois as propriedades da classe base antes das da subclasse
        return props.OrderBy(p => p.Name == "Id" ? 0 : 1).ThenBy(p => Profundidade(p.DeclaringType!)).ThenBy(p => p.MetadataToken).ToList();
    }

    private static int Profundidade(Type t) { var n = 0; while (t.BaseType is not null) { n++; t = t.BaseType; } return n; }

    public static string Coluna(PropertyInfo p) => char.ToLowerInvariant(p.Name[0]) + p.Name[1..];

    public static object? Ler(RegistroCsv r, PropertyInfo p)
    {
        var c = Coluna(p);
        var t = p.PropertyType;
        var nulo = Nullable.GetUnderlyingType(t) is not null || (!t.IsValueType && IsNullableRef(p));
        var b = Nullable.GetUnderlyingType(t) ?? t;
        if (b == typeof(string)) return nulo ? r.TextoOpcional(c) : r.Texto(c);
        if (b == typeof(int)) return nulo ? r.InteiroOpcional(c) : r.Inteiro(c);
        if (b == typeof(long)) return nulo ? r.LongoOpcional(c) : r.Longo(c);
        if (b == typeof(decimal)) return nulo ? r.DecimalOpcional(c) : r.Decimal(c);
        if (b == typeof(bool)) return r.Booleano(c);
        if (b == typeof(DateTime)) return nulo ? r.DataHoraOpcional(c) : r.DataHora(c);
        if (b == typeof(TimeSpan)) return nulo ? r.DuracaoOpcional(c) : r.Duracao(c);
        if (b.IsEnum)
        {
            var v = r.EnumeracaoOpcional(b, c);
            if (v is null && !nulo) throw new CampoInvalidoException(c, "", $"um valor de {b.Name}");
            return v;
        }
        throw new NotSupportedException(t.Name);
    }

    private static readonly NullabilityInfoContext Nulabilidade = new();
    private static bool IsNullableRef(PropertyInfo p)
    {
        lock (Nulabilidade) return Nulabilidade.Create(p).WriteState == NullabilityState.Nullable;
    }

    public static string? Escrever(object item, PropertyInfo p) => p.GetValue(item) switch
    {
        null => "",
        string s => s,
        bool b => FormatoCsv.Logico(b),
        DateTime d => FormatoCsv.DataHora(d),
        TimeSpan ts => FormatoCsv.Duracao(ts),
        decimal m => FormatoCsv.Numero(m),
        int i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
        long l => l.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Enum e => e.ToString(),
        var o => o.ToString()
    };
}

/// <summary>Usa as propriedades públicas simples (get e set) e nomeia as colunas em camelCase.</summary>
public sealed class MapeadorReflexao<T> : IMapeadorCsv<T> where T : class, new()
{
    private readonly IReadOnlyList<PropertyInfo> _props = Reflexao.Propriedades(typeof(T));
    public IReadOnlyList<string> Cabecalho => _props.Select(Reflexao.Coluna).ToList();

    public T Montar(RegistroCsv r)
    {
        var item = new T();
        foreach (var p in _props) p.SetValue(item, Reflexao.Ler(r, p));
        return item;
    }

    public IReadOnlyList<string?> Desmontar(T item) => _props.Select(p => Reflexao.Escrever(item, p)).ToList();
}

/// <summary>Grava os três tipos de período num só arquivo (periodos.csv), distinguidos pela coluna tipo.</summary>
public sealed class MapeadorPeriodo : IMapeadorCsv<PeriodoMaquina>
{
    private static readonly Dictionary<string, Type> Tipos = new()
    {
        ["Producao"] = typeof(PeriodoProducao), ["Parada"] = typeof(PeriodoParada), ["Preparacao"] = typeof(PeriodoPreparacao)
    };

    private readonly IReadOnlyList<PropertyInfo> _base = Reflexao.Propriedades(typeof(PeriodoMaquina));
    private readonly Dictionary<Type, IReadOnlyList<PropertyInfo>> _proprias =
        Tipos.Values.ToDictionary(t => t, t => Reflexao.Propriedades(t, somenteDeclaradas: true));

    public IReadOnlyList<string> Cabecalho =>
        new[] { "tipo" }.Concat(_base.Select(Reflexao.Coluna))
            .Concat(Tipos.Values.SelectMany(t => _proprias[t]).Select(Reflexao.Coluna)).ToList();

    public PeriodoMaquina Montar(RegistroCsv r)
    {
        var nome = r.TextoObrigatorio("tipo");
        if (!Tipos.TryGetValue(nome, out var tipo)) throw new CampoInvalidoException("tipo", nome, "Producao, Parada ou Preparacao");
        var p = (PeriodoMaquina)Activator.CreateInstance(tipo)!;
        foreach (var prop in _base.Concat(_proprias[tipo])) prop.SetValue(p, Reflexao.Ler(r, prop));
        return p;
    }

    public IReadOnlyList<string?> Desmontar(PeriodoMaquina p)
    {
        var tipo = p.GetType();
        var valores = new List<string?> { Tipos.First(kv => kv.Value == tipo).Key };
        valores.AddRange(_base.Select(prop => Reflexao.Escrever(p, prop)));
        foreach (var t in Tipos.Values)
            valores.AddRange(_proprias[t].Select(prop => t == tipo ? Reflexao.Escrever(p, prop) : ""));
        return valores;
    }
}
