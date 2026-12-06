using Interfaces;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Qualidade;

namespace Services;

/// <summary>UC11: Conciliar contagem automática e conferida (RF14, RF19).</summary>
public sealed class ServicoConciliacao : ServicoBase, IServicoConciliacao
{
    public ServicoConciliacao(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public Conciliacao Conciliar(ContagemConferida contagem, decimal? toleranciaPercentual = null)
    {
        Exigir(Ctx.Ordens, contagem.OrdemProducaoId, "Ordem de produção");
        Validar(contagem.PeriodoFim > contagem.PeriodoInicio, "O fim do período conferido deve ser posterior ao início.");
        Validar(contagem is { QuantidadeAprovada: >= 0, QuantidadeRefugada: >= 0, QuantidadeRetrabalhada: >= 0 },
            "Quantidades não podem ser negativas.");
        contagem.Id = 0;
        contagem.RecebidaEm = Agora;
        Ctx.ContagensConferidas.Adicionar(contagem);

        var automatica = Ctx.Periodos.OfType<PeriodoProducao>()
            .Where(p => p.Vigente && p.OrdemProducaoId == contagem.OrdemProducaoId
                        && p.Inicio >= contagem.PeriodoInicio && p.Inicio < contagem.PeriodoFim)
            .Sum(p => p.QuantidadeProduzida);
        var c = Conciliacao.Comparar(contagem, automatica, toleranciaPercentual ?? Opcoes.ToleranciaConciliacaoPercentual);
        Ctx.Conciliacoes.Adicionar(c);
        return c;
    }

    public Conciliacao Tratar(long conciliacaoId, int usuarioId, string causa)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var c = Exigir(Ctx.Conciliacoes, conciliacaoId, "Conciliação");
        c.Tratar(usuarioId, causa);
        Ctx.Conciliacoes.Salvar(c);
        return c;
    }

    public IReadOnlyList<Conciliacao> Divergentes() =>
        Ctx.Conciliacoes.Where(c => c.Situacao == SituacaoConciliacao.Divergente).ToList();
}
