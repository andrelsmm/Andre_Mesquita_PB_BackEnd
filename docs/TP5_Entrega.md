# TP5: Implementação completa (Razor Pages + API REST)

**Sistema:** IntelliLine, apontamento automático de produção e paradas
**Disciplina:** Projeto de Bloco: Desenvolvimento Back-End (Infnet) · **Aluno:** André Mesquita
**Fase do RUP:** Construção, última iteração
**Entrega:** aplicação ASP.NET Core (.NET 8, C# 12) com interface em Razor Pages, API REST em `/api` e persistência em arquivos CSV.
**Resultado:** os 18 casos de uso do TP2 implementados e acessíveis por tela e por API. Os 23 requisitos do TP1 estão ligados a código, e 22 deles também a testes. São 42 testes automatizados, todos aprovados, e o build sai com 0 avisos, que o projeto trata como erro.

O TP4 especificou e implementou os 7 casos de uso detalhados. O TP5 implementa os componentes restantes e fecha a rastreabilidade de ponta a ponta, do requisito ao teste. A documentação completa do sistema está em [Documentacao.md](Documentacao.md).

## Como este documento responde ao enunciado

| Diretriz do TP5 | Como foi atendida | Seção |
|---|---|---|
| Implementar os componentes restantes do sistema | Os 11 casos de uso que faltavam (UC02, UC03, UC05, UC07, UC10 e UC13 a UC18), as 13 telas e os 11 controllers da API | [2](#2-componentes-implementados-nesta-entrega) |
| Opção C#: interface com Razor Pages (ASP.NET) | Razor Pages com o padrão POST-Redirect-GET; a API REST em `/api` atende o dispositivo e os sistemas externos | [4](#4-arquitetura) |
| Persistência em arquivos CSV | Todas as 21 coleções em CSV, como banco append-only em `dados/banco/` | [4.2](#42-persistência-em-csv) |
| Entity Framework Core, opcional | Não foi usado. Os serviços dependem só de `IContextoDados`, então um contexto EF Core troca o CSV sem tocar nas regras | [4.3](#43-por-que-não-entity-framework-core) |
| Todos os requisitos implementados | Matriz RF → caso de uso → classes → método → tela e API → teste | [3](#3-rastreabilidade-do-requisito-ao-teste) |

### O fio dos cinco TPs

| TP | Pergunta do enunciado | Resposta no projeto | Onde está |
|---|---|---|---|
| TP1 | Qual a intenção do sistema e quais os requisitos? | Substituir o apontamento em papel por registro automático; 5 perfis, RF01 a RF23 e 4 premissas | TP1 (PDF) |
| TP2 | Quem usa, o que faz e com que regras? | 9 atores, UC01 a UC18, 7 casos detalhados, RN01 a RN10 e 6 questões em aberto | TP2 (PDF) |
| TP3 | Que classes e dados sustentam os casos de uso? Como ler e gravar CSV? | 24 classes em 6 pacotes, dicionário de dados, 37 relacionamentos e a camada CSV em C# | TP3 (PDF); código em `src/Repositories` |
| TP4 | O que muda com o cliente e como os casos de uso viram métodos? | 16 mudanças, 7 casos de uso v2, sequência, comunicação, cabeçalhos e métodos | [TP4_Projeto.md](TP4_Projeto.md) |
| TP5 | O sistema inteiro funciona? | 18 casos de uso com tela e API, CSV como banco e 42 testes | este documento |

---

## 1. Como executar

Pré-requisito: .NET SDK 8 ou mais recente. O projeto usa `RollForward=Major`, então também roda com o SDK 9, 10 ou 11.

```powershell
dotnet build IntelliLine.sln          # 0 avisos, 0 erros
dotnet run --project src/Web          # http://localhost:5151
dotnet run --project testes/Testes    # 42 testes
```

* **Primeira execução.** Os exemplos de `dados/*.csv` são copiados para `dados/banco/`. Em seguida a linha do tempo de cada máquina é reconstruída a partir dos eventos, e um roteiro de uso roda pelos próprios serviços: apontamentos, um chamado atendido, refugo, conciliações e apurações. O roteiro está em `src/Web/Demonstracao.cs`.
* **Voltar ao estado inicial.** Apague a pasta `dados/banco/` e rode de novo.
* **Usuário atual.** É escolhido na barra superior, sem senha. Os serviços conferem o perfil do usuário escolhido (RN10): Ana (Operadora), Bruno (Líder), Carla (PCP), Diego (Manutenção) e Elisa (Gerência).

---

## 2. Componentes implementados nesta entrega

### 2.1 Casos de uso

O TP4 implementou os métodos dos 7 casos de uso detalhados no TP2 (UC01, UC04, UC06, UC08, UC09, UC11 e UC12). Esta entrega implementa os outros 11 e liga os 18 a telas e à API.

| UC | Caso de uso (TP2) | Implementado em | Serviço | Tela | API |
|---|---|---|---|---|---|
| UC01 | Coletar eventos do chão de fábrica | TP4 | `ServicoColeta` | Coleta (com simulador de dispositivo) | `POST /api/coleta/{dispositivoId}/eventos`, `GET /api/coleta/sem-coleta` |
| UC02 | Acompanhar a produção em tempo real | TP5 | `ServicoMonitoramento` | Painel (atualiza a cada 30 s) | `GET /api/monitoramento`, `…/linhas/{id}`, `…/maquinas/{id}` |
| UC03 | Notificar parada prolongada | TP5 | `ServicoParadas` | Paradas (botão de verificação) | `POST /api/paradas/notificacoes-prolongadas` |
| UC04 | Classificar parada | TP4 | `ServicoParadas` | Paradas | `GET /api/paradas/pendentes`, `POST /api/paradas/{id}/classificacao` |
| UC05 | Reclassificar apontamento | TP5 | `ServicoParadas` | Paradas (histórico de versões) | `PUT /api/paradas/{id}/classificacao`, `GET …/{id}/apontamentos` |
| UC06 | Abrir chamado de manutenção | TP4 | `ServicoManutencao`, `ServicoParadas` (A2) | Manutenção | `POST /api/chamados`, `POST /api/notificacoes/{id}/entrega` |
| UC07 | Registrar atendimento de manutenção | TP5 | `ServicoManutencao` | Manutenção | `POST /api/chamados/{id}/intervencoes`, `…/{id}/encerramento` |
| UC08 | Abrir e encerrar ordem de produção | TP4 | `ServicoOrdens` | Ordens; Importar CSV (ordens do ERP) | `GET /api/ordens`, `POST …/{id}/abertura`, `…/{id}/encerramento`, `GET …/{id}/consolidado` |
| UC09 | Corrigir atribuição retroativa | TP4 | `ServicoCorrecoes` | Correções | `GET /api/correcoes/periodos`, `POST …/periodos/{id}/ordem`, `…/turno`, `…/lancamentos`, `…/{id}/liberacao` |
| UC10 | Registrar refugo e retrabalho | TP5 | `ServicoQualidade` | Ordens (detalhe da ordem) | `POST /api/ordens/{id}/registros-qualidade` |
| UC11 | Conciliar contagem automática e conferida | TP4 | `ServicoConciliacao` | Conciliação | `POST /api/conciliacoes`, `…/{id}/tratamento`, `GET …/divergentes` |
| UC12 | Apurar indicadores de eficiência | TP4 | `ServicoIndicadores` | Indicadores | `POST /api/indicadores/apuracoes`, `…/apuracoes/{id}/recalculo`, `GET …/historico` |
| UC13 | Analisar causas de perda | TP5 | `ServicoAnalise` | Análise (Pareto e divergências) | `GET /api/analise/causas`, `…/divergencias` |
| UC14 | Comparar desempenho | TP5 | `ServicoAnalise` | Análise (comparativo) | `GET /api/analise/comparativo` |
| UC15 | Manter calendário de produção | TP5 | `ServicoCadastros` | Cadastros (turnos e paradas programadas) | `GET` e `POST /api/cadastros/turnos`, `…/paradas-programadas` |
| UC16 | Manter cadastros de produção | TP5 | `ServicoCadastros` | Cadastros; Importar CSV (validação) | `GET` e `POST /api/cadastros/{tipo}?usuarioId=` |
| UC17 | Emitir relatórios | TP5 | `ServicoRelatorios` | Relatórios | `GET /api/relatorios/{tipo}?inicio=&fim=` |
| UC18 | Consultar histórico do equipamento | TP5 | `ServicoRelatorios` | Manutenção (histórico) | `GET /api/maquinas/{id}/historico` |

### 2.2 Interface e API

* **13 telas em Razor Pages:** Painel, Paradas, Ordens, Conciliação, Correções, Manutenção, Indicadores, Análise, Relatórios, Cadastros, Coleta, Teste API e Importar CSV.
* **`PaginaBase`.** Base comum das páginas: guarda o usuário escolhido e executa cada comando. Sucesso e erro voltam como mensagem na própria página, no padrão POST-Redirect-GET.
* **11 controllers em `/api`.** Cada um só traduz a requisição e chama o serviço; não há regra de negócio no controller.
* **`FiltroDeErros`.** Converte as exceções de domínio em ProblemDetails: 403 para perfil sem permissão, 404 para recurso inexistente e 422 para regra violada.
* **Teste API.** Tela para chamar os endpoints sem ferramenta externa: escolhe o método e a rota, edita o corpo JSON e vê a resposta.

---

## 3. Rastreabilidade do requisito ao teste

Cada requisito do TP1 aparece com o caso de uso do TP2, as classes do TP3, o método que o implementa, o acesso pela tela e pela API e o teste que o comprova. Os números dos testes seguem a [seção 7](#7-testes).

| RF | Requisito (TP1, resumido) | UC | Classes de domínio | Método principal | Tela / API | Testes |
|---|---|---|---|---|---|---|
| RF01 | Situação atual de cada máquina | UC01, UC02 | PeriodoMaquina, DispositivoColeta | `ServicoMonitoramento.Situacao` | Painel / `GET /api/monitoramento` | 29 |
| RF02 | Quantidade da ordem e ritmo frente ao esperado | UC01, UC02 | PeriodoProducao, TempoCiclo, OrdemProducao | `ServicoColeta.AcumularContagens`, `ServicoMonitoramento.Situacao` | Painel / `GET /api/monitoramento/maquinas/{id}` | 14, 15, 29 |
| RF03 | Visão única das linhas, destacando as que exigem atenção | UC02 | Linha, Maquina | `ServicoMonitoramento.VisaoGeral` | Painel / `GET /api/monitoramento` | 29 |
| RF04 | Notificar quando a parada passa do limite da linha | UC03 | Linha, PeriodoParada, Notificacao | `ServicoParadas.NotificarParadasProlongadas` | Paradas / `POST /api/paradas/notificacoes-prolongadas` | sem teste dedicado; 29 cobre o destaque no painel |
| RF05 | Registrar toda parada automaticamente | UC01 | EventoColeta, PeriodoParada | `ServicoColeta.ReceberLote`, `DerivarPeriodos` | Coleta / `POST /api/coleta/{id}/eventos` | 9 a 13, 18 |
| RF06 | Classificar o motivo pela lista de causas | UC04 | Apontamento, CausaParada | `ServicoParadas.Classificar` | Paradas / `POST /api/paradas/{id}/classificacao` | 19, 20 |
| RF07 | Agrupar paradas curtas para classificar em conjunto | UC01 A3, UC04 A1 | PeriodoParada | `ServicoColeta.MarcarMicroparadas` | Paradas | 17 |
| RF08 | Líder reclassifica, preservando o anterior e o autor | UC05 | Apontamento | `ServicoParadas.Reclassificar` | Paradas / `PUT /api/paradas/{id}/classificacao` | 22 |
| RF09 | Chamado à manutenção em falha de equipamento | UC06, UC07 | ChamadoManutencao, Notificacao | `ServicoParadas.AbrirChamadoSeNecessario`, `ServicoManutencao.AbrirChamado` | Manutenção / `POST /api/chamados` | 21, 30, 41, 42 |
| RF10 | Abrir e encerrar a ordem de produção | UC08 | OrdemProducao | `ServicoOrdens.Abrir`, `Encerrar` | Ordens / `POST /api/ordens/{id}/abertura` | 23, 24, 40 |
| RF11 | Atribuir produção e paradas à ordem e ao turno | UC01, UC08 | PeriodoMaquina, Turno | `ServicoColeta.AplicarVersionamento`, `Turno.DiaDoTurno` | Coleta (linha do tempo) | 24, 28 |
| RF12 | Corrigir depois a ordem ou o turno de um período | UC09 | CorrecaoRetroativa, PeriodoMaquina | `ServicoCorrecoes.CorrigirOrdemDoPeriodo`, `LancarManual` | Correções / `POST /api/correcoes/periodos/{id}/ordem` | 31, 32, 33 |
| RF13 | Registrar refugo e retrabalho com motivo | UC10 | RegistroQualidade | `ServicoQualidade.Registrar` | Ordens / `POST /api/ordens/{id}/registros-qualidade` | 34 |
| RF14 | Confrontar a contagem automática com a conferida | UC11 | ContagemConferida, Conciliacao | `ServicoConciliacao.Conciliar` | Conciliação / `POST /api/conciliacoes` | 25 |
| RF15 | Apurar D, P, Q e OEE | UC12 | ApuracaoIndicador | `ServicoIndicadores.Apurar` | Indicadores / `POST /api/indicadores/apuracoes` | 26, 28 |
| RF16 | Ordenar as causas pelo tempo perdido | UC13 | Apontamento, CausaParada | `ServicoAnalise.RankingDeCausas` | Análise / `GET /api/analise/causas` | 35 |
| RF17 | Comparar desempenho | UC14 | ApuracaoIndicador | `ServicoAnalise.Comparar` | Análise / `GET /api/analise/comparativo` | 36 |
| RF18 | Recalcular após correção, mantendo o anterior | UC09, UC12 | ApuracaoIndicador | `ServicoIndicadores.ReapurarAfetadas`, `Recalcular` | Indicadores / `POST …/apuracoes/{id}/recalculo` | 27, 31 |
| RF19 | Evidenciar divergência entre o automático e o informado | UC11, UC13 | Conciliacao | `Conciliacao.Comparar`, `ServicoAnalise.DivergenciasPorCausa` | Conciliação, Análise / `GET /api/analise/divergencias` | 25 |
| RF20 | Manter o calendário de produção | UC15 | Turno, ParadaProgramada | `ServicoCadastros.Salvar<T>` | Cadastros / `POST /api/cadastros/turnos` | 28, 37 |
| RF21 | Manter os cadastros de produção | UC16 | Linha, Maquina, Produto, TempoCiclo, CausaParada | `ServicoCadastros.Salvar<T>`, `ImportadorCsv.Validar` | Cadastros, Importar CSV / `POST /api/cadastros/{tipo}` | 1 a 6, 37 |
| RF22 | Relatórios por período, exportáveis | UC17 | (consulta) | `ServicoRelatorios.Exportar` | Relatórios / `GET /api/relatorios/{tipo}` | 38 |
| RF23 | Histórico de paradas e intervenções por equipamento | UC07, UC18 | ChamadoManutencao, Intervencao | `ServicoRelatorios.HistoricoDoEquipamento` | Manutenção / `GET /api/maquinas/{id}/historico` | 30, 39, 41 |

**Premissas do TP1 no código:**

| Premissa | Como é garantida |
|---|---|
| O sistema só observa e registra | Não existe operação que envie comando ao equipamento: a coleta só recebe eventos (RN04) |
| Nenhum valor muda sem correção, autor e momento | Versões de período e de apontamento, `CorrecaoRetroativa` com justificativa e CSV append-only (RN03, RN08) |
| Apontamento manual pelo líder, identificado como tal | Lançamento manual do UC09 A3, com origem `Manual` no período |
| Cada perfil acessa o que é da sua função | `ServicoBase.ExigirPerfil` em toda escrita; nenhuma análise agrupa por operador (RN10) |

---

## 4. Arquitetura

### 4.1 Projetos e dependências

| Projeto | Responsabilidade | Depende de |
|---|---|---|
| `Models` | Entidades, enumerações, regras locais (`Apontamento.Classificar`, `Turno.DiaDoTurno`), exceções de domínio, requisições e resultados | — |
| `Interfaces` | Contratos: `IRepositorio<T>`, `IContextoDados`, `IRelogio` e os 12 serviços | Models |
| `Repositories` | Camada CSV do TP3 (leitor RFC 4180, mapeadores), repositórios CSV e em memória, contextos e importador | Models, Interfaces |
| `Services` | Regras de negócio: `ServicoBase` e 12 serviços, um por arquivo | Models, Interfaces |
| `Web` | Razor Pages, controllers, filtro de erros e composição (`Program.cs`) | todos |
| `testes/Testes` | Executor de testes próprio, sem pacotes externos | todos |

`Services` não referencia `Repositories`. Por isso o compilador impede que uma regra de negócio dependa do formato dos arquivos. A ligação entre os dois é feita só no `Program.cs`, por injeção de dependência.

### 4.2 Persistência em CSV

* **Um arquivo por coleção**, em `dados/banco/`: 21 arquivos, de `linhas.csv` a `apuracoes.csv`.
* **Append-only.** Toda gravação acrescenta uma linha. Ao carregar, vale a última linha de cada Id. O arquivo guarda o histórico completo exigido pela RN03 e pela RN08, e `IRepositorio<T>.Historico(id)` o lê de volta.
* **Formato:** separador `;`, UTF-8 com BOM, aspas no padrão RFC 4180, datas `yyyy-MM-dd HH:mm:ss`, decimais com vírgula, booleanos `1` e `0`, horas `hh:mm:ss` e enumerações pelo nome. Os cabeçalhos vêm das propriedades, em camelCase, com `id` primeiro.
* **Herança em arquivo único.** `periodos.csv` guarda as três subclasses de período, com a coluna `tipo` (Producao, Parada ou Preparacao) e as colunas próprias de cada uma.
* **Concorrência.** Os serviços leem e gravam os mesmos arquivos. Por isso um middleware com `SemaphoreSlim` deixa passar uma requisição de escrita por vez.

### 4.3 Por que não Entity Framework Core

O EF Core era opcional, e o CSV foi mantido por três razões:

1. O TP3 pediu leitura e escrita de CSV, e essa camada virou o próprio banco, sem um segundo mecanismo de persistência.
2. O histórico append-only atende a RN03 e a RN08 sem tabelas de auditoria.
3. O volume do protótipo (dezenas de máquinas e milhares de eventos) cabe em memória.

A troca continua barata. Uma classe `ContextoDadosEf` que implemente `IContextoDados` e uma linha no `Program.cs` (`AddSingleton<IContextoDados>(…)`) mudariam a persistência sem alterar serviço, tela ou teste. Os testes já fazem isso com `ContextoDadosMemoria`.

### 4.4 Decisões que atravessam o sistema

| Decisão | Motivo | Onde |
|---|---|---|
| Período nunca é apagado: muda por nova versão (`Versao + 1`, `SubstituidoPorId`) | RN03 e RN05 | `PeriodoMaquina.NovaVersao`, `ServicoColeta.AplicarVersionamento` |
| Apuração nunca é sobrescrita: cada uma é uma versão | RN08 | `ServicoIndicadores.Apurar` |
| Relógio injetado (`IRelogio`) | Testes determinísticos, com hora fixa | `RelogioSistema`, `RelogioFixo` |
| Parâmetros em um único objeto | Limites e tolerâncias num só lugar | `OpcoesAplicacao` |
| Erros de regra como exceções tipadas | Uma única tradução para HTTP e para mensagem de tela | `FiltroDeErros`, `PaginaBase.Executar` |

---

## 5. Dados de exemplo

* **Em `dados/`:**
  * 2 linhas, 7 máquinas (uma desativada), 3 dispositivos, 3 produtos e 6 tempos de ciclo;
  * 10 causas, uma delas com `;` dentro do texto entre aspas;
  * 5 usuários, 5 turnos (um cruza a meia-noite), 2 paradas programadas e 7 ordens;
  * 67 eventos, incluindo rollover do contador em 65535, um reinício e um evento retido.
* **Datas.** Os dados cobrem 23/11/2026, já encerrado, para demonstrar a RN09, e 04/12/2026, ainda aberto.
* **Em `dados/importacao/`:** `maquinas-com-erros.csv`, com erros propositais para a validação do TP3, e `ordens-erp.csv`, para a importação do ERP (UC08 A5).

---

## 6. Roteiro de demonstração (cerca de 10 minutos)

1. **Painel** (Elisa, Gerência). O TOR-01 está na ordem OP-2026-0103, com ritmo próximo de 120 pç/h. Os cartões em destaque mostram o motivo do alerta, como dispositivo em silêncio (UC02).
2. **Coleta.** Envie um lote pelo simulador (TOR-01 → Produzindo, 50 peças) e volte ao Painel: o estado mudou. Em **Teste API**, repita uma sequência: a resposta traz `duplicados: 1` (RN06).
3. **Paradas** (Ana, Operadora). Classifique as paradas pendentes de 04/12 com a causa C01 Quebra de ferramenta. Em **Manutenção**, o chamado aberto automaticamente aparece com a notificação (UC04, UC06 A2).
4. **Paradas** (Bruno, Líder). Reclassifique uma parada e abra o histórico: a versão anterior continua lá. Tente o mesmo como Ana e veja a recusa por perfil (UC05, RN10).
5. **Manutenção** (Diego). Registre o atendimento e encerre o chamado. O histórico do equipamento mostra o intervalo entre falhas (UC07, UC18).
6. **Correções** (Bruno). Corrija a ordem de um período de 23/11. Como o período está encerrado, a correção fica pendente. Troque para Carla (PCP) e libere: o período ganha a versão 2 e os indicadores são reapurados (UC09, RN09).
7. **Conciliação.** A OP-2026-0101 está divergente (1570 contra 1512). Trate a divergência e reapure o TOR-01 em **Indicadores**: a ressalva some e uma nova versão é gravada (UC11, UC12, RN08).
8. **Análise e Relatórios.** Veja o Pareto de causas e o comparativo por turno ou produto. Exporte as paradas em CSV e abra no Excel (UC13, UC14, UC17).
9. **Cadastros** (Carla). Inclua um tempo de ciclo: a vigência do anterior é encerrada (UC16). Em **Importar CSV**, valide `dados/importacao/maquinas-com-erros.csv` e veja cada linha rejeitada com o motivo; depois importe `ordens-erp.csv` (UC08 A5).

---

## 7. Testes

São 42 testes, todos aprovados, em `testes/Testes/Program.cs`. Rodam sobre o contexto em memória, com relógio fixo. Os testes 7 e 8 usam o contexto CSV de verdade, em uma pasta temporária.

| # | O que comprova | # | O que comprova |
|---|---|---|---|
| 1 | CSV: campo entre aspas com `;` e aspas escapadas | 21 | UC04/UC06: causa de falha abre chamado e notifica a manutenção |
| 2 | CSV: quebra de linha dentro de aspas | 22 | UC05/RN03: só o líder reclassifica; a versão anterior fica |
| 3 | CSV: linha inválida rejeitada com o motivo | 23 | UC08: abrir ordem encerra a que estava em execução |
| 4 | CSV: cabeçalho sem coluna obrigatória | 24 | UC08: encerramento consolida e marca o envio ao ERP |
| 5 | CSV: BOM e ida e volta com `;` no texto | 25 | UC11: dentro da tolerância concilia; fora diverge |
| 6 | CSV: enumeração por número é recusada | 26 | UC12: D 93,75%, P 88,89%, Q 97,5%, OEE 81,25% |
| 7 | Persistência: versões append-only | 27 | RN08: reapurar gera nova versão |
| 8 | Persistência: reabre períodos polimórficos e evento retido | 28 | RN07: turno que cruza a meia-noite |
| 9 | UC01/RN06: sequência repetida descartada | 29 | UC02/RF03: painel com estado, ordem e destaque |
| 10 | UC01 E3: marca futura fica retida | 30 | UC07: chamado só encerra após intervenção |
| 11 | UC01 E1: dispositivo desconhecido | 31 | UC09: correção cria versão e reapura |
| 12 | UC01 E4: evento inconsistente recusa o lote | 32 | UC09/RN09: pendente até o PCP liberar |
| 13 | RN01: linha do tempo contínua | 33 | UC09 A3: lançamento manual |
| 14 | UC01: contagem vira quantidade do período | 34 | UC10: refugo exige ordem e perfil |
| 15 | UC01 A2: rollover do contador | 35 | UC13: ranking de causas |
| 16 | UC01 A2: reinício marca descontinuidade | 36 | UC14: comparativo usa o cálculo da apuração |
| 17 | RN02: microparadas marcadas e agrupadas | 37 | UC15/UC16: perfil PCP, código único, vigência |
| 18 | RN05/RN03: evento atrasado gera versão | 38 | UC17: relatório CSV com BOM e cabeçalho |
| 19 | UC04/RN10: operador classifica, gerência não | 39 | UC18: histórico com intervalo entre falhas |
| 20 | UC04: observação obrigatória e causa inativa | 40 | UC08 E3: ordem não liberada é recusada sem encerrar a que está em execução |
| | | 41 | UC07: intervenção recusada não muda a situação do chamado |
| | | 42 | UC06 E1: notificação falha, é reenviada e, entregue, não volta a falhar |

O teste 26 é o mais completo e confere cada indicador com a conta feita à mão:

* **Disponibilidade.** Turno de 06:00 às 14:00, com 480 min programados e 450 min produzindo: D = 450 ÷ 480 = 93,75%.
* **Desempenho.** A 30 s por peça, 450 min comportam 900 peças. Foram produzidas 800: P = 800 ÷ 900 = 88,89%.
* **Qualidade.** Refugo de 20 peças, então 780 aprovadas: Q = 780 ÷ 800 = 97,5%.
* **OEE.** 0,9375 × 0,8889 × 0,975 = 81,25%.

Os testes 40 a 42 entraram na entrega final. Saíram do acompanhamento das máquinas de estado de `OrdemProducao`, `ChamadoManutencao` e `Notificacao`: quando uma guarda falha, o objeto precisa ficar no estado em que estava. Três métodos não cumpriam isso. Cada teste reproduz um desses defeitos e comprova a correção. A análise completa está na entrega consolidada, em [entrega/](entrega/).

---

## 8. Limitações conhecidas

| Limitação | Efeito | Próximo passo |
|---|---|---|
| Sem autenticação | O usuário é escolhido na tela e a API recebe o `usuarioId` no corpo. O perfil é conferido, mas a identidade não é comprovada | ASP.NET Core Identity ou token, com o usuário lido da sessão |
| Integração com o ERP simulada | As ordens entram por CSV; o envio ao ERP é só a marcação `EnviadaAoErp` | Cliente HTTP do ERP atrás de uma interface |
| Serviço de notificação simulado | A entrega ou falha é registrada pela tela ou pela API | Envio real (e-mail, mensageria) e reenvio automático |
| UC03 sem agendador | A verificação de parada prolongada roda quando alguém aciona a tela ou a API | Serviço em segundo plano (`BackgroundService`) chamando o mesmo método |
| Contagem da ordem soma todas as máquinas da linha | Em linha com máquinas em série, a mesma peça é contada mais de uma vez | Contar só a máquina final da linha |
| Correção em lote (UC09 A2) adiada | Cada correção trata um período | Aplicar a mesma correção a períodos contíguos |
| CSV como banco | Adequado ao volume do protótipo; cada escrita espera a anterior | Contexto EF Core (seção 4.3) |
| RF04 sem teste dedicado | A notificação de parada prolongada só é testada pelo destaque no painel | Teste de `NotificarParadasProlongadas`, incluindo a não repetição |
