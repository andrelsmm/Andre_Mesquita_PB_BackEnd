using Microsoft.AspNetCore.Mvc;
using Interfaces;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;

namespace Web.Pages;

/// <summary>UC01: Coletar eventos: eventos recebidos, linha do tempo derivada e simulador de dispositivo.</summary>
public sealed class EventosModel(IContextoDados ctx, IServicoColeta coleta, IRelogio relogio) : PaginaBase(ctx)
{
    [BindProperty(SupportsGet = true)] public int? MaquinaId { get; set; }

    public IReadOnlyList<EventoColeta> Eventos { get; private set; } = [];
    public IReadOnlyList<PeriodoMaquina> Periodos { get; private set; } = [];
    public IReadOnlyList<DispositivoColeta> Dispositivos { get; private set; } = [];
    public IReadOnlyList<DispositivoColeta> SemColeta { get; private set; } = [];

    public void OnGet()
    {
        Dispositivos = Ctx.Dispositivos.OrderBy(d => d.Id).ToList();
        SemColeta = coleta.DispositivosSemColeta();
        var ids = Ctx.Dispositivos.Where(d => MaquinaId == null || d.MaquinaId == MaquinaId).Select(d => d.Id).ToHashSet();
        Eventos = Ctx.Eventos.Where(e => ids.Contains(e.DispositivoId)).OrderByDescending(e => e.InstanteOrigem).ThenByDescending(e => e.Sequencia).Take(60).ToList();
        if (MaquinaId is int m)
            Periodos = Ctx.Periodos.Where(p => p.MaquinaId == m).OrderByDescending(p => p.Inicio).ThenByDescending(p => p.Versao).Take(60).ToList();
    }

    /// <summary>Simula um dispositivo: envia um lote (mudança de estado e/ou contagem) com a hora atual, como faria POST /api/coleta.</summary>
    public IActionResult OnPostSimular(int dispositivoId, EstadoMaquina? estado, int? pecas, int minutosAtras) => Executar(() =>
    {
        var d = Ctx.Dispositivos.Obter(dispositivoId) ?? throw new Models.RecursoNaoEncontradoException("Dispositivo", dispositivoId);
        var instante = relogio.Agora.AddMinutes(-Math.Max(0, minutosAtras));
        var seq = Math.Max(d.UltimaSequenciaAceita, Ctx.Eventos.Where(e => e.DispositivoId == dispositivoId).Select(e => e.Sequencia).DefaultIfEmpty(0).Max());
        var lote = new List<EventoColeta>();
        if (estado is not null)
            lote.Add(new EventoColeta { Sequencia = ++seq, InstanteOrigem = instante, Tipo = TipoEvento.MudancaEstado, EstadoInformado = estado });
        if (pecas is > 0)
        {
            var ultimo = Ctx.Eventos.Where(e => e.DispositivoId == dispositivoId && e.ContadorAcumulado != null)
                .OrderBy(e => e.InstanteOrigem).ThenBy(e => e.Sequencia).LastOrDefault()?.ContadorAcumulado ?? 0;
            lote.Add(new EventoColeta { Sequencia = ++seq, InstanteOrigem = instante.AddSeconds(1), Tipo = TipoEvento.Contagem, ContadorAcumulado = ultimo + pecas });
        }
        if (lote.Count == 0) return "Nada a enviar: informe um estado e/ou peças.";
        var r = coleta.ReceberLote(dispositivoId, lote);
        return $"Lote recebido: {r.Incorporados} incorporado(s), {r.Duplicados} duplicado(s), {r.Retidos} retido(s); última sequência {r.UltimaSequenciaAceita}.";
    }, new { MaquinaId });

    public IActionResult OnPostReconstruir() => Executar(() =>
    {
        coleta.ReconstruirLinhaDoTempo(MaquinaId ?? 0);
        return "Linha do tempo reconstruída a partir dos eventos (períodos fechados alterados ganham nova versão).";
    }, new { MaquinaId });
}
