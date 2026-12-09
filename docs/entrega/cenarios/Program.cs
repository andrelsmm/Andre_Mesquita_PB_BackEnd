// Cenários da seção "Acompanhamento dinâmico" da entrega final.
// Cada cenário roda contra os serviços reais (contexto em memória, relógio fixo em 04/12/2026 15:00)
// e imprime o estado dos objetos depois de cada passo. Os diagramas de objetos do documento
// foram montados a partir desta saída:  dotnet run --project docs/entrega/cenarios
using System.Globalization;
using Models;
using Models.Analise;
using Models.Enumeracoes;
using Models.Manutencao;
using Models.Operacao;
using Models.Qualidade;
using Testes;
using static Testes.Cenario;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

// ------------------------------------------------------------------ C1: UC01 rollover, duplicado e retido
{
    Titulo("C1", "UC01: lote com rollover do contador, evento repetido e marca de tempo futura");
    var c = new Cenario();
    var r1 = c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Conta("06:01", 65500));
    Passo("1", $"1º lote às 15:00: produzindo desde 06:00 e leitura 65500 → {r1}");
    Mostrar(c.Ctx.Dispositivos.Obter(1)!);
    foreach (var p in c.Vigentes()) Mostrar(p);

    var repetido = Conta("07:00", 20);
    var futuro = Estado("15:30", EstadoMaquina.ParadaNaoPlanejada);
    var r2 = c.Enviar(repetido, futuro);
    var duplicado = Conta("07:00", 20);
    duplicado.Sequencia = repetido.Sequencia;          // reenvio do mesmo evento (RN06)
    var r3 = c.Coleta.ReceberLote(1, new[] { duplicado });
    Passo("2", $"2º lote: leitura 20 às 07:00 (rollover) e estado às 15:30 (30 min no futuro) → {r2}; reenvio → {r3}");
    Mostrar(c.Ctx.Dispositivos.Obter(1)!);
    foreach (var e in c.Ctx.Eventos.OrderBy(e => e.Sequencia)) Mostrar(e);
    foreach (var p in c.Vigentes()) Mostrar(p);

    Passo("3", "lote com mudança de estado sem estado (E4)");
    Tentar(() => c.Enviar(new EventoColeta { InstanteOrigem = H("08:00"), Tipo = TipoEvento.MudancaEstado }));
    Console.WriteLine($"  eventos gravados: {c.Ctx.Eventos.Count} (inalterado)");
}

// ------------------------------------------------------------------ C2: UC08 abrir ordem encerra a anterior
{
    Titulo("C2", "UC08: abrir uma ordem encerra a que estava em execução na linha");
    var c = new Cenario();
    Passo("0", "estado inicial");
    foreach (var o in c.Ctx.Ordens) Mostrar(o);

    c.Ordens.Abrir(1, Operador);
    Passo("1", "15:00 operadora abre OP-1");
    foreach (var o in c.Ctx.Ordens) Mostrar(o);

    c.Relogio.Avancar(TimeSpan.FromHours(2));
    var r = c.Ordens.Abrir(2, Operador);
    Passo("2", $"17:00 operadora abre OP-2 → encerrada automaticamente: {r.EncerradaAutomaticamente?.Numero}");
    foreach (var o in c.Ctx.Ordens) Mostrar(o);

    Passo("3", "técnico de manutenção tenta abrir OP-1; operadora tenta reabrir OP-1");
    Tentar(() => c.Ordens.Abrir(1, Tecnico));
    Tentar(() => c.Ordens.Abrir(1, Operador));
    Passo("4", "líder tenta cancelar OP-1 (encerrada) e cancela OP-2 (em execução)");
    Tentar(() => c.Ordens.Cancelar(1, Lider));
    c.Ordens.Cancelar(2, Lider);
    foreach (var o in c.Ctx.Ordens) Mostrar(o);
}

