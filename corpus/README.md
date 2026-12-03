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

## JSON baseline schema

`bullets[]`, `spawnPoints[]`, and `patterns{ name: [ events ] }`, the same tables the compiler
emits. Each event is `bulletId, spawnPointId, angleDegrees, delayMs` plus an optional `speed`.
No variables, loops, or phases: every bullet is its own entry, which is the cost the study
measures. The files here were generated from the compiler output by `gen-json`; during the
authoring trials participants write them by hand.

## Check everything

```
dotnet run --project corpus/tools/CorpusCheck -- check      # equivalence + determinism
dotnet run --project corpus/tools/CorpusCheck -- dump       # write corpus/events/*.csv
dotnet run --project corpus/tools/CorpusCheck -- gen-json   # regenerate corpus/json
```
Equivalence: same bullet table, same number of spawns, and each spawn within 1 ms and 0.01 deg.
Use `check` as the "done" test in the authoring trials.
