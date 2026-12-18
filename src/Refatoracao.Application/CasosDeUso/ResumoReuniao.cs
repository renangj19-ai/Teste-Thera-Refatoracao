namespace Refatoracao.Application.CasosDeUso;

public sealed class ResumoReuniao(IConsulta<ResumirReuniao, DadosResumo?> consulta, MetricasConsulta metricas)
{
    public async Task<Resumo?> ObterAsync(long id, CancellationToken ct)
    {
        var dados = await consulta.ExecutarAsync(new ResumirReuniao(id), ct);
        if (dados is null)
            return null;

        var indicadores = dados.Indicadores.Select(i => i.Apurar()).ToArray();
        return new Resumo(dados.Reuniao, dados.Participantes, dados.Pilares, indicadores,
            dados.PlanosAcao, dados.Piaps, dados.Comentarios, metricas.TempoMs, metricas.ConsultasSql);
    }
}
