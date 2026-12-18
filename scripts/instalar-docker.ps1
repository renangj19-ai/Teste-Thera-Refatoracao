[CmdletBinding()]
param([ValidateRange(1, 65535)][int]$Porta = 3300)

$ErrorActionPreference = 'Stop'
$portaAnterior = $env:REFATORACAO_PORTA
Push-Location (Split-Path -Parent $PSScriptRoot)

function New-SenhaLocalDocker {
    $bytes = New-Object byte[] 32
    $gerador = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $gerador.GetBytes($bytes) } finally { $gerador.Dispose() }
    return [BitConverter]::ToString($bytes).Replace('-', '')
}

try {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw 'Instale o Docker Desktop com o Docker Compose v2.'
    }
    docker compose version | Out-Null
    if ($LASTEXITCODE) { throw 'Docker Compose v2 indisponivel.' }

    # Uma imagem do SDK em um disco quase cheio pode interromper o Docker Desktop.
    $discoDocker = Join-Path $env:LOCALAPPDATA 'Docker\wsl\disk\docker_data.vhdx'
    if (Test-Path -LiteralPath $discoDocker) {
        $unidade = (Get-Item -LiteralPath $discoDocker).PSDrive
        if ($unidade.Free -lt 3GB) {
            throw "Libere pelo menos 3 GB na unidade $($unidade.Name) do Docker Desktop antes do build."
        }
    }

    $verificacao = Start-Job -ScriptBlock { docker info --format '{{.OSType}}' }
    try {
        if (-not (Wait-Job $verificacao -Timeout 20)) { throw 'Docker sem resposta. Verifique o Docker Desktop.' }
        if ((Receive-Job $verificacao) -ne 'linux') { throw 'Inicie o Docker em modo de containers Linux.' }
    } finally {
        Remove-Job $verificacao -Force
    }

    $arquivo = Join-Path (Get-Location) '.env.docker'
    if (-not (Test-Path -LiteralPath $arquivo)) {
        $senhas = "REFATORACAO_DB_PASSWORD=$(New-SenhaLocalDocker)`nREFATORACAO_API_PASSWORD=$(New-SenhaLocalDocker)`n"
        $bytes = [Text.Encoding]::ASCII.GetBytes($senhas)
        $saida = [IO.File]::Open($arquivo, [IO.FileMode]::CreateNew)
        try { $saida.Write($bytes, 0, $bytes.Length) } finally { $saida.Dispose() }
    }

    $env:REFATORACAO_PORTA = "$Porta"
    $compose = @('compose', '--env-file', '.env.docker', '-f', 'compose.docker.yml')
    docker @compose config --quiet
    if ($LASTEXITCODE) { throw 'Configuracao Docker invalida. Confira .env.docker.' }
    docker @compose up -d --build
    if ($LASTEXITCODE) { throw 'Falha na instalacao. Confira os logs do Compose e a porta solicitada.' }

    $url = "http://127.0.0.1:$Porta"
    foreach ($tentativa in 1..30) {
        try {
            $saude = Invoke-RestMethod "$url/health" -TimeoutSec 3
            if ($saude.status -eq 'ok' -and $saude.servico -eq 'refatoracao') {
                Invoke-RestMethod "$url/api/reunioes?limite=1" -TimeoutSec 5 | Out-Null
                Write-Host "Refatoracao instalada. $url/health"
                Write-Host "Reunioes: $url/api/reunioes"
                return
            }
        } catch {
            Write-Verbose $_.Exception.Message
        }
        Start-Sleep -Seconds 2
    }
    docker @compose ps -a
    throw 'A API nao conseguiu consultar o banco. Confira os logs dos servicos api e carga.'
} finally {
    $env:REFATORACAO_PORTA = $portaAnterior
    Pop-Location
}