// ------------------------------------------------------------------ C3: UC11 conciliação
{
    Titulo("C3", "UC11: conciliação dentro e fora da tolerância e tratamento da divergência");
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    foreach (var p in c.Vigentes().OfType<PeriodoProducao>()) Mostrar(p);
    ContagemConferida K(int aprovada, int refugada) => new()
        { OrdemProducaoId = 1, PeriodoInicio = H("06:00"), PeriodoFim = H("14:00"), QuantidadeAprovada = aprovada, QuantidadeRefugada = refugada };

    var a = c.Conciliacao.Conciliar(K(790, 5));
    Passo("1", "qualidade confere 790 aprovadas + 5 refugadas");
    Mostrar(c.Ctx.ContagensConferidas.Obter(a.ContagemConferidaId)!); Mostrar(a);

    var d = c.Conciliacao.Conciliar(K(680, 20));
    Passo("2", "nova conferência: 680 aprovadas + 20 refugadas");
    Mostrar(c.Ctx.ContagensConferidas.Obter(d.ContagemConferidaId)!); Mostrar(d);

    Passo("3", "operadora tenta tratar; líder trata; líder tenta tratar de novo; tratar a conciliada");
    Tentar(() => c.Conciliacao.Tratar(d.Id, Operador, "x"));
    c.Conciliacao.Tratar(d.Id, Lider, "sensor de contagem sujo");
    Mostrar(c.Ctx.Conciliacoes.Obter(d.Id)!);
    Tentar(() => c.Conciliacao.Tratar(d.Id, Lider, "de novo"));
    Tentar(() => c.Conciliacao.Tratar(a.Id, Lider, "y"));
}

// ------------------------------------------------------------------ C4: UC09 correção em período encerrado
{
    Titulo("C4", "UC09 A1/RN09: correção de ordem em período encerrado espera o PCP");
    var c = new Cenario();
    var op1 = c.Ctx.Ordens.Obter(1)!; op1.Iniciar(H("10:30")); c.Ctx.Ordens.Salvar(op1); // a operadora só abriu a OP-1 às 10:30
    c.TurnoPadrao();
    var ap1 = c.Indicadores.Apurar(1, H("06:00"), H("14:00"));
    Passo("0", "04/12 15:00 turno coletado e apurado; o período das 06:00 ficou sem ordem");
    foreach (var p in c.Vigentes()) Mostrar(p);
    Mostrar(ap1);

    c.Relogio.Agora = Dia.AddDays(10).AddHours(15);
    var p1 = c.Vigentes().OfType<PeriodoProducao>().First();
    var corr = c.Correcoes.CorrigirOrdemDoPeriodo(p1.Id, 1, Lider, "OP-1 rodou desde o início do turno");
    Passo("1", "14/12 15:00 líder atribui OP-1 ao período 06:00–10:00 (encerrado há mais de 7 dias)");
    Mostrar(c.Ctx.Periodos.Obter(p1.Id)!); Mostrar(corr);

    Passo("2", "líder tenta liberar a própria correção");
    Tentar(() => c.Correcoes.LiberarPeriodoEncerrado(corr.Id, Lider));

    c.Relogio.Avancar(TimeSpan.FromMinutes(20));
    c.Correcoes.LiberarPeriodoEncerrado(corr.Id, Pcp);
    Passo("3", "14/12 15:20 PCP libera");
    Mostrar(c.Ctx.Periodos.Obter(p1.Id)!);
    Mostrar(c.Ctx.Periodos.Obter(corr.PeriodoResultanteId!.Value)!);
    Mostrar(c.Ctx.Correcoes.Obter(corr.Id)!);
    foreach (var ap in c.Ctx.Apuracoes) Mostrar(ap);

    Passo("4", "PCP tenta liberar de novo");
    Tentar(() => c.Correcoes.LiberarPeriodoEncerrado(corr.Id, Pcp));
}

// ------------------------------------------------------------------ C5: UC04 → UC06 → UC07, notificação
{
    Titulo("C5", "UC04 → UC06 A2 → UC07: falha classificada abre chamado; notificação falha e é reenviada");
    var c = new Cenario(); c.TurnoPadrao();
    var parada = c.ParadaEm("10:00");
    c.Paradas.Classificar(parada.Id, 1, Operador);
    Passo("1", "15:00 operadora classifica a parada das 10:00 com C01 Quebra de ferramenta");
    foreach (var a in c.Ctx.Apontamentos) Mostrar(a);
    var ch = c.Ctx.Chamados.Single(); Mostrar(ch);
    var n = c.Ctx.Notificacoes.Single(); Mostrar(n);

    c.Manutencao.EntregarNotificacao(n.Id, false);
    Passo("2", "serviço de notificação devolve falha");
    Mostrar(c.Ctx.Notificacoes.Obter(n.Id)!);
    c.Relogio.Avancar(TimeSpan.FromMinutes(5));
    c.Manutencao.EntregarNotificacao(n.Id, true);
    Passo("3", "15:05 nova tentativa entregue");
    Mostrar(c.Ctx.Notificacoes.Obter(n.Id)!);

    Passo("4", "15:10 líder tenta encerrar sem intervenção");
    c.Relogio.Avancar(TimeSpan.FromMinutes(5));
    Tentar(() => c.Manutencao.Encerrar(ch.Id, Lider));
    c.Relogio.Avancar(TimeSpan.FromMinutes(25));
    c.Manutencao.RegistrarAtendimento(ch.Id, Tecnico, "pastilha quebrada", "troca da pastilha", "pastilha CNMG");
    Passo("5", "15:35 técnico registra a intervenção");
    Mostrar(c.Ctx.Chamados.Obter(ch.Id)!);
    foreach (var i in c.Ctx.Intervencoes) Mostrar(i);
    c.Relogio.Avancar(TimeSpan.FromMinutes(5));
    c.Manutencao.Encerrar(ch.Id, Tecnico);
    Passo("6", "15:40 técnico encerra");
    Mostrar(c.Ctx.Chamados.Obter(ch.Id)!);
    Tentar(() => c.Manutencao.RegistrarAtendimento(ch.Id, Tecnico, "a", "b", null));

    c.Paradas.Reclassificar(parada.Id, 2, Lider, "faltou barra, não foi quebra");
    Passo("7", "líder reclassifica para C03 Falta de material (UC05)");
    foreach (var a in c.Ctx.Apontamentos) Mostrar(a);
}

