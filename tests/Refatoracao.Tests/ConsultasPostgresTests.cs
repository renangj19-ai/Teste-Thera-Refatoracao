using System.Text.Json;

namespace Refatoracao.Tests;

[Trait("Categoria", "Integracao")]
[Trait("Banco", "Isolado")]
public class ConsultasPostgresTests(BancoIsolado banco) : IClassFixture<BancoIsolado>
{
    private static long[] Ids(JsonElement itens) =>
        itens.EnumerateArray().Select(item => item.GetProperty("id").GetInt64()).ToArray();

    private async Task<JsonElement> Listar(string rota)
    {
        var pagina = await banco.BuscarAsync(rota);
        var itens = pagina.GetProperty("itens");
        Assert.Equal(itens.GetArrayLength(), pagina.GetProperty("total").GetInt32());
        return itens;
    }

    [PostgresFact]
    public async Task HealthIndicaConexaoOperacional()
    {
        var saude = await banco.BuscarAsync("/health");
        Assert.Equal("ok", saude.GetProperty("status").GetString());
        Assert.Equal("refatoracao", saude.GetProperty("servico").GetString());
        Assert.Equal("postgres", saude.GetProperty("banco").GetString());
    }

    [PostgresFact]
    public async Task LimitesDeTurnoIncluemInicioEExcluemFim()
    {
        const string rota = "/api/reunioes?plantaId=1&turno=";
        Assert.Equal(new long[] { 1, 2 }, Ids(await Listar(rota + "A")));
        Assert.Equal(new long[] { 3, 4 }, Ids(await Listar(rota + "TARDE")));
        Assert.Equal(new long[] { 5, 6 }, Ids(await Listar(rota + "noite")));
    }

    [PostgresFact]
    public async Task PaginacaoNaoRepeteRegistrosNemPerdeFiltros()
    {
        const string rota = "/api/reunioes?plantaId=1&nivel=n1&limite=1";
        var primeira = Ids(await Listar(rota));
        Assert.Equal(1L, Assert.Single(primeira));
        var segunda = Ids(await Listar($"{rota}&aposId={primeira[0]}"));
        Assert.Equal(2L, Assert.Single(segunda));
        Assert.Empty(Ids(await Listar($"{rota}&aposId={segunda[0]}")));
    }

    [PostgresFact]
    public async Task ComandosReutilizadosMantemCursorLimiteEFiltrosIndependentes()
    {
        for (var i = 0; i < 8; i++)
        {
            var semFiltro = await Listar($"/api/reunioes?aposId={i}&limite=1");
            Assert.Equal(i < 7 ? i + 1L : 3000000000L, Assert.Single(Ids(semFiltro)));
        }

        Assert.Equal(new long[] { 3, 4 }, Ids(await Listar("/api/reunioes?nivel=N2")));
        Assert.Equal(7L, Assert.Single(Ids(await Listar("/api/reunioes?plantaId=2"))));
        Assert.Equal(new long[] { 1, 2 }, Ids(await Listar("/api/reunioes?limite=2")));
    }

    [PostgresFact]
    public async Task RelacoesMultiplasNaoMultiplicamTotais()
    {
        var item = (await Listar("/api/reunioes?limite=1"))[0];
        Assert.Equal(2, item.GetProperty("total_participantes").GetInt32());
        Assert.Equal(1, item.GetProperty("total_presentes").GetInt32());
        Assert.Equal(3, item.GetProperty("total_piaps").GetInt32());
        Assert.Equal(2, item.GetProperty("total_planos_abertos").GetInt32());
        Assert.Equal("Alfa (AL)", item.GetProperty("planta_nome").GetString());
    }

    [PostgresFact]
    public async Task ResumoComIdBigintSemVinculosRetornaColecoesVazias()
    {
        var resumo = await banco.BuscarAsync("/api/reunioes/3000000000/resumo");
        Assert.Equal(3000000000L, resumo.GetProperty("reuniao").GetProperty("id").GetInt64());
        Assert.Equal(0, resumo.GetProperty("tempo_total_pilares_segundos").GetInt32());
        foreach (var chave in new[] { "participantes", "pilares", "indicadores", "planos_acao", "piaps", "comentarios" })
            Assert.Empty(resumo.GetProperty(chave).EnumerateArray());
    }

