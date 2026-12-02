<#
.SYNOPSIS
  Builds Tables 4, 4b (p95, max, load time) and 5 (markdown) from real harness output.
  Nothing is invented: a cell is "n/a" when its data is missing.

.EXAMPLE
  .\corpus\tools\make_tables.ps1 -Data data\runtime -OutFile data\tables.md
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
function Ms2($ms) { if ($null -eq $ms) { "n/a" } else { $ms.ToString("0.00", $inv) } }
function Pct($a, $b) { if ($null -eq $a -or $null -eq $b -or $b -eq 0) { "n/a" } else { (($a - $b) / $b * 100).ToString("+0.0;-0.0;0.0", $inv) } }

# ---- Environment / Machine ----
$envBlock = ""
$sessionFiles = @(Get-ChildItem $Data -Filter "session_*.json" -ErrorAction SilentlyContinue | Sort-Object Name)
$sampleTick = Get-ChildItem $Data -Filter "P*_run*.csv" -ErrorAction SilentlyContinue | Select-Object -First 1
$dotnetRuntime = "n/a"
if ($sampleTick) {
    foreach ($line in (Get-Content $sampleTick.FullName -TotalCount 8)) {
        if ($line -match 'dotnet=([^\s]+(?:\s+[^\s]+)?)\s+os=') { $dotnetRuntime = $Matches[1].Trim() }
    }
}
if ($sessionFiles.Count -gt 0) {
    $sess = Get-Content $sessionFiles[0].FullName -Raw | ConvertFrom-Json
    $envBlock = @"
**Test environment** (from ``$($sessionFiles[0].Name)``):
- **CPU:** $($sess.cpu.Trim()) ($($sess.cores) cores / $($sess.logical_processors) logical processors)
- **RAM:** $($sess.ram_gb) GB
- **GPU:** $($sess.gpu)
- **OS:** $($sess.os)
- **Godot:** $($sess.godot_version)
- **.NET:** $dotnetRuntime runtime (SDKs: $($sess.dotnet_sdks))
- **Git commit:** ``$($sess.git_commit)`` (dirty: $($sess.harness_files_dirty), on battery: $($sess.on_battery))

"@
}

# ---- Load summary.csv ----
$sumPath = Join-Path $Data "summary.csv"
$rows = @()
if (Test-Path $sumPath) { $rows = Import-Csv $sumPath | Where-Object { $_.valid -eq "true" } }
$invalid = if (Test-Path $sumPath) { (Import-Csv $sumPath | Where-Object { $_.valid -ne "true" }).Count } else { 0 }

$patterns = "P01_ring", "P02_fan", "P03_speed_rings", "P04_spiral", "P05_pulses", "P06_growing", "P07_flower", "P08_windmill", "P09_two_phase", "P10_boss"

# per pattern x treatment: median over runs of median_total_us, p95_total_us, max_total_us, load_ms
$medUs = @{}; $p95Us = @{}; $maxUs = @{}; $loadMs = @{}
foreach ($p in $patterns) {
    foreach ($t in $treat) {
        $sub = @($rows | Where-Object { $_.pattern -eq $p -and $_.treatment -eq $t })
        $medUs["$p|$t"]  = Med @($sub | ForEach-Object { [double]::Parse($_.median_total_us, $inv) })
        $p95Us["$p|$t"]  = Med @($sub | ForEach-Object { [double]::Parse($_.p95_total_us, $inv) })
        $maxUs["$p|$t"]  = Med @($sub | ForEach-Object { [double]::Parse($_.max_total_us, $inv) })
        $loadMs["$p|$t"] = Med @($sub | ForEach-Object { [double]::Parse($_.load_ms, $inv) })
    }
}

# ---- Table 4: median per-frame time (ms) ----
$sb = [Text.StringBuilder]::new()
[void]$sb.AppendLine("| Pattern | BulletScript (ms) | JSON (ms) | C# (ms) | BulletScript vs C# (%) | JSON vs C# (%) |")
[void]$sb.AppendLine("| --- | --- | --- | --- | --- | --- |")
foreach ($p in $patterns) {
    $b = $medUs["$p|bulletscript"]; $j = $medUs["$p|json"]; $c = $medUs["$p|csharp"]
    [void]$sb.AppendLine("| $($p.Substring(0,3)) | $(Ms $b) | $(Ms $j) | $(Ms $c) | $(Pct $b $c) | $(Pct $j $c) |")
}
$mb = Med @($patterns | Where-Object { $null -ne $medUs["$_|bulletscript"] } | ForEach-Object { $medUs["$_|bulletscript"] })
$mj = Med @($patterns | Where-Object { $null -ne $medUs["$_|json"] } | ForEach-Object { $medUs["$_|json"] })
$mc = Med @($patterns | Where-Object { $null -ne $medUs["$_|csharp"] } | ForEach-Object { $medUs["$_|csharp"] })
[void]$sb.AppendLine("| Median of corpus | $(Ms $mb) | $(Ms $mj) | $(Ms $mc) | $(Pct $mb $mc) | $(Pct $mj $mc) |")
$table4 = $sb.ToString()