// ------------------------------------------------------------------ impressão
static void Titulo(string id, string texto) => Console.WriteLine($"\n==================== {id} {texto}");
static void Passo(string n, string texto) => Console.WriteLine($"\n--- passo {n}: {texto}");

static void Tentar(Action acao)
{
    try { acao(); Console.WriteLine("  (sem exceção)"); }
    catch (RegraDeNegocioException e) { Console.WriteLine($"  ! {e.GetType().Name}: {e.Message}"); }
}

static string F(DateTime? d) => d is null ? "null" : d.Value.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture);
static string V(object? v) => v switch { null => "null", bool b => b ? "true" : "false", DateTime d => F(d), TimeSpan t => $"{t.TotalMinutes:0} min", _ => v.ToString()! };

static void Linha(string nome, params (string, object?)[] campos) =>
    Console.WriteLine($"  {nome} | " + string.Join(" | ", campos.Select(c => $"{c.Item1} = {V(c.Item2)}")));

static void Mostrar(object obj)
{
    switch (obj)
    {
        case Models.Cadastro.DispositivoColeta d:
            Linha($"disp{d.Id} : DispositivoColeta", ("NumeroSerie", d.NumeroSerie), ("UltimaSequenciaAceita", d.UltimaSequenciaAceita),
                ("InstanteUltimoEvento", d.InstanteUltimoEvento)); break;
        case EventoColeta e:
            Linha($"e{e.Sequencia} : EventoColeta", ("Id", e.Id), ("Sequencia", e.Sequencia), ("InstanteOrigem", e.InstanteOrigem), ("Tipo", e.Tipo),
                ("EstadoInformado", e.EstadoInformado), ("ContadorAcumulado", e.ContadorAcumulado), ("Situacao", e.Situacao),
                ("PeriodoMaquinaId", e.PeriodoMaquinaId)); break;
        case PeriodoProducao p:
            Linha($"p{p.Id} : PeriodoProducao", ("Id", p.Id), ("Inicio", p.Inicio), ("Fim", p.Fim), ("Versao", p.Versao), ("Vigente", p.Vigente),
                ("SubstituidoPorId", p.SubstituidoPorId), ("OrdemProducaoId", p.OrdemProducaoId), ("TurnoId", p.TurnoId), ("Origem", p.Origem),
                ("QuantidadeProduzida", p.QuantidadeProduzida), ("ContadorInicial", p.ContadorInicial), ("ContadorFinal", p.ContadorFinal),
                ("HouveDescontinuidade", p.HouveDescontinuidade)); break;
        case PeriodoParada p:
            Linha($"p{p.Id} : PeriodoParada", ("Id", p.Id), ("Inicio", p.Inicio), ("Fim", p.Fim), ("Versao", p.Versao), ("Vigente", p.Vigente),
                ("Estado", p.Estado), ("TurnoId", p.TurnoId), ("Microparada", p.Microparada)); break;
        case PeriodoMaquina p:
            Linha($"p{p.Id} : {p.GetType().Name}", ("Id", p.Id), ("Inicio", p.Inicio), ("Fim", p.Fim), ("Versao", p.Versao), ("Vigente", p.Vigente)); break;
        case OrdemProducao op:
            Linha($"op{op.Id} : OrdemProducao", ("Numero", op.Numero), ("Situacao", op.Situacao), ("Abertura", op.Abertura), ("Encerramento", op.Encerramento),
                ("EnviadaAoErp", op.EnviadaAoErp)); break;
        case ContagemConferida k:
            Linha($"k{k.Id} : ContagemConferida", ("OrdemProducaoId", k.OrdemProducaoId), ("PeriodoInicio", k.PeriodoInicio), ("PeriodoFim", k.PeriodoFim),
                ("QuantidadeAprovada", k.QuantidadeAprovada), ("QuantidadeRefugada", k.QuantidadeRefugada), ("Total", k.Total), ("RecebidaEm", k.RecebidaEm)); break;
        case Conciliacao c:
            Linha($"c{c.Id} : Conciliacao", ("ContagemConferidaId", c.ContagemConferidaId), ("QuantidadeAutomatica", c.QuantidadeAutomatica),
                ("QuantidadeConferida", c.QuantidadeConferida), ("DiferencaAbsoluta", c.DiferencaAbsoluta), ("DiferencaRelativa", c.DiferencaRelativa),
                ("ToleranciaPercentual", c.ToleranciaPercentual), ("Situacao", c.Situacao), ("CausaDivergencia", c.CausaDivergencia),
                ("TratadaPorUsuarioId", c.TratadaPorUsuarioId)); break;
        case CorrecaoRetroativa r:
            Linha($"corr{r.Id} : CorrecaoRetroativa", ("PeriodoMaquinaId", r.PeriodoMaquinaId), ("CampoAlterado", r.CampoAlterado), ("ValorAnterior", r.ValorAnterior),
                ("ValorNovo", r.ValorNovo), ("UsuarioId", r.UsuarioId), ("Instante", r.Instante), ("LiberadaPorPcp", r.LiberadaPorPcp),
                ("LiberadaPorUsuarioId", r.LiberadaPorUsuarioId), ("Aplicada", r.Aplicada), ("PeriodoResultanteId", r.PeriodoResultanteId)); break;
        case ApuracaoIndicador a:
            Linha($"ap{a.Id} : ApuracaoIndicador", ("Intervalo", $"{F(a.IntervaloInicio)}–{F(a.IntervaloFim)}"), ("VersaoDados", a.VersaoDados),
                ("TempoProgramado", a.TempoProgramado), ("TempoProduzindo", a.TempoProduzindo), ("QuantidadeProduzida", a.QuantidadeProduzida),
                ("Disponibilidade", a.Disponibilidade), ("Desempenho", a.Desempenho), ("Qualidade", a.Qualidade), ("EficienciaGlobal", a.EficienciaGlobal),
                ("Provisoria", a.Provisoria), ("ApuradaEm", a.ApuradaEm), ("Ressalva", a.Ressalva)); break;
        case Apontamento a:
            Linha($"a{a.Id} : Apontamento", ("PeriodoParadaId", a.PeriodoParadaId), ("CausaParadaId", a.CausaParadaId), ("UsuarioId", a.UsuarioId),
                ("Instante", a.Instante), ("Versao", a.Versao), ("Vigente", a.Vigente), ("Observacao", a.Observacao)); break;
        case ChamadoManutencao ch:
            Linha($"ch{ch.Id} : ChamadoManutencao", ("Numero", ch.Numero), ("Situacao", ch.Situacao), ("Abertura", ch.Abertura), ("Encerramento", ch.Encerramento),
                ("Criticidade", ch.Criticidade), ("AberturaAutomatica", ch.AberturaAutomatica), ("PeriodoParadaId", ch.PeriodoParadaId),
                ("Sintoma", ch.Sintoma), ("TempoAtendimento", ch.TempoAtendimento)); break;
        case Intervencao i:
            Linha($"i{i.Id} : Intervencao", ("ChamadoManutencaoId", i.ChamadoManutencaoId), ("UsuarioId", i.UsuarioId), ("Inicio", i.Inicio), ("Fim", i.Fim),
                ("Diagnostico", i.Diagnostico), ("AcaoRealizada", i.AcaoRealizada)); break;
        case Notificacao n:
            Linha($"n{n.Id} : Notificacao", ("Destinatario", n.Destinatario), ("Situacao", n.Situacao), ("Tentativas", n.Tentativas), ("CriadaEm", n.CriadaEm),
                ("EntregueEm", n.EntregueEm), ("Assunto", n.Assunto)); break;
        default: Console.WriteLine($"  {obj}"); break;
    }
}
