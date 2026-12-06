using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Operacao;
using Repositories;

namespace Web.Pages;

/// <summary>Validação de arquivos CSV (TP3) e importação de ordens do ERP (UC08 pré-condição / RF21).</summary>
public sealed class ImportarModel(IContextoDados ctx, ImportadorCsv importador, IServicoOrdens ordens) : PaginaBase(ctx)
{
    [BindProperty] public string Tipo { get; set; } = "maquinas";
    [BindProperty] public bool Gravar { get; set; }
    public ImportadorCsv.Resumo? Resumo { get; private set; }
    public string? Mensagem { get; private set; }
    public string? Falha { get; private set; }

    public void OnGet() { }

    public void OnPost(IFormFile? arquivo)
    {
        if (arquivo is null || arquivo.Length == 0) { Falha = "Selecione um arquivo CSV."; return; }
        try
        {
            using var s = arquivo.OpenReadStream();
            Resumo = importador.Validar(Tipo, s);
            if (Gravar && Tipo == "ordens")
                Mensagem = $"{ordens.ImportarDoErp(Resumo.Aceitos.Cast<OrdemProducao>())} ordem(ns) nova(s) importada(s) do ERP; números já existentes foram ignorados.";
        }
        catch (Exception e) when (e is InvalidDataException or Models.RegraDeNegocioException or ArgumentException)
        {
            Falha = e.Message;
        }
    }
}
