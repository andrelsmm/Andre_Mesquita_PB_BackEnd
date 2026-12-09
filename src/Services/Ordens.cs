using Interfaces;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Resultados;

namespace Services;

/// <summary>UC08: Abrir e encerrar ordem de produção.</summary>
public sealed class ServicoOrdens : ServicoBase, IServicoOrdens
{
    public ServicoOrdens(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public IReadOnlyList<OrdemProducao> Listar(int? linhaId = null) =>
        Ctx.Ordens.Where(o => linhaId is null || o.LinhaId == linhaId).OrderBy(o => o.LinhaId).ThenBy(o => o.Numero).ToList();

    /// <summary>Ordens liberadas vindas do ERP; só entram as de número novo.</summary>
    public int ImportarDoErp(IEnumerable<OrdemProducao> ordensErp)
    {
        var numeros = Ctx.Ordens.Select(o => o.Numero).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var novas = 0;
        foreach (var o in ordensErp.Where(o => numeros.Add(o.Numero)))
        {
            Validar(Ctx.Linhas.Obter(o.LinhaId) is not null, $"Ordem {o.Numero}: linha {o.LinhaId} inexistente.");
            Validar(Ctx.Produtos.Obter(o.ProdutoId) is not null, $"Ordem {o.Numero}: produto {o.ProdutoId} inexistente.");
            o.Id = 0;
            o.Situacao = SituacaoOrdem.Liberada;
            o.Abertura = null;
            o.Encerramento = null;
            o.EnviadaAoErp = false;
            Ctx.Ordens.Adicionar(o);
            novas++;
        }
        return novas;
    }

    public OrdemProducao? OrdemEmExecucao(int linhaId) => OrdemEmExecucaoNaLinha(linhaId);

    /// <summary>Abre a ordem; a que estava em execução na linha é encerrada automaticamente.</summary>
    public ResultadoAbertura Abrir(int ordemId, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Operador, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var ordem = Exigir(Ctx.Ordens, ordemId, "Ordem de produção");
        var linha = Exigir(Ctx.Linhas, ordem.LinhaId, "Linha");
        Validar(linha.Ativa, $"A linha {linha.Codigo} está desativada.");
        // UC08 E3: a guarda vem antes de encerrar a anterior; senão a recusa deixaria a linha sem ordem em execução
        Validar(ordem.Situacao == SituacaoOrdem.Liberada, $"A ordem {ordem.Numero} não está liberada (situação: {ordem.Situacao}).");
        var agora = Agora;
        var anterior = OrdemEmExecucao(ordem.LinhaId);
        if (anterior is not null && anterior.Id != ordem.Id)
        {
            anterior.Encerrar(agora);
            anterior.EnviadaAoErp = true; // encerramento automático também envia o consolidado (mesma regra do Encerrar)
            Ctx.Ordens.Salvar(anterior);
        }
        else anterior = null;
        ordem.Iniciar(agora);
        Ctx.Ordens.Salvar(ordem);
        return new ResultadoAbertura(ordem, anterior);
    }

    /// <summary>Encerra a ordem e marca o apontamento consolidado como enviado ao ERP (integração simulada).</summary>
    public OrdemProducao Encerrar(int ordemId, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Operador, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var ordem = Exigir(Ctx.Ordens, ordemId, "Ordem de produção");
        ordem.Encerrar(Agora);
        ordem.EnviadaAoErp = true;
        Ctx.Ordens.Salvar(ordem);
        return ordem;
    }

    public OrdemProducao Cancelar(int ordemId, int usuarioId)
    {
        ExigirPerfil(usuarioId, PerfilUsuario.LiderProducao, PerfilUsuario.Pcp);
        var ordem = Exigir(Ctx.Ordens, ordemId, "Ordem de produção");
        ordem.Cancelar();
        Ctx.Ordens.Salvar(ordem);
        return ordem;
    }

    /// <summary>UC08 passo 6: quantidade, refugo, retrabalho e tempo de parada da ordem.</summary>
    public ApontamentoConsolidado Consolidar(int ordemId)
    {
        var ordem = Exigir(Ctx.Ordens, ordemId, "Ordem de produção");
        Ctx.ReconstituirRelacoes();
        var registros = Ctx.RegistrosQualidade.Where(r => r.OrdemProducaoId == ordemId).ToList();
        var parada = Ctx.Periodos.OfType<PeriodoParada>()
            .Where(p => p.Vigente && p.OrdemProducaoId == ordemId && !p.Planejada && !p.ForaDeTurno)
            .Aggregate(TimeSpan.Zero, (s, p) => s + ((p.Fim ?? Agora) - p.Inicio));
        return new ApontamentoConsolidado(ordem.Numero, ordem.QuantidadeProduzida,
            registros.Where(r => r.Tipo == TipoRegistroQualidade.Refugo).Sum(r => r.Quantidade),
            registros.Where(r => r.Tipo == TipoRegistroQualidade.Retrabalho).Sum(r => r.Quantidade),
            parada, ordem.Abertura, ordem.Encerramento);
    }
}
