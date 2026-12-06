# TP4: Revisão, especificação e projeto detalhado

**Sistema:** IntelliLine, IoT & Production Control (apontamento automático de produção e paradas)
**Disciplina:** Projeto de Bloco: Desenvolvimento Back-End (Infnet)
**Base:** requisitos do TP1 (RF01–RF23, 5 perfis), casos de uso do TP2 (UC01–UC18, RN01–RN10) e modelo/camada CSV do TP3.

---

## 1. Revisão do projeto

O cliente não enviou mudanças de requisitos nesta etapa. A revisão foi de **consistência** entre os casos de uso, as regras e o modelo, e dela saíram os ajustes abaixo.

| # | Ponto revisto | Ajuste feito |
|---|---|---|
| R1 | UC09 dizia "aplicar a correção" sem separar o pedido da aplicação, mas a RN09 exige liberação do PCP em período encerrado. | `CorrecaoRetroativa` ganhou `Aplicada`, `LiberadaPorUsuarioId` e `PeriodoResultanteId`. O pedido fica registrado e só é aplicado depois de liberado. |
| R2 | O UC09 A3 (lançamento manual de intervalo sem coleta) não tinha período de origem. | O lançamento é uma correção com `CampoAlterado = "lancamento"`. `ValorNovo` guarda `maquina;estado;inicio;fim` e o período criado tem `Origem = Manual`. |
| R3 | A RN03/RN05 (versionamento) não dizia quando o período é atualizado no lugar. | Período **aberto** é atualizado no lugar. Período **fechado** que muda gera uma nova versão (`Versao + 1`) e a anterior recebe `SubstituidoPorId`. |
| R4 | O UC01 A2 tratava toda volta do contador como rollover. | O serviço agora distingue os dois casos. **Rollover**: a leitura anterior estava nos 10% finais da escala e a nova nos 10% iniciais. **Reinício**: qualquer outra queda, que marca `HouveDescontinuidade` e não estima produção. |
| R5 | O UC01 E3 (relógio adiantado) não tinha estado próprio. | O enum `SituacaoEvento` ganhou o valor `Retido`. O evento retido é guardado, mas não entra na linha do tempo. O leitor CSV deixou de recusar evento retido com recepção anterior à origem: antes, um evento retido gravado tornava o arquivo ilegível. |
| R6 | O UC12 não dizia o que fazer quando falta tempo de ciclo. | Nesse caso o desempenho fica nulo (`DesempenhoIncompleto`), a eficiência global também, e a apuração recebe uma ressalva. |
| R7 | A qualidade no UC12 conflitava com o UC11. | A contagem conferida prevalece (proporção aprovada/total). Sem conferência, vale a produção menos o refugo registrado (UC10). Uma divergência não tratada vira ressalva. |
| R8 | O UC14 e o UC17 não tinham parâmetros tipados. | Foram criados os enums `CriterioComparacao` (Maquina, Linha, Turno, Produto) e `TipoRelatorio` (Indicadores, Paradas, Producao, Manutencao). |
| R9 | A RN10 (perfis) estava só no texto dos casos de uso. | Cada serviço chama `ExigirPerfil(usuarioId, perfis…)`, que lança `PermissaoNegadaException`. A API responde 403. |
| R10 | O UC02, UC13, UC14 e UC18 devolviam "dados" sem forma definida. | Foram criados records de resultado: `PainelMaquina`, `PerdaPorCausa`, `ItemComparativo`/`Comparativo`, `EntradaHistorico`, `DivergenciaPorCausa`. |

**Casos de uso:** UC01–UC18 foram mantidos. No TP4 foram detalhados e implementados os do núcleo operacional (UC01, UC03–UC06, UC08, UC11, UC12). No TP5 foram implementados os restantes (UC02, UC07, UC09, UC10, UC13–UC18).

---

## 2. Arquitetura (camadas)

```mermaid
flowchart LR
  Web["Web<br/>Razor Pages + API REST"] --> Services
  Web --> Repositories
  Services["Services<br/>regras de negócio"] --> Interfaces
  Repositories["Repositories<br/>CSV / memória"] --> Interfaces
  Interfaces["Interfaces<br/>contratos"] --> Models
  Services --> Models
  Repositories --> Models
  Models["Models<br/>entidades + regras locais"]
```

