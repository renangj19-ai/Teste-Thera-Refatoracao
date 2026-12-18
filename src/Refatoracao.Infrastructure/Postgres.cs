using System.Text.Json;
using Refatoracao.Application;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Refatoracao.Infrastructure;

public static class Postgres
{
    public static NpgsqlDataSource Criar(string? conexao = null)
    {
        if (!string.IsNullOrWhiteSpace(conexao))
            return NpgsqlDataSource.Create(conexao);

        var config = new NpgsqlConnectionStringBuilder
        {
            Host = Environment.GetEnvironmentVariable("PGR_DB_HOST") ?? "localhost",
            Port = int.Parse(Environment.GetEnvironmentVariable("PGR_DB_PORT") ?? "55432"),
            Database = Environment.GetEnvironmentVariable("PGR_DB_NAME") ?? "pgr_teste",
            Username = Environment.GetEnvironmentVariable("PGR_DB_USER") ?? "pgr_dev",
            Password = Environment.GetEnvironmentVariable("PGR_DB_PASSWORD") ?? "pgr_dev_password",
            Timeout = 5,
            CommandTimeout = 30
        };
        return NpgsqlDataSource.Create(config.ConnectionString);
    }
}

public sealed class Disponibilidade(NpgsqlDataSource banco, ILogger<Disponibilidade> logger) : IDisponibilidade
{
    public async Task<bool> VerificarAsync(CancellationToken cancelamento)
    {
        try
        {
            await using var cmd = banco.CreateCommand("SELECT 1");
            cmd.CommandTimeout = 3;
            return await cmd.ExecuteScalarAsync(cancelamento) is 1;
        }
        catch (Exception ex) when (!cancelamento.IsCancellationRequested && ex is NpgsqlException or TimeoutException)
        {
            logger.LogWarning(ex, "Falha na verificação do PostgreSQL.");
            return false;
        }
    }
}

// Monta as duas variantes uma vez. $1 e $2 são sempre o cursor e o limite.
internal sealed class SqlPaginado(Func<string, string> montar, string filtros)
{
    public string SemFiltros { get; } = montar(string.Empty);
    public string ComFiltros { get; } = montar(filtros);
}

public sealed class Leitor(NpgsqlDataSource banco, MetricasConsulta metricas)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    // As buscas por chave têm formato estável. O Npgsql reutiliza o comando preparado na conexão do pool.
    public async Task<T?> ObterJsonAsync<T>(string sql, CancellationToken ct, params NpgsqlParameter[] parametros)
        where T : class
    {
        await using var conexao = await banco.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conexao);
        cmd.Parameters.AddRange(parametros);
        await cmd.PrepareAsync(ct);
        metricas.RegistrarComando();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? LerJson<T>(reader) : null;
    }

    internal static T LerJson<T>(NpgsqlDataReader registro) =>
        JsonSerializer.Deserialize<T>(registro.GetFieldValue<byte[]>(0), Json)
        ?? throw new JsonException("Projeção SQL vazia.");

    internal async Task<T[]> ListarAsync<T>(SqlPaginado sql, Func<NpgsqlDataReader, T> mapear,
        long aposId, int limite, CancellationToken ct, params NpgsqlParameter[] filtros)
    {
        var filtrar = filtros.Any(p => p.Value is not DBNull);
        await using var conexao = await banco.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(filtrar ? sql.ComFiltros : sql.SemFiltros, conexao);
        cmd.Parameters.Add(Parametro.Longo(aposId));
        cmd.Parameters.Add(Parametro.Inteiro(limite));

        // Com filtros, o otimizador pode escolher o índice conforme os valores da chamada.
        if (filtrar)
            cmd.Parameters.AddRange(filtros);
        else
            await cmd.PrepareAsync(ct);
        metricas.RegistrarComando();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var itens = new List<T>();
        while (await reader.ReadAsync(ct))
            itens.Add(mapear(reader));
        return itens.ToArray();
    }
}

internal static class Colunas
{
    public static string? TextoOuNulo(this NpgsqlDataReader registro, int coluna) =>
        registro.IsDBNull(coluna) ? null : registro.GetString(coluna);
}

internal static class Parametro
{
    public static NpgsqlParameter Inteiro(int? valor) => Criar(NpgsqlDbType.Integer, valor);
    public static NpgsqlParameter Longo(long valor) => Criar(NpgsqlDbType.Bigint, valor);
    public static NpgsqlParameter Texto(string? valor) => Criar(NpgsqlDbType.Text, valor);
    public static NpgsqlParameter Booleano(bool? valor) => Criar(NpgsqlDbType.Boolean, valor);

    private static NpgsqlParameter Criar(NpgsqlDbType tipo, object? valor) =>
        new() { NpgsqlDbType = tipo, Value = valor ?? DBNull.Value };
}
