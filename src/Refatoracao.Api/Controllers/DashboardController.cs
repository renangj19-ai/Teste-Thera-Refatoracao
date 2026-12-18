using System.ComponentModel.DataAnnotations;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(DashboardPlanta dashboard) : ControllerBase
{
    [HttpGet("{plantaId}")]
    public async Task<ActionResult<Dashboard>> Obter(
        [FromRoute, Range(1, int.MaxValue)] int plantaId,
        CancellationToken ct, [FromQuery, Range(1, 30)] int dias = 10)
    {
        var painel = await dashboard.ObterAsync(plantaId, dias, ct);
        return painel is null ? NotFound(new { erro = "Planta não encontrada" }) : Ok(painel);
    }
}