* Os serviços conhecem apenas `IContextoDados` e `IRepositorio<T>`. A troca de CSV por memória (testes) ou por EF Core não afeta as regras.
* A composição (qual implementação usar) é feita só no `Program.cs` do Web.
* Em `src/Services` há um serviço por arquivo, nomeado pelo assunto: `ServicoColeta` está em `Coleta.cs`, `ServicoParadas` em `Paradas.cs`, e assim por diante. `ServicoBase` está em `Base.cs`, `OpcoesAplicacao` em `Opcoes.cs` e os relógios em `Relogios.cs`.

---

## 3. Diagrama de classes (modelo atualizado)

```mermaid
classDiagram
  direction LR
  class Linha { int Id; string Codigo; string Nome; int LimiteMicroparadaSegundos; int LimiteParadaProlongadaMinutos; bool Ativa; EhMicroparada(TimeSpan) bool; EhParadaProlongada(TimeSpan) bool }
  class Maquina { int Id; int LinhaId; string Codigo; string Nome; int PosicaoNaLinha; bool Ativa }
  class DispositivoColeta { int Id; int MaquinaId; string NumeroSerie; long UltimaSequenciaAceita; DateTime? InstanteUltimoEvento; int ToleranciaSilencioMinutos; RegistrarRecebimento(long, DateTime); EmSilencio(DateTime) bool }
  class Produto { int Id; string Codigo; string Descricao; string UnidadeMedida }
  class TempoCiclo { int Id; int ProdutoId; int MaquinaId; decimal SegundosPorPeca; DateTime VigenciaInicio; DateTime? VigenciaFim; VigenteEm(DateTime) bool }
  class CausaParada { int Id; string Codigo; string Descricao; CategoriaCausa Categoria; bool Planejada; bool ExigeObservacao; bool AbreChamadoAutomatico; bool Ativa }
  class Usuario { int Id; string Matricula; string Nome; PerfilUsuario Perfil; bool Ativo }
  class Turno { int Id; int LinhaId; string Codigo; TimeSpan HoraInicio; TimeSpan HoraFim; string DiasDaSemana; CruzaMeiaNoite bool; DiaDoTurno(DateTime) DateTime?; IntervalosEntre(de, ate) }
  class ParadaProgramada { int Id; int LinhaId; string Descricao; DateTime Inicio; DateTime Fim; string Tipo }
  class EventoColeta { long Id; int DispositivoId; long Sequencia; DateTime InstanteOrigem; DateTime InstanteRecepcao; TipoEvento Tipo; EstadoMaquina? EstadoInformado; long? ContadorAcumulado; SituacaoEvento Situacao; long? PeriodoMaquinaId }
  class PeriodoMaquina { <<abstract>> long Id; int MaquinaId; int? OrdemProducaoId; int? TurnoId; long? SubstituidoPorId; DateTime Inicio; DateTime? Fim; OrigemRegistro Origem; int Versao; Vigente bool; Encerrar(DateTime); NovaVersao() PeriodoMaquina; SubstituirPor(PeriodoMaquina) }
  class PeriodoProducao { int QuantidadeProduzida; long ContadorInicial; long ContadorFinal; bool HouveDescontinuidade }
  class PeriodoParada { bool Planejada; bool Microparada; long? AgrupadorMicroparada; bool Notificada; bool ForaDeTurno; ExigeClassificacao bool }
  class PeriodoPreparacao { int? ProdutoAnteriorId; int? ProdutoSeguinteId; string? DescricaoTroca }
  class OrdemProducao { int Id; string Numero; int ProdutoId; int LinhaId; int QuantidadePrevista; DateTime? Abertura; DateTime? Encerramento; SituacaoOrdem Situacao; bool EnviadaAoErp; Iniciar(DateTime); Encerrar(DateTime); Cancelar() }
  class Apontamento { long Id; long PeriodoParadaId; int CausaParadaId; int UsuarioId; DateTime Instante; string? Observacao; int Versao; bool Vigente; Classificar(...)$ Apontamento; Reclassificar(...) Apontamento }
  class CorrecaoRetroativa { long Id; long PeriodoMaquinaId; int UsuarioId; string Justificativa; string CampoAlterado; string ValorAnterior; string ValorNovo; bool LiberadaPorPcp; bool Aplicada; int? LiberadaPorUsuarioId; long? PeriodoResultanteId; Registrar(...)$; LiberarPorPcp(int) }
  class RegistroQualidade { long Id; int OrdemProducaoId; int UsuarioId; TipoRegistroQualidade Tipo; int Quantidade; string Motivo }
  class ContagemConferida { long Id; int OrdemProducaoId; DateTime PeriodoInicio; DateTime PeriodoFim; int QuantidadeAprovada; int QuantidadeRefugada; int QuantidadeRetrabalhada; Total int }
  class Conciliacao { long Id; long ContagemConferidaId; int QuantidadeAutomatica; int QuantidadeConferida; decimal ToleranciaPercentual; SituacaoConciliacao Situacao; string? CausaDivergencia; Comparar(...)$; Tratar(int, string) }
  class ChamadoManutencao { int Id; int MaquinaId; long? PeriodoParadaId; string Numero; DateTime Abertura; DateTime? Encerramento; string Sintoma; int Criticidade; SituacaoChamado Situacao; bool AberturaAutomatica; TempoAtendimento TimeSpan?; IniciarAtendimento(DateTime); Encerrar(DateTime) }
  class Intervencao { int Id; int ChamadoManutencaoId; int UsuarioId; DateTime Inicio; DateTime? Fim; string Diagnostico; string AcaoRealizada; string? PecasSubstituidas }
  class ApuracaoIndicador { long Id; int MaquinaId; int? TurnoId; int? OrdemProducaoId; TimeSpan TempoProgramado; TimeSpan TempoProduzindo; int QuantidadeProduzida; int QuantidadeAprovada; int QuantidadeEsperada; int VersaoDados; Disponibilidade decimal; Desempenho decimal?; Qualidade decimal; EficienciaGlobal decimal? }
  class Notificacao { long Id; long? PeriodoParadaId; int? ChamadoManutencaoId; string Assunto; string Destinatario; DateTime CriadaEm; int Tentativas; SituacaoNotificacao Situacao; MarcarEntregue(DateTime); RegistrarFalha() }

  Linha "1" o-- "*" Maquina
  Linha "1" -- "*" Turno
  Linha "1" -- "*" ParadaProgramada
  Maquina "1" -- "*" DispositivoColeta
  DispositivoColeta "1" -- "*" EventoColeta
  Maquina "1" -- "*" PeriodoMaquina
  PeriodoMaquina <|-- PeriodoProducao
  PeriodoMaquina <|-- PeriodoParada
  PeriodoMaquina <|-- PeriodoPreparacao
  PeriodoMaquina "0..1" --> "0..1" PeriodoMaquina : SubstituidoPor
  EventoColeta "*" --> "0..1" PeriodoMaquina
  OrdemProducao "1" o-- "*" PeriodoProducao
  Produto "1" -- "*" OrdemProducao
  Produto "1" -- "*" TempoCiclo
  Maquina "1" -- "*" TempoCiclo
  PeriodoParada "1" -- "*" Apontamento : versões
  CausaParada "1" -- "*" Apontamento
  PeriodoMaquina "1" -- "*" CorrecaoRetroativa
  OrdemProducao "1" -- "*" RegistroQualidade
  OrdemProducao "1" -- "*" ContagemConferida
  ContagemConferida "1" -- "1" Conciliacao
  Maquina "1" -- "*" ChamadoManutencao
  ChamadoManutencao "1" -- "*" Intervencao
  Maquina "1" -- "*" ApuracaoIndicador
```

