# Entrega final — comportamento dinâmico: estados e cenários

As partes anteriores descrevem o sistema caso de uso a caso de uso. Cada diagrama de sequência acompanha um pedido do começo ao fim, mas um mesmo objeto atravessa vários casos de uso. Uma ordem de produção é importada no UC08 A5, aberta e encerrada no UC08, corrigida no UC09 e apurada no UC12. Esta parte acompanha os objetos ao longo da vida. Mostra por quais estados passam, que mensagem os leva de um estado a outro e o que impede a transição errada. Usa duas ferramentas: as máquinas de estado, uma por classe com ciclo de vida, e cenários executados contra os serviços reais, com os valores de cada objeto em memória a cada passo.

## Método

As máquinas de estado foram montadas a partir do código e conferidas contra ele em quatro passos:

1. **Estados.** Vêm das enumerações (`SituacaoOrdem`, `SituacaoChamado`, `SituacaoNotificacao`, `SituacaoConciliacao`, `SituacaoEvento`, `EstadoMaquina`). Onde não há enumeração, vêm dos atributos que definem a situação do objeto: `Vigente` e `SubstituidoPorId` no período, `Vigente` no apontamento, `Aplicada` e `LiberadaPorPcp` na correção.
2. **Transições.** Cada transição é um método público da entidade ou do serviço, com o nome que tem no código. A guarda entre colchetes é a condição verificada no início do método (`Regra.Exigir` na entidade, `Validar` ou `ExigirPerfil` no serviço). A ação depois da barra é o que o método altera.
3. **Guarda que falha.** Cada guarda tem uma seta vermelha tracejada que volta ao mesmo estado. Ela representa a tentativa recusada. O objeto precisa continuar exatamente como estava, e a operação termina com `RegraDeNegocioException` (422) ou, quando a guarda é o perfil, com `PermissaoNegadaException` (403).
4. **Conferência.** Para cada guarda, foram feitas duas perguntas. No código: a verificação vem antes de qualquer alteração, deste objeto ou de outro? Nos testes: há um teste que tenta a transição proibida e confere que nada mudou?

A primeira pergunta do passo 4 encontrou três métodos que alteravam um objeto antes de conferir a guarda ou que não protegiam um estado final. A segunda mostrou que os testes existentes conferiam a exceção, mas não o estado dos objetos depois dela. Os três defeitos e suas correções estão na seção 6.4.

| Elemento | Significado |
|---|---|
| Círculo cheio e círculo com borda | Criação do objeto e fim do ciclo de vida |
| `evento [guarda] / ação` | O método chamado, a condição que precisa ser verdadeira e o efeito da transição |
| Losango | Escolha feita por uma guarda, sem evento novo, como na conciliação e na correção |
| Estado composto | Estado com subestados: `Vigente` do período (Aberto ou Fechado) e `ParadaNaoPlanejada` da máquina (EmAndamento ou Prolongada) |
| `after(t)` | Evento de tempo: a transição acontece quando o tempo passa do limite |
| Seta vermelha tracejada | Tentativa com guarda falsa: o estado não muda e a operação é recusada |

Tabela: Notação das máquinas de estado

## Máquinas de estado

São nove máquinas. Sete descrevem entidades com ciclo de vida próprio: ordem, chamado, notificação, conciliação, correção, apontamento e período. As outras duas descrevem estados observados. A primeira mostra o destino de cada evento recebido. A segunda mostra a máquina e o dispositivo de coleta, cujos estados o sistema registra mas não comanda (RN04). Em cada tabela, a coluna "Verificada em" indica o arquivo e a linha da guarda. A coluna "Testes" indica os testes e os cenários que exercitam a transição.

### OrdemProducao

A ordem nasce Liberada pela importação do ERP e termina Encerrada ou Cancelada. A regra que mais pesa é a do UC08: só uma ordem por linha fica em execução, e abrir uma nova encerra a anterior. Por isso a guarda da abertura precisa ser conferida antes de tocar na ordem anterior. Até esta entrega isso não acontecia (defeito 1).

