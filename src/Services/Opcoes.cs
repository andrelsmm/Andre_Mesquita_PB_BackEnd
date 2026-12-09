
namespace Services;

/// Parâmetros ainda em aberto no TP2, com valor padrão.
public sealed class OpcoesAplicacao
{
    public long LimiteContador { get; set; } = 65535;
    public TimeSpan ToleranciaRelogioFuturo { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan JanelaAgrupamentoMicroparada { get; set; } = TimeSpan.FromMinutes(10);
    public decimal ToleranciaConciliacaoPercentual { get; set; } = 2m;
    /// RN09: período cujo fim é mais antigo que isto está em fechamento encerrado.
    public int DiasParaFechamento { get; set; } = 7;
    /// UC02: ritmo abaixo desta fração do esperado destaca a máquina.
    public decimal FracaoRitmoAtencao { get; set; } = 0.8m;
}
