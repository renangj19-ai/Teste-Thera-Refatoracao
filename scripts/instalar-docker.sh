#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")/.."

export REFATORACAO_PORTA="${1:-3300}"
case "$REFATORACAO_PORTA" in
    *[!0-9]*|0*|??????*) echo 'Informe uma porta entre 1 e 65535.' >&2; exit 2 ;;
esac
if [ "$REFATORACAO_PORTA" -gt 65535 ] || [ "$#" -gt 1 ]; then
    echo 'Uso: sh scripts/instalar-docker.sh [porta]' >&2
    exit 2
fi
command -v curl >/dev/null || { echo 'Instale o curl para validar a API.' >&2; exit 1; }
docker compose version >/dev/null
if [ "$(docker info --format '{{.OSType}}')" != linux ]; then
    echo 'Inicie o Docker em modo de containers Linux.' >&2
    exit 1
fi

senha() {
    od -An -N32 -tx1 /dev/urandom | tr -d ' \n'
}
if [ ! -e .env.docker ]; then
    (umask 077; set -C; printf 'REFATORACAO_DB_PASSWORD=%s\nREFATORACAO_API_PASSWORD=%s\n' "$(senha)" "$(senha)" > .env.docker)
fi

compose() {
    docker compose --env-file .env.docker -f compose.docker.yml "$@"
}
compose config --quiet
compose up -d --build
url="http://127.0.0.1:$REFATORACAO_PORTA"
tentativa=0
while [ "$tentativa" -lt 30 ]; do
    if curl -fs --max-time 3 "$url/health" | grep -q '"servico":"refatoracao"' &&
        curl -fs --max-time 5 "$url/api/reunioes?limite=1" >/dev/null; then
        printf 'Refatoracao instalada. %s/health\nReunioes: %s/api/reunioes\n' "$url" "$url"
        exit 0
    fi
    tentativa=$((tentativa + 1))
    sleep 2
done
compose ps -a
echo 'A API nao conseguiu consultar o banco. Confira os logs dos servicos api e carga.' >&2
exit 1
