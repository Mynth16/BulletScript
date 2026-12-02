# Agent instructions: run the runtime benchmark and produce Tables 4 and 5

You are collecting real measurements for the BulletScript study. The harness is already built and tested.
Your job is to run it, check the data, and generate the two tables. Read `corpus/RUNTIME_HARNESS.md` first.

## Rules

- **Never invent, estimate or hand-edit numbers.** Tables come only from `make_tables.ps1` on real run output. If a cell is `n/a`, report it as missing.
- Do not change `BulletScriptRunner.cs`, `Bulletpool.cs`, the compiler, or anything in `corpus/bulletscript`, `corpus/json`, `corpus/csharp`. If something must change, stop and ask the user.
- Never commit `bin/`, `obj/`, or `data/`. Do not push unless the user asks.
- Do not average invalid runs. If the driver stops, report which pair failed and why; do not work around it by editing results.
- Do not bypass the sandbox or permission checks. The Godot exe lives outside the workspace, so running it needs an approved unsandboxed command; ask the user to approve.
- Stop and ask if: export fails, `ScheduleCheck` fails, a timing is zero or negative, or the machine is on battery.
- Results from `data/runtime_trial/`, `data/runtime_dev/`, headless runs, or any CSV header with `debug_build=True` are **not** paper data.

## Prerequisites (verify, do not assume)

| Need | Check |
| --- | --- |
| Branch `runtime-harness` checked out, harness files committed | `git status`, `git log -3` |
| Godot 4.7.2 Mono console exe | `C:\Users\catim\Downloads\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe` |
| Mono export templates 4.7.2 installed | folder `%APPDATA%\Godot\export_templates\` exists |
| .NET 8 SDK | `& "C:\Program Files\dotnet\dotnet.exe" --list-sdks` shows 8.x |
| Machine plugged in, other apps and the Godot editor closed | ask the user to confirm before starting |

If `dotnet` is not on PATH, call it by full path.

## Steps

All commands are PowerShell from the repo root `C:\Users\catim\Documents\Code\BulletScript`.

1. **Equivalence check** (must print `ALL 30 SCHEDULES MATCH`):
   ```powershell
   dotnet run --project corpus/tools/ScheduleCheck
   ```
2. **Full sweep** (about 2 hours: 10 runs x 30 pairs, shuffled, seed 20261201). Run as a background task and wait for the completion message:
   ```powershell
   .\corpus\tools\run_all.ps1 -Godot "<console exe above>" -Runs 10
   ```
   It exports once to `data\build`, then runs one Godot process per pair. It stops on the first failure
   (exit code 3 = invalid run, i.e. `events_fired != events_expected` or `dropped > 0`).
   If it stops, read the log in `data\build\` and the message, report, and ask the user. Re-running the whole sweep
   after clearing `data\runtime` is fine; do not append to a partial sweep.
3. **Capacity sweep** (reuses the export):
   ```powershell
   .\corpus\tools\run_all.ps1 -Godot "<console exe above>" -Mode capacity -SkipExport
   ```
   Levels N = 10, 20, 40, ... 5120 per treatment, 3 runs, treatment order shuffled per run. Each level stops at the first failing level.
   `Dropped` must be 0 at every level; a drop exits with code 3. If all levels up to 5120 pass for a treatment, say so
   (the result is then a lower bound) and ask whether to extend `-CapLevels`.
4. **Validate the data** before making tables:
   ```powershell
   $s = Import-Csv data\runtime\summary.csv
   "rows=$($s.Count) invalid=$(($s | ? valid -ne 'true').Count) dropped>0=$(($s | ? {[int]$_.dropped -gt 0}).Count)"
   ```
   Expected: `rows=300 invalid=0 dropped>0=0`. Also confirm in any per-tick CSV header: `debug_build=False`, `vsync=Disabled`,
   `window=1280x720`, `physics_tps=60`, and the git commit matches `git rev-parse HEAD`. Confirm `data\runtime\session_*.json`
   exists with `on_battery=false`.
5. **Generate the tables:**
   ```powershell
   .\corpus\tools\make_tables.ps1 -Data data\runtime -OutFile data\tables.md
   ```
6. **Report to the user** with `data\tables.md` and these caveats, stated plainly:
   - Under decision A all treatments share one player and pool, so per-frame differences are noise-level by design; Table 4 can show BulletScript is *not worse*, not that it is better.
   - Most patterns finish firing inside the 120-tick warm-up, so recorded ticks are mostly stepping and flushing.
   - One machine, one engine; authors wrote all three treatments; patterns are small, so capacity is the only stress test.
   - Report load time (`load_ms`, in `summary.csv`) as the place the treatments actually differ.

## Quick dry run (to check the setup before the 2-hour sweep)

```powershell
.\corpus\tools\run_all.ps1 -Godot "<console exe>" -Runs 1 -Out data\runtime_dry
.\corpus\tools\run_all.ps1 -Godot "<console exe>" -Mode capacity -SkipExport -CapRuns 1 -CapLevels 10,20,40,80 -Out data\runtime_dry
```

## Known quirks

- The Godot editor may be open on the user's machine; ask them to close it so it doesn't skew timings.
- `make_tables.ps1` reads fixed file names in the folder given by `-Data`; keep driver `-Out` and `-Data` the same.
- The JSON capacity files (`corpus/capacity/cap_n*.json`) are generated on demand by the driver and are git-ignored.
- A bare `& godot ...` call stalled once after export; the driver already uses a logged, time-limited start. Don't replace it.
