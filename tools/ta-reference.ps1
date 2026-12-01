<#
.SYNOPSIS
  Independent reference implementation (PowerShell, double precision) of the T-05 indicators.
  Prints the 60-point sample series and the expected values used in tests/TwStock.Core.Tests/IndicatorReferenceTests.cs (REQ-TA-5).
  Re-run after changing a formula and update the test constants only if the change is intended.
#>
# Independent reference implementation (PowerShell, double precision) used to produce fixed expected values for T-05 tests.
$n = 60
$close = @(); $high = @(); $low = @()
for ($i = 0; $i -lt $n; $i++) {
    $c = [math]::Round(100 + 8 * [math]::Sin($i / 4.0) + 0.35 * $i + 2 * [math]::Cos($i * 1.7), 2)
    $close += $c
    $high += [math]::Round($c + 1.2 + 0.5 * [math]::Abs([math]::Sin($i)), 2)
    $low  += [math]::Round($c - 1.1 - 0.4 * [math]::Abs([math]::Cos($i)), 2)
}
"CLOSE: " + (($close | ForEach-Object { $_.ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + 'm' }) -join ', ')
"HIGH: " + (($high | ForEach-Object { $_.ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + 'm' }) -join ', ')
"LOW: " + (($low | ForEach-Object { $_.ToString('0.00', [Globalization.CultureInfo]::InvariantCulture) + 'm' }) -join ', ')

function Sma($d, $p, $i) { if ($i -lt $p - 1) { return $null }; $s = 0; for ($j = $i - $p + 1; $j -le $i; $j++) { $s += $d[$j] }; $s / $p }

function EmaSeries($d, $p) {
    $r = @(); $m = 2.0 / ($p + 1); $ema = $null; $valid = 0
    for ($i = 0; $i -lt $d.Count; $i++) {
        if ($null -eq $d[$i]) { $r += ,$null; continue }
        if ($valid -lt $p - 1) { $r += ,$null }
        elseif ($valid -eq $p - 1) {
            $vals = @($d | Where-Object { $null -ne $_ } | Select-Object -First $p); $ema = ($vals | Measure-Object -Sum).Sum / $p; $r += ,$ema
        }
        else { $ema = ($d[$i] - $ema) * $m + $ema; $r += ,$ema }
        $valid++
    }
    ,$r
}

function RsiWilder($d, $p, $idx) {
    $ag = 0; $al = 0
    for ($i = 1; $i -le $p; $i++) { $ch = $d[$i] - $d[$i-1]; if ($ch -gt 0) { $ag += $ch } else { $al -= $ch } }
    $ag /= $p; $al /= $p
    for ($i = $p + 1; $i -le $idx; $i++) { $ch = $d[$i] - $d[$i-1]; $g = [math]::Max($ch, 0); $l = [math]::Max(-$ch, 0); $ag = ($ag * ($p - 1) + $g) / $p; $al = ($al * ($p - 1) + $l) / $p }
    if ($al -eq 0) { if ($ag -eq 0) { return 50 } else { return 100 } }
    100 - 100 / (1 + $ag / $al)
}

function RsiSimple($d, $p, $idx) {
    $ag = 0; $al = 0
    for ($i = $idx - $p + 1; $i -le $idx; $i++) { $ch = $d[$i] - $d[$i-1]; if ($ch -gt 0) { $ag += $ch } else { $al -= $ch } }
    $ag /= $p; $al /= $p
    if ($al -eq 0) { if ($ag -eq 0) { return 50 } else { return 100 } }
    100 - 100 / (1 + $ag / $al)
}

$K = @(); $D = @(); $pk = 50.0; $pd = 50.0
for ($i = 0; $i -lt $n; $i++) {
    if ($i -lt 8) { $K += ,$null; $D += ,$null; continue }
    $hn = ($high[($i-8)..$i] | Measure-Object -Maximum).Maximum; $ln = ($low[($i-8)..$i] | Measure-Object -Minimum).Minimum
    $rsv = if ($hn -eq $ln) { 50 } else { ($close[$i] - $ln) / ($hn - $ln) * 100 }
    $pk = $pk * 2 / 3 + $rsv / 3; $pd = $pd * 2 / 3 + $pk / 3; $K += $pk; $D += $pd
}

$e12 = EmaSeries $close 12; $e26 = EmaSeries $close 26
$dif = @(); for ($i = 0; $i -lt $n; $i++) { if ($null -eq $e12[$i] -or $null -eq $e26[$i]) { $dif += ,$null } else { $dif += ($e12[$i] - $e26[$i]) } }
$sig = EmaSeries $dif 9

function Boll($d, $p, $i) { $m = Sma $d $p $i; $s = 0; for ($j = $i - $p + 1; $j -le $i; $j++) { $s += [math]::Pow($d[$j] - $m, 2) }; $sd = [math]::Sqrt($s / $p); @(($m + 2 * $sd), $m, ($m - 2 * $sd)) }

foreach ($i in 40, 59) {
    $b = Boll $close 20 $i
    "idx $i : MA5={0:F6} MA10={1:F6} MA20={2:F6} MA60={3} RSIw={4:F6} RSIs={5:F6} K={6:F6} D={7:F6} DIF={8:F6} SIG={9:F6} HIST={10:F6} BU={11:F6} BM={12:F6} BL={13:F6}" -f (Sma $close 5 $i), (Sma $close 10 $i), (Sma $close 20 $i), $(if ($i -ge 59) { '{0:F6}' -f (Sma $close 60 $i) } else { 'null' }), (RsiWilder $close 14 $i), (RsiSimple $close 14 $i), $K[$i], $D[$i], $dif[$i], $sig[$i], ($dif[$i] - $sig[$i]), $b[0], $b[1], $b[2]
}
"first non-null: DIF=" + [array]::IndexOf($dif, ($dif | Where-Object { $null -ne $_ } | Select-Object -First 1)) + " SIG=" + (0..($n-1) | Where-Object { $null -ne $sig[$_] } | Select-Object -First 1)
