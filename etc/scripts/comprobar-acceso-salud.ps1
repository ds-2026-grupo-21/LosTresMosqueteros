param(
    [uri]$BaseUrl = 'https://localhost:44312'
)

$ErrorActionPreference = 'Stop'
if (!$env:HEALTH_TEST_USER_TOKEN -or !$env:HEALTH_TEST_MONITOR_TOKEN) {
    throw 'Configurá HEALTH_TEST_USER_TOKEN y HEALTH_TEST_MONITOR_TOKEN con tokens de dos cuentas de prueba.'
}
if (!$BaseUrl.IsLoopback -or $BaseUrl.Scheme -ne 'https') {
    throw 'La comprobación requiere una API HTTPS local.'
}

function Read-HealthRoute($Path, $Token) {
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $client = [Net.Http.HttpClient]::new($handler)
    try {
        $client.DefaultRequestHeaders.Accept.ParseAdd('application/json')
        if ($Token) {
            $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token)
        }
        $response = $client.GetAsync([uri]::new($BaseUrl, $Path)).GetAwaiter().GetResult()
        [pscustomobject]@{
            StatusCode = [int]$response.StatusCode
            Content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        }
    } finally {
        $client.Dispose()
    }
}

$public = Read-HealthRoute '/health-status'
$summary = $public.Content | ConvertFrom-Json
if ($public.StatusCode -ne 200 -or $summary.status -ne 'Healthy' -or
    ($summary.PSObject.Properties.Name | Where-Object { $_ -notin 'status','entries' }) -or
    @($summary.entries.PSObject.Properties.Name | Where-Object { $_ }).Count) {
    throw 'La respuesta pública debe limitarse al estado general.'
}

foreach ($route in '/health-details','/health-api','/health-ui') {
    $anonymous = Read-HealthRoute $route
    $user = Read-HealthRoute $route $env:HEALTH_TEST_USER_TOKEN
    $monitor = Read-HealthRoute $route $env:HEALTH_TEST_MONITOR_TOKEN
    if ($anonymous.StatusCode -notin 302,401 -or $user.StatusCode -ne 403 -or $monitor.StatusCode -ne 200) {
        throw "Acceso inesperado en $route (anónimo $($anonymous.StatusCode), usuario $($user.StatusCode), monitoreo $($monitor.StatusCode))."
    }
    if ($route -eq '/health-details' -and
        ($monitor.Content | ConvertFrom-Json).checks.'LosTresMosqueteros DbContext Check' -ne 'Healthy') {
        throw 'Falta el resultado del chequeo de base de datos.'
    }
    Write-Output "$route correcto"
}
