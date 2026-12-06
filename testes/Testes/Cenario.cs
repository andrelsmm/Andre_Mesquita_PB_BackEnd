using System.Globalization;
using Interfaces;
using Models;
using Models.Cadastro;
using Models.Calendario;
using Models.Enumeracoes;
using Models.Operacao;
using Models.Resultados;
using Repositories;
using Services;

namespace Testes;

/// <summary>
/// Fábrica mínima em memória: linha L1 (microparada &lt; 120 s, prolongada &gt; 15 min), máquina TOR-01 com dispositivo 1,
/// produto com ciclo de 30 s, turno 06–14 todos os dias e 22–06 (cruza a meia-noite), um usuário por perfil,
/// duas ordens liberadas. Relógio fixo em 04/12/2026 15:00 (sexta-feira).
/// </summary>
public sealed class Cenario
{
    public const int Operador = 1, Lider = 2, Pcp = 3, Tecnico = 4, Gerente = 5;
    public static readonly DateTime Dia = new(2026, 12, 4);

    public IContextoDados Ctx { get; }
    public RelogioFixo Relogio { get; } = new(Dia.AddHours(15));
    public OpcoesAplicacao Opcoes { get; } = new();
    public ServicoColeta Coleta { get; }
    public ServicoParadas Paradas { get; }
    public ServicoOrdens Ordens { get; }
    public ServicoConciliacao Conciliacao { get; }
    public ServicoIndicadores Indicadores { get; }
    public ServicoMonitoramento Monitoramento { get; }
    public ServicoManutencao Manutencao { get; }
    public ServicoCorrecoes Correcoes { get; }
    public ServicoQualidade Qualidade { get; }
    public ServicoAnalise Analise { get; }
    public ServicoCadastros Cadastros { get; }
    public ServicoRelatorios Relatorios { get; }
    private long _sequencia;

    public Cenario(IContextoDados? ctx = null)
    {
        Ctx = ctx ?? new ContextoDadosMemoria();
        Ctx.Linhas.Adicionar(new Linha { Codigo = "L1", Nome = "Usinagem" });
        Ctx.Maquinas.Adicionar(new Maquina { Codigo = "TOR-01", Nome = "Torno", LinhaId = 1 });
        Ctx.Dispositivos.Adicionar(new DispositivoColeta { MaquinaId = 1, NumeroSerie = "CLP-1" });
        Ctx.Produtos.Adicionar(new Produto { Codigo = "EIX", Descricao = "Eixo" });
        Ctx.TemposCiclo.Adicionar(new TempoCiclo { ProdutoId = 1, MaquinaId = 1, SegundosPorPeca = 30, VigenciaInicio = new DateTime(2026, 1, 1) });
        Ctx.Causas.Adicionar(new CausaParada { Codigo = "C01", Descricao = "Quebra de ferramenta", Categoria = CategoriaCausa.FalhaEquipamento, AbreChamadoAutomatico = true });
        Ctx.Causas.Adicionar(new CausaParada { Codigo = "C03", Descricao = "Falta de material", Categoria = CategoriaCausa.FaltaMaterial });
        Ctx.Causas.Adicionar(new CausaParada { Codigo = "C05", Descricao = "Ajuste de qualidade", Categoria = CategoriaCausa.QualidadeDeProcesso, ExigeObservacao = true });
        Ctx.Causas.Adicionar(new CausaParada { Codigo = "C10", Descricao = "Inativa", Categoria = CategoriaCausa.Externa, Ativa = false });
        Ctx.Causas.Adicionar(new CausaParada { Codigo = "C04", Descricao = "Setup", Categoria = CategoriaCausa.TrocaDeProduto, Planejada = true });
        foreach (var (m, p) in new[] { ("OP", PerfilUsuario.Operador), ("LP", PerfilUsuario.LiderProducao), ("PCP", PerfilUsuario.Pcp),
                     ("MAN", PerfilUsuario.Manutencao), ("GER", PerfilUsuario.Gerencia) })
            Ctx.Usuarios.Adicionar(new Usuario { Matricula = m, Nome = m, Perfil = p });
        Ctx.Turnos.Adicionar(new Turno { LinhaId = 1, Codigo = "T1", Nome = "1º", HoraInicio = TimeSpan.FromHours(6), HoraFim = TimeSpan.FromHours(14), DiasDaSemana = "1,2,3,4,5,6,7" });
        Ctx.Turnos.Adicionar(new Turno { LinhaId = 1, Codigo = "T3", Nome = "3º", HoraInicio = TimeSpan.FromHours(22), HoraFim = TimeSpan.FromHours(6), DiasDaSemana = "1,2,3,4,5" });
        Ctx.Ordens.Adicionar(new OrdemProducao { Numero = "OP-1", ProdutoId = 1, LinhaId = 1, QuantidadePrevista = 1000 });
        Ctx.Ordens.Adicionar(new OrdemProducao { Numero = "OP-2", ProdutoId = 1, LinhaId = 1, QuantidadePrevista = 500 });

        Coleta = new ServicoColeta(Ctx, Relogio, Opcoes);
        Paradas = new ServicoParadas(Ctx, Relogio, Opcoes);
        Ordens = new ServicoOrdens(Ctx, Relogio, Opcoes);
        Conciliacao = new ServicoConciliacao(Ctx, Relogio, Opcoes);
        Indicadores = new ServicoIndicadores(Ctx, Relogio, Opcoes);
        Monitoramento = new ServicoMonitoramento(Ctx, Relogio, Opcoes);
        Manutencao = new ServicoManutencao(Ctx, Relogio, Opcoes);
        Correcoes = new ServicoCorrecoes(Ctx, Relogio, Opcoes, Indicadores);
        Qualidade = new ServicoQualidade(Ctx, Relogio, Opcoes);
        Analise = new ServicoAnalise(Ctx, Relogio, Opcoes, Indicadores);
        Cadastros = new ServicoCadastros(Ctx, Relogio, Opcoes);
        Relatorios = new ServicoRelatorios(Ctx, Relogio, Opcoes);
    }

