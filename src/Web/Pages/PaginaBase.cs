using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Interfaces;
using Models;
using Models.Cadastro;
using Models.Calendario;

namespace Web.Pages;

/// <summary>
/// Base das páginas: usuário atual (cookie escolhido na barra superior; não há autenticação nesta etapa),
/// mensagens de retorno e execução protegida de comandos (erros de regra viram mensagem, não exceção).
/// </summary>
public abstract class PaginaBase : PageModel
{
    public const string CookieUsuario = "usuarioId";
    protected IContextoDados Ctx { get; }

    protected PaginaBase(IContextoDados ctx) => Ctx = ctx;

    public Usuario? UsuarioAtual => UsuarioDe(HttpContext);
    public int UsuarioId => UsuarioAtual?.Id ?? 0;

    public static Usuario? UsuarioDe(HttpContext http)
    {
        var ctx = http.RequestServices.GetRequiredService<IContextoDados>();
        return int.TryParse(http.Request.Cookies[CookieUsuario], out var id) ? ctx.Usuarios.Obter(id) : null;
    }

    /// <summary>Executa um comando; sucesso e erro voltam como mensagem na própria página (PRG).</summary>
    protected IActionResult Executar(Func<string> comando, object? rota = null)
    {
        try { TempData["ok"] = comando(); }
        catch (RegraDeNegocioException e) { TempData["erro"] = e.Message; }
        return RedirectToPage(rota);
    }

    // listas usadas nos filtros e formulários
    public IReadOnlyList<Maquina> Maquinas => Ctx.Maquinas.Where(m => m.Ativa).OrderBy(m => m.LinhaId).ThenBy(m => m.PosicaoNaLinha).ToList();
    public IReadOnlyList<Linha> Linhas => Ctx.Linhas.OrderBy(l => l.Codigo).ToList();
    public IReadOnlyList<Turno> Turnos => Ctx.Turnos.OrderBy(t => t.LinhaId).ThenBy(t => t.HoraInicio).ToList();
    public IReadOnlyList<Models.Operacao.OrdemProducao> Ordens => Ctx.Ordens.OrderByDescending(o => o.Numero).ToList();

    public string NomeTurno(int? id) => id is int i && Ctx.Turnos.Obter(i) is { } t ? t.Codigo : "-";
    public string NumeroOrdem(int? id) => id is int i && Ctx.Ordens.Obter(i) is { } o ? o.Numero : "-";

    public string NomeMaquina(int id) => Ctx.Maquinas.Obter(id) is { } m ? $"{m.Codigo} - {m.Nome}" : $"#{id}";
    public string NomeUsuario(int? id) => id is int i && Ctx.Usuarios.Obter(i) is { } u ? u.Nome : "-";
}

/// <summary>Entidades de cadastro mantidas pelo PCP (UC15/UC16), pelo nome usado na URL.</summary>
public static class TiposCadastro
{
    public static readonly IReadOnlyDictionary<string, (Type Tipo, string Titulo)> Todos = new Dictionary<string, (Type, string)>
    {
        ["linhas"] = (typeof(Linha), "Linhas"),
        ["maquinas"] = (typeof(Maquina), "Máquinas"),
        ["dispositivos"] = (typeof(DispositivoColeta), "Dispositivos de coleta"),
        ["produtos"] = (typeof(Produto), "Produtos"),
        ["tempos-ciclo"] = (typeof(TempoCiclo), "Tempos de ciclo"),
        ["causas"] = (typeof(CausaParada), "Causas de parada"),
        ["usuarios"] = (typeof(Usuario), "Usuários"),
        ["turnos"] = (typeof(Turno), "Turnos (UC15)"),
        ["paradas-programadas"] = (typeof(ParadaProgramada), "Paradas programadas (UC15)")
    };

    public static Type Tipo(string nome) =>
        Todos.TryGetValue(nome, out var t) ? t.Tipo : throw new RecursoNaoEncontradoException("Cadastro", nome);

    /// <summary>Propriedades editáveis: simples, com get/set públicos, Id primeiro.</summary>
    public static IReadOnlyList<PropertyInfo> Campos(Type t) => t.GetProperties()
        .Where(p => p.CanRead && p.CanWrite && p.GetSetMethod() is not null && Simples(p.PropertyType))
        .OrderBy(p => p.Name == "Id" ? 0 : 1).ToList();

    private static bool Simples(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(TimeSpan);
    }

    public static string Texto(object? v) => v switch
    {
        null => "",
        DateTime d => d.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture),
        TimeSpan s => s.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
        decimal m => m.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""
    };

    /// <summary>Converte o valor do formulário para o tipo da propriedade; vazio em anulável vira null.</summary>
    public static object? Converter(PropertyInfo p, string? valor)
    {
        var t = Nullable.GetUnderlyingType(p.PropertyType);
        var alvo = t ?? p.PropertyType;
        if (string.IsNullOrWhiteSpace(valor))
        {
            if (t is not null || alvo == typeof(string)) return alvo == typeof(string) ? "" : null;
            if (alvo == typeof(bool)) return false;
            throw new RegraDeNegocioException($"O campo {p.Name} é obrigatório.");
        }
        valor = valor.Trim();
        try
        {
            if (alvo == typeof(string)) return valor;
            if (alvo == typeof(bool)) return valor is "true" or "on" or "1";
            if (alvo.IsEnum) return Enum.Parse(alvo, valor);
            if (alvo == typeof(DateTime)) return DateTime.Parse(valor, CultureInfo.InvariantCulture);
            if (alvo == typeof(TimeSpan)) return TimeSpan.Parse(valor, CultureInfo.InvariantCulture);
            return Convert.ChangeType(valor.Replace(',', '.'), alvo, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException)
        {
            throw new RegraDeNegocioException($"Valor '{valor}' inválido para {p.Name}.");
        }
    }
}
