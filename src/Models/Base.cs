namespace Models;

/// Contrato mínimo para o repositório genérico: toda entidade tem uma chave numérica.
public interface IEntidade
{
    long Chave { get; set; }
}

/// Entidade com identificador int (cadastros, ordens, chamados).
public abstract class EntidadeInt : IEntidade
{
    public int Id { get; set; }
    long IEntidade.Chave { get => Id; set => Id = checked((int)value); }
}

/// Entidade com identificador long (eventos, períodos, apontamentos: volume alto).
public abstract class EntidadeLong : IEntidade
{
    public long Id { get; set; }
    long IEntidade.Chave { get => Id; set => Id = value; }
}

/// Violação de regra de negócio, com mensagem apresentável ao usuário (HTTP 422).
public class RegraDeNegocioException : Exception
{
    public RegraDeNegocioException(string mensagem) : base(mensagem) { }
}

/// Perfil sem permissão para a operação (RN10, HTTP 403).
public class PermissaoNegadaException : RegraDeNegocioException
{
    public PermissaoNegadaException(string mensagem) : base(mensagem) { }
}

/// Recurso inexistente (HTTP 404).
public class RecursoNaoEncontradoException : RegraDeNegocioException
{
    public RecursoNaoEncontradoException(string recurso, object id)
        : base($"{recurso} {id} não encontrado(a).") { }
}

internal static class Regra
{
    public static void Exigir(bool condicao, string mensagem)
    {
        if (!condicao) throw new RegraDeNegocioException(mensagem);
    }
}