**Enumerações (11 do TP3 + 2 novas):** PerfilUsuario, EstadoMaquina, CategoriaCausa, OrigemRegistro, TipoEvento, SituacaoEvento, SituacaoOrdem, TipoRegistroQualidade, SituacaoConciliacao, SituacaoChamado, SituacaoNotificacao, **CriterioComparacao**, **TipoRelatorio**.

**Exceções de domínio:** `RegraDeNegocioException` (422) → `PermissaoNegadaException` (403) e `RecursoNaoEncontradoException` (404).

---

## 4. Dicionário de dados: alterações desde o TP3

| Entidade | Atributo | Tipo | Descrição | Motivo |
|---|---|---|---|---|
| CorrecaoRetroativa | Aplicada | bool | A correção já gerou a nova versão do período | R1 |
| CorrecaoRetroativa | LiberadaPorUsuarioId | int? | PCP que liberou (RN09) | R1 |
| CorrecaoRetroativa | PeriodoResultanteId | long? | Versão do período criada pela correção | R1/R2 |
| EventoColeta | PeriodoMaquinaId | long? | Período ao qual o evento foi vinculado (rastreabilidade) | R3 |
| EventoColeta | Situacao = Retido | enum | Evento com relógio adiantado, guardado e não incorporado | R5 |
| PeriodoMaquina | Versao, SubstituidoPorId | int, long? | Versionamento (RN03/RN05) | R3 |
| PeriodoProducao | ContadorInicial, ContadorFinal, HouveDescontinuidade | long, long, bool | Leituras do contador e reinício do equipamento | R4 |
| PeriodoParada | AgrupadorMicroparada | long? | Agrupa microparadas próximas (RN02); classificadas em bloco | - |
| ApuracaoIndicador | DesempenhoIncompleto, Ressalva, VersaoDados | bool, string?, int | Falta de tempo de ciclo, avisos e versão (RN08) | R6/R7 |
| Notificacao | Tentativas, EntregueEm | int, DateTime? | Retorno do serviço de notificação (UC06 E1) | - |
| (novos) | CriterioComparacao, TipoRelatorio | enums | Parâmetros de UC14 e UC17 | R8 |

