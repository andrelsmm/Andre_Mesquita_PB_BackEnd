using Interfaces;

namespace Services;

public sealed class RelogioSistema : IRelogio
{
    public DateTime Agora => DateTime.Now;
}

public sealed class RelogioFixo : IRelogio
{
    public RelogioFixo(DateTime agora) => Agora = agora;
    public DateTime Agora { get; set; }
    public void Avancar(TimeSpan t) => Agora += t;
}
