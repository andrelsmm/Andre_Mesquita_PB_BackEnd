using Models.Enumeracoes;

namespace Models.Manutencao
{
    /// <summary>Solicitação de atendimento decorrente de parada por falha (UC06, UC07).</summary>
    public class ChamadoManutencao : EntidadeInt
    {
        public int MaquinaId { get; set; }
        public long? PeriodoParadaId { get; set; }
        public string Numero { get; set; } = "";
        public DateTime Abertura { get; set; }
        public DateTime? Encerramento { get; set; }
        public string Sintoma { get; set; } = "";
        public int Criticidade { get; set; } = 3;
        public SituacaoChamado Situacao { get; set; } = SituacaoChamado.Aberto;
        public bool AberturaAutomatica { get; set; }

        public TimeSpan? TempoAtendimento => Encerramento - Abertura;
        public bool EmAberto => Situacao != SituacaoChamado.Encerrado;

        public void IniciarAtendimento(DateTime instante)
        {
            Regra.Exigir(Situacao == SituacaoChamado.Aberto, $"O chamado {Numero} não está aberto.");
            Regra.Exigir(instante >= Abertura, "Atendimento anterior à abertura.");
            Situacao = SituacaoChamado.EmAtendimento;
        }

        public void Encerrar(DateTime instante)
        {
            Regra.Exigir(EmAberto, $"O chamado {Numero} já está encerrado.");
            Regra.Exigir(instante >= Abertura, "Encerramento anterior à abertura.");
            Encerramento = instante;
            Situacao = SituacaoChamado.Encerrado;
        }
    }

    /// <summary>Atendimento executado sobre um chamado (UC07).</summary>
    public class Intervencao : EntidadeInt
    {
        public int ChamadoManutencaoId { get; set; }
        public int UsuarioId { get; set; }
        public DateTime Inicio { get; set; }
        public DateTime? Fim { get; set; }
        public string Diagnostico { get; set; } = "";
        public string AcaoRealizada { get; set; } = "";
        public string? PecasSubstituidas { get; set; }

        public static Intervencao Registrar(ChamadoManutencao chamado, int usuarioId, string diagnostico, string acao,
            string? pecas, DateTime inicio, DateTime fim)
        {
            Regra.Exigir(chamado.EmAberto, $"O chamado {chamado.Numero} já está encerrado.");
            Regra.Exigir(!string.IsNullOrWhiteSpace(diagnostico), "O diagnóstico é obrigatório.");
            Regra.Exigir(!string.IsNullOrWhiteSpace(acao), "A ação realizada é obrigatória.");
            Regra.Exigir(fim >= inicio, "Fim do atendimento anterior ao início.");
            return new Intervencao
            {
                ChamadoManutencaoId = chamado.Id, UsuarioId = usuarioId, Inicio = inicio, Fim = fim,
                Diagnostico = diagnostico.Trim(), AcaoRealizada = acao.Trim(),
                PecasSubstituidas = string.IsNullOrWhiteSpace(pecas) ? null : pecas.Trim()
            };
        }
    }
}

namespace Models.Analise
{
    /// <summary>Fotografia dos indicadores de um intervalo, com a versão dos dados (RN08).</summary>
    public class ApuracaoIndicador : EntidadeLong
    {
        public int MaquinaId { get; set; }
        public int? TurnoId { get; set; }
        public int? OrdemProducaoId { get; set; }
        public DateTime IntervaloInicio { get; set; }
        public DateTime IntervaloFim { get; set; }
        public TimeSpan TempoProgramado { get; set; }
        public TimeSpan TempoProduzindo { get; set; }
        public TimeSpan TempoPreparacao { get; set; }
        public TimeSpan TempoParadaNaoPlanejada { get; set; }
        public int QuantidadeProduzida { get; set; }
        public int QuantidadeAprovada { get; set; }
        public int QuantidadeEsperada { get; set; }
        public bool Provisoria { get; set; }
        public bool DesempenhoIncompleto { get; set; }
        public string? Ressalva { get; set; }
        public int VersaoDados { get; set; } = 1;
        public DateTime ApuradaEm { get; set; }

        private static decimal Limitar(decimal v) => Math.Min(1m, Math.Max(0m, v));

        public decimal Disponibilidade => TempoProgramado <= TimeSpan.Zero ? 0
            : Math.Round(Limitar((decimal)TempoProduzindo.TotalSeconds / (decimal)TempoProgramado.TotalSeconds), 4);

        public decimal? Desempenho => DesempenhoIncompleto || QuantidadeEsperada <= 0 ? null
            : Math.Round((decimal)QuantidadeProduzida / QuantidadeEsperada, 4);

        public decimal Qualidade => QuantidadeProduzida <= 0 ? 0
            : Math.Round(Limitar((decimal)QuantidadeAprovada / QuantidadeProduzida), 4);

        public decimal? EficienciaGlobal => Desempenho is null ? null : Math.Round(Disponibilidade * Desempenho.Value * Qualidade, 4);
    }

    /// <summary>Aviso emitido pelo sistema e entregue pelo Serviço de Notificação (UC03, UC06).</summary>
    public class Notificacao : EntidadeLong
    {
        public long? PeriodoParadaId { get; set; }
        public int? ChamadoManutencaoId { get; set; }
        public string Assunto { get; set; } = "";
        public string Mensagem { get; set; } = "";
        public string Destinatario { get; set; } = "";
        public DateTime CriadaEm { get; set; }
        public DateTime? EntregueEm { get; set; }
        public int Tentativas { get; set; }
        public SituacaoNotificacao Situacao { get; set; } = SituacaoNotificacao.Pendente;

        public void MarcarEntregue(DateTime instante)
        {
            Regra.Exigir(Situacao != SituacaoNotificacao.Entregue, "A notificação já foi entregue.");
            Tentativas++;
            EntregueEm = instante;
            Situacao = SituacaoNotificacao.Entregue;
        }

        /// <summary>UC06 E1: a falha fica registrada e a notificação volta para nova tentativa.</summary>
        public void RegistrarFalha()
        {
            // Entregue é estado final: retorno tardio de falha não desfaz a entrega confirmada
            Regra.Exigir(Situacao != SituacaoNotificacao.Entregue, "A notificação já foi entregue.");
            Tentativas++;
            Situacao = SituacaoNotificacao.Falha;
        }
    }
}
