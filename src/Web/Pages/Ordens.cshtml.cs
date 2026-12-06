using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Qualidade;
using Models.Resultados;

namespace Web.Pages;

/// <summary>UC08: Registrar abertura e encerramento de ordem; UC10: Registrar refugo e retrabalho.</summary>
public sealed class OrdensModel(IContextoDados ctx, IServicoOrdens ordens, IServicoQualidade qualidade) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public int? LinhaId { get; set; }
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    public IReadOnlyList<OrdemProducao> Lista { get; private set; } = [];
    public OrdemProducao? Selecionada { get; private set; }
    public ApontamentoConsolidado? Consolidado { get; private set; }
    public IReadOnlyList<RegistroQualidade> Registros { get; private set; } = [];

    public string Produto(int id) => Ctx.Produtos.Obter(id) is { } p ? $"{p.Codigo} - {p.Descricao}" : $"#{id}";

    public void OnGet()
    {
        Ctx.ReconstituirRelacoes();
        Lista = ordens.Listar(LinhaId);
        if (Id is int id && Ctx.Ordens.Obter(id) is { } o)
        {
            Selecionada = o;
            Consolidado = ordens.Consolidar(id);
            Registros = qualidade.DaOrdem(id);
        }
    }

    public IActionResult OnPostAbrir(int id) => Executar(() =>
    {
        var r = ordens.Abrir(id, UsuarioId);
        return $"Ordem {r.Aberta.Numero} em execução." +
               (r.EncerradaAutomaticamente is { } e ? $" A ordem {e.Numero}, que estava em execução na linha, foi encerrada (UC08 A1)." : "");
    }, new { LinhaId, Id = id });

    public IActionResult OnPostEncerrar(int id) =>
        Executar(() => $"Ordem {ordens.Encerrar(id, UsuarioId).Numero} encerrada; apontamento consolidado enviado ao ERP.", new { LinhaId, Id = id });

    public IActionResult OnPostCancelar(int id) =>
        Executar(() => $"Ordem {ordens.Cancelar(id, UsuarioId).Numero} cancelada.", new { LinhaId, Id = id });

    public IActionResult OnPostQualidade(int id, TipoRegistroQualidade tipo, int quantidade, string motivo) => Executar(() =>
    {
        var r = qualidade.Registrar(id, tipo, quantidade, motivo, UsuarioId);
        return $"{r.Tipo} de {r.Quantidade} pç registrado na ordem {NumeroOrdem(id)}.";
    }, new { LinhaId, Id = id });
}
