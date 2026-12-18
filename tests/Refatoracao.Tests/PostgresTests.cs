using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Refatoracao.Tests;

public sealed class BancoFactAttribute : FactAttribute
{
    public BancoFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TESTAR_POSTGRES") != "1")
            Skip = "Ative TESTAR_POSTGRES=1 após a carga de demonstração.";
    }
}

[Trait("Categoria", "Integracao")]
[Trait("Banco", "Demonstracao")]
public class PostgresTests(WebApplicationFactory<Program> app) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _cliente = app.CreateClient();
    private readonly NpgsqlDataSource _banco = app.Services.GetRequiredService<NpgsqlDataSource>();

    private async Task<JsonElement> Buscar(string rota)
    {
        var resposta = await _cliente.GetAsync(rota);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{rota} {resposta.StatusCode} {corpo}");
        var json = JsonSerializer.Deserialize<JsonElement>(corpo);
        if (rota != "/health")
            Assert.Equal(1, json.GetProperty("consultas_sql").GetInt32());
        return json;
    }

    [BancoFact]
    public async Task SaudeERecursosAusentes()
    {
        Assert.Equal("ok", (await Buscar("/health")).GetProperty("status").GetString());
        foreach (var rota in new[] { "/api/dashboard/2147483647", "/api/reunioes/9223372036854775807/resumo" })
            Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync(rota)).StatusCode);
    }

    [BancoFact]
    public async Task ReunioesFiltramEPaginam()
    {
        var pagina = await Buscar("/api/reunioes?plantaId=1&nivel=n1&turno=MANHA&aposId=10&limite=4");
        Assert.Equal(4, pagina.GetProperty("total").GetInt32());
        foreach (var item in pagina.GetProperty("itens").EnumerateArray())
        {
            Assert.Equal("N1", item.GetProperty("nivel").GetString());
            Assert.Equal(1, item.GetProperty("planta_id").GetInt32());
            Assert.True(item.GetProperty("id").GetInt64() > 10);
            Assert.Equal(4, item.GetProperty("total_participantes").GetInt32());
        }
    }

    [BancoFact]
    public async Task ResumoConfereComListagem()
    {
        var item = (await Buscar("/api/reunioes")).GetProperty("itens")[1];
        var resumo = await Buscar("/api/reunioes/2/resumo");
        Assert.Equal(2, resumo.GetProperty("reuniao").GetProperty("id").GetInt32());
        var presentes = resumo.GetProperty("participantes").EnumerateArray().Count(p => p.GetProperty("presente").GetBoolean());
        Assert.Equal(item.GetProperty("total_presentes").GetInt32(), presentes);
        var pilares = resumo.GetProperty("pilares").EnumerateArray().ToArray();
        Assert.Equal(Enumerable.Range(1, 6), pilares.Select(p => p.GetProperty("ordem").GetInt32()));
        Assert.Equal(pilares.Sum(p => p.GetProperty("timer_segundos").GetInt32()),
            resumo.GetProperty("tempo_total_pilares_segundos").GetInt32());
        Assert.NotEmpty(resumo.GetProperty("indicadores").EnumerateArray());
        Assert.NotEmpty(resumo.GetProperty("planos_acao")[0].GetProperty("dono").GetProperty("nome").GetString()!);
        Assert.Equal(item.GetProperty("total_piaps").GetInt32(), resumo.GetProperty("piaps").GetArrayLength());
        Assert.Equal(JsonValueKind.Array, resumo.GetProperty("comentarios").ValueKind);
    }

    [BancoFact]
    public async Task PlanoTrazApenasComentariosVinculadosAoProprioId()
    {
        const string sql = """
            SELECT p.reuniao_id, p.id, array_agg(c.id ORDER BY c.criado_em DESC NULLS LAST, c.id DESC)
            FROM plano_acao p JOIN comentario c ON c.entidade_tipo = 'PLANO' AND c.entidade_id = p.id
            WHERE p.id > 180
            GROUP BY p.id ORDER BY p.id LIMIT 1
            """;
        await using var cmd = _banco.CreateCommand(sql);
        await using var leitor = await cmd.ExecuteReaderAsync();
        Assert.True(await leitor.ReadAsync());
        var reuniao = leitor.GetInt64(0);
        var id = leitor.GetInt64(1);
        var esperados = leitor.GetFieldValue<long[]>(2);
        await leitor.CloseAsync();

        var resumo = await Buscar($"/api/reunioes/{reuniao}/resumo");
        var plano = resumo.GetProperty("planos_acao").EnumerateArray().Single(p => p.GetProperty("id").GetInt64() == id);
        Assert.Equal(esperados, plano.GetProperty("comentarios").EnumerateArray().Select(c => c.GetProperty("id").GetInt64()));
    }

    [BancoFact]
    public async Task PlanosCanceladosEConcluidosNaoContamComoAbertos()
    {
        var itens = (await Buscar("/api/reunioes?limite=100")).GetProperty("itens").EnumerateArray().ToArray();
        await using var cmd = _banco.CreateCommand("""
            SELECT reuniao_id, count(*) FILTER (WHERE NOT concluido AND status IN ('EM_ANDAMENTO','NAO_INICIADO'))
            FROM plano_acao WHERE reuniao_id <= 100 GROUP BY reuniao_id
            """);
        var abertos = new Dictionary<long, int>();
        await using var leitor = await cmd.ExecuteReaderAsync();
        while (await leitor.ReadAsync())
            abertos.Add(leitor.GetInt64(0), (int)leitor.GetInt64(1));
        foreach (var item in itens)
            Assert.Equal(abertos.GetValueOrDefault(item.GetProperty("id").GetInt64()), item.GetProperty("total_planos_abertos").GetInt32());
    }

    [BancoFact]
    public async Task DashboardContemQuatroKpisPorSnapshot()
    {
        var painel = await Buscar("/api/dashboard/1?dias=30");
        Assert.Equal(30, painel.GetProperty("snapshots").GetArrayLength());
        foreach (var snapshot in painel.GetProperty("snapshots").EnumerateArray())
        {
            var kpis = snapshot.GetProperty("kpis").EnumerateArray().ToArray();
            Assert.Equal(new[] { "Delay", "Speed Loss", "Waste", "OEE" },
                kpis.Select(k => k.GetProperty("nome").GetString()));
            foreach (var kpi in kpis)
            {
                var ajuste = kpi.GetProperty("override_valor");
                var efetivo = ajuste.ValueKind == JsonValueKind.Null ? kpi.GetProperty("real") : ajuste;
                Assert.Equal(efetivo.GetDecimal(), kpi.GetProperty("valor_efetivo").GetDecimal());
                Assert.Equal(JsonValueKind.Number, kpi.GetProperty("meta").ValueKind);
                Assert.NotEqual("INDEFINIDO", kpi.GetProperty("semaforo").GetString());
            }
        }
    }

    [BancoFact]
    public async Task PiapsIncluemAutorComentariosECadeia()
    {
        var pagina = await Buscar("/api/piaps?status=aberto&top3=sim");
        Assert.Equal(12, pagina.GetProperty("total").GetInt32());
        foreach (var piap in pagina.GetProperty("itens").EnumerateArray())
        {
            Assert.True(piap.GetProperty("top3").GetBoolean());
            Assert.Equal("ABERTO", piap.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Object, piap.GetProperty("criado_por").ValueKind);
            Assert.InRange(piap.GetProperty("comentarios").GetArrayLength(), 0, 5);
            long? anterior = null;
            foreach (var etapa in piap.GetProperty("escalonamentos").EnumerateArray())
            {
                Assert.Equal(anterior, etapa.GetProperty("campo_escalonado_id").Deserialize<long?>());
                anterior = etapa.GetProperty("id").GetInt64();
            }
        }
    }

    [BancoFact]
    public async Task TrilhaVinculaEventoAnterior()
    {
        var pagina = await Buscar("/api/escalonamentos?nivelOrigem=N4&nivelDestino=N5&limite=50");
        var itens = pagina.GetProperty("itens").EnumerateArray().ToArray();
        Assert.Contains(itens, e => e.GetProperty("campo_escalonado_id").ValueKind == JsonValueKind.Number);
        foreach (var item in itens)
        {
            Assert.Equal("N5", item.GetProperty("nivel_destino").GetString());
            Assert.Equal(JsonValueKind.Object, item.GetProperty("piap_resumo").ValueKind);
            var anterior = item.GetProperty("escalonamento_anterior");
            if (item.GetProperty("campo_escalonado_id").ValueKind == JsonValueKind.Number)
                Assert.Equal(item.GetProperty("campo_escalonado_id").GetInt64(), anterior.GetProperty("id").GetInt64());
            else
                Assert.Equal(JsonValueKind.Null, anterior.ValueKind);
        }
    }
}
