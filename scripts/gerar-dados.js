#!/usr/bin/env node
'use strict';

const fs = require('node:fs');
const path = require('node:path');

const seed = Number(process.env.SEED || process.argv[2] || 20261130);
if (!Number.isInteger(seed)) throw new Error('SEED deve ser inteiro');
let state = seed >>> 0;
const rand = () => {
  state = (1664525 * state + 1013904223) >>> 0;
  return state / 4294967296;
};
const int = (a, b) => Math.floor(rand() * (b - a + 1)) + a;
const pick = (arr) => arr[int(0, arr.length - 1)];
const pickWeighted = (pairs) => {
  const r = rand();
  let acc = 0;
  for (const [val, w] of pairs) {
    acc += w;
    if (r <= acc) return val;
  }
  return pairs[pairs.length - 1][0];
};
const esc = (v) => {
  const s = String(v ?? '');
  return /[",\n\r]/.test(s) ? '"' + s.replaceAll('"', '""') + '"' : s;
};

const out = path.resolve(__dirname, '../sql/dados');
fs.mkdirSync(out, { recursive: true });

// Mantém em memória apenas um lote por arquivo e as chaves usadas pelas relações.
function csv(name, header) {
  const fd = fs.openSync(path.join(out, name), 'w');
  let buffer = header.join(',') + '\n';
  function flush() {
    fs.writeFileSync(fd, buffer);
    buffer = '';
  }
  return {
    add(row) {
      buffer += row.map(esc).join(',') + '\n';
      if (buffer.length >= 65536) flush();
    },
    close() { flush(); fs.closeSync(fd); }
  };
}

function writeCsv(name, header, rows) {
  const file = csv(name, header);
  for (const row of rows) file.add(row);
  file.close();
}

const DIAS_SEMANA = [
  'domingo',
  'segunda-feira',
  'terça-feira',
  'quarta-feira',
  'quinta-feira',
  'sexta-feira',
  'sábado',
];

const NOMES_PLANTAS = [
  ['Unidade Industrial Alfa', 'PL-01'],
  ['Unidade Industrial Beta', 'PL-02'],
  ['Unidade Industrial Gama', 'PL-03'],
  ['Unidade Industrial Delta', 'PL-04'],
  ['Unidade Industrial Épsilon', 'PL-05'],
  ['Unidade Industrial Zeta', 'PL-06'],
  ['Unidade Industrial Eta', 'PL-07'],
  ['Unidade Industrial Teta', 'PL-08'],
  ['Unidade Industrial Iota', 'PL-09'],
  ['Unidade Industrial Kappa', 'PL-10'],
  ['Unidade Industrial Lambda', 'PL-11'],
  ['Unidade Industrial Mi', 'PL-12'],
];

const plants = NOMES_PLANTAS.map(([nome, codigo], i) => [i + 1, nome, codigo, true]);
writeCsv('planta.csv', ['id', 'nome', 'codigo', 'ativa'], plants);

const CARGOS = [
  ['Operador de Linha', 0.40],
  ['Técnico de Processo', 0.22],
  ['Supervisor de Turno', 0.16],
  ['Coordenador de Área', 0.12],
  ['Gerente de Manufatura', 0.07],
  ['Diretor Industrial', 0.03],
];
const people = Array.from({ length: 180 }, (_, i) => [
  i + 1,
  `Colaborador Simulado ${String(i + 1).padStart(3, '0')}`,
  `colaborador${i + 1}@simulado.local`,
  pickWeighted(CARGOS),
  (i % 12) + 1,
]);
writeCsv('pessoa.csv', ['id', 'nome', 'email', 'cargo', 'planta_id'], people);

const pillars = [
  [1, 'Segurança', 1],
  [2, 'Qualidade', 2],
  [3, 'Entrega', 3],
  [4, 'Custo', 4],
  [5, 'Gente', 5],
  [6, 'Meio Ambiente', 6],
];
writeCsv('pilar.csv', ['id', 'descricao', 'ordem'], pillars);

const inds = [
  [1, 'Delay', '%', 8.0, 4.0, 8.0],
  [2, 'Speed Loss', '%', 10.0, 5.0, 10.0],
  [3, 'Waste', '%', 5.0, 2.5, 5.0],
  [4, 'OEE', '%', 85.0, 85.0, 75.0],
];
writeCsv('indicador.csv', ['id', 'nome', 'unidade', 'meta', 'limite_verde', 'limite_amarelo'], inds);

// Gera calendário de 365 dias com maior peso em dias úteis
const allDates = [];
const workDates = [];
for (let i = 0; i < 365; i++) {
  const d = new Date(Date.UTC(2026, 0, 1 + i));
  const iso = d.toISOString().slice(0, 10);
  const dow = d.getUTCDay();
  const entry = { iso, diaSemana: DIAS_SEMANA[dow], isWorkday: dow >= 1 && dow <= 5 };
  allDates.push(entry);
  if (entry.isWorkday) workDates.push(entry);
}
const pickDate = () => (rand() < 0.85 ? pick(workDates) : pick(allDates));

const TURNOS = [
  ['07:00:00', '07:45:00'],
  ['15:00:00', '15:45:00'],
  ['23:00:00', '23:40:00'],
];
const NIVEIS = [
  ['N1', 0.45],
  ['N2', 0.25],
  ['N3', 0.15],
  ['N4', 0.10],
  ['N5', 0.05],
];
const STATUS_REUNIAO = [
  ['CONCLUIDA', 0.82],
  ['EM_ANDAMENTO', 0.08],
  ['AGENDADA', 0.06],
  ['CANCELADA', 0.04],
];

function sampleKpi(indId) {
  if (indId === 1) return Number((0.5 + rand() * 13.5).toFixed(2)); // Delay %
  if (indId === 2) return Number((1.0 + rand() * 15.0).toFixed(2)); // Speed Loss %
  if (indId === 3) return Number((0.2 + rand() * 8.3).toFixed(2));  // Waste %
  return Number((58.0 + rand() * 36.0).toFixed(2));                 // OEE %
}

const STATUS_PLANO = [
  ['EM_ANDAMENTO', 0.42],
  ['CONCLUIDO', 0.33],
  ['NAO_INICIADO', 0.18],
  ['CANCELADO', 0.07],
];
const STATUS_PIAP = [
  ['ABERTO', 0.35],
  ['EM_ANALISE', 0.20],
  ['EM_TRATATIVA', 0.25],
  ['CONCLUIDO', 0.20],
];
const arquivos = {
  reuniao: csv('reuniao.csv', ['id', 'planta_id', 'nivel', 'data_reuniao', 'dia_semana', 'inicio', 'fim', 'status', 'campo_timer_segundos', 'resumo_texto']),
  presenca: csv('reuniao_usuario.csv', ['reuniao_id', 'pessoa_id', 'presente', 'papel']),
  pauta: csv('reuniao_pilar.csv', ['reuniao_id', 'pilar_id', 'timer_segundos', 'observacao']),
  valor: csv('indicador_valor.csv', ['id', 'planta_id', 'reuniao_id', 'indicador_id', 'periodo', 'real', 'acumulado', 'override_valor', 'origem', 'payload']),
  meta: csv('meta_indicador.csv', ['id', 'planta_id', 'indicador_id', 'periodo', 'valor', 'tipo_periodo']),
  snapshot: csv('dashboard_snapshot.csv', ['id', 'planta_id', 'periodo', 'delay', 'speed_loss', 'waste', 'oee', 'kpi_json', 'recalculado']),
  plano: csv('plano_acao.csv', ['id', 'reuniao_id', 'planta_id', 'dono_id', 'descricao', 'prazo', 'status', 'semaforo', 'concluido']),
  piap: csv('piap.csv', ['id', 'planta_id', 'reuniao_id', 'criado_por', 'problema', 'impacto', 'acao_imediata', 'top3', 'go_and_see', 'suporte_solicitado', 'status', 'criado_em']),
  etapa: csv('escalonamento.csv', ['id', 'piap_id', 'nivel_origem', 'nivel_destino', 'campo_escalonado_id', 'motivo', 'criado_em']),
  comentario: csv('comentario.csv', ['id', 'entidade_tipo', 'entidade_id', 'pessoa_id', 'texto', 'criado_em']),
};

const porPlanta = new Map(plants.map(([id]) => [id, people.filter(p => p[4] === id).map(p => p[0])]));
const concluidas = [];
const fechamentos = new Map();
let medicaoId = 0;

function adicionarDias(data, dias) {
  const dia = new Date(data);
  dia.setUTCDate(dia.getUTCDate() + dias);
  return dia.toISOString().slice(0, 10);
}

function medir(reuniao) {
  const { id, planta, data, inicio } = reuniao;
  const valores = [];
  for (const [indicador] of inds) {
    const real = sampleKpi(indicador);
    const ajuste = rand() < 0.08 ? sampleKpi(indicador) : null;
    const efetivo = ajuste ?? real;
    const acumulado = Number((efetivo * (0.92 + rand() * 0.16)).toFixed(2));
    const origem = ajuste !== null ? 'OVERRIDE_MANUAL' : pick(['TELEMETRIA', 'SISTEMA']);
    const payload = ajuste !== null
      ? { justificativa: 'Falha de telemetria', valor_original: real, seed }
      : { fonte: origem, turno: inicio.slice(0, 5), seed };
    arquivos.valor.add([++medicaoId, planta, id, indicador, data, real, acumulado, ajuste, origem, JSON.stringify(payload)]);
    valores.push(efetivo);
  }
  fechamentos.set(`${planta}/${data}`, { planta, data, valores });
}

for (let id = 1; id <= 20000; id++) {
  const { iso: data, diaSemana } = pickDate();
  const planta = int(1, plants.length);
  const nivel = pickWeighted(NIVEIS);
  const [inicio, fim] = pick(TURNOS);
  const status = pickWeighted(STATUS_REUNIAO);
  const realizada = status === 'CONCLUIDA';
  const iniciada = realizada || status === 'EM_ANDAMENTO';
  const equipe = porPlanta.get(planta);
  const primeiro = int(0, equipe.length - 1);
  for (let j = 0; j < 4; j++) {
    const pessoa = equipe[(primeiro + j) % equipe.length];
    const papel = ['Facilitador', 'Secretário', 'Participante', 'Especialista'][j];
    arquivos.presenca.add([id, pessoa, iniciada && (j === 0 || rand() > 0.14), papel]);
  }
  let segundos = 0;
  for (const [pilar, nome] of pillars) {
    const tempo = iniciada ? int(45, 400) : 0;
    segundos += tempo;
    arquivos.pauta.add([id, pilar, tempo, iniciada ? `Pauta de ${nome} revisada na reunião ${id}.` : null]);
  }
  const resumo = realizada ? `Reunião ${nivel} da unidade ${planta} em ${data} com revisão de KPIs e tratativas.` : null;
  arquivos.reuniao.add([id, planta, nivel, data, diaSemana, `${data} ${inicio}`, realizada ? `${data} ${fim}` : null,
    status, segundos, resumo]);
  if (realizada) {
    const reuniao = { id, planta, nivel, data, inicio, fim };
    concluidas.push(reuniao);
    medir(reuniao);
  }
}

let snapshotId = 0;
let metaId = 0;
for (const { planta, data, valores } of fechamentos.values()) {
  const [delay, speed_loss, waste, oee] = valores;
  const payload = { delay, speed_loss, waste, oee, tendencia: pick(['MELHORA', 'ESTAVEL', 'QUEDA']) };
  arquivos.snapshot.add([++snapshotId, planta, data, ...valores, JSON.stringify(payload), rand() < 0.15]);
  for (const [indicador, , , meta] of inds) {
    arquivos.meta.add([++metaId, planta, indicador, data, meta, 'DIA']);
  }
}

const planos = [];
for (let id = 1; id <= 18000; id++) {
  const reuniao = concluidas[(id - 1) % concluidas.length];
  const { planta, data } = reuniao;
  const status = pickWeighted(STATUS_PLANO);
  const concluido = status === 'CONCLUIDO';
  const semaforo = concluido ? 'VERDE' : pick(['VERDE', 'AMARELO', 'VERMELHO']);
  arquivos.plano.add([id, reuniao.id, planta, pick(porPlanta.get(planta)), `Contramedida ${id} para estabilizar a operação.`,
    adicionarDias(data, int(1, 30)), status, semaforo, concluido]);
  planos.push({ id, data, planta });
}

const piaps = [];
let etapaId = 0;
for (let id = 1; id <= 8000; id++) {
  const reuniao = concluidas[id - 1];
  const { planta, nivel, data, inicio, fim } = reuniao;
  arquivos.piap.add([id, planta, reuniao.id, pick(porPlanta.get(planta)),
    `Desvio operacional #${id} na unidade ${planta} durante ritual ${nivel}`,
    `Perda estimada de ${(1 + rand() * 18).toFixed(1)}% de produção`, `Contenção aplicada no turno de ${inicio}`,
    rand() < 0.30, rand() < 0.25, rand() < 0.35, pickWeighted(STATUS_PIAP), `${data} ${inicio}`]);
  piaps.push({ id, data, planta });

  const origem = Number(nivel[1]);
  const saltos = Math.min(5 - origem, pickWeighted([[1, 0.55], [2, 0.30], [3, 0.10], [4, 0.05]]));
  let anterior = null;
  for (let h = 0; h < saltos; h++) {
    const de = 'N' + (origem + h);
    const para = 'N' + (origem + h + 1);
    arquivos.etapa.add([++etapaId, id, de, para, anterior, `Suporte de ${para} solicitado para o PIAP #${id}.`,
      `${adicionarDias(data, h)} ${fim}`]);
    anterior = etapaId;
  }
}

const entidades = { REUNIAO: concluidas, PIAP: piaps, PLANO: planos };
for (let id = 1; id <= 25000; id++) {
  const tipo = pickWeighted([['REUNIAO', 0.45], ['PIAP', 0.30], ['PLANO', 0.25]]);
  const alvo = pick(entidades[tipo]);
  arquivos.comentario.add([id, tipo, alvo.id, pick(porPlanta.get(alvo.planta)),
    `Acompanhamento #${id} de ${tipo} ${alvo.id}. Próximo passo acordado com a equipe.`,
    `${adicionarDias(alvo.data, int(1, 10))} 12:30:00`]);
}
for (const arquivo of Object.values(arquivos)) arquivo.close();
console.log(`seed=${seed} reuniões=20000 medições=${medicaoId} snapshots=${snapshotId} etapas=${etapaId}`);
