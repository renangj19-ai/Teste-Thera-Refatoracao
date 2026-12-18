using Refatoracao.Application;
using Npgsql;
using static Refatoracao.Infrastructure.Parametro;

namespace Refatoracao.Infrastructure;

public sealed class BuscaReunioes(Leitor leitor) : IConsulta<ListarReunioes, ItemReuniao[]>
{
    private const string Filtros = """
        AND ($3 IS NULL OR planta_id = $3)
        AND ($4 IS NULL OR nivel = $4)
        AND ($5 IS NULL OR CASE
              WHEN inicio::time >= '06:00' AND inicio::time < '14:00' THEN 'A'
              WHEN inicio::time >= '14:00' AND inicio::time < '22:00' THEN 'B'
              WHEN inicio IS NOT NULL THEN 'C'
            END = $5)
        """;

    private static readonly SqlPaginado Sql = new(filtros => $"""
        WITH pagina AS (
            SELECT id, planta_id, nivel, data_reuniao, dia_semana, inicio, fim, status,
                   campo_timer_segundos, resumo_texto
            FROM reuniao
            WHERE id > $1 {filtros}
            ORDER BY id LIMIT $2
        )
        SELECT r.id, r.planta_id, p.nome || ' (' || p.codigo || ')' AS planta_nome,
               r.nivel, r.data_reuniao, r.dia_semana, r.inicio::text, r.fim::text, r.status,
               r.campo_timer_segundos, r.resumo_texto, u.total_participantes, u.total_presentes,
               (SELECT count(*)::int FROM piap WHERE reuniao_id = r.id) AS total_piaps,
               (SELECT count(*)::int FROM plano_acao WHERE reuniao_id = r.id
                   AND concluido IS NOT TRUE
                   AND upper(coalesce(status, '')) NOT IN ('CONCLUIDO', 'CANCELADO')) AS total_planos_abertos
        FROM pagina r
        LEFT JOIN planta p ON p.id = r.planta_id
        CROSS JOIN LATERAL (
            SELECT count(*)::int AS total_participantes, (count(*) FILTER (WHERE presente))::int AS total_presentes
            FROM reuniao_usuario WHERE reuniao_id = r.id
        ) u
        ORDER BY r.id
        """, Filtros);

    public Task<ItemReuniao[]> ExecutarAsync(ListarReunioes pedido, CancellationToken cancelamento) =>
        leitor.ListarAsync(Sql, Mapear, pedido.AposId, pedido.Limite, cancelamento,
            Inteiro(pedido.PlantaId), Texto(pedido.Nivel?.Codigo), Texto(pedido.Turno));

    private static ItemReuniao Mapear(NpgsqlDataReader r) =>
        new(r.GetInt64(0), r.GetFieldValue<int?>(1), r.TextoOuNulo(2), r.GetString(3),
            r.GetFieldValue<DateOnly>(4), r.TextoOuNulo(5), r.TextoOuNulo(6), r.TextoOuNulo(7),
            r.TextoOuNulo(8), r.GetFieldValue<int?>(9), r.TextoOuNulo(10),
            r.GetInt32(11), r.GetInt32(12), r.GetInt32(13), r.GetInt32(14));
}
