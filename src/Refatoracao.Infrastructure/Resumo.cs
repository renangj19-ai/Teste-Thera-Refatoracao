using Refatoracao.Application;
using static Refatoracao.Infrastructure.Parametro;

namespace Refatoracao.Infrastructure;

public sealed class BuscaResumo(Leitor leitor) : IConsulta<ResumirReuniao, DadosResumo?>
{
    private const string Participantes = """
        SELECT u.pessoa_id, p.nome, p.email, p.cargo, u.presente, u.papel
        FROM reuniao_usuario u JOIN pessoa p ON p.id = u.pessoa_id
        WHERE u.reuniao_id = $1 ORDER BY u.pessoa_id
        """;

    private const string Pilares = """
        SELECT rp.pilar_id, p.descricao, p.ordem, rp.timer_segundos, rp.observacao
        FROM reuniao_pilar rp JOIN pilar p ON p.id = rp.pilar_id
        WHERE rp.reuniao_id = $1 ORDER BY p.ordem, p.id
        """;

    private const string Indicadores = $"""
        SELECT {SqlIndicador.Campos}, i.nome, v.real, v.origem
        FROM indicador_valor v JOIN indicador i ON i.id = v.indicador_id
        CROSS JOIN LATERAL (SELECT v.planta_id, v.periodo) base
        {SqlIndicador.Meta}
        WHERE v.reuniao_id = $1 ORDER BY i.id, v.id
        """;

    private static readonly string Planos = $"""
        SELECT a.id, dono, a.descricao, a.prazo, a.status, a.semaforo, a.concluido,
               {Projecoes.Comentarios("PLANO", "a.id")} AS comentarios
        FROM plano_acao a LEFT JOIN (SELECT id, nome, cargo FROM pessoa) dono ON dono.id = a.dono_id
        WHERE a.reuniao_id = $1 ORDER BY a.id
        """;

    private static readonly string Sql = $"""
        WITH anomalias AS (SELECT * FROM piap WHERE reuniao_id = $1)
        SELECT row_to_json(documento) FROM (
            SELECT reuniao,
                ARRAY(SELECT usuario FROM ({Participantes}) usuario) AS participantes,
                ARRAY(SELECT pilar FROM ({Pilares}) pilar) AS pilares,
                ARRAY(SELECT kpi FROM ({Indicadores}) kpi) AS indicadores,
                ARRAY(SELECT plano FROM ({Planos}) plano) AS planos_acao,
                ARRAY(SELECT piap FROM ({Projecoes.Piaps(recentes: false)}) piap) AS piaps,
                {Projecoes.Comentarios("REUNIAO", "$1")} AS comentarios
            FROM (
                SELECT r.id, r.planta_id, planta, r.nivel, r.data_reuniao, r.dia_semana,
                       r.inicio::text, r.fim::text, r.status, r.campo_timer_segundos, r.resumo_texto
                FROM reuniao r LEFT JOIN (SELECT id, nome, codigo FROM planta) planta ON planta.id = r.planta_id
                WHERE r.id = $1
            ) reuniao
        ) documento
        """;

    public Task<DadosResumo?> ExecutarAsync(ResumirReuniao pedido, CancellationToken cancelamento) =>
        leitor.ObterJsonAsync<DadosResumo>(Sql, cancelamento, Longo(pedido.Id));
}