O dicionário completo (todas as colunas) está nos cabeçalhos dos arquivos CSV, gerados a partir das propriedades: veja `docs/TP5_Entrega.md` §5.

---

## 5. Diagramas de sequência (casos detalhados)

### UC01: Coletar eventos do chão de fábrica
```mermaid
sequenceDiagram
  actor D as Dispositivo de coleta
  participant API as ColetaController
  participant S as ServicoColeta
  participant R as IContextoDados (CSV)
  D->>API: POST /api/coleta/{id}/eventos [lote]
  API->>S: ReceberLote(dispositivoId, eventos)
  S->>R: Dispositivos.Obter(id)
  alt dispositivo desconhecido (E1)
    S-->>API: RecursoNaoEncontradoException → 404
  end
  S->>S: ValidarEvento(e) para cada evento (lote inteiro recusado se inválido)
  loop eventos em ordem de origem
    alt sequência já vista (RN06)
      S->>S: duplicados++
    else origem > agora + tolerância (E3)
      S->>R: Eventos.Adicionar(Retido)
    else
      S->>R: Eventos.Adicionar(Incorporado)
      S->>S: dispositivo.RegistrarRecebimento(seq, instante)
    end
  end
  S->>S: ReconstruirLinhaDoTempo(maquinaId)
  Note over S: DerivarPeriodos (RN01) → AcumularContagens (rollover/reinício) →<br/>MarcarMicroparadas (RN02) → AplicarVersionamento (RN03/RN05) → VincularEventos
  S->>R: Periodos.Adicionar / Salvar (nova versão se fechado)
  S-->>API: ResultadoLote(incorporados, duplicados, retidos, últimaSequência)
  API-->>D: 200 OK
```

### UC04: Apontar causa de parada (com abertura automática de chamado, UC06)
```mermaid
sequenceDiagram
  actor O as Operador / Líder
  participant P as Página Paradas
  participant S as ServicoParadas
  participant R as IContextoDados
  O->>P: escolhe causa e observação
  P->>S: Classificar(paradaId, causaId, usuarioId, obs)
  S->>S: ExigirPerfil(Operador, LiderProducao) (RN10)
  S->>R: PeriodoVigente(paradaId), Causas.Obter(causaId)
  S->>S: Apontamento.Classificar(...): causa ativa? observação exigida?
  alt parada é microparada (RN02)
    S->>R: Apontamentos.Adicionar(...) para cada parada do mesmo agrupador
  else
    S->>R: Apontamentos.Adicionar(apontamento)
  end
  S->>S: AbrirChamadoSeNecessario(parada, causa)
  opt causa FalhaEquipamento com AbreChamadoAutomatico e sem chamado aberto
    S->>R: Chamados.Adicionar(CH-nnnnn), Notificacoes.Adicionar(manutenção)
  end
  S-->>P: Apontamento
  P-->>O: mensagem de sucesso (ou erro 403/422 traduzido)
```

