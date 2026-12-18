param(
    [uri]$Base = 'http://localhost:3300/',
    [ValidateRange(2, 1000)][int]$Amostras = 10,
    [ValidateRange(1, 100)][int]$Aquecimento = 1,
    [switch]$Detalhado
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$cliente = [System.Net.Http.HttpClient]::new()
$cliente.BaseAddress = $Base
try {
    $rotas = @(
        'health', 'api/reunioes', 'api/reunioes?plantaId=1&nivel=N1', 'api/dashboard/1',
        'api/piaps', 'api/escalonamentos', 'api/reunioes/2/resumo'
    )
    if ($Detalhado) {
        $rotas += @(
            'api/reunioes?plantaId=1&nivel=N1&turno=A',
            'api/reunioes?plantaId=1&nivel=N1&turno=A&limite=100',
            'api/reunioes?limite=100', 'api/dashboard/1?dias=1', 'api/dashboard/1?dias=30',
            'api/piaps?status=ABERTO&top3=true&limite=100',
            'api/escalonamentos?nivelOrigem=N4&nivelDestino=N5&limite=100',
            'api/reunioes/4/resumo'
        )
    }
    foreach ($rota in $rotas) {
        $tempos = foreach ($n in 1..($Aquecimento + $Amostras)) {
            $relogio = [System.Diagnostics.Stopwatch]::StartNew()
            $json = $cliente.GetStringAsync($rota).GetAwaiter().GetResult()
            $relogio.Stop()
            if ($n -gt $Aquecimento) { $relogio.Elapsed.TotalMilliseconds }
        }
        $ordenados = $tempos | Sort-Object
        $meio = [int][Math]::Floor($Amostras / 2)
        $mediana = if ($Amostras % 2) { $ordenados[$meio] }
                   else { ($ordenados[$meio - 1] + $ordenados[$meio]) / 2 }
        [pscustomobject]@{
            Rota = $rota
            MedianaMs = [Math]::Round($mediana, 2)
            P95Ms = [Math]::Round($ordenados[[Math]::Ceiling(0.95 * $Amostras) - 1], 2)
            ConsultasSql = ($json | ConvertFrom-Json).consultas_sql
        }
    }
}
finally {
    $cliente.Dispose()
}
