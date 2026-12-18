using System.Diagnostics;
using System.Reflection;
using Refatoracao.Infrastructure;
using Npgsql;

try
{
    return await CarregarAsync(args);
}
catch (PostgresException erro)
{
    Console.Error.WriteLine($"Falha do PostgreSQL ({erro.SqlState}) {erro.MessageText}");
}
catch (Exception erro) when (erro is IOException or NpgsqlException or UnauthorizedAccessException or TimeoutException)
{
    Console.Error.WriteLine($"Falha na carga. {erro.Message}");
}
return 1;

static async Task<int> CarregarAsync(string[] args)
{
    var tabelas = new Dictionary<string, string>
    {
        ["planta"] = "id,nome,codigo,ativa",
        ["pessoa"] = "id,nome,email,cargo,planta_id",
        ["pilar"] = "id,descricao,ordem",
        ["indicador"] = "id,nome,unidade,meta,limite_verde,limite_amarelo",
        ["reuniao"] = "id,planta_id,nivel,data_reuniao,dia_semana,inicio,fim,status,campo_timer_segundos,resumo_texto",
        ["reuniao_usuario"] = "reuniao_id,pessoa_id,presente,papel",
        ["reuniao_pilar"] = "reuniao_id,pilar_id,timer_segundos,observacao",
        ["indicador_valor"] = "id,planta_id,reuniao_id,indicador_id,periodo,real,acumulado,override_valor,origem,payload",
        ["meta_indicador"] = "id,planta_id,indicador_id,periodo,valor,tipo_periodo",
        ["dashboard_snapshot"] = "id,planta_id,periodo,delay,speed_loss,waste,oee,kpi_json,recalculado",
        ["plano_acao"] = "id,reuniao_id,planta_id,dono_id,descricao,prazo,status,semaforo,concluido",
        ["piap"] = "id,planta_id,reuniao_id,criado_por,problema,impacto,acao_imediata,top3,go_and_see,suporte_solicitado,status,criado_em",
        ["escalonamento"] = "id,piap_id,nivel_origem,nivel_destino,campo_escalonado_id,motivo,criado_em",
        ["comentario"] = "id,entidade_tipo,entidade_id,pessoa_id,texto,criado_em"
    };

    if (args is not ([] or ["--indices"] or ["--inicializar" or "--substituir"]
        or ["--dados", _] or ["--dados", _, "--inicializar" or "--substituir"]))
    {
        Console.Error.WriteLine("Uso: Refatoracao.Carga [--dados pasta] [--inicializar | --substituir] | --indices");
        return 2;
    }

    var tempo = Stopwatch.StartNew();
    var pasta = args.Length >= 2 ? args[1] : Path.Combine("sql", "dados");
    var somenteIndices = args is ["--indices"];
    if (!somenteIndices)
    {
        foreach (var nome in tabelas.Keys)
        {
            var arquivo = Path.Combine(pasta, nome + ".csv");
            if (!File.Exists(arquivo))
                throw new FileNotFoundException($"CSV ausente: {arquivo}. Execute node scripts/gerar-dados.js.");
        }
    }

    await using var banco = Postgres.Criar(Environment.GetEnvironmentVariable("ConnectionStrings__Postgres"));
    await using var conexao = await banco.OpenConnectionAsync();
    await using var transacao = await conexao.BeginTransactionAsync();
    if (!somenteIndices)
    {
        await ExecutarAsync(Recurso("schema.sql"));
        var nomes = string.Join(", ", tabelas.Keys);
        if (args.Contains("--substituir"))
            await ExecutarAsync($"TRUNCATE {nomes} RESTART IDENTITY");
        else
        {
            await ExecutarAsync($"LOCK TABLE {nomes} IN SHARE ROW EXCLUSIVE MODE");
            var ocupado = string.Join(" OR ", tabelas.Keys.Select(nome => $"EXISTS(SELECT FROM {nome})"));
            await using var verificar = new NpgsqlCommand($"SELECT {ocupado}", conexao);
            if (await verificar.ExecuteScalarAsync() is true)
            {
                if (args.LastOrDefault() == "--inicializar")
                {
                    Console.WriteLine("Banco já inicializado. Dados preservados.");
                    return 0;
                }

                Console.Error.WriteLine("Banco já contém dados. Use --indices para otimizá-lo sem substituir os dados.");
                return 1;
            }
        }

        var buffer = new char[65536];
        foreach (var (nome, colunas) in tabelas)
        {
            var copy = $"COPY {nome} ({colunas}) FROM STDIN WITH (FORMAT csv, HEADER MATCH)";
            using var arquivo = File.OpenText(Path.Combine(pasta, nome + ".csv"));
            await using var destino = await conexao.BeginTextImportAsync(copy);

            int lidos;
            while ((lidos = await arquivo.ReadAsync(buffer)) > 0)
                await destino.WriteAsync(buffer.AsMemory(0, lidos));
        }

        var comSequencia = tabelas.Where(t => t.Value.StartsWith("id,", StringComparison.Ordinal));
        await ExecutarAsync(SincronizarSequencias(comSequencia.Select(t => t.Key)));
    }

    await ExecutarAsync(Recurso("indices.sql"));
    await ExecutarAsync($"ANALYZE {string.Join(", ", tabelas.Keys)}");
    await transacao.CommitAsync();
    Console.WriteLine($"{(somenteIndices ? "Índices atualizados" : "Carga concluída")} em {tempo.Elapsed.TotalSeconds:F2} s.");
    return 0;

    async Task ExecutarAsync(string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conexao) { CommandTimeout = 300 };
        await cmd.ExecuteNonQueryAsync();
    }

}

// Os nomes vêm exclusivamente do mapa de tabelas da carga. RESTART é revertido junto com o COPY.
static string SincronizarSequencias(IEnumerable<string> tabelas) => $"""
    DO $carga$
    DECLARE
        tabela text;
        proximo bigint;
    BEGIN
        FOREACH tabela IN ARRAY ARRAY[{string.Join(", ", tabelas.Select(t => $"'{t}'"))}] LOOP
            EXECUTE format('SELECT coalesce(max(id), 0)::bigint + 1 FROM %I', tabela) INTO proximo;
            EXECUTE format('ALTER SEQUENCE %s RESTART WITH %s', pg_get_serial_sequence(tabela, 'id'), proximo);
        END LOOP;
    END
    $carga$;
    """;

static string Recurso(string nome)
{
    var assembly = Assembly.GetExecutingAssembly();
    using var arquivo = assembly.GetManifestResourceStream($"Refatoracao.Carga.{nome}")
        ?? throw new FileNotFoundException(nome);
    using var leitor = new StreamReader(arquivo);
    return leitor.ReadToEnd();
}

