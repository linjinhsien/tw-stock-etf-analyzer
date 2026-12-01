<#
.SYNOPSIS
  Adds or replaces string resources in SharedResource.resx (en-US) and SharedResource.zh-TW.resx from a
  tab-separated file with columns: key, en-US text, zh-TW text. Keeps both files in sync (REQ-L10N-10).
.EXAMPLE
  .\tools\add-resources.ps1 -Table .\tools\resources\alerts.tsv
#>
param([Parameter(Mandatory)][string]$Table)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$files = @{
    en = Join-Path $root 'src\TwStock.UI\Resources\SharedResource.resx'
    zh = Join-Path $root 'src\TwStock.UI\Resources\SharedResource.zh-TW.resx'
}

$rows = Get-Content $Table -Encoding UTF8 | Where-Object { $_ -and -not $_.StartsWith('#') } | ForEach-Object {
    $c = $_ -split "`t"
    if ($c.Count -ne 3) { throw "Expected 3 tab-separated columns: $_" }
    [pscustomobject]@{ Key = $c[0].Trim(); En = $c[1]; Zh = $c[2] }
}

foreach ($lang in 'en', 'zh') {
    $path = $files[$lang]
    [xml]$doc = Get-Content $path -Raw -Encoding UTF8
    foreach ($r in $rows) {
        $text = if ($lang -eq 'en') { $r.En } else { $r.Zh }
        $node = $doc.root.data | Where-Object { $_.name -eq $r.Key } | Select-Object -First 1
        if (-not $node) {
            $node = $doc.CreateElement('data')
            $node.SetAttribute('name', $r.Key)
            $node.SetAttribute('xml:space', 'preserve')
            $value = $doc.CreateElement('value')
            [void]$node.AppendChild($value)
            [void]$doc.root.AppendChild($node)
        }
        $node.value = $text
    }
    $settings = New-Object System.Xml.XmlWriterSettings
    $settings.Indent = $true
    $settings.Encoding = New-Object System.Text.UTF8Encoding($false)
    $writer = [System.Xml.XmlWriter]::Create($path, $settings)
    $doc.Save($writer)
    $writer.Dispose()
}

Write-Output "Updated $($rows.Count) keys in both resource files."
