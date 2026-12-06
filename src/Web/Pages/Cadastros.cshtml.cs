using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models;

namespace Web.Pages;

/// <summary>UC15: Manter calendário (turnos, paradas programadas); UC16: Manter cadastros. Exige perfil PCP (RN10).</summary>
public sealed class CadastrosModel(IContextoDados ctx, IServicoCadastros cadastros) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public string Tipo { get; set; } = "maquinas";
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }

    public string Titulo => TiposCadastro.Todos.TryGetValue(Tipo, out var t) ? t.Titulo : Tipo;
    public IReadOnlyList<PropertyInfo> Campos { get; private set; } = [];
    public IReadOnlyList<IEntidade> Itens { get; private set; } = [];
    public IEntidade? Edicao { get; private set; }

    public IActionResult OnGet()
    {
        if (!TiposCadastro.Todos.ContainsKey(Tipo)) return NotFound();
        var tipo = TiposCadastro.Tipo(Tipo);
        Campos = TiposCadastro.Campos(tipo);
        Itens = ((IEnumerable<IEntidade>)Invocar("Listar", tipo)!).ToList();
        Edicao = Id is long id ? Itens.FirstOrDefault(i => i.Chave == id) : (IEntidade)Activator.CreateInstance(tipo)!;
        return Page();
    }

    public IActionResult OnPostSalvar() => Executar(() =>
    {
        var tipo = TiposCadastro.Tipo(Tipo);
        var entidade = (IEntidade)Activator.CreateInstance(tipo)!;
        foreach (var p in TiposCadastro.Campos(tipo))
        {
            var valor = Request.Form[p.Name].ToString();
            if (p.PropertyType == typeof(bool)) valor = Request.Form[p.Name].Contains("true") ? "true" : "false";
            if (p.Name == "Id" && string.IsNullOrWhiteSpace(valor)) valor = "0";
            p.SetValue(entidade, TiposCadastro.Converter(p, valor));
        }
        Invocar("Salvar", tipo, entidade, UsuarioId);
        return $"{Titulo}: registro {entidade.Chave} salvo.";
    }, new { Tipo });

    private object? Invocar(string metodo, Type tipo, params object[] args)
    {
        try { return typeof(IServicoCadastros).GetMethod(metodo)!.MakeGenericMethod(tipo).Invoke(cadastros, args.Length == 0 ? null : args); }
        catch (TargetInvocationException e) when (e.InnerException is RegraDeNegocioException r) { throw r; }
    }
}
