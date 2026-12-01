<#
.SYNOPSIS
  Runs the BulletScript runtime benchmark: every pattern x treatment for N runs, in shuffled order,
  one Godot process per pair. Stops at the first failure.

.EXAMPLE
  .\corpus\tools\run_all.ps1 -Godot "C:\path\Godot_v4.7.2-stable_mono_win64_console.exe" -Runs 10
  .\corpus\tools\run_all.ps1 -Godot ... -Mode capacity
  .\corpus\tools\run_all.ps1 -Godot ... -Runs 2 -SkipExport     # reuse the last export
#>
param(
    [Parameter(Mandatory = $true)][string]$Godot,       # Godot 4 Mono console exe (used for the export and the runs)
    [int]$Runs = 10,
    [int]$Seed = 20261201,                               # fixed shuffle seed (printed)
    [ValidateSet("bench", "capacity")][string]$Mode = "bench",
    [int]$Ticks = -1,                                    # override recorded ticks (default 1500 bench / 600 capacity)
    [int]$Warmup = 120,
    [int]$CapRuns = 3,
    [int[]]$CapLevels = @(10, 20, 40, 80, 160, 320, 640, 1280, 2560, 5120),
    [string]$Out = "",                                   # default <repo>/data/runtime
    [string]$Dotnet = "C:\Program Files\dotnet\dotnet.exe",
    [switch]$SkipExport
)
$ErrorActionPreference = "Stop"

$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$corpus = Join-Path $repo "corpus"
$project = Join-Path $repo "bullet-script-demo"
if (-not $Out) { $Out = Join-Path $repo "data\runtime" }
$buildDir = Join-Path $repo "data\build"
$exe = Join-Path $buildDir "BulletScriptBenchmark.exe"
$patterns = "P01_ring","P02_fan","P03_speed_rings","P04_spiral","P05_pulses","P06_growing","P07_flower","P08_windmill","P09_two_phase","P10_boss"
$treatments = "bulletscript","json","csharp"

function Stop-Run([string]$msg) { Write-Host "`nSTOPPED: $msg" -ForegroundColor Red; exit 1 }

$commit = (& git -C $repo rev-parse HEAD).Trim()
$dirty = (& git -C $repo status --porcelain -- bullet-script-demo/benchmark corpus/tools corpus/capacity ':(exclude)*/bin/*' ':(exclude)*/obj/*' ':(exclude)*.uid').Count -gt 0
if ($dirty) { Write-Host "WARNING: uncommitted changes in harness files; the commit hash does not identify this build." -ForegroundColor Yellow }

