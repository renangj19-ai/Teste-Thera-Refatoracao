using Refatoracao.Api.Controllers;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Refatoracao.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Tests;

[Trait("Categoria", "Unitario")]
public class ControllersTests
{
    private sealed class Banco(Func<CancellationToken, Task<bool>> verificar) : IDisponibilidade
    {
        public Task<bool> VerificarAsync(CancellationToken cancelamento) => verificar(cancelamento);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" manhã ", "A")]
    [InlineData("MANHA", "A")]
    [InlineData("tarde", "B")]
    [InlineData("noite", "C")]
    public async Task ReunioesNormalizamTurnoEEncaminhamFiltros(string? turno, string? codigo)
    {
        var consulta = new Consulta<ListarReunioes, ItemReuniao[]>([]);
        var resumo = new Consulta<ResumirReuniao, DadosResumo?>(null);
        var controller = new ReunioesController(new ListagemReunioes(consulta, new()), new ResumoReuniao(resumo, new()));
        Assert.True(Nivel.TryParse("n2", out var nivel));
        using var cancelamento = new CancellationTokenSource();

        var resposta = await controller.Listar(5, nivel, turno, cancelamento.Token, 42, 8);

        Assert.IsType<OkObjectResult>(resposta.Result);
        Assert.Empty(resumo.Pedidos);
        Assert.Equal(new ListarReunioes(5, nivel, codigo, 42, 8), Assert.Single(consulta.Pedidos));
        Assert.Equal(cancelamento.Token, consulta.Token);
    }

    [Fact]
    public async Task ResumoPreservaIdentificadorLongoAoBuscarReuniaoInexistente()
    {
        var consulta = new Consulta<ResumirReuniao, DadosResumo?>(null);
        var lista = new Consulta<ListarReunioes, ItemReuniao[]>([]);
        var controller = new ReunioesController(new ListagemReunioes(lista, new()), new ResumoReuniao(consulta, new()));
        Assert.IsType<NotFoundObjectResult>((await controller.Resumir(long.MaxValue, default)).Result);
        Assert.Empty(lista.Pedidos);
        Assert.Equal(long.MaxValue, Assert.Single(consulta.Pedidos).Id);
    }

    [Fact]
    public async Task DashboardSolicitaDezSnapshotsPorPadrao()
    {
        var consulta = new Consulta<ConsultarDashboard, DadosDashboard?>(null);
        var controller = new DashboardController(new DashboardPlanta(consulta, new()));
        Assert.IsType<NotFoundObjectResult>((await controller.Obter(7, default)).Result);
        Assert.Equal(new ConsultarDashboard(7, 10), Assert.Single(consulta.Pedidos));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" SIM ", true)]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("não", false)]
    [InlineData("nao", false)]
    [InlineData("0", false)]
    [InlineData("FALSE", false)]
    public async Task PiapsDistinguemPrioridadeAusenteDeFalsa(string? texto, bool? esperado)
    {
        var consulta = new Consulta<ListarPiaps, Piap[]>([]);
        var controller = new PiapsController(new ListagemPiaps(consulta, new()));
        Assert.IsType<OkObjectResult>((await controller.Listar(" em_analise ", texto, default)).Result);
        Assert.Equal(new ListarPiaps("EM_ANALISE", esperado, 0, 12), Assert.Single(consulta.Pedidos));
    }

    [Fact]
    public async Task EscalonamentosPreservamOrigemDestinoECursor()
    {
        var consulta = new Consulta<ListarEscalonamentos, Escalonamento[]>([]);
        var controller = new EscalonamentosController(new TrilhaEscalonamentos(consulta, new()));
        Assert.True(Nivel.TryParse("N3", out var origem));
        Assert.True(Nivel.TryParse("N4", out var destino));
        await controller.Listar(origem, destino, default, 123);
        Assert.Equal(new ListarEscalonamentos(origem, destino, 123, 15), Assert.Single(consulta.Pedidos));
    }

    [Fact]
    public async Task HealthRetorna503QuandoSondaRetornaFalso()
    {
        var controller = new HealthController(new VerificarSaude(new Banco(_ => Task.FromResult(false))));
        var resposta = Assert.IsType<ObjectResult>((await controller.Verificar(default)).Result);
        Assert.Equal(503, resposta.StatusCode);
    }

    [Fact]
    public async Task HealthPropagaCancelamentoDoCliente()
    {
        var controller = new HealthController(new VerificarSaude(new Banco(Task.FromCanceled<bool>)));
        var token = new CancellationToken(canceled: true);
        var erro = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.Verificar(token));
        Assert.Equal(token, erro.CancellationToken);
    }
}