@figura est_ordem.png | Máquina de estados de OrdemProducao | 16

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação → Liberada (`ImportarDoErp`) | Linha e produto existem; número ainda não cadastrado | Ordens.cs:24–25 | 422; número repetido é ignorado (MR06) | — |
| Liberada → EmExecucao (`Abrir`) | Perfil Operador, Líder ou PCP | Ordens.cs:42 | 403 | 23; C2 |
| Liberada → EmExecucao (`Abrir`) | Linha ativa; `Situacao == Liberada` | Ordens.cs:45 e 47, antes de encerrar a anterior; de novo em `OrdemProducao.Iniciar` (Operacao.cs:149) | 422; nenhuma ordem muda | 40; C2 |
| EmExecucao → Encerrada (automática) | A ordem nova passou pelas guardas acima | Ordens.cs:50–55 | — | 23; C2 |
| EmExecucao → Encerrada (`Encerrar`) | `Situacao == EmExecucao`; instante ≥ Abertura | Operacao.cs:156–157 | 422 | 24 |
| Liberada ou EmExecucao → Cancelada (`Cancelar`) | Perfil Líder ou PCP; `Situacao != Encerrada` | Ordens.cs:75; Operacao.cs:164 | 403; 422 | C2 |

Tabela: Guardas de OrdemProducao

### ChamadoManutencao

O chamado é aberto pelo líder (UC06) ou automaticamente pela classificação de uma falha (UC06 A2). A primeira intervenção o leva a EmAtendimento, e o encerramento exige ao menos uma intervenção. O ponto delicado é a primeira intervenção. Ela muda a situação do chamado e cria outro objeto, e a mudança de situação acontecia antes de a intervenção ser validada (defeito 2).

@figura est_chamado.png | Máquina de estados de ChamadoManutencao | 14

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação → Aberto (`AbrirChamado`) | Perfil Líder; sintoma preenchido; criticidade de 1 a 5; parada da mesma máquina | Manutencao.cs:15–19 | 403; 422 | 30 |
| criação → Aberto (`AbrirChamadoSeNecessario`) | Causa de falha que abre chamado; nenhum chamado aberto para a máquina | `ServicoParadas.AbrirChamadoSeNecessario` | Devolve o chamado existente (A1) | 21; C5 |
| Aberto → EmAtendimento (`RegistrarAtendimento`) | Perfil Manutenção; chamado em aberto; diagnóstico e ação preenchidos; fim ≥ início | Manutencao.cs:42; `Intervencao.Registrar` (ManutencaoEAnalise.cs:51–54), antes de `IniciarAtendimento` | 403; 422, e o chamado continua Aberto | 30, 41; C5 |
| Aberto → EmAtendimento (`IniciarAtendimento`) | `Situacao == Aberto`; instante ≥ Abertura | ManutencaoEAnalise.cs:23–24 | 422 | 30, 41 |
| EmAtendimento → Encerrado (`Encerrar`) | Perfil Manutenção ou Líder; há intervenção; chamado em aberto; instante ≥ Abertura | Manutencao.cs:57–59; ManutencaoEAnalise.cs:30–31 | 403; 422 | 30; C5 |

Tabela: Guardas de ChamadoManutencao

### Notificacao

A notificação é criada pelo UC03 ou pelo UC06 e fica Pendente até o Serviço de Notificação devolver o resultado. A falha permite nova tentativa, e Entregue é o estado final. No código, Entregue não era tratado como final: um retorno de falha que chegasse depois da entrega confirmada devolvia a notificação para Falha (defeito 3).

@figura est_notificacao.png | Máquina de estados de Notificacao | 12

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação → Pendente | Parada prolongada (UC03) ou chamado aberto (UC06) | `ServicoParadas`, `ServicoManutencao` | — | 21, 42; C5 |
| Pendente ou Falha → Entregue (`MarcarEntregue`) | `Situacao != Entregue` | ManutencaoEAnalise.cs:117 | 422; continua Entregue | 42; C5 |
| Pendente ou Falha → Falha (`RegistrarFalha`) | `Situacao != Entregue` | ManutencaoEAnalise.cs:127 | 422; continua Entregue e `Tentativas` não muda | 42; C5 |

Tabela: Guardas de Notificacao

### Conciliacao

A conciliação nasce já decidida: a escolha entre Conciliada e Divergente é feita na criação, pela tolerância. Só a divergente pode ser tratada, e o tratamento é final. Enquanto a divergência não é tratada, toda apuração da ordem recebe ressalva (UC12 E2).

