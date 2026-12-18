using Refatoracao.Domain;

namespace Refatoracao.Application.CasosDeUso;

public sealed class ListagemReunioes(IConsulta<ListarReunioes, ItemReuniao[]> consulta, MetricasConsulta metricas)
{
    public async Task<Pagina<ItemReuniao>> ListarAsync(int? plantaId, Nivel? nivel, string? turno,
        long aposId, int limite, CancellationToken ct)
    {
        var codigo = turno?.Trim().ToUpperInvariant() switch
        {
            null => null,
            "A" or "MANHA" or "MANHÃ" => "A",
            "B" or "TARDE" => "B",
            "C" or "NOITE" => "C",
            _ => throw new FiltroInvalidoException("Informe A, B ou C.")
        };

        var pedido = new ListarReunioes(plantaId, nivel, codigo, aposId, limite);
        var itens = await consulta.ExecutarAsync(pedido, ct);
        return new(itens, metricas.TempoMs, metricas.ConsultasSql);
    }
}