# Runs Godot with output redirected to a log and a timeout (a bare `& godot` call stalled after export in testing).
function Invoke-Godot([string[]]$GodotArgs, [string]$LogName, [int]$TimeoutSec = 600) {
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $log = Join-Path $buildDir $LogName
    $proc = Start-Process -FilePath $Godot -ArgumentList ($GodotArgs | ForEach-Object { if ($_ -match "\s") { "`"$_`"" } else { $_ } }) -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $null = $proc.Handle   # keeps the handle so ExitCode is readable after exit
    if (-not $proc.WaitForExit($TimeoutSec * 1000)) { $proc.Kill(); Stop-Run "godot $($GodotArgs -join ' ') timed out after ${TimeoutSec}s (log: $log)" }
    $proc.WaitForExit()
    return $proc.ExitCode
}

# ---- build the export once ----
if (-not $SkipExport) {
    Write-Host "Exporting release build to $buildDir"
    New-Item -ItemType Directory -Force $buildDir | Out-Null
    $code = Invoke-Godot @("--headless","--path",$project,"--build-solutions","--quit") "build_solutions.log"
    if ($code -ne 0) { Stop-Run "godot --build-solutions failed ($code); see $buildDir\build_solutions.log" }
    $code = Invoke-Godot @("--headless","--path",$project,"--export-release","Windows Benchmark",$exe) "export.log"
    if ($code -ne 0 -or -not (Test-Path $exe)) { Stop-Run "export failed (exit $code). Are the 4.7.2 Mono export templates installed? See $buildDir\export.log" }
}
if (-not (Test-Path $exe)) { Stop-Run "no export at $exe (run without -SkipExport)" }

# override.cfg next to the exe: main scene + fixed display/physics conditions.
@"
[application]
run/main_scene="res://benchmark/benchmark.tscn"
run/max_fps=0

[display]
window/size/mode=0
window/size/viewport_width=1280
window/size/viewport_height=720
window/vsync/vsync_mode=0

[physics]
common/physics_ticks_per_second=60
"@ | Set-Content -Encoding ascii (Join-Path $buildDir "override.cfg")

New-Item -ItemType Directory -Force $Out | Out-Null

# ---- session header ----
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$gpu = (Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name) -join "; "
$os = Get-CimInstance Win32_OperatingSystem
$session = [ordered]@{
    started_local = (Get-Date).ToString("o"); git_commit = $commit; harness_files_dirty = $dirty; seed = $Seed; mode = $Mode
    cpu = $cpu.Name; cores = $cpu.NumberOfCores; logical_processors = $cpu.NumberOfLogicalProcessors
    ram_gb = [math]::Round($os.TotalVisibleMemorySize / 1MB, 1); gpu = $gpu; os = "$($os.Caption) $($os.Version)"
    godot_version = ((Get-Item $Godot).VersionInfo.ProductVersion); dotnet_sdks = ((& $Dotnet --list-sdks) -join "; ")
    on_battery = [bool](Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Where-Object { $_.BatteryStatus -eq 1 })
}
$session | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $Out "session_$(Get-Date -Format yyyyMMdd_HHmmss).json")
if ($session.on_battery) { Stop-Run "running on battery; plug in first" }

function Invoke-One([string[]]$extra) {
    $args2 = @($exe, "--", "--out", $Out, "--corpus", $corpus, "--commit", $commit, "--warmup", $Warmup) + $extra
    if ($Ticks -gt 0) { $args2 += @("--ticks", $Ticks) }
    $p = Start-Process -FilePath $exe -ArgumentList ($args2[1..($args2.Length - 1)]) -WorkingDirectory $buildDir -PassThru -Wait -NoNewWindow
    return $p.ExitCode
}

Write-Host "Shuffle seed: $Seed"

if ($Mode -eq "bench") {
    $pairs = foreach ($p in $patterns) { foreach ($t in $treatments) { [pscustomobject]@{ P = $p; T = $t } } }
    $rng = [System.Random]::new($Seed)
    for ($run = 1; $run -le $Runs; $run++) {
        $order = $pairs | Sort-Object { $rng.Next() }
        Write-Host "`n=== run $run/$Runs ===  order: $(($order | ForEach-Object { "$($_.P)/$($_.T)" }) -join ' ')"
        foreach ($pair in $order) {
            Write-Host -NoNewline ("{0,-16} {1,-12} " -f $pair.P, $pair.T)
            $code = Invoke-One @("--pattern", $pair.P, "--treatment", $pair.T, "--run", $run)
            if ($code -ne 0) { Stop-Run "$($pair.P) / $($pair.T) run $run exited with $code (3 = invalid run: events_fired != expected or dropped > 0)" }
            Write-Host "ok"
        }
    }
    Write-Host "`nDone. $($Runs * $pairs.Count) runs. Results: $Out\summary.csv"
}
else {
    $summary = @()
    for ($run = 1; $run -le $CapRuns; $run++) {
        # treatment order shuffled per run, same seed rule
        $rng = [System.Random]::new($Seed + $run)
        foreach ($t in ($treatments | Sort-Object { $rng.Next() })) {
            $best = 0; $bestN = 0
            foreach ($n in $CapLevels) {
                if ($t -eq "json") {
                    & $Dotnet run --project (Join-Path $corpus "tools\GenCap") -- $n | Out-Null
                    if ($LASTEXITCODE -ne 0) { Stop-Run "GenCap failed for N=$n" }
                }
                Write-Host -NoNewline ("run {0} {1,-12} N={2,-5} " -f $run, $t, $n)
                $before = if (Test-Path "$Out\capacity.csv") { (Get-Content "$Out\capacity.csv").Count } else { 0 }
                $code = Invoke-One @("--mode", "cap", "--treatment", $t, "--run", $run, "--n", $n)
                if ($code -ne 0) { Stop-Run "capacity run $t N=$n exited with $code (3 = bullets were dropped)" }
                $row = (Get-Content "$Out\capacity.csv")[-1] -split ","
                $passed = $row[5] -eq "true"
                Write-Host ("peak={0} median_us={1} passed={2}" -f $row[3], $row[4], $passed)
                if (-not $passed) { break }
                $best = [int]$row[3]; $bestN = $n
            }
            $summary += [pscustomobject]@{ treatment = $t; run = $run; max_passing_N = $bestN; max_passing_peak_active = $best }
        }
    }
    $summary | Export-Csv -NoTypeInformation "$Out\capacity_summary_runs.csv"
    foreach ($t in $treatments) {
        $v = $summary | Where-Object treatment -eq $t | Sort-Object max_passing_peak_active
        Write-Host ("{0,-12} median of largest passing peak_active_bullets over {1} runs: {2}" -f $t, $CapRuns, $v[[int][math]::Floor($v.Count / 2)].max_passing_peak_active)
    }
}
