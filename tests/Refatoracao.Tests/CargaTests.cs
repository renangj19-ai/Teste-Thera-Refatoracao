namespace Refatoracao.Tests;

[Trait("Categoria", "Integracao")]
[Trait("Banco", "Isolado")]
public class CargaTests(BancoIsolado banco) : IClassFixture<BancoIsolado>
{
    [PostgresFact]
    public async Task CargaSemAutorizacaoNaoSubstituiDadosExistentes()
    {
        var resultado = await banco.CarregarAsync("--dados", BancoIsolado.Dados);
        Assert.Equal(1, resultado.Codigo);
        Assert.Contains("Banco já contém dados", resultado.Erro);
        Assert.Equal(8L, await banco.ExecutarAsync("SELECT count(*) FROM reuniao"));
    }

    [PostgresFact]
    public async Task InicializacaoDoDockerImportaUmaVezEPreservaAlteracoes()
    {
        // A fixture já executou --inicializar em um esquema vazio.
        Assert.Equal(8L, await banco.ExecutarAsync("SELECT count(*) FROM reuniao"));

        await banco.ExecutarAsync("UPDATE planta SET nome = 'Editada' WHERE id = 1");
        try
        {
            var segunda = await banco.CarregarAsync("--dados", BancoIsolado.Dados, "--inicializar");
            Assert.True(segunda.Codigo == 0, segunda.Erro);
            Assert.Equal("Editada", await banco.ExecutarAsync("SELECT nome FROM planta WHERE id = 1"));
        }
        finally
        {
            await banco.ExecutarAsync("UPDATE planta SET nome = 'Alfa' WHERE id = 1");
        }
    }

    [PostgresFact]
    public async Task ReaplicarIndicesMantemDadosEIndicesEsperados()
    {
        var resultado = await banco.CarregarAsync("--indices");
        Assert.True(resultado.Codigo == 0, resultado.Erro);
        Assert.Equal(9L, await banco.ExecutarAsync("SELECT count(*) FROM comentario"));
        Assert.Equal(4L, await banco.ExecutarAsync("""
            SELECT count(*) FROM pg_indexes
            WHERE schemaname = current_schema() AND indexname IN (
                'ix_comentario_entidade', 'ix_reuniao_planta_nivel_turno_id', 'ix_meta_prioridade', 'ix_plano_aberto'
            )
            """));
    }

    [PostgresFact]
    public async Task SubstituicaoComErroNaUltimaTabelaReverteDadosESequencia()
    {
        var pasta = Directory.CreateTempSubdirectory("refatoracao-csv-");
        try
        {
            foreach (var arquivo in Directory.EnumerateFiles(BancoIsolado.Dados, "*.csv"))
                File.Copy(arquivo, Path.Combine(pasta.FullName, Path.GetFileName(arquivo)));

            // Altera a primeira tabela e viola a chave primária da última, após o TRUNCATE.
            var plantas = Path.Combine(pasta.FullName, "planta.csv");
            var original = await File.ReadAllTextAsync(plantas);
            await File.WriteAllTextAsync(plantas, original.Replace("Alfa", "Substituída"));
            var comentarios = Path.Combine(pasta.FullName, "comentario.csv");
            await File.AppendAllTextAsync(comentarios, "1,PIAP,1,10,Duplicado,2026-05-02 10:00\n");

            var resultado = await banco.CarregarAsync("--dados", pasta.FullName, "--substituir");

            Assert.Equal(1, resultado.Codigo);
            Assert.Contains("23505", resultado.Erro);
            Assert.Equal("Alfa", await banco.ExecutarAsync("SELECT nome FROM planta WHERE id = 1"));
            Assert.Equal(9L, await banco.ExecutarAsync("SELECT count(*) FROM comentario"));
            Assert.Equal(3000000001L, await banco.ExecutarAsync("SELECT last_value FROM reuniao_id_seq"));
        }
        finally
        {
            pasta.Delete(recursive: true);
        }
    }

    [PostgresFact]
    public async Task SubstituicaoValidaRestauraDadosESincronizaProximoId()
    {
        await banco.ExecutarAsync("UPDATE planta SET nome = 'Alterada' WHERE id = 1");
        var resultado = await banco.CarregarAsync("--dados", BancoIsolado.Dados, "--substituir");
        Assert.True(resultado.Codigo == 0, resultado.Erro);
        Assert.Equal("Alfa", await banco.ExecutarAsync("SELECT nome FROM planta WHERE id = 1"));
        Assert.Equal(true, await banco.ExecutarAsync("""
            SELECT last_value = (SELECT max(id) + 1 FROM reuniao) AND NOT is_called FROM reuniao_id_seq
            """));
    }

    [PostgresFact]
    public async Task ArgumentosIncompativeisRetornamErroDeUso()
    {
        var resultado = await banco.CarregarAsync("--indices", "--substituir");
        Assert.Equal(2, resultado.Codigo);
        Assert.Contains("Uso:", resultado.Erro);
    }
}
