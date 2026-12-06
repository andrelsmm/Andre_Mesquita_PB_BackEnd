using Models.Enumeracoes;

namespace Models.Cadastro;

/// <summary>Conjunto ordenado de máquinas que produz um mesmo item.</summary>
public class Linha : EntidadeInt
{
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public int LimiteMicroparadaSegundos { get; set; } = 120;
    public int LimiteParadaProlongadaMinutos { get; set; } = 15;
    public bool Ativa { get; set; } = true;
    public List<Maquina> Maquinas { get; } = new();

    /// <summary>RN02: parada abaixo do limite da linha é microparada.</summary>
    public bool EhMicroparada(TimeSpan duracao) => duracao < TimeSpan.FromSeconds(LimiteMicroparadaSegundos);

    /// <summary>RF04: parada acima do limite da linha exige notificação.</summary>
    public bool EhParadaProlongada(TimeSpan duracao) => duracao > TimeSpan.FromMinutes(LimiteParadaProlongadaMinutos);
}

/// <summary>Equipamento individual cuja linha do tempo o sistema mantém.</summary>
public class Maquina : EntidadeInt
{
    public int LinhaId { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public int PosicaoNaLinha { get; set; } = 1;
    public bool Ativa { get; set; } = true;
}

/// <summary>Equipamento que informa mudanças de estado e contagem.</summary>
public class DispositivoColeta : EntidadeInt
{
    public int MaquinaId { get; set; }
    public string NumeroSerie { get; set; } = "";
    public long UltimaSequenciaAceita { get; set; }
    public DateTime? InstanteUltimoEvento { get; set; }
    public int ToleranciaSilencioMinutos { get; set; } = 10;

    public void RegistrarRecebimento(long sequencia, DateTime instanteOrigem)
    {
        if (sequencia > UltimaSequenciaAceita) UltimaSequenciaAceita = sequencia;
        if (InstanteUltimoEvento is null || instanteOrigem > InstanteUltimoEvento) InstanteUltimoEvento = instanteOrigem;
    }

    /// <summary>UC01 E2: sem eventos além da tolerância.</summary>
    public bool EmSilencio(DateTime agora) =>
        InstanteUltimoEvento is null || agora - InstanteUltimoEvento.Value > TimeSpan.FromMinutes(ToleranciaSilencioMinutos);
}

public class Produto : EntidadeInt
{
    public string Codigo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string UnidadeMedida { get; set; } = "pç";
}

/// <summary>Classe de associação Produto x Maquina, com vigência.</summary>
public class TempoCiclo : EntidadeInt
{
    public int ProdutoId { get; set; }
    public int MaquinaId { get; set; }
    public decimal SegundosPorPeca { get; set; }
    public DateTime VigenciaInicio { get; set; }
    public DateTime? VigenciaFim { get; set; }

    public bool VigenteEm(DateTime instante) =>
        instante >= VigenciaInicio && (VigenciaFim is null || instante < VigenciaFim.Value);
}

public class CausaParada : EntidadeInt
{
    public string Codigo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public CategoriaCausa Categoria { get; set; }
    public bool Planejada { get; set; }
    public bool ExigeObservacao { get; set; }
    public bool AbreChamadoAutomatico { get; set; }
    public bool Ativa { get; set; } = true;
}

public class Usuario : EntidadeInt
{
    public string Matricula { get; set; } = "";
    public string Nome { get; set; } = "";
    public PerfilUsuario Perfil { get; set; }
    public bool Ativo { get; set; } = true;
}
