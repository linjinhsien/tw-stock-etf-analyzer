<#
.SYNOPSIS
  Mutation check for the property tests: breaks Indicators.cs on purpose, one change at a time,
  and reports which properties fail. A property that never fails on a real bug proves nothing.
  The file is restored from a byte-exact backup after the run, even on error, so uncommitted edits are safe.
.EXAMPLE
  pwsh tools/mutation-check.ps1
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$file = 'src/TwStock.Core/Analysis/Indicators.cs'

$path = Join-Path $root $file
$backup = [IO.File]::ReadAllBytes($path)
$original = [Text.Encoding]::UTF8.GetString($backup)

$mutations = @(
    @{ Name = 'SMA divides by period + 1';        From = 'result[i] = sum / period;';                              To = 'result[i] = sum / (period + 1);' },
    @{ Name = 'RSI can exceed 100';               From = 'return 100m - (100m / (1m + (avgGain / avgLoss)));';     To = 'return 110m - (100m / (1m + (avgGain / avgLoss)));' },
    @{ Name = 'Bollinger lower band above middle'; From = 'lower[i] = mean - (width * std);';                      To = 'lower[i] = mean + (width * std) + 1m;' }
)

$survived = 0
try {
    foreach ($m in $mutations) {
        if (-not $original.Contains($m.From)) { Write-Host "SKIP  $($m.Name): pattern not found"; $survived++; continue }
        [IO.File]::WriteAllText($path, $original.Replace($m.From, $m.To))
        $out = dotnet test tests/TwStock.Core.Tests --nologo --filter 'FullyQualifiedName~Properties' 2>&1 | Out-String
        $failed = [regex]::Matches($out, '(?m)^\s+Failed TwStock\.Core\.Tests\.Properties\.\w+\.(\w+)') | ForEach-Object { $_.Groups[1].Value }
        if ($failed) { Write-Host "KILLED   $($m.Name)  <- $($failed -join ', ')" }
        else { Write-Host "SURVIVED $($m.Name)"; $survived++ }
    }
}
finally {
    [IO.File]::WriteAllBytes($path, $backup)
}
Write-Host "Survivors: $survived"
exit ([int]($survived -gt 0))