@figura est_conciliacao.png | Máquina de estados de Conciliacao | 15

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação (`Conciliar`) | Fim do intervalo após o início; quantidades ≥ 0; tolerância ≥ 0 | Conciliacao.cs:16–17; Qualidade.cs:59 | 422 | 25; C3 |
| escolha → Conciliada ou Divergente (`Comparar`) | \|diferença relativa\| × 100 ≤ tolerância, ou as duas contagens zeradas | `Conciliacao.Comparar` (Qualidade.cs:57) | — | 25; C3 |
| Divergente → Tratada (`Tratar`) | Perfil Líder ou PCP; `Situacao == Divergente`; causa preenchida | Conciliacao.cs:34; Qualidade.cs:74–75 | 403; 422 | 25; C3 |

Tabela: Guardas de Conciliacao

### CorrecaoRetroativa

A correção não tem enumeração de situação. Seus estados derivam de dois atributos, `LiberadaPorPcp` e `Aplicada`. A escolha na criação segue a RN09. Período encerrado há mais de 7 dias, quando quem pede não é o PCP, deixa a correção Pendente. Pedido do PCP é liberado na hora, e período ainda aberto ao ajuste aplica direto. Liberada é um estado de passagem: no mesmo método a correção é aplicada.

@figura est_correcao.png | Máquina de estados de CorrecaoRetroativa | 16

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação (`CorrigirOrdemDoPeriodo` → `Registrar`) | Perfil Líder ou PCP; ordem da mesma linha, não cancelada e diferente da atual; justificativa preenchida | Correcoes.cs:24, 30–33; Operacao.cs:235 | 403; 422 | 31; C4 |
| escolha → Pendente | Período encerrado e quem pede não é PCP | `Processar` e `EmFechamentoEncerrado` (Correcoes.cs:86–89) | — | 32; C4 |
| escolha → Aplicada | Período não encerrado | `Processar` → `Aplicar` | — | 31 |
| Pendente → Liberada → Aplicada (`LiberarPeriodoEncerrado`) | Perfil PCP; `!Aplicada` | Correcoes.cs:75; Operacao.cs:246 | 403; 422 | 32; C4 |

Tabela: Guardas de CorrecaoRetroativa

### Apontamento

Toda parada não planejada tem exatamente um apontamento vigente depois de classificada. A reclassificação não altera o apontamento: cria outro com a versão seguinte e tira a vigência do anterior (RN03). O apontamento NaoVigente não é apagado e não pode ser reclassificado.

@figura est_apontamento.png | Máquina de estados de Apontamento | 12

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| criação → Vigente (`Classificar`) | Perfil Operador ou Líder; parada não planejada e dentro do turno; nenhum apontamento vigente; causa ativa; observação, se a causa a exige | Paradas.cs:39, 41, 43; Operacao.cs:189–190 | 403; 422 | 19, 20; C5 |
| Vigente → NaoVigente (`Reclassificar`) | Perfil Líder; parada já classificada; apontamento vigente; nova causa válida | Paradas.cs:63, 66; Operacao.cs:208 | 403; 422 | 22; C5 |

Tabela: Guardas de Apontamento

### PeriodoMaquina

O período tem dois níveis. Enquanto é a versão vigente, está aberto (a máquina continua no estado) ou fechado. Um período aberto pode ser atualizado no lugar quando chega um evento atrasado. Um período fechado que muda, seja por evento atrasado (UC01 A1) ou por correção (UC09), não é alterado: ganha uma versão nova e passa a Substituído (RN03, RN05). O período lançado manualmente (UC09 A3) já nasce fechado.

@figura est_periodo.png | Máquina de estados de PeriodoMaquina | 13

| Transição | Guarda | Verificada em | Se a guarda falha | Testes |
|---|---|---|---|---|
| Aberto → Fechado (`Encerrar`) | `EstaAberto`; fim ≥ Inicio | Operacao.cs:39–40 | 422 | 13 |
| Aberto → Aberto (atualização no lugar) | Período aberto cujo conteúdo mudou | `AplicarVersionamento` (Coleta.cs:171) | — | 18 |
| Vigente → Substituído (`SubstituirPor`) | `Vigente`; nova versão já gravada (`Id != 0`) | Operacao.cs:65–66 | 422 | 18, 31; C4 |
| criação → Fechado (`LancarManual`) | Perfil Líder ou PCP; fim > início; intervalo não futuro; sem sobreposição; justificativa | Correcoes.cs:51–57 | 403; 422 | 33 |

Tabela: Guardas de PeriodoMaquina

