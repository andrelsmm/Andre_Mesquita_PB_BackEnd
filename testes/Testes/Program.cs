using System.Text;
using Models;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Qualidade;
using Repositories;
using Repositories.Csv;
using Repositories.Csv.Mapeadores;
using Testes;
using static Testes.Cenario;

// Executor simples, sem pacotes externos: cada teste é numerado e independente (cenário novo em memória).
var testes = new List<(string Nome, Action Corpo)>();
void T(string nome, Action corpo) => testes.Add((nome, corpo));

// ------------------------------------------------------------------ Camada CSV (TP3)
T("CSV: campo entre aspas com separador e aspas escapadas", () =>
{
    var l = new CsvLeitor().LerTexto("a;\"b;c\";\"diz \"\"oi\"\"\"\r\n").Single();
    Igual(new[] { "a", "b;c", "diz \"oi\"" }, l.Campos.ToArray());
});
T("CSV: quebra de linha dentro de aspas pertence ao campo", () =>
{
    var linhas = new CsvLeitor().LerTexto("x;\"linha1\nlinha2\"\r\ny;z\r\n").ToList();
    Igual(2, linhas.Count);
    Igual("linha1\nlinha2", linhas[0].Campos[1]);
});
T("CSV: linha inválida é rejeitada com o motivo, sem derrubar a importação", () =>
{
    var r = new ArquivoCsv<Maquina>(new MapeadorMaquina()).ImportarTexto(
        "id;codigo;nome;linhaId;posicaoNaLinha;ativa\n1;M1;Torno;1;1;1\n2;M2;Fresa;um;1;1\n3;M3;Prensa;1;2;0\n");
    Igual(2, r.Aceitos.Count); Igual(1, r.Rejeitadas.Count); Igual(3, r.Rejeitadas[0].Numero);
    Verdade(r.Rejeitadas[0].Motivo.Contains("linhaId")); Igual(66.7m, r.PercentualAproveitado);
});
T("CSV: cabeçalho sem coluna obrigatória é recusado", () =>
    Lanca<CabecalhoInvalidoException>(() => new ArquivoCsv<Maquina>(new MapeadorMaquina()).ImportarTexto("id;codigo;nome\n1;M1;Torno\n")));
T("CSV: exportação com BOM e ida e volta preservando ';' no texto", () =>
{
    var arq = new ArquivoCsv<CausaParada>(new MapeadorCausaParada());
    var bytes = arq.Exportar(new[] { new CausaParada { Id = 7, Codigo = "C7", Descricao = "Ajuste; medição", Categoria = CategoriaCausa.QualidadeDeProcesso } });
    Verdade(bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()));
    var volta = arq.Importar(new MemoryStream(bytes)).Aceitos.Single();
    Igual("Ajuste; medição", volta.Descricao); Igual(CategoriaCausa.QualidadeDeProcesso, volta.Categoria);
});
T("CSV: enumeração informada por número é rejeitada", () =>
{
    var r = new ArquivoCsv<CausaParada>(new MapeadorCausaParada()).ImportarTexto(
        "id;codigo;descricao;categoria;planejada;exigeObservacao;abreChamadoAutomatico;ativa\n1;C1;X;3;0;0;0;1\n");
    Igual(1, r.Rejeitadas.Count);
});

// ------------------------------------------------------------------ Persistência
T("Persistência: repositório CSV append-only guarda versões e reabre a última", () =>
{
    var pasta = PastaTemporaria();
    var repo = new RepositorioCsv<Produto>(Path.Combine(pasta, "produtos.csv"), new MapeadorReflexao<Produto>());
    var p = repo.Adicionar(new Produto { Codigo = "P1", Descricao = "Primeira" });
    p.Descricao = "Segunda"; repo.Salvar(p);
    Igual(2, repo.Historico(p.Id).Count);
    var reaberto = new RepositorioCsv<Produto>(Path.Combine(pasta, "produtos.csv"), new MapeadorReflexao<Produto>());
    Igual("Segunda", reaberto.Obter(p.Id)!.Descricao);
});
T("Persistência: contexto CSV reabre períodos polimórficos e eventos retidos", () =>
{
    var pasta = PastaTemporaria();
    var c = new Cenario(new ContextoDadosCsv(pasta));
    c.TurnoPadrao();
    c.Coleta.ReceberLote(1, new[] { new EventoColeta { Sequencia = 99, InstanteOrigem = c.Relogio.Agora.AddHours(2), Tipo = TipoEvento.Contagem, ContadorAcumulado = 5 } });
    var reaberto = new ContextoDadosCsv(pasta);
    Igual(c.Ctx.Periodos.Count, reaberto.Periodos.Count);
    Verdade(reaberto.Periodos.OfType<PeriodoProducao>().Any(p => p.QuantidadeProduzida == 400));
    Verdade(reaberto.Periodos.OfType<PeriodoParada>().Any());
    Igual(SituacaoEvento.Retido, reaberto.Eventos.Single(e => e.Sequencia == 99).Situacao);
});

