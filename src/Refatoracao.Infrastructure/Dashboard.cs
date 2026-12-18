using Refatoracao.Application;
using static Refatoracao.Infrastructure.Parametro;

namespace Refatoracao.Infrastructure;

internal static class SqlIndicador
{
    // A mesma projeção atende às medições da reunião e ao fechamento de cada snapshot.
    public const string Campos = """
        v.id AS medicao_id, i.id AS indicador_id, i.unidade, base.periodo,
        v.acumulado, v.override_valor, v.payload ->> 'justificativa' AS justificativa,
        m.valor AS meta_periodo, i.meta AS meta_padrao, m.tipo_periodo, i.limite_verde, i.limite_amarelo
        """;

    public const string Meta = """
        LEFT JOIN LATERAL (
            SELECT valor, tipo_periodo FROM meta_indicador
            WHERE planta_id = base.planta_id AND indicador_id = i.id AND periodo = base.periodo
            ORDER BY CASE tipo_periodo WHEN 'DIA' THEN 1 WHEN 'MES' THEN 2
                     WHEN 'TRIMESTRE' THEN 3 WHEN 'ANO' THEN 4 ELSE 5 END, id DESC
            LIMIT 1
        ) m ON true
        """;
}

public sealed class BuscaDashboard(Leitor leitor) : IConsulta<ConsultarDashboard, DadosDashboard?>
{
    private const string Sql = $"""
        WITH ultimos AS MATERIALIZED (
            SELECT id, planta_id, periodo, delay, speed_loss, waste, oee, recalculado,
                   coalesce(nullif(kpi_json ->> 'tendencia',''), kpi_json ->> 'trend', 'ESTAVEL') AS tendencia
            FROM dashboard_snapshot WHERE planta_id = $1
            ORDER BY periodo DESC NULLS LAST, id DESC LIMIT $2
        ), catalogo AS MATERIALIZED (
            SELECT k.ordem, k.nome, i.id, i.unidade, i.meta, i.limite_verde, i.limite_amarelo
            FROM (VALUES (1, 'Delay'), (2, 'Speed Loss'), (3, 'Waste'), (4, 'OEE')) k(ordem, nome)
            LEFT JOIN LATERAL (
                SELECT id, unidade, meta, limite_verde, limite_amarelo
                FROM indicador WHERE nome = k.nome
                ORDER BY ativo DESC NULLS LAST, id LIMIT 1
            ) i ON true
        ), periodos AS (
            SELECT DISTINCT planta_id, periodo FROM ultimos
        ), leituras AS (
            SELECT {SqlIndicador.Campos}, i.nome, v.real, v.origem
            FROM periodos base CROSS JOIN catalogo i
            LEFT JOIN LATERAL (
                SELECT id, real, acumulado, override_valor, origem, payload
                FROM indicador_valor
                WHERE planta_id = base.planta_id AND periodo = base.periodo AND indicador_id = i.id
                ORDER BY id DESC LIMIT 1
            ) v ON true
            {SqlIndicador.Meta}
            ORDER BY base.periodo, i.ordem
        )
        SELECT row_to_json(painel) FROM (
            SELECT unidade AS planta,
                   ARRAY(SELECT u FROM ultimos u ORDER BY u.periodo DESC NULLS LAST, u.id DESC) AS snapshots,
                   ARRAY(SELECT l FROM leituras l) AS leituras
            FROM (SELECT id, nome, codigo FROM planta WHERE id = $1) unidade
        ) painel
        """;

    public async Task<DadosDashboard?> ExecutarAsync(ConsultarDashboard pedido, CancellationToken cancelamento)
    {
        var painel = await leitor.ObterJsonAsync<Painel>(Sql, cancelamento, Inteiro(pedido.PlantaId), Inteiro(pedido.Dias));
        if (painel is null)
            return null;

        var porPeriodo = painel.Leituras.ToLookup(l => l.Periodo);
        var snapshots = painel.Snapshots.Select(s => s.ComLeituras(porPeriodo[s.Periodo])).ToArray();
        return new DadosDashboard(painel.Planta, snapshots);
    }

    private sealed record Painel(Planta Planta, LinhaSnapshot[] Snapshots, LeituraKpi[] Leituras);

    private sealed record LinhaSnapshot(long Id, int PlantaId, DateOnly? Periodo, decimal? Delay,
        decimal? SpeedLoss, decimal? Waste, decimal? Oee, string Tendencia, bool? Recalculado)
    {
        public DadosSnapshot ComLeituras(IEnumerable<LeituraKpi> leituras) =>
            new(Id, PlantaId, Periodo, Delay, SpeedLoss, Waste, Oee, Tendencia, Recalculado,
                leituras.Select(UsarValorDoSnapshotSeNecessario).ToArray());

        // Uma medição com valor nulo continua sendo uma medição. Só a ausência do registro usa o snapshot.
        private LeituraKpi UsarValorDoSnapshotSeNecessario(LeituraKpi leitura) =>
            leitura.MedicaoId.HasValue ? leitura : leitura with
            {
                Origem = "SNAPSHOT",
                Real = leitura.Nome switch
                {
                    "Delay" => Delay,
                    "Speed Loss" => SpeedLoss,
                    "Waste" => Waste,
                    "OEE" => Oee,
                    _ => throw new InvalidOperationException($"KPI desconhecido: {leitura.Nome}")
                }
            };
    }
}