### EventoColeta

O evento não muda de estado depois de gravado, exceto pelo vínculo ao período. A máquina mostra o destino de cada evento na ingestão. O lote inteiro é recusado se o dispositivo não existe ou se um evento é inconsistente. Dentro de um lote válido, cada evento é descartado, retido ou incorporado.

@figura est_evento.png | Destino do EventoColeta na ingestão | 16

| Destino | Condição | Verificada em | Resultado | Testes |
|---|---|---|---|---|
| Lote recusado (E1) | Dispositivo desconhecido | Coleta.cs:18 | 404; nada é gravado | 11 |
| Lote recusado (E4) | Algum evento inconsistente (`ValidarEvento`) | Coleta.cs:51–55 | 422; nada é gravado | 12; C1 |
| Descartado | Sequência já recebida (RN06) | `ReceberLote` | Contado em `duplicados`; não é gravado | 9; C1 |
| Retido | Origem mais de 5 min no futuro (E3) | `ReceberLote` | Gravado como Retido, fora da linha do tempo | 10; C1 |
| Incorporado e depois Vinculado | Nos demais casos | `ReceberLote`; `VincularEventos` | Entra na linha do tempo e é ligado ao período que o contém | 14; C1 |

Tabela: Destinos do EventoColeta na ingestão

### Máquina e dispositivo de coleta

Os estados da máquina vêm do Dispositivo de Coleta. O sistema os registra, deriva os períodos e não comanda nada (RN04), por isso não há guarda que recuse uma mudança de estado. O que o sistema acrescenta são os subestados que dependem do tempo. Uma parada não planejada passa a Prolongada quando dura mais que o limite da linha (`Linha.EhParadaProlongada`, Cadastro.cs:19), o que gera a notificação do UC03 e o destaque do UC02 (teste 29). Ao terminar, ela é marcada como microparada se durou menos que o limite da linha (`Linha.EhMicroparada`, Cadastro.cs:16; teste 17). O dispositivo passa a EmSilencio quando o último evento é mais antigo que a tolerância (`DispositivoColeta.EmSilencio`, Cadastro.cs:48–49), e o painel mostra "sem coleta" (UC01 E2).

@figura est_maquina.png | Estados observados da máquina e do dispositivo de coleta

## Cenários executados

Um cenário é uma instância de caso de uso: um caminho concreto pelos fluxos, com objetos concretos. Os cinco cenários abaixo foram executados contra os serviços reais, com o contexto em memória e o relógio fixo em 04/12/2026 15:00. O executor está em `docs/entrega/cenarios` e imprime o estado dos objetos depois de cada passo:

```powershell
dotnet run --project docs/entrega/cenarios
```

Os diagramas de objetos foram montados a partir dessa saída. Cada quadro é um passo, e os valores que mudaram naquele passo aparecem em vermelho. As recusas aparecem como notas: são as setas vermelhas das máquinas de estado acontecendo de fato.

| Cenário | Casos de uso | Objetos acompanhados | O que mostra |
|---|---|---|---|
| C1 | UC01 | DispositivoColeta, EventoColeta, PeriodoProducao | Rollover do contador, evento retido, duplicado e lote recusado |
| C2 | UC08 | OrdemProducao | Encerramento automático da ordem anterior e as guardas da abertura e do cancelamento |
| C3 | UC11 | ContagemConferida, Conciliacao | Conciliada, Divergente e Tratada; recusas por perfil e por situação |
| C4 | UC09, UC12 | PeriodoMaquina, CorrecaoRetroativa, ApuracaoIndicador | Correção pendente, liberação pelo PCP, nova versão do período e reapuração |
| C5 | UC04, UC06, UC07, UC05 | Apontamento, ChamadoManutencao, Notificacao, Intervencao | Chamado automático, falha e reenvio da notificação, atendimento e reclassificação |

Tabela: Cenários executados

### C1: lote com rollover, evento repetido e marca de tempo futura

1. Às 15:00 chega o primeiro lote: mudança para Produzindo às 06:00 e leitura de contador 65500 às 06:01. Os dois eventos são incorporados. Nasce o período `p1`, aberto, versão 1, com contador inicial e final 65500 e quantidade 0.
2. O segundo lote traz a leitura 20 às 07:00 e uma mudança de estado marcada para 15:30, meia hora no futuro. A leitura anterior está nos 10% finais da escala e a nova nos 10% iniciais, então é rollover (MR07): 65535 − 65500 + 20 + 1 = 56 peças. O evento das 15:30 fica Retido (E3) e não entra na linha do tempo. O reenvio da leitura das 07:00 com a mesma sequência é contado como duplicado (RN06) e não muda nenhum objeto.
3. Um lote com mudança de estado sem o estado informado é recusado inteiro (E4): continuam gravados 4 eventos.

