#!/usr/bin/env python3
"""Pre-registered analysis of Section 3.6, run on the archived logs.

  python3 -I corpus/tools/analyze.py                                   # code size (H3)
  python3 -I corpus/tools/analyze.py --summary data/runtime/summary.csv --ticks 1500   # adds H1 (TOST)

Exact Wilcoxon p-values are computed by enumerating all 2^n sign assignments with midranks for ties, so ties and
zero-shifted values cannot be mishandled by a library routine. Zero differences are dropped (the usual Wilcoxon
rule). The enumeration is checked against SciPy on non-degenerate data before anything is reported.
"""
import argparse, csv, itertools, sys
from pathlib import Path
import numpy as np
from scipy import stats

ROOT = Path(__file__).resolve().parents[1]
EPS = 1e-9

def signed_rank_dist(r):
    n = len(r)
    bits = ((np.arange(2 ** n)[:, None] >> np.arange(n)) & 1).astype(float)
    return bits @ r                                   # W+ for every sign assignment

def exact_wilcoxon(d, alternative="two-sided"):
    d = np.asarray(d, float); d = d[np.abs(d) > EPS]
    n = len(d)
    if n == 0: return dict(n=0, wplus=0.0, wminus=0.0, p=1.0)
    r = stats.rankdata(np.abs(d))
    wp = r[d > 0].sum(); wm = r.sum() - wp
    dist = signed_rank_dist(r); half = r.sum() / 2
    if alternative == "greater": p = np.mean(dist >= wp - EPS)
    elif alternative == "less": p = np.mean(dist <= wp + EPS)
    else: p = np.mean(np.abs(dist - half) >= abs(wp - half) - EPS)
    return dict(n=n, wplus=wp, wminus=wm, p=float(p))

def self_check():
    rng = np.random.default_rng(7)
    for _ in range(25):
        x = rng.normal(0.4, 1, 10)
        for alt in ("two-sided", "greater", "less"):
            mine = exact_wilcoxon(x, alt)["p"]
            ref = stats.wilcoxon(x, alternative=alt, method="exact").pvalue
            assert abs(mine - ref) < 1e-12, (alt, mine, ref)
    print("self-check: exact Wilcoxon agrees with SciPy on 75 non-degenerate cases")

def tost(d, delta):
    lo = exact_wilcoxon(np.asarray(d) + delta, "greater")   # H: d + delta > 0
    hi = exact_wilcoxon(np.asarray(d) - delta, "less")      # H: d - delta < 0
    return lo["p"], hi["p"], max(lo["p"], hi["p"])

def holm(ps):
    order = np.argsort(ps); m = len(ps); adj = np.empty(m); run = 0
    for rank, i in enumerate(order):
        run = max(run, (m - rank) * ps[i]); adj[i] = min(1.0, run)
    return adj

def desc(x):
    x = np.asarray(x, float)
    q1, q3 = np.percentile(x, [25, 75])
    return f"median {np.median(x):g} (IQR {q1:g} to {q3:g}), mean {x.mean():.1f}, SD {x.std(ddof=1):.1f}, min {x.min():g}, max {x.max():g}"

