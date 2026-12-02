# BulletScript benchmark corpus (10 patterns x 3 treatments)

Put this folder at the repo root, next to `BulletScript.Compiler/`.

```
corpus/
  bulletscript/   P01..P10 .bs files
  json/           P01..P10 .json files (hand-authorable schema, one event per bullet)
  csharp/         P01..P10 .cs files + PatternApi.cs (shared, excluded from LOC)
  events/         spawn-event CSVs per pattern and treatment (made by `dump`)
  tools/CorpusCheck/   equivalence + determinism checker
```

## Patterns

| ID | Pattern | Bullets | Loops / derived values |
| --- | --- | --- | --- |
| P01 | ring (24) | 24 | no (control) |
| P02 | fan (7, 90 deg) | 7 | no (control) |
| P03 | speed rings (4 rings, speed per ring) | 96 | yes |
| P04 | spiral (48, 7.5 deg step) | 48 | yes |
| P05 | alternating pulses (5 x 16) | 80 | yes |
| P06 | growing rings (6, 12, ... 30) | 90 | yes |
| P07 | flower (4 rings x 6 petals x 3) | 72 | yes (nested, VAR) |
| P08 | windmill (3 nested LOOPs) | 576 | yes |
| P09 | two-phase (ring, then spiral after 1 s) | 48 | yes (PHASE, VAR) |
| P10 | boss (3 phases, 2 bullet types, 2 spawn points) | 93 | yes (PHASE, VAR) |

## Two JSON versions (read this)

* `json/` is the **flat** version: one entry per bullet, generated from the compiler output. The runtime benchmark loaded
  these files.
* `json_authored/` is the **Chapter 3 schema** (Section 3.3.2): an entry can carry a radial `count` and `spreadDegrees`, with no
  variables, loops or phases. Entries are formed by merging each run of consecutive bullets that share bullet, spawn point,
  delay and speed and have a constant angle step. The files use the standard JSON formatter (indented, 2 spaces). The
  code-size metrics use these files. Both versions are checked against BulletScript and C# by `CorpusCheck check`.

## Commands

```
dotnet run --project corpus/tools/CorpusCheck -- check               # equivalence (3 treatments + authored JSON) and determinism
dotnet run --project corpus/tools/CorpusCheck -- gen-json            # flat JSON
dotnet run --project corpus/tools/CorpusCheck -- gen-json-authored   # Chapter 3 JSON schema
dotnet run --project corpus/tools/CorpusCheck -- bs-ast > corpus/results/ast_bulletscript.csv
dotnet run --project corpus/tools/AstCount -- corpus/csharp > corpus/results/ast_csharp.csv    # needs NuGet (Roslyn); not yet run
python3 -I corpus/tools/metrics.py                                   # corpus/results/counts.csv (LOC, tokens, AST nodes)
python3 -I corpus/tools/analyze.py                                   # Friedman, Holm-Wilcoxon, Kendall W, rank-biserial
python3 -I corpus/tools/analyze.py --summary data/runtime/summary.csv --ticks 1500   # adds the H1 TOST
```

Code-size rules are in the header of `corpus/tools/metrics.py` (Section 3.3.5): C# counts the body of `Build` only,
JSON is the formatted authored file, one tokenizer is applied to all three notations.
Equivalence: same bullet table, same spawn count, each spawn within 1 ms and 0.01 degrees.
