using Refatoracao.Application;

namespace Refatoracao.Tests;

internal sealed class Consulta<TPedido, TResultado>(TResultado resposta) : IConsulta<TPedido, TResultado>
{
    public List<TPedido> Pedidos { get; } = [];
    public CancellationToken Token { get; private set; }

    public Task<TResultado> ExecutarAsync(TPedido pedido, CancellationToken cancelamento)
    {
        Pedidos.Add(pedido);
        Token = cancelamento;
        return Task.FromResult(resposta);
    }
}