@figura obj_c1.png | Cenário C1: dispositivo, eventos e período depois de cada lote

### C2: abrir uma ordem encerra a que estava em execução

1. Às 15:00 a operadora abre OP-1: Liberada → EmExecucao, com abertura às 15:00.
2. Às 17:00 ela abre OP-2, da mesma linha. OP-1 é encerrada às 17:00 e marcada como enviada ao ERP (MR13), e OP-2 passa a EmExecucao.
3. O técnico de manutenção tenta abrir OP-1 e recebe 403. A operadora tenta reabrir OP-1, já encerrada, e recebe 422. OP-2 continua em execução: é o comportamento que o defeito 1 quebrava e que o teste 40 protege.
4. O líder tenta cancelar OP-1 (encerrada, 422) e cancela OP-2 (EmExecucao → Cancelada).

@figura obj_c2.png | Cenário C2: as duas ordens a cada passo | 15

### C3: conciliação dentro e fora da tolerância

Os períodos de produção da OP-1 somam 800 peças entre 06:00 e 14:00.

1. A Qualidade confere 790 aprovadas e 5 refugadas, total 795. A diferença é −5, ou −0,62%, dentro da tolerância de 2%: Conciliada.
2. Uma nova conferência traz 680 aprovadas e 20 refugadas, total 700. A diferença é −100, ou −12,5%: Divergente.
3. A operadora tenta tratar a divergência e recebe 403. O líder trata com a causa "sensor de contagem sujo": Tratada. Tratar de novo a mesma conciliação, ou tratar a conciliada, é recusado com 422.

@figura obj_c3.png | Cenário C3: contagens conferidas e conciliações

### C4: correção em período encerrado espera o PCP

1. Em 04/12, às 15:00, o turno das 06:00 às 14:00 está coletado e apurado. A OP-1 só foi aberta às 10:30, então o período das 06:00 às 10:00 ficou sem ordem. A apuração `ap1` sai sem desempenho e sem OEE (UC12 A3) e é provisória, porque há 30 minutos de parada sem apontamento (UC12 A1).
2. Em 14/12, às 15:00, o líder atribui a OP-1 ao período das 06:00. O período terminou há mais de 7 dias, então a correção fica pendente (RN09) e o período não muda.
3. O líder tenta liberar a própria correção e recebe 403.
4. Às 15:20 o PCP libera. O período `p1` deixa de ser vigente e aponta para `p5`, versão 2, que tem a OP-1. A correção fica aplicada, com `PeriodoResultanteId` = 5. A apuração é refeita como `ap2`, versão 2, com desempenho 88,89% e OEE 83,33%. `ap1` continua gravada (RN08).
5. O PCP tenta liberar de novo e recebe 422: a correção já foi aplicada.

@figura obj_c4.png | Cenário C4: período, correção e apurações antes e depois da liberação

### C5: falha classificada abre chamado; notificação falha e é reenviada

1. Às 15:00 a operadora classifica a parada das 10:00 com a causa C01, Quebra de ferramenta. Nasce o apontamento `a1`, versão 1. Como a causa é de falha e abre chamado, nasce também o chamado CH-00001, Aberto, com criticidade 3 e abertura automática, e a notificação `n1` para a manutenção, Pendente (UC06 A2).
2. O Serviço de Notificação devolve falha: `n1` vai para Falha, com 1 tentativa.
3. Às 15:05 a nova tentativa é entregue: Entregue, com 2 tentativas. Um retorno de falha que chegasse agora seria recusado, e a notificação continuaria Entregue (defeito 3, teste 42).
4. Às 15:10 o líder tenta encerrar o chamado sem intervenção e recebe 422.
5. Às 15:35 o técnico registra a intervenção ("pastilha quebrada", "troca da pastilha"), e o chamado passa a EmAtendimento.
6. Às 15:40 o técnico encerra o chamado, com tempo de atendimento de 40 minutos. Uma nova intervenção no chamado encerrado é recusada.
7. O líder reclassifica a parada para C03, Falta de material (UC05). `a1` deixa de ser vigente e nasce `a2`, versão 2, com a observação "faltou barra, não foi quebra". A nova causa não é de falha, então nenhum chamado novo é aberto.

