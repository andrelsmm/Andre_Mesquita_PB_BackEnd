using Interfaces;
using Models;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;

namespace Services;

/// <summary>UC15 e UC16: calendário e cadastros, mantidos pelo PCP.</summary>
public sealed class ServicoCadastros : ServicoBase, IServicoCadastros
{
    public ServicoCadastros(IContextoDados ctx, IRelogio relogio, OpcoesAplicacao opcoes) : base(ctx, relogio, opcoes) { }

    public IReadOnlyList<T> Listar<T>() where T : class, IEntidade => Ctx.Repositorio<T>().ToList();

    public T Salvar<T>(T entidade, int usuarioId) where T : class, IEntidade
    {
        ExigirPerfil(usuarioId, PerfilUsuario.Pcp);
        ValidarCadastro(entidade);
        var repo = Ctx.Repositorio<T>();
        var novo = entidade.Chave == 0 || repo.Obter(entidade.Chave) is null;
        if (novo && entidade is TempoCiclo tc) EncerrarVigenciaAnterior(tc);
        if (novo) repo.Adicionar(entidade); else repo.Salvar(entidade);
        Ctx.ReconstituirRelacoes();
        return entidade;
    }

    /// <summary>Novo tempo de ciclo encerra a vigência do anterior, sem apagá-lo (histórico para UC12).</summary>
    private void EncerrarVigenciaAnterior(TempoCiclo novo)
    {
        foreach (var t in Ctx.TemposCiclo.Where(t => t.ProdutoId == novo.ProdutoId && t.MaquinaId == novo.MaquinaId
                                                     && t.VigenciaFim is null && t.VigenciaInicio < novo.VigenciaInicio))
        {
            t.VigenciaFim = novo.VigenciaInicio;
            Ctx.TemposCiclo.Salvar(t);
        }
    }

    private void Unico<T>(IEnumerable<T> todos, T e, Func<T, string> chave, string nome) where T : IEntidade =>
        Validar(!todos.Any(x => x.Chave != e.Chave && string.Equals(chave(x), chave(e), StringComparison.OrdinalIgnoreCase)),
            $"Já existe {nome} com o código {chave(e)}.");

    private void ValidarCadastro(object e)
    {
        switch (e)
        {
            case Linha l:
                Validar(l.Codigo.Trim() != "" && l.Nome.Trim() != "", "Código e nome são obrigatórios.");
                Validar(l.LimiteMicroparadaSegundos > 0 && l.LimiteParadaProlongadaMinutos > 0, "Os limites devem ser maiores que zero.");
                Unico(Ctx.Linhas, l, x => x.Codigo, "linha");
                break;
            case Maquina m:
                Validar(m.Codigo.Trim() != "" && m.Nome.Trim() != "", "Código e nome são obrigatórios.");
                Validar(Ctx.Linhas.Obter(m.LinhaId) is not null, $"Linha {m.LinhaId} inexistente.");
                Validar(m.PosicaoNaLinha >= 1, "A posição na linha deve ser maior ou igual a 1.");
                Unico(Ctx.Maquinas, m, x => x.Codigo, "máquina");
                break;
            case DispositivoColeta d:
                Validar(Ctx.Maquinas.Obter(d.MaquinaId) is not null, $"Máquina {d.MaquinaId} inexistente.");
                Validar(d.NumeroSerie.Trim() != "", "O número de série é obrigatório.");
                Validar(d.ToleranciaSilencioMinutos > 0, "A tolerância de silêncio deve ser maior que zero.");
                Unico(Ctx.Dispositivos, d, x => x.NumeroSerie, "dispositivo");
                break;
            case Produto p:
                Validar(p.Codigo.Trim() != "" && p.Descricao.Trim() != "" && p.UnidadeMedida.Trim() != "", "Código, descrição e unidade são obrigatórios.");
                Unico(Ctx.Produtos, p, x => x.Codigo, "produto");
                break;
            case TempoCiclo t:
                Validar(Ctx.Produtos.Obter(t.ProdutoId) is not null, $"Produto {t.ProdutoId} inexistente.");
                Validar(Ctx.Maquinas.Obter(t.MaquinaId) is not null, $"Máquina {t.MaquinaId} inexistente.");
                Validar(t.SegundosPorPeca > 0, "O tempo de ciclo deve ser maior que zero.");
                Validar(t.VigenciaFim is null || t.VigenciaFim > t.VigenciaInicio, "O fim da vigência deve ser posterior ao início.");
                break;
            case CausaParada c:
                Validar(c.Codigo.Trim() != "" && c.Descricao.Trim() != "", "Código e descrição são obrigatórios.");
                Unico(Ctx.Causas, c, x => x.Codigo, "causa");
                break;
            case Usuario u:
                Validar(u.Matricula.Trim() != "" && u.Nome.Trim() != "", "Matrícula e nome são obrigatórios.");
                Unico(Ctx.Usuarios, u, x => x.Matricula, "usuário");
                break;
            case Turno t:
                Validar(Ctx.Linhas.Obter(t.LinhaId) is not null, $"Linha {t.LinhaId} inexistente.");
                Validar(t.Codigo.Trim() != "" && t.Nome.Trim() != "", "Código e nome são obrigatórios.");
                Validar(t.HoraInicio != t.HoraFim, "Início e fim do turno não podem ser iguais.");
                Validar(t.HoraInicio < TimeSpan.FromDays(1) && t.HoraFim < TimeSpan.FromDays(1), "Horas devem estar entre 00:00 e 23:59.");
                try { Validar(t.Dias().Count > 0 && t.Dias().All(d => d is >= 1 and <= 7), "Dias da semana: números de 1 (segunda) a 7 (domingo)."); }
                catch (FormatException) { throw new RegraDeNegocioException("Dias da semana: números de 1 a 7 separados por vírgula."); }
                break;
            case ParadaProgramada p:
                Validar(Ctx.Linhas.Obter(p.LinhaId) is not null, $"Linha {p.LinhaId} inexistente.");
                Validar(p.Descricao.Trim() != "", "A descrição é obrigatória.");
                Validar(p.Fim > p.Inicio, "O fim deve ser posterior ao início.");
                break;
            default:
                throw new RegraDeNegocioException($"{e.GetType().Name} não é mantido pelo cadastro (UC15/UC16).");
        }
    }
}
