using System.ComponentModel.DataAnnotations;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Api.Controllers;

[ApiController]
[Route("api/piaps")]
public sealed class PiapsController(ListagemPiaps piaps) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<Pagina<Piap>>> Listar(
        [FromQuery] string? status, [FromQuery] string? top3, CancellationToken ct,
        [FromQuery, Range(0, long.MaxValue)] long aposId = 0,
        [FromQuery, Range(1, 100)] int limite = 12) =>
        Ok(await piaps.ListarAsync(status, top3, aposId, limite, ct));
}
