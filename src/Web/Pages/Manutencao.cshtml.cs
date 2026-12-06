using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Analise;
using Models.Manutencao;
using Models.Resultados;

namespace Web.Pages;

/// <summary>UC07: Registrar atendimento de manutenção; abertura manual de chamado; notificações (UC06); UC18 histórico.</summary>
public sealed class ManutencaoModel(IContextoDados ctx, IServicoManutencao manutencao, IServicoRelatorios relatorios) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public bool Abertos { get; set; }
    [BindProperty(SupportsGet = true)] public int? MaquinaId { get; set; }

    public IReadOnlyList<ChamadoManutencao> Chamados { get; private set; } = [];
    public IReadOnlyList<Notificacao> Notificacoes { get; private set; } = [];
    public IReadOnlyList<EntradaHistorico> Historico { get; private set; } = [];

    public IReadOnlyList<Intervencao> Intervencoes(int chamadoId) => manutencao.Intervencoes(chamadoId);

    public void OnGet()
    {
        Chamados = manutencao.Chamados(Abertos);
        Notificacoes = Ctx.Notificacoes.OrderByDescending(n => n.CriadaEm).Take(20).ToList();
        if (MaquinaId is int m) Historico = relatorios.HistoricoDoEquipamento(m);
    }

    public IActionResult OnPostAbrir(int maquina, long? paradaId, string sintoma, int criticidade) =>
        Executar(() => $"Chamado {manutencao.AbrirChamado(maquina, paradaId, sintoma, criticidade, UsuarioId).Numero} aberto para {NomeMaquina(maquina)}.", new { Abertos, MaquinaId });

    public IActionResult OnPostAtender(int id, string diagnostico, string acao, string? pecas) =>
        Executar(() => { manutencao.RegistrarAtendimento(id, UsuarioId, diagnostico, acao, pecas); return "Intervenção registrada."; }, new { Abertos, MaquinaId });

    public IActionResult OnPostEncerrar(int id) =>
        Executar(() => $"Chamado {manutencao.Encerrar(id, UsuarioId).Numero} encerrado.", new { Abertos, MaquinaId });

    public IActionResult OnPostEntregar(long id, bool sucesso) =>
        Executar(() => $"Notificação {id}: {manutencao.EntregarNotificacao(id, sucesso).Situacao}.", new { Abertos, MaquinaId });
}
