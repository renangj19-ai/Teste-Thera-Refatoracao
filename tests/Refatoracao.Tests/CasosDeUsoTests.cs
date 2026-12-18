using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Refatoracao.Domain;

namespace Refatoracao.Tests;

[Trait("Categoria", "Unitario")]
public class CasosDeUsoTests
{
    [Fact]
    public async Task TurnoInvalidoNaoExecutaConsulta()
    {
        var leitura = new Consulta<ListarReunioes, ItemReuniao[]>([]);
        var caso = new ListagemReunioes(leitura, new());
        await Assert.ThrowsAsync<FiltroInvalidoException>(() =>
            caso.ListarAsync(1, null, "D", 0, 12, default));
        Assert.Empty(leitura.Pedidos);
    }

    [Theory]
    [InlineData("INVALIDO", null)]
    [InlineData("ABERTO", "talvez")]
    public async Task FiltroInvalidoDePiapNaoExecutaConsulta(string status, string? top3)
    {
        var leitura = new Consulta<ListarPiaps, Piap[]>([]);
        var caso = new ListagemPiaps(leitura, new());
        await Assert.ThrowsAsync<FiltroInvalidoException>(() =>
            caso.ListarAsync(status, top3, 0, 12, default));
        Assert.Empty(leitura.Pedidos);
    }

    [Fact]
    public async Task ResumoEPainelAplicamMesmaRegraAoMesmoIndicador()
    {
        var data = new DateOnly(2026, 6, 1);
        var planta = new Planta(1, "Alfa", "AL");
        var reuniao = new Reuniao(12, 1, planta, "N1", data, null, null, null, "CONCLUIDA", 90, null);
        var leitura = new LeituraKpi(4, 4, "OEE", "%", data, 82, 80, "74,5", "86", 85,
            "DIA", "MANUAL", "Ajuste", 85, 75);
        var snapshot = new DadosSnapshot(8, 1, data, 2, 1, 3, 82, "QUEDA", false, [leitura]);
        var origemPainel = new Consulta<ConsultarDashboard, DadosDashboard?>(new(planta, [snapshot]));
        var origemResumo = new Consulta<ResumirReuniao, DadosResumo?>(new(reuniao, [], [], [leitura], [], [], []));
        using var cancelamento = new CancellationTokenSource();

        var painel = await new DashboardPlanta(origemPainel, new()).ObterAsync(1, 3, cancelamento.Token);
        var resumo = await new ResumoReuniao(origemResumo, new()).ObterAsync(12, cancelamento.Token);

        Assert.NotNull(painel);
        Assert.NotNull(resumo);
        var kpi = Assert.Single(Assert.Single(painel.Snapshots).Kpis);
        Assert.Equal(kpi, Assert.Single(resumo.Indicadores));
        Assert.Equal(74.5m, kpi.ValorEfetivo);
        Assert.Equal(86m, kpi.Meta);
        Assert.Equal("VERMELHO", kpi.Semaforo);
        Assert.Equal(cancelamento.Token, origemPainel.Token);
        Assert.Equal(cancelamento.Token, origemResumo.Token);
    }

    [Theory]
    [InlineData("N1", "N2", true)]
    [InlineData("N2", "N2", false)]
    [InlineData("N3", "N2", false)]
    [InlineData("N5", "N6", false)]
    [InlineData(null, "N3", false)]
    public void EscalonamentoExigeSubidaEntreNiveisValidos(string? origem, string destino, bool esperado) =>
        Assert.Equal(esperado, Nivel.EhSubida(origem, destino));
}
