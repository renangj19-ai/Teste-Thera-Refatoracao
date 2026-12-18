using System.Globalization;

namespace Refatoracao.Domain;

public readonly record struct Faixas(decimal? Verde, decimal? Amarelo, bool MaiorMelhor)
{
    public string Classificar(decimal? valor)
    {
        if (valor is null || Verde is null || Amarelo is null ||
            (MaiorMelhor ? Verde < Amarelo : Verde > Amarelo))
            return "INDEFINIDO";

        if (MaiorMelhor ? valor >= Verde : valor <= Verde)
            return "VERDE";

        return (MaiorMelhor ? valor >= Amarelo : valor <= Amarelo) ? "AMARELO" : "VERMELHO";
    }
}

public sealed record Medicao(decimal? Real, decimal? OverrideValor, decimal? Acumulado)
{
    public decimal? ValorEfetivo => OverrideValor ?? Real;

    // Os campos textuais legados aceitam ponto ou vírgula decimal, sem milhar.
    public static decimal? LerDecimal(string? texto)
    {
        const NumberStyles estilo = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(texto?.Trim().Replace(',', '.'), estilo, CultureInfo.InvariantCulture,
            out var valor) ? valor : null;
    }
}
