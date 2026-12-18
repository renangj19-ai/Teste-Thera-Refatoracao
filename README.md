# Refatoracao

API de rotinas industriais em ASP.NET Core MVC, .NET 10 e PostgreSQL 16. Os controllers retornam JSON. A solução inclui a ferramenta de carga de demonstração e testes xUnit. Veja as [decisões técnicas, regras e medições](DECISOES.md).

## Instalação completa no Docker

Execute na raiz da solução com o Docker Desktop em modo Linux ou o Docker Engine com Compose v2. O build usa o SDK .NET 10 e o Node.js em contêineres. Reserve espaço para as imagens antes do primeiro build. No Windows, o instalador verifica se há pelo menos 3 GB livres quando encontra o disco padrão do Docker Desktop.

No Windows, use o PowerShell.

```powershell
.\scripts\instalar-docker.ps1
```

No Linux, macOS ou WSL, use o terminal com `curl` instalado.

```sh
sh scripts/instalar-docker.sh
```

Abra [a verificação de saúde](http://127.0.0.1:3300/health) e [as reuniões](http://127.0.0.1:3300/api/reunioes). Se a porta estiver ocupada, use `.\scripts\instalar-docker.ps1 -Porta 3301` ou `sh scripts/instalar-docker.sh 3301`. Repita a porta personalizada nas próximas instalações.

O [Compose de instalação](compose.docker.yml) usa o projeto `refatoracao-docker`, separado do banco de desenvolvimento. Publica somente a API em `127.0.0.1`. O PostgreSQL 16 fica na rede interna, com um volume persistente. A API usa uma conta de leitura. O serviço `carga` gera os CSVs de demonstração durante o build e executa `--inicializar` ao subir o sistema. É normal que ele termine com código zero. Uma nova execução do instalador preserva os dados existentes.

O instalador cria duas senhas aleatórias em `.env.docker` na primeira execução. Guarde esse arquivo em local seguro junto ao backup do volume. O PostgreSQL grava as credenciais ao criar o volume. Editar ou apagar o arquivo depois disso pode impedir a conexão. O arquivo fica fora do Git e do contexto de build.

Use os comandos abaixo para consultar logs, parar e retomar os serviços sem remover o volume.

```sh
docker compose --env-file .env.docker -f compose.docker.yml ps -a
docker compose --env-file .env.docker -f compose.docker.yml logs --tail 80
docker compose --env-file .env.docker -f compose.docker.yml stop
docker compose --env-file .env.docker -f compose.docker.yml start banco api
```

Para recompilar após alterações, execute o instalador novamente. Evite `down -v`, que exclui o volume de dados.

## Execução local com o SDK .NET

### Visual Studio

Abra [Refatoracao.slnx](Refatoracao.slnx), defina `Refatoracao.Api` como projeto de inicialização e selecione o perfil `Refatoracao.Api`. Ao pressionar F5, o navegador abre [http://localhost:3300/](http://localhost:3300/). A raiz lista as rotas em JSON sem consultar o banco. Use [/health](http://localhost:3300/health) para verificar a conexão com o PostgreSQL.

Se a porta 3300 já estiver ocupada pela API do Docker, execute o instalador com outra porta ou pare o serviço `api` antes de iniciar a depuração. Para usar a variável `PORT` no terminal sem aplicar o perfil do Visual Studio, execute `dotnet run --project src/Refatoracao.Api --no-launch-profile`.

### Pré-requisitos para a execução pelo terminal

Execute os comandos na raiz da solução. É necessário ter o SDK .NET 10. Para criar o banco de demonstração, use Docker Compose com suporte a `--wait` e Node.js 20 ou superior. Com PostgreSQL e CSVs já disponíveis, use a seção de banco existente.

### Windows PowerShell

Nesta máquina o SDK 10 está em `$HOME\.dotnet`. A primeira linha o prioriza apenas no terminal atual. Se o SDK já estiver no PATH, ela é opcional.

```powershell
$env:PATH = "$HOME\.dotnet;$env:PATH"
dotnet --version
dotnet build Refatoracao.slnx -c Release
$env:PGR_DB_PASSWORD = Read-Host 'Senha local do PostgreSQL' -MaskInput
.\scripts\carga.ps1
dotnet run --project src/Refatoracao.Api -c Release --no-build
```

O parâmetro `-MaskInput` requer PowerShell 7. Em versões anteriores use `$env:PGR_DB_PASSWORD = (Get-Credential -UserName pgr_dev -Message 'PostgreSQL local').GetNetworkCredential().Password`. Em novas sessões configure a mesma senha do volume existente e execute somente a aplicação.

### Linux, macOS ou WSL com Bash

```bash
dotnet build Refatoracao.slnx -c Release
read -rs -p 'Senha local do PostgreSQL ' PGR_DB_PASSWORD
export PGR_DB_PASSWORD
sh scripts/carga.sh
dotnet run --project src/Refatoracao.Api -c Release --no-build
```

Acesse [a verificação de saúde](http://localhost:3300/health) e [o resumo de uma reunião](http://localhost:3300/api/reunioes/2/resumo). Use `docker compose stop` para parar o banco local mantendo o volume.

## Banco existente e dados

A API aceita `ConnectionStrings__Postgres` ou as variáveis abaixo. A ferramenta de carga usa as mesmas variáveis. A conexão completa tem prioridade. A aplicação não executa migrações nem substitui dados ao iniciar.

| Variável | Padrão |
| --- | --- |
| PGR_DB_HOST | localhost |
| PGR_DB_PORT | 55432 |
| PGR_DB_NAME | pgr_teste |
| PGR_DB_USER | pgr_dev |
| PGR_DB_PASSWORD | Sem senha embutida. Informe a senha do banco |
| PORT | 3300 em localhost. ASPNETCORE_URLS tem prioridade |

Com as variáveis configuradas, escolha o comando adequado.

```bash
# Base já populada com o esquema original. Cria os índices e atualiza estatísticas.
dotnet run --project tools/Refatoracao.Carga -- --indices

# Banco vazio e CSVs originais da pasta vizinha. Não exige Docker nem Node.js.
dotnet run --project tools/Refatoracao.Carga -- --dados ../pgr-teste-tecnico-senior/sql/dados

# Alternativa para banco vazio. Gera os CSVs em sql/dados e importa.
node scripts/gerar-dados.js 20261130
dotnet run --project tools/Refatoracao.Carga
```

A geração manual reescreve os CSVs locais. Os scripts de carga reutilizam os CSVs existentes. **Somente em banco de demonstração**, o comando `dotnet run --project tools/Refatoracao.Carga -- --substituir` trunca as 14 tabelas e recarrega a massa numa única transação. Para regenerar e substituir com Compose, use `.\scripts\carga.ps1 -Regenerar -Substituir` ou `sh scripts/carga.sh --regenerar --substituir`. A carga requer permissão de DDL. Para a API use um usuário com permissão de leitura.

## Consultas

O projeto executável [Refatoracao.Api](src/Refatoracao.Api/Refatoracao.Api.csproj) reúne o [Program.cs](src/Refatoracao.Api/Program.cs), o [appsettings.json](src/Refatoracao.Api/appsettings.json) e os [controllers MVC](src/Refatoracao.Api/Controllers). O `Program.cs` inicializa o servidor e registra as dependências. Os controllers chamam os [casos de uso](src/Refatoracao.Application/CasosDeUso). O acesso ao PostgreSQL fica em [Refatoracao.Infrastructure](src/Refatoracao.Infrastructure).

| GET | Controller | Método da aplicação |
| --- | --- | --- |
| / | HealthController | Lista de rotas da API, sem consulta ao banco |
| `/health` | HealthController | `VerificarSaude.ExecutarAsync` |
| `/api/reunioes` | ReunioesController | `ListagemReunioes.ListarAsync` |
| `/api/dashboard/{plantaId}` | DashboardController | `DashboardPlanta.ObterAsync` |
| `/api/piaps` | PiapsController | `ListagemPiaps.ListarAsync` |
| `/api/escalonamentos` | EscalonamentosController | `TrilhaEscalonamentos.ListarAsync` |
| `/api/reunioes/{id}/resumo` | ReunioesController | `ResumoReuniao.ObterAsync` |

### Exemplos de chamada

| GET | Filtros e resposta |
| --- | --- |
| `/health` | Testa a conexão via `SELECT 1`. Retorna 200 ou 503 |
| `/api/reunioes?plantaId=1&nivel=N1` | Filtros opcionais por planta, nível N1 a N5 e turno A, B ou C. Totais de presença, PIAPs e planos abertos |
| `/api/dashboard/1?dias=10` | De 1 a 30 snapshots, 10 por padrão. Quatro KPIs por snapshot |
| `/api/piaps?status=ABERTO&top3=sim` | Status ABERTO, EM_ANALISE, EM_TRATATIVA ou CONCLUIDO. Prioridade aceita true/false, sim/nao, 1/0 |
| `/api/escalonamentos?nivelOrigem=N1&nivelDestino=N2` | Filtros opcionais. Inclui o vínculo anterior e um resumo do PIAP |
| `/api/reunioes/2/resumo` | Cadastro, participantes, pilares, indicadores, planos, PIAPs e comentários |

Nas três listas, `total` é o tamanho da página. O limite padrão é 12 em reuniões e PIAPs e 15 em escalonamentos. Use `limite` de 1 a 100 e `aposId` com o último ID recebido para continuar, por exemplo `/api/reunioes?limite=12&aposId=12`. Filtros inválidos retornam 400. Planta do painel e reunião do resumo inexistentes retornam 404. Listas sem registros retornam 200 com `itens: []`.

## Testes

Os testes usam xUnit. Execute os comandos na raiz com o SDK .NET 10. O servidor HTTP de teste é criado pelo próprio ASP.NET Core, sem exigir que a API esteja aberta na porta 3300.

| Grupo | Filtro | Pré-requisito |
| --- | --- | --- |
| Domínio, aplicação e controllers | `Categoria=Unitario` | Nenhum serviço externo |
| Validação HTTP, roteamento e erros | `Banco=SemBanco` | Nenhum serviço externo |
| API e ferramenta de carga com CSVs de teste | `Banco=Isolado` | `REFATORACAO_TEST_POSTGRES` com permissão para criar esquemas |
| Consultas de leitura na massa de demonstração | `Banco=Demonstracao` | `TESTAR_POSTGRES=1` e a base original ou a carga com semente padrão |

### Execução local sem banco

```powershell
dotnet test Refatoracao.slnx -c Release --filter "Categoria=Unitario"
dotnet test Refatoracao.slnx -c Release --filter "Banco=SemBanco"
```

### Execução completa com PostgreSQL

Após a carga de demonstração, use as variáveis de conexão já configuradas. A opção de testes isolados exige uma string de conexão explícita para um banco de testes. Pode ser o próprio banco de demonstração. Evite apontar para produção.

```powershell
# PowerShell 7. Digite a string Npgsql completa quando solicitado.
$env:REFATORACAO_TEST_POSTGRES = Read-Host 'Conexão PostgreSQL de testes' -MaskInput
$env:TESTAR_POSTGRES = '1'
dotnet test Refatoracao.slnx -c Release --collect "XPlat Code Coverage" --results-directory TestResults
```

No Bash, use `read -rs REFATORACAO_TEST_POSTGRES`, informe a conexão e execute `export REFATORACAO_TEST_POSTGRES TESTAR_POSTGRES=1` antes do mesmo comando `dotnet test`. O formato da conexão local é `Host=localhost;Port=55432;Database=pgr_teste;Username=pgr_dev;Password=<senha>`.

Para rodar apenas a integração, use `--filter "Categoria=Integracao"`. Os grupos que exigem PostgreSQL ficam marcados como ignorados quando sua respectiva variável está ausente. Com apenas `REFATORACAO_TEST_POSTGRES` e o filtro `Banco=Isolado` basta um banco vazio. A suíte prepara os dados automaticamente, sem precisar executar o gerador Node.js.

O [ambiente de teste](tests/Refatoracao.Tests/BancoIsolado.cs) cria um esquema exclusivo por classe, configura o `search_path` sem `public` e executa a ferramenta de carga com os [14 CSVs de teste](tests/Refatoracao.Tests/Dados). O teste de rollback provoca uma chave duplicada na última tabela e verifica se as alterações anteriores foram revertidas. Ao finalizar, cada classe remove apenas seu próprio esquema.

O relatório Cobertura em `TestResults` mede as linhas e decisões executadas nos quatro projetos de `src`. A ferramenta de carga é validada em processo separado e fica fora dessa medição.

### Desempenho

Em bases existentes, execute `dotnet run --project tools/Refatoracao.Carga -- --indices` para criar os índices novos e atualizar as estatísticas sem recarregar os CSVs. Reserve uma janela de manutenção porque a criação dos índices pode bloquear escritas.

Com a API em execução e a base de demonstração carregada, o [script de medição](scripts/medir.ps1) mostra a mediana, o percentil 95 e a contagem de consultas. A opção `-Detalhado` inclui páginas de 100 itens e o painel com 30 snapshots.

```powershell
.\scripts\medir.ps1 -Detalhado -Aquecimento 10 -Amostras 21
```

Veja a [comparação local antes e depois da revisão SQL](DECISOES.md#otimização-das-consultas-mvc).
