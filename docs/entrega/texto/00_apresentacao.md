@sumario

# Apresentação {-}

**IntelliLine: Sistema de Monitoramento de Linhas de Produção e Indicadores de Eficiência.** Projeto de Bloco: Desenvolvimento Back-End [26E3_5] · Entrega final, consolidado do TP1 ao TP5 · Fase de Construção (RUP), última iteração · C# 12, ASP.NET Core 8 com Razor Pages e API REST, persistência em CSV.

Este documento reúne em um só lugar o que foi produzido nos cinco testes de performance. Cada artefato aparece na sua versão mais recente. Quando um artefato mudou depois da entrega em que nasceu, o texto diz quando e por quê. Os requisitos, os atores e os casos de uso do TP1 e do TP2 seguem com a numeração original. As especificações detalhadas aparecem na versão 2, reescrita no TP4. O dicionário de dados e os diagramas de classes refletem o modelo implementado. A parte 6 traz o que é novo nesta entrega: as máquinas de estado das entidades, os cenários executados com os objetos em memória e três defeitos que essa análise encontrou e que foram corrigidos.

## O fio dos cinco testes de performance {-}

| TP | Pergunta do enunciado | Resposta no projeto | Parte |
|---|---|---|---|
| TP1 | Qual a intenção do sistema e quais os requisitos? | Substituir o apontamento em papel pelo registro automático; 5 perfis, RF01 a RF23 e 4 premissas | 1 |
| TP2 | Quem usa, o que faz e com que regras? | 9 atores, UC01 a UC18, 7 casos detalhados, RN01 a RN10, diagramas de casos de uso e 6 questões em aberto | 2 |
| TP3 | Que classes e dados sustentam os casos de uso? Como ler e gravar CSV? | 24 classes em 6 pacotes, matriz de associação, dicionário de dados e a camada CSV em C# | 3 |
| TP4 | O que muda com o cliente e como os casos de uso viram métodos? | 16 mudanças, 7 casos de uso na versão 2, diagramas de sequência e de comunicação, cabeçalhos de métodos e implementação | 4 |
| TP5 | O sistema inteiro funciona? | 18 casos de uso com tela e API, CSV como banco e rastreabilidade do requisito ao teste | 5 |
| Final | O comportamento descrito se sustenta quando acompanhado objeto a objeto? | 9 máquinas de estado, 5 cenários executados com os objetos em memória, 3 defeitos corrigidos e 42 testes aprovados | 6 |

Tabela: Do enunciado de cada TP à parte deste documento

## Como esta entrega responde ao enunciado {-}

O enunciado da entrega final pede todos os documentos e artefatos criados ou atualizados do TP1 ao TP5. A tabela indica onde cada um está.

| Artefato | Criado em | Atualizado em | Onde está |
|---|---|---|---|
| Intenção, perfis, requisitos funcionais e premissas | TP1 | TP4 (RF17 e RF22, por MR14 e MR16) | 1.1 a 1.4 |
| Atores, grupos de funcionalidade e regras de negócio | TP2 | TP4 (critérios numéricos em RN02, RN03, RN09 e RN10) | 2.2 a 2.4 e 4.2 |
| Catálogo de casos de uso, casos sumários e candidatos | TP2 | TP4 (ajustes dos casos sumários) | 2.5 a 2.7 e 4.3 |
| Especificações detalhadas dos 7 casos de uso | TP2 | TP4 (versão 2) | 4.3 |
| Mapeamento ator × caso de uso e diagramas de casos de uso | TP2 | — | 2.8 e 2.9 |
| Rastreabilidade RF → UC e questões em aberto | TP2 | TP4 (questões respondidas por MR01 a MR06) | 2.10 e 2.11 |
| Triagem de classes, pacotes e matriz de associação | TP3 | TP4 (de 37 para 39 relacionamentos) | 3.2 e 3.3 |
| Diagramas de classes | TP3 | TP4 e entrega final (redesenhados a partir do código) | 3.4 |
| Dicionário de dados e enumerações | TP3 | TP4 (coluna "Mudança") | 3.5 |
| Rastreabilidade UC → classes e camada CSV | TP3 | TP4 (CSV passou a ser o banco) | 3.7 e 3.8 |
| Mudanças de requisitos MR01 a MR16 | TP4 | — | 4.2 |
| Diagramas de sequência | TP4 | Entrega final (11 diagramas em PlantUML, com fragmentos e autochamadas) | 4.4 |
| Diagramas de comunicação | TP4 | Entrega final (7 diagramas, com numeração aninhada) | 4.5 |
| Cabeçalhos de métodos e classes de projeto | TP4 | — | 4.6 a 4.8 |
| Componentes restantes, arquitetura, testes e limitações | TP5 | Entrega final (42 testes) | 5 |
| Máquinas de estado, cenários com objetos e defeitos corrigidos | Entrega final | — | 6 |

Tabela: Onde está cada artefato pedido pelo enunciado

## O que esta entrega acrescenta {-}

* **Diagramas de sequência refeitos sobre o código.** Os 7 casos detalhados ganharam linhas de vida com ativação, mensagens síncronas, retornos tracejados, fragmentos `alt`, `opt`, `loop` e `ref` e as mensagens a si mesmo que viram métodos privados. Os casos UC02, UC03, UC05 e UC07 ganharam diagramas resumidos.
* **Diagramas de comunicação** dos mesmos 7 casos, com numeração aninhada e as marcas de iteração e condição, e um quadro que mostra quando usar cada tipo de diagrama.
* **Do desenho ao código.** Cada mensagem que chega a um objeto vem de fora e virou método público. Cada mensagem a si mesmo virou método privado ou protegido. A tabela da seção 4.6 confere isso no código.
* **Máquinas de estado** de 9 elementos do modelo, com as guardas apontando para a linha do código que as verifica e o que acontece quando a guarda falha.
* **Cenários executados.** Cinco histórias de uso foram rodadas contra os serviços reais. Os diagramas de objetos mostram os valores que cada objeto tinha em memória a cada passo. O executor está em `docs/entrega/cenarios` e reproduz os valores.
* **Três defeitos corrigidos.** Acompanhar os estados mostrou três métodos que mudavam o objeto antes de conferir a guarda ou que não protegiam um estado final. Os três foram corrigidos, e os testes 40 a 42 garantem a correção. O build sai com 0 avisos e os 42 testes passam.

## Como ler e como executar {-}

As figuras foram geradas com PlantUML. As fontes `.puml` estão em `docs/entrega/diagramas`, ao lado das imagens, e o gerador deste documento está em `docs/entrega/gerar_docx.py`. Para executar o sistema:

```powershell
dotnet build IntelliLine.sln                   # 0 avisos, 0 erros
dotnet run --project testes/Testes             # 42 de 42 testes passam
dotnet run --project src/Web                   # http://localhost:5151
dotnet run --project docs/entrega/cenarios     # cenários C1 a C5 da parte 6
```
