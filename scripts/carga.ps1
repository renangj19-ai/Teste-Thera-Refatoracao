[CmdletBinding()]
param([switch]$Substituir, [switch]$Regenerar)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if (-not $env:PGR_DB_PASSWORD) { throw 'Defina PGR_DB_PASSWORD para o banco local.' }
    if ($env:ConnectionStrings__Postgres -or ($env:PGR_DB_HOST -and $env:PGR_DB_HOST -notin 'localhost','127.0.0.1')) {
        throw 'Este script atende ao Compose local. Para um banco externo use Refatoracao.Carga diretamente.'
    }
    $dotnet = 'dotnet'
    if (Test-Path "$HOME\.dotnet\sdk\10.*") { $dotnet = "$HOME\.dotnet\dotnet.exe" }
    if ($Regenerar -or -not (Test-Path 'sql/dados/reuniao.csv')) {
        node scripts/gerar-dados.js
        if ($LASTEXITCODE) { throw 'Falha ao gerar os CSVs.' }
    }
    docker compose up -d --wait pgr-postgres
    if ($LASTEXITCODE) { throw 'PostgreSQL indisponível.' }
    $opcoes = @()
    if ($Substituir) { $opcoes += '--substituir' }
    & $dotnet run --project tools/Refatoracao.Carga -- @opcoes
    if ($LASTEXITCODE) { throw 'Carga não aplicada.' }
}
finally {
    Pop-Location
}
