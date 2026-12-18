namespace Refatoracao.Application.CasosDeUso;

public sealed class VerificarSaude(IDisponibilidade banco)
{
    public async Task<SaudeServico> ExecutarAsync(CancellationToken ct) =>
        await banco.VerificarAsync(ct) ? SaudeServico.Operacional : SaudeServico.Indisponivel;
}
