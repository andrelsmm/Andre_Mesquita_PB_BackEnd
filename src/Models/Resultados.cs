using Models.Enumeracoes;
using Models.Operacao;

namespace Models.Resultados;

/// Resposta do UC01 ao dispositivo.
public record ResultadoLote(int Incorporados, int Duplicados, int Retidos, long UltimaSequenciaAceita);

/// Resposta do UC08: a ordem aberta e a que foi encerrada automaticamente, se houver.
public record ResultadoAbertura(OrdemProducao Aberta, OrdemProducao? EncerradaAutomaticamente);

/// Apontamento consolidado enviado ao ERP no encerramento da ordem (UC08 passo 7).
public record ApontamentoConsolidado(string Numero, int QuantidadeProduzida, int Refugo, int Retrabalho,
    TimeSpan TempoParada, DateTime? Abertura, DateTime? Encerramento);

/// UC02: situação de uma máquina no painel de supervisão.
public record PainelMaquina(int MaquinaId, string Codigo, string Nome, int LinhaId, EstadoMaquina? Estado,
    DateTime? Desde, string? OrdemNumero, int QuantidadeOrdem, int QuantidadePrevista, decimal? RitmoAtualPecasHora,
    decimal? RitmoEsperadoPecasHora, bool ExigeAtencao, string? Motivo);

/// UC13: tempo perdido por causa.
public record PerdaPorCausa(string Causa, string Categoria, int Ocorrencias, TimeSpan TempoPerdido, decimal Percentual);

/// UC13 / RF19: divergências de contagem agrupadas pela causa registrada.
public record DivergenciaPorCausa(string Causa, int Conciliacoes, int DiferencaTotal);

/// UC14: uma linha do comparativo (grupo = turno, produto, linha ou máquina).
public record ItemComparativo(string Grupo, TimeSpan TempoProgramado, TimeSpan TempoProduzindo, int Produzida,
    int Aprovada, decimal Disponibilidade, decimal? Desempenho, decimal Qualidade, decimal? EficienciaGlobal);

public record Comparativo(CriterioComparacao Criterio, DateTime Inicio, DateTime Fim, IReadOnlyList<ItemComparativo> Itens);

/// UC18: entrada do histórico do equipamento.
public record EntradaHistorico(DateTime Instante, string Tipo, string Descricao, TimeSpan? Duracao, TimeSpan? IntervaloDesdeAnterior);