// ------------------------------------------------------------------ UC01 Coleta
T("UC01/RN06: sequência repetida é descartada (idempotência)", () =>
{
    var c = new Cenario();
    var e = Estado("06:00", EstadoMaquina.Produzindo); e.Sequencia = 1;
    var e2 = Estado("06:00", EstadoMaquina.Produzindo); e2.Sequencia = 1;
    var r = c.Coleta.ReceberLote(1, new[] { e, e2 });
    Igual(1, r.Incorporados); Igual(1, r.Duplicados); Igual(1, c.Ctx.Eventos.Count);
});
T("UC01 E3: marca de tempo futura além da tolerância fica retida", () =>
{
    var c = new Cenario();
    var r = c.Enviar(Estado("15:30", EstadoMaquina.Produzindo));
    Igual(1, r.Retidos); Igual(0, c.Ctx.Periodos.Count);
});
T("UC01 E1: dispositivo desconhecido recusa o lote", () =>
    Lanca<RecursoNaoEncontradoException>(() => new Cenario().Coleta.ReceberLote(9, new[] { Estado("06:00", EstadoMaquina.Produzindo) })));
T("UC01: mudança de estado sem estado recusa o lote inteiro", () =>
{
    var c = new Cenario();
    Lanca<RegraDeNegocioException>(() => c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), new EventoColeta { InstanteOrigem = H("06:01"), Tipo = TipoEvento.MudancaEstado }));
    Igual(0, c.Ctx.Eventos.Count);
});
T("RN01: linha do tempo contínua, sem lacuna nem sobreposição", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var v = c.Vigentes();
    Igual(4, v.Count);
    for (var i = 1; i < v.Count; i++) Igual(v[i - 1].Fim, (DateTime?)v[i].Inicio);
    Verdade(v[^1].EstaAberto);
});
T("UC01: contagem acumulada vira quantidade do período", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var prod = c.Vigentes().OfType<PeriodoProducao>().ToList();
    Igual(400, prod[0].QuantidadeProduzida); Igual(400, prod[1].QuantidadeProduzida);
});
T("UC01 A2: rollover do contador (65535 → 0) soma corretamente", () =>
{
    var c = new Cenario();
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Conta("06:01", 65500), Conta("07:00", 20));
    Igual(56, c.Vigentes().OfType<PeriodoProducao>().Single().QuantidadeProduzida); // 35 até o limite + 1 da virada + 20
});
T("UC01 A2: reinício do equipamento marca descontinuidade sem estimar produção", () =>
{
    var c = new Cenario();
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Conta("06:01", 5000), Conta("07:00", 100));
    var p = c.Vigentes().OfType<PeriodoProducao>().Single();
    Verdade(p.HouveDescontinuidade); Igual(0, p.QuantidadeProduzida);
});
T("RN02: microparadas são marcadas e agrupadas, não descartadas", () =>
{
    var c = new Cenario();
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Estado("07:00", EstadoMaquina.ParadaNaoPlanejada), Estado("07:01", EstadoMaquina.Produzindo),
        Estado("07:05", EstadoMaquina.ParadaNaoPlanejada), Estado("07:06", EstadoMaquina.Produzindo));
    var micro = c.Vigentes().OfType<PeriodoParada>().ToList();
    Igual(2, micro.Count); Verdade(micro.All(m => m.Microparada));
    Igual(micro[0].AgrupadorMicroparada, micro[1].AgrupadorMicroparada);
});
T("RN05/RN03: evento atrasado gera nova versão do período fechado", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var antes = c.ParadaEm("10:00");
    c.Enviar(Estado("10:15", EstadoMaquina.Produzindo)); // chegou atrasado: a parada terminou às 10:15
    var nova = c.ParadaEm("10:00");
    Igual(2, nova.Versao); Igual(H("10:15"), nova.Fim!.Value);
    Igual((long?)nova.Id, c.Ctx.Periodos.Obter(antes.Id)!.SubstituidoPorId);
});

