using Refatoracao.Domain;

namespace Refatoracao.Application.CasosDeUso;

public sealed class TrilhaEscalonamentos(
    IConsulta<ListarEscalonamentos, Escalonamento[]> consulta, MetricasConsulta metricas)
{
    public async Task<Pagina<Escalonamento>> ListarAsync(Nivel? origem, Nivel? destino,
        long aposId, int limite, CancellationToken ct)
    {
        var pedido = new ListarEscalonamentos(origem, destino, aposId, limite);
        var itens = await consulta.ExecutarAsync(pedido, ct);
        var trilha = Array.ConvertAll(itens, ValidarVinculo);
        return new(trilha, metricas.TempoMs, metricas.ConsultasSql);
    }

    private static Escalonamento ValidarVinculo(Escalonamento etapa)
    {
        var anterior = etapa.EscalonamentoAnterior;
        if (anterior is null)
            return etapa;

        // Uma sequência estritamente ascendente não pode fechar um ciclo.
        var valido = etapa.CampoEscalonadoId == anterior.Id && etapa.Id != anterior.Id
            && anterior.NivelDestino == etapa.NivelOrigem
            && Nivel.EhSubida(anterior.NivelOrigem, anterior.NivelDestino)
            && Nivel.EhSubida(etapa.NivelOrigem, etapa.NivelDestino);
        return valido ? etapa : etapa with { EscalonamentoAnterior = null };
    }
}
