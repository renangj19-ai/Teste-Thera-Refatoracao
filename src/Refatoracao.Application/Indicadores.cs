using Refatoracao.Domain;

namespace Refatoracao.Application;

public sealed record Dashboard(Planta Planta, Snapshot[] Snapshots, long TempoMs, int ConsultasSql);

public sealed record Snapshot(long Id, int PlantaId, DateOnly? Periodo,
    decimal? Delay, decimal? SpeedLoss, decimal? Waste, decimal? Oee,
    string Tendencia, bool? Recalculado, Indicador[] Kpis);

public sealed record Indicador(long? MedicaoId, int? IndicadorId, string Nome, string? Unidade,
    DateOnly? Periodo, decimal? Real, decimal? Acumulado, decimal? OverrideValor, decimal? ValorEfetivo,
    decimal? Meta, string TipoPeriodo, string? Origem, string? Justificativa, string Semaforo)
{
    // O resumo usava "id" e o dashboard "medicao_id".
    public long? Id => MedicaoId;
}

public sealed record LeituraKpi(long? MedicaoId, int? IndicadorId, string Nome, string? Unidade,
    DateOnly? Periodo, decimal? Real, decimal? Acumulado, string? OverrideValor,
    string? MetaPeriodo, decimal? MetaPadrao, string? TipoPeriodo, string? Origem, string? Justificativa,
    decimal? LimiteVerde, decimal? LimiteAmarelo)
{
    public Indicador Apurar()
    {
        var medicao = new Medicao(Real, Medicao.LerDecimal(OverrideValor), Acumulado);
        var meta = Medicao.LerDecimal(MetaPeriodo);
        var faixas = new Faixas(LimiteVerde, LimiteAmarelo, Nome.Equals("OEE", StringComparison.OrdinalIgnoreCase));
        return new Indicador(MedicaoId, IndicadorId, Nome, Unidade, Periodo, Real, Acumulado,
            medicao.OverrideValor, medicao.ValorEfetivo, meta ?? MetaPadrao,
            meta.HasValue ? TipoPeriodo ?? "DIA" : "PADRAO", Origem, Justificativa,
            faixas.Classificar(medicao.ValorEfetivo));
    }
}