// ------------------------------------------------------------------ UC04/UC05/UC06 Paradas
T("UC04/RN10: operador classifica; gerência não pode", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var id = c.ParadaEm("10:00").Id;
    Lanca<PermissaoNegadaException>(() => c.Paradas.Classificar(id, 2, Gerente));
    var a = c.Paradas.Classificar(id, 2, Operador);
    Igual(2, a.CausaParadaId); Igual(0, c.Paradas.ParadasPendentes().Count);
});
T("UC04: causa que exige observação recusa apontamento sem ela; causa inativa é recusada", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var id = c.ParadaEm("10:00").Id;
    Lanca<RegraDeNegocioException>(() => c.Paradas.Classificar(id, 3, Operador));
    Lanca<RegraDeNegocioException>(() => c.Paradas.Classificar(id, 4, Operador));
    Igual(3, c.Paradas.Classificar(id, 3, Operador, "medição fora").CausaParadaId);
});
T("UC04/UC06: causa de falha abre chamado automático e notifica a manutenção", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    c.Paradas.Classificar(c.ParadaEm("10:00").Id, 1, Operador);
    var ch = c.Ctx.Chamados.Single();
    Verdade(ch.AberturaAutomatica); Igual("CH-00001", ch.Numero);
    Verdade(c.Ctx.Notificacoes.Any(n => n.ChamadoManutencaoId == ch.Id));
});
T("UC05/RN03: só o líder reclassifica e a versão anterior é preservada", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var id = c.ParadaEm("10:00").Id;
    c.Paradas.Classificar(id, 2, Operador);
    Lanca<PermissaoNegadaException>(() => c.Paradas.Reclassificar(id, 1, Operador));
    c.Paradas.Reclassificar(id, 1, Lider, "era quebra");
    var h = c.Paradas.HistoricoDoApontamento(id);
    Igual(2, h.Count); Igual(1, h.Count(a => a.Vigente)); Igual(1, c.Paradas.ApontamentoVigente(id)!.CausaParadaId);
});

// ------------------------------------------------------------------ UC08 Ordens / UC11 Conciliação
T("UC08: abrir ordem encerra a que estava em execução na linha", () =>
{
    var c = new Cenario();
    c.Ordens.Abrir(1, Operador);
    var r = c.Ordens.Abrir(2, Operador);
    Igual("OP-1", r.EncerradaAutomaticamente!.Numero); Igual(SituacaoOrdem.EmExecucao, r.Aberta.Situacao);
    Verdade(r.EncerradaAutomaticamente.EnviadaAoErp);
    Lanca<PermissaoNegadaException>(() => c.Ordens.Abrir(1, Tecnico));
});
T("UC08: encerramento consolida e marca envio ao ERP", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    var o = c.Ordens.Encerrar(1, Lider);
    Verdade(o.EnviadaAoErp); Igual(800, c.Ordens.Consolidar(1).QuantidadeProduzida);
});
T("UC11: dentro da tolerância concilia; fora diverge e exige tratamento", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    ContagemConferida K(int aprovada) => new() { OrdemProducaoId = 1, PeriodoInicio = H("06:00"), PeriodoFim = H("14:00"), QuantidadeAprovada = aprovada };
    Igual(SituacaoConciliacao.Conciliada, c.Conciliacao.Conciliar(K(795)).Situacao);
    var d = c.Conciliacao.Conciliar(K(700));
    Igual(SituacaoConciliacao.Divergente, d.Situacao); Igual(-100, d.DiferencaAbsoluta);
    Igual(SituacaoConciliacao.Tratada, c.Conciliacao.Tratar(d.Id, Lider, "sensor sujo").Situacao);
});

