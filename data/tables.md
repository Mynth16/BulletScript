**Test environment** (from `session_20261202_101515.json`):
- **CPU:** AMD Ryzen 5 7520U with Radeon Graphics (4 cores / 8 logical processors)
- **RAM:** 7.2 GB
- **GPU:** AMD Radeon(TM) Graphics
- **OS:** Microsoft Windows 11 Home Single Language 10.0.26300
- **Godot:** 4.7.2.stable.mono.official
- **.NET:** .NET 8.0.31 runtime (SDKs: 8.0.428 [C:\Program Files\dotnet\sdk]; 10.0.401 [C:\Program Files\dotnet\sdk])
- **Git commit:** `8d2c690158509148f5f7ce5a127c2c30de531fd1` (dirty: False, on battery: False)
**Table 4.** Median per-frame execution time (ms, `fire+step+flush` per 60 Hz physics tick) per pattern and treatment. Each cell is the median over valid runs of the per-run median; "vs C#" = (treatment - C#) / C# x 100. Source: `summary.csv` (300 valid runs, 0 invalid excluded; runs per cell: 10 to 10).

| Pattern | BulletScript (ms) | JSON (ms) | C# (ms) | BulletScript vs C# (%) | JSON vs C# (%) |
| --- | --- | --- | --- | --- | --- |
| P01 | 0.0101 | 0.0101 | 0.0101 | -0.5 | 0.0 |
| P02 | 0.0129 | 0.0131 | 0.0128 | +0.4 | +2.3 |
| P03 | 0.0102 | 0.0106 | 0.0106 | -3.8 | 0.0 |
| P04 | 0.0109 | 0.0103 | 0.0108 | +0.5 | -5.1 |
| P05 | 0.0105 | 0.0105 | 0.0110 | -5.0 | -4.5 |
| P06 | 0.0104 | 0.0108 | 0.0106 | -1.9 | +1.9 |
| P07 | 0.0100 | 0.0103 | 0.0106 | -5.2 | -2.4 |
| P08 | 0.0118 | 0.0117 | 0.0129 | -8.3 | -8.9 |
| P09 | 0.0104 | 0.0101 | 0.0108 | -3.3 | -5.8 |
| P10 | 0.0115 | 0.0115 | 0.0118 | -2.8 | -2.1 |
| Median of corpus | 0.0104 | 0.0106 | 0.0108 | -3.2 | -2.1 |

**Table 4b.** 95th-percentile tick time, maximum tick time, and load time (compile / parse / build, `load_ms`) per pattern and treatment (median over 10 valid runs).

| Pattern | BS p95 (ms) | JSON p95 (ms) | C# p95 (ms) | BS max (ms) | JSON max (ms) | C# max (ms) | BS load (ms) | JSON load (ms) | C# load (ms) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| P01 | 0.0515 | 0.0512 | 0.0505 | 0.2320 | 0.2090 | 0.2619 | 59.20 | 28.11 | 20.92 |
| P02 | 0.0434 | 0.0440 | 0.0436 | 0.2019 | 0.1725 | 0.1265 | 62.32 | 29.49 | 19.94 |
| P03 | 0.0937 | 0.0932 | 0.0930 | 0.3335 | 0.2871 | 0.2834 | 65.76 | 32.17 | 20.84 |
| P04 | 0.0706 | 0.0689 | 0.0666 | 0.2362 | 0.2525 | 0.2185 | 63.67 | 27.79 | 20.83 |
| P05 | 0.0841 | 0.0834 | 0.0861 | 0.2328 | 0.2577 | 0.2903 | 62.42 | 31.21 | 20.72 |
| P06 | 0.0849 | 0.0844 | 0.0861 | 0.2215 | 0.2352 | 0.2899 | 64.58 | 29.09 | 22.66 |
| P07 | 0.0791 | 0.0805 | 0.0789 | 0.2996 | 0.2220 | 0.2114 | 69.64 | 29.15 | 20.15 |
| P08 | 0.2313 | 0.2301 | 0.2346 | 0.4493 | 0.4673 | 0.4677 | 67.37 | 32.45 | 22.03 |
| P09 | 0.0657 | 0.0676 | 0.0664 | 0.2083 | 0.2735 | 0.1909 | 67.72 | 29.94 | 20.63 |
| P10 | 0.0876 | 0.0898 | 0.0871 | 0.3499 | 0.2823 | 0.2103 | 70.35 | 27.87 | 22.57 |
| Median of corpus | 0.0816 | 0.0819 | 0.0825 | 0.2345 | 0.2551 | 0.2402 | 65.17 | 29.32 | 20.83 |

**Table 5.** Allocation and capacity results. GC allocation = median over all recorded ticks of `alloc_bytes` (KB). Capacity = median over runs of the largest passing `peak_active_bullets`. Degradation threshold: median fire+step+flush time above 8 ms over 60 consecutive ticks, or frame rate below 60 FPS for 60 consecutive frames. Higher level tested and failed: 16000 concurrent bullets (degradation threshold reached in all failed runs).

| Measure | BulletScript | JSON | C# |
| --- | --- | --- | --- |
| GC allocations per frame (median, KB) | 0.000 | 0.000 | 0.000 |
| Max concurrent bullets before frame-time degradation | 8,000 | 8,000 | 8,000 |
