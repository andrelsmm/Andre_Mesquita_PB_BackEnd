using Interfaces;
using Models.Enumeracoes;
using Models.Qualidade;

namespace Services;

/// <summary>UC10: Registrar refugo e retrabalho (RF13).</summary>
public sealed class ServicoQualidade : ServicoBase, IServicoQualidade
{
    public ServicoQualidade(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public RegistroQualidade Registrar(int ordemId, TipoRegistroQualidade tipo, int quantidade, string motivo, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Operador, PerfilUsuario.LiderProducao);
        var ordem = Exigir(Ctx.Ordens, ordemId, "Ordem de produção");
        Validar(ordem.Situacao is SituacaoOrdem.EmExecucao or SituacaoOrdem.Encerrada,
            $"A ordem {ordem.Numero} não foi aberta: refugo e retrabalho se vinculam à ordem em andamento.");
        var r = RegistroQualidade.Registrar(ordemId, tipo, quantidade, motivo, usuarioId, Agora);
        Ctx.RegistrosQualidade.Adicionar(r);
        return r;
    }

    public IReadOnlyList<RegistroQualidade> DaOrdem(int ordemId) =>
        Ctx.RegistrosQualidade.Where(r => r.OrdemProducaoId == ordemId).OrderBy(r => r.Instante).ToList();
}