# ---- Table 4b: p95, max tick time (ms) and load time (ms) ----
$sb2 = [Text.StringBuilder]::new()
[void]$sb2.AppendLine("| Pattern | BS p95 (ms) | JSON p95 (ms) | C# p95 (ms) | BS max (ms) | JSON max (ms) | C# max (ms) | BS load (ms) | JSON load (ms) | C# load (ms) |")
[void]$sb2.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |")
foreach ($p in $patterns) {
    [void]$sb2.AppendLine("| $($p.Substring(0,3)) | $(Ms $p95Us["$p|bulletscript"]) | $(Ms $p95Us["$p|json"]) | $(Ms $p95Us["$p|csharp"]) | $(Ms $maxUs["$p|bulletscript"]) | $(Ms $maxUs["$p|json"]) | $(Ms $maxUs["$p|csharp"]) | $(Ms2 $loadMs["$p|bulletscript"]) | $(Ms2 $loadMs["$p|json"]) | $(Ms2 $loadMs["$p|csharp"]) |")
}
$p95b = Med @($patterns | Where-Object { $null -ne $p95Us["$_|bulletscript"] } | ForEach-Object { $p95Us["$_|bulletscript"] })
$p95j = Med @($patterns | Where-Object { $null -ne $p95Us["$_|json"] } | ForEach-Object { $p95Us["$_|json"] })
$p95c = Med @($patterns | Where-Object { $null -ne $p95Us["$_|csharp"] } | ForEach-Object { $p95Us["$_|csharp"] })
$maxb = Med @($patterns | Where-Object { $null -ne $maxUs["$_|bulletscript"] } | ForEach-Object { $maxUs["$_|bulletscript"] })
$maxj = Med @($patterns | Where-Object { $null -ne $maxUs["$_|json"] } | ForEach-Object { $maxUs["$_|json"] })
$maxc = Med @($patterns | Where-Object { $null -ne $maxUs["$_|csharp"] } | ForEach-Object { $maxUs["$_|csharp"] })
$lb   = Med @($patterns | Where-Object { $null -ne $loadMs["$_|bulletscript"] } | ForEach-Object { $loadMs["$_|bulletscript"] })
$lj   = Med @($patterns | Where-Object { $null -ne $loadMs["$_|json"] } | ForEach-Object { $loadMs["$_|json"] })
$lc   = Med @($patterns | Where-Object { $null -ne $loadMs["$_|csharp"] } | ForEach-Object { $loadMs["$_|csharp"] })
[void]$sb2.AppendLine("| Median of corpus | $(Ms $p95b) | $(Ms $p95j) | $(Ms $p95c) | $(Ms $maxb) | $(Ms $maxj) | $(Ms $maxc) | $(Ms2 $lb) | $(Ms2 $lj) | $(Ms2 $lc) |")
$table4b = $sb2.ToString()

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
$capNote = ""
$capPath = Join-Path $Data "capacity_summary_runs.csv"
$capRawPath = Join-Path $Data "capacity.csv"
$capRaw = if (Test-Path $capRawPath) { Import-Csv $capRawPath } else { @() }
if (Test-Path $capPath) {
    $c = Import-Csv $capPath
    foreach ($t in $treat) {
        $v = @($c | Where-Object { $_.treatment -eq $t } | ForEach-Object { [double]$_.max_passing_peak_active })
        $failed = @($capRaw | Where-Object { $_.treatment -eq $t -and $_.passed -eq "false" })
        if ($v.Count) {
            $m = "{0:N0}" -f (Med $v)
            $cap[$t] = if ($failed.Count -gt 0) { $m } else { "at least $m" }
        }
        else { $cap[$t] = "n/a" }
    }
    $failLevels = @($capRaw | Where-Object { $_.passed -eq "false" } | ForEach-Object { [int]$_.peak_active_bullets } | Sort-Object -Unique)
    if ($failLevels.Count -gt 0) {
        $capNote = " Higher level tested and failed: $($failLevels -join ', ') concurrent bullets (degradation threshold reached in all failed runs)."
    }
    else {
        $capNote = " No tested level reached the degradation threshold; values are lower bounds."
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
$envBlock**Table 4.** Median per-frame execution time (ms, ``fire+step+flush`` per 60 Hz physics tick) per pattern and treatment. Each cell is the median over valid runs of the per-run median; "vs C#" = (treatment - C#) / C# x 100. Source: ``summary.csv`` ($($rows.Count) valid runs, $invalid invalid excluded; runs per cell: $($runsPer.Minimum) to $($runsPer.Maximum)).

$table4
**Table 4b.** 95th-percentile tick time, maximum tick time, and load time (compile / parse / build, ``load_ms``) per pattern and treatment (median over $($runsPer.Maximum) valid runs).

$table4b
**Table 5.** Allocation and capacity results. GC allocation = median over all recorded ticks of ``alloc_bytes`` (KB). Capacity = median over runs of the largest passing ``peak_active_bullets``. Degradation threshold: median fire+step+flush time above 8 ms over 60 consecutive ticks, or frame rate below 60 FPS for 60 consecutive frames.$capNote

$table5
"@
if ($OutFile) { Set-Content -Encoding utf8 $OutFile $text }
Write-Host $text
