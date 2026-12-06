using Interfaces;
using Models;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Qualidade;

namespace Web;

/// <summary>
/// Na primeira execução (banco recém-copiado de dados/), reconstrói as linhas do tempo a partir dos eventos e
/// executa um roteiro de uso pelos próprios serviços (apontamentos, chamado, conciliação, apurações)
/// para a apresentação já ter histórico. Cada passo passa pelas mesmas regras de negócio da interface.
/// </summary>
public static class Demonstracao
{
    public static void Preparar(IServiceProvider sp, ILogger log)
    {
        var ctx = sp.GetRequiredService<IContextoDados>();
        var coleta = sp.GetRequiredService<IServicoColeta>();
        foreach (var maquinaId in ctx.Dispositivos.Select(d => d.MaquinaId).Distinct()) coleta.ReconstruirLinhaDoTempo(maquinaId);

        var paradas = sp.GetRequiredService<IServicoParadas>();
        var manutencao = sp.GetRequiredService<IServicoManutencao>();
        var qualidade = sp.GetRequiredService<IServicoQualidade>();
        var conciliacao = sp.GetRequiredService<IServicoConciliacao>();
        var indicadores = sp.GetRequiredService<IServicoIndicadores>();
        const int operador = 1, lider = 2, tecnico = 4;
        var dia = new DateTime(2026, 11, 23);

        long Parada(int maquinaId, int hora, int minuto) =>
            ctx.Periodos.OfType<PeriodoParada>().First(p => p.Vigente && p.MaquinaId == maquinaId && p.Inicio == dia.AddHours(hora).AddMinutes(minuto)).Id;

        void Passo(string nome, Action acao)
        {
            try { acao(); }
            catch (Exception e) when (e is RegraDeNegocioException or InvalidOperationException) { log.LogWarning("Demonstração - {Passo}: {Erro}", nome, e.Message); }
        }

        Passo("apontar quebra de ferramenta (abre chamado)", () => paradas.Classificar(Parada(1, 7, 30), 1, operador));
        Passo("apontar microparadas agrupadas", () => paradas.Classificar(Parada(1, 8, 30), 9, operador));
        Passo("apontar falta de material", () => paradas.Classificar(Parada(1, 16, 0), 3, operador));
        Passo("reclassificar (UC05)", () => paradas.Reclassificar(Parada(1, 16, 0), 8, lider, "Concessionária confirmou queda às 16h"));
        Passo("apontar falta de operador", () => paradas.Classificar(Parada(2, 9, 0), 6, lider));
        Passo("apontar microparada da prensa", () => paradas.Classificar(Parada(4, 9, 30), 9, operador));
        Passo("atender e encerrar chamado", () =>
        {
            var chamado = manutencao.Chamados(somenteAbertos: true).First();
            manutencao.RegistrarAtendimento(chamado.Id, tecnico, "Pastilha de corte quebrada", "Troca da pastilha e ajuste do zero-peça", "Pastilha CNMG 120408");
            manutencao.Encerrar(chamado.Id, tecnico);
        });
        Passo("registrar refugo", () => qualidade.Registrar(1, TipoRegistroQualidade.Refugo, 12, "Diâmetro fora da tolerância", operador));
        Passo("conciliar OP-2026-0101", () => conciliacao.Conciliar(new ContagemConferida
        {
            OrdemProducaoId = 1, PeriodoInicio = dia.AddHours(6), PeriodoFim = dia.AddHours(14),
            QuantidadeAprovada = 1500, QuantidadeRefugada = 12, QuantidadeRetrabalhada = 0
        }));
        Passo("conciliar OP-2026-0201", () => conciliacao.Conciliar(new ContagemConferida
        {
            OrdemProducaoId = 3, PeriodoInicio = dia.AddHours(6), PeriodoFim = dia.AddHours(14),
            QuantidadeAprovada = 1140, QuantidadeRefugada = 10, QuantidadeRetrabalhada = 0
        }));
        Passo("apurar TOR-01 1º turno", () => indicadores.Apurar(1, dia.AddHours(6), dia.AddHours(14), 1));
        Passo("apurar TOR-01 2º turno", () => indicadores.Apurar(1, dia.AddHours(14), dia.AddHours(22), 2));
        Passo("apurar MON-01 1º turno", () => indicadores.Apurar(4, dia.AddHours(6), dia.AddHours(14), 4));
        log.LogInformation("Banco de demonstração preparado em {Pasta}.", sp.GetRequiredService<PastaDados>().Banco);
    }
}
