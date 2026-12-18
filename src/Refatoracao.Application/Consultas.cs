using Refatoracao.Domain;

namespace Refatoracao.Application;

public interface IConsulta<in TPedido, TResultado>
{
    Task<TResultado> ExecutarAsync(TPedido pedido, CancellationToken cancelamento);
}

public sealed record ListarReunioes(int? PlantaId, Nivel? Nivel, string? Turno, long AposId, int Limite);
public sealed record ResumirReuniao(long Id);
public sealed record ConsultarDashboard(int PlantaId, int Dias);
public sealed record ListarPiaps(string? Status, bool? Top3, long AposId, int Limite);
public sealed record ListarEscalonamentos(Nivel? Origem, Nivel? Destino, long AposId, int Limite);

public interface IDisponibilidade
{
    Task<bool> VerificarAsync(CancellationToken cancelamento);
}

public sealed class MetricasConsulta
{
    private readonly long _inicio = System.Diagnostics.Stopwatch.GetTimestamp();
    public long TempoMs => (long)System.Diagnostics.Stopwatch.GetElapsedTime(_inicio).TotalMilliseconds;
    public int ConsultasSql { get; private set; }
    public void RegistrarComando() => ConsultasSql++;
}
