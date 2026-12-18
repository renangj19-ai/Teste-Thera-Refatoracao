using System.ComponentModel.DataAnnotations;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Refatoracao.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Refatoracao.Api.Controllers;

[ApiController]
[Route("api/reunioes")]
public sealed class ReunioesController(ListagemReunioes reunioes, ResumoReuniao resumo) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<Pagina<ItemReuniao>>> Listar(
        [FromQuery, Range(1, int.MaxValue)] int? plantaId,
        [FromQuery] Nivel? nivel, [FromQuery] string? turno, CancellationToken ct,
        [FromQuery, Range(0, long.MaxValue)] long aposId = 0,
        [FromQuery, Range(1, 100)] int limite = 12) =>
        Ok(await reunioes.ListarAsync(plantaId, nivel, turno, aposId, limite, ct));

    [HttpGet("{id}/resumo")]
    public async Task<ActionResult<Resumo>> Resumir([FromRoute, Range(1, long.MaxValue)] long id, CancellationToken ct)
    {
        var resultado = await resumo.ObterAsync(id, ct);
        return resultado is null ? NotFound(new { erro = "Reunião não encontrada" }) : Ok(resultado);
    }
}
