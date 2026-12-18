namespace Refatoracao.Application.CasosDeUso;

public sealed class DashboardPlanta(IConsulta<ConsultarDashboard, DadosDashboard?> consulta, MetricasConsulta metricas)
{
    public async Task<Dashboard?> ObterAsync(int plantaId, int dias, CancellationToken ct)
    {
        var dados = await consulta.ExecutarAsync(new ConsultarDashboard(plantaId, dias), ct);
        if (dados is null)
            return null;

        var snapshots = dados.Snapshots.Select(ApurarSnapshot).ToArray();
        return new Dashboard(dados.Planta, snapshots, metricas.TempoMs, metricas.ConsultasSql);
    }

    private static Snapshot ApurarSnapshot(DadosSnapshot dados) =>
        new(dados.Id, dados.PlantaId, dados.Periodo, dados.Delay, dados.SpeedLoss, dados.Waste,
            dados.Oee, dados.Tendencia, dados.Recalculado, dados.Kpis.Select(k => k.Apurar()).ToArray());
}
