#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")/.."
: "${PGR_DB_PASSWORD:?Defina PGR_DB_PASSWORD para o banco local}"
if [ -n "${ConnectionStrings__Postgres:-}" ] || { [ "${PGR_DB_HOST:-localhost}" != localhost ] && [ "${PGR_DB_HOST:-}" != 127.0.0.1 ]; }; then
    echo "Para um banco externo use Refatoracao.Carga diretamente." >&2
    exit 1
fi
if [ "${1:-}" = --regenerar ]; then
    node scripts/gerar-dados.js
    shift
elif [ ! -f sql/dados/reuniao.csv ]; then
    node scripts/gerar-dados.js
fi
docker compose up -d --wait pgr-postgres
dotnet run --project tools/Refatoracao.Carga -- "$@"
