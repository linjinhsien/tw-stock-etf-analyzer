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

# T-13 monthly history (November 2026), saved as returned.
function Save-Raw($name, $url, [switch]$AllowError) {
    Start-Sleep 3
    $r = Invoke-WebRequest $url -TimeoutSec 120 -UserAgent 'tw-stock-etf-analyzer/0.1' -SkipHttpErrorCheck:$AllowError
    [IO.File]::WriteAllBytes((Join-Path $out $name), $r.RawContentStream.ToArray())
    Write-Output "$name : HTTP $($r.StatusCode), $($r.RawContentLength) bytes"
}

$p1 = [DateTimeOffset]::new(2026, 11, 1, 0, 0, 0, [TimeSpan]::FromHours(8)).ToUnixTimeSeconds()
$p2 = [DateTimeOffset]::new(2026, 12, 1, 0, 0, 0, [TimeSpan]::FromHours(8)).ToUnixTimeSeconds()
Save-Raw 'twse_stock_day_2330_202611.json' 'https://www.twse.com.tw/rwd/zh/afterTrading/STOCK_DAY?date=20261101&stockNo=2330&response=json'
Save-Raw 'twse_stock_day_nodata.json' 'https://www.twse.com.tw/rwd/zh/afterTrading/STOCK_DAY?date=20261101&stockNo=6488&response=json'
Save-Raw 'tpex_trading_stock_00679B_202611.json' 'https://www.tpex.org.tw/www/zh-tw/afterTrading/tradingStock?code=00679B&date=2026/11/01&response=json'
Save-Raw 'tpex_trading_stock_nodata.json' 'https://www.tpex.org.tw/www/zh-tw/afterTrading/tradingStock?code=2330&date=2026/11/01&response=json'
Save-Raw 'yahoo_chart_2330_202611.json' "https://query1.finance.yahoo.com/v8/finance/chart/2330.TW?period1=$p1&period2=$p2&interval=1d&includePrePost=false"
Save-Raw 'yahoo_chart_00679B_202611.json' "https://query1.finance.yahoo.com/v8/finance/chart/00679B.TWO?period1=$p1&period2=$p2&interval=1d&includePrePost=false"
Save-Raw 'yahoo_chart_notfound.json' "https://query1.finance.yahoo.com/v8/finance/chart/9999X.TW?period1=$p1&period2=$p2&interval=1d" -AllowError

# T-14 realtime, institutional flows and ETF NAV. Trimmed to a few rows.
Save-Raw 'mis_getstockinfo.json' 'https://mis.twse.com.tw/stock/api/getStockInfo.jsp?ex_ch=tse_2330.tw|tse_0050.tw|otc_00679B.tw|tse_9999.tw&json=1&delay=0'
Save-Raw 't86_holiday.json' 'https://www.twse.com.tw/rwd/zh/fund/T86?date=20261009&selectType=ALLBUT0999&response=json'
Save-Raw 'tpex_insti_holiday.json' 'https://www.tpex.org.tw/www/zh-tw/insti/dailyTrade?type=Daily&sect=EW&date=2026/10/09&response=json'
$t86 = Get-Json 'https://www.twse.com.tw/rwd/zh/fund/T86?date=20261130&selectType=ALLBUT0999&response=json'
$t86.data = @($t86.data | Where-Object { $_[0].Trim() -in '0050', '2330', '00878' })
[IO.File]::WriteAllText((Join-Path $out 't86_20261130.json'), (ConvertTo-Json $t86 -Depth 10 -Compress), $utf8)
$tpi = Get-Json 'https://www.tpex.org.tw/www/zh-tw/insti/dailyTrade?type=Daily&sect=EW&date=2026/11/30&response=json'
$tpi.tables[0].data = @($tpi.tables[0].data | Where-Object { $_[0] -in '00679B', '6488' })
[IO.File]::WriteAllText((Join-Path $out 'tpex_insti_20261130.json'), (ConvertTo-Json $tpi -Depth 10 -Compress), $utf8)
$nav = Get-Json 'https://mis.twse.com.tw/stock/data/all_etf.txt'
foreach ($g in $nav.a1) { if ($g.msgArray) { $g.msgArray = @($g.msgArray | Where-Object { $_.a -in '0050', '0056', '00878', '00679B', '00955', '00423A' }) } }
$nav.a1 = @($nav.a1 | Where-Object { $_.msgArray.Count -gt 0 })
[IO.File]::WriteAllText((Join-Path $out 'all_etf.txt'), (ConvertTo-Json $nav -Depth 10 -Compress), $utf8)
Write-Output 'T-14 samples written'

Trim-Isin 2 'isin_twse.html' @('0050', '0056', '00878', '2330', '006208')
Trim-Isin 4 'isin_tpex.html' @('00679B', '00720B', '6488')