### UC08: Abrir ordem de produção
```mermaid
sequenceDiagram
  actor U as Operador / Líder / PCP
  participant S as ServicoOrdens
  participant R as IContextoDados
  U->>S: Abrir(ordemId, usuarioId)
  S->>S: ExigirPerfil(...)
  S->>R: Ordens.Obter(ordemId)
  S->>S: OrdemEmExecucao(linhaId)
  opt já há ordem em execução na linha (A1)
    S->>S: anterior.Encerrar(agora); EnviadaAoErp = true
    S->>R: Ordens.Salvar(anterior)
  end
  S->>S: ordem.Iniciar(agora)
  S->>R: Ordens.Salvar(ordem)
  S-->>U: ResultadoAbertura(aberta, encerradaAutomaticamente)
```

### UC09: Corrigir atribuição retroativa (RN09)
```mermaid
sequenceDiagram
  actor L as Líder / PCP
  participant S as ServicoCorrecoes
  participant R as IContextoDados
  participant I as ServicoIndicadores
  L->>S: CorrigirOrdemDoPeriodo(periodoId, ordemId, usuarioId, justificativa)
  S->>S: ExigirPerfil(LiderProducao, Pcp)
  S->>R: PeriodoVigente(periodoId), Ordens.Obter(ordemId)
  S->>S: valida linha da ordem (E1) e ordem não cancelada
  S->>S: CorrecaoRetroativa.Registrar(...)
  alt período encerrado (> 7 dias) e usuário não é PCP
    S->>R: Correcoes.Adicionar(pendente)
    S-->>L: correção aguardando liberação (A1)
  else
    S->>R: Correcoes.Adicionar(c)
    S->>S: Aplicar(c): nova = periodo.NovaVersao(); nova.OrdemProducaoId = ordemId
    S->>R: Periodos.Adicionar(nova); periodo.SubstituirPor(nova); Periodos.Salvar(periodo)
    S->>I: ReapurarAfetadas(maquina, inicio, fim) (RF18, RN08)
    S-->>L: correção aplicada
  end
  Note over L,S: Depois, o PCP chama LiberarPeriodoEncerrado(correcaoId) → Aplicar(c)
```

### UC11: Conciliar contagens
```mermaid
sequenceDiagram
  actor Q as Qualidade / Líder
  participant S as ServicoConciliacao
  participant R as IContextoDados
  Q->>S: Conciliar(contagemConferida, tolerância?)
  S->>R: Ordens.Obter(ordemId)
  S->>R: Periodos vigentes de produção da ordem com início no intervalo
  S->>S: automática = Σ QuantidadeProduzida
  S->>S: Conciliacao.Comparar(automática, conferida.Total, tolerância)
  S->>R: ContagensConferidas.Adicionar, Conciliacoes.Adicionar
  S-->>Q: Conciliada ou Divergente
  opt Divergente
    Q->>S: Tratar(conciliacaoId, usuarioId, causa) (Líder/PCP)
  end
```

### UC12: Apurar indicadores
```mermaid
sequenceDiagram
  actor G as Gerência / PCP
  participant S as ServicoIndicadores
  participant R as IContextoDados
  G->>S: Apurar(maquinaId, inicio, fim, turno?, ordem?)
  S->>S: Calcular(...)
  S->>R: Turnos da linha → calendário (IntervalosEntre, RN07)
  S->>R: ParadasProgramadas → Intervalos.Subtrair
  alt calendário vazio
    S-->>G: RegraDeNegocioException (422)
  end
  S->>R: Periodos vigentes da máquina (filtro turno/ordem)
  S->>S: tempo produzindo / preparação / parada planejada / não planejada dentro do calendário
  S->>S: programado = calendário − parada planejada
  S->>R: TemposCiclo vigentes → esperada; ContagensConferidas / RegistrosQualidade → aprovada
  S->>S: ressalvas (divergência não tratada, desempenho incompleto, período aberto)
  S->>R: Apuracoes.Adicionar(VersaoDados = máx + 1) (RN08)
  S-->>G: ApuracaoIndicador (D, P, Q, OEE)
```

---

## 6. Cabeçalhos dos métodos por classe