    [PostgresFact]
    public async Task ResumoMantemTemposIndependentesEOrdenaPilaresPelaOrdemCadastrada()
    {
        var resumo = await banco.BuscarAsync("/api/reunioes/1/resumo");
        var reuniao = resumo.GetProperty("reuniao");
        Assert.Equal("Ação, prazo e dono", reuniao.GetProperty("resumo_texto").GetString());
        Assert.Equal(300, reuniao.GetProperty("campo_timer_segundos").GetInt32());
        Assert.Equal(250, resumo.GetProperty("tempo_total_pilares_segundos").GetInt32());
        Assert.Equal("Segurança", resumo.GetProperty("pilares")[0].GetProperty("descricao").GetString());
        Assert.Equal("Facilitadora", resumo.GetProperty("participantes")[1].GetProperty("papel").GetString());
        Assert.Equal("Bia", resumo.GetProperty("planos_acao")[0].GetProperty("dono").GetProperty("nome").GetString());
    }

    [PostgresFact]
    public async Task DashboardEscolheUltimaMedicaoEMetaDiariaDaPlantaEDoPeriodo()
    {
        var painel = await banco.BuscarAsync("/api/dashboard/1?dias=1");
        var snapshot = Assert.Single(painel.GetProperty("snapshots").EnumerateArray());
        Assert.Equal(2, snapshot.GetProperty("id").GetInt32());
        Assert.True(snapshot.GetProperty("recalculado").GetBoolean());
        Assert.Equal("MELHORA", snapshot.GetProperty("tendencia").GetString());
        var oee = snapshot.GetProperty("kpis")[3];
        Assert.Equal(2, oee.GetProperty("medicao_id").GetInt32());
        Assert.Equal(70m, oee.GetProperty("real").GetDecimal());
        Assert.Equal(79.5m, oee.GetProperty("valor_efetivo").GetDecimal());
        Assert.Equal(82m, oee.GetProperty("acumulado").GetDecimal());
        Assert.Equal(86.5m, oee.GetProperty("meta").GetDecimal());
        Assert.Equal("DIA", oee.GetProperty("tipo_periodo").GetString());
        Assert.Equal("AMARELO", oee.GetProperty("semaforo").GetString());
        Assert.Equal("Revisão de turno", oee.GetProperty("justificativa").GetString());

        var resumo = await banco.BuscarAsync("/api/reunioes/1/resumo");
        var historico = resumo.GetProperty("indicadores");
        Assert.Equal(new long[] { 3, 1, 2 }, Ids(historico));
        Assert.True(JsonElement.DeepEquals(oee, historico[2]));
    }

    [PostgresFact]
    public async Task FallbackDoSnapshotDistingueZeroAusenciaEMetaInvalida()
    {
        var snapshots = (await banco.BuscarAsync("/api/dashboard/1")).GetProperty("snapshots");
        Assert.Equal(new long[] { 2, 1, 3 }, Ids(snapshots));
        Assert.Equal("QUEDA", snapshots[1].GetProperty("tendencia").GetString());
        Assert.Equal("ESTAVEL", snapshots[2].GetProperty("tendencia").GetString());
        var kpis = snapshots[0].GetProperty("kpis");
        Assert.Equal(0m, kpis[0].GetProperty("valor_efetivo").GetDecimal());
        Assert.Equal(8m, kpis[0].GetProperty("meta").GetDecimal());
        Assert.Equal("PADRAO", kpis[0].GetProperty("tipo_periodo").GetString());
        Assert.Equal("SNAPSHOT", kpis[1].GetProperty("origem").GetString());
        Assert.Equal(5m, kpis[1].GetProperty("valor_efetivo").GetDecimal());
        Assert.Equal(JsonValueKind.Null, kpis[1].GetProperty("acumulado").ValueKind);
        Assert.Equal(JsonValueKind.Null, kpis[1].GetProperty("medicao_id").ValueKind);
        Assert.Equal(JsonValueKind.Null, kpis[2].GetProperty("valor_efetivo").ValueKind);
        Assert.Equal("INDEFINIDO", kpis[2].GetProperty("semaforo").GetString());
    }

