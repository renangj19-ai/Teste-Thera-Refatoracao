namespace Refatoracao.Application;

// Dados obtidos na mesma leitura do banco, antes da apuração dos indicadores.
public sealed record DadosDashboard(Planta Planta, DadosSnapshot[] Snapshots);

public sealed record DadosSnapshot(long Id, int PlantaId, DateOnly? Periodo,
    decimal? Delay, decimal? SpeedLoss, decimal? Waste, decimal? Oee,
    string Tendencia, bool? Recalculado, LeituraKpi[] Kpis);

public sealed record DadosResumo(Reuniao Reuniao, Participante[] Participantes, Pilar[] Pilares,
    LeituraKpi[] Indicadores, PlanoAcao[] PlanosAcao, Piap[] Piaps, Comentario[] Comentarios);
