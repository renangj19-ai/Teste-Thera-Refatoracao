using Refatoracao.Application;
using Npgsql;
using static Refatoracao.Infrastructure.Parametro;

namespace Refatoracao.Infrastructure;

internal static class Projecoes
{
    // Apenas identificadores e expressões fixas do código entram nos fragmentos.
    public static string Comentarios(string tipo, string chave) => $"""
        ARRAY(
            SELECT comentario FROM (
                SELECT c.id, (SELECT nome FROM pessoa WHERE id = c.pessoa_id) AS autor,
                       c.texto, c.criado_em::text
                FROM comentario c
                WHERE c.entidade_tipo = '{tipo}' AND c.entidade_id = {chave}
                ORDER BY c.criado_em DESC NULLS LAST, c.id DESC
            ) comentario
        )
        """;

    public static string Piaps(bool recentes) => $"""
        WITH selecionados AS MATERIALIZED (
            SELECT p.id AS piap_id, c.*
            FROM anomalias p
            CROSS JOIN LATERAL (
                SELECT id, pessoa_id, texto, criado_em
                FROM comentario
                WHERE entidade_tipo = 'PIAP' AND entidade_id = p.id
                ORDER BY criado_em DESC NULLS LAST, id DESC
                {(recentes ? "LIMIT 5" : "")}
            ) c
        ), comentarios_piap AS (
            SELECT c.piap_id, array_agg(comentario ORDER BY c.criado_em DESC NULLS LAST, c.id DESC) AS itens
            FROM selecionados c
            LEFT JOIN pessoa a ON a.id = c.pessoa_id
            CROSS JOIN LATERAL (SELECT c.id, a.nome AS autor, c.texto, c.criado_em::text) comentario
            GROUP BY c.piap_id
        )
        SELECT p.id, p.planta_id, p.reuniao_id, autor AS criado_por, p.problema, p.impacto,
               p.acao_imediata, p.top3, p.go_and_see, p.suporte_solicitado, p.status, p.criado_em::text,
               ARRAY(
                   SELECT etapa FROM (
                       SELECT e.id, e.nivel_origem, e.nivel_destino, e.campo_escalonado_id,
                              e.motivo, e.criado_em::text
                       FROM escalonamento e WHERE e.piap_id = p.id
                       ORDER BY e.nivel_origem, e.id
                   ) etapa
               ) AS escalonamentos,
               coalesce(cp.itens, ARRAY[]::record[]) AS comentarios
        FROM anomalias p
        LEFT JOIN comentarios_piap cp ON cp.piap_id = p.id
        LEFT JOIN (SELECT id, nome, cargo FROM pessoa) autor ON autor.id = p.criado_por
        ORDER BY p.id
        """;
}

public sealed class BuscaPiaps(Leitor leitor) : IConsulta<ListarPiaps, Piap[]>
{
    private const string Filtros = "AND ($3 IS NULL OR upper(status) = $3) AND ($4 IS NULL OR top3 = $4)";

    private static readonly SqlPaginado Sql = new(filtros => $"""
        WITH anomalias AS (
            SELECT * FROM piap
            WHERE id > $1 {filtros}
            ORDER BY id LIMIT $2
        )
        SELECT row_to_json(item) FROM ({Projecoes.Piaps(recentes: true)}) item ORDER BY item.id
        """, Filtros);

    public Task<Piap[]> ExecutarAsync(ListarPiaps pedido, CancellationToken cancelamento) =>
        leitor.ListarAsync(Sql, Leitor.LerJson<Piap>, pedido.AposId, pedido.Limite, cancelamento,
            Texto(pedido.Status), Booleano(pedido.Top3));
}

public sealed class BuscaEscalonamentos(Leitor leitor) : IConsulta<ListarEscalonamentos, Escalonamento[]>
{
    private const string Filtros = "AND ($3 IS NULL OR nivel_origem = $3) AND ($4 IS NULL OR nivel_destino = $4)";

    private static readonly SqlPaginado Sql = new(filtros => $"""
        WITH pagina AS (
            SELECT id, piap_id, nivel_origem, nivel_destino, campo_escalonado_id, motivo, criado_em
            FROM escalonamento
            WHERE id > $1 {filtros}
            ORDER BY id LIMIT $2
        )
        SELECT e.id, e.piap_id, e.nivel_origem, e.nivel_destino, e.campo_escalonado_id,
               e.motivo, e.criado_em::text, a.id, a.nivel_origem, a.nivel_destino,
               p.id, p.problema, p.status, p.planta_id
        FROM pagina e
        LEFT JOIN escalonamento a ON a.id = e.campo_escalonado_id AND a.piap_id = e.piap_id
        LEFT JOIN piap p ON p.id = e.piap_id
        ORDER BY e.id
        """, Filtros);

    public Task<Escalonamento[]> ExecutarAsync(ListarEscalonamentos pedido, CancellationToken cancelamento) =>
        leitor.ListarAsync(Sql, Mapear, pedido.AposId, pedido.Limite, cancelamento,
            Texto(pedido.Origem?.Codigo), Texto(pedido.Destino?.Codigo));

    private static Escalonamento Mapear(NpgsqlDataReader r) =>
        new(r.GetInt64(0), r.GetFieldValue<long?>(1), r.TextoOuNulo(2), r.TextoOuNulo(3),
            r.GetFieldValue<long?>(4),
            r.IsDBNull(7) ? null : new Anterior(r.GetInt64(7), r.TextoOuNulo(8), r.TextoOuNulo(9)),
            r.TextoOuNulo(5), r.TextoOuNulo(6),
            r.IsDBNull(10) ? null : new ResumoPiap(r.TextoOuNulo(11), r.TextoOuNulo(12), r.GetFieldValue<int?>(13)));
}
