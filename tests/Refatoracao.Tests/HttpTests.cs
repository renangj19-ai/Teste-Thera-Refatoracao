using System.Net;
using System.Text.Json;
using Refatoracao.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Refatoracao.Tests;

[Trait("Categoria", "Integracao")]
[Trait("Banco", "SemBanco")]
public class HttpTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _cliente;
    private readonly WebApplicationFactory<Program> _app;

    public HttpTests(WebApplicationFactory<Program> app)
    {
        _app = app;
        _cliente = app.WithWebHostBuilder(web => web.UseSetting("ConnectionStrings:Postgres",
            "Host=127.0.0.1;Port=1;Database=falha;Username=teste;Password=nao-expor;Timeout=1")).CreateClient();
    }

    private sealed class ConsultaComFalha : IConsulta<ListarReunioes, ItemReuniao[]>
    {
        public Task<ItemReuniao[]> ExecutarAsync(ListarReunioes pedido, CancellationToken cancelamento) =>
            throw new InvalidOperationException("Detalhe interno da consulta");
    }

    [Fact]
    public async Task RaizListaRotasMesmoComBancoIndisponivel()
    {
        using var resposta = await _cliente.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var inicio = JsonSerializer.Deserialize<JsonElement>(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("refatoracao", inicio.GetProperty("servico").GetString());
        var rotas = inicio.GetProperty("rotas").EnumerateArray().Select(r => r.GetString()).ToArray();
        Assert.Contains("/health", rotas);
        Assert.Contains("/api/reunioes", rotas);
    }

    [Fact]
    public async Task FalhaInesperadaRetornaProblemDetailsSemExporExcecao()
    {
        await using var app = _app.WithWebHostBuilder(web => web.ConfigureServices(servicos =>
            servicos.AddScoped<IConsulta<ListarReunioes, ItemReuniao[]>, ConsultaComFalha>()));
        using var cliente = app.CreateClient();
        using var resposta = await cliente.GetAsync("/api/reunioes");
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Detalhe interno da consulta", corpo);
        Assert.DoesNotContain("InvalidOperationException", corpo);
        Assert.Equal(500, JsonSerializer.Deserialize<JsonElement>(corpo).GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("/api/reunioes?plantaId=abc")]
    [InlineData("/api/reunioes?plantaId=0")]
    [InlineData("/api/reunioes?nivel=N6")]
    [InlineData("/api/reunioes?turno=D")]
    [InlineData("/api/reunioes?limite=101")]
    [InlineData("/api/reunioes?aposId=-1")]
    [InlineData("/api/reunioes/0/resumo")]
    [InlineData("/api/dashboard/9999999999999")]
    [InlineData("/api/dashboard/1?dias=31")]
    [InlineData("/api/piaps?top3=talvez")]
    [InlineData("/api/piaps?status=XXX")]
    [InlineData("/api/escalonamentos?nivelDestino=N0")]
    [InlineData("/api/escalonamentos?nivelOrigem=1")]
    [InlineData("/api/escalonamentos?aposId=-2")]
    [InlineData("/api/escalonamentos?limite=0")]
    [InlineData("/api/piaps?aposId=-1")]
    [InlineData("/api/piaps?limite=101")]
    [InlineData("/api/dashboard/0")]
    [InlineData("/api/dashboard/1?dias=0")]
    [InlineData("/api/reunioes/9223372036854775808/resumo")]
    [InlineData("/api/reunioes?limite=0")]
    [InlineData("/api/reunioes?nivel=N1%27%20OR%201%3D1")]
    public async Task RejeitaEntradaInvalidaAntesDeConsultarBanco(string rota) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _cliente.GetAsync(rota)).StatusCode);

    [Fact]
    public async Task BancoIndisponivelNaoExpoeDetalhes()
    {
        foreach (var rota in new[] { "/health", "/api/reunioes" })
        {
            var resposta = await _cliente.GetAsync(rota);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
            var corpo = await resposta.Content.ReadAsStringAsync();
            Assert.DoesNotContain("127.0.0.1", corpo);
            Assert.DoesNotContain("nao-expor", corpo);
            Assert.DoesNotContain("Npgsql", corpo);
        }
    }

    [Fact]
    public async Task RoteamentoExigeCaminhoExatoEMetodoGet()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync("/api/dashboard/1/extra")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _cliente.PostAsync("/api/reunioes", null)).StatusCode);
    }
}
