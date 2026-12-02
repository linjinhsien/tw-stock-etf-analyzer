<#
.SYNOPSIS
  T-25 requirement traceability check (REQ-TST-1).
  Lists requirement IDs in docs/requirements-ears.md that no test mentions.
  IDs listed in docs/manual-verification.md are accepted as manually verified.
  Exit code 0 when every requirement is covered or manual; 1 otherwise.
.EXAMPLE
  .\tools\check-traceability.ps1
  .\tools\check-traceability.ps1 -Json   # machine-readable output
#>
param([switch]$Json)

$root = Split-Path -Parent $PSScriptRoot
$idPattern = 'REQ-[A-Z0-9]+-\d+'

$requirements = Select-String -Path (Join-Path $root 'docs/requirements-ears.md') -Pattern "^- ($idPattern)" |
    ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object -Unique

$testFiles = Get-ChildItem (Join-Path $root 'tests') -Recurse -Filter *.cs |
    Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' }
$tested = $testFiles | Select-String -Pattern $idPattern -AllMatches |
    ForEach-Object { $_.Matches.Value } | Sort-Object -Unique

$manualFile = Join-Path $root 'docs/manual-verification.md'
$manual = @{}
if (Test-Path $manualFile) {
    Select-String -Path $manualFile -Pattern "^\s*-\s*($idPattern)\b" |
        ForEach-Object { $manual[$_.Matches[0].Groups[1].Value] = $true }
}

$unknown = $tested | Where-Object { $_ -notin $requirements }
$missing = $requirements | Where-Object { $_ -notin $tested -and -not $manual.ContainsKey($_) }
$manualOnly = $requirements | Where-Object { $_ -notin $tested -and $manual.ContainsKey($_) }

$report = [ordered]@{
    Requirements   = $requirements.Count
    CoveredByTests = ($requirements | Where-Object { $_ -in $tested }).Count
    ManualVerified = @($manualOnly).Count
    Missing        = @($missing)
    UnknownInTests = @($unknown)
}

if ($Json) {
    $report | ConvertTo-Json -Depth 3
} else {
    "Requirements:    $($report.Requirements)"
    "Covered by test: $($report.CoveredByTests)"
    "Manual verified: $($report.ManualVerified)"
    if ($missing) { "MISSING (no test, not in manual-verification.md):"; $missing | ForEach-Object { "  $_" } }
    if ($unknown) { "UNKNOWN IDs referenced by tests but absent from requirements:"; $unknown | ForEach-Object { "  $_" } }
}

if ($missing -or $unknown) { exit 1 }
exit 0
