using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController(VerificarSaude saude) : ControllerBase
{
    [HttpGet("/")]
    public IActionResult Inicio() => Ok(new
    {
        servico = "refatoracao",
        rotas = new[]
        {
            "/health",
            "/api/reunioes",
            "/api/dashboard/{plantaId}",
            "/api/piaps",
            "/api/escalonamentos",
            "/api/reunioes/{id}/resumo"
        }
    });

    [HttpGet]
    [ResponseCache(NoStore = true)]
    [ProducesResponseType<SaudeServico>(200)]
    [ProducesResponseType<SaudeServico>(503)]
    public async Task<ActionResult<SaudeServico>> Verificar(CancellationToken ct)
    {
        var resultado = await saude.ExecutarAsync(ct);
        return resultado == SaudeServico.Operacional ? Ok(resultado) : StatusCode(503, resultado);
    }
}