    [PostgresFact]
    public async Task SnapshotsDoMesmoDiaCompartilhamMedicaoMasPreservamValoresProprios()
    {
        var painel = await banco.BuscarAsync("/api/dashboard/1?dias=2");
        var snapshots = painel.GetProperty("snapshots");
        Assert.Equal(new long[] { 2, 1 }, Ids(snapshots));
        var atual = snapshots[0].GetProperty("kpis");
        var anterior = snapshots[1].GetProperty("kpis");
        Assert.True(JsonElement.DeepEquals(atual[3], anterior[3]));
        Assert.Equal(2, anterior[3].GetProperty("medicao_id").GetInt32());
        Assert.Equal(5m, atual[1].GetProperty("real").GetDecimal());
        Assert.Equal(9m, anterior[1].GetProperty("real").GetDecimal());
        Assert.Equal(JsonValueKind.Null, atual[2].GetProperty("real").ValueKind);
        Assert.Equal(4m, anterior[2].GetProperty("real").GetDecimal());
    }

    [PostgresFact]
    public async Task MedicaoNulaMantemOrigemESnapshotSemPeriodoUsaOsPropriosValores()
    {
        var snapshots = (await banco.BuscarAsync("/api/dashboard/2")).GetProperty("snapshots");
        Assert.Equal(new long[] { 4, 5 }, Ids(snapshots));
        var medido = snapshots[0].GetProperty("kpis")[2];
        Assert.Equal("SENSOR", medido.GetProperty("origem").GetString());
        Assert.Equal(JsonValueKind.Null, medido.GetProperty("real").ValueKind);
        var semPeriodo = snapshots[1].GetProperty("kpis");
        Assert.Equal(4, semPeriodo.GetArrayLength());
        Assert.All(semPeriodo.EnumerateArray(), k =>
        {
            Assert.Equal(JsonValueKind.Null, k.GetProperty("periodo").ValueKind);
            Assert.Equal("SNAPSHOT", k.GetProperty("origem").GetString());
        });
        Assert.Equal(6m, semPeriodo[2].GetProperty("real").GetDecimal());
    }

    [PostgresFact]
    public async Task LeituraDiretaPreservaIdLongoCamposNulosEContagensVazias()
    {
        var item = Assert.Single((await Listar("/api/reunioes?aposId=7")).EnumerateArray());
        Assert.Equal(3000000000L, item.GetProperty("id").GetInt64());
        Assert.Equal("2026-05-01", item.GetProperty("data_reuniao").GetString());
        Assert.Equal("AGENDADA", item.GetProperty("status").GetString());
        foreach (var campo in new[] { "inicio", "fim", "resumo_texto" })
            Assert.Equal(JsonValueKind.Null, item.GetProperty(campo).ValueKind);
        foreach (var campo in new[] { "total_participantes", "total_presentes", "total_piaps", "total_planos_abertos" })
            Assert.Equal(0, item.GetProperty(campo).GetInt32());
    }

    [PostgresFact]
    public async Task PlantaExistenteSemMovimentoRetornaPainelVazio()
    {
        var painel = await banco.BuscarAsync("/api/dashboard/3");
        Assert.Equal("Sem movimento", painel.GetProperty("planta").GetProperty("nome").GetString());
        Assert.Empty(painel.GetProperty("snapshots").EnumerateArray());
        Assert.Empty(Ids(await Listar("/api/reunioes?plantaId=3")));
    }

