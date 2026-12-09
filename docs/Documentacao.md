# IntelliLine: documentação do sistema

![IntelliLine](../src/Web/wwwroot/img/logo.png)

O IntelliLine aponta automaticamente a produção e as paradas do chão de fábrica. Dispositivos instalados nas máquinas enviam eventos de estado e de contagem, e o sistema monta, a partir deles, a linha do tempo de cada máquina. Sobre essa linha do tempo funcionam:

* a classificação de paradas;
* as ordens de produção;
* a conciliação de contagens;
* a manutenção;
* as correções retroativas;
* os indicadores de eficiência (OEE);
* as análises e os relatórios.

Este documento descreve o sistema inteiro: como executar, arquitetura, modelo de dados, regras de negócio, serviços, persistência, telas e API. O detalhamento das etapas está em [TP4_Projeto.md](TP4_Projeto.md), com revisão, diagramas de classes e de sequência e cabeçalhos de métodos, e em [TP5_Entrega.md](TP5_Entrega.md), com a entrega, o roteiro de demonstração e os testes.

## Sumário

1. [Visão geral](#1-visão-geral)
2. [Como executar](#2-como-executar)
3. [Arquitetura](#3-arquitetura)
4. [Modelo de domínio](#4-modelo-de-domínio)
5. [Regras de negócio](#5-regras-de-negócio)
6. [Serviços](#6-serviços)
7. [Cálculo dos indicadores](#7-cálculo-dos-indicadores)
8. [Persistência em CSV](#8-persistência-em-csv)
9. [Interface web](#9-interface-web)
10. [API REST](#10-api-rest)
11. [Parâmetros](#11-parâmetros)
12. [Testes](#12-testes)
13. [Limitações e evolução](#13-limitações-e-evolução)

---

## 1. Visão geral

### 1.1 Perfis de usuário

| Perfil | Usuário de exemplo | O que faz no sistema |
|---|---|---|
| Operador | Ana | Classifica paradas, abre e encerra ordens, registra refugo e retrabalho |
| Líder de produção | Bruno | Tudo do operador, mais reclassificar paradas, abrir chamados, corrigir períodos, tratar divergências |
| PCP | Carla | Cadastros e calendário, corrigir e liberar períodos encerrados, cancelar ordens |
| Manutenção | Diego | Registrar atendimento e encerrar chamados |
| Gerência | Elisa | Consulta painel, indicadores, análises e relatórios |

### 1.2 Glossário

| Termo | Significado |
|---|---|
| Período | Trecho contínuo da linha do tempo de uma máquina em um único estado: produção, parada ou preparação |
| Parada planejada | Parada prevista (refeição, manutenção preventiva, fora de turno) que não conta contra a disponibilidade |
| Microparada | Parada mais curta que o limite da linha (120 s por padrão); é marcada e agrupada, nunca descartada |
| Apontamento | Classificação de uma parada com uma causa; cada correção gera uma nova versão |
| Ordem de produção | Compromisso de produzir uma quantidade de um produto numa linha; vem do ERP |
| Contagem conferida | Contagem da Qualidade (aprovadas, refugadas, retrabalhadas) que é comparada com a automática |
| Conciliação | Comparação entre a contagem automática e a conferida, com tolerância percentual |
| Apuração | Fotografia dos indicadores de uma máquina num intervalo, guardada com número de versão |
| OEE | Eficiência global: disponibilidade × desempenho × qualidade |
| Rollover | Volta do contador do dispositivo ao zero depois do valor máximo (65535) |
| Evento retido | Evento com marca de tempo no futuro além da tolerância; é guardado, mas não entra na linha do tempo |
| Período encerrado | Período cujo fim é anterior a hoje menos 7 dias; corrigi-lo exige liberação do PCP |

---

## 2. Como executar

**Pré-requisito:** .NET SDK 8 ou mais recente. Com `RollForward=Major`, o projeto também roda nos SDKs 9, 10 e 11.

```powershell
dotnet build IntelliLine.sln
dotnet run --project src/Web          # site e API em http://localhost:5151
dotnet run --project testes/Testes    # 42 testes
```

**No VS Code:**
* F5 com a configuração *Web (Razor Pages + API)* compila, sobe o site e abre o navegador.
* A configuração *Testes* roda o executor de testes.

**Primeira execução:**
1. O sistema copia os CSV de exemplo de `dados/` para `dados/banco/`.
2. Reconstrói a linha do tempo de cada máquina a partir dos eventos.
3. Executa um roteiro de demonstração pelos próprios serviços, com as mesmas regras da interface, que deixa no banco:
   * paradas classificadas;
   * um chamado atendido;
   * refugo;
   * duas conciliações;
   * três apurações.

O roteiro está em `src/Web/Demonstracao.cs`.

**Voltar ao estado inicial:** pare o site, apague a pasta `dados/banco/` e rode de novo.

**Configuração opcional:** pode ser passada por linha de comando (`--PastaDados=...`) ou por variável de ambiente.

| Chave | Padrão | Uso |
|---|---|---|
| `PastaDados` | a pasta `dados/` encontrada subindo a partir do projeto | Onde estão os CSV de exemplo |
| `PastaBanco` | `<PastaDados>/banco` | Onde fica o banco em uso |

**Usuário atual:** é escolhido na barra superior do site. Não há login; o perfil escolhido é o que os serviços conferem.

---

## 3. Arquitetura

### 3.1 Projetos e dependências

```mermaid
flowchart LR
  Web["Web<br/>Razor Pages + API REST"] --> Services
  Web --> Repositories
  Services["Services<br/>regras de negócio"] --> Interfaces
  Repositories["Repositories<br/>CSV e memória"] --> Interfaces
  Interfaces["Interfaces<br/>contratos"] --> Models
  Services --> Models
  Repositories --> Models
  Models["Models<br/>entidades e regras locais"]
  Testes["testes/Testes"] --> Services
  Testes --> Repositories
```

| Projeto | Depende de | Responsabilidade |
|---|---|---|
| `src/Models` | nada | Entidades, enumerações, exceções de domínio, regras locais e records de requisição e resultado |
| `src/Interfaces` | Models | Contratos: `IRepositorio<T>`, `IContextoDados`, `IRelogio` e as 12 interfaces de serviço |
| `src/Repositories` | Models, Interfaces | Leitor e escritor CSV, mapeadores, repositórios em memória e CSV, contextos, preparação do banco e importador |
| `src/Services` | Models, Interfaces | Regras de negócio dos 18 casos de uso, um serviço por arquivo |
| `src/Web` | todos | Razor Pages, controllers da API, filtro de erros, formatação e composição da aplicação |
| `testes/Testes` | Models, Interfaces, Repositories, Services | Executor de testes sem pacotes externos |

Services não referencia Repositories: as regras de negócio só conhecem `IContextoDados`. Trocar a persistência (por EF Core, por exemplo) afeta apenas Repositories e a composição em `Program.cs`.

### 3.2 Estrutura de pastas

```
IntelliLine.sln
Directory.Build.props        configurações comuns (net8.0, C# 12, nullable, avisos como erro)
dados/                       CSV de exemplo; dados/banco/ é o banco em uso
dados/importacao/            arquivos com erros propositais para a tela Importar CSV
docs/                        documentação
src/Models/                  Base.cs, Cadastro.cs, Calendario.cs, Operacao.cs, Qualidade.cs,
                             ManutencaoEAnalise.cs, Enumeracoes.cs, Requisicoes.cs, Resultados.cs
src/Interfaces/              Contratos.cs
src/Repositories/            Repositorios.cs, Contextos.cs, Csv/CsvBase.cs, Csv/RegistroCsv.cs,
                             Csv/Mapeadores/Mapeadores.cs
src/Services/                Base.cs, Opcoes.cs, Relogios.cs e um arquivo por serviço:
                             Coleta, Paradas, Ordens, Conciliacao, Indicadores, Monitoramento,
                             Manutencao, Correcoes, Qualidade, Analise, Cadastros, Relatorios
src/Web/                     Program.cs, Infra.cs, Demonstracao.cs, Controllers/, Pages/, wwwroot/
testes/Testes/               Program.cs (42 testes), Cenario.cs (cenário em memória)
```

Na pasta `Services`, o arquivo leva o assunto (`Coleta.cs`) e a classe mantém o prefixo (`ServicoColeta`). Sem o prefixo, as classes colidiriam com nomes que já existem no modelo: a entidade `Conciliacao` e os namespaces `Models.Qualidade` e `Models.Analise`.

### 3.3 Caminho de uma requisição

1. O navegador envia um formulário a uma página (por exemplo `POST /Paradas?handler=Classificar`), ou um cliente chama a API (`POST /api/paradas/{id}/classificacao`).
2. Se a requisição grava, o middleware de `Program.cs` espera a vez num `SemaphoreSlim`. Só uma escrita roda por vez.
3. O `PageModel` ou o controller converte a entrada e chama o serviço, por exemplo `IServicoParadas.Classificar`.
4. O serviço confere o perfil (`ExigirPerfil`), valida as regras, altera as entidades e grava pelo `IContextoDados`.
5. O repositório CSV acrescenta uma linha no arquivo da coleção.
6. Em caso de violação de regra, o serviço lança uma exceção de domínio:
   * na página, `PaginaBase.Executar` mostra a mensagem;
   * na API, `FiltroDeErros` devolve 403, 404 ou 422 em formato ProblemDetails.

### 3.4 Composição

Tudo é registrado como singleton em `src/Web/Program.cs`:

* o contexto CSV, `IContextoDados`, que é único porque guarda em memória o conteúdo dos arquivos;
* o relógio, `IRelogio` → `RelogioSistema`;
* os parâmetros, `OpcoesAplicacao`;
* o importador, `ImportadorCsv`;
* os 12 serviços, que não guardam estado próprio.

Nos testes, a montagem é feita à mão, com `ContextoDadosMemoria` e `RelogioFixo`.

### 3.5 Concorrência

* `RepositorioMemoria<T>` protege o dicionário com `lock` e devolve cópias nas enumerações.
* As requisições que gravam passam uma por vez pelo semáforo do `Program.cs`, porque um serviço lê e grava vários repositórios na mesma operação.
* Leituras (GET e HEAD) não esperam.

---

## 4. Modelo de domínio

Todas as entidades herdam de `EntidadeInt` (Id `int`) ou `EntidadeLong` (Id `long`, para coleções de volume alto). As duas implementam `IEntidade.Chave` de forma explícita; é por essa chave que o repositório genérico trabalha.

### 4.1 Entidades

| Grupo (namespace) | Entidade | Descrição | Comportamento próprio |
|---|---|---|---|
| Cadastro | `Linha` | Conjunto ordenado de máquinas; limites de microparada e de parada prolongada | `EhMicroparada`, `EhParadaProlongada` |
| Cadastro | `Maquina` | Equipamento com posição na linha | |
| Cadastro | `DispositivoColeta` | Equipamento que envia eventos; guarda a última sequência aceita | `RegistrarRecebimento`, `EmSilencio` |
| Cadastro | `Produto` | Item produzido | |
| Cadastro | `TempoCiclo` | Segundos por peça de um produto numa máquina, com vigência | `VigenteEm` |
| Cadastro | `CausaParada` | Causa com categoria; pode ser planejada, exigir observação e abrir chamado | |
| Cadastro | `Usuario` | Pessoa com matrícula e perfil | |
| Calendario | `Turno` | Faixa de horário de uma linha em dias da semana (1 = segunda … 7 = domingo) | `DiaDoTurno`, `Atende`, `IntervalosEntre` |
| Calendario | `ParadaProgramada` | Intervalo previsto sem produção | |
| Operacao | `EventoColeta` | Registro bruto recebido do dispositivo, guardado como chegou | |
| Operacao | `PeriodoMaquina` (abstrata) | Trecho da linha do tempo, com versão | `Encerrar`, `SobreposicaoCom`, `NovaVersao`, `SubstituirPor`, `Assinatura` |
| Operacao | `PeriodoProducao` | Período produzindo, com contadores e quantidade | |
| Operacao | `PeriodoParada` | Período parado: planejada, microparada, fora de turno, notificada | `ExigeClassificacao` |
| Operacao | `PeriodoPreparacao` | Troca de produto ou ajuste | |
| Operacao | `OrdemProducao` | Ordem vinda do ERP | `Iniciar`, `Encerrar`, `Cancelar`, `AdicionarPeriodo` |
| Operacao | `Apontamento` | Causa atribuída a uma parada, com versão | `Classificar` (fábrica), `Reclassificar` |
| Operacao | `CorrecaoRetroativa` | Registro de auditoria de uma correção, aplicada ou pendente | `Registrar` (fábrica), `LiberarPorPcp` |
| Qualidade | `RegistroQualidade` | Refugo ou retrabalho informado | `Registrar` (fábrica) |
| Qualidade | `ContagemConferida` | Contagem da Qualidade para uma ordem num intervalo | `Total` |
| Qualidade | `Conciliacao` | Comparação automática × conferida | `Comparar` (fábrica), `Tratar` |
| Manutencao | `ChamadoManutencao` | Solicitação de atendimento, automática ou manual | `IniciarAtendimento`, `Encerrar`, `TempoAtendimento` |
| Manutencao | `Intervencao` | Atendimento executado num chamado | `Registrar` (fábrica) |
| Analise | `ApuracaoIndicador` | Indicadores de um intervalo, com versão e ressalvas | `Disponibilidade`, `Desempenho`, `Qualidade`, `EficienciaGlobal` |
| Analise | `Notificacao` | Aviso para líderes ou manutenção, com tentativas de entrega | `MarcarEntregue`, `RegistrarFalha` |

As relações em memória `Linha.Maquinas` e `OrdemProducao.PeriodosProducao` são reconstituídas por `IContextoDados.ReconstituirRelacoes()`. Nos arquivos, as entidades se ligam apenas por Id.

### 4.2 Enumerações

| Enumeração | Valores |
|---|---|
| `PerfilUsuario` | Operador, LiderProducao, Pcp, Manutencao, Gerencia |
| `EstadoMaquina` | Produzindo, Preparacao, ParadaPlanejada, ParadaNaoPlanejada, ForaDeTurno |
| `CategoriaCausa` | FalhaEquipamento, FaltaMaterial, TrocaDeProduto, QualidadeDeProcesso, FaltaDeOperador, Organizacional, Externa |
| `OrigemRegistro` | Automatica, Manual |
| `TipoEvento` | MudancaEstado, Contagem |
| `SituacaoEvento` | Incorporado, Duplicado, Retido |
| `SituacaoOrdem` | Liberada, EmExecucao, Encerrada, Cancelada |
| `TipoRegistroQualidade` | Refugo, Retrabalho |
| `SituacaoConciliacao` | Conciliada, Divergente, Tratada |
| `SituacaoChamado` | Aberto, EmAtendimento, Encerrado |
| `SituacaoNotificacao` | Pendente, Entregue, Falha |
| `CriterioComparacao` | Maquina, Linha, Turno, Produto |
| `TipoRelatorio` | Indicadores, Paradas, Producao, Manutencao |

### 4.3 Exceções de domínio

| Exceção | Quando | Resposta da API |
|---|---|---|
| `RegraDeNegocioException` | Regra violada (ordem não liberada, justificativa vazia, sobreposição...) | 422 |
| `PermissaoNegadaException` (herda da anterior) | Perfil sem permissão ou usuário inativo | 403 |
| `RecursoNaoEncontradoException` (herda da primeira) | Id inexistente | 404 |

### 4.4 Versionamento

Nada é apagado:

* **Períodos.** Uma correção, ou um evento atrasado que muda um período já fechado, cria uma cópia com `Versao + 1`. O período anterior recebe `SubstituidoPorId` apontando para a cópia. `Vigente` é verdadeiro quando `SubstituidoPorId` é nulo, e `ServicoBase.PeriodoVigente` segue a cadeia a partir de qualquer versão.
* **Apontamentos.** `Reclassificar` cria um novo apontamento com `Versao + 1` e marca o anterior como não vigente.
* **Apurações.** Cada apuração do mesmo intervalo, máquina, turno e ordem recebe `VersaoDados` = maior versão existente + 1.

### 4.5 Records de entrada e saída

Os corpos da API são records em `Models.Requisicoes` (por exemplo `EventoRequisicao`, `ClassificacaoRequisicao`, `ApuracaoRequisicao`). As respostas compostas são records em `Models.Resultados`:

| Record | Para que serve |
|---|---|
| `ResultadoLote` | Resposta da coleta |
| `ResultadoAbertura` | Abertura de ordem |
| `ApontamentoConsolidado` | Envio ao ERP |
| `PainelMaquina` | Painel |
| `PerdaPorCausa` | Pareto de perdas |
| `DivergenciaPorCausa` | Divergências de contagem por causa |
| `ItemComparativo` e `Comparativo` | Comparação de desempenho |
| `EntradaHistorico` | Histórico do equipamento |

---

## 5. Regras de negócio

| Regra | Descrição | Implementação |
|---|---|---|
| RN01 | A linha do tempo é contínua: cada período termina onde o seguinte começa, e estados repetidos são fundidos. Parada planejada é definida pelo estado informado ou pela causa apontada | `ServicoColeta.DerivarPeriodos`, `ServicoBase.EhPlanejada` |
| RN02 | Parada mais curta que o limite da linha é microparada. Microparadas a até 10 minutos umas das outras formam um grupo, que pode ser classificado de uma vez | `ServicoColeta.MarcarMicroparadas`, `ServicoParadas.Classificar` |
| RN03 | Registro imutável: correções não apagam. Período fechado e apontamento ganham nova versão, e toda correção guarda autor, instante e justificativa | `PeriodoMaquina.NovaVersao`, `Apontamento.Reclassificar`, `RepositorioCsv<T>` |
| RN04 | Ausência de comando: o sistema só recebe eventos e nunca envia comando ao equipamento | `ColetaController` (apenas entrada) |
| RN05 | Evento em atraso entra pela marca de origem e a linha do tempo é refeita. Período aberto é atualizado no lugar; período fechado que muda ganha nova versão | `ServicoColeta.ReconstruirLinhaDoTempo`, `AplicarVersionamento` |
| RN06 | O par (dispositivo, sequência) é aceito uma única vez; reenvios são contados como duplicados | `ServicoColeta.ReceberLote` |
| RN07 | Turno que cruza a meia-noite pertence ao dia em que começou | `Turno.DiaDoTurno` |
| RN08 | Cada apuração é uma nova versão; a anterior fica no histórico. Correções reapuram as apurações afetadas | `ServicoIndicadores.Apurar`, `ReapurarAfetadas` |
| RN09 | Corrigir período encerrado (fim anterior a hoje menos 7 dias) exige liberação do PCP; o pedido de outro perfil fica pendente | `ServicoCorrecoes.Processar`, `LiberarPeriodoEncerrado` |
| RN10 | Cada operação exige perfis específicos; nenhuma análise é agrupada por operador | `ServicoBase.ExigirPerfil` |

Outras regras dos casos de uso:

* **Coleta (UC01):**
  * Um lote com evento inválido (mudança de estado sem estado, contagem sem contador, contador negativo) é recusado inteiro.
  * Dispositivo desconhecido também recusa o lote.
  * Evento com marca de tempo mais de 5 minutos no futuro fica retido.
* **Contador (UC01 A2):**
  * Queda com o valor anterior nos 10% finais da escala e o novo nos 10% iniciais é rollover: soma `limite − anterior + atual + 1`.
  * Qualquer outra queda é reinício do equipamento: marca descontinuidade e não estima produção.
* **Chamado automático (UC06):** causa de categoria FalhaEquipamento com `AbreChamadoAutomatico` abre um chamado (criticidade 3) e uma notificação para a manutenção. Se já houver chamado aberto para a máquina, ele é reaproveitado.
* **Parada prolongada (UC03):** uma parada não planejada aberta há mais tempo que o limite da linha gera uma única notificação aos líderes.
* **Conciliação (UC11):** a diferença relativa até a tolerância (2% por padrão, ou a informada no envio) concilia; acima dela, diverge. A divergência é tratada por Líder ou PCP, com a causa registrada.
* **Ordens (UC08):**
  * Abrir uma ordem encerra automaticamente a que estava em execução na mesma linha e marca essa ordem como enviada ao ERP.
  * O encerramento consolida produção, refugo, retrabalho e tempo de parada.
* **Chamados (UC07):** um chamado só é encerrado depois de ter ao menos uma intervenção.
* **Lançamento manual (UC09 A3):** só é aceito em intervalo sem coleta, no passado e sem sobrepor outro período.

---

## 6. Serviços

Todos herdam de `ServicoBase`, que oferece `ExigirPerfil`, `Exigir` (404), `Validar` (422), `PeriodoVigente`, `ApontamentosVigentes`, `EhPlanejada` e `OrdemEmExecucaoNaLinha`.

| Serviço (arquivo) | Casos de uso | Operações | Perfis exigidos |
|---|---|---|---|
| `ServicoColeta` (Coleta.cs) | UC01 | `ReceberLote`, `DispositivosSemColeta`, `ReconstruirLinhaDoTempo` | Nenhum: quem chama é o dispositivo |
| `ServicoParadas` (Paradas.cs) | UC03, UC04, UC05, UC06 A2 | `ParadasPendentes`, `Classificar`, `Reclassificar`, `HistoricoDoApontamento`, `NotificarParadasProlongadas` | Classificar: Operador ou Líder. Reclassificar: Líder |
| `ServicoOrdens` (Ordens.cs) | UC08 | `Listar`, `ImportarDoErp`, `Abrir`, `Encerrar`, `Cancelar`, `Consolidar` | Abrir e Encerrar: Operador, Líder ou PCP. Cancelar: Líder ou PCP |
| `ServicoConciliacao` (Conciliacao.cs) | UC11 | `Conciliar`, `Tratar`, `Divergentes` | Tratar: Líder ou PCP |
| `ServicoIndicadores` (Indicadores.cs) | UC12 | `Calcular`, `Apurar`, `Recalcular`, `Historico`, `ReapurarAfetadas` | Nenhum |
| `ServicoMonitoramento` (Monitoramento.cs) | UC02 | `Situacao`, `VisaoDaLinha`, `VisaoGeral` | Nenhum (consulta) |
| `ServicoManutencao` (Manutencao.cs) | UC06 manual, UC07 | `AbrirChamado`, `RegistrarAtendimento`, `Encerrar`, `Chamados`, `Intervencoes`, `EntregarNotificacao` | Abrir: Líder. Atender: Manutenção. Encerrar: Manutenção ou Líder |
| `ServicoCorrecoes` (Correcoes.cs) | UC09 | `PeriodosDoIntervalo`, `CorrigirOrdemDoPeriodo`, `CorrigirTurnoDoPeriodo`, `LancarManual`, `LiberarPeriodoEncerrado`, `AguardandoLiberacao` | Corrigir e lançar: Líder ou PCP. Liberar: PCP |
| `ServicoQualidade` (Qualidade.cs) | UC10 | `Registrar`, `DaOrdem` | Operador ou Líder |
| `ServicoAnalise` (Analise.cs) | UC13, UC14 | `RankingDeCausas`, `DivergenciasPorCausa`, `Comparar` | Nenhum (consulta) |
| `ServicoCadastros` (Cadastros.cs) | UC15, UC16 | `Listar<T>`, `Salvar<T>` | Salvar: PCP |
| `ServicoRelatorios` (Relatorios.cs) | UC17, UC18 | `Exportar`, `HistoricoDoEquipamento` | Nenhum (consulta) |

O monitoramento destaca uma máquina (RF03) em três situações:
* todos os dispositivos dela estão em silêncio além da tolerância;
* há uma parada não planejada em andamento, com aviso extra se passou do limite de parada prolongada;
* o ritmo da ordem está abaixo de 80% do esperado pelo tempo de ciclo.

---

## 7. Cálculo dos indicadores

`ServicoIndicadores.Calcular` (`src/Services/Indicadores.cs`) segue cinco passos:

1. **Calendário.** União das ocorrências dos turnos da linha no intervalo, menos as paradas programadas. Sem calendário, a apuração é recusada (422).
2. **Separação do tempo.** Cada período vigente da máquina é recortado pelo calendário e somado em produzindo, preparação, parada planejada ou não planejada. **Tempo programado** = calendário − parada planejada.
3. **Quantidade produzida.** Soma dos períodos de produção. Um período que passa da borda do intervalo entra proporcionalmente.
4. **Quantidade esperada.** Tempo produzindo ÷ segundos por peça do tempo de ciclo vigente (produto da ordem × máquina).
5. **Quantidade aprovada.** Se há contagem conferida, aplica a proporção aprovada/total; senão, usa produzida − refugo registrado.

Os fatores ficam entre 0 e 1 e são arredondados para 4 casas:

| Indicador | Fórmula |
|---|---|
| Disponibilidade (D) | tempo produzindo ÷ tempo programado |
| Desempenho (P) | quantidade produzida ÷ quantidade esperada |
| Qualidade (Q) | quantidade aprovada ÷ quantidade produzida |
| Eficiência global (OEE) | D × P × Q |

**Ressalvas gravadas com a apuração:**

* **Sem tempo de ciclo ou sem ordem:** o desempenho e o OEE ficam nulos (`DesempenhoIncompleto`).
* **Parada sem apontamento:** a apuração fica provisória.
* **Conciliação divergente não tratada** na ordem.

Exemplo do teste 26: D = 93,75%, P = 88,89%, Q = 97,5% e OEE = 81,25%.

---

## 8. Persistência em CSV

### 8.1 Formato

* Separador `;`, aspas no padrão RFC 4180 (aspas duplicadas dentro do campo, quebra de linha permitida entre aspas).
* UTF-8 com BOM, para o Excel reconhecer a codificação.
* Datas `yyyy-MM-dd HH:mm:ss`; decimais com vírgula; booleanos `1`/`0`; durações `hh:mm:ss`.
* Enumerações gravadas pelo nome (valor numérico é rejeitado).
* Primeira linha com os nomes das colunas em camelCase, `id` primeiro. As colunas podem vir em qualquer ordem; faltar uma obrigatória recusa o arquivo.

### 8.2 Append-only

`RepositorioCsv<T>` herda de `RepositorioMemoria<T>`.

* **Ao abrir:** lê o arquivo inteiro e a última linha de cada Id prevalece.
* **A cada `Adicionar` ou `Salvar`:** acrescenta uma linha no fim do arquivo. Se o conteúdo for igual ao da última linha daquele Id, nada é gravado.
* **`Historico(id)`:** relê o arquivo e devolve todas as versões daquele Id.

### 8.3 Arquivos do banco (`dados/banco/`)

| Arquivo | Entidade | Mapeador |
|---|---|---|
| linhas.csv | Linha | reflexão |
| maquinas.csv | Maquina | `MapeadorMaquina` |
| dispositivos.csv | DispositivoColeta | reflexão |
| produtos.csv | Produto | reflexão |
| tempos-ciclo.csv | TempoCiclo | reflexão |
| causas.csv | CausaParada | `MapeadorCausaParada` |
| usuarios.csv | Usuario | reflexão |
| turnos.csv | Turno | reflexão |
| paradas-programadas.csv | ParadaProgramada | reflexão |
| eventos.csv | EventoColeta | `MapeadorEventoColeta` |
| periodos.csv | PeriodoProducao, PeriodoParada, PeriodoPreparacao (coluna `tipo`) | `MapeadorPeriodo` |
| ordens.csv | OrdemProducao | `MapeadorOrdemProducao` |
| apontamentos.csv | Apontamento | reflexão |
| correcoes.csv | CorrecaoRetroativa | reflexão |
| registros-qualidade.csv | RegistroQualidade | reflexão |
| contagens-conferidas.csv | ContagemConferida | reflexão |
| conciliacoes.csv | Conciliacao | reflexão |
| chamados.csv | ChamadoManutencao | reflexão |
| intervencoes.csv | Intervencao | reflexão |
| notificacoes.csv | Notificacao | reflexão |
| apuracoes.csv | ApuracaoIndicador | reflexão |

"Reflexão" é o `MapeadorReflexao<T>`. Ele usa as propriedades públicas simples (com get e set) e sabe, pela anotação de nulidade, se um texto aceita vazio. Os mapeadores escritos à mão validam regras próprias de cada arquivo, como a consistência entre tipo de evento, estado e contador.

### 8.4 Importação e validação

A tela **Importar CSV** valida um arquivo de máquinas, causas, ordens ou eventos e mostra:

* as linhas aceitas;
* as linhas rejeitadas, cada uma com o número da linha e o motivo;
* o percentual aproveitado.

No caso das ordens, as aceitas podem ser incluídas como ordens liberadas, o que simula a integração com o ERP. A pasta `dados/importacao/` traz exemplos com erros propositais.

### 8.5 Dados de exemplo

| Item | Quantidade e detalhes |
|---|---|
| Linhas | 2 (L1 usinagem, L2 montagem) |
| Máquinas | 7, uma desativada |
| Dispositivos de coleta | 3 |
| Produtos | 3 |
| Tempos de ciclo | 6 |
| Causas | 10, uma inativa e uma com `;` no texto |
| Usuários | 5, um por perfil |
| Turnos | 5, um deles de 22h a 6h |
| Paradas programadas | 2 |
| Ordens | 7 |
| Eventos | 67, com rollover do contador, um reinício e um evento retido |

Os dias usados são 23/11/2026 e 04/12/2026:
* 23/11 é um período encerrado, que serve para demonstrar a RN09;
* 04/12 é um período aberto.

---

## 9. Interface web

O layout comum (`Pages/Shared/_Layout.cshtml`) mostra:

* a logo;
* o menu;
* o seletor de usuário, que grava o cookie `usuarioId`;
* as mensagens de sucesso e erro.

Toda ação usa Post/Redirect/Get: o handler executa o serviço, guarda a mensagem em `TempData` e redireciona.

| Tela | Rota | Casos de uso | Uso principal |
|---|---|---|---|
| Painel | `/` | UC02 | Cartão por máquina com estado, ordem, quantidade, ritmo e alerta; contadores de pendências (paradas sem apontamento, chamados abertos, correções aguardando PCP, divergências); atualiza a cada 30 s |
| Paradas | `/Paradas` | UC03, UC04, UC05 | Paradas pendentes, classificação (microparadas em bloco), reclassificação, histórico de versões, notificar paradas prolongadas |
| Ordens | `/Ordens` | UC08, UC10 | Lista por linha; abrir, encerrar, cancelar; consolidado; refugo e retrabalho |
| Conciliação | `/Conciliacoes` | UC11 | Informar contagem conferida, ver resultado, tratar divergência |
| Correções | `/Correcoes` | UC09 | Períodos de uma máquina com troca de ordem ou turno, lançamento manual, pendentes de liberação, correções aplicadas |
| Manutenção | `/Manutencao` | UC06, UC07, UC18 | Abrir chamado, registrar atendimento, encerrar, confirmar entrega de notificação, histórico do equipamento |
| Indicadores | `/Indicadores` | UC12 | Apurar por máquina, intervalo, turno e ordem; histórico de versões; recalcular |
| Análise | `/Analise` | UC13, UC14 | Pareto de perdas por causa, divergências por causa, comparativo por máquina, linha, turno ou produto |
| Relatórios | `/Relatorios` | UC17 | Exportar indicadores, paradas, produção ou manutenção em CSV |
| Cadastros | `/Cadastros` | UC15, UC16 | Formulário genérico para linhas, máquinas, dispositivos, produtos, tempos de ciclo, causas, usuários, turnos e paradas programadas |
| Coleta | `/Eventos` | UC01 | Simulador de dispositivo, eventos recebidos, linha do tempo com todas as versões, reconstruir |
| Teste API | `/ApiTeste` | todos | Chamar qualquer endpoint da API pelo navegador: método, rota, corpo JSON e resposta com o código HTTP |
| Importar CSV | `/Importar` | UC08 A5, UC16 | Validação de arquivos (camada CSV do TP3) e importação de ordens do ERP |

---

## 10. API REST

Prefixo `/api`, JSON, enumerações como texto (`"Produzindo"`). Datas no formato ISO (`2026-12-04T10:00:00`). Nas operações restritas, o `usuarioId` vai no corpo (ou na query, nos cadastros).

### 10.1 Coleta e paradas

| Método | Rota | Corpo ou parâmetros | Retorno |
|---|---|---|---|
| POST | `/api/coleta/{dispositivoId}/eventos` | lista de `{ sequencia, instanteOrigem, tipo, estadoInformado?, contadorAcumulado? }` | `ResultadoLote` |
| GET | `/api/coleta/sem-coleta` | | dispositivos em silêncio |
| GET | `/api/paradas/pendentes?maquinaId=` | | paradas a classificar |
| POST | `/api/paradas/{id}/classificacao` | `{ causaId, usuarioId, observacao? }` | `Apontamento` |
| PUT | `/api/paradas/{id}/classificacao` | `{ causaId, usuarioId, observacao? }` | novo `Apontamento` |
| GET | `/api/paradas/{id}/apontamentos` | | todas as versões |
| POST | `/api/paradas/notificacoes-prolongadas` | | notificações geradas |

### 10.2 Ordens, qualidade e conciliação

| Método | Rota | Corpo ou parâmetros | Retorno |
|---|---|---|---|
| GET | `/api/ordens?linhaId=` | | ordens |
| POST | `/api/ordens/{id}/abertura` | `{ usuarioId }` | `ResultadoAbertura` |
| POST | `/api/ordens/{id}/encerramento` | `{ usuarioId }` | ordem |
| GET | `/api/ordens/{id}/consolidado` | | `ApontamentoConsolidado` |
| POST | `/api/ordens/{id}/registros-qualidade` | `{ ordemProducaoId, tipo, quantidade, motivo, usuarioId }` | `RegistroQualidade` |
| GET | `/api/ordens/{id}/registros-qualidade` | | registros da ordem |
| POST | `/api/conciliacoes` | `{ ordemProducaoId, periodoInicio, periodoFim, quantidadeAprovada, quantidadeRefugada, quantidadeRetrabalhada, toleranciaPercentual? }` | `Conciliacao` |
| POST | `/api/conciliacoes/{id}/tratamento` | `{ usuarioId, causa }` | `Conciliacao` |
| GET | `/api/conciliacoes/divergentes` | | conciliações divergentes |

### 10.3 Indicadores, monitoramento e análise

| Método | Rota | Corpo ou parâmetros | Retorno |
|---|---|---|---|
| POST | `/api/indicadores/apuracoes` | `{ maquinaId, inicio, fim, turnoId?, ordemProducaoId? }` | `ApuracaoIndicador` |
| POST | `/api/indicadores/apuracoes/{id}/recalculo` | | nova versão |
| GET | `/api/indicadores/historico?maquinaId=&inicio=&fim=&turnoId=&ordemProducaoId=` | | versões |
| GET | `/api/monitoramento` | | `PainelMaquina` de todas as máquinas ativas |
| GET | `/api/monitoramento/linhas/{id}` | | painel da linha |
| GET | `/api/monitoramento/maquinas/{id}` | | painel da máquina |
| GET | `/api/analise/causas?linhaId=&inicio=&fim=` | | `PerdaPorCausa` (Pareto) |
| GET | `/api/analise/comparativo?criterio=&inicio=&fim=` | | `Comparativo` |
| GET | `/api/analise/divergencias` | | `DivergenciaPorCausa` |

### 10.4 Manutenção, correções, relatórios e cadastros

| Método | Rota | Corpo ou parâmetros | Retorno |
|---|---|---|---|
| GET | `/api/chamados?abertos=` | | chamados |
| POST | `/api/chamados` | `{ maquinaId, periodoParadaId?, sintoma, criticidade, usuarioId }` | `ChamadoManutencao` |
| POST | `/api/chamados/{id}/intervencoes` | `{ usuarioId, diagnostico, acaoRealizada, pecasSubstituidas? }` | `Intervencao` |
| GET | `/api/chamados/{id}/intervencoes` | | intervenções |
| POST | `/api/chamados/{id}/encerramento` | `{ usuarioId }` | chamado |
| POST | `/api/notificacoes/{id}/entrega?sucesso=` | | notificação |
| GET | `/api/maquinas/{id}/historico` | | `EntradaHistorico` (UC18) |
| GET | `/api/correcoes/periodos?maquinaId=&inicio=&fim=` | | períodos vigentes |
| POST | `/api/correcoes/periodos/{id}/ordem` | `{ ordemProducaoId?, usuarioId, justificativa }` | `CorrecaoRetroativa` |
| POST | `/api/correcoes/periodos/{id}/turno` | `{ turnoId?, usuarioId, justificativa }` | `CorrecaoRetroativa` |
| POST | `/api/correcoes/lancamentos` | `{ maquinaId, inicio, fim, estado, usuarioId, justificativa }` | `CorrecaoRetroativa` |
| POST | `/api/correcoes/{id}/liberacao` | `{ usuarioId }` | correção aplicada |
| GET | `/api/correcoes/pendentes` | | aguardando liberação |
| GET | `/api/relatorios/{tipo}?inicio=&fim=` | tipo: Indicadores, Paradas, Producao, Manutencao | arquivo CSV |
| GET | `/api/cadastros/{tipo}` | tipo: linhas, maquinas, dispositivos, produtos, tempos-ciclo, causas, usuarios, turnos, paradas-programadas | lista |
| POST | `/api/cadastros/{tipo}?usuarioId=` | entidade em JSON (com `id` para alterar) | entidade gravada |

### 10.5 Erros

Violações de regra voltam no formato ProblemDetails:

```json
{ "title": "Perfil sem permissão", "status": 403,
  "detail": "O perfil Operador não pode executar esta operação (exige LiderProducao)." }
```

| Status | Significado |
|---|---|
| 400 | Requisição mal formada (validação automática do `[ApiController]`) |
| 403 | Perfil sem permissão ou usuário inativo |
| 404 | Recurso inexistente |
| 422 | Regra de negócio violada |

---

## 11. Parâmetros

Os parâmetros ficam em `OpcoesAplicacao` (`src/Services/Opcoes.cs`), com os valores padrão abaixo.

| Parâmetro | Padrão | Uso |
|---|---|---|
| `LimiteContador` | 65535 | Valor máximo do contador do dispositivo (rollover) |
| `ToleranciaRelogioFuturo` | 5 min | Acima disso, o evento fica retido |
| `JanelaAgrupamentoMicroparada` | 10 min | Distância máxima entre microparadas do mesmo grupo |
| `ToleranciaConciliacaoPercentual` | 2% | Diferença aceita na conciliação |
| `DiasParaFechamento` | 7 | Idade a partir da qual o período está encerrado (RN09) |
| `FracaoRitmoAtencao` | 0,8 | Ritmo abaixo desta fração do esperado destaca a máquina |

Os limites por linha (microparada e parada prolongada) e a tolerância de silêncio por dispositivo são campos dos cadastros correspondentes.

---

## 12. Testes

O projeto `testes/Testes` tem um executor próprio, sem pacotes externos:
* cada teste é numerado e roda sobre um cenário novo, com contexto em memória e relógio fixo em 04/12/2026 15:00;
* os testes de CSV usam uma pasta temporária;
* o processo termina com código 1 se algum teste falhar.

| Faixa | Assunto |
|---|---|
| 1–6 | Camada CSV: aspas, quebra de linha no campo, rejeição com motivo, cabeçalho inválido, BOM, enumeração numérica |
| 7–8 | Persistência: versões append-only, reabertura de períodos polimórficos e de eventos retidos |
| 9–18 | Coleta: idempotência, retido, dispositivo desconhecido, lote inválido, linha do tempo contínua, contagem, rollover, reinício, microparadas, evento atrasado |
| 19–22 | Paradas: perfis, observação obrigatória, causa inativa, chamado automático, reclassificação |
| 23–25 | Ordens e conciliação: encerramento automático com envio ao ERP, consolidado, tolerância |
| 26–28 | Indicadores: valores de D, P, Q e OEE, nova versão na reapuração, turno que cruza a meia-noite |
| 29–39 | Painel, chamados, correções (aplicada, pendente e liberada, lançamento manual), refugo, Pareto, comparativo, cadastros, relatório CSV, histórico do equipamento |
| 40–42 | Guardas das máquinas de estado: ordem não liberada não encerra a que está em execução, intervenção recusada não muda o chamado, notificação entregue não volta a falhar |

---

## 13. Limitações e evolução

| Limitação | Situação atual | Evolução proposta |
|---|---|---|
| Autenticação | O usuário é escolhido na tela e a API recebe `usuarioId`; o perfil é conferido, a identidade não | ASP.NET Core Identity ou JWT, com perfis como *roles* e `[Authorize]` |
| Integrações | ERP por CSV e marcação `EnviadaAoErp`; notificação confirmada pela tela | Clientes HTTP para ERP e serviço de mensagens, com fila e nova tentativa |
| Contagem da ordem | Soma todas as máquinas da linha | Contar só a última máquina da linha (ou a marcada como contadora) |
| Persistência | CSV para um único processo; os arquivos crescem a cada alteração | EF Core com SQL Server ou PostgreSQL implementando `IContextoDados` |
| Tempo real | Painel recarrega a cada 30 s | SignalR para enviar mudanças à tela |
| Proteção CSRF | A página Indicadores dispensa o token antiforgery | Formulário próprio para o botão Apurar |
