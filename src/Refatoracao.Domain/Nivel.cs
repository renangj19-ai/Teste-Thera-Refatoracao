using System.Diagnostics.CodeAnalysis;

namespace Refatoracao.Domain;

public sealed record Nivel
{
    public string Codigo { get; }

    private Nivel(string codigo) => Codigo = codigo;

    public static bool TryParse(string? texto, [NotNullWhen(true)] out Nivel? nivel)
    {
        var codigo = texto?.Trim().ToUpperInvariant();
        nivel = codigo is ['N', >= '1' and <= '5'] ? new Nivel(codigo) : null;
        return nivel is not null;
    }

    public static bool EhSubida(string? origem, string? destino) =>
        TryParse(origem, out var de) && TryParse(destino, out var para) && de.Codigo[1] < para.Codigo[1];

    public override string ToString() => Codigo;
}
