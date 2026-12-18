# Revisão do projeto Refatoracao | 16/12/2026

> Atualização posterior à revisão. Os [controllers](src/Refatoracao.Api/Controllers) e os [casos de uso](src/Refatoracao.Application/CasosDeUso) foram separados. O achado 4 foi tratado na exposição do vínculo anterior. A aplicação mantém o ID de auditoria e descarta o detalhe de etapas sem progressão ascendente. Os resultados e as referências de linha abaixo descrevem a versão revisada originalmente.

**Recomendação** — Resolver a associação dos KPIs aos snapshots e a validação de cargas vazias antes de usar o painel para decisões operacionais ou substituir uma base preenchida.

Revisei a implementação contra o código .NET 8 em `../pgr-teste-tecnico-senior/legado`, o contrato do desafio e os casos de uso em `docs/use-cases.md` da pasta original. Executei as duas APIs sobre os mesmos CSVs originais, com o legado limitado a localhost. A compilação Release da solução em .NET 10 terminou sem erros ou avisos. Os 112 testes passaram, incluindo os 26 que requerem PostgreSQL. Os experimentos com dados inválidos usaram esquemas separados em uma instância local PostgreSQL 16.16. Esta revisão documenta os achados e preserva o comportamento da aplicação.

## Achados por prioridade

### 1. Alta · O semáforo do detalhe pode contradizer o valor do snapshot

