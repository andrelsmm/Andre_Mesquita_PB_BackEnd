using Interfaces;
using Models.Cadastro;

namespace Web.Pages;

/// <summary>Ferramenta simples para testar endpoints da API direto na aplicação.</summary>
public sealed class ApiTesteModel(IContextoDados ctx) : PaginaBase(ctx)
{
    public IReadOnlyList<DispositivoColeta> Dispositivos { get; private set; } = [];

    public void OnGet() => Dispositivos = Ctx.Dispositivos.OrderBy(d => d.MaquinaId).ThenBy(d => d.Id).ToList();
}
