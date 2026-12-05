$ErrorActionPreference = "Stop"
$solutionRoot = Join-Path $PSScriptRoot "../.."

$job = Start-Job -Name "DbMigrator" -ScriptBlock {
    $ErrorActionPreference = "Stop"
    Set-Location -LiteralPath (Join-Path $using:solutionRoot "src/LosTresMosqueteros.DbMigrator")
    dotnet run

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet run (DbMigrator) exited with code $LASTEXITCODE"
    }
}

try {
    Wait-Job -Job $job | Out-Null
    # Native tools can write warnings to stderr; keep them visible without failing completed jobs.
    Receive-Job -Job $job -ErrorAction Continue

    if ($job.State -ne 'Completed') {
        [Console]::Error.WriteLine("Job '$($job.Name)' ended in state '$($job.State)'")
        exit 1
    }
}
finally {
    Remove-Job -Job $job -Force -ErrorAction Continue
}

exit 0