// ------------------------------------------------------------------ UC12 Indicadores
T("UC12: disponibilidade, desempenho, qualidade e eficiência global", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    c.Ctx.RegistrosQualidade.Adicionar(RegistroQualidade.Registrar(1, TipoRegistroQualidade.Refugo, 20, "diâmetro", Operador, H("12:00")));
    var a = c.Indicadores.Apurar(1, H("06:00"), H("14:00"), 1);
    Igual(TimeSpan.FromMinutes(480), a.TempoProgramado); Igual(TimeSpan.FromMinutes(450), a.TempoProduzindo);
    Igual(0.9375m, a.Disponibilidade); Igual(900, a.QuantidadeEsperada); Igual(0.8889m, a.Desempenho);
    Igual(0.975m, a.Qualidade); Igual(0.8125m, a.EficienciaGlobal);
});
T("RN08: reapurar gera nova versão sem sobrescrever a anterior", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    var a1 = c.Indicadores.Apurar(1, H("06:00"), H("14:00"));
    var a2 = c.Indicadores.Recalcular(a1.Id);
    Igual(2, a2.VersaoDados); Igual(2, c.Ctx.Apuracoes.Count);
});
T("RN07: turno que cruza a meia-noite pertence ao dia de início", () =>
{
    var t3 = new Cenario().Ctx.Turnos.Obter(2)!;
    Verdade(t3.CruzaMeiaNoite);
    Igual((DateTime?)Dia, t3.DiaDoTurno(H("03:00", Dia.AddDays(1))));   // 05/12 03:00 → turno de 04/12 (sexta)
    Igual((DateTime?)null, t3.DiaDoTurno(H("23:00", Dia.AddDays(1))));  // sábado não tem 3º turno
});

