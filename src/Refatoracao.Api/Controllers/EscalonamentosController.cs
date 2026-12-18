using System.ComponentModel.DataAnnotations;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Refatoracao.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Api.Controllers;

[ApiController]
[Route("api/escalonamentos")]
public sealed class EscalonamentosController(TrilhaEscalonamentos trilha) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<Pagina<Escalonamento>>> Listar(
        [FromQuery] Nivel? nivelOrigem, [FromQuery] Nivel? nivelDestino, CancellationToken ct,
        [FromQuery, Range(0, long.MaxValue)] long aposId = 0,
        [FromQuery, Range(1, 100)] int limite = 15) =>
        Ok(await trilha.ListarAsync(nivelOrigem, nivelDestino, aposId, limite, ct));
}
