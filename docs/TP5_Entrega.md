# TP5: Implementação completa (Razor Pages + API REST)

**Entrega:** IntelliLine, aplicação ASP.NET Core (.NET 8, C#) com interface em **Razor Pages** e back-end em camadas, com **API REST** em `/api` e persistência em **CSV**.
**Resultado:** os 18 casos de uso do TP2 estão implementados, com interface e endpoint. São 39 testes automatizados, todos passando, e o build sai com 0 avisos (`TreatWarningsAsErrors`).
**Documentação completa do sistema:** [Documentacao.md](Documentacao.md).

---

## 1. Como executar

Pré-requisito: .NET SDK 8 ou mais recente. O projeto usa `RollForward=Major` e roda também com o SDK 9, 10 ou 11.

```powershell
dotnet build IntelliLine.sln
dotnet run --project src/Web        # http://localhost:5151
dotnet run --project testes/Testes  # 39 testes
```

* **Primeira execução:** os exemplos de `dados/*.csv` são copiados para `dados/banco/`. Em seguida, a linha do tempo de cada máquina é reconstruída a partir dos eventos e um roteiro de uso roda pelos próprios serviços: apontamentos, chamado atendido, refugo, conciliações e apurações. O roteiro está em `src/Web/Demonstracao.cs`.
* **Voltar ao estado inicial:** apague a pasta `dados/banco/` e rode de novo.
* **Usuário atual:** escolha na barra superior. Não há autenticação nesta etapa. O perfil escolhido é o que os serviços conferem (RN10): Ana (Operadora), Bruno (Líder), Carla (PCP), Diego (Manutenção) e Elisa (Gerência).

---

## 2. Arquitetura

| Projeto | Responsabilidade |
|---|---|
| `Models` | Entidades, enums, regras locais (ex.: `Apontamento.Classificar`, `Turno.DiaDoTurno`) e exceções de domínio |
| `Interfaces` | Contratos: `IRepositorio<T>`, `IContextoDados`, `IRelogio` e os 12 serviços |
| `Repositories` | Camada CSV do TP3 (leitor RFC 4180, mapeadores), repositório CSV append-only, contexto em memória e importador |
| `Services` | Regras de negócio: 12 serviços sobre `ServicoBase` (perfil, validação, versões), um por arquivo (`Coleta.cs`, `Paradas.cs`, `Ordens.cs`...) |
| `Web` | Razor Pages (12 telas), API REST (11 controllers), filtro de erros (403/404/422) e composição |
| `testes/Testes` | Executor próprio de testes (sem pacotes externos) sobre o contexto em memória e o CSV |

Decisões principais:

* **Persistência CSV append-only.** Cada alteração acrescenta uma linha e, ao carregar, vale a última linha de cada Id. Assim, o arquivo guarda o histórico completo (RN03/RN08), e `IRepositorio.Historico(id)` o lê de volta.
* **Versionamento de períodos.** Correções e eventos atrasados não apagam nada: geram `Versao + 1`, e a versão anterior aponta para a nova por `SubstituidoPorId`.
* **Escritas serializadas.** Um middleware com semáforo serializa as requisições que gravam, porque os serviços leem e gravam os mesmos arquivos.
* **Erros de regra.** Na API, o `FiltroDeErros` responde com ProblemDetails: 403 para perfil sem permissão, 404 para recurso inexistente e 422 para regra violada. Nas páginas, o erro aparece como mensagem.

---

## 3. Casos de uso: o que foi implementado e onde

| UC | Descrição | Serviço | Tela | API |
|---|---|---|---|---|
| UC01 | Coletar eventos (idempotência, retido, rollover/reinício, linha do tempo) | `ServicoColeta` | Coleta (com simulador de dispositivo) | `POST /api/coleta/{disp}/eventos`, `GET /api/coleta/sem-coleta` |
| UC02 | Acompanhar a produção em tempo real (estado, ordem, ritmo, atenção) | `ServicoMonitoramento` | Painel (atualiza a cada 30 s) | `GET /api/monitoramento`, `/linhas/{id}`, `/maquinas/{id}` |
| UC03 | Detectar paradas e microparadas (RN01, RN02) | `ServicoColeta` | Coleta → linha do tempo | - |
| UC04 | Apontar causa de parada (microparadas em bloco) | `ServicoParadas` | Paradas | `POST /api/paradas/{id}/classificacao` |
| UC05 | Reclassificar parada (líder; versões preservadas) | `ServicoParadas` | Paradas → histórico | `PUT /api/paradas/{id}/classificacao`, `GET …/apontamentos` |
| UC06 | Notificar parada prolongada / chamado automático | `ServicoParadas`, `ServicoManutencao` | Paradas, Manutenção (notificações) | `POST /api/paradas/notificacoes-prolongadas`, `POST /api/notificacoes/{id}/entrega` |
| UC07 | Registrar atendimento de manutenção | `ServicoManutencao` | Manutenção | `POST /api/chamados`, `…/{id}/intervencoes`, `…/{id}/encerramento` |
| UC08 | Abrir e encerrar ordem (consolidado ao ERP) | `ServicoOrdens` | Ordens | `POST /api/ordens/{id}/abertura`, `…/encerramento`, `GET …/consolidado` |
| UC09 | Corrigir atribuição retroativa (RN09: liberação do PCP) | `ServicoCorrecoes` | Correções | `/api/correcoes/periodos/{id}/ordem`, `…/turno`, `/lancamentos`, `/{id}/liberacao` |
| UC10 | Registrar refugo e retrabalho | `ServicoQualidade` | Ordens → detalhe | `POST /api/ordens/{id}/registros-qualidade` |
| UC11 | Conciliar contagens | `ServicoConciliacao` | Conciliação | `POST /api/conciliacoes`, `…/{id}/tratamento` |
| UC12 | Apurar indicadores (D, P, Q, OEE; versões) | `ServicoIndicadores` | Indicadores | `POST /api/indicadores/apuracoes`, `…/recalculo`, `GET …/historico` |
| UC13 | Analisar perdas por causa (Pareto) | `ServicoAnalise` | Análise | `GET /api/analise/causas`, `/divergencias` |
| UC14 | Comparar desempenho (máquina/linha/turno/produto) | `ServicoAnalise` | Análise | `GET /api/analise/comparativo` |
| UC15 | Manter calendário (turnos, paradas programadas) | `ServicoCadastros` | Cadastros | `GET/POST /api/cadastros/turnos`, `/paradas-programadas` |
| UC16 | Manter cadastros (linhas, máquinas, produtos, causas, usuários…) | `ServicoCadastros` | Cadastros (formulário genérico) | `GET/POST /api/cadastros/{tipo}?usuarioId=` |
| UC17 | Emitir relatórios exportáveis (CSV) | `ServicoRelatorios` | Relatórios | `GET /api/relatorios/{tipo}?inicio=&fim=` |
| UC18 | Consultar histórico do equipamento (falhas, intervalo entre falhas) | `ServicoRelatorios` | Manutenção → histórico | `GET /api/maquinas/{id}/historico` |

**Regras de negócio no código:**
* **RN01** linha do tempo contínua: `DerivarPeriodos`.
* **RN02** microparadas: `MarcarMicroparadas` e a classificação em bloco.
* **RN03/RN05** versões: `AplicarVersionamento`, `NovaVersao` e `SubstituirPor`.
* **RN04** tolerância da conciliação: `Conciliacao.Comparar`.
* **RN06** idempotência: `ReceberLote`.
* **RN07** turno que cruza a meia-noite: `Turno.DiaDoTurno`.
* **RN08** apuração versionada: `Apurar` e `ReapurarAfetadas`.
* **RN09** liberação do PCP: `ServicoCorrecoes.Processar` e `LiberarPeriodoEncerrado`.
* **RN10** perfis: `ExigirPerfil`. Nenhuma análise é agrupada por operador.

---

## 4. Roteiro de demonstração (aprox. 10 min)

1. **Painel** (Elisa, Gerência). O TOR-01 está com a ordem OP-2026-0103 e ritmo de ~120 pç/h. Os cartões em destaque mostram o motivo do alerta, por exemplo dispositivo em silêncio.
2. **Coleta.** Envie um lote no simulador (TOR-01 → *Produzindo*, 50 peças) e volte ao Painel: o estado muda na hora. Repetir uma sequência pela API retorna `duplicados: 1` (RN06).
3. **Paradas** (Ana, Operadora). Aponte as paradas de 04/12 que estão pendentes. Escolha a causa *C01 Quebra de ferramenta* e confira, em **Manutenção**, o chamado aberto automaticamente com a notificação.
4. **Paradas** (Bruno, Líder). Reclassifique uma parada e abra o *histórico*: a versão anterior continua lá. Faça o mesmo com a Ana e veja o erro de perfil (RN10).
5. **Manutenção** (Diego). Registre o atendimento e encerre o chamado. No histórico do equipamento (UC18) aparece o intervalo entre falhas.
6. **Correções** (Bruno). Corrija a ordem de um período de **23/11**: como o período está encerrado, a correção fica pendente. Troque para Carla (PCP) e libere: o período ganha a versão 2 e os indicadores são reapurados.
7. **Conciliação.** A OP-2026-0101 está divergente (1570 × 1512). Trate a divergência e reapure o TOR-01 em **Indicadores**: a ressalva some e uma nova versão é gravada (RN08).
8. **Análise**: Pareto de causas e comparativo por turno ou produto. **Relatórios**: exporte as paradas em CSV e abra no Excel.
9. **Cadastros** (Carla): inclua um tempo de ciclo; a vigência do anterior é encerrada. **Importar CSV**: valide `dados/importacao/maquinas-com-erros.csv` e veja as linhas rejeitadas, cada uma com o motivo.

---

## 5. Dados e arquivos CSV

* Formato:
  * separador `;`;
  * UTF-8 com BOM;
  * aspas no padrão RFC 4180;
  * datas `yyyy-MM-dd HH:mm:ss`;
  * decimais com vírgula;
  * booleanos `1`/`0`;
  * horas no formato `hh:mm:ss`.
* Os cabeçalhos vêm das propriedades, em camelCase e com `id` primeiro. `periodos.csv` tem a coluna `tipo` (Producao/Parada/Preparacao) e as colunas próprias de cada subtipo.
* Exemplos em `dados/`:
  * 2 linhas, 7 máquinas (uma desativada), 3 dispositivos, 3 produtos e 6 tempos de ciclo;
  * 10 causas, uma delas com `;` dentro do texto entre aspas;
  * 5 usuários, 5 turnos (um cruza a meia-noite), 2 paradas programadas e 7 ordens;
  * 67 eventos, incluindo rollover do contador em 65535, um reinício e um evento retido.
* Os dias usados são 23/11/2026 (período **encerrado**, para demonstrar a RN09) e 04/12/2026 (período aberto).
* `dados/importacao/` traz arquivos com erros propositais para a validação do TP3.

---

## 6. Testes (39, todos passando)

| Faixa | Cobertura |
|---|---|
| 1–6 | Camada CSV: aspas, quebra de linha em campo, rejeição com motivo, cabeçalho inválido, BOM e ida e volta, enum numérico |
| 7–8 | Persistência: versões append-only, reabertura de períodos polimórficos e de evento retido |
| 9–18 | UC01/UC03: idempotência, retido, dispositivo desconhecido, lote inválido, RN01, contagem, rollover, reinício, microparadas, evento atrasado gerando versão |
| 19–22 | UC04–UC06: perfis, observação obrigatória, causa inativa, chamado automático, reclassificação com histórico |
| 23–25 | UC08, UC11: abertura encerra a anterior (e envia ao ERP), consolidação, conciliação dentro e fora da tolerância |
| 26–28 | UC12: D = 93,75 %, P = 88,89 %, Q = 97,5 %, OEE = 81,25 %; nova versão na reapuração; turno que cruza a meia-noite |
| 29–39 | TP5: painel e alertas, chamado e intervenção, correções (aplicada, pendente/liberada, lançamento manual), refugo, Pareto, comparativo, cadastros, relatório CSV, histórico do equipamento |

---

## 7. Limitações conhecidas

* **Sem autenticação.** O usuário é escolhido na tela, e a API recebe o `usuarioId` no corpo da requisição. O perfil é conferido em todos os serviços, mas a identidade não é comprovada.
* **Integrações simuladas:**
  * ERP: a importação é feita por CSV, e o envio ao ERP é apenas a marcação `EnviadaAoErp`.
  * Serviço de notificação: o retorno de entrega ou falha é registrado pela tela.
* **Contagem da ordem.** A contagem automática soma a produção de todas as máquinas da linha atribuídas à ordem. Em linhas com máquinas em série, o ideal é contar apenas a última; o ajuste fica para uma próxima etapa.
* **Persistência CSV.** É adequada ao volume do protótipo. Como os serviços dependem só de `IContextoDados`, a troca por EF Core afeta apenas o projeto Repositories.
