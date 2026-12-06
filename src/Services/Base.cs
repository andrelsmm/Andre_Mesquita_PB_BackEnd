using Interfaces;
using Models;
using Models.Cadastro;
using Models.Enumeracoes;
using Models.Operacao;

namespace Services;

/// <summary>Base dos serviços: contexto de dados, relógio, opções e verificação de perfil (RN10).</summary>
public abstract class ServicoBase
{
    protected readonly IContextoDados Ctx;
    protected readonly IRelogio Relogio;
    protected readonly OpcoesAplicacao Opcoes;

    protected ServicoBase(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes)
    {
        Ctx = ctx;
        Relogio = relogio;
        Opcoes = opcoes;
    }

    protected DateTime Agora => Relogio.Agora;

    /// <summary>RN10: operação restrita por perfil.</summary>
    protected Usuario ExigirPerfil(int usuarioId, params PerfilUsuario[] perfis)
    {
        var u = Ctx.Usuarios.Obter(usuarioId) ?? throw new RecursoNaoEncontradoException("Usuário", usuarioId);
        if (!u.Ativo) throw new PermissaoNegadaException($"O usuário {u.Nome} está inativo.");
        if (perfis.Length > 0 && !perfis.Contains(u.Perfil))
            throw new PermissaoNegadaException(
                $"O perfil {u.Perfil} não pode executar esta operação (exige {string.Join(" ou ", perfis)}).");
        return u;
    }

    protected static T Exigir<T>(IRepositorio<T> repo, long id, string nome) where T : class, IEntidade =>
        repo.Obter(id) ?? throw new RecursoNaoEncontradoException(nome, id);

    protected static void Validar(bool condicao, string mensagem)
    {
        if (!condicao) throw new RegraDeNegocioException(mensagem);
    }

    /// <summary>Período na versão vigente (segue a cadeia "é substituído por" a partir de qualquer versão).</summary>
    protected PeriodoMaquina PeriodoVigente(long periodoId)
    {
        var p = Exigir(Ctx.Periodos, periodoId, "Período");
        while (p.SubstituidoPorId is long prox) p = Exigir(Ctx.Periodos, prox, "Período");
        return p;
    }

    /// <summary>Devolve uma função que dá os ids de todas as versões de um período (RN03).</summary>
    protected Func<long, HashSet<long>> Cadeias()
    {
        var todos = Ctx.Periodos.ToList();
        var porId = todos.ToDictionary(p => p.Id);
        var anteriores = todos.Where(p => p.SubstituidoPorId is not null).ToLookup(p => p.SubstituidoPorId!.Value, p => p.Id);
        return id =>
        {
            var atual = id;
            while (porId.TryGetValue(atual, out var p) && p.SubstituidoPorId is long prox) atual = prox;
            var ids = new HashSet<long> { atual };
            var pilha = new Stack<long>();
            pilha.Push(atual);
            while (pilha.Count > 0)
                foreach (var a in anteriores[pilha.Pop()])
                    if (ids.Add(a)) pilha.Push(a);
            return ids;
        };
    }

    /// <summary>Apontamento vigente de cada parada, considerando todas as versões do período.</summary>
    protected Func<long, Apontamento?> ApontamentosVigentes()
    {
        var cadeia = Cadeias();
        var porParada = Ctx.Apontamentos.Where(a => a.Vigente).ToLookup(a => a.PeriodoParadaId);
        return paradaId => cadeia(paradaId).SelectMany(id => porParada[id]).MaxBy(a => a.Versao);
    }

    /// <summary>Parada que conta como planejada: pelo estado ou pela causa apontada (RN01).</summary>
    protected bool EhPlanejada(PeriodoParada p, Func<long, Apontamento?> apontamento)
    {
        if (p.Planejada || p.ForaDeTurno) return true;
        var a = apontamento(p.Id);
        return a is not null && Ctx.Causas.Obter(a.CausaParadaId)?.Planejada == true;
    }

    protected OrdemProducao? OrdemEmExecucaoNaLinha(int linhaId) =>
        Ctx.Ordens.Where(o => o.LinhaId == linhaId && o.Situacao == SituacaoOrdem.EmExecucao)
            .OrderByDescending(o => o.Abertura).FirstOrDefault();

    protected static string Minutos(TimeSpan t) => $"{t.TotalMinutes:0} min";
}
