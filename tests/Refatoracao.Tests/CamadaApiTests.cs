using Refatoracao.Api.Controllers;
using Refatoracao.Application.CasosDeUso;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Refatoracao.Tests;

[Trait("Categoria", "Integracao")]
[Trait("Banco", "SemBanco")]
public class CamadaApiTests(WebApplicationFactory<Program> app) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public void ApiInicializaNoMesmoProjetoDosControllers()
    {
        var api = typeof(Program).Assembly;
        Assert.NotNull(api.EntryPoint);
        Assert.Equal(typeof(HealthController).Assembly, api);
    }

    [Fact]
    public void ControllersDependemApenasDosCasosDeUso()
    {
        var api = typeof(HealthController).Assembly;
        var aplicacao = typeof(VerificarSaude).Assembly;
        Assert.DoesNotContain(aplicacao.GetReferencedAssemblies(), a => a.Name is "Refatoracao.Infrastructure" or "Npgsql");
        var controllers = app.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Select(acao => acao.ControllerTypeInfo).Distinct().ToArray();
        Assert.NotEmpty(controllers);
        Assert.All(controllers, controller =>
        {
            Assert.Equal(api, controller.Assembly);
            var parametros = Assert.Single(controller.GetConstructors()).GetParameters();
            Assert.NotEmpty(parametros);
            Assert.All(parametros, p =>
            {
                Assert.Equal(aplicacao, p.ParameterType.Assembly);
                Assert.Equal(typeof(VerificarSaude).Namespace, p.ParameterType.Namespace);
            });
        });
    }
}
