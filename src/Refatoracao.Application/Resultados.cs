namespace Refatoracao.Application;

public sealed record Pagina<T>(T[] Itens, long TempoMs, int ConsultasSql)
{
    public int Total => Itens.Length;
}

public sealed class FiltroInvalidoException(string mensagem) : Exception(mensagem);

public sealed record SaudeServico(string Status, string Servico, string Banco)
{
    public static SaudeServico Operacional { get; } = new("ok", "refatoracao", "postgres");
    public static SaudeServico Indisponivel { get; } = new("erro", "refatoracao", "offline");
}