[Dashboard.cs, linhas 47–65](src/Refatoracao.Infrastructure/Dashboard.cs#L47) mantém no topo os valores de `dashboard_snapshot`. Para o detalhe, usa a medição de maior ID da planta, dia e indicador. Todos os snapshots do mesmo dia compartilham essa medição, inclusive os anteriores a uma revisão. O banco não registra qual medição serviu de base para cada snapshot.

Em `GET /api/dashboard/1`, o snapshot 9741 de 29/12/2026 tem OEE de **68,09%**. O detalhe usa a medição 55188, com **91,18% e verde**, sem override. O valor de topo cairia na faixa vermelha. A API só fornece a cor no detalhe.

| Verificação na massa original | Resultado |
| --- | ---: |
| Snapshots com outro registro da mesma planta e data | 11.338 de 12.000 |
| Snapshots com medição de OEE disponível | 9.817 |
| Valores do topo e do detalhe em faixas diferentes | 6.271 de 9.817 |
| Topo na faixa vermelha e detalhe verde | 1.057 |
| Topo na faixa verde e detalhe vermelho | 1.148 |

A massa original gera os valores do snapshot e da medição separadamente. Essas contagens medem divergências na massa sintética, sem indicar qual leitura é correta. O legado também cruzava por dia, mas devolvia até oito medições sem ordenação. A escolha de uma única medição por maior ID foi introduzida na migração. Em 2.366 de 10.568 grupos de planta, dia e indicador, essa medição está associada a uma reunião com início anterior ao de outra reunião do grupo.

**Decisão necessária.** Definir se o painel representa o fechamento histórico ou a última apuração diária. Para histórico, gravar os IDs das medições que compuseram cada snapshot e usar o valor registrado quando a origem for desconhecida. Para apuração diária, separar os valores históricos da leitura atual e explicitar o critério temporal. Acrescentar um teste com dois snapshots do mesmo dia, em faixas distintas, incluindo uma revisão posterior.

### 2. Alta · A substituição aceita uma massa inteiramente vazia

[Refatoracao.Carga/Program.cs, linhas 49–103](tools/Refatoracao.Carga/Program.cs#L49) verifica a existência dos arquivos e os nomes das colunas. Com `--substituir`, 14 CSVs contendo somente os cabeçalhos corretos passaram pelo `COPY` sem erro. O programa confirmou a transação e retornou código 0. O esquema de teste passou de oito reuniões para zero. Sem a opção de substituição, a proteção contra banco ocupado funciona.

O [gerador, linhas 34–46](scripts/gerar-dados.js#L34) também abre os arquivos finais diretamente para escrita. Uma interrupção pode deixar uma massa parcial. A transação protege contra falhas SQL, mas um conjunto incompleto pode ser válido para o banco.

**Correção recomendada.** Gerar em diretório temporário e publicar a massa somente após concluí-la. Antes do commit, validar as contagens das tabelas essenciais e a integridade do lote. Permitir entidades opcionais vazias. Testar CSVs apenas com cabeçalhos e lotes truncados que ainda respeitam as chaves estrangeiras. Manter os registros e as sequências anteriores quando a validação falhar.

### 3. Média · Uma medição não finita derruba duas consultas inteiras

O [esquema, linhas 62–73](sql/schema.sql#L62) permite `NaN` em colunas `FLOAT`. O [leitor, linha 57](src/Refatoracao.Infrastructure/Postgres.cs#L57) desserializa a projeção para propriedades `decimal?`. Uma medição de OEE com `real = 'NaN'` fez `GET /api/dashboard/4` e `GET /api/reunioes/40/resumo` retornarem 500 no cenário isolado. O log apontou `JsonException` no campo `real`. Os testes atuais de texto inválido abrangem o override, que é outra coluna e outro tipo.

**Correção recomendada.** Definir a política para valores não finitos. Rejeitar novas entradas inválidas na carga e tratar o histórico de modo explícito, preservando o restante da resposta. Testar `NaN`, infinitos e ausência de valor em medições, faixas, acumulados e snapshots. Evitar transformar dados inválidos em zero.

### 4. Média · A trilha pode validar um ciclo como sucessão normal

[Ocorrencias.cs, linhas 68–72](src/Refatoracao.Infrastructure/Ocorrencias.cs#L68) verifica se o registro anterior pertence ao mesmo PIAP, termina no nível esperado e possui outro ID. Em um teste com os eventos 20 e 21, o primeiro subia de N1 para N2 e apontava para o segundo. O segundo descia de N2 para N1 e apontava de volta. A API apresentou ambos como anteriores válidos. A consulta termina, mas um consumidor pode percorrer a mesma cadeia indefinidamente.

O [esquema, linhas 111–119](sql/schema.sql#L111) não impõe integridade a `campo_escalonado_id`. Na listagem de PIAPs, a ordem é por nível e ID, sem reconstrução da cadeia.

**Correção recomendada.** Validar níveis existentes, progressão ascendente e vínculo com o mesmo PIAP. Confirmar se saltos de nível são permitidos. Conservar o ID histórico para auditoria e sinalizar vínculos inválidos. Cobrir ciclos, descidas, bifurcações, vínculos inexistentes e eventos fora de ordem.

## Regras que precisam de confirmação

| Regra | Comportamento atual e impacto | Encaminhamento |
| --- | --- | --- |
| Escolha da meta | [Dashboard.cs, linhas 15–22](src/Refatoracao.Infrastructure/Dashboard.cs#L15) exige data exata e prioriza DIA, MES, TRIMESTRE e ANO, depois maior ID. O legado escolhia uma linha sem ordem. Na massa original há 9.100 grupos com mais de um tipo de período, todos sem variação de valor dentro do grupo. | Definir se uma meta mensal gravada no dia 1 vale para o restante do mês e qual meta vence em caso de revisão. |
| Meta prioritária inválida | A consulta seleciona uma linha antes de validar o texto. Com uma meta diária inválida e uma trimestral válida de 93 na mesma data, a API retornou o padrão 85. | Definir se deve usar a próxima meta válida ou o padrão. Adicionar teste que diferencie essas alternativas. |
| Meta e semáforo | [Indicadores.cs, linhas 24–32](src/Refatoracao.Application/Indicadores.cs#L24) calcula a cor pelos limites fixos do cadastro. Uma meta de OEE de 93 e limite verde de 85 permitem que 92 apareça verde. Essa independência já existia no painel legado. | Confirmar se as faixas devem acompanhar a meta vigente. Evitar deduzir fórmula sem especificação. |
| Status do PIAP | A regra, agora em [ListagemPiaps.cs](src/Refatoracao.Application/CasosDeUso/ListagemPiaps.cs), aceita quatro valores. O legado admitia outros códigos alfanuméricos com sublinhado. Um PIAP com status ENCERRADO pôde ser listado sem filtro, mas o filtro correspondente retornou 400. | Definir se o catálogo é fechado. Se for aberto, permitir a consulta dos status já cadastrados. |
| Turnos, datas e acumulados | `dias` mantém o limite de snapshots, podendo retornar vários do mesmo dia. O acumulado continua vindo de uma coluna já gravada. | Especificar se o produto exige dias distintos ou acumulados por mês, trimestre e ano. O contrato de seis GETs não define fórmulas de recomposição nem comandos de reprocessamento. |

## Compatibilidade observada nas seis rotas

| Rota | Resultado |
| --- | --- |
| `/health` | O identificador atual do serviço é `refatoracao`. Saíram `ultimaRequisicaoEm` e `consultasAcumuladas`. Em indisponibilidade, passou de 500 para 503, sem detalhes internos. Verificar sondas e consumidores desses campos. |
| `/api/reunioes` | A primeira página coincidiu com a original, desconsiderando métricas. `plantaId=0` passou de 200 vazio para 400. Turno inválido passou de ignorado para 400. Com `nivel=N1&nivel=N2`, o legado rejeitava e o MVC aplicou somente o primeiro. |
| `/api/dashboard/{plantaId}` | Há quatro KPIs em ordem fixa. Mudaram a seleção de medições e metas, o fallback e a cardinalidade. `dias` fora de 1 a 30 agora retorna 400. ID zero passou de 404 para 400. |
| `/api/piaps` | Na primeira página, foi acrescentado `criado_por_id`. A lista continua limitada a cinco comentários por PIAP. A cadeia agora é ordenada por origem e ID. Valores inválidos de `top3` passaram a retornar 400. |
| `/api/escalonamentos` | A primeira página coincidiu com a original, desconsiderando métricas. O novo filtro do vínculo anterior impede associação direta a outro PIAP. Ainda há o problema de ciclos descrito acima. |
| `/api/reunioes/{id}/resumo` | O 404 de reunião inexistente foi preservado para IDs positivos. O resumo acrescenta meta, tipo de período, justificativa e detalhes de autor e comentários. Na reunião 4, a medição 40004 com OEE de 83,32% passou de verde para amarelo. A mudança corrige o erro anterior e é coerente com as faixas 75 e 85. |

**Outros efeitos de migração.** Os erros de validação usam formatos diferentes dos objetos `erro` do legado. Campos ausentes podem ser `null` onde antes eram texto vazio ou zero. O uso de `timestamp::text` preservou milissegundos no teste com `14:00:00.123`, enquanto o legado formatava até segundos. A API escuta em localhost por padrão e a senha do banco precisa ser configurada. Confirmar os contratos dos clientes e a configuração de implantação antes da troca.

## Melhorias de engenharia

- **Dados de demonstração.** O gerador passou de 12.000 para 3.684 snapshots e de 64.000 para 14.736 metas na semente padrão. Agora todas as metas são diárias e há um único snapshot por planta e dia. A [linha 209 do gerador](scripts/gerar-dados.js#L209) sobrescreve o fechamento pela ordem de geração, que não segue a ordem dos turnos. Isso oculta os casos críticos do painel. Preservar cenários de várias medições, revisões e tipos de meta nos testes.
- **Responsabilidade pelas regras.** A direção das dependências está adequada às consultas. A prioridade de metas está no SQL, o catálogo de status no controller e a direção do OEE depende do nome textual. Usar identificadores estáveis e explicitar essas políticas no domínio ou na aplicação quando definidas. Manter a separação de consultas e da carga administrativa. O escopo atual não exige novas rotas de escrita.
- **Contratos e regressão.** Adicionar testes de contrato com respostas aprovadas do legado, tolerando apenas diferenças intencionais. Priorizar os quatro achados reproduzidos. Separar testes de dados de teste e de leitura da massa original. A cobertura de linhas não verifica todas as relações entre os registros.
- **Desempenho.** Preservar consultas parametrizadas e o pool. A contagem de um comando por rota não mede quantas vezes as subconsultas são executadas. Reavaliar o plano com páginas de 100 itens e datas repetidas, além de medir latência sob concorrência. O teste de requisições simultâneas verifica isolamento dos resultados.

## Reprodução da comparação de OEE

Consulta somente de leitura sobre os CSVs originais, com o cadastro fornecido de um indicador OEE. A faixa do topo é calculada para a auditoria usando os mesmos limites do detalhe. Os números não devem ser extrapolados para dados de produção.

```sql
WITH ultima AS (
    SELECT DISTINCT ON (v.planta_id, v.periodo)
           v.planta_id, v.periodo, v.id, v.real, v.override_valor,
           i.limite_verde AS verde, i.limite_amarelo AS amarelo
    FROM indicador_valor v
    JOIN indicador i ON i.id = v.indicador_id
    WHERE i.nome = 'OEE'
    ORDER BY v.planta_id, v.periodo, v.id DESC
), comparacao AS (
    SELECT s.id, s.oee AS topo, u.verde, u.amarelo,
           coalesce(
               CASE WHEN trim(u.override_valor) ~ '^[+-]?[0-9]+([.,][0-9]+)?$'
                    THEN replace(trim(u.override_valor), ',', '.')::float8 END,
               u.real
           ) AS detalhe
    FROM dashboard_snapshot s
    JOIN ultima u USING (planta_id, periodo)
), faixas AS (
    SELECT *,
           CASE WHEN topo >= verde THEN 1 WHEN topo >= amarelo THEN 2 ELSE 3 END AS faixa_topo,
           CASE WHEN detalhe >= verde THEN 1 WHEN detalhe >= amarelo THEN 2 ELSE 3 END AS faixa_detalhe
    FROM comparacao
    WHERE topo IS NOT NULL AND detalhe IS NOT NULL AND verde >= amarelo
)
SELECT count(*) AS comparaveis,
       count(*) FILTER (WHERE faixa_topo <> faixa_detalhe) AS faixas_diferentes,
       count(*) FILTER (WHERE faixa_topo = 3 AND faixa_detalhe = 1) AS vermelho_para_verde,
       count(*) FILTER (WHERE faixa_topo = 1 AND faixa_detalhe = 3) AS verde_para_vermelho
FROM faixas;
```
