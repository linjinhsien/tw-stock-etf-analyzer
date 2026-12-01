<#
.SYNOPSIS
  Downloads live responses from TWSE and TPEx and trims them into small test samples under
  tests/TwStock.Infrastructure.Tests/TestData (REQ-TST-2). Each sample keeps the edge cases the parsers must handle.
  Run again when an exchange changes its format, then re-run the tests.
#>
$ErrorActionPreference = 'Stop'
[System.Text.Encoding]::RegisterProvider([System.Text.CodePagesEncodingProvider]::Instance)
$big5 = [System.Text.Encoding]::GetEncoding(950)
$utf8 = New-Object System.Text.UTF8Encoding($false)
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'tests\TwStock.Infrastructure.Tests\TestData'
New-Item -ItemType Directory -Force $out | Out-Null

function Get-Json($url) { Start-Sleep 3; Invoke-RestMethod $url -TimeoutSec 120 }
function Save-Json($name, $value) {
    $json = ConvertTo-Json @($value) -Depth 5
    [IO.File]::WriteAllText((Join-Path $out $name), $json, $utf8)
    Write-Output "$name : $(@($value).Count) rows"
}

# BWIBBU_ALL: normal rows plus empty P/E and empty yield.
$b = Get-Json 'https://openapi.twse.com.tw/v1/exchangeReport/BWIBBU_ALL'
Save-Json 'bwibbu_all.json' ($b | Where-Object { $_.Code -in '1101', '1213', '1218', '2330', '2886' })

# STOCK_DAY_ALL: ETFs, stocks, a negative change, a row without prices, a REIT (01001T).
$s = Get-Json 'https://openapi.twse.com.tw/v1/exchangeReport/STOCK_DAY_ALL'
Save-Json 'stock_day_all.json' ($s | Where-Object { $_.Code -in '0050', '0056', '00878', '2330', '00632R', '00643K', '01001T' })

# TPEx mainboard quotes: bond ETF, no-trade rows ("----"), a stock with "+", preferred share, ETN.
$t = Get-Json 'https://www.tpex.org.tw/openapi/v1/tpex_mainboard_quotes'
$plus = $t | Where-Object { $_.SecuritiesCompanyCode -match '^\d{4}$' -and $_.Change -like '+*' } | Select-Object -First 1
$noTrade = $t | Where-Object { $_.Close -eq '----' } | Select-Object -First 2
Save-Json 'tpex_mainboard_quotes.json' (@($t | Where-Object { $_.SecuritiesCompanyCode -in '00679B', '8349A', '020001' }) + @($plus) + @($noTrade))

# Holiday schedule for one year (TWSE site, Gregorian dates, includes "first/last trading day" notices).
$h = Get-Json 'https://www.twse.com.tw/rwd/zh/holidaySchedule/holidaySchedule?date=20260101&response=json'
[IO.File]::WriteAllText((Join-Path $out 'holiday_2026.json'), (ConvertTo-Json $h -Depth 5), $utf8)
Write-Output "holiday_2026.json : $($h.data.Count) rows"

# ISIN lists (MS950 HTML, ~10 MB each): keep the header, every section header, the first 3 rows of each section
# and a few named codes, then the closing markup. Written back in MS950 so decoding is tested.
function Trim-Isin($mode, $name, [string[]]$keep) {
    Start-Sleep 3
    $bytes = (Invoke-WebRequest "https://isin.twse.com.tw/isin/C_public.jsp?strMode=$mode" -TimeoutSec 180).RawContentStream.ToArray()
    $html = $big5.GetString($bytes)
    $first = $html.IndexOf('<tr><td bgcolor=#FAFAD2 colspan=7')
    $last = $html.LastIndexOf('</tr>') + 5
    $rows = [regex]::Matches($html.Substring($first, $last - $first), '<tr>.*?</tr>', 'Singleline')
    $sb = [Text.StringBuilder]::new($html.Substring(0, $first))
    $inSection = 0
    foreach ($r in $rows) {
        $v = $r.Value
        if ($v.Contains('colspan=7')) { [void]$sb.Append($v); $inSection = 0; continue }
        $code = ([regex]::Match($v, '<td bgcolor=#FAFAD2>([^\u3000<]+)')).Groups[1].Value
        if ($inSection -lt 3 -or $keep -contains $code) { [void]$sb.Append($v) }
        $inSection++
    }
    [void]$sb.Append($html.Substring($last))
    [IO.File]::WriteAllBytes((Join-Path $out $name), $big5.GetBytes($sb.ToString()))
    Write-Output "$name : $((Get-Item (Join-Path $out $name)).Length) bytes"
}

Trim-Isin 2 'isin_twse.html' @('0050', '0056', '00878', '2330', '006208')
Trim-Isin 4 'isin_tpex.html' @('00679B', '00720B', '6488')
