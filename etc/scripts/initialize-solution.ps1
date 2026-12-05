$ErrorActionPreference = "Stop"
$solutionRoot = Join-Path $PSScriptRoot "../.."

function Write-StudioStep([string]$Message) {
    [Console]::Out.WriteLine("[STUDIO:STEP] $Message")
    [Console]::Out.Flush()
}

Write-StudioStep "Building solution"
Push-Location -LiteralPath $solutionRoot
try {
    dotnet build
    if ($LASTEXITCODE -ne 0) {
        [Console]::Error.WriteLine("dotnet build FAILED with exit code $LASTEXITCODE")
        exit 1
    }
}
finally {
    Pop-Location
}

$jobs = @()
try {
    Write-StudioStep "Installing client-side libraries"
    $jobs += Start-Job -Name "InstallLibs" -ScriptBlock {
        $ErrorActionPreference = "Stop"
        Set-Location -LiteralPath (Join-Path $using:solutionRoot "src/LosTresMosqueteros.HttpApi.Host")
        abp install-libs

        if ($LASTEXITCODE -ne 0) {
            throw "abp install-libs exited with code $LASTEXITCODE"
        }
    }

    $jobs += Start-Job -Name "DbMigrator" -ScriptBlock {
        $ErrorActionPreference = "Stop"
        Set-Location -LiteralPath (Join-Path $using:solutionRoot "src/LosTresMosqueteros.DbMigrator")
        dotnet run

        if ($LASTEXITCODE -ne 0) {
            throw "dotnet run (DbMigrator) exited with code $LASTEXITCODE"
        }
    }

    Write-StudioStep "Waiting for initialization jobs"
    while (($jobs | Where-Object { $_.State -eq 'Running' }).Count -gt 0) {
        $running = ($jobs | Where-Object { $_.State -eq 'Running' } | ForEach-Object { $_.Name }) -join ', '
        if (-not [string]::IsNullOrWhiteSpace($running)) {
            Write-StudioStep "Running: $running"
        }
        Start-Sleep -Seconds 2
    }

    Wait-Job -Job $jobs | Out-Null
    # Native tools can write warnings to stderr; keep them visible without failing completed jobs.
    $jobs | Receive-Job -ErrorAction Continue

    $incompleteJobs = @($jobs | Where-Object { $_.State -ne 'Completed' })
    foreach ($job in $incompleteJobs) {
        [Console]::Error.WriteLine("Job '$($job.Name)' ended in state '$($job.State)'")
    }
    if ($incompleteJobs.Count -gt 0) {
        exit 1
    }
}
finally {
    if ($jobs.Count -gt 0) {
        Remove-Job -Job $jobs -Force -ErrorAction Continue
    }
}

exit 0
