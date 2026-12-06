using System.Globalization;
using System.Text;

namespace Repositories.Csv;

/// <summary>Parâmetros do formato. A cultura é derivada da invariante, sem depender dos dados de globalização do SO.</summary>
public sealed class OpcoesCsv
{
    public char Separador { get; init; } = ';';
    public char Aspas { get; init; } = '"';
    public bool PrimeiraLinhaECabecalho { get; init; } = true;
    public string FormatoDataHora { get; init; } = "yyyy-MM-dd HH:mm:ss";
    public CultureInfo Cultura { get; init; } = CriarCultura();

    public static OpcoesCsv Padrao { get; } = new();

    private static CultureInfo CriarCultura()
    {
        var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        c.NumberFormat.NumberDecimalSeparator = ",";
        c.NumberFormat.NumberGroupSeparator = ".";
        return CultureInfo.ReadOnly(c);
    }
}

/// <summary>Registro lido: número da linha física em que começou e os campos.</summary>
public sealed record LinhaCsv(int Numero, IReadOnlyList<string> Campos);

/// <summary>Leitor em fluxo (máquina de estados), no estilo RFC 4180.</summary>
public sealed class CsvLeitor
{
    private readonly OpcoesCsv _opcoes;
    public CsvLeitor(OpcoesCsv? opcoes = null) => _opcoes = opcoes ?? OpcoesCsv.Padrao;

    public IEnumerable<LinhaCsv> LerTexto(string texto) => Ler(new StringReader(texto));

    public IEnumerable<LinhaCsv> Ler(TextReader leitor)
    {
        ArgumentNullException.ThrowIfNull(leitor);
        var campos = new List<string>();
        var atual = new StringBuilder();
        var dentroDeAspas = false;
        var houveCaractere = false;
        var numeroLinha = 1;
        var linhaInicio = 1;
        var primeiroCaractere = true;
        int c;
        while ((c = leitor.Read()) != -1)
        {
            var ch = (char)c;
            if (primeiroCaractere)
            {
                primeiroCaractere = false;
                if (ch == '﻿') continue;
            }

            if (dentroDeAspas)
            {
                if (ch == _opcoes.Aspas)
                {
                    if (leitor.Peek() == _opcoes.Aspas) { leitor.Read(); atual.Append(_opcoes.Aspas); }
                    else dentroDeAspas = false;
                }
                else
                {
                    atual.Append(ch);
                    if (ch == '\n') numeroLinha++;
                }
                continue;
            }

            if (ch == _opcoes.Aspas && atual.Length == 0)
            {
                dentroDeAspas = true;
                houveCaractere = true;
                continue;
            }

            if (ch == _opcoes.Separador)
            {
                campos.Add(atual.ToString());
                atual.Clear();
                houveCaractere = true;
                continue;
            }

            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && leitor.Peek() == '\n') leitor.Read();
                // O registro é identificado pela linha em que começou (é o que o usuário procura no arquivo).
                var linha = Fechar(campos, atual, linhaInicio, houveCaractere);
                numeroLinha++;
                linhaInicio = numeroLinha;
                houveCaractere = false;
                if (linha is not null) yield return linha;
                continue;
            }

            atual.Append(ch);
            houveCaractere = true;
        }

        var ultima = Fechar(campos, atual, linhaInicio, houveCaractere);
        if (ultima is not null) yield return ultima;
    }

    private static LinhaCsv? Fechar(List<string> campos, StringBuilder atual, int numero, bool houveCaractere)
    {
        if (!houveCaractere && atual.Length == 0 && campos.Count == 0) return null; // linha em branco
        campos.Add(atual.ToString());
        var linha = new LinhaCsv(numero, campos.ToArray());
        campos.Clear();
        atual.Clear();
        return linha;
    }
}

/// <summary>Escreve linhas terminadas em CRLF, citando apenas o necessário.</summary>
public sealed class CsvEscritor
{
    private readonly OpcoesCsv _opcoes;
    public CsvEscritor(OpcoesCsv? opcoes = null) => _opcoes = opcoes ?? OpcoesCsv.Padrao;

    public void EscreverLinha(TextWriter escritor, IEnumerable<string?> campos)
    {
        escritor.Write(MontarLinha(campos));
        escritor.Write("\r\n");
    }

    public string MontarLinha(IEnumerable<string?> campos) => string.Join(_opcoes.Separador, campos.Select(Citar));

    public string Citar(string? valor)
    {
        if (string.IsNullOrEmpty(valor)) return "";
        var precisa = valor.Contains(_opcoes.Separador) || valor.Contains(_opcoes.Aspas) || valor.Contains('\n')
                      || valor.Contains('\r') || char.IsWhiteSpace(valor[0]) || char.IsWhiteSpace(valor[^1]);
        if (!precisa) return valor;
        var a = _opcoes.Aspas.ToString();
        return a + valor.Replace(a, a + a) + a;
    }
}

/// <summary>Valor inválido em uma coluna: a linha é rejeitada, o arquivo continua.</summary>
public sealed class CampoInvalidoException : Exception
{
    public string Coluna { get; }
    public CampoInvalidoException(string coluna, string? valor, string esperado)
        : base($"coluna '{coluna}': valor '{valor}' não é {esperado}") => Coluna = coluna;
}

/// <summary>Colunas obrigatórias ausentes: o arquivo inteiro é recusado.</summary>
public sealed class CabecalhoInvalidoException : Exception
{
    public IReadOnlyList<string> Ausentes { get; }
    public CabecalhoInvalidoException(IReadOnlyList<string> ausentes)
        : base($"cabeçalho incompleto: faltam as colunas {string.Join(", ", ausentes)}") => Ausentes = ausentes;
}

public sealed record LinhaRejeitada(int Numero, string Motivo, string Conteudo);

public sealed class ResultadoImportacao<T>
{
    private readonly List<T> _aceitos = new();
    private readonly List<LinhaRejeitada> _rejeitadas = new();
    public IReadOnlyList<T> Aceitos => _aceitos;
    public IReadOnlyList<LinhaRejeitada> Rejeitadas => _rejeitadas;
    public int TotalLidas => _aceitos.Count + _rejeitadas.Count;
    public decimal PercentualAproveitado => TotalLidas == 0 ? 100 : Math.Round(100m * _aceitos.Count / TotalLidas, 1);
    public void Aceitar(T item) => _aceitos.Add(item);
    public void Rejeitar(int numero, string motivo, string conteudo) => _rejeitadas.Add(new LinhaRejeitada(numero, motivo, conteudo));
}
