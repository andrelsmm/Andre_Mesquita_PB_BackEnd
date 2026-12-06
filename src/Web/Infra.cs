using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Models;

namespace Web;

/// <summary>Localiza a pasta de exemplos dados/ (configuração PastaDados ou busca ascendente) e define o banco.</summary>
public sealed record PastaDados(string Dados, string Banco)
{
    public static PastaDados Resolver(IConfiguration config, string raiz)
    {
        var dados = config["PastaDados"];
        if (string.IsNullOrWhiteSpace(dados))
        {
            var dir = new DirectoryInfo(raiz);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "dados", "maquinas.csv"))) dir = dir.Parent;
            dados = dir is null ? Path.Combine(raiz, "dados") : Path.Combine(dir.FullName, "dados");
        }
        var banco = config["PastaBanco"];
        if (string.IsNullOrWhiteSpace(banco)) banco = Path.Combine(dados, "banco");
        return new PastaDados(Path.GetFullPath(dados), Path.GetFullPath(banco));
    }
}

/// <summary>Converte violações de regra em ProblemDetails: 403 (perfil), 404 (recurso) e 422 (regra).</summary>
public sealed class FiltroDeErros : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (status, titulo) = context.Exception switch
        {
            PermissaoNegadaException => (StatusCodes.Status403Forbidden, "Perfil sem permissão"),
            RecursoNaoEncontradoException => (StatusCodes.Status404NotFound, "Recurso não encontrado"),
            RegraDeNegocioException => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio violada"),
            _ => (0, "")
        };
        if (status == 0) return;
        context.Result = new ObjectResult(new ProblemDetails { Status = status, Title = titulo, Detail = context.Exception.Message })
            { StatusCode = status };
        context.ExceptionHandled = true;
    }
}

/// <summary>Formatação usada nas páginas.</summary>
public static class Fmt
{
    private static readonly CultureInfo Br = new Func<CultureInfo>(() =>
    {
        var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        c.NumberFormat.NumberDecimalSeparator = ",";
        c.NumberFormat.NumberGroupSeparator = ".";
        return c;
    })();

    public static string Data(DateTime? d) => d?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? "-";
    public static string Hora(DateTime? d) => d?.ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture) ?? "-";
    public static string Iso(DateTime d) => d.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    public static string Duracao(TimeSpan? t)
    {
        if (t is null) return "em andamento";
        var v = t.Value;
        if (v.TotalMinutes < 1) return $"{v.TotalSeconds:0}s";
        if (v.TotalHours < 1) return $"{(int)v.TotalMinutes}min {v.Seconds:00}s";
        return $"{(int)v.TotalHours}h {v.Minutes:00}min";
    }

    public static string Pct(decimal? v) => v is null ? "-" : (v.Value * 100).ToString("0.0", Br) + "%";
    public static string Num(decimal? v) => v?.ToString("0.#", Br) ?? "-";
}