### 6.1 Entidades (Models)
```csharp
// Cadastro
bool Linha.EhMicroparada(TimeSpan duracao);
bool Linha.EhParadaProlongada(TimeSpan duracao);
void DispositivoColeta.RegistrarRecebimento(long sequencia, DateTime instanteOrigem);
bool DispositivoColeta.EmSilencio(DateTime agora);
bool TempoCiclo.VigenteEm(DateTime instante);
// Calendário
IReadOnlySet<int> Turno.Dias();
DateTime? Turno.DiaDoTurno(DateTime instante);           // RN07
bool Turno.Atende(DateTime instante);
IEnumerable<(DateTime Inicio, DateTime Fim)> Turno.IntervalosEntre(DateTime de, DateTime ate);
// Operação
void PeriodoMaquina.Encerrar(DateTime fim);
TimeSpan PeriodoMaquina.SobreposicaoCom(DateTime de, DateTime ate, DateTime agora);
PeriodoMaquina PeriodoMaquina.NovaVersao();               // RN03
void PeriodoMaquina.SubstituirPor(PeriodoMaquina nova);
void OrdemProducao.Iniciar(DateTime instante);
void OrdemProducao.Encerrar(DateTime instante);
void OrdemProducao.Cancelar();
void OrdemProducao.AdicionarPeriodo(PeriodoProducao periodo);
static Apontamento Apontamento.Classificar(long periodoParadaId, CausaParada causa, int usuarioId, DateTime instante, string? observacao);
Apontamento Apontamento.Reclassificar(CausaParada nova, int usuarioId, DateTime instante, string? observacao);
static CorrecaoRetroativa CorrecaoRetroativa.Registrar(PeriodoMaquina periodo, string campo, string valorAnterior, string valorNovo, int usuarioId, string justificativa, DateTime instante);
void CorrecaoRetroativa.LiberarPorPcp(int usuarioPcpId);
// Qualidade
static RegistroQualidade RegistroQualidade.Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId, DateTime instante);
static Conciliacao Conciliacao.Comparar(ContagemConferida contagem, int quantidadeAutomatica, decimal toleranciaPercentual);
void Conciliacao.Tratar(int usuarioId, string causa);
// Manutenção e análise
void ChamadoManutencao.IniciarAtendimento(DateTime instante);
void ChamadoManutencao.Encerrar(DateTime instante);
static Intervencao Intervencao.Registrar(ChamadoManutencao chamado, int usuarioId, string diagnostico, string acao, string? pecas, DateTime inicio, DateTime fim);
void Notificacao.MarcarEntregue(DateTime instante);
void Notificacao.RegistrarFalha();
```

### 6.2 Contratos de persistência (Interfaces)
```csharp
interface IRepositorio<T> : IEnumerable<T> where T : class, IEntidade {
  int Count { get; }  T? Obter(long id);  long ProximoId();
  T Adicionar(T entidade);  void Salvar(T entidade);  IReadOnlyList<T> Historico(long id); }
interface IContextoDados { /* 21 repositórios */ IRepositorio<T> Repositorio<T>(); void ReconstituirRelacoes(); }
interface IRelogio { DateTime Agora { get; } }
```

### 6.3 Serviços (TP4)
```csharp
interface IServicoColeta {          // UC01, UC03
  ResultadoLote ReceberLote(int dispositivoId, IEnumerable<EventoColeta> lote);
  IReadOnlyList<DispositivoColeta> DispositivosSemColeta();
  EstadoMaquina EstadoDe(PeriodoMaquina periodo);
  void ReconstruirLinhaDoTempo(int maquinaId); }
interface IServicoParadas {         // UC04, UC05, UC06
  IReadOnlyList<PeriodoParada> ParadasPendentes(int? maquinaId = null);
  Apontamento? ApontamentoVigente(long periodoParadaId);
  IReadOnlyList<Apontamento> HistoricoDoApontamento(long periodoParadaId);
  Apontamento Classificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
  Apontamento Reclassificar(long periodoParadaId, int causaId, int usuarioId, string? observacao = null);
  ChamadoManutencao? AbrirChamadoSeNecessario(PeriodoParada parada, CausaParada causa);
  IReadOnlyList<Notificacao> NotificarParadasProlongadas(); }
interface IServicoOrdens {          // UC08
  IReadOnlyList<OrdemProducao> Listar(int? linhaId = null);
  int ImportarDoErp(IEnumerable<OrdemProducao> ordensErp);
  OrdemProducao? OrdemEmExecucao(int linhaId);
  ResultadoAbertura Abrir(int ordemId, int usuarioId);
  OrdemProducao Encerrar(int ordemId, int usuarioId);
  OrdemProducao Cancelar(int ordemId, int usuarioId);
  ApontamentoConsolidado Consolidar(int ordemId); }
interface IServicoConciliacao {     // UC11
  Conciliacao Conciliar(ContagemConferida contagem, decimal? toleranciaPercentual = null);
  Conciliacao Tratar(long conciliacaoId, int usuarioId, string causa);
  IReadOnlyList<Conciliacao> Divergentes(); }
interface IServicoIndicadores {     // UC12
  ApuracaoIndicador Calcular(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
  ApuracaoIndicador Apurar(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
  ApuracaoIndicador Recalcular(long apuracaoId);
  IReadOnlyList<ApuracaoIndicador> Historico(int maquinaId, DateTime inicio, DateTime fim, int? turnoId = null, int? ordemProducaoId = null);
  int ReapurarAfetadas(int maquinaId, DateTime inicio, DateTime fim); }
```

