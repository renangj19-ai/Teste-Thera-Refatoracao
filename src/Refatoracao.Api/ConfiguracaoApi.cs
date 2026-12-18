using System.Text.Json;
using Refatoracao.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Refatoracao.Api;

public static class ConfiguracaoApi
{
    public static IServiceCollection AdicionarApi(this IServiceCollection servicos)
    {
        servicos.AddProblemDetails();
        servicos.AddControllers(opcoes => opcoes.Filters.Add<FiltroDeValidacao>())
            .AddJsonOptions(opcoes =>
                opcoes.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
        return servicos;
    }
}

internal sealed class FiltroDeValidacao(ProblemDetailsFactory problemas) : IExceptionFilter
{
    public void OnException(ExceptionContext contexto)
    {
        if (contexto.Exception is not FiltroInvalidoException erro)
            return;

        var problema = problemas.CreateProblemDetails(contexto.HttpContext, 400, detail: erro.Message);
        contexto.Result = new BadRequestObjectResult(problema);
        contexto.ExceptionHandled = true;
    }
}