// ------------------------------------------------------------------ TP5
T("UC02/RF03: painel mostra estado e ordem e destaca parada prolongada", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao();
    var d = c.Ctx.Dispositivos.Obter(1)!; d.ToleranciaSilencioMinutos = 60; c.Ctx.Dispositivos.Salvar(d); // senão o alerta de silêncio tem prioridade
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Conta("06:00:01", 0), Conta("14:00", 900), Estado("14:30", EstadoMaquina.ParadaNaoPlanejada));
    var p = c.Monitoramento.Situacao(1);
    Igual(EstadoMaquina.ParadaNaoPlanejada, p.Estado); Igual("OP-1", p.OrdemNumero); Igual(900, p.QuantidadeOrdem);
    Verdade(p.ExigeAtencao); Verdade(p.Motivo!.Contains("prolongada"));
});
T("UC07: chamado só encerra após intervenção; registra tempo de atendimento", () =>
{
    var c = new Cenario();
    var ch = c.Manutencao.AbrirChamado(1, null, "Ruído no eixo", 4, Lider);
    Lanca<RegraDeNegocioException>(() => c.Manutencao.Encerrar(ch.Id, Tecnico));
    Lanca<PermissaoNegadaException>(() => c.Manutencao.RegistrarAtendimento(ch.Id, Operador, "x", "y", null));
    c.Manutencao.RegistrarAtendimento(ch.Id, Tecnico, "Rolamento gasto", "Troca do rolamento", "6204");
    c.Relogio.Avancar(TimeSpan.FromMinutes(40));
    var fim = c.Manutencao.Encerrar(ch.Id, Tecnico);
    Igual(SituacaoChamado.Encerrado, fim.Situacao); Igual((TimeSpan?)TimeSpan.FromMinutes(40), fim.TempoAtendimento);
});
T("UC09: correção de ordem cria nova versão do período e reapura indicadores", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    c.Indicadores.Apurar(1, H("06:00"), H("14:00"));
    var periodo = c.Vigentes().OfType<PeriodoProducao>().First();
    var corr = c.Correcoes.CorrigirOrdemDoPeriodo(periodo.Id, 2, Lider, "ordem trocada no início do turno");
    Verdade(corr.Aplicada);
    var nova = c.Ctx.Periodos.Obter(corr.PeriodoResultanteId!.Value)!;
    Igual((int?)2, nova.OrdemProducaoId); Igual(2, nova.Versao); Verdade(!c.Ctx.Periodos.Obter(periodo.Id)!.Vigente);
    Igual(2, c.Ctx.Apuracoes.Max(a => a.VersaoDados));
});
T("UC09/RN09: período encerrado fica pendente até o PCP liberar", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    c.Relogio.Agora = Dia.AddDays(10);
    var periodo = c.Vigentes().OfType<PeriodoProducao>().First();
    var corr = c.Correcoes.CorrigirTurnoDoPeriodo(periodo.Id, null, Lider, "não era turno");
    Verdade(!corr.Aplicada); Igual(1, c.Correcoes.AguardandoLiberacao().Count);
    Lanca<PermissaoNegadaException>(() => c.Correcoes.LiberarPeriodoEncerrado(corr.Id, Lider));
    var lib = c.Correcoes.LiberarPeriodoEncerrado(corr.Id, Pcp);
    Verdade(lib.Aplicada); Verdade(lib.LiberadaPorPcp); Igual(0, c.Correcoes.AguardandoLiberacao().Count);
});
T("UC09 A3: lançamento manual recusa sobreposição e aceita lacuna", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    Lanca<RegraDeNegocioException>(() => c.Correcoes.LancarManual(1, H("09:00"), H("09:30"), EstadoMaquina.Produzindo, Lider, "x"));
    var corr = c.Correcoes.LancarManual(1, H("04:00"), H("05:00"), EstadoMaquina.ParadaPlanejada, Lider, "manutenção sem coleta");
    Igual(OrigemRegistro.Manual, c.Ctx.Periodos.Obter(corr.PeriodoResultanteId!.Value)!.Origem);
});
T("UC10: refugo exige ordem aberta e perfil de chão de fábrica", () =>
{
    var c = new Cenario();
    Lanca<RegraDeNegocioException>(() => c.Qualidade.Registrar(1, TipoRegistroQualidade.Refugo, 5, "x", Operador));
    c.Ordens.Abrir(1, Operador);
    Lanca<PermissaoNegadaException>(() => c.Qualidade.Registrar(1, TipoRegistroQualidade.Refugo, 5, "x", Pcp));
    Igual(5, c.Qualidade.Registrar(1, TipoRegistroQualidade.Refugo, 5, "rebarba", Operador).Quantidade);
});
T("UC13: ranking de causas por tempo perdido com percentual", () =>
{
    var c = new Cenario();
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Estado("07:00", EstadoMaquina.ParadaNaoPlanejada), Estado("07:30", EstadoMaquina.Produzindo),
        Estado("08:00", EstadoMaquina.ParadaNaoPlanejada), Estado("08:10", EstadoMaquina.Produzindo));
    c.Paradas.Classificar(c.ParadaEm("07:00").Id, 2, Operador);
    c.Paradas.Classificar(c.ParadaEm("08:00").Id, 1, Operador);
    var r = c.Analise.RankingDeCausas(null, H("06:00"), H("14:00"));
    Igual(2, r.Count); Verdade(r[0].Causa.Contains("C03")); Igual(75m, r[0].Percentual);
});
T("UC14: comparação por máquina usa o mesmo cálculo da apuração", () =>
{
    var c = new Cenario(); c.OrdemEmExecucao(); c.TurnoPadrao();
    var cmp = c.Analise.Comparar(CriterioComparacao.Maquina, H("06:00"), H("14:00"));
    Igual(0.9375m, cmp.Itens.Single().Disponibilidade);
});
T("UC15/UC16: cadastro exige PCP, recusa código duplicado e encerra vigência do tempo de ciclo", () =>
{
    var c = new Cenario();
    Lanca<PermissaoNegadaException>(() => c.Cadastros.Salvar(new Produto { Codigo = "N", Descricao = "Novo" }, Lider));
    Lanca<RegraDeNegocioException>(() => c.Cadastros.Salvar(new Produto { Codigo = "EIX", Descricao = "Repetido" }, Pcp));
    c.Cadastros.Salvar(new TempoCiclo { ProdutoId = 1, MaquinaId = 1, SegundosPorPeca = 25, VigenciaInicio = Dia }, Pcp);
    Igual((DateTime?)Dia, c.Ctx.TemposCiclo.Obter(1)!.VigenciaFim);
});
T("UC17: relatório exportado em CSV com BOM e cabeçalho", () =>
{
    var c = new Cenario(); c.TurnoPadrao();
    var bytes = c.Relatorios.Exportar(TipoRelatorio.Paradas, Dia, Dia.AddDays(1));
    Verdade(bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()));
    var texto = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
    Verdade(texto.StartsWith("maquina;inicio;fim")); Verdade(texto.Contains("TOR-01"));
});
T("UC18: histórico do equipamento mostra falhas e o intervalo entre elas", () =>
{
    var c = new Cenario();
    c.Enviar(Estado("06:00", EstadoMaquina.Produzindo), Estado("07:00", EstadoMaquina.ParadaNaoPlanejada), Estado("07:30", EstadoMaquina.Produzindo),
        Estado("10:00", EstadoMaquina.ParadaNaoPlanejada), Estado("10:20", EstadoMaquina.Produzindo));
    c.Paradas.Classificar(c.ParadaEm("07:00").Id, 1, Operador);
    c.Paradas.Classificar(c.ParadaEm("10:00").Id, 1, Operador);
    var falhas = c.Relatorios.HistoricoDoEquipamento(1).Where(e => e.Tipo == "Falha").ToList();
    Igual(2, falhas.Count); Igual((TimeSpan?)TimeSpan.FromHours(3), falhas[0].IntervaloDesdeAnterior);
});