@figura obj_c5.png | Cenário C5: apontamentos, chamado, notificação e intervenção

## Defeitos encontrados e corrigidos

Os três defeitos têm a mesma natureza. Uma guarda falhava, a operação era recusada com a exceção certa e a tela mostrava a mensagem certa. Mesmo assim, um objeto ficava em um estado que a máquina de estados não permite. Os testes existentes não pegavam isso porque conferiam a exceção, não o estado dos objetos depois dela. Os testes 40 a 42 fazem as duas coisas.

| # | Método | Sintoma | Correção | Teste |
|---|---|---|---|---|
| 1 | `ServicoOrdens.Abrir` | Reabrir uma ordem encerrada era recusado, mas a ordem que estava em execução na linha já tinha sido encerrada. A linha ficava sem ordem, e a produção seguinte ficava sem ordem atribuída | A guarda `Situacao == Liberada` foi para antes do encerramento da ordem anterior | 40 |
| 2 | `ServicoManutencao.RegistrarAtendimento` | Uma intervenção sem diagnóstico era recusada, mas o chamado já tinha passado de Aberto para EmAtendimento | A intervenção é validada e criada antes de o chamado mudar de situação | 41 |
| 3 | `Notificacao.MarcarEntregue` e `RegistrarFalha` | Um retorno de falha que chegasse depois da entrega confirmada devolvia a notificação de Entregue para Falha e somava uma tentativa | Entregue passou a ser estado final, com guarda nos dois métodos | 42 |

Tabela: Defeitos encontrados pelas máquinas de estado

As correções são pequenas, e é isso que as torna instrutivas: a ordem das linhas é o que define se a guarda protege o objeto.

```csharp
// Defeito 1 — ServicoOrdens.Abrir (Ordens.cs): a guarda vem antes de encerrar a anterior
Validar(linha.Ativa, $"A linha {linha.Codigo} está desativada.");
Validar(ordem.Situacao == SituacaoOrdem.Liberada, $"A ordem {ordem.Numero} não está liberada ...");   // novo
var anterior = OrdemEmExecucao(ordem.LinhaId);
if (anterior is not null && anterior.Id != ordem.Id) { anterior.Encerrar(agora); ... }
ordem.Iniciar(agora);

// Defeito 2 — ServicoManutencao.RegistrarAtendimento (Manutencao.cs): validar e só então mudar
var i = Intervencao.Registrar(c, usuarioId, diagnostico, acao, pecas, inicio, agora);   // guardas
if (c.Situacao == SituacaoChamado.Aberto) c.IniciarAtendimento(agora);                   // antes vinha primeiro

// Defeito 3 — Notificacao (ManutencaoEAnalise.cs): Entregue é estado final
public void RegistrarFalha()
{
    Regra.Exigir(Situacao != SituacaoNotificacao.Entregue, "A notificação já foi entregue.");   // novo
    Tentativas++;
    Situacao = SituacaoNotificacao.Falha;
}
```

As outras seis máquinas passaram pela mesma conferência sem defeito. Nelas, toda verificação vem antes da primeira alteração, ou a alteração é feita em um objeto novo que só é gravado depois das guardas. É o caso do apontamento, da correção e da conciliação, criados por métodos de fábrica (seção 4.6).

## Estado final

| Item | Situação |
|---|---|
| Build | `dotnet build IntelliLine.sln`: 0 avisos e 0 erros, com avisos tratados como erro |
| Testes | `dotnet run --project testes/Testes`: 42 de 42 aprovados |
| Cenários | `dotnet run --project docs/entrega/cenarios`: reproduz os valores dos diagramas de objetos |
| Casos de uso | 18 de 18 implementados, com tela e API |
| Requisitos | 23 de 23 ligados a código; 22 também a testes (o RF04 é a exceção, seção 5.8) |
| Diagramas | Casos de uso (6), classes (5), sequência (11), comunicação (7), estados (9) e objetos (5), com as fontes PlantUML em `docs/entrega/diagramas` |
| Defeitos | 3 encontrados nesta entrega, corrigidos e cobertos pelos testes 40 a 42 |

Tabela: Estado final da entrega
