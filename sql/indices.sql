-- Índices complementares ao esquema legado. As PKs de presença e pilares já começam por reuniao_id.
CREATE INDEX IF NOT EXISTS ix_reuniao_planta_nivel_id ON reuniao (planta_id, nivel, id);
CREATE INDEX IF NOT EXISTS ix_reuniao_planta_id ON reuniao (planta_id, id);
CREATE INDEX IF NOT EXISTS ix_reuniao_nivel_id ON reuniao (nivel, id);
-- Mesmas faixas de horário da listagem. Com os três filtros o índice já entrega a página em ordem.
CREATE INDEX IF NOT EXISTS ix_reuniao_planta_nivel_turno_id ON reuniao (
    planta_id, nivel, (CASE
        WHEN inicio::time >= '06:00' AND inicio::time < '14:00' THEN 'A'
        WHEN inicio::time >= '14:00' AND inicio::time < '22:00' THEN 'B'
        WHEN inicio IS NOT NULL THEN 'C'
    END), id
);
CREATE INDEX IF NOT EXISTS ix_plano_reuniao ON plano_acao (reuniao_id, id);
CREATE INDEX IF NOT EXISTS ix_plano_aberto ON plano_acao (reuniao_id)
    WHERE concluido IS NOT TRUE AND upper(coalesce(status, '')) NOT IN ('CONCLUIDO', 'CANCELADO');
CREATE INDEX IF NOT EXISTS ix_piap_reuniao ON piap (reuniao_id, id);
CREATE INDEX IF NOT EXISTS ix_piap_status ON piap (upper(status), id);
CREATE INDEX IF NOT EXISTS ix_escalonamento_piap ON escalonamento (piap_id, nivel_origem, id);
CREATE INDEX IF NOT EXISTS ix_escalonamento_niveis ON escalonamento (nivel_origem, nivel_destino, id);
CREATE INDEX IF NOT EXISTS ix_comentario_entidade ON comentario
    (entidade_tipo, entidade_id, criado_em DESC NULLS LAST, id DESC);
CREATE INDEX IF NOT EXISTS ix_snapshot_planta ON dashboard_snapshot
    (planta_id, periodo DESC NULLS LAST, id DESC);
CREATE INDEX IF NOT EXISTS ix_valor_reuniao ON indicador_valor (reuniao_id, indicador_id, id);
CREATE INDEX IF NOT EXISTS ix_valor_kpi ON indicador_valor (planta_id, periodo, indicador_id, id DESC);
-- A primeira entrada corresponde à meta escolhida pelo dashboard e pelo resumo.
CREATE INDEX IF NOT EXISTS ix_meta_prioridade ON meta_indicador (
    planta_id, indicador_id, periodo,
    (CASE tipo_periodo WHEN 'DIA' THEN 1 WHEN 'MES' THEN 2
        WHEN 'TRIMESTRE' THEN 3 WHEN 'ANO' THEN 4 ELSE 5 END), id DESC
) INCLUDE (valor, tipo_periodo);
