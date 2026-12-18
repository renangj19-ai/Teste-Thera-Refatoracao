# Decisões e resultados

## Organização do código

- **Domain** define o nível hierárquico, a medição e as faixas de semáforo. Os valores não dependem de ASP.NET Core, Npgsql ou cultura do servidor.
- **Application** executa seis casos de uso. Normaliza os filtros, coordena as leituras e monta as respostas tipadas. O painel e o resumo usam a mesma apuração de indicadores. Na trilha de escalonamentos, um vínculo anterior só é apresentado quando ambas as etapas são ascendentes e os níveis se conectam. O identificador original é mantido para auditoria.
- **Infrastructure** implementa as consultas em PostgreSQL. Cada pedido usa uma consulta parametrizada, com cancelamento e um pool gerenciado por `NpgsqlDataSource`. Reuniões e escalonamentos usam colunas tipadas do leitor Npgsql. Ao alterar o `SELECT`, mantenha a ordem das colunas alinhada ao método `Mapear`. O painel, os PIAPs e o resumo usam JSON para as coleções aninhadas. O leitor desserializa os bytes diretamente e valida os campos obrigatórios.
- **Api** é o projeto executável ASP.NET Core. O `Program.cs` inicializa o servidor, registra os casos de uso e as implementações PostgreSQL e trata falhas inesperadas. Os controllers MVC dependem apenas dos casos de uso da aplicação. A API traduz falhas de validação em respostas 400. O escopo é a leitura em JSON. Não há telas Razor, autenticação ou rotas de edição. O endereço padrão só atende em localhost. Antes de expor dados de pessoas em uma rede, configure autorização e TLS.
- **CQRS** usa pedidos e manipuladores de leitura específicos. A única escrita nesta solução é a carga administrativa, executada em processo separado. Não há necessidade de manter uma segunda base, uma fila ou agregados de escrita para os seis GETs.

## Regras e correções

1. O resumo legado não alcançava a faixa amarela do OEE. Os dois endpoints agora aplicam verde a partir de 85 e amarelo de 75 até menos de 85 com os limites da massa fornecida. Nos outros três KPIs, menor é melhor. Os limites inclusivos vêm de `indicador`. A meta do período é exibida separadamente das faixas cadastradas. Ausência de valor ou limites inconsistentes resulta em `INDEFINIDO`.
2. Um override numérico válido, inclusive zero, tem precedência. O real, o acumulado gravado e a justificativa continuam disponíveis. Ponto e vírgula funcionam como separadores decimais. Texto ambíguo ou inválido usa o valor real. Sem meta numérica válida, usa-se a meta padrão do indicador.
3. O painel buscava até oito medições arbitrárias. Agora apresenta Delay, Speed Loss, Waste e OEE nessa ordem. Para a mesma planta, data e indicador, escolhe a medição de maior ID. O esquema não possui horário de revisão nem vínculo direto da medição com o snapshot. Esse critério é uma convenção e pode diferir da última leitura cronológica. O resumo preserva todas as medições da reunião. Sem medição, o painel informa `origem=SNAPSHOT`, ID e acumulado nulos. Os valores de topo do snapshot permanecem os originais.
4. Para metas com a mesma data exata, a prioridade adotada é DIA, MES, TRIMESTRE e ANO, com desempate pelo maior ID. O parâmetro legado `dias` continua limitando snapshots. A base original pode conter vários na mesma data. Não se deduzem médias, acumulados ou metas retroativas sem uma regra de agregação.
5. Planos concluídos por flag ou status e planos cancelados ficam fora dos abertos. O tempo cadastrado e a soma dos pilares são campos distintos. Os pilares seguem a ordem definida no cadastro. A listagem de PIAPs traz até cinco comentários recentes e o resumo traz todos. O evento anterior deve pertencer ao mesmo PIAP e terminar no nível de origem do evento atual. Um vínculo inválido mantém o ID original com detalhe anterior nulo.
6. Foram removidos o estado global mutável, os caches sem invalidação, as conexões por linha, o despacho manual por prefixo de URL e os retornos de erros internos ao cliente. A API usa 503 para indisponibilidade no healthcheck. As métricas globais antigas do healthcheck foram removidas. Os contadores por resposta de negócio foram mantidos.

## Consultas e carga

As páginas são ordenadas por ID e limitadas antes da expansão das relações. A paginação por chave evita percorrer páginas anteriores. As consultas usam joins e agregações indexadas, inclusive para os vínculos polimórficos de comentário. As chaves primárias de presença e pilares já atendem à busca por reunião. Os [índices complementares](sql/indices.sql) aumentam o custo de escrita e o espaço em disco. A criação normal pode bloquear escritas, portanto planeje uma janela de manutenção para bases em uso.

O gerador escreve lotes de CSV e usa semente reproduzível. A carga reutiliza uma única conexão, verifica cabeçalhos com `COPY ... HEADER MATCH`, sincroniza sequências e executa `ANALYZE`. A troca completa exige opção explícita e não usa CASCADE. Um erro de CSV durante a substituição no banco isolado preservou as 20.000 reuniões e o próximo ID 20.001.

Na massa original havia 20.000 presenças de outra planta. O gerador antigo percorria uma lista de 15 pessoas em passos de 5 e, ao repetir, saltava para o ID global seguinte. Também havia 16.479 reuniões concluídas sem quatro KPIs distintos, 19.992 divergências de tempo entre reunião e soma dos pilares e 5.933 primeiras etapas com origem diferente do nível da reunião. Divergências de cronômetro e origem podem exigir interpretação operacional. A leitura preserva o histórico. A nova massa vincula participantes à planta, gera quatro medições por reunião concluída, deriva o cronômetro dos pilares e inicia o escalonamento no nível da reunião.

