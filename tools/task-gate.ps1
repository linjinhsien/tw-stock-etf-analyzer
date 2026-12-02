<#
.SYNOPSIS
  Task gate used by the Kiro hook .kiro/hooks/task-gate.kiro.hook.
  Runs build, the four test projects and the traceability check; stops at the first failure.
  Test projects are run one by one so a running TwStock.App.exe (which locks its output DLLs)
  does not block them.
#>
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$env:DOTNET_CLI_UI_LANGUAGE = 'en'

function Step($name, [scriptblock]$run) {
    Write-Host "== $name"
    & $run
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $name (exit $LASTEXITCODE)"; exit $LASTEXITCODE }
}

foreach ($project in 'Core', 'Infrastructure', 'Query', 'UI') {
    Step "test $project" { dotnet test "tests/TwStock.$project.Tests" --nologo -v q }
}
Step 'traceability' { pwsh -NoProfile -File tools/check-traceability.ps1 }
Write-Host 'Task gate passed.'
