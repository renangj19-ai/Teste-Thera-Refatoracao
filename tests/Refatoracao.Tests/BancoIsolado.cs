using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace Refatoracao.Tests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(BancoIsolado.Variavel)))
            Skip = $"Configure {BancoIsolado.Variavel} para os testes em esquema isolado.";
    }
}

public sealed class BancoIsolado : IAsyncLifetime
{
    public const string Variavel = "REFATORACAO_TEST_POSTGRES";
    public static string Dados => Path.Combine(AppContext.BaseDirectory, "Dados");

    private readonly string _esquema = $"teste_cr_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> _app = new();
    private string _conexao = null!;
    private bool _criado;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        var origem = Environment.GetEnvironmentVariable(Variavel);
        if (string.IsNullOrWhiteSpace(origem))
            return;

        // Sem public no search_path, até uma carga com --substituir fica restrita à massa de teste.
        _conexao = new NpgsqlConnectionStringBuilder(origem) { SearchPath = _esquema }.ConnectionString;
        await ExecutarAsync($"CREATE SCHEMA {_esquema}");
        _criado = true;
        var carga = await CarregarAsync("--dados", Dados, "--inicializar");
        Assert.True(carga.Codigo == 0, carga.Erro);
        _cliente = _app.WithWebHostBuilder(web => web.UseSetting("ConnectionStrings:Postgres", _conexao))
            .CreateClient();
    }

    public async Task DisposeAsync()
    {
        try
        {
            await _app.DisposeAsync();
        }
        finally
        {
            if (_criado)
                await ExecutarAsync($"DROP SCHEMA {_esquema} CASCADE");
        }
    }

    public async Task<object?> ExecutarAsync(string sql)
    {
        await using var conexao = new NpgsqlConnection(_conexao);
        await conexao.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conexao);
        return await cmd.ExecuteScalarAsync();
    }

    public async Task<(int Codigo, string Erro)> CarregarAsync(params string[] argumentos)
    {
        var inicio = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.Combine(AppContext.BaseDirectory, "Carga")
        };
        inicio.ArgumentList.Add("Refatoracao.Carga.dll");
        foreach (var argumento in argumentos)
            inicio.ArgumentList.Add(argumento);
        inicio.Environment["ConnectionStrings__Postgres"] = _conexao;
        using var processo = Process.Start(inicio) ?? throw new InvalidOperationException("Falha ao iniciar carga.");
        var erro = processo.StandardError.ReadToEndAsync();
        var saida = processo.StandardOutput.ReadToEndAsync();
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            await processo.WaitForExitAsync(prazo.Token);
        }
        catch (OperationCanceledException)
        {
            processo.Kill();
            throw;
        }
        await saida;
        return (processo.ExitCode, await erro);
    }

    public async Task<JsonElement> BuscarAsync(string rota)
    {
        using var resposta = await _cliente.GetAsync(rota);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{rota} {resposta.StatusCode} {corpo}");
        var json = JsonSerializer.Deserialize<JsonElement>(corpo);
        if (rota != "/health")
            Assert.Equal(1, json.GetProperty("consultas_sql").GetInt32());
        return json;
    }
}
