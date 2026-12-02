#!/usr/bin/env python3
"""Code-size metrics per Section 3.3.5 of the manuscript.

  python3 corpus/tools/metrics.py

Rules (one script, the same rules for all three notations):
  * BulletScript: the whole .bs file, as written.
  * JSON: the whole file in corpus/json_authored (count/spread schema of Section 3.3.2), passed through the
    standard JSON formatter (System.Text.Json indented output, 2 spaces), which is how the files are written.
  * C#: the BODY of the pattern-definition method Build(...) only. Using directives, namespace, class and method
    declarations and the closing braces are excluded.
  * LOC = non-blank, non-comment physical lines.
  * Tokens = lexical tokens (identifiers, keywords, numbers with an attached unit, operators, punctuation, string
    and colour literals), found by ONE regular expression applied to all three notations.
  * AST nodes: BulletScript = instances of BulletScript.Compiler.Ast classes from the real parser
    (CorpusCheck bs-ast); JSON = objects, arrays, members and scalar values; C# = Roslyn syntax nodes in the body
    of Build (tools/AstCount, run on a machine that can restore Microsoft.CodeAnalysis.CSharp).
Writes corpus/results/counts.csv (pattern, treatment, loc, tokens, ast_nodes).
"""
import csv, json, os, re, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TOKEN = re.compile(r'''
    "(?:[^"\\]|\\.)*"                                   # string literal
  | \#[0-9A-Fa-f]{3,8}\b                                # colour literal
  | \d+(?:\.\d+)?(?:[eE][+-]?\d+)?(?:deg|rad|ms|s|f)?   # number, optionally with an attached unit
  | [A-Za-z_][A-Za-z0-9_]*                              # identifier or keyword
  | ==|!=|<=|>=|\+\+|--|&&|\|\||[-+*/%]=|=>|::          # two-character operators
  | \S                                                  # any other punctuation character
''', re.X)

def code_lines(text):
    return [l for l in text.splitlines() if l.strip() and not l.strip().startswith("//")]

def loc_tokens(text):
    lines = code_lines(text)
    return len(lines), len(TOKEN.findall("\n".join(lines)))

def cs_body(text):
    m = re.search(r"static\s+void\s+Build\s*\([^)]*\)\s*\{", text)
    assert m, "no Build method"
    depth, i = 1, m.end()
    while depth:
        depth += {"{": 1, "}": -1}.get(text[i], 0); i += 1
    return text[m.end():i - 1]

def json_nodes(v):
    if isinstance(v, dict):
        return 1 + sum(1 + json_nodes(x) for x in v.values())   # object + (member node + its value) per member
    if isinstance(v, list):
        return 1 + sum(json_nodes(x) for x in v)
    return 1

def main():
    ids = sorted(p.stem for p in (ROOT / "bulletscript").glob("P*.bs"))
    bs_ast = {}
    csv_ast = ROOT / "results" / "ast_bulletscript.csv"
    cs_ast = {}
    cs_ast_file = ROOT / "results" / "ast_csharp.csv"
    if cs_ast_file.exists():
        for r in csv.reader(open(cs_ast_file)):
            cs_ast[r[0][:3]] = int(r[2])
    if csv_ast.exists():
        for r in csv.reader(open(csv_ast)):
            bs_ast[r[0]] = int(r[2])
    rows = []
    for pid in ids:
        key = pid[:3]
        bs = (ROOT / "bulletscript" / f"{pid}.bs").read_text(encoding="utf-8")
        js_path = ROOT / "json_authored" / f"{pid}.json"
        js = js_path.read_text(encoding="utf-8")
        cs_file = next((ROOT / "csharp").glob(f"{key}_*.cs"))
        body = cs_body(cs_file.read_text(encoding="utf-8"))
        for treatment, text, ast in (("bulletscript", bs, bs_ast.get(pid)),
                                     ("json", js, json_nodes(json.loads(js))),
                                     ("csharp", body, cs_ast.get(key))):
            loc, tok = loc_tokens(text)
            rows.append([pid, treatment, loc, tok, "" if ast is None else ast])
    (ROOT / "results").mkdir(exist_ok=True)
    with open(ROOT / "results" / "counts.csv", "w", newline="") as f:
        w = csv.writer(f); w.writerow(["pattern", "treatment", "loc", "tokens", "ast_nodes"]); w.writerows(rows)
    print(f"{'pattern':<16}{'BS loc':>7}{'JSON':>7}{'C#':>5} | {'BS tok':>7}{'JSON':>7}{'C#':>6} | {'BS ast':>7}{'JSON':>7}{'C#':>6}")
    for pid in ids:
        r = {t: (l, k, a) for p, t, l, k, a in rows if p == pid}
        print(f"{pid:<16}{r['bulletscript'][0]:>7}{r['json'][0]:>7}{r['csharp'][0]:>5} | {r['bulletscript'][1]:>7}{r['json'][1]:>7}{r['csharp'][1]:>6} | "
              f"{str(r['bulletscript'][2]):>7}{str(r['json'][2]):>7}{str(r['csharp'][2]) if r['csharp'][2] != '' else '-':>6}")

if __name__ == "__main__":
    main()
