**Table 4.** Median per-frame execution time (ms, `fire+step+flush` per 60 Hz physics tick) per pattern and treatment. Each cell is the median over valid runs of the per-run median; "vs C#" = (treatment - C#) / C# x 100. Source: `summary.csv` (60 valid runs, 0 invalid excluded; runs per cell: 2 to 2).

| Pattern | BulletScript (ms) | JSON (ms) | C# (ms) | BulletScript vs C# (%) | JSON vs C# (%) |
| --- | --- | --- | --- | --- | --- |
| P01 | 0.0098 | 0.0102 | 0.0100 | -1.8 | +1.8 |
| P02 | 0.0128 | 0.0125 | 0.0123 | +4.5 | +1.6 |
| P03 | 0.0098 | 0.0107 | 0.0104 | -5.3 | +3.4 |
| P04 | 0.0105 | 0.0100 | 0.0108 | -2.8 | -7.4 |
| P05 | 0.0105 | 0.0103 | 0.0116 | -9.9 | -11.2 |
| P06 | 0.0098 | 0.0106 | 0.0106 | -7.5 | -0.5 |
| P07 | 0.0102 | 0.0100 | 0.0100 | +1.5 | 0.0 |
| P08 | 0.0113 | 0.0114 | 0.0118 | -4.4 | -3.6 |
| P09 | 0.0103 | 0.0104 | 0.0105 | -1.4 | -0.5 |
| P10 | 0.0115 | 0.0111 | 0.0119 | -3.4 | -7.1 |
| Median of corpus | 0.0104 | 0.0105 | 0.0107 | -3.0 | -2.1 |

**Table 5.** Allocation and capacity results. GC allocation = median over all recorded ticks of `alloc_bytes` (KB). Capacity = median over runs of the largest passing `peak_active_bullets`. Degradation threshold: median fire+step+flush time above 8 ms over 60 consecutive ticks, or frame rate below 60 FPS for 60 consecutive frames.

| Measure | BulletScript | JSON | C# |
| --- | --- | --- | --- |
| GC allocations per frame (median, KB) | 0.000 | 0.000 | 0.000 |
| Max concurrent bullets before frame-time degradation | n/a | n/a | n/a |