    public static DateTime H(string hora, DateTime? dia = null) =>
        (dia ?? Dia) + TimeSpan.Parse(hora, CultureInfo.InvariantCulture);

    public static EventoColeta Estado(string hora, EstadoMaquina e, DateTime? dia = null) =>
        new() { InstanteOrigem = H(hora, dia), Tipo = TipoEvento.MudancaEstado, EstadoInformado = e };

    public static EventoColeta Conta(string hora, long contador, DateTime? dia = null) =>
        new() { InstanteOrigem = H(hora, dia), Tipo = TipoEvento.Contagem, ContadorAcumulado = contador };

    /// <summary>Envia os eventos do dispositivo 1 numerando as sequências automaticamente.</summary>
    public ResultadoLote Enviar(params EventoColeta[] eventos)
    {
        foreach (var e in eventos) e.Sequencia = ++_sequencia;
        return Coleta.ReceberLote(1, eventos);
    }

    /// <summary>Ordem 1 em execução desde 05:00 do dia (períodos do dia ficam atribuídos a ela).</summary>
    public OrdemProducao OrdemEmExecucao()
    {
        var o = Ctx.Ordens.Obter(1)!;
        o.Iniciar(H("05:00"));
        Ctx.Ordens.Salvar(o);
        return o;
    }

    /// <summary>Turno típico: produz 06–10, parada não planejada 10–10:30, produz até 14 (800 peças).</summary>
    public void TurnoPadrao()
    {
        Enviar(Estado("06:00", EstadoMaquina.Produzindo), Conta("06:00:01", 1000), Conta("09:59:59", 1400),
            Estado("10:00", EstadoMaquina.ParadaNaoPlanejada), Estado("10:30", EstadoMaquina.Produzindo),
            Conta("13:59:59", 1800), Estado("14:00", EstadoMaquina.ForaDeTurno));
    }

    public IReadOnlyList<PeriodoMaquina> Vigentes() =>
        Ctx.Periodos.Where(p => p.Vigente).OrderBy(p => p.Inicio).ToList();

    public PeriodoParada ParadaEm(string hora, DateTime? dia = null) =>
        Ctx.Periodos.OfType<PeriodoParada>().Single(p => p.Vigente && p.Inicio == H(hora, dia));
}
