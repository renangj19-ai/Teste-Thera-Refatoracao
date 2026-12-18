using Refatoracao.Application;

namespace Refatoracao.Tests;

[Trait("Categoria", "Unitario")]
public class AplicacaoTests
{
    private static readonly LeituraKpi Leitura = new(17, 4, "oee", "%", new DateOnly(2026, 6, 1),
        null, 81, null, null, 85, null, "MANUAL", "Medição revisada", 85, 75);

    [Fact]
    public void OverridePodeSuprirMedicaoAusenteEPreservaJustificativa()
    {
        var kpi = (Leitura with { OverrideValor = "79,5" }).Apurar();
        Assert.Null(kpi.Real);
        Assert.Equal(79.5m, kpi.ValorEfetivo);
        Assert.Equal("AMARELO", kpi.Semaforo);
        Assert.Equal(Leitura.Justificativa, kpi.Justificativa);
        Assert.Equal(Leitura.MedicaoId, kpi.Id);
        Assert.Equal(Leitura.Periodo, kpi.Periodo);
    }

    [Fact]
    public void AcumuladoNaoSubstituiValorRealAusente()
    {
        var kpi = (Leitura with { OverrideValor = "erro", MetaPadrao = null }).Apurar();
        Assert.Null(kpi.ValorEfetivo);
        Assert.Null(kpi.Meta);
        Assert.Equal("INDEFINIDO", kpi.Semaforo);
    }

    [Fact]
    public void MetaZeroEhValidaEPeriodoSemTipoUsaDia()
    {
        var kpi = (Leitura with { MetaPeriodo = "0" }).Apurar();
        Assert.Equal(0m, kpi.Meta);
        Assert.Equal("DIA", kpi.TipoPeriodo);
    }

    [Theory]
    [InlineData("Delay", 4, 8, 9, "VERMELHO")]
    [InlineData("Speed Loss", 5, 10, 10, "AMARELO")]
    [InlineData("Waste", 2.5, 5, 2.5, "VERDE")]
    public void PerdasUsamOsLimitesDoCadastro(string nome, decimal verde, decimal amarelo, decimal real, string cor)
    {
        var leitura = Leitura with { Nome = nome, LimiteVerde = verde, LimiteAmarelo = amarelo, Real = real };
        Assert.Equal(cor, leitura.Apurar().Semaforo);
    }

    [Fact]
    public void SomaPilaresIgnoraNulosESuportaTotalMaiorQueInt32()
    {
        var reuniao = new Reuniao(1, 1, null, "N1", new DateOnly(2026, 1, 1), null, null, null, null, 99, null);
        var resumo = new Resumo(reuniao, [], [], [], [], [], [], 0, 1);
        Assert.Equal(0L, resumo.TempoTotalPilaresSegundos);
        var preenchido = resumo with
        {
            Pilares = [
                new Pilar(1, "Entrega", 1, int.MaxValue, null),
                new Pilar(2, "Segurança", 2, null, null),
                new Pilar(3, "Qualidade", 3, 10, null)
            ]
        };
        Assert.Equal((long)int.MaxValue + 10, preenchido.TempoTotalPilaresSegundos);
    }

    [Fact]
    public void MetricasDeConsultasSaoIndependentes()
    {
        var primeira = new MetricasConsulta();
        var segunda = new MetricasConsulta();
        primeira.RegistrarComando();
        primeira.RegistrarComando();
        Assert.Equal(2, primeira.ConsultasSql);
        Assert.Equal(0, segunda.ConsultasSql);
    }
}
