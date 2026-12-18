namespace Refatoracao.Application.CasosDeUso;

public sealed class ListagemPiaps(IConsulta<ListarPiaps, Piap[]> consulta, MetricasConsulta metricas)
{
    public async Task<Pagina<Piap>> ListarAsync(string? status, string? top3, long aposId, int limite, CancellationToken ct)
    {
        status = status?.Trim().ToUpperInvariant();
        if (status is not (null or "ABERTO" or "EM_ANALISE" or "EM_TRATATIVA" or "CONCLUIDO"))
            throw new FiltroInvalidoException("Status de PIAP inválido.");

        bool? prioridade = top3?.Trim().ToLowerInvariant() switch
        {
            null => null,
            "sim" or "1" or "true" => true,
            "nao" or "não" or "0" or "false" => false,
            _ => throw new FiltroInvalidoException("Informe um valor booleano em top3.")
        };

        var pedido = new ListarPiaps(status, prioridade, aposId, limite);
        var itens = await consulta.ExecutarAsync(pedido, ct);
        return new(itens, metricas.TempoMs, metricas.ConsultasSql);
    }
}
