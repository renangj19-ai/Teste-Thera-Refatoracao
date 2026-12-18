using Refatoracao.Application;
using Refatoracao.Domain;

namespace Refatoracao.Tests;

[Trait("Categoria", "Unitario")]
public class DominioTests
{
    [Theory]
    [InlineData("n1", "N1")]
    [InlineData(" N5 ", "N5")]
    [InlineData("N0", null)]
    [InlineData("2", null)]
    [InlineData("N6", null)]
    [InlineData("N01", null)]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void NivelAceitaApenasN1AteN5(string? entrada, string? esperado)
    {
        Assert.Equal(esperado is not null, Nivel.TryParse(entrada, out var nivel));
        Assert.Equal(esperado, nivel?.Codigo);
    }

    [Fact]
    public void NiveisEquivalentesTemMesmaIdentidade()
    {
        Assert.True(Nivel.TryParse(" n3 ", out var primeiro));
        Assert.True(Nivel.TryParse("N3", out var segundo));
        Assert.Equal(primeiro, segundo);
        Assert.Equal("N3", primeiro.ToString());
    }

    [Theory]
    [InlineData(" -3,25 ", -3.25)]
    [InlineData("+12.75", 12.75)]
    [InlineData("0", 0)]
    public void ConverteDecimalComSinalSemDependerDoSeparadorLocal(string texto, decimal valor) =>
        Assert.Equal(valor, Medicao.LerDecimal(texto));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("1.234,56")]
    [InlineData("1,234.56")]
    [InlineData("1e3")]
    [InlineData("75%")]
    [InlineData("79228162514264337593543950336")]
    public void DecimalInvalidoNaoSeConverteEmZero(string? texto) => Assert.Null(Medicao.LerDecimal(texto));

    [Theory]
    [InlineData(85, "VERDE")]
    [InlineData(84.99, "AMARELO")]
    [InlineData(75, "AMARELO")]
    [InlineData(74.99, "VERMELHO")]
    public void OeeMaiorMelhor(decimal valor, string cor) =>
        Assert.Equal(cor, new Faixas(85, 75, true).Classificar(valor));

    [Theory]
    [InlineData(4, "VERDE")]
    [InlineData(4.01, "AMARELO")]
    [InlineData(8, "AMARELO")]
    [InlineData(8.01, "VERMELHO")]
    public void PerdasMenoresMelhores(decimal valor, string cor) =>
        Assert.Equal(cor, new Faixas(4, 8, false).Classificar(valor));

    [Fact]
    public void NaoIndicaVerdeSemDadosConfiaveis()
    {
        Assert.Equal("INDEFINIDO", new Faixas(85, 75, true).Classificar(null));
        Assert.Equal("INDEFINIDO", new Faixas(75, 85, true).Classificar(90));
        Assert.Equal("INDEFINIDO", new Faixas(null, 8, false).Classificar(0));
        Assert.Equal("INDEFINIDO", new Faixas(4, null, false).Classificar(0));
        Assert.Equal("INDEFINIDO", new Faixas(8, 4, false).Classificar(0));
    }

    [Theory]
    [InlineData("0", 0, "VERMELHO")]
    [InlineData("75,5", 75.5, "AMARELO")]
    [InlineData("85.05", 85.05, "VERDE")]
    [InlineData("1.000,10", 90, "VERDE")]
    [InlineData("NaN", 90, "VERDE")]
    [InlineData(null, 90, "VERDE")]
    public void OverridePreservaOriginalEAplicaMetaPadraoSeInvalida(string? texto, decimal esperado, string cor)
    {
        var kpi = new LeituraKpi(1, 4, "OEE", "%", null, 90, 87, texto, "inválida", 85,
            "MES", "TESTE", null, 85, 75).Apurar();
        Assert.Equal(90, kpi.Real);
        Assert.Equal(87, kpi.Acumulado);
        Assert.Equal(esperado, kpi.ValorEfetivo);
        Assert.Equal(cor, kpi.Semaforo);
        Assert.Equal(85, kpi.Meta);
        Assert.Equal("PADRAO", kpi.TipoPeriodo);
    }

    [Fact]
    public void MetaDoPeriodoTemPrecedencia()
    {
        var kpi = new LeituraKpi(2, 1, "Delay", "%", null, 4, 3, null, "7,5", 8,
            "MES", null, null, 4, 8).Apurar();
        Assert.Equal(7.5m, kpi.Meta);
        Assert.Equal("MES", kpi.TipoPeriodo);
    }
}
