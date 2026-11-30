param(
    [Parameter(Mandatory)][string]$DomainXml,
    [Parameter(Mandatory)][string]$ApplicationXml
)

$ErrorActionPreference = 'Stop'
if ((Resolve-Path -LiteralPath $DomainXml).Path -eq (Resolve-Path -LiteralPath $ApplicationXml).Path) { throw 'Se requieren dos informes distintos.' }
$lineas = @{}
foreach ($archivo in @($DomainXml, $ApplicationXml)) {
    [xml]$informe = Get-Content -LiteralPath $archivo -Raw
    $modulos = @($informe.SelectNodes('/coverage/packages/package') | ForEach-Object { $_.GetAttribute('name') })
    $esperado = if ($archivo -eq $DomainXml) { 'LosTresMosqueteros.Domain' } else { 'LosTresMosqueteros.Application' }
    if ($esperado -notin $modulos -or ($modulos | Where-Object { $_ -notin @('LosTresMosqueteros.Domain','LosTresMosqueteros.Application') })) {
        throw "Revisar los módulos y CodeCoverage.runsettings en $archivo"
    }
    foreach ($clase in $informe.SelectNodes('/coverage/packages/package/classes/class')) {
        $ruta = $clase.GetAttribute('filename').Replace('\', '/')
        if ($ruta -notmatch '(?:^|/)(src/LosTresMosqueteros\.(?:Domain|Application)/.+)$') {
            throw "No se reconoce la ruta de código fuente: $ruta"
        }
        $fuente = $Matches[1]
        foreach ($linea in $clase.SelectNodes('lines/line')) {
            $clave = $fuente + ':' + $linea.GetAttribute('number')
            $lineas[$clave] = $lineas[$clave] -or ([int]$linea.GetAttribute('hits') -gt 0)
        }
    }
}
if ($lineas.Count -eq 0) { throw 'Los informes no contienen líneas ejecutables.' }
$cubiertas = @($lineas.Values | Where-Object { $_ }).Count
[pscustomobject]@{
    Cubiertas = $cubiertas
    Validas = $lineas.Count
    Porcentaje = [math]::Round(100.0 * $cubiertas / $lineas.Count, 2)
}
