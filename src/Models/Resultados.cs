using Models.Enumeracoes;
using Models.Operacao;

namespace Models.Resultados;

/// <summary>Resposta do UC01 ao dispositivo.</summary>
public record ResultadoLote(int Incorporados, int Duplicados, int Retidos, long UltimaSequenciaAceita);

/// <summary>Resposta do UC08: a ordem aberta e a que foi encerrada automaticamente, se houver.</summary>
public record ResultadoAbertura(OrdemProducao Aberta, OrdemProducao? EncerradaAutomaticamente);

/// <summary>Apontamento consolidado enviado ao ERP no encerramento da ordem (UC08 passo 7).</summary>
public record ApontamentoConsolidado(string Numero, int QuantidadeProduzida, int Refugo, int Retrabalho,
    TimeSpan TempoParada, DateTime? Abertura, DateTime? Encerramento);

/// <summary>UC02: situação de uma máquina no painel de supervisão.</summary>
public record PainelMaquina(int MaquinaId, string Codigo, string Nome, int LinhaId, EstadoMaquina? Estado,
    DateTime? Desde, string? OrdemNumero, int QuantidadeOrdem, int QuantidadePrevista, decimal? RitmoAtualPecasHora,
    decimal? RitmoEsperadoPecasHora, bool ExigeAtencao, string? Motivo);

/// <summary>UC13: tempo perdido por causa.</summary>
public record PerdaPorCausa(string Causa, string Categoria, int Ocorrencias, TimeSpan TempoPerdido, decimal Percentual);

/// <summary>UC13 / RF19: divergências de contagem agrupadas pela causa registrada.</summary>
public record DivergenciaPorCausa(string Causa, int Conciliacoes, int DiferencaTotal);

/// <summary>UC14: uma linha do comparativo (grupo = turno, produto, linha ou máquina).</summary>
public record ItemComparativo(string Grupo, TimeSpan TempoProgramado, TimeSpan TempoProduzindo, int Produzida,
    int Aprovada, decimal Disponibilidade, decimal? Desempenho, decimal Qualidade, decimal? EficienciaGlobal);

public record Comparativo(CriterioComparacao Criterio, DateTime Inicio, DateTime Fim, IReadOnlyList<ItemComparativo> Itens);

/// <summary>UC18: entrada do histórico do equipamento.</summary>
public record EntradaHistorico(DateTime Instante, string Tipo, string Descricao, TimeSpan? Duracao, TimeSpan? IntervaloDesdeAnterior);
