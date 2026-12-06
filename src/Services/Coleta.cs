using Interfaces;
using Models;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Resultados;

namespace Services;

/// <summary>UC01: Coletar eventos do chão de fábrica.</summary>
public sealed class ServicoColeta : ServicoBase, IServicoColeta
{
    public ServicoColeta(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public ResultadoLote ReceberLote(int dispositivoId, IEnumerable<EventoColeta> lote)
    {
        // E1: dispositivo desconhecido recusa o lote inteiro
        var disp = Ctx.Dispositivos.Obter(dispositivoId) ?? throw new RecursoNaoEncontradoException("Dispositivo", dispositivoId);
        var eventos = lote.ToList();
        foreach (var e in eventos) ValidarEvento(e);

        var vistos = Ctx.Eventos.Where(e => e.DispositivoId == dispositivoId).Select(e => e.Sequencia).ToHashSet();
        int incorporados = 0, duplicados = 0, retidos = 0;
        var agora = Agora;
        foreach (var e in eventos.OrderBy(e => e.InstanteOrigem).ThenBy(e => e.Sequencia))
        {
            if (!vistos.Add(e.Sequencia)) { duplicados++; continue; } // RN06: idempotência por (dispositivo, sequência)
            e.Id = 0;
            e.DispositivoId = dispositivoId;
            e.InstanteRecepcao = agora;
            e.PeriodoMaquinaId = null;
            if (e.InstanteOrigem > agora + Opcoes.ToleranciaRelogioFuturo)
            {
                e.Situacao = SituacaoEvento.Retido; // E3: marca de tempo futura além da tolerância
                Ctx.Eventos.Adicionar(e);
                retidos++;
                continue;
            }
            e.Situacao = SituacaoEvento.Incorporado;
            Ctx.Eventos.Adicionar(e);
            disp.RegistrarRecebimento(e.Sequencia, e.InstanteOrigem);
            incorporados++;
        }
        Ctx.Dispositivos.Salvar(disp);
        if (incorporados > 0) ReconstruirLinhaDoTempo(disp.MaquinaId);
        return new ResultadoLote(incorporados, duplicados, retidos, disp.UltimaSequenciaAceita);
    }

    private static void ValidarEvento(EventoColeta e)
    {
        Validar(e.Tipo != TipoEvento.MudancaEstado || e.EstadoInformado is not null,
            $"Evento {e.Sequencia}: estadoInformado é obrigatório em mudança de estado. Lote recusado.");
        Validar(e.Tipo != TipoEvento.Contagem || e.ContadorAcumulado is not null,
            $"Evento {e.Sequencia}: contadorAcumulado é obrigatório em contagem. Lote recusado.");
        Validar(e.ContadorAcumulado is null or >= 0, $"Evento {e.Sequencia}: contador negativo.");
    }

    public IReadOnlyList<DispositivoColeta> DispositivosSemColeta()
    {
        var ativas = Ctx.Maquinas.Where(m => m.Ativa).Select(m => m.Id).ToHashSet();
        return Ctx.Dispositivos.Where(d => ativas.Contains(d.MaquinaId) && d.EmSilencio(Agora)).ToList();
    }

    public EstadoMaquina EstadoDe(PeriodoMaquina periodo) => periodo.Estado;

    /// <summary>Refaz a linha do tempo da máquina a partir dos eventos incorporados (RN01, RN02, RN03, RN05).</summary>
    public void ReconstruirLinhaDoTempo(int maquinaId)
    {
        var maquina = Exigir(Ctx.Maquinas, maquinaId, "Máquina");
        var linha = Ctx.Linhas.Obter(maquina.LinhaId);
        var dispositivos = Ctx.Dispositivos.Where(d => d.MaquinaId == maquinaId).Select(d => d.Id).ToHashSet();
        var eventos = Ctx.Eventos
            .Where(e => dispositivos.Contains(e.DispositivoId) && e.Situacao == SituacaoEvento.Incorporado)
            .OrderBy(e => e.InstanteOrigem).ThenBy(e => e.Sequencia).ToList();

        var derivados = DerivarPeriodos(maquinaId, eventos);
        AcumularContagens(derivados, eventos);
        if (linha is not null) MarcarMicroparadas(linha, derivados);
        var vigentes = AplicarVersionamento(maquina, derivados);
        VincularEventos(eventos, vigentes);
        Ctx.ReconstituirRelacoes();
    }

    /// <summary>RN01: cada período termina onde o próximo começa; estados repetidos são fundidos.</summary>
    private static List<PeriodoMaquina> DerivarPeriodos(int maquinaId, List<EventoColeta> eventos)
    {
        var derivados = new List<PeriodoMaquina>();
        foreach (var e in eventos.Where(e => e.Tipo == TipoEvento.MudancaEstado))
        {
            var estado = e.EstadoInformado!.Value;
            var ultimo = derivados.LastOrDefault();
            if (ultimo is not null && ultimo.Inicio == e.InstanteOrigem)
            {
                derivados.RemoveAt(derivados.Count - 1); // duas mudanças no mesmo instante: vale a última
                ultimo = derivados.LastOrDefault();
                if (ultimo is not null) ultimo.Fim = null;
            }
            if (ultimo is not null && ultimo.Estado == estado) continue;
            if (ultimo is not null) ultimo.Fim = e.InstanteOrigem;
            derivados.Add(Criar(estado, maquinaId, e.InstanteOrigem));
        }
        return derivados;
    }

    private static PeriodoMaquina Criar(EstadoMaquina estado, int maquinaId, DateTime inicio)
    {
        PeriodoMaquina p = estado switch
        {
            EstadoMaquina.Produzindo => new PeriodoProducao(),
            EstadoMaquina.Preparacao => new PeriodoPreparacao(),
            EstadoMaquina.ParadaPlanejada => new PeriodoParada { Planejada = true },
            EstadoMaquina.ForaDeTurno => new PeriodoParada { Planejada = true, ForaDeTurno = true },
            _ => new PeriodoParada()
        };
        p.MaquinaId = maquinaId;
        p.Inicio = inicio;
        p.Origem = OrigemRegistro.Automatica;
        return p;
    }

    /// <summary>
    /// A diferença entre leituras vai para o período de produção que contém a leitura mais recente.
    /// Contador menor que o anterior: rollover se o anterior estava nos 10% finais da escala e o novo nos 10% iniciais;
    /// caso contrário, reinício do equipamento (descontinuidade, nenhuma produção estimada), UC01 A2.
    /// </summary>
    private void AcumularContagens(List<PeriodoMaquina> derivados, List<EventoColeta> eventos)
    {
        var producao = derivados.OfType<PeriodoProducao>().ToList();
        var comLeitura = new HashSet<PeriodoProducao>();
        var limite = Opcoes.LimiteContador;
        long? anterior = null;
        foreach (var e in eventos.Where(e => e.Tipo == TipoEvento.Contagem))
        {
            var atual = e.ContadorAcumulado!.Value;
            var p = producao.FirstOrDefault(p => e.InstanteOrigem >= p.Inicio && (p.Fim is null || e.InstanteOrigem < p.Fim));
            if (p is not null)
            {
                if (comLeitura.Add(p)) p.ContadorInicial = anterior ?? atual;
                p.ContadorFinal = atual;
                if (anterior is long a)
                {
                    if (atual >= a) p.QuantidadeProduzida += (int)(atual - a);
                    else if (a >= limite * 9 / 10 && atual <= limite / 10) p.QuantidadeProduzida += (int)(limite - a + atual + 1);
                    else p.HouveDescontinuidade = true;
                }
            }
            anterior = atual; // contagem fora de período de produção é preservada, mas não soma quantidade
        }
    }

    /// <summary>RN02: microparadas são marcadas e agrupadas (janela de agrupamento), nunca descartadas.</summary>
    private void MarcarMicroparadas(Linha linha, List<PeriodoMaquina> derivados)
    {
        PeriodoParada? ultima = null;
        long? grupo = null;
        foreach (var p in derivados.OfType<PeriodoParada>())
        {
            p.Microparada = !p.Planejada && !p.ForaDeTurno && p.Fim is not null && linha.EhMicroparada(p.Fim.Value - p.Inicio);
            if (!p.Microparada) continue;
            if (ultima is null || p.Inicio - ultima.Fim!.Value > Opcoes.JanelaAgrupamentoMicroparada)
                grupo = long.Parse(p.Inicio.ToString("yyyyMMddHHmmss")); // agrupador = início da 1ª microparada do grupo
            p.AgrupadorMicroparada = grupo;
            ultima = p;
        }
    }

    /// <summary>
    /// RN03/RN05: período aberto é atualizado no lugar; período fechado cujo conteúdo mudou ganha nova versão
    /// (Versao + 1) e a anterior recebe SubstituidoPorId. Turno e ordem são atribuídos pelo início do período.
    /// </summary>
    private List<PeriodoMaquina> AplicarVersionamento(Maquina maquina, List<PeriodoMaquina> derivados)
    {
        var atuais = Ctx.Periodos
            .Where(p => p.MaquinaId == maquina.Id && p.Vigente && p.Origem == OrigemRegistro.Automatica).ToList();
        var usados = new HashSet<long>();
        var resultado = new List<PeriodoMaquina>();
        foreach (var d in derivados)
        {
            var a = atuais.FirstOrDefault(x => !usados.Contains(x.Id) && x.Inicio == d.Inicio && x.Estado == d.Estado);
            if (a is null)
            {
                d.TurnoId = Ctx.Turnos.Where(t => t.LinhaId == maquina.LinhaId).FirstOrDefault(t => t.Atende(d.Inicio))?.Id;
                d.OrdemProducaoId = OrdemEm(maquina.LinhaId, d.Inicio);
                Ctx.Periodos.Adicionar(d);
                resultado.Add(d);
                continue;
            }
            usados.Add(a.Id);
            if (a.Assinatura() == d.Assinatura()) { resultado.Add(a); continue; }
            if (a.EstaAberto)
            {
                a.CopiarConteudoDe(d);
                Ctx.Periodos.Salvar(a);
                resultado.Add(a);
                continue;
            }
            var nova = a.NovaVersao();
            nova.CopiarConteudoDe(d);
            Ctx.Periodos.Adicionar(nova);
            a.SubstituirPor(nova);
            Ctx.Periodos.Salvar(a);
            resultado.Add(nova);
        }
        // períodos que deixaram de existir (ex.: evento em atraso dividiu ou fundiu trechos)
        foreach (var a in atuais.Where(x => !usados.Contains(x.Id)))
        {
            var cobre = resultado.FirstOrDefault(r => r.Inicio <= a.Inicio && (r.Fim is null || a.Inicio < r.Fim))
                        ?? resultado.LastOrDefault();
            if (cobre is null) continue;
            a.SubstituidoPorId = cobre.Id;
            Ctx.Periodos.Salvar(a);
        }
        return resultado;
    }

    private int? OrdemEm(int linhaId, DateTime instante) =>
        Ctx.Ordens.Where(o => o.LinhaId == linhaId && o.Situacao != SituacaoOrdem.Cancelada && o.Abertura <= instante
                              && (o.Encerramento is null || instante < o.Encerramento))
            .OrderByDescending(o => o.Abertura).FirstOrDefault()?.Id;

    private void VincularEventos(List<EventoColeta> eventos, List<PeriodoMaquina> vigentes)
    {
        foreach (var e in eventos)
        {
            var p = vigentes.LastOrDefault(p => e.InstanteOrigem >= p.Inicio && (p.Fim is null || e.InstanteOrigem < p.Fim));
            if (p?.Id == e.PeriodoMaquinaId) continue;
            e.PeriodoMaquinaId = p?.Id;
            Ctx.Eventos.Salvar(e);
        }
    }
}
