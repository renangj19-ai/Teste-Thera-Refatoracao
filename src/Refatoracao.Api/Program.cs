using Refatoracao.Api;
using Refatoracao.Application;
using Refatoracao.Application.CasosDeUso;
using Refatoracao.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
{
    var porta = builder.Configuration.GetValue("PORT", 3300);
    builder.WebHost.UseUrls($"http://localhost:{porta}");
}

var servicos = builder.Services;
servicos.AdicionarApi();
servicos.AddScoped<MetricasConsulta>();
servicos.AddScoped<VerificarSaude>();
servicos.AddScoped<ListagemReunioes>();
servicos.AddScoped<ResumoReuniao>();
servicos.AddScoped<DashboardPlanta>();
servicos.AddScoped<ListagemPiaps>();
servicos.AddScoped<TrilhaEscalonamentos>();

servicos.AddSingleton(_ => Postgres.Criar(builder.Configuration.GetConnectionString("Postgres")));
servicos.AddScoped<Leitor>();
servicos.AddScoped<IDisponibilidade, Disponibilidade>();
servicos.AddScoped<IConsulta<ListarReunioes, ItemReuniao[]>, BuscaReunioes>();
servicos.AddScoped<IConsulta<ResumirReuniao, DadosResumo?>, BuscaResumo>();
servicos.AddScoped<IConsulta<ConsultarDashboard, DadosDashboard?>, BuscaDashboard>();
servicos.AddScoped<IConsulta<ListarPiaps, Piap[]>, BuscaPiaps>();
servicos.AddScoped<IConsulta<ListarEscalonamentos, Escalonamento[]>, BuscaEscalonamentos>();

var app = builder.Build();
app.UseExceptionHandler(erro => erro.Run(async contexto =>
{
    var falha = contexto.Features.Get<IExceptionHandlerFeature>()?.Error;
    var indisponivel = falha is NpgsqlException { IsTransient: true } or TimeoutException;
    await Results.Problem(
        title: indisponivel ? "Banco de dados indisponível." : "Erro interno do serviço.",
        statusCode: indisponivel ? 503 : 500).ExecuteAsync(contexto);
}));
app.MapControllers();
await app.RunAsync();

public partial class Program
{
    protected Program() { }
}
