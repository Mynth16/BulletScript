<#
.SYNOPSIS
  Builds Tables 4 and 5 (markdown) from real harness output. Nothing is invented: a cell is "n/a" when its data is missing.

.EXAMPLE
  .\corpus\tools\make_tables.ps1 -Data data\runtime            # after run_all.ps1 (bench and capacity)
#>
param(
    [string]$Data = "data\runtime",
    [string]$OutFile = ""
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture
$treat = "bulletscript", "json", "csharp"

function Med([double[]]$v) {
    if (-not $v -or $v.Count -eq 0) { return $null }
    $s = $v | Sort-Object
    $n = $s.Count
    if ($n % 2) { return $s[($n - 1) / 2] } else { return ($s[$n / 2 - 1] + $s[$n / 2]) / 2 }
}
function Ms($us) { if ($null -eq $us) { "n/a" } else { ($us / 1000).ToString("0.0000", $inv) } }
function Pct($a, $b) { if ($null -eq $a -or $null -eq $b -or $b -eq 0) { "n/a" } else { (($a - $b) / $b * 100).ToString("+0.0;-0.0;0.0", $inv) } }

# ---- Table 4: median per-frame time (ms) ----
$sumPath = Join-Path $Data "summary.csv"
$rows = @()
if (Test-Path $sumPath) { $rows = Import-Csv $sumPath | Where-Object { $_.valid -eq "true" } }
$invalid = if (Test-Path $sumPath) { (Import-Csv $sumPath | Where-Object { $_.valid -ne "true" }).Count } else { 0 }

# per pattern x treatment: median over runs of each run's median_total_us
$val = @{}
foreach ($p in ($rows.pattern | Sort-Object -Unique)) {
    foreach ($t in $treat) {
        $v = @($rows | Where-Object { $_.pattern -eq $p -and $_.treatment -eq $t } | ForEach-Object { [double]::Parse($_.median_total_us, $inv) })
        $val["$p|$t"] = Med $v
        $val["$p|$t|n"] = $v.Count
    }
}
$patterns = "P01_ring", "P02_fan", "P03_speed_rings", "P04_spiral", "P05_pulses", "P06_growing", "P07_flower", "P08_windmill", "P09_two_phase", "P10_boss"

$sb = [Text.StringBuilder]::new()
[void]$sb.AppendLine("| Pattern | BulletScript (ms) | JSON (ms) | C# (ms) | BulletScript vs C# (%) | JSON vs C# (%) |")
[void]$sb.AppendLine("| --- | --- | --- | --- | --- | --- |")
foreach ($p in $patterns) {
    $b = $val["$p|bulletscript"]; $j = $val["$p|json"]; $c = $val["$p|csharp"]
    [void]$sb.AppendLine("| $($p.Substring(0,3)) | $(Ms $b) | $(Ms $j) | $(Ms $c) | $(Pct $b $c) | $(Pct $j $c) |")
}
$mb = Med @($patterns | Where-Object { $null -ne $val["$_|bulletscript"] } | ForEach-Object { $val["$_|bulletscript"] })
$mj = Med @($patterns | Where-Object { $null -ne $val["$_|json"] } | ForEach-Object { $val["$_|json"] })
$mc = Med @($patterns | Where-Object { $null -ne $val["$_|csharp"] } | ForEach-Object { $val["$_|csharp"] })
[void]$sb.AppendLine("| Median of corpus | $(Ms $mb) | $(Ms $mj) | $(Ms $mc) | $(Pct $mb $mc) | $(Pct $mj $mc) |")
$table4 = $sb.ToString()

$runsPer = ($rows | Group-Object pattern, treatment | ForEach-Object Count | Measure-Object -Minimum -Maximum)

# ---- Table 5: allocations and capacity ----
$allocKb = @{}
foreach ($t in $treat) {
    $vals = New-Object System.Collections.Generic.List[double]
    foreach ($r in ($rows | Where-Object { $_.treatment -eq $t })) {
        $f = Join-Path $Data ("{0}_{1}_run{2:00}.csv" -f $r.pattern, $t, [int]$r.run)
        if (Test-Path $f) {
            foreach ($line in [IO.File]::ReadLines($f)) {
                if ($line.StartsWith("#") -or $line.StartsWith("pattern,")) { continue }
                $vals.Add([double]::Parse(($line -split ",")[8], $inv) / 1024)
            }
        }
    }
    $allocKb[$t] = if ($vals.Count) { (Med $vals.ToArray()).ToString("0.000", $inv) } else { "n/a" }
}

$cap = @{}
$capPath = Join-Path $Data "capacity_summary_runs.csv"
if (Test-Path $capPath) {
    $c = Import-Csv $capPath
    foreach ($t in $treat) {
        $v = @($c | Where-Object { $_.treatment -eq $t } | ForEach-Object { [double]$_.max_passing_peak_active })
        $cap[$t] = if ($v.Count) { "{0:N0}" -f (Med $v) } else { "n/a" }
    }
}
else { foreach ($t in $treat) { $cap[$t] = "n/a" } }

$table5 = @"
| Measure | BulletScript | JSON | C# |
| --- | --- | --- | --- |
| GC allocations per frame (median, KB) | $($allocKb.bulletscript) | $($allocKb.json) | $($allocKb.csharp) |
| Max concurrent bullets before frame-time degradation | $($cap.bulletscript) | $($cap.json) | $($cap.csharp) |
"@

$text = @"
**Table 4.** Median per-frame execution time (ms, ``fire+step+flush`` per 60 Hz physics tick) per pattern and treatment. Each cell is the median over valid runs of the per-run median; "vs C#" = (treatment - C#) / C# x 100. Source: ``summary.csv`` ($($rows.Count) valid runs, $invalid invalid excluded; runs per cell: $($runsPer.Minimum) to $($runsPer.Maximum)).

$table4
**Table 5.** Allocation and capacity results. GC allocation = median over all recorded ticks of ``alloc_bytes`` (KB). Capacity = median over runs of the largest passing ``peak_active_bullets``. Degradation threshold: median fire+step+flush time above 8 ms over 60 consecutive ticks, or frame rate below 60 FPS for 60 consecutive frames.

$table5
"@
if ($OutFile) { Set-Content -Encoding utf8 $OutFile $text }
Write-Host $text
