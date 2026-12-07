# TP4: Mudança de requisitos, especificação e projeto detalhado

**Sistema:** IntelliLine, apontamento automático de produção e paradas (Sistema de Monitoramento de Linhas de Produção e Indicadores de Eficiência)
**Disciplina:** Projeto de Bloco: Desenvolvimento Back-End (Infnet) · **Aluno:** André Mesquita
**Fase do RUP:** Construção
**Base:** TP1 (intenção, 5 perfis, RF01–RF23, 4 premissas), TP2 (9 atores, UC01–UC18, RN01–RN10) e TP3 (24 classes, dicionário de dados, leitura e escrita de CSV em C#).

O TP4 trata uma mudança de requisitos e leva o projeto da Elaboração para a Construção. Este documento registra 16 mudanças, reescreve os 7 casos de uso detalhados no TP2 e atualiza o diagrama de classes e o dicionário de dados. Em seguida traz os diagramas de sequência e de comunicação, os cabeçalhos de métodos que saem deles e a implementação desses métodos.

## Como este documento responde ao enunciado

| Diretriz do TP4 | O que foi feito | Seção |
|---|---|---|
| Revisão: reescrever os casos de uso detalhados para refletir as mudanças | 16 mudanças registradas e os 7 casos de uso detalhados no TP2 reescritos (versão 2), com cada passo novo ou alterado marcado | [1](#1-mudanças-de-requisitos) e [2](#2-casos-de-uso-reescritos-versão-2) |
| Revisão: escrever novos casos de uso, se necessários | Nenhum caso novo foi necessário: cada funcionalidade nova entrou como fluxo de um caso existente | [2.8](#28-novos-casos-de-uso) |
| Revisão: atualizar o diagrama de classes e o dicionário de dados | Dois diagramas de classes e o dicionário completo, com a coluna "Mudança" | [3](#3-diagrama-de-classes-atualizado) e [4](#4-dicionário-de-dados-atualizado) |
| Revisão: revisar as partes já implementadas | A camada CSV do TP3 foi reorganizada em camadas e passou a ser o banco do sistema | [7.1](#71-revisão-do-que-foi-implementado-no-tp3) |
| Especificação: diagramas de sequência dos casos de uso especificados | 7 diagramas: UC01, UC04, UC06, UC08, UC09, UC11 e UC12 | [5](#5-diagramas-de-sequência) |
| Projeto: cabeçalhos de métodos com base nos diagramas de sequência e de comunicação | 3 diagramas de comunicação e os cabeçalhos de cada classe | [6](#6-projeto-diagramas-de-comunicação-e-cabeçalhos-de-métodos) |
| Projeto: novas classes, atributos e relações | Classes de projeto que não existiam no modelo do TP3 e as relações entre elas | [6.5](#65-classes-atributos-e-relações-novas) |
| Implementação: desenvolver os métodos | Métodos implementados em C# e cobertos por testes automatizados | [7](#7-implementação) |

### O RUP diante da mudança

A mudança não reabriu o projeto: entrou na iteração seguinte. Os artefatos afetados foram atualizados em cadeia. Primeiro os casos de uso, depois o modelo de classes e o dicionário, então os diagramas de interação e por fim o código e os testes. A rastreabilidade do TP2 (RF → UC) e do TP3 (UC → classes) indicou o que cada mudança tocava. As seções seguem essa ordem.

---

## 1. Mudanças de requisitos

### 1.1 Origem e lista das mudanças

Com os dados do TP3 consolidados em arquivos (linhas, máquinas, dispositivos, causas, turnos, ordens e eventos), as seis questões em aberto do TP2 (§12) puderam ser respondidas. As respostas formam as mudanças MR01 a MR06. As demais saíram da revisão dos casos de uso e do modelo, que mostrou fluxos sem critério definido ou classes sem os dados de que o comportamento precisa.

| # | Mudança | Origem | Casos de uso | Classes e atributos | Código |
|---|---|---|---|---|---|
| MR01 | Limites de parada definidos por linha: microparada abaixo de 120 s e parada prolongada acima de 15 min na L1; 90 s e 10 min na L2. Os valores 120 s e 15 min são o padrão do cadastro | TP2 §12, questão 1 | UC01 A3, UC03, UC04 A1 | `Linha` (padrões) | `Linha.EhMicroparada`, `Linha.EhParadaProlongada` |
| MR02 | Tolerância da conciliação: 2% como padrão do sistema, podendo ser informada em cada conciliação. A tolerância por família de produto saiu, porque o cadastro não tem família | TP2 §12, questão 2 | UC11 | `Conciliacao.ToleranciaPercentual` | `OpcoesAplicacao`, `Conciliacao.Comparar` |
| MR03 | Prazo de fechamento: um período está encerrado quando terminou há mais de 7 dias. Só o PCP libera a correção; o pedido de outro perfil fica pendente | TP2 §12, questão 3 | UC09 A1 | `CorrecaoRetroativa` ganha `Aplicada`, `LiberadaPorUsuarioId`, `PeriodoResultanteId` | `ServicoCorrecoes.Processar`, `LiberarPeriodoEncerrado` |
| MR04 | Cadastro de causas consolidado: 10 causas, cada uma com categoria e três marcações (planejada, exige observação, abre chamado automático) | TP2 §12, questão 4 | UC04, UC06 A2 | `CausaParada` | `dados/causas.csv` |
| MR05 | Identificação do usuário: nesta fase o usuário é escolhido na tela, sem senha; o perfil é conferido em toda operação de escrita | TP2 §12, questão 5 | Todos com ator humano | `Usuario` | `ServicoBase.ExigirPerfil` |
| MR06 | O ERP é a fonte da verdade. O produto usa o código do ERP e é cadastrado pelo PCP com esse código. As ordens entram por arquivo CSV exportado do ERP, e número já existente é ignorado | TP2 §12, questão 6 | UC08 A5, UC16 | `Produto.Codigo`, `OrdemProducao` | `ServicoOrdens.ImportarDoErp`, tela Importar CSV |
| MR07 | Queda do contador: é rollover quando a leitura anterior está nos 10% finais da escala (65535) e a nova nos 10% iniciais; qualquer outra queda é reinício do equipamento | Revisão do UC01 A2 | UC01 A2 | `PeriodoProducao.HouveDescontinuidade` | `ServicoColeta.AcumularContagens` |
| MR08 | Evento com marca de tempo mais de 5 min no futuro fica retido: é guardado, mas não entra na linha do tempo | Revisão do UC01 E3 | UC01 E3 | `SituacaoEvento.Retido` | `ServicoColeta.ReceberLote` |
| MR09 | Lote com evento inconsistente (mudança de estado sem estado, contagem sem contador, contador negativo) é recusado inteiro | Revisão do UC01 | UC01 E4 (nova) | — | `ServicoColeta.ValidarEvento` |
| MR10 | Versionamento: período aberto é atualizado no lugar; período fechado que muda ganha nova versão, e a anterior aponta para ela | Revisão da RN03 e da RN05 | UC01 A1, UC09 | `PeriodoMaquina.Versao`, `SubstituidoPorId` | `NovaVersao`, `SubstituirPor`, `AplicarVersionamento` |
| MR11 | O lançamento manual de intervalo sem coleta é registrado como correção do campo "lancamento", e o período criado tem origem Manual | Revisão do UC09 A3 | UC09 A3 | `CorrecaoRetroativa.CampoAlterado` | `ServicoCorrecoes.LancarManual` |
| MR12 | Apuração sem tempo de ciclo ou sem ordem: desempenho e OEE ficam nulos, com ressalva. A qualidade usa a contagem conferida quando existe; senão, a produzida menos o refugo | Revisão do UC12 A3 e da ligação UC11–UC12 | UC12 | `ApuracaoIndicador` ganha `QuantidadeEsperada`, `DesempenhoIncompleto`, `Ressalva` | `ServicoIndicadores.Calcular` |
| MR13 | Abrir uma ordem encerra a que estava em execução na mesma linha, e esse encerramento também marca o envio ao ERP | Revisão do UC08 | UC08 | `OrdemProducao.EnviadaAoErp` | `ServicoOrdens.Abrir` |
| MR14 | A comparação de desempenho é feita por máquina, linha, turno ou produto. "Equipes" saiu do RF17: equipe não foi modelada (TP3, termo fora de escopo) e comparar grupos de pessoas esbarra na RN10 | Revisão do RF17 e do UC14 | UC14 | Enumeração `CriterioComparacao` (nova) | `ServicoAnalise.Comparar` |
| MR15 | Uma máquina pode ter mais de um dispositivo de coleta, por exemplo durante a troca do aparelho. A linha do tempo junta os eventos de todos | Revisão do modelo do TP3 | UC01, UC16 | Maquina–DispositivoColeta passa de 0..1 para 0..* | `ServicoColeta.ReconstruirLinhaDoTempo` |
| MR16 | Relatórios de quatro tipos (indicadores, paradas, produção, manutenção), exportados em CSV. "Custos" saiu do UC17: não há dado de custo no modelo | Revisão do UC17 | UC17 | Enumeração `TipoRelatorio` (nova) | `ServicoRelatorios.Exportar` |

### 1.2 Regras de negócio depois das mudanças

As dez regras do TP2 continuam valendo com a mesma numeração. Três delas ganharam critério numérico.

| Regra | Enunciado (TP2) | Situação no TP4 | Onde está no código |
|---|---|---|---|
| RN01 | Continuidade da linha do tempo | Mantida. Cada período termina onde o seguinte começa e estados repetidos se fundem. A parada conta como planejada pelo estado informado ou pela causa apontada | `ServicoColeta.DerivarPeriodos`, `ServicoBase.EhPlanejada` |
| RN02 | Tratamento de microparadas | Detalhada: limite por linha (MR01) e janela de 10 min para agrupar | `ServicoColeta.MarcarMicroparadas`, `ServicoParadas.Classificar` |
| RN03 | Registro imutável | Detalhada: período fechado e apontamento ganham nova versão. Toda correção registra autor, instante e justificativa, e o arquivo CSV só recebe linhas novas | `PeriodoMaquina.NovaVersao`, `Apontamento.Reclassificar`, `RepositorioCsv<T>` |
| RN04 | Ausência de comando | Mantida e garantida por construção: o sistema só recebe eventos, e nenhuma operação envia comando ao equipamento | `ColetaController` (apenas entrada) |
| RN05 | Evento em atraso | Mantida: o evento entra pela marca de origem e a linha do tempo é refeita. Período fechado alterado ganha versão (MR10); a reapuração é feita no UC12 A2 | `ServicoColeta.ReconstruirLinhaDoTempo`, `AplicarVersionamento` |
| RN06 | Idempotência da coleta | Mantida | `ServicoColeta.ReceberLote` |
| RN07 | Turno que cruza a meia-noite | Mantida | `Turno.DiaDoTurno`, `Turno.IntervalosEntre` |
| RN08 | Indicador recomputável | Mantida: cada apuração é uma versão nova, e a correção retroativa reapura as afetadas | `ServicoIndicadores.Apurar`, `ReapurarAfetadas` |
| RN09 | Período encerrado | Detalhada: encerrado = fim há mais de 7 dias; só o PCP libera (MR03) | `ServicoCorrecoes.Processar`, `LiberarPeriodoEncerrado` |
| RN10 | Visibilidade por perfil | Detalhada: toda operação de escrita exige perfil, e nenhuma análise agrupa por operador (MR05, MR14) | `ServicoBase.ExigirPerfil`, `ServicoAnalise` |

---

## 2. Casos de uso reescritos (versão 2)

O TP2 detalhou sete casos de uso: UC01, UC04, UC06, UC08, UC09, UC11 e UC12. A versão 2 de cada um aparece abaixo, no mesmo formato. Passos e fluxos marcados com **(novo)**, **(alterado)** ou **(removido)** são os que mudaram; os demais seguem o TP2.

### 2.1 UC01: Coletar eventos do chão de fábrica

| Campo | Conteúdo |
|---|---|
| Ator principal | Dispositivo de Coleta |
| Atores secundários | — |
| Objetivo | Registrar os eventos de estado e de contagem das máquinas de forma contínua e confiável, com a origem de cada número conhecida |
| Pré-condições | Dispositivo cadastrado e ligado a uma máquina (UC16). Turnos da linha cadastrados (UC15), para atribuir o turno aos períodos |
| Pós-condições | Eventos guardados como chegaram, com a situação Incorporado ou Retido. Linha do tempo da máquina refeita, contínua (RN01), com turno e ordem atribuídos |
| Evento que dispara | O dispositivo envia um lote de eventos (`POST /api/coleta/{dispositivoId}/eventos`) |

**Fluxo principal**

1. O Dispositivo de Coleta envia um lote de eventos. Cada evento traz número de sequência, marca de tempo de origem, tipo e conteúdo (estado ou contador acumulado).
2. O sistema localiza o dispositivo e a máquina a que ele está ligado.
3. O sistema valida todos os eventos do lote antes de gravar qualquer um. **(novo)**
4. O sistema ordena os eventos pela marca de tempo de origem e, no empate, pela sequência.
5. O sistema descarta os eventos cuja sequência já foi registrada para o dispositivo e os conta como duplicados (RN06).
6. O sistema grava cada evento restante como Incorporado, com o instante de recepção, e atualiza a última sequência e o último instante do dispositivo.
7. O sistema refaz a linha do tempo da máquina com os eventos incorporados de todos os dispositivos dela. **(alterado)** Deriva os períodos de produção, preparação e parada (RN01), soma a contagem nos períodos de produção e marca as microparadas (RN02). Turno e ordem são atribuídos pelo início de cada período (RN07).
8. O sistema compara os períodos derivados com os gravados. Período novo é gravado, período aberto que mudou é atualizado e período fechado que mudou ganha nova versão (RN03, RN05). **(alterado)**
9. O sistema responde com o total de eventos incorporados, duplicados e retidos e com a última sequência aceita.

**Fluxos alternativos**

* **A1 Evento em atraso.** O evento entra na posição dada pela marca de origem (passo 4). Se isso altera um período fechado, o passo 8 cria a nova versão e mantém a anterior. A reapuração dos indicadores do intervalo é feita no UC12 A2. **(alterado)**
* **A2 Contador menor que a leitura anterior.** Se a leitura anterior está nos 10% finais da escala (65535) e a nova nos 10% iniciais, é rollover: o sistema soma `65535 − anterior + nova + 1`. Qualquer outra queda é reinício do equipamento: o período fica marcado com descontinuidade e o intervalo não soma peças. **(alterado: critério definido)**
* **A3 Parada curta.** Parada não planejada mais curta que o limite da linha é microparada. Microparadas a até 10 min uma da outra recebem o mesmo agrupador e são classificadas juntas no UC04. **(alterado: janela definida)**

**Fluxos de exceção**

* **E1 Dispositivo desconhecido.** O lote é recusado (404) e nada é gravado.
* **E2 Silêncio do dispositivo.** Passado o prazo do dispositivo sem evento (10 min por padrão), ele aparece na lista "sem coleta" e o painel destaca a máquina (UC02). O intervalo pode ser lançado à mão no UC09 A3. **(alterado)**
* **E3 Marca de tempo futura.** Evento mais de 5 min à frente do relógio do sistema é guardado como Retido e não entra na linha do tempo. **(alterado: tolerância definida)**
* **E4 Evento inconsistente.** Mudança de estado sem estado, contagem sem contador ou contador negativo: o lote inteiro é recusado (422). **(novo)**

**Regras:** RN01, RN02, RN03, RN05, RN06, RN07 · **Requisitos:** RF01, RF02, RF05

**O que mudou em relação ao TP2:** passos 3, 7 e 8 e a exceção E4 (MR09, MR10, MR15); critérios de A2, A3, E2 e E3 (MR01, MR07, MR08). No TP2, A1 marcava o intervalo para reapuração automática e E2 cortava o intervalo em silêncio da linha do tempo. Nesta versão a reapuração é pedida no UC12 e o silêncio é sinalizado sem cortar o período aberto.

### 2.2 UC04: Classificar parada

| Campo | Conteúdo |
|---|---|
| Ator principal | Operador |
| Atores secundários | Líder de Produção, que também pode classificar **(alterado)** |
| Objetivo | Atribuir a cada parada registrada o motivo que a originou, para que a perda tenha causa conhecida |
| Pré-condições | Parada não planejada, dentro do turno e sem apontamento vigente. Causas cadastradas (UC16) |
| Pós-condições | Apontamento versão 1 gravado com causa, autor e instante. Microparadas do grupo classificadas. Chamado aberto quando a causa pede (UC06 A2) |
| Evento que dispara | O operador abre a tela Paradas, que lista as paradas pendentes |

**Fluxo principal**

1. O sistema lista as paradas pendentes da máquina, com início, fim e duração. Microparadas aparecem com o grupo a que pertencem.
2. O operador escolhe uma parada.
3. O sistema apresenta as causas ativas.
4. O operador escolhe a causa e, se a causa exigir, escreve a observação.
5. O sistema confere o perfil do usuário: Operador ou Líder de Produção (RN10). **(novo)**
6. O sistema confere que a parada é não planejada, está dentro do turno e ainda não tem apontamento vigente.
7. O sistema grava o apontamento, versão 1 e vigente, com autor e instante (RN03).
8. A próxima apuração do intervalo já usa a classificação. Enquanto houver parada sem apontamento, a apuração sai provisória (UC12 A1). **(alterado)**

**Fluxos alternativos**

* **A1 Microparadas agrupadas.** A mesma causa e a mesma observação são gravadas em cada microparada do grupo ainda sem apontamento. Cada uma mantém o próprio registro (RN02).
* **A2 Causa de falha com abertura automática.** Se a causa é da categoria Falha de equipamento e está marcada para abrir chamado, o sistema segue para o UC06 A2. **(alterado: depende da marcação da causa)**
* **A3 Parada em andamento.** A parada pode ser classificada antes de terminar. O período continua aberto e é fechado pelo próximo evento.

**Fluxos de exceção**

* **E1 Parada já classificada.** O sistema recusa e indica a reclassificação (UC05), sem sobrescrever o apontamento (RN03).
* **E2 Causa desativada.** Recusada (422). Apontamentos antigos mantêm a causa original.
* **E3 Observação ausente.** Se a causa exige observação e ela veio vazia, o apontamento é recusado (422). **(novo)**
* **E4 Perfil sem permissão.** Gerência, PCP ou Manutenção recebem recusa (403). **(novo)**

**Regras:** RN02, RN03, RN10 · **Requisitos:** RF06, RF07

**O que mudou em relação ao TP2:** o líder também classifica, o perfil é conferido (MR05), a abertura de chamado depende da marcação da causa (MR04) e a "marcação para reapuração" deu lugar à apuração provisória.

### 2.3 UC06: Abrir chamado de manutenção

| Campo | Conteúdo |
|---|---|
| Ator principal | Líder de Produção |
| Atores secundários | Técnico de Manutenção, Serviço de Notificação, Operador (pela classificação do UC04) |
| Objetivo | Transformar uma parada por falha em solicitação de atendimento rastreável, com tempo de atendimento medido |
| Pré-condições | Máquina cadastrada. Na abertura manual, usuário com perfil Líder de Produção |
| Pós-condições | Chamado CH-nnnnn aberto e ligado à máquina e, se houver, à parada. Notificação para a manutenção criada como Pendente |
| Evento que dispara | O líder pede a abertura (tela Manutenção ou `POST /api/chamados`), ou o UC04 classifica uma parada com causa de abertura automática (A2) |

**Fluxo principal**

1. O líder informa a máquina, a parada de origem (opcional), o sintoma e a criticidade, de 1 a 5.
2. O sistema confere o perfil Líder de Produção (RN10). **(novo)**
3. O sistema valida o sintoma e a criticidade e, se houver parada, confere que ela é da mesma máquina.
4. O sistema verifica se já existe chamado aberto para a máquina (A1).
5. O sistema cria o chamado com número CH-nnnnn, situação Aberto e instante de abertura.
6. O sistema cria a notificação para a manutenção, a ser entregue pelo Serviço de Notificação.
7. O tempo de atendimento conta da abertura até o encerramento, registrado no UC07.

**Fluxos alternativos**

* **A1 Chamado já aberto.** Havendo chamado aberto para a máquina, o sistema devolve o existente em vez de criar outro. **(alterado: o critério é a máquina; no TP2 era máquina e sintoma)**
* **A2 Abertura automática.** No UC04, causa da categoria Falha de equipamento marcada para abrir chamado cria o chamado sem confirmação do líder. O chamado nasce com criticidade 3, sintoma igual à descrição da causa e a marca de abertura automática, e também passa pelo A1.

**Fluxos de exceção**

* **E1 Falha na notificação.** O retorno do serviço registra a falha e soma uma tentativa; o chamado continua aberto. Um retorno posterior com sucesso marca a entrega.
* **E2 Equipamento sem equipe responsável.** **(removido)** Equipe não foi modelada (TP3, termo fora de escopo); toda notificação de chamado vai para o destinatário "manutencao".
* **E3 Dados inválidos ou perfil sem permissão.** Criticidade fora de 1 a 5, sintoma vazio ou parada de outra máquina: recusa (422). Perfil diferente de Líder: recusa (403). **(novo)**

**Regras:** RN03, RN04, RN10 · **Requisitos:** RF09

**O que mudou em relação ao TP2:** critério do A1; E2 removida; validações e perfil explícitos (MR04, MR05).

### 2.4 UC08: Abrir e encerrar ordem de produção

| Campo | Conteúdo |
|---|---|
| Ator principal | Operador |
| Atores secundários | Líder de Produção e PCP, que também abrem, encerram e cancelam ordens; Sistema ERP |
| Objetivo | Delimitar o período em que a linha esteve dedicada a um produto, para que produção e paradas sejam atribuídas à ordem certa |
| Pré-condições | Ordem importada do ERP, na situação Liberada, para uma linha ativa |
| Pós-condições | Ordem em execução com instante de abertura, ou encerrada com o consolidado. Ordem encerrada marcada como enviada ao ERP |
| Evento que dispara | O operador inicia uma nova ordem ou conclui a ordem em andamento |

**Fluxo principal**

1. O operador escolhe a linha, e o sistema lista as ordens dela com a situação de cada uma.
2. O operador escolhe uma ordem liberada e pede a abertura.
3. O sistema confere o perfil (Operador, Líder ou PCP) e que a linha está ativa (RN10).
4. Se outra ordem está em execução na linha, o sistema a encerra no mesmo instante e a marca como enviada ao ERP. **(alterado)**
5. O sistema passa a ordem para Em execução e grava o instante de abertura.
6. Os períodos que começam a partir da abertura recebem a ordem quando a linha do tempo é refeita (UC01, passo 7).
7. Ao concluir, o operador pede o encerramento, e o sistema grava o instante e a situação Encerrada.
8. O sistema consolida quantidade produzida, refugo, retrabalho e tempo de parada não planejada da ordem e marca o envio ao ERP. **(alterado: o envio é a marcação; a integração real fica fora desta entrega)**

**Fluxos alternativos**

* **A1 Troca com preparação.** Quando o dispositivo informa o estado Preparação, o intervalo vira período de preparação (setup), separado da parada não planejada.
* **A2 Ordem não encerrada no fim do turno.** A ordem continua em execução. A atribuição pode ser corrigida no UC09.
* **A3 Produção sem ordem.** O período fica sem ordem, e o desempenho dele não é calculado (UC12 A3) até a atribuição no UC09.
* **A4 Cancelamento.** Líder ou PCP cancela uma ordem que ainda não foi encerrada. **(novo)**
* **A5 Importação do ERP.** O arquivo de ordens do ERP é carregado na tela Importar CSV. Linhas com erro são rejeitadas com o motivo, e números já existentes são ignorados (MR06). **(novo)**

**Fluxos de exceção**

* **E1 ERP indisponível.** A integração é por arquivo: o sistema trabalha com as ordens já importadas. **(alterado)**
* **E2 Ordem já aberta em outra linha.** **(removido)** A ordem pertence a uma única linha no cadastro, então o caso não ocorre.
* **E3 Ordem fora da situação Liberada.** Abrir ordem em execução, encerrada ou cancelada é recusado (422). **(novo)**

**Regras:** RN01, RN03, RN07, RN10 · **Requisitos:** RF10, RF11

**O que mudou em relação ao TP2:** MR06 e MR13; A4, A5 e E3 novos; E2 removida.

### 2.5 UC09: Corrigir atribuição retroativa

| Campo | Conteúdo |
|---|---|
| Ator principal | Líder de Produção |
| Atores secundários | PCP |
| Objetivo | Corrigir a ordem ou o turno de um período já registrado sem apagar o original, e recompor os indicadores afetados |
| Pré-condições | Período registrado no intervalo. Ordem de destino da mesma linha e não cancelada |
| Pós-condições | Correção registrada com campo, valor anterior, valor novo, autor, instante e justificativa. Se aplicada, o período tem nova versão e as apurações afetadas foram refeitas, cada uma como nova versão |
| Evento que dispara | O líder identifica um período atribuído errado (ordem esquecida aberta, turno trocado) ou um intervalo sem coleta |

**Fluxo principal**

1. O líder escolhe a máquina e o intervalo.
2. O sistema lista os períodos vigentes com estado, origem (automática ou manual), ordem, turno e versão.
3. O líder escolhe um período e informa a nova ordem ou o novo turno, com a justificativa. **(alterado: a correção da classificação passou para o UC05)**
4. O sistema confere o perfil (Líder ou PCP) e valida a ordem: existente, da mesma linha da máquina, não cancelada e diferente da atual. A justificativa é obrigatória.
5. O sistema registra a correção.
6. Se o período está encerrado e o usuário não é PCP, a correção fica pendente (A1). **(alterado)**
7. Caso contrário, o sistema cria a nova versão do período com a nova atribuição e marca a anterior como substituída (RN03).
8. O sistema refaz a última versão de cada apuração que cruza o intervalo, e cada uma vira uma nova versão (RN08).

**Fluxos alternativos**

* **A1 Período encerrado.** Se o período terminou há mais de 7 dias, a correção fica aguardando liberação. O PCP libera na mesma tela, e a liberação executa os passos 7 e 8. Se quem pede já é o PCP, a liberação é imediata. **(alterado: MR03)**
* **A2 Correção em lote.** **(removido nesta iteração)** Cada correção trata um período; a aplicação a vários períodos contíguos fica para a próxima iteração.
* **A3 Lançamento manual.** Para intervalo sem coleta, o líder informa máquina, início, fim, estado e justificativa. O sistema recusa intervalo futuro ou com sobreposição, cria o período com origem Manual e segue os passos 6 a 8. **(alterado: MR11)**

**Fluxos de exceção**

* **E1 Conflito.** Ordem de outra linha, ou lançamento manual que sobrepõe um período existente: recusa (422) indicando o conflito.
* **E2 Intervalo sem registro.** O sistema oferece o lançamento manual (A3).
* **E3 Perfil sem permissão.** Recusa (403). **(novo)**

**Regras:** RN01, RN03, RN08, RN09, RN10 · **Requisitos:** RF12, RF18

**O que mudou em relação ao TP2:** MR03, MR10 e MR11; a correção da classificação passou para o UC05; a correção em lote foi adiada.

### 2.6 UC11: Conciliar contagem automática e conferida

| Campo | Conteúdo |
|---|---|
| Ator principal | Sistema da Qualidade |
| Atores secundários | Líder de Produção e PCP, que tratam a divergência; Gerência Industrial, que consome o resultado |
| Objetivo | Confrontar a contagem do equipamento com a contagem conferida, preservando as duas e tornando a diferença visível |
| Pré-condições | Ordem existente com produção registrada (UC01) |
| Pós-condições | Contagem conferida e conciliação gravadas, com as duas quantidades lado a lado e a situação Conciliada ou Divergente |
| Evento que dispara | O Sistema da Qualidade informa a contagem conferida (tela Conciliação ou `POST /api/conciliacoes`) |

**Fluxo principal**

1. O Sistema da Qualidade envia a ordem, o intervalo conferido e as quantidades aprovada, refugada e retrabalhada. A tolerância é opcional.
2. O sistema valida a ordem, o intervalo (fim depois do início) e as quantidades (nenhuma negativa).
3. O sistema grava a contagem conferida com o instante de recebimento.
4. O sistema soma a produção dos períodos vigentes da ordem que começam no intervalo: é a contagem automática.
5. O sistema calcula a diferença absoluta (conferida − automática) e a relativa (sobre a automática).
6. Diferença relativa até a tolerância, 2% por padrão: Conciliada. Acima dela: Divergente. **(alterado: MR02)**
7. O sistema grava a conciliação sem substituir nenhuma das duas contagens.

**Fluxos alternativos**

* **A1 Conferência parcial.** A conciliação vale só para o intervalo informado.
* **A2 Tratamento da divergência.** Líder ou PCP registra a causa da divergência. A conciliação fica Tratada e entra na análise de divergências por causa (UC13). **(alterado: o PCP também trata)**

**Fluxos de exceção**

* **E1 Ordem inexistente.** Recusa (404). **(alterado: no TP2 o envio era retido)**
* **E2 Conferência de período já encerrado.** É aceita, e os indicadores do intervalo são atualizados na reapuração (UC12 A2). **(alterado)**
* **E3 Quantidade negativa ou intervalo invertido.** Recusa (422). **(novo)**

**Regras:** RN03, RN08 · **Requisitos:** RF14, RF19

**O que mudou em relação ao TP2:** MR02; E1 passa a recusar; o PCP também trata; E2 resolvida pela reapuração.

### 2.7 UC12: Apurar indicadores de eficiência

| Campo | Conteúdo |
|---|---|
| Ator principal | Líder de Produção, PCP ou Gerência Industrial, sob demanda; o próprio sistema, na reapuração após correção (UC09) **(alterado)** |
| Atores secundários | — |
| Objetivo | Converter os períodos registrados em disponibilidade, desempenho, qualidade e eficiência global (OEE), recomputáveis após qualquer correção |
| Pré-condições | Turnos cadastrados para a linha (UC15). Tempo de ciclo do produto na máquina (UC16), para calcular o desempenho |
| Pós-condições | Apuração gravada com D, P, Q, OEE, versão dos dados e ressalvas. Versões anteriores mantidas |
| Evento que dispara | Pedido de apuração (tela Indicadores ou `POST /api/indicadores/apuracoes`), pedido de recálculo ou correção retroativa |

**Fluxo principal**

1. O usuário informa a máquina e o intervalo e, se quiser, o turno e a ordem.
2. O sistema monta o calendário: ocorrências dos turnos da linha no intervalo, menos as paradas programadas.
3. O sistema recorta cada período vigente da máquina pelo calendário e soma o tempo produzindo, em preparação, em parada planejada (pelo estado ou pela causa apontada) e em parada não planejada (RN01).
4. Tempo programado = calendário − parada planejada. Disponibilidade = tempo produzindo ÷ tempo programado.
5. Quantidade produzida = soma dos períodos de produção, proporcional quando o período passa da borda do intervalo.
6. Quantidade esperada = tempo produzindo ÷ segundos por peça vigentes. Desempenho = produzida ÷ esperada.
7. Quantidade aprovada = proporção aprovada da contagem conferida, quando há; senão, produzida − refugo registrado (UC10). Qualidade = aprovada ÷ produzida.
8. OEE = D × P × Q, com 4 casas decimais.
9. O sistema grava a apuração com versão igual à maior versão já gravada para a mesma máquina, intervalo, turno e ordem, mais 1 (RN08).

**Fluxos alternativos**

* **A1 Apontamento pendente.** A apuração sai provisória, com os minutos de parada não classificada na ressalva.
* **A2 Reapuração.** O recálculo, ou a correção do UC09, grava uma nova versão; a anterior continua no histórico.
* **A3 Tempo de ciclo ou ordem ausente.** Desempenho e OEE ficam nulos, com ressalva, sem estimativa. **(alterado: MR12)**

**Fluxos de exceção**

* **E1 Calendário não cadastrado.** Recusa (422), com orientação para o PCP cadastrar os turnos.
* **E2 Divergência não tratada.** Se a ordem tem conciliação divergente, a apuração recebe a ressalva correspondente (UC11).

**Regras:** RN01, RN03, RN08 · **Requisitos:** RF15, RF18

**O que mudou em relação ao TP2:** a apuração passou a ser sob demanda, com reapuração automática após correção; MR12.

### 2.8 Novos casos de uso

Nenhum caso de uso novo foi necessário. Cada funcionalidade que surgiu com as mudanças cabe como fluxo de um caso existente, com o mesmo ator e o mesmo objetivo:

| Funcionalidade nova | Onde entrou |
|---|---|
| Cancelar ordem | UC08 A4 |
| Importar ordens do ERP por arquivo | UC08 A5 |
| Validar arquivos de cadastro e de eventos antes de usar | UC16 (camada CSV do TP3) |
| Liberar correção pendente em período encerrado | UC09 A1 |
| Lançar à mão um intervalo sem coleta | UC09 A3 |
| Confirmar entrega ou falha de notificação | UC03 e UC06 E1 |

Os casos descritos de forma sumária no TP2 continuam válidos, com estes ajustes:

| Caso de uso | Ajuste |
|---|---|
| UC02 Acompanhar a produção | A máquina é destacada em três situações: dispositivo em silêncio, parada não planejada em andamento (com aviso extra acima do limite) e ritmo abaixo de 80% do esperado |
| UC03 Notificar parada prolongada | Parada não planejada aberta acima do limite da linha gera uma única notificação para os líderes da linha. A verificação é acionada pela tela Paradas ou pela API, sem agendador |
| UC05 Reclassificar apontamento | Só o Líder de Produção reclassifica; também corrige a classificação, que no TP2 aparecia no UC09 |
| UC07 Registrar atendimento | A Manutenção registra a intervenção; Manutenção ou Líder encerram. O chamado só é encerrado depois de ao menos uma intervenção |
| UC10 Registrar refugo e retrabalho | Operador ou Líder, em ordem em execução ou encerrada |
| UC13 Analisar causas de perda | Considera só paradas não planejadas; parada sem apontamento aparece como "Sem apontamento" |
| UC14 Comparar desempenho | Por máquina, linha, turno ou produto (MR14) |
| UC15 e UC16 Calendário e cadastros | Só o PCP grava. Um novo tempo de ciclo encerra a vigência do anterior sem apagá-lo |
| UC17 Emitir relatórios | Quatro tipos, exportados em CSV (MR16) |
| UC18 Histórico do equipamento | Mostra paradas, chamados e intervenções, com o intervalo entre falhas |

---

## 3. Diagrama de classes atualizado

O modelo continua com as 24 classes de domínio do TP3, organizadas nos mesmos seis pacotes. As mudanças estão nas multiplicidades, nos atributos e em dois relacionamentos novos de `CorrecaoRetroativa`. Os diagramas mostram os atributos com tipo e os métodos de cada classe; o tipo e a restrição de cada atributo estão no [dicionário](#4-dicionário-de-dados-atualizado).

### 3.1 Cadastro, calendário e operação

```mermaid
classDiagram
  direction LR
  class Linha {
    int Id
    string Codigo
    string Nome
    int LimiteMicroparadaSegundos
    int LimiteParadaProlongadaMinutos
    bool Ativa
    EhMicroparada(TimeSpan) bool
    EhParadaProlongada(TimeSpan) bool
  }
  class Maquina {
    int Id
    int LinhaId
    string Codigo
    string Nome
    int PosicaoNaLinha
    bool Ativa
  }
  class DispositivoColeta {
    int Id
    int MaquinaId
    string NumeroSerie
    long UltimaSequenciaAceita
    DateTime? InstanteUltimoEvento
    int ToleranciaSilencioMinutos
    RegistrarRecebimento(long, DateTime)
    EmSilencio(DateTime) bool
  }
  class Produto {
    int Id
    string Codigo
    string Descricao
    string UnidadeMedida
  }
  class TempoCiclo {
    int Id
    int ProdutoId
    int MaquinaId
    decimal SegundosPorPeca
    DateTime VigenciaInicio
    DateTime? VigenciaFim
    VigenteEm(DateTime) bool
  }
  class CausaParada {
    int Id
    string Codigo
    string Descricao
    CategoriaCausa Categoria
    bool Planejada
    bool ExigeObservacao
    bool AbreChamadoAutomatico
    bool Ativa
  }
  class Usuario {
    int Id
    string Matricula
    string Nome
    PerfilUsuario Perfil
    bool Ativo
  }
  class Turno {
    int Id
    int LinhaId
    string Codigo
    string Nome
    TimeSpan HoraInicio
    TimeSpan HoraFim
    string DiasDaSemana
    bool CruzaMeiaNoite
    DiaDoTurno(DateTime) DateTime?
    Atende(DateTime) bool
    IntervalosEntre(DateTime, DateTime) IEnumerable
  }
  class ParadaProgramada {
    int Id
    int LinhaId
    string Descricao
    DateTime Inicio
    DateTime Fim
    string Tipo
  }
  class EventoColeta {
    long Id
    int DispositivoId
    long Sequencia
    DateTime InstanteOrigem
    DateTime InstanteRecepcao
    TipoEvento Tipo
    EstadoMaquina? EstadoInformado
    long? ContadorAcumulado
    SituacaoEvento Situacao
    long? PeriodoMaquinaId
  }
  class PeriodoMaquina {
    <<abstract>>
    long Id
    int MaquinaId
    int? OrdemProducaoId
    int? TurnoId
    long? SubstituidoPorId
    DateTime Inicio
    DateTime? Fim
    OrigemRegistro Origem
    int Versao
    bool Vigente
    EstadoMaquina Estado
    Encerrar(DateTime)
    SobreposicaoCom(DateTime, DateTime, DateTime) TimeSpan
    NovaVersao() PeriodoMaquina
    SubstituirPor(PeriodoMaquina)
    Assinatura() string
    CopiarConteudoDe(PeriodoMaquina)
  }
  class PeriodoProducao {
    int QuantidadeProduzida
    long ContadorInicial
    long ContadorFinal
    bool HouveDescontinuidade
  }
  class PeriodoParada {
    bool Planejada
    bool Microparada
    long? AgrupadorMicroparada
    bool Notificada
    bool ForaDeTurno
    bool ExigeClassificacao
  }
  class PeriodoPreparacao {
    int? ProdutoAnteriorId
    int? ProdutoSeguinteId
    string? DescricaoTroca
  }
  class OrdemProducao {
    int Id
    int ProdutoId
    int LinhaId
    string Numero
    int QuantidadePrevista
    DateTime? Abertura
    DateTime? Encerramento
    SituacaoOrdem Situacao
    bool EnviadaAoErp
    int QuantidadeProduzida
    Iniciar(DateTime)
    Encerrar(DateTime)
    Cancelar()
    AdicionarPeriodo(PeriodoProducao)
  }
  class Apontamento {
    long Id
    long PeriodoParadaId
    int CausaParadaId
    int UsuarioId
    DateTime Instante
    string? Observacao
    int Versao
    bool Vigente
    Classificar(long, CausaParada, int, DateTime, string?) Apontamento
    Reclassificar(CausaParada, int, DateTime, string?) Apontamento
  }
  class CorrecaoRetroativa {
    long Id
    long PeriodoMaquinaId
    int UsuarioId
    DateTime Instante
    string Justificativa
    string CampoAlterado
    string ValorAnterior
    string ValorNovo
    bool LiberadaPorPcp
    bool Aplicada
    int? LiberadaPorUsuarioId
    long? PeriodoResultanteId
    Registrar(PeriodoMaquina, string, string, string, int, string, DateTime) CorrecaoRetroativa
    LiberarPorPcp(int)
  }

  Linha "1" o-- "1..*" Maquina : contém
  Linha "1" -- "1..*" Turno : opera em
  Linha "1" -- "0..*" ParadaProgramada : prevê
  Maquina "1" -- "0..*" DispositivoColeta : é monitorada por
  DispositivoColeta "1" -- "0..*" EventoColeta : emite
  Maquina "1" *-- "0..*" PeriodoMaquina : registra
  EventoColeta "0..*" --> "0..1" PeriodoMaquina : origina
  PeriodoMaquina "0..1" --> "0..1" PeriodoMaquina : é substituído por
  PeriodoMaquina <|-- PeriodoProducao
  PeriodoMaquina <|-- PeriodoParada
  PeriodoMaquina <|-- PeriodoPreparacao
  OrdemProducao "0..1" -- "0..*" PeriodoMaquina : atribui
  Turno "0..1" -- "0..*" PeriodoMaquina : enquadra
  PeriodoPreparacao "0..*" --> "0..2" Produto : troca de / para
  OrdemProducao "0..*" --> "1" Produto : produz
  OrdemProducao "0..*" --> "1" Linha : é executada em
  Produto "1" *-- "0..*" TempoCiclo : tem referência
  Maquina "1" -- "0..*" TempoCiclo : aplica
  PeriodoParada "1" *-- "0..*" Apontamento : é classificada por
  Apontamento "0..*" --> "1" CausaParada : aponta
  Apontamento "0..*" --> "1" Usuario : registrado por
  CorrecaoRetroativa "0..*" --> "1" PeriodoMaquina : corrige
  CorrecaoRetroativa "0..1" --> "0..1" PeriodoMaquina : resulta em
  CorrecaoRetroativa "0..*" --> "1" Usuario : pedida por
  CorrecaoRetroativa "0..*" --> "0..1" Usuario : liberada por
```

### 3.2 Qualidade, manutenção e análise

```mermaid
classDiagram
  direction LR
  class OrdemProducao
  class Maquina
  class Usuario
  class Turno
  class PeriodoParada
  class RegistroQualidade {
    long Id
    int OrdemProducaoId
    int UsuarioId
    DateTime Instante
    TipoRegistroQualidade Tipo
    int Quantidade
    string Motivo
    Registrar(int, TipoRegistroQualidade, int, string, int, DateTime) RegistroQualidade
  }
  class ContagemConferida {
    long Id
    int OrdemProducaoId
    DateTime PeriodoInicio
    DateTime PeriodoFim
    int QuantidadeAprovada
    int QuantidadeRefugada
    int QuantidadeRetrabalhada
    DateTime RecebidaEm
    int Total
  }
  class Conciliacao {
    long Id
    long ContagemConferidaId
    int? TratadaPorUsuarioId
    int QuantidadeAutomatica
    int QuantidadeConferida
    int DiferencaAbsoluta
    decimal DiferencaRelativa
    decimal ToleranciaPercentual
    SituacaoConciliacao Situacao
    string? CausaDivergencia
    Comparar(ContagemConferida, int, decimal) Conciliacao
    Tratar(int, string)
  }
  class ChamadoManutencao {
    int Id
    int MaquinaId
    long? PeriodoParadaId
    string Numero
    DateTime Abertura
    DateTime? Encerramento
    string Sintoma
    int Criticidade
    SituacaoChamado Situacao
    bool AberturaAutomatica
    TimeSpan? TempoAtendimento
    bool EmAberto
    IniciarAtendimento(DateTime)
    Encerrar(DateTime)
  }
  class Intervencao {
    int Id
    int ChamadoManutencaoId
    int UsuarioId
    DateTime Inicio
    DateTime? Fim
    string Diagnostico
    string AcaoRealizada
    string? PecasSubstituidas
    Registrar(ChamadoManutencao, int, string, string, string?, DateTime, DateTime) Intervencao
  }
  class ApuracaoIndicador {
    long Id
    int MaquinaId
    int? TurnoId
    int? OrdemProducaoId
    DateTime IntervaloInicio
    DateTime IntervaloFim
    TimeSpan TempoProgramado
    TimeSpan TempoProduzindo
    TimeSpan TempoPreparacao
    TimeSpan TempoParadaNaoPlanejada
    int QuantidadeProduzida
    int QuantidadeAprovada
    int QuantidadeEsperada
    bool Provisoria
    bool DesempenhoIncompleto
    string? Ressalva
    int VersaoDados
    DateTime ApuradaEm
    decimal Disponibilidade
    decimal? Desempenho
    decimal Qualidade
    decimal? EficienciaGlobal
  }
  class Notificacao {
    long Id
    long? PeriodoParadaId
    int? ChamadoManutencaoId
    string Assunto
    string Mensagem
    string Destinatario
    DateTime CriadaEm
    DateTime? EntregueEm
    int Tentativas
    SituacaoNotificacao Situacao
    MarcarEntregue(DateTime)
    RegistrarFalha()
  }

  OrdemProducao "1" *-- "0..*" RegistroQualidade : acumula
  RegistroQualidade "0..*" --> "1" Usuario : informado por
  OrdemProducao "1" -- "0..*" ContagemConferida : é conferida por
  ContagemConferida "1" *-- "0..1" Conciliacao : resulta em
  Conciliacao "0..*" --> "0..1" Usuario : tratada por
  PeriodoParada "0..1" -- "0..1" ChamadoManutencao : dá origem a
  ChamadoManutencao "0..*" --> "1" Maquina : refere-se a
  ChamadoManutencao "1" *-- "0..*" Intervencao : é atendido por
  Intervencao "0..*" --> "1" Usuario : executada por
  ApuracaoIndicador "0..*" --> "1" Maquina : apura
  ApuracaoIndicador "0..*" --> "0..1" Turno : recorta por
  ApuracaoIndicador "0..*" --> "0..1" OrdemProducao : recorta por
  Notificacao "0..*" --> "0..1" PeriodoParada : avisa sobre
  Notificacao "0..*" --> "0..1" ChamadoManutencao : avisa sobre
```

### 3.3 O que mudou no diagrama

| Elemento | TP3 | TP4 | Motivo |
|---|---|---|---|
| Maquina–DispositivoColeta | 1 para 0..1 | 1 para 0..* | MR15 |
| CorrecaoRetroativa–PeriodoMaquina "resulta em" | não existia | 0..1 para 0..1 | MR03, MR11: liga a correção à versão que ela criou |
| CorrecaoRetroativa–Usuario "liberada por" | não existia | 0..* para 0..1 | MR03: autor da liberação do PCP |
| Chaves estrangeiras | associações sem atributo | `MaquinaId`, `OrdemProducaoId`, `SubstituidoPorId` etc. aparecem como atributos | Os arquivos CSV ligam as entidades por Id |
| Atributos derivados | `/duracao`, `/quantidadeProduzida`, os quatro indicadores | Também `Vigente`, `EstaAberto`, `Estado`, `ExigeClassificacao`, `CruzaMeiaNoite`, `Total`, `EmAberto` | Calculados nas próprias classes, sem armazenar |
| Métodos | não havia | Métodos de cada classe, vindos dos diagramas de sequência | [Seção 6](#6-projeto-diagramas-de-comunicação-e-cabeçalhos-de-métodos) |

O modelo passou de 37 para 39 relacionamentos.

---

## 4. Dicionário de dados atualizado

**Convenções.** Tipos do C#; `?` indica que o valor pode ser nulo. A barra antes do nome indica atributo derivado (calculado, não armazenado). PK é a chave; FK aponta para outra classe. A coluna **Mudança** diz o que mudou desde o TP3: "—" para igual, "FK" para a associação que virou atributo, "novo" e "alterado" com o motivo.

### 4.1 Pacote Cadastro

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| Linha | id | int | PK | Identificador | — |
| Linha | codigo | string(20) | único, obrigatório | Código da linha no chão de fábrica | — |
| Linha | nome | string(80) | obrigatório | Nome da linha | — |
| Linha | limiteMicroparadaSegundos | int | > 0; padrão 120 | Abaixo deste valor a parada é microparada (RN02) | alterado: padrão (MR01) |
| Linha | limiteParadaProlongadaMinutos | int | > 0; padrão 15 | Acima deste valor a parada gera notificação (UC03) | alterado: padrão (MR01) |
| Linha | ativa | bool | padrão verdadeiro | Linha desativada não abre ordem | — |
| Maquina | id | int | PK | Identificador | — |
| Maquina | linhaId | int | FK Linha | Linha a que a máquina pertence | FK |
| Maquina | codigo | string(20) | único, obrigatório | Código da máquina (TAG) | — |
| Maquina | nome | string(80) | obrigatório | Nome do equipamento | — |
| Maquina | posicaoNaLinha | int | ≥ 1 | Ordem física na linha | — |
| Maquina | ativa | bool | padrão verdadeiro | Máquina desativada sai do painel e da comparação | — |
| DispositivoColeta | id | int | PK | Identificador | — |
| DispositivoColeta | maquinaId | int | FK Maquina | Máquina monitorada; uma máquina pode ter vários | alterado: multiplicidade (MR15) |
| DispositivoColeta | numeroSerie | string(40) | único, obrigatório | Série do aparelho | — |
| DispositivoColeta | ultimaSequenciaAceita | long | ≥ 0 | Maior sequência incorporada (RN06) | — |
| DispositivoColeta | instanteUltimoEvento | DateTime? | nulo se nunca comunicou | Base da detecção de silêncio (UC01 E2) | — |
| DispositivoColeta | toleranciaSilencioMinutos | int | > 0; padrão 10 | Prazo sem evento que caracteriza silêncio | alterado: padrão |
| Produto | id | int | PK | Identificador | — |
| Produto | codigo | string(30) | único, obrigatório | Código no ERP | — |
| Produto | descricao | string(120) | obrigatório | Descrição do item | — |
| Produto | unidadeMedida | string(6) | obrigatório; padrão "pç" | Unidade de contagem | — |
| TempoCiclo | id | int | PK | Identificador | — |
| TempoCiclo | produtoId | int | FK Produto | Produto | FK |
| TempoCiclo | maquinaId | int | FK Maquina | Máquina | FK |
| TempoCiclo | segundosPorPeca | decimal(9,3) | > 0 | Tempo de referência do desempenho | — |
| TempoCiclo | vigenciaInicio | DateTime | obrigatório | Início da validade | — |
| TempoCiclo | vigenciaFim | DateTime? | nulo = vigente; > vigenciaInicio | Fim da validade; um tempo novo encerra o anterior | alterado: encerramento automático (UC16) |
| CausaParada | id | int | PK | Identificador | — |
| CausaParada | codigo | string(20) | único, obrigatório | Código da causa | — |
| CausaParada | descricao | string(120) | obrigatório | Texto mostrado ao operador | — |
| CausaParada | categoria | CategoriaCausa | obrigatório | Grupo para a análise de perdas | — |
| CausaParada | planejada | bool | padrão falso | Parada com esta causa conta como planejada (RN01) | — |
| CausaParada | exigeObservacao | bool | padrão falso | Obriga observação no apontamento | — |
| CausaParada | abreChamadoAutomatico | bool | padrão falso | Abre chamado sem confirmação (UC06 A2) | — |
| CausaParada | ativa | bool | padrão verdadeiro | Causa inativa não é oferecida nem aceita | — |
| Usuario | id | int | PK | Identificador | — |
| Usuario | matricula | string(20) | único, obrigatório | Matrícula funcional | — |
| Usuario | nome | string(80) | obrigatório | Nome | — |
| Usuario | perfil | PerfilUsuario | obrigatório | Perfil de acesso (RN10) | — |
| Usuario | ativo | bool | padrão verdadeiro | Usuário inativo não executa operações | — |

### 4.2 Pacote Calendario

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| Turno | id | int | PK | Identificador | — |
| Turno | linhaId | int | FK Linha | Linha do turno | FK |
| Turno | codigo | string(10) | obrigatório | Identificação (L1-T1) | — |
| Turno | nome | string(40) | obrigatório | Nome do turno | — |
| Turno | horaInicio | TimeSpan | 00:00 a 23:59 | Início da jornada | — |
| Turno | horaFim | TimeSpan | diferente de horaInicio | Fim; se menor que o início, o turno cruza a meia-noite (RN07) | — |
| Turno | diasDaSemana | string(20) | números de 1 a 7 separados por vírgula | Dias em que o turno vigora: 1 = segunda … 7 = domingo | alterado: formato definido |
| Turno | /cruzaMeiaNoite | bool | derivado | horaFim < horaInicio | novo |
| ParadaProgramada | id | int | PK | Identificador | — |
| ParadaProgramada | linhaId | int | FK Linha | Linha afetada | FK |
| ParadaProgramada | descricao | string(120) | obrigatório | Motivo previsto | — |
| ParadaProgramada | inicio | DateTime | obrigatório | Início previsto | — |
| ParadaProgramada | fim | DateTime | > inicio | Fim previsto | — |
| ParadaProgramada | tipo | string(30) | obrigatório; padrão "manutencao" | Natureza: manutenção, refeição, feriado | — |

### 4.3 Pacote Operacao

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| EventoColeta | id | long | PK | Identificador | — |
| EventoColeta | dispositivoId | int | FK DispositivoColeta | Dispositivo que enviou | FK |
| EventoColeta | sequencia | long | única por dispositivo | Chave de idempotência (RN06) | — |
| EventoColeta | instanteOrigem | DateTime | obrigatório | Momento no equipamento; governa a ordenação (RN05) | — |
| EventoColeta | instanteRecepcao | DateTime | obrigatório | Momento da chegada | — |
| EventoColeta | tipo | TipoEvento | obrigatório | Mudança de estado ou contagem | — |
| EventoColeta | estadoInformado | EstadoMaquina? | obrigatório se tipo = MudancaEstado | Estado comunicado | — |
| EventoColeta | contadorAcumulado | long? | obrigatório se tipo = Contagem; ≥ 0 | Leitura acumulada do contador | alterado: não negativo (MR09) |
| EventoColeta | situacao | SituacaoEvento | obrigatório | Incorporado, Duplicado ou Retido | alterado: Retido em uso (MR08) |
| EventoColeta | periodoMaquinaId | long? | FK PeriodoMaquina | Período a que o evento foi ligado | novo |
| PeriodoMaquina | id | long | PK | Identificador | — |
| PeriodoMaquina | maquinaId | int | FK Maquina | Máquina | FK |
| PeriodoMaquina | ordemProducaoId | int? | FK OrdemProducao | Ordem atribuída; nulo = sem ordem (UC08 A3) | FK |
| PeriodoMaquina | turnoId | int? | FK Turno | Turno em que o período começou (RN07) | FK |
| PeriodoMaquina | substituidoPorId | long? | FK PeriodoMaquina | Versão seguinte; nulo = vigente (RN03) | FK |
| PeriodoMaquina | inicio | DateTime | obrigatório | Início do trecho | — |
| PeriodoMaquina | fim | DateTime? | nulo = em andamento | Fim do trecho | — |
| PeriodoMaquina | origem | OrigemRegistro | obrigatório | Automática ou Manual (UC09 A3) | — |
| PeriodoMaquina | versao | int | ≥ 1; padrão 1 | Número da versão | — |
| PeriodoMaquina | /duracao | TimeSpan? | derivado | fim − inicio | — |
| PeriodoMaquina | /estaAberto | bool | derivado | fim nulo | novo |
| PeriodoMaquina | /vigente | bool | derivado | substituidoPorId nulo | novo |
| PeriodoMaquina | /estado | EstadoMaquina | derivado, definido pela subclasse | Estado do trecho | novo |
| PeriodoProducao | quantidadeProduzida | int | ≥ 0 | Peças apuradas no trecho | — |
| PeriodoProducao | contadorInicial | long | ≥ 0 | Leitura no início | — |
| PeriodoProducao | contadorFinal | long | ≥ 0 | Leitura no fim | — |
| PeriodoProducao | houveDescontinuidade | bool | padrão falso | Reinício do equipamento (UC01 A2) | alterado: critério (MR07) |
| PeriodoParada | planejada | bool | padrão falso | Parada planejada pelo estado informado | — |
| PeriodoParada | microparada | bool | padrão falso | Duração abaixo do limite da linha (RN02) | — |
| PeriodoParada | agrupadorMicroparada | long? | nulo se não agrupada | Início da primeira microparada do grupo (aaaaMMddHHmmss) | alterado: formato |
| PeriodoParada | notificada | bool | padrão falso | Já gerou aviso de parada prolongada | — |
| PeriodoParada | foraDeTurno | bool | padrão falso | Trecho fora do turno, separado da parada planejada | novo |
| PeriodoParada | /exigeClassificacao | bool | derivado | Não planejada, dentro do turno e não microparada | novo |
| PeriodoPreparacao | produtoAnteriorId | int? | FK Produto | Produto que saiu | FK |
| PeriodoPreparacao | produtoSeguinteId | int? | FK Produto | Produto que entrou | FK |
| PeriodoPreparacao | descricaoTroca | string(120)? | opcional | Observação da troca | — |
| OrdemProducao | id | int | PK | Identificador | — |
| OrdemProducao | produtoId | int | FK Produto | Produto da ordem | FK |
| OrdemProducao | linhaId | int | FK Linha | Linha onde roda | FK |
| OrdemProducao | numero | string(30) | único, obrigatório | Número vindo do ERP | — |
| OrdemProducao | quantidadePrevista | int | > 0 | Quantidade planejada | — |
| OrdemProducao | abertura | DateTime? | nulo enquanto liberada | Momento da abertura | — |
| OrdemProducao | encerramento | DateTime? | nulo enquanto não encerrada | Momento do encerramento | — |
| OrdemProducao | situacao | SituacaoOrdem | padrão Liberada | Ciclo de vida | — |
| OrdemProducao | enviadaAoErp | bool | padrão falso | Consolidado enviado; vale também no encerramento automático | alterado (MR13) |
| OrdemProducao | /quantidadeProduzida | int | derivado | Soma dos períodos de produção vigentes | — |
| Apontamento | id | long | PK | Identificador | — |
| Apontamento | periodoParadaId | long | FK PeriodoParada | Parada classificada | FK |
| Apontamento | causaParadaId | int | FK CausaParada | Causa escolhida | FK |
| Apontamento | usuarioId | int | FK Usuario | Autor (RN03) | FK |
| Apontamento | instante | DateTime | obrigatório | Momento do registro | — |
| Apontamento | observacao | string(240)? | obrigatória se a causa exigir | Texto complementar | — |
| Apontamento | versao | int | ≥ 1 | Posição na cadeia de reclassificações (UC05) | — |
| Apontamento | vigente | bool | um por parada | Apontamento em vigor | — |
| CorrecaoRetroativa | id | long | PK | Identificador | — |
| CorrecaoRetroativa | periodoMaquinaId | long | FK PeriodoMaquina | Período corrigido; no lançamento, o período criado | FK |
| CorrecaoRetroativa | usuarioId | int | FK Usuario | Quem pediu | FK |
| CorrecaoRetroativa | instante | DateTime | obrigatório | Momento do pedido | — |
| CorrecaoRetroativa | justificativa | string(240) | obrigatória | Razão da correção | — |
| CorrecaoRetroativa | campoAlterado | string(40) | "ordem", "turno" ou "lancamento" | Campo corrigido | alterado: classificação foi para o UC05; lançamento (MR11) |
| CorrecaoRetroativa | valorAnterior | string(120) | obrigatório | Conteúdo antes | — |
| CorrecaoRetroativa | valorNovo | string(120) | obrigatório | Conteúdo depois; no lançamento, máquina, estado, início e fim | alterado (MR11) |
| CorrecaoRetroativa | liberadaPorPcp | bool | padrão falso | Liberação do PCP em período encerrado (RN09) | — |
| CorrecaoRetroativa | aplicada | bool | padrão falso | A correção já gerou a nova versão | novo (MR03) |
| CorrecaoRetroativa | liberadaPorUsuarioId | int? | FK Usuario | PCP que liberou | novo (MR03) |
| CorrecaoRetroativa | periodoResultanteId | long? | FK PeriodoMaquina | Versão criada pela correção | novo (MR03, MR11) |

### 4.4 Pacote Qualidade

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| RegistroQualidade | id | long | PK | Identificador | — |
| RegistroQualidade | ordemProducaoId | int | FK OrdemProducao | Ordem do registro | FK |
| RegistroQualidade | usuarioId | int | FK Usuario | Quem informou | FK |
| RegistroQualidade | instante | DateTime | obrigatório | Momento do registro | — |
| RegistroQualidade | tipo | TipoRegistroQualidade | obrigatório | Refugo ou retrabalho | — |
| RegistroQualidade | quantidade | int | > 0 | Peças envolvidas | — |
| RegistroQualidade | motivo | string(120) | obrigatório | Razão da não conformidade | — |
| ContagemConferida | id | long | PK | Identificador | — |
| ContagemConferida | ordemProducaoId | int | FK OrdemProducao | Ordem conferida | FK |
| ContagemConferida | periodoInicio | DateTime | obrigatório | Início do intervalo conferido | — |
| ContagemConferida | periodoFim | DateTime | > periodoInicio | Fim do intervalo conferido | — |
| ContagemConferida | quantidadeAprovada | int | ≥ 0 | Peças aprovadas | — |
| ContagemConferida | quantidadeRefugada | int | ≥ 0 | Peças refugadas | — |
| ContagemConferida | quantidadeRetrabalhada | int | ≥ 0 | Peças enviadas a retrabalho | — |
| ContagemConferida | recebidaEm | DateTime | obrigatório | Momento da chegada | — |
| ContagemConferida | /total | int | derivado | Aprovadas + refugadas + retrabalhadas | novo |
| Conciliacao | id | long | PK | Identificador | — |
| Conciliacao | contagemConferidaId | long | FK ContagemConferida | Contagem que originou | FK |
| Conciliacao | tratadaPorUsuarioId | int? | FK Usuario | Líder ou PCP que tratou | FK |
| Conciliacao | quantidadeAutomatica | int | ≥ 0 | Soma dos períodos de produção | — |
| Conciliacao | quantidadeConferida | int | ≥ 0 | Total da contagem conferida | — |
| Conciliacao | /diferencaAbsoluta | int | derivado | conferida − automática | — |
| Conciliacao | /diferencaRelativa | decimal | derivado, 4 casas | Diferença sobre a automática | — |
| Conciliacao | toleranciaPercentual | decimal(5,2) | ≥ 0; padrão 2 | Diferença aceita | alterado: padrão global (MR02) |
| Conciliacao | situacao | SituacaoConciliacao | obrigatório | Conciliada, Divergente ou Tratada | — |
| Conciliacao | causaDivergencia | string(120)? | obrigatória se tratada | Explicação registrada | — |

### 4.5 Pacote Manutencao

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| ChamadoManutencao | id | int | PK | Identificador | — |
| ChamadoManutencao | maquinaId | int | FK Maquina | Equipamento com falha | FK |
| ChamadoManutencao | periodoParadaId | long? | FK PeriodoParada | Parada de origem | FK |
| ChamadoManutencao | numero | string(20) | único; formato CH-nnnnn | Número gerado na abertura | alterado: formato |
| ChamadoManutencao | abertura | DateTime | obrigatório | Momento da abertura | — |
| ChamadoManutencao | encerramento | DateTime? | nulo enquanto aberto | Momento do encerramento | — |
| ChamadoManutencao | sintoma | string(240) | obrigatório | Problema observado | — |
| ChamadoManutencao | criticidade | int | 1 a 5; padrão 3 | Prioridade; 3 na abertura automática | alterado: padrão |
| ChamadoManutencao | situacao | SituacaoChamado | obrigatório | Aberto, Em atendimento ou Encerrado | — |
| ChamadoManutencao | aberturaAutomatica | bool | padrão falso | Criado pela causa, sem confirmação (UC06 A2) | — |
| ChamadoManutencao | /tempoAtendimento | TimeSpan? | derivado | encerramento − abertura | — |
| ChamadoManutencao | /emAberto | bool | derivado | Situação diferente de Encerrado | novo |
| Intervencao | id | int | PK | Identificador | — |
| Intervencao | chamadoManutencaoId | int | FK ChamadoManutencao | Chamado atendido | FK |
| Intervencao | usuarioId | int | FK Usuario | Técnico | FK |
| Intervencao | inicio | DateTime | obrigatório | Início do atendimento | — |
| Intervencao | fim | DateTime? | ≥ inicio | Fim do atendimento | — |
| Intervencao | diagnostico | string(240) | obrigatório | Causa identificada | — |
| Intervencao | acaoRealizada | string(240) | obrigatório | O que foi feito | — |
| Intervencao | pecasSubstituidas | string(240)? | opcional | Componentes trocados | — |

### 4.6 Pacote Analise

| Classe | Atributo | Tipo | Restrição | Descrição | Mudança |
|---|---|---|---|---|---|
| ApuracaoIndicador | id | long | PK | Identificador | — |
| ApuracaoIndicador | maquinaId | int | FK Maquina | Máquina apurada | FK |
| ApuracaoIndicador | turnoId | int? | FK Turno | Recorte por turno | FK |
| ApuracaoIndicador | ordemProducaoId | int? | FK OrdemProducao | Recorte por ordem | FK |
| ApuracaoIndicador | intervaloInicio | DateTime | obrigatório | Início do intervalo | — |
| ApuracaoIndicador | intervaloFim | DateTime | > intervaloInicio | Fim do intervalo | — |
| ApuracaoIndicador | tempoProgramado | TimeSpan | ≥ 0 | Calendário − parada planejada | — |
| ApuracaoIndicador | tempoProduzindo | TimeSpan | ≥ 0 | Tempo em produção no calendário | — |
| ApuracaoIndicador | tempoPreparacao | TimeSpan | ≥ 0 | Tempo em preparação no calendário | — |
| ApuracaoIndicador | tempoParadaNaoPlanejada | TimeSpan | ≥ 0 | Tempo em parada não planejada no calendário | — |
| ApuracaoIndicador | quantidadeProduzida | int | ≥ 0 | Peças no intervalo | — |
| ApuracaoIndicador | quantidadeAprovada | int | ≥ 0; ≤ produzida | Peças aprovadas | — |
| ApuracaoIndicador | quantidadeEsperada | int | ≥ 0 | Peças possíveis no tempo de ciclo | novo (MR12) |
| ApuracaoIndicador | provisoria | bool | padrão falso | Há parada sem apontamento (UC12 A1) | — |
| ApuracaoIndicador | desempenhoIncompleto | bool | padrão falso | Faltou tempo de ciclo ou ordem (UC12 A3) | novo (MR12) |
| ApuracaoIndicador | ressalva | string? | opcional | Avisos da apuração | novo (MR12) |
| ApuracaoIndicador | versaoDados | int | ≥ 1 | Versão da apuração (RN08) | — |
| ApuracaoIndicador | apuradaEm | DateTime | obrigatório | Momento do cálculo | — |
| ApuracaoIndicador | /disponibilidade | decimal | derivado, 0 a 1, 4 casas | tempoProduzindo ÷ tempoProgramado | — |
| ApuracaoIndicador | /desempenho | decimal? | derivado, 4 casas; nulo se incompleto | produzida ÷ esperada | alterado: pode ser nulo (MR12) |
| ApuracaoIndicador | /qualidade | decimal | derivado, 0 a 1, 4 casas | aprovada ÷ produzida | — |
| ApuracaoIndicador | /eficienciaGlobal | decimal? | derivado, 4 casas; nulo se incompleto | D × P × Q | alterado: pode ser nulo (MR12) |
| Notificacao | id | long | PK | Identificador | — |
| Notificacao | periodoParadaId | long? | FK PeriodoParada | Parada do aviso (UC03) | FK |
| Notificacao | chamadoManutencaoId | int? | FK ChamadoManutencao | Chamado do aviso (UC06) | FK |
| Notificacao | assunto | string(120) | obrigatório | Título | — |
| Notificacao | mensagem | string(480) | obrigatório | Corpo | — |
| Notificacao | destinatario | string(120) | obrigatório | "manutencao" ou "lideres-linha-código da linha" | alterado: destinatários definidos |
| Notificacao | criadaEm | DateTime | obrigatório | Momento da emissão | — |
| Notificacao | entregueEm | DateTime? | nulo enquanto não entregue | Confirmação de entrega | — |
| Notificacao | tentativas | int | ≥ 0 | Retornos recebidos do serviço (UC06 E1) | — |
| Notificacao | situacao | SituacaoNotificacao | padrão Pendente | Pendente, Entregue ou Falha | — |

### 4.7 Enumerações

| Enumeração | Valores | Uso | Mudança |
|---|---|---|---|
| PerfilUsuario | Operador, LiderProducao, Pcp, Manutencao, Gerencia | Perfil de acesso (RN10) | — |
| EstadoMaquina | Produzindo, Preparacao, ParadaPlanejada, ParadaNaoPlanejada, ForaDeTurno | Estado de um período (RN01) | — |
| CategoriaCausa | FalhaEquipamento, FaltaMaterial, TrocaDeProduto, QualidadeDeProcesso, FaltaDeOperador, Organizacional, Externa | Grupo da causa (UC13) | — |
| OrigemRegistro | Automatica, Manual | Origem do período (UC09) | — |
| TipoEvento | MudancaEstado, Contagem | Natureza do evento | — |
| SituacaoEvento | Incorporado, Duplicado, Retido | Destino do evento (UC01) | — |
| SituacaoOrdem | Liberada, EmExecucao, Encerrada, Cancelada | Ciclo da ordem (UC08) | — |
| TipoRegistroQualidade | Refugo, Retrabalho | Registro do operador (UC10) | — |
| SituacaoConciliacao | Conciliada, Divergente, Tratada | Resultado da conciliação (UC11) | — |
| SituacaoChamado | Aberto, EmAtendimento, Encerrado | Ciclo do chamado (UC06, UC07) | — |
| SituacaoNotificacao | Pendente, Entregue, Falha | Entrega do aviso | — |
| CriterioComparacao | Maquina, Linha, Turno, Produto | Agrupamento do comparativo (UC14) | novo (MR14) |
| TipoRelatorio | Indicadores, Paradas, Producao, Manutencao | Tipo do relatório exportado (UC17) | novo (MR16) |

---

## 5. Diagramas de sequência

Há um diagrama para cada caso de uso detalhado. Os participantes são as classes reais do código: tela ou controller, serviço, entidade e `IContextoDados`, que dá acesso aos repositórios. As mensagens usam os nomes dos métodos da [seção 6](#6-projeto-diagramas-de-comunicação-e-cabeçalhos-de-métodos).

### 5.1 UC01: Coletar eventos do chão de fábrica

```mermaid
sequenceDiagram
  actor D as Dispositivo de Coleta
  participant C as ColetaController
  participant S as ServicoColeta
  participant Disp as DispositivoColeta
  participant R as IContextoDados
  D->>C: POST /api/coleta/{id}/eventos (lote)
  C->>S: ReceberLote(dispositivoId, eventos)
  S->>R: Dispositivos.Obter(dispositivoId)
  alt dispositivo desconhecido (E1)
    S-->>C: RecursoNaoEncontradoException
    C-->>D: 404
  end
  loop cada evento do lote
    S->>S: ValidarEvento(evento)
  end
  Note over S: um evento inválido recusa o lote inteiro (E4, 422)
  S->>R: sequências já gravadas do dispositivo
  loop eventos por instante de origem e sequência
    alt sequência já registrada (RN06)
      S->>S: duplicados + 1
    else origem mais de 5 min no futuro (E3)
      S->>R: Eventos.Adicionar(evento Retido)
    else
      S->>R: Eventos.Adicionar(evento Incorporado)
      S->>Disp: RegistrarRecebimento(sequencia, instanteOrigem)
    end
  end
  S->>R: Dispositivos.Salvar(dispositivo)
  opt houve evento incorporado
    S->>S: ReconstruirLinhaDoTempo(maquinaId)
    Note over S: DerivarPeriodos (RN01), AcumularContagens (A2), MarcarMicroparadas (RN02), AplicarVersionamento (RN03, RN05, RN07), VincularEventos
    S->>R: Periodos.Adicionar ou Salvar
  end
  S-->>C: ResultadoLote(incorporados, duplicados, retidos, ultimaSequencia)
  C-->>D: 200 OK
```

### 5.2 UC04: Classificar parada

```mermaid
sequenceDiagram
  actor O as Operador ou Líder
  participant P as Página Paradas
  participant S as ServicoParadas
  participant A as Apontamento
  participant R as IContextoDados
  O->>P: escolhe parada, causa e observação
  P->>S: Classificar(paradaId, causaId, usuarioId, observacao)
  S->>S: ExigirPerfil(usuarioId, Operador, LiderProducao)
  S->>R: PeriodoVigente(paradaId)
  S->>S: confere não planejada, dentro do turno e sem apontamento vigente (E1)
  S->>R: Causas.Obter(causaId)
  S->>A: Classificar(paradaId, causa, usuarioId, agora, observacao)
  Note right of A: causa ativa (E2) e observação exigida (E3)
  A-->>S: apontamento versão 1
  S->>R: Apontamentos.Adicionar(apontamento)
  opt microparada com agrupador (A1)
    loop cada parada do grupo sem apontamento
      S->>A: Classificar(...)
      S->>R: Apontamentos.Adicionar(...)
    end
  end
  S->>S: AbrirChamadoSeNecessario(parada, causa)
  opt causa de falha com abertura automática (A2)
    Note over S,R: segue o UC06 A2
  end
  S-->>P: apontamento
  P-->>O: mensagem de sucesso, ou o erro 403 ou 422 como texto
```

### 5.3 UC06: Abrir chamado de manutenção

```mermaid
sequenceDiagram
  actor L as Líder de Produção
  participant P as Página Manutenção
  participant M as ServicoManutencao
  participant N as Notificacao
  participant R as IContextoDados
  actor SN as Serviço de Notificação
  L->>P: máquina, parada, sintoma e criticidade
  P->>M: AbrirChamado(maquinaId, paradaId, sintoma, criticidade, usuarioId)
  M->>M: ExigirPerfil(usuarioId, LiderProducao)
  M->>R: Maquinas.Obter(maquinaId)
  M->>M: Validar sintoma, criticidade de 1 a 5, parada da mesma máquina (E3)
  M->>R: chamados abertos da máquina
  alt já existe chamado aberto (A1)
    M-->>P: chamado existente
  else
    M->>R: Chamados.Adicionar(chamado), depois Salvar com número CH-nnnnn
    M->>R: Notificacoes.Adicionar(destinatário manutencao, Pendente)
    M-->>P: chamado novo
  end
  P-->>L: mensagem com o número do chamado
  SN->>M: EntregarNotificacao(notificacaoId, sucesso)
  alt entregue
    M->>N: MarcarEntregue(agora)
  else falha (E1)
    M->>N: RegistrarFalha()
  end
  M->>R: Notificacoes.Salvar(notificacao)
```

Na abertura automática (A2), `ServicoParadas.AbrirChamadoSeNecessario` executa os mesmos passos a partir do A1, sem conferir perfil, com criticidade 3 e a marca de abertura automática.

### 5.4 UC08: Abrir e encerrar ordem de produção

```mermaid
sequenceDiagram
  actor U as Operador, Líder ou PCP
  participant P as Página Ordens
  participant S as ServicoOrdens
  participant Ant as Ordem anterior
  participant O as OrdemProducao
  participant R as IContextoDados
  U->>P: escolhe a ordem e pede a abertura
  P->>S: Abrir(ordemId, usuarioId)
  S->>S: ExigirPerfil(Operador, LiderProducao, Pcp)
  S->>R: Ordens.Obter(ordemId), Linhas.Obter(linhaId)
  S->>S: Validar(linha ativa)
  S->>S: OrdemEmExecucao(linhaId)
  opt outra ordem em execução na linha
    S->>Ant: Encerrar(agora)
    S->>Ant: EnviadaAoErp = true
    S->>R: Ordens.Salvar(anterior)
  end
  S->>O: Iniciar(agora)
  Note right of O: exige a situação Liberada (E3)
  S->>R: Ordens.Salvar(ordem)
  S-->>P: ResultadoAbertura(aberta, encerradaAutomaticamente)
  U->>P: pede o encerramento
  P->>S: Encerrar(ordemId, usuarioId)
  S->>O: Encerrar(agora)
  S->>R: Ordens.Salvar(ordem com EnviadaAoErp)
  P->>S: Consolidar(ordemId)
  S->>R: períodos da ordem e registros de qualidade
  S-->>P: ApontamentoConsolidado(produzida, refugo, retrabalho, tempo de parada)
```

### 5.5 UC09: Corrigir atribuição retroativa

```mermaid
sequenceDiagram
  actor L as Líder ou PCP
  participant P as Página Correções
  participant S as ServicoCorrecoes
  participant C as CorrecaoRetroativa
  participant Per as PeriodoMaquina
  participant I as ServicoIndicadores
  participant R as IContextoDados
  L->>P: período, nova ordem e justificativa
  P->>S: CorrigirOrdemDoPeriodo(periodoId, ordemId, usuarioId, justificativa)
  S->>S: ExigirPerfil(LiderProducao, Pcp)
  S->>R: PeriodoVigente(periodoId), Ordens.Obter(ordemId), Maquinas.Obter(maquinaId)
  S->>S: Validar mesma linha (E1), ordem não cancelada e diferente da atual
  S->>C: Registrar(periodo, campo ordem, valor anterior, valor novo, usuarioId, justificativa, agora)
  S->>S: Processar(correcao, periodo, usuario)
  alt período encerrado e usuário não é PCP (A1)
    S->>R: Correcoes.Adicionar(correção pendente)
    S-->>P: aguardando liberação do PCP
  else
    opt período encerrado e usuário é PCP
      S->>C: LiberarPorPcp(usuarioId)
    end
    S->>R: Correcoes.Adicionar(correção)
    S->>S: Aplicar(correcao)
    S->>Per: NovaVersao()
    Per-->>S: nova versão com Versao + 1
    S->>R: Periodos.Adicionar(nova versão)
    S->>Per: SubstituirPor(nova versão)
    S->>R: Periodos.Salvar(período anterior), Correcoes.Salvar(Aplicada)
    S->>I: ReapurarAfetadas(maquinaId, inicio, fim)
    S-->>P: correção aplicada
  end
  Note over L,S: depois, o PCP chama LiberarPeriodoEncerrado(correcaoId) e o fluxo segue em Aplicar
```

### 5.6 UC11: Conciliar contagem automática e conferida

```mermaid
sequenceDiagram
  actor Q as Sistema da Qualidade
  participant S as ServicoConciliacao
  participant C as Conciliacao
  participant R as IContextoDados
  actor L as Líder ou PCP
  Q->>S: Conciliar(contagemConferida, tolerancia opcional)
  S->>R: Ordens.Obter(ordemId)
  alt ordem inexistente (E1)
    S-->>Q: 404
  end
  S->>S: Validar intervalo e quantidades (E3)
  S->>R: ContagensConferidas.Adicionar(contagem com recebidaEm)
  S->>R: períodos de produção vigentes da ordem com início no intervalo
  S->>S: automática = soma de QuantidadeProduzida
  S->>C: Comparar(contagem, automatica, tolerancia ou 2%)
  C-->>S: Conciliada ou Divergente
  S->>R: Conciliacoes.Adicionar(conciliacao)
  S-->>Q: conciliação
  opt Divergente (A2)
    L->>S: Tratar(conciliacaoId, usuarioId, causa)
    S->>S: ExigirPerfil(LiderProducao, Pcp)
    S->>C: Tratar(usuarioId, causa)
    S->>R: Conciliacoes.Salvar(conciliação Tratada)
  end
```

### 5.7 UC12: Apurar indicadores de eficiência

```mermaid
sequenceDiagram
  actor G as Líder, PCP ou Gerência
  participant P as Página Indicadores
  participant S as ServicoIndicadores
  participant T as Turno
  participant R as IContextoDados
  G->>P: máquina e intervalo, turno e ordem opcionais
  P->>S: Apurar(maquinaId, inicio, fim, turnoId, ordemId)
  S->>S: Calcular(...)
  S->>R: turnos da linha
  S->>T: IntervalosEntre(inicio, fim)
  S->>R: paradas programadas da linha
  S->>S: Intervalos.Uniao e Intervalos.Subtrair dão o calendário
  alt calendário vazio (E1)
    S-->>P: RegraDeNegocioException (422)
  end
  S->>R: períodos vigentes da máquina, filtrados pela ordem
  S->>S: soma produzindo, preparação, parada planejada e não planejada no calendário
  S->>R: tempos de ciclo vigentes, para a quantidade esperada (A3 se faltar)
  S->>R: contagens conferidas ou registros de refugo, para a quantidade aprovada
  S->>R: conciliações divergentes da ordem, para a ressalva (E2)
  S->>S: VersaoDados = maior versão da mesma chave + 1 (RN08)
  S->>R: Apuracoes.Adicionar(apuracao)
  S-->>P: ApuracaoIndicador com D, P, Q, OEE e ressalvas
```

---

## 6. Projeto: diagramas de comunicação e cabeçalhos de métodos

### 6.1 Diagramas de comunicação

Os diagramas de comunicação mostram os mesmos casos pelo ângulo das ligações entre objetos. A numeração das mensagens indica a ordem. Cada objeto que recebe mensagem precisa do método correspondente, e é daí que sai a lista de cabeçalhos da seção 6.2.

**UC01: Coletar eventos**

```mermaid
flowchart LR
  D(["Dispositivo de Coleta"])
  C["ColetaController"]
  S["ServicoColeta"]
  Disp["DispositivoColeta"]
  Per["PeriodoMaquina"]
  R[("IContextoDados")]
  D -- "1: POST eventos" --> C
  C -- "2: ReceberLote()" --> S
  S -- "3: ValidarEvento()<br/>6: ReconstruirLinhaDoTempo()" --> S
  S -- "4: Dispositivos.Obter()<br/>5: Eventos.Adicionar()<br/>8: Periodos.Adicionar() / Salvar()" --> R
  S -- "5.1: RegistrarRecebimento()" --> Disp
  S -- "7: NovaVersao()<br/>7.1: SubstituirPor()" --> Per
```

**UC04: Classificar parada**

```mermaid
flowchart LR
  O(["Operador"])
  P["ParadasModel"]
  S["ServicoParadas"]
  A["Apontamento"]
  R[("IContextoDados")]
  O -- "1: classificar" --> P
  P -- "2: Classificar()" --> S
  S -- "3: ExigirPerfil()<br/>7: AbrirChamadoSeNecessario()" --> S
  S -- "4: PeriodoVigente()<br/>4.1: Causas.Obter()<br/>6: Apontamentos.Adicionar()<br/>7.1: Chamados.Adicionar()<br/>7.2: Notificacoes.Adicionar()" --> R
  S -- "5: Classificar()" --> A
```

**UC09: Corrigir atribuição retroativa**

```mermaid
flowchart LR
  L(["Líder ou PCP"])
  P["CorrecoesModel"]
  S["ServicoCorrecoes"]
  C["CorrecaoRetroativa"]
  Per["PeriodoMaquina"]
  I["ServicoIndicadores"]
  R[("IContextoDados")]
  L -- "1: corrigir" --> P
  P -- "2: CorrigirOrdemDoPeriodo()" --> S
  S -- "3: ExigirPerfil()<br/>5: Processar()<br/>6: Aplicar()" --> S
  S -- "4: Registrar()<br/>5.1: LiberarPorPcp()" --> C
  S -- "6.1: NovaVersao()<br/>6.3: SubstituirPor()" --> Per
  S -- "5.2: Correcoes.Adicionar()<br/>6.2: Periodos.Adicionar()<br/>6.4: Periodos.Salvar()" --> R
  S -- "7: ReapurarAfetadas()" --> I
  I -- "7.1: Apuracoes.Adicionar()" --> R
```

### 6.2 Cabeçalhos das entidades (Models)

```csharp
// Base (Models)
long IEntidade.Chave { get; set; }                       // implementação explícita em EntidadeInt e EntidadeLong

// Cadastro
bool Linha.EhMicroparada(TimeSpan duracao);              // RN02
bool Linha.EhParadaProlongada(TimeSpan duracao);         // UC03
void DispositivoColeta.RegistrarRecebimento(long sequencia, DateTime instanteOrigem);
bool DispositivoColeta.EmSilencio(DateTime agora);       // UC01 E2
bool TempoCiclo.VigenteEm(DateTime instante);

// Calendario
bool Turno.CruzaMeiaNoite { get; }                       // RN07
IReadOnlySet<int> Turno.Dias();
DateTime? Turno.DiaDoTurno(DateTime instante);           // RN07
bool Turno.Atende(DateTime instante);
IEnumerable<(DateTime Inicio, DateTime Fim)> Turno.IntervalosEntre(DateTime de, DateTime ate);

// Operacao
void PeriodoMaquina.Encerrar(DateTime fim);
TimeSpan PeriodoMaquina.SobreposicaoCom(DateTime de, DateTime ate, DateTime agora);
PeriodoMaquina PeriodoMaquina.NovaVersao();              // RN03
void PeriodoMaquina.SubstituirPor(PeriodoMaquina nova);
abstract EstadoMaquina PeriodoMaquina.Estado { get; }    // sobrescrito nas três subclasses
virtual string PeriodoMaquina.Assinatura();              // sobrescrito em PeriodoProducao e PeriodoParada
virtual void PeriodoMaquina.CopiarConteudoDe(PeriodoMaquina outro);
bool PeriodoParada.ExigeClassificacao { get; }
void OrdemProducao.Iniciar(DateTime instante);
void OrdemProducao.Encerrar(DateTime instante);
void OrdemProducao.Cancelar();
void OrdemProducao.AdicionarPeriodo(PeriodoProducao periodo);
static Apontamento Apontamento.Classificar(long periodoParadaId, CausaParada causa, int usuarioId, DateTime instante, string? observacao);
Apontamento Apontamento.Reclassificar(CausaParada nova, int usuarioId, DateTime instante, string? observacao);
static CorrecaoRetroativa CorrecaoRetroativa.Registrar(PeriodoMaquina periodo, string campo, string valorAnterior, string valorNovo, int usuarioId, string justificativa, DateTime instante);
void CorrecaoRetroativa.LiberarPorPcp(int usuarioPcpId); // RN09

// Qualidade
static RegistroQualidade RegistroQualidade.Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId, DateTime instante);
int ContagemConferida.Total { get; }
static Conciliacao Conciliacao.Comparar(ContagemConferida conferida, int quantidadeAutomatica, decimal toleranciaPercentual);
void Conciliacao.Tratar(int usuarioId, string causa);

// Manutencao
void ChamadoManutencao.IniciarAtendimento(DateTime instante);
void ChamadoManutencao.Encerrar(DateTime instante);
static Intervencao Intervencao.Registrar(ChamadoManutencao chamado, int usuarioId, string diagnostico, string acao, string? pecas, DateTime inicio, DateTime fim);

// Analise
decimal ApuracaoIndicador.Disponibilidade { get; }
decimal? ApuracaoIndicador.Desempenho { get; }
decimal ApuracaoIndicador.Qualidade { get; }
decimal? ApuracaoIndicador.EficienciaGlobal { get; }
void Notificacao.MarcarEntregue(DateTime instante);
void Notificacao.RegistrarFalha();                       // UC06 E1
```

### 6.3 Cabeçalhos dos contratos (Interfaces)

```csharp
interface IRelogio { DateTime Agora { get; } }

interface IRepositorio<T> : IEnumerable<T> where T : class, IEntidade
{
    int Count { get; }
    T? Obter(long id);
    long ProximoId();
    T Adicionar(T entidade);
    void Salvar(T entidade);
    IReadOnlyList<T> Historico(long id);
}

interface IContextoDados
{
    // um repositório por coleção: Linhas, Maquinas, Dispositivos, Produtos, TemposCiclo, Causas, Usuarios,
    // Turnos, ParadasProgramadas, Eventos, Periodos, Ordens, Apontamentos, Correcoes, RegistrosQualidade,
    // ContagensConferidas, Conciliacoes, Chamados, Intervencoes, Notificacoes, Apuracoes (21 no total)
    IRepositorio<T> Repositorio<T>() where T : class, IEntidade;
    void ReconstituirRelacoes();
}

interface IServicoColeta            // UC01
{
    ResultadoLote ReceberLote(int dispositivoId, IEnumerable<EventoColeta> lote);
    IReadOnlyList<DispositivoColeta> DispositivosSemColeta();
    EstadoMaquina EstadoDe(PeriodoMaquina periodo);
    void ReconstruirLinhaDoTempo(int maquinaId);
}

interface IServicoParadas           // UC03, UC04, UC05, UC06 A2
{
    IReadOnlyList<PeriodoParada> ParadasPendentes(int? maquinaId = null);
    Apontamento? ApontamentoVigente(long periodoParadaId);
    IReadOnlyList<Apontamento> HistoricoDoApontamento(long periodoParadaId);
    Apontamento Classificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
    Apontamento Reclassificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
    ChamadoManutencao? AbrirChamadoSeNecessario(PeriodoParada parada, CausaParada causa);
    IReadOnlyList<Notificacao> NotificarParadasProlongadas();
}

interface IServicoOrdens            // UC08
{
    IReadOnlyList<OrdemProducao> Listar(int? linhaId = null);
    int ImportarDoErp(IEnumerable<OrdemProducao> ordensErp);
    OrdemProducao? OrdemEmExecucao(int linhaId);
    ResultadoAbertura Abrir(int ordemId, int usuarioId);
    OrdemProducao Encerrar(int ordemId, int usuarioId);
    OrdemProducao Cancelar(int ordemId, int usuarioId);
    ApontamentoConsolidado Consolidar(int ordemId);
}

interface IServicoConciliacao       // UC11
{
    Conciliacao Conciliar(ContagemConferida contagem, decimal? toleranciaPercentual = null);
    Conciliacao Tratar(long conciliacaoId, int usuarioId, string causa);
    IReadOnlyList<Conciliacao> Divergentes();
}

interface IServicoIndicadores       // UC12
{
    ApuracaoIndicador Calcular(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    ApuracaoIndicador Apurar(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    ApuracaoIndicador Recalcular(long apuracaoId);
    IReadOnlyList<ApuracaoIndicador> Historico(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
    int ReapurarAfetadas(int maquinaId, DateTime inicio, DateTime fim);
}

interface IServicoManutencao        // UC06 manual, UC07
{
    ChamadoManutencao AbrirChamado(int maquinaId, long? periodoParadaId, string sintoma, int criticidade, int usuarioId);
    Intervencao RegistrarAtendimento(int chamadoId, int usuarioId, string diagnostico, string acao, string? pecas);
    ChamadoManutencao Encerrar(int chamadoId, int usuarioId);
    IReadOnlyList<ChamadoManutencao> Chamados(bool somenteAbertos = false);
    IReadOnlyList<Intervencao> Intervencoes(int chamadoId);
    Notificacao EntregarNotificacao(long notificacaoId, bool sucesso);
}

interface IServicoCorrecoes         // UC09
{
    IReadOnlyList<PeriodoMaquina> PeriodosDoIntervalo(int maquinaId, DateTime inicio, DateTime fim);
    CorrecaoRetroativa CorrigirOrdemDoPeriodo(long periodoId, int? ordemId, int usuarioId, string justificativa);
    CorrecaoRetroativa CorrigirTurnoDoPeriodo(long periodoId, int? turnoId, int usuarioId, string justificativa);
    CorrecaoRetroativa LancarManual(int maquinaId, DateTime inicio, DateTime fim, EstadoMaquina estado, int usuarioId, string justificativa);
    CorrecaoRetroativa LiberarPeriodoEncerrado(long correcaoId, int usuarioPcpId);
    IReadOnlyList<CorrecaoRetroativa> AguardandoLiberacao();
}

interface IServicoMonitoramento     // UC02
{
    PainelMaquina Situacao(int maquinaId);
    IReadOnlyList<PainelMaquina> VisaoDaLinha(int linhaId);
    IReadOnlyList<PainelMaquina> VisaoGeral();
}

interface IServicoQualidade         // UC10
{
    RegistroQualidade Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId);
    IReadOnlyList<RegistroQualidade> DaOrdem(int ordemId);
}

interface IServicoAnalise           // UC13, UC14
{
    IReadOnlyList<PerdaPorCausa> RankingDeCausas(int? linhaId, DateTime inicio, DateTime fim);
    IReadOnlyList<DivergenciaPorCausa> DivergenciasPorCausa();
    Comparativo Comparar(CriterioComparacao criterio, DateTime inicio, DateTime fim);
}

interface IServicoCadastros         // UC15, UC16
{
    T Salvar<T>(T entidade, int usuarioId) where T : class, IEntidade;
    IReadOnlyList<T> Listar<T>() where T : class, IEntidade;
}

interface IServicoRelatorios        // UC17, UC18
{
    byte[] Exportar(TipoRelatorio tipo, DateTime inicio, DateTime fim);
    IReadOnlyList<EntradaHistorico> HistoricoDoEquipamento(int maquinaId);
}
```

### 6.4 Cabeçalhos internos dos serviços (Services)

São os métodos que aparecem como mensagens a si mesmo nos diagramas de sequência e de comunicação.

```csharp
// ServicoBase: base abstrata de todos os serviços
protected DateTime Agora { get; }
protected Usuario ExigirPerfil(int usuarioId, params PerfilUsuario[] perfis);   // RN10: 404 usuário, 403 perfil
protected static T Exigir<T>(IRepositorio<T> repo, long id, string nome);       // 404
protected static void Validar(bool condicao, string mensagem);                  // 422
protected PeriodoMaquina PeriodoVigente(long periodoId);                        // segue a cadeia de versões
protected Func<long, HashSet<long>> Cadeias();                                  // todas as versões de um período
protected Func<long, Apontamento?> ApontamentosVigentes();
protected bool EhPlanejada(PeriodoParada p, Func<long, Apontamento?> apontamento); // RN01
protected OrdemProducao? OrdemEmExecucaoNaLinha(int linhaId);

// ServicoColeta (UC01)
private static void ValidarEvento(EventoColeta e);                                  // E4
private static List<PeriodoMaquina> DerivarPeriodos(int maquinaId, List<EventoColeta> eventos); // RN01
private static PeriodoMaquina Criar(EstadoMaquina estado, int maquinaId, DateTime inicio);
private void AcumularContagens(List<PeriodoMaquina> derivados, List<EventoColeta> eventos);     // A2
private void MarcarMicroparadas(Linha linha, List<PeriodoMaquina> derivados);                   // RN02
private List<PeriodoMaquina> AplicarVersionamento(Maquina maquina, List<PeriodoMaquina> derivados); // RN03, RN05
private int? OrdemEm(int linhaId, DateTime instante);
private void VincularEventos(List<EventoColeta> eventos, List<PeriodoMaquina> vigentes);

// ServicoParadas (UC04)
private PeriodoParada ObterParada(long id);

// ServicoCorrecoes (UC09)
private bool EmFechamentoEncerrado(PeriodoMaquina p);                               // RN09
private CorrecaoRetroativa Processar(CorrecaoRetroativa c, PeriodoMaquina p, Usuario u);
private void Aplicar(CorrecaoRetroativa c);                                         // RN03, RN08

// ServicoIndicadores (UC12) e Intervalos
private IEnumerable<ApuracaoIndicador> MesmaChave(ApuracaoIndicador a);
public static ApuracaoIndicador Somar(IEnumerable<ApuracaoIndicador> partes);       // usado no UC14
public static List<(DateTime Inicio, DateTime Fim)> Intervalos.Uniao(IEnumerable<(DateTime Inicio, DateTime Fim)> itens);
public static List<(DateTime Inicio, DateTime Fim)> Intervalos.Subtrair(List<(DateTime Inicio, DateTime Fim)> baseIv, IEnumerable<(DateTime Inicio, DateTime Fim)> remover);
public static TimeSpan Intervalos.Soma(IEnumerable<(DateTime Inicio, DateTime Fim)> itens);

// ServicoCadastros (UC15, UC16)
private void EncerrarVigenciaAnterior(TempoCiclo novo);
private void ValidarCadastro(object entidade);
```

### 6.5 Classes, atributos e relações novas

O modelo de domínio do TP3 descreve o que o sistema guarda. Para executar os diagramas de sequência foram necessárias classes de projeto que o TP3 não tinha:

| Classe ou grupo | Camada | Responsabilidade |
|---|---|---|
| `IEntidade`, `EntidadeInt`, `EntidadeLong` | Models | Chave comum, para que um único repositório genérico atenda as 21 coleções |
| `RegraDeNegocioException`, `PermissaoNegadaException`, `RecursoNaoEncontradoException` | Models | Violação de regra (422), perfil sem permissão (403) e recurso inexistente (404) |
| Records de requisição (`EventoRequisicao`, `ClassificacaoRequisicao`…) | Models | Corpos de entrada da API |
| Records de resultado (`ResultadoLote`, `ResultadoAbertura`, `ApontamentoConsolidado`, `PainelMaquina`, `PerdaPorCausa`, `DivergenciaPorCausa`, `ItemComparativo`, `Comparativo`, `EntradaHistorico`) | Models | Respostas compostas que não são entidades |
| `CriterioComparacao`, `TipoRelatorio` | Models | Parâmetros fechados do UC14 e do UC17 |
| `IRepositorio<T>`, `IContextoDados`, `IRelogio` | Interfaces | Acesso aos dados e ao tempo sem depender da implementação |
| `IServicoColeta` … `IServicoRelatorios` (12) | Interfaces | Um contrato por grupo de casos de uso |
| `ServicoBase` e 12 serviços | Services | Regras que cruzam várias entidades; cabeçalhos nas seções 6.3 e 6.4 |
| `OpcoesAplicacao` | Services | Parâmetros: limite do contador, tolerâncias, janela de microparada, prazo de fechamento, fração de ritmo |
| `Intervalos` | Services | Aritmética de intervalos do calendário |
| `RelogioSistema`, `RelogioFixo` | Services | Relógio real e relógio fixo dos testes |
| `RepositorioMemoria<T>`, `RepositorioCsv<T>`, `ContextoDadosMemoria`, `ContextoDadosCsv` | Repositories | Persistência em memória (testes) e em CSV (aplicação) |
| `MapeadorReflexao<T>`, `MapeadorPeriodo` e os 4 mapeadores do TP3 | Repositories | Conversão entre linha de CSV e objeto |

**Relações novas entre classes de projeto:**

```mermaid
classDiagram
  direction LR
  class ServicoBase {
    <<abstract>>
    #IContextoDados Ctx
    #IRelogio Relogio
    #OpcoesAplicacao Opcoes
  }
  class IContextoDados {
    <<interface>>
  }
  class IRelogio {
    <<interface>>
  }
  class ServicoCorrecoes
  class ServicoAnalise
  class ServicoColeta
  class IServicoIndicadores {
    <<interface>>
  }
  class ServicoIndicadores
  class ContextoDadosCsv
  class ContextoDadosMemoria
  ServicoBase <|-- ServicoColeta
  ServicoBase <|-- ServicoCorrecoes
  ServicoBase <|-- ServicoAnalise
  ServicoBase <|-- ServicoIndicadores
  ServicoBase --> IContextoDados
  ServicoBase --> IRelogio
  IServicoIndicadores <|.. ServicoIndicadores
  ServicoCorrecoes --> IServicoIndicadores : reapura após correção
  ServicoAnalise --> IServicoIndicadores : calcula o comparativo
  IContextoDados <|.. ContextoDadosCsv
  IContextoDados <|.. ContextoDadosMemoria
```

Os outros oito serviços herdam de `ServicoBase` da mesma forma. Nenhum serviço conhece `ContextoDadosCsv`: a escolha da implementação é feita só no `Program.cs`.

---

## 7. Implementação

### 7.1 Revisão do que foi implementado no TP3

| No TP3 | Agora | Motivo |
|---|---|---|
| Solução `ProducaoMonitor` com 4 projetos (Dominio, Csv, Web, Testes) | Solução `IntelliLine` com 5 projetos (Models, Interfaces, Repositories, Services, Web) e o projeto de testes | As regras de negócio entraram. Separar contratos e serviços faz o compilador impedir que um serviço dependa do CSV |
| CSV usado para importar e exportar | CSV também é o banco do sistema, append-only, em `dados/banco/` | O histórico de versões exigido pela RN03 e pela RN08 fica no próprio arquivo |
| Um mapeador escrito à mão por entidade | 4 mapeadores à mão (máquina, causa, ordem, evento), `MapeadorReflexao<T>` para as demais coleções e `MapeadorPeriodo` para as três subclasses de período em um arquivo | 21 coleções; a reflexão evita mapeadores repetitivos |
| O leitor recusava evento com recepção anterior à origem | A regra vale só para evento incorporado, com tolerância de 5 min | Um evento retido gravado tornava `eventos.csv` ilegível na reabertura (MR08) |
| 30 testes da camada CSV | 39 testes: 8 de CSV e persistência e 31 de regras de negócio | Cobrir os métodos desta entrega |

### 7.2 Métodos implementados

Todos os cabeçalhos da seção 6 estão implementados. A tabela liga cada caso de uso detalhado ao código e aos testes que o exercitam.

| Caso de uso | Classes e arquivos | Testes |
|---|---|---|
| UC01 | `ServicoColeta` ([Coleta.cs](../src/Services/Coleta.cs)), `DispositivoColeta` ([Cadastro.cs](../src/Models/Cadastro.cs)), `PeriodoMaquina` ([Operacao.cs](../src/Models/Operacao.cs)) | 9 a 18 |
| UC04 | `ServicoParadas` ([Paradas.cs](../src/Services/Paradas.cs)), `Apontamento` ([Operacao.cs](../src/Models/Operacao.cs)) | 19, 20 |
| UC06 | `ServicoParadas.AbrirChamadoSeNecessario`, `ServicoManutencao` ([Manutencao.cs](../src/Services/Manutencao.cs)), `Notificacao` ([ManutencaoEAnalise.cs](../src/Models/ManutencaoEAnalise.cs)) | 21, 30 |
| UC08 | `ServicoOrdens` ([Ordens.cs](../src/Services/Ordens.cs)), `OrdemProducao` | 23, 24 |
| UC09 | `ServicoCorrecoes` ([Correcoes.cs](../src/Services/Correcoes.cs)), `CorrecaoRetroativa` | 31, 32, 33 |
| UC11 | `ServicoConciliacao` ([Conciliacao.cs](../src/Services/Conciliacao.cs)), `Conciliacao` ([Qualidade.cs](../src/Models/Qualidade.cs)) | 25 |
| UC12 | `ServicoIndicadores` e `Intervalos` ([Indicadores.cs](../src/Services/Indicadores.cs)), `ApuracaoIndicador`, `Turno` ([Calendario.cs](../src/Models/Calendario.cs)) | 26, 27, 28 |

### 7.3 Defeitos encontrados na revisão

| Defeito | Correção | Teste |
|---|---|---|
| Um evento retido gravado tornava `eventos.csv` ilegível na reabertura | A regra de recepção posterior à origem passou a valer só para evento incorporado | 8 |
| Abrir uma ordem encerrava a anterior sem marcá-la como enviada ao ERP, ao contrário do encerramento manual | O encerramento automático também marca o envio (MR13) | 23 |

### 7.4 Como verificar

```powershell
dotnet build IntelliLine.sln          # 0 avisos, 0 erros (avisos são tratados como erro)
dotnet run --project testes/Testes    # 39 de 39 testes passam
```

A documentação completa do sistema está em [Documentacao.md](Documentacao.md). A entrega final, com os componentes restantes, está em [TP5_Entrega.md](TP5_Entrega.md).