### 6.4 Serviços novos (implementados no TP5)
```csharp
interface IServicoMonitoramento { PainelMaquina Situacao(int maquinaId); IReadOnlyList<PainelMaquina> VisaoDaLinha(int linhaId); IReadOnlyList<PainelMaquina> VisaoGeral(); }      // UC02
interface IServicoManutencao {      // UC06 manual, UC07
  ChamadoManutencao AbrirChamado(int maquinaId, long? periodoParadaId, string sintoma, int criticidade, int usuarioId);
  Intervencao RegistrarAtendimento(int chamadoId, int usuarioId, string diagnostico, string acao, string? pecas);
  ChamadoManutencao Encerrar(int chamadoId, int usuarioId);
  IReadOnlyList<ChamadoManutencao> Chamados(bool somenteAbertos = false);
  IReadOnlyList<Intervencao> Intervencoes(int chamadoId);
  Notificacao EntregarNotificacao(long notificacaoId, bool sucesso); }
interface IServicoCorrecoes {       // UC09
  IReadOnlyList<PeriodoMaquina> PeriodosDoIntervalo(int maquinaId, DateTime inicio, DateTime fim);
  CorrecaoRetroativa CorrigirOrdemDoPeriodo(long periodoId, int? ordemId, int usuarioId, string justificativa);
  CorrecaoRetroativa CorrigirTurnoDoPeriodo(long periodoId, int? turnoId, int usuarioId, string justificativa);
  CorrecaoRetroativa LancarManual(int maquinaId, DateTime inicio, DateTime fim, EstadoMaquina estado, int usuarioId, string justificativa);
  CorrecaoRetroativa LiberarPeriodoEncerrado(long correcaoId, int usuarioPcpId);
  IReadOnlyList<CorrecaoRetroativa> AguardandoLiberacao(); }
interface IServicoQualidade { RegistroQualidade Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId); IReadOnlyList<RegistroQualidade> DaOrdem(int ordemId); } // UC10
interface IServicoAnalise {         // UC13, UC14
  IReadOnlyList<PerdaPorCausa> RankingDeCausas(int? linhaId, DateTime inicio, DateTime fim);
  IReadOnlyList<DivergenciaPorCausa> DivergenciasPorCausa();
  Comparativo Comparar(CriterioComparacao criterio, DateTime inicio, DateTime fim); }
interface IServicoCadastros { T Salvar<T>(T entidade, int usuarioId) where T : class, IEntidade; IReadOnlyList<T> Listar<T>() where T : class, IEntidade; } // UC15, UC16
interface IServicoRelatorios { byte[] Exportar(TipoRelatorio tipo, DateTime inicio, DateTime fim); IReadOnlyList<EntradaHistorico> HistoricoDoEquipamento(int maquinaId); }   // UC17, UC18
```

### 6.5 Base comum dos serviços (ServicoBase)
```csharp
protected DateTime Agora { get; }
protected Usuario ExigirPerfil(int usuarioId, params PerfilUsuario[] perfis);           // RN10
protected static T Exigir<T>(IRepositorio<T> repo, long id, string nome);              // 404
protected static void Validar(bool condicao, string mensagem);                         // 422
protected PeriodoMaquina PeriodoVigente(long id);                                      // segue a cadeia de versões
protected Func<long, Apontamento?> ApontamentosVigentes();                             // apontamento através das versões do período
protected OrdemProducao? OrdemEmExecucaoNaLinha(int linhaId);
```

---

## 7. Implementação

Todos os métodos acima estão implementados e são cobertos pelos 39 testes de `testes/Testes` (veja `docs/TP5_Entrega.md` §6). O mapeamento de cada método para o seu caso de uso está nos comentários `/// <summary>` do código.
