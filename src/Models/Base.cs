namespace Models;

/// <summary>Contrato mínimo para o repositório genérico: toda entidade tem uma chave numérica.</summary>
public interface IEntidade
{
    long Chave { get; set; }
}

/// <summary>Entidade com identificador int (cadastros, ordens, chamados).</summary>
public abstract class EntidadeInt : IEntidade
{
    public int Id { get; set; }
    long IEntidade.Chave { get => Id; set => Id = checked((int)value); }
}

/// <summary>Entidade com identificador long (eventos, períodos, apontamentos: volume alto).</summary>
public abstract class EntidadeLong : IEntidade
{
    public long Id { get; set; }
    long IEntidade.Chave { get => Id; set => Id = value; }
}

/// <summary>Violação de regra de negócio, com mensagem apresentável ao usuário (HTTP 422).</summary>
public class RegraDeNegocioException : Exception
{
    public RegraDeNegocioException(string mensagem) : base(mensagem) { }
}

/// <summary>Perfil sem permissão para a operação (RN10, HTTP 403).</summary>
public class PermissaoNegadaException : RegraDeNegocioException
{
    public PermissaoNegadaException(string mensagem) : base(mensagem) { }
}

/// <summary>Recurso inexistente (HTTP 404).</summary>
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