def code_size():
    rows = list(csv.DictReader(open(ROOT / "results" / "counts.csv")))
    pats = sorted({r["pattern"] for r in rows})
    for metric in ("loc", "tokens", "ast_nodes"):
        data = {t: [] for t in ("bulletscript", "json", "csharp")}
        ok = True
        for p in pats:
            for t in data:
                v = next(r[metric] for r in rows if r["pattern"] == p and r["treatment"] == t)
                if v == "": ok = False
                data[t].append(float(v) if v != "" else np.nan)
        print(f"\n=== H3, {metric} (10 patterns as blocks) ===")
        if not ok:
            print("  incomplete: a treatment has no value for this metric yet (run tools/AstCount for C#). Skipped.")
            continue
        for t, v in data.items(): print(f"  {t:<13} total {sum(v):>7g}   {desc(v)}")
        bs, js, cs = (np.array(data[t]) for t in ("bulletscript", "json", "csharp"))
        print(f"  median ratio  BS/JSON {np.median(bs)/np.median(js):.2f}   BS/C# {np.median(bs)/np.median(cs):.2f}")
        chi, p = stats.friedmanchisquare(bs, js, cs)
        W = chi / (len(bs) * 2)
        print(f"  Friedman chi2(2) = {chi:.2f}, p = {p:.4g}, Kendall W = {W:.2f}")
        pairs = [("BulletScript vs C#", bs, cs), ("BulletScript vs JSON", bs, js), ("JSON vs C#", js, cs)]
        res = [exact_wilcoxon(a - b) for _, a, b in pairs]
        adj = holm([r["p"] for r in res])
        print(f"  {'comparison':<22}{'n(nonzero)':>11}{'W+':>7}{'W-':>7}{'p (exact)':>11}{'p (Holm)':>10}{'r (rank-biserial)':>19}")
        for (name, _, _), r, a in zip(pairs, res, adj):
            rb = (r["wplus"] - r["wminus"]) / (r["wplus"] + r["wminus"]) if r["n"] else 0.0
            print(f"  {name:<22}{r['n']:>11}{r['wplus']:>7g}{r['wminus']:>7g}{r['p']:>11.4f}{a:>10.4f}{rb:>19.2f}")
        wins = {n: (int((a < b).sum()), int((a == b).sum()), int((a > b).sum())) for n, a, b in pairs}
        print("  first notation shorter / tied / longer: " + "; ".join(f"{n}: {w[0]}/{w[1]}/{w[2]}" for n, w in wins.items()))
    print("\n(Friedman significance is required before post-hoc results count, Section 3.6.4. Holm over 3 comparisons.)")

def runtime(path, ticks):
    rows = list(csv.DictReader(open(path)))
    rows = [r for r in rows if r.get("valid", "1") not in ("0", "false", "False")]
    pats = sorted({r["pattern"] for r in rows})
    def per_pattern(treatment, fn):
        out = []
        for p in pats:
            vals = [fn(r) for r in rows if r["pattern"] == p and r["treatment"] == treatment]
            out.append(np.median(vals))                       # median of the per-run values
        return np.array(out)
    t = {k: per_pattern(k, lambda r: float(r["median_total_us"])) for k in ("bulletscript", "csharp")}
    g = {k: per_pattern(k, lambda r: float(r["total_alloc_bytes"]) / ticks) for k in ("bulletscript", "csharp")}
    d_time = (t["bulletscript"] - t["csharp"]) / t["csharp"]
    d_gc = g["bulletscript"] - g["csharp"]
    print("\n=== H1, equivalence of BulletScript and C# (TOST on Wilcoxon signed-rank) ===")
    print("  per-pattern time difference (%): " + ", ".join(f"{x*100:+.2f}" for x in d_time))
    lo, hi, p = tost(d_time, 0.05)
    print(f"  execution time, margin +/-5%: median d = {np.median(d_time)*100:+.2f}%, p(lower) = {lo:.4f}, p(upper) = {hi:.4f}, TOST p = {p:.4f} -> {'equivalent' if p < 0.05 else 'equivalence NOT shown'}")
    print("  per-pattern GC difference (B/frame): " + ", ".join(f"{x:+.1f}" for x in d_gc))
    lo, hi, p = tost(d_gc, 100.0)
    print(f"  GC allocations, margin +/-100 B/frame: median d = {np.median(d_gc):+.1f}, p(lower) = {lo:.4f}, p(upper) = {hi:.4f}, TOST p = {p:.4f} -> {'equivalent' if p < 0.05 else 'equivalence NOT shown'}")
    chi, pf = stats.friedmanchisquare(*(per_pattern(k, lambda r: float(r["median_total_us"])) for k in ("bulletscript", "json", "csharp")))
    print(f"  descriptive Friedman across the three on time: chi2(2) = {chi:.2f}, p = {pf:.4g} (never read as equivalence)")

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--summary"); ap.add_argument("--ticks", type=int, default=1500)
    a = ap.parse_args()
    self_check(); code_size()
    if a.summary: runtime(a.summary, a.ticks)