// ------------------------------------------------------------------ Entrega final: guardas das máquinas de estado
T("UC08 E3: abrir ordem não liberada é recusado sem encerrar a que está em execução", () =>
{
    var c = new Cenario();
    c.Ordens.Abrir(1, Operador);
    c.Ordens.Abrir(2, Operador);                                    // OP-1 encerrada, OP-2 em execução
    Lanca<RegraDeNegocioException>(() => c.Ordens.Abrir(1, Operador)); // guarda [Situacao == Liberada] falha
    Igual(SituacaoOrdem.EmExecucao, c.Ctx.Ordens.Obter(2)!.Situacao);
    Igual((DateTime?)null, c.Ctx.Ordens.Obter(2)!.Encerramento);
});
T("UC07: intervenção recusada não muda a situação do chamado", () =>
{
    var c = new Cenario();
    var ch = c.Manutencao.AbrirChamado(1, null, "Ruído no eixo", 4, Lider);
    Lanca<RegraDeNegocioException>(() => c.Manutencao.RegistrarAtendimento(ch.Id, Tecnico, " ", "Troca", null));
    Igual(SituacaoChamado.Aberto, c.Ctx.Chamados.Obter(ch.Id)!.Situacao);
});
T("UC06 E1: notificação falha, é reenviada e, entregue, não volta a falhar", () =>
{
    var c = new Cenario();
    var ch = c.Manutencao.AbrirChamado(1, null, "Ruído no eixo", 4, Lider);
    var n = c.Ctx.Notificacoes.Single(x => x.ChamadoManutencaoId == ch.Id);
    c.Manutencao.EntregarNotificacao(n.Id, false);
    Igual(SituacaoNotificacao.Falha, n.Situacao);
    c.Manutencao.EntregarNotificacao(n.Id, true);
    Igual(SituacaoNotificacao.Entregue, n.Situacao); Igual(2, n.Tentativas);
    Lanca<RegraDeNegocioException>(() => c.Manutencao.EntregarNotificacao(n.Id, false));
    Igual(SituacaoNotificacao.Entregue, n.Situacao); Igual(2, n.Tentativas);
});

// ------------------------------------------------------------------ execução
var falhas = 0;
for (var i = 0; i < testes.Count; i++)
{
    try { testes[i].Corpo(); Console.WriteLine($"  ok  {i + 1,2}. {testes[i].Nome}"); }
    catch (Exception e) { falhas++; Console.WriteLine($"FALHA {i + 1,2}. {testes[i].Nome}\n        {e.GetType().Name}: {e.Message}"); }
}
Console.WriteLine($"\n{testes.Count - falhas} de {testes.Count} testes passaram.");
return falhas == 0 ? 0 : 1;

static void Verdade(bool condicao) { if (!condicao) throw new Exception("condição esperada não foi satisfeita"); }
static void Igual<T>(T esperado, T obtido)
{
    if (esperado is System.Collections.IEnumerable a && obtido is System.Collections.IEnumerable b && esperado is not string)
    { if (!a.Cast<object>().SequenceEqual(b.Cast<object>())) throw new Exception("sequências diferentes"); return; }
    if (!EqualityComparer<T>.Default.Equals(esperado, obtido)) throw new Exception($"esperado <{esperado}>, obtido <{obtido}>");
}
static void Lanca<TE>(Action acao) where TE : Exception
{
    try { acao(); }
    catch (TE) { return; }
    throw new Exception($"esperava {typeof(TE).Name}");
}
static string PastaTemporaria()
{
    var p = Path.Combine(Path.GetTempPath(), "pm-testes-" + Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(p);
    return p;
}