## Otimização das consultas MVC

O [leitor](src/Refatoracao.Infrastructure/Postgres.cs) separa as listagens com filtros das páginas simples. O texto de cada variante é montado uma vez por tipo. O cursor e o limite usam `$1` e `$2`. Os demais valores chegam como parâmetros tipados. O painel, o resumo e as páginas simples usam comandos preparados por conexão. A primeira preparação pode exigir uma troca adicional com o servidor. As consultas filtradas deixam o PostgreSQL planejar conforme os valores informados.

- O [painel](src/Refatoracao.Infrastructure/Dashboard.cs) limita os snapshots antes de selecionar as datas distintas. Para 30 snapshots em 9 datas, o catálogo passou de 120 buscas para 4 e as medições de 120 para 36. Cada snapshot mantém seus próprios valores quando falta uma medição. Uma medição existente com valor nulo mantém sua origem.
- Os [PIAPs](src/Refatoracao.Infrastructure/Ocorrencias.cs) selecionam os comentários de cada anomalia antes de buscar os autores em conjunto. A agregação mantém a ordem por data e ID e devolve uma lista vazia quando não há comentários.
- O [script de índices](sql/indices.sql) cobre o filtro combinado de planta, nível e turno, a contagem de planos abertos e a prioridade das metas. Mantenha o `CASE` do turno, o predicado de abertura e a ordenação das metas alinhados entre consultas e índices. Em uma atualização, `--indices` preserva um eventual `ix_meta_periodo` antigo. Em instalações novas, `ix_meta_prioridade` já inclui as suas três colunas iniciais.
- A [carga](tools/Refatoracao.Carga/Program.cs) sincroniza as 12 sequências com um bloco transacional enviado ao PostgreSQL. Antes eram 24 comandos enviados pelo cliente. O bloco usa a sequência associada à coluna e mantém o rollback de `ALTER SEQUENCE ... RESTART`.

### Medições antes e depois desta revisão

Duas versões Release da API .NET 10 em Windows, PostgreSQL 16.16 local e os mesmos CSVs originais em esquemas separados. Os dados e a ordem coincidiram em 94 comparações HTTP, ignorando apenas `tempo_ms`. Cada linha mostra a mediana de 21 chamadas por versão, alternando a ordem dos clientes após aquecimento. Os blocos são acessos a buffers compartilhados, incluindo acertos em memória, medidos separadamente com `EXPLAIN (ANALYZE, BUFFERS, TIMING OFF)` e os mesmos parâmetros, sem preparar o comando.

| Cenário | HTTP antes (ms) | HTTP depois (ms) | Blocos antes → depois |
| --- | ---: | ---: | ---: |
| Painel da planta 1, 30 snapshots | 7,68 | 3,88 | 1.401 → 282 |
| Painel da planta 1, 10 snapshots | 4,18 | 2,88 | 494 → 101 |
| Resumo da reunião 2 | 5,27 | 2,37 | 118 → 70 |
| Reuniões da planta 1, N1, turno A, limite 100 | 4,58 | 3,39 | 1.188 → 783 |
| Reuniões, página padrão | 2,27 | 1,97 | 100 → 90 |
| PIAPs abertos, top3, limite 100 | 7,74 | 6,41 | 888 → 639 |
| PIAPs, página padrão | 2,69 | 2,57 | 89 → 77 |
| Escalonamentos N4 para N5, limite 100 | 3,15 | 3,05 | 510 → 510 |
| Escalonamentos, página padrão | 2,03 | 2,04 | 48 → 48 |
| Saúde do serviço | 0,92 | 1,03 | — |

O healthcheck manteve o mesmo `SELECT 1`. Ele e a página padrão de escalonamentos não apresentaram ganho consistente. As medições são sequenciais em ambiente local. A distribuição dos dados afeta os ganhos, especialmente a quantidade de datas repetidas no painel. Para medir a API atual, use `.\scripts\medir.ps1 -Detalhado -Aquecimento 10 -Amostras 21`.

## Comparação histórica com o legado .NET 8

Windows, PostgreSQL 16.16 local, CSVs originais, mesmos índices nas duas execuções, builds Release. O legado foi executado com o prefixo de escuta restrito a localhost. Uma chamada de aquecimento por rota precedeu dez chamadas HTTP sequenciais com o mesmo cliente. A tabela mostra medianas de tempo até a leitura do corpo. O [script de medição](scripts/medir.ps1) aceita `-Base` e `-Amostras`. Os tempos são locais e dependem do custo de conexão, especialmente porque o legado desativa o pool.

| GET | Comandos SQL antes → depois | Legado (ms) | MVC (ms) |
| --- | ---: | ---: | ---: |
| /health | 1 → 1 | 44,91 | 1,34 |
| /api/reunioes | 61 → 1 | 2.634,43 | 4,01 |
| /api/reunioes?plantaId=1&nivel=N1 | 61 → 1 | 2.653,72 | 3,15 |
| /api/dashboard/1 | 96 → 1 | 4.200,22 | 5,17 |
| /api/piaps | 45 → 1 | 2.059,81 | 4,04 |
| /api/escalonamentos | 20 → 1 | 849,50 | 3,00 |
| /api/reunioes/2/resumo | 31 → 1 | 1.352,64 | 6,32 |

Foi usado `EXPLAIN (ANALYZE, BUFFERS)` nos cinco comandos de negócio. A revisão identificou um conflito de aliases no vínculo dos comentários de plano, corrigido e coberto por teste de integração. O plano final busca pelo tipo e pelo ID do plano. As medições não cobrem tráfego concorrente. A carga inicial dos 14 CSVs originais levou 11,52 s na instância isolada, sem medir o tempo de instalação do PostgreSQL.