    [PostgresFact]
    public async Task ComentariosRespeitamTipoIdOrdemELimiteDaListagem()
    {
        var piap = Assert.Single((await Listar("/api/piaps?top3=true&status=ABERTO")).EnumerateArray());
        Assert.Equal(new long[] { 6, 5, 4, 3, 2 }, Ids(piap.GetProperty("comentarios")));
        Assert.Equal("Bia", piap.GetProperty("comentarios")[0].GetProperty("autor").GetString());
        Assert.Equal("Ana", piap.GetProperty("criado_por").GetProperty("nome").GetString());
        Assert.Equal(new long[] { 1, 2, 3, 4 }, Ids(piap.GetProperty("escalonamentos")));
        var resumo = await banco.BuscarAsync("/api/reunioes/1/resumo");
        Assert.Equal(new long[] { 6, 5, 4, 3, 2, 1 }, Ids(resumo.GetProperty("piaps")[0].GetProperty("comentarios")));
        Assert.Equal(7L, Assert.Single(Ids(resumo.GetProperty("comentarios"))));
        Assert.Equal(8L, Assert.Single(Ids(resumo.GetProperty("planos_acao")[0].GetProperty("comentarios"))));
        Assert.Equal(9L, Assert.Single(Ids(resumo.GetProperty("planos_acao")[1].GetProperty("comentarios"))));
    }

    [PostgresFact]
    public async Task PiapsFiltramPrioridadeFalsaEPreservamRegistroSemAutor()
    {
        Assert.Equal(2L, Assert.Single(Ids(await Listar("/api/piaps?top3=nao"))));
        var piap = Assert.Single((await Listar("/api/piaps?aposId=2&limite=1")).EnumerateArray());
        Assert.Equal(3, piap.GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, piap.GetProperty("criado_por").ValueKind);
        Assert.Equal(JsonValueKind.Null, piap.GetProperty("criado_por_id").ValueKind);
        Assert.Empty(piap.GetProperty("escalonamentos").EnumerateArray());
        Assert.Empty(piap.GetProperty("comentarios").EnumerateArray());
    }

    [PostgresFact]
    public async Task TrilhaNaoAssociaAnteriorDeOutroPiapNivelIncompativelOuIdInexistente()
    {
        var etapas = await Listar("/api/escalonamentos?aposId=3&limite=4");
        Assert.Equal(new long[] { 4, 5, 6, 7 }, Ids(etapas));
        Assert.Equal(3, etapas[0].GetProperty("escalonamento_anterior").GetProperty("id").GetInt32());
        Assert.Equal("Falha", etapas[0].GetProperty("piap_resumo").GetProperty("problema").GetString());
        var invalidas = etapas.EnumerateArray().Skip(1).ToArray();
        Assert.Equal(new[] { 1, 5, 99 }, invalidas.Select(e => e.GetProperty("campo_escalonado_id").GetInt32()));
        Assert.All(invalidas, e => Assert.Equal(JsonValueKind.Null, e.GetProperty("escalonamento_anterior").ValueKind));
        Assert.Empty(Ids(await Listar("/api/escalonamentos?nivelOrigem=N1&nivelDestino=N5")));
    }

    [PostgresFact]
    public async Task CicloPreservaIdsDeAuditoriaSemApresentarVinculosValidos()
    {
        var etapas = await Listar("/api/escalonamentos?aposId=7");
        Assert.Equal(new long[] { 8, 9 }, Ids(etapas));
        Assert.Equal(9, etapas[0].GetProperty("campo_escalonado_id").GetInt32());
        Assert.Equal(8, etapas[1].GetProperty("campo_escalonado_id").GetInt32());
        Assert.All(etapas.EnumerateArray(), e =>
            Assert.Equal(JsonValueKind.Null, e.GetProperty("escalonamento_anterior").ValueKind));
    }

    [PostgresFact]
    public async Task RequisicoesConcorrentesNaoMisturamPlantasNemMetricas()
    {
        var consultas = Enumerable.Range(0, 12).Select(async i =>
        {
            var id = i % 2 + 1;
            var painel = await banco.BuscarAsync($"/api/dashboard/{id}?dias=1");
            Assert.Equal(id, painel.GetProperty("planta").GetProperty("id").GetInt32());
            var oee = painel.GetProperty("snapshots")[0].GetProperty("kpis")[3];
            Assert.Equal(id == 1 ? 79.5m : 92m, oee.GetProperty("valor_efetivo").GetDecimal());
        });
        await Task.WhenAll(consultas);
    }
}
