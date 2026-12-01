// Lines of code and token count for the corpus (Table 6).
//   cd corpus/tools/count && npm install && node count_loc_tokens.js
// Rules (state these in the paper):
//   - Files counted: bulletscript/P*.bs, json/P*.json, csharp/P*.cs (csharp/PatternApi.cs is shared and excluded).
//   - LOC = lines that are not blank and not a full-line // comment. Same rule for all three formats.
//   - Tokens = OpenAI cl100k_base tokens of the file after dropping blank and comment-only lines.
const fs = require("fs");
const path = require("path");
const { encode } = require("gpt-tokenizer/encoding/cl100k_base");

const root = path.resolve(__dirname, "../..");
const LOOPS = new Set(["P03","P04","P05","P06","P07","P08","P09","P10"]); // patterns with loops / derived values
const treatments = [["bulletscript", ".bs"], ["json", ".json"], ["csharp", ".cs"]];

const clean = (t) => t.split(/\r?\n/).filter((l) => l.trim() && !l.trim().startsWith("//"));
const ids = fs.readdirSync(path.join(root, "bulletscript")).filter((f) => /^P\d\d_/.test(f)).map((f) => f.replace(/\.bs$/, "")).sort();

const rows = [];
for (const id of ids) {
  const key = id.slice(0, 3);
  const r = { id, key, loops: LOOPS.has(key) };
  for (const [dir, ext] of treatments) {
    const files = fs.readdirSync(path.join(root, dir)).filter((f) => f.startsWith(key + "_") && f.endsWith(ext));
    if (files.length !== 1) throw new Error(`expected one ${ext} file for ${key}, found ${files.length}`);
    const lines = clean(fs.readFileSync(path.join(root, dir, files[0]), "utf8"));
    r[dir] = { loc: lines.length, tokens: encode(lines.join("\n")).length };
  }
  rows.push(r);
}

const sum = (rs, d, k) => rs.reduce((a, r) => a + r[d][k], 0);
const pct = (a, b) => ((1 - a / b) * 100).toFixed(0) + "%";
const out = [];
out.push("| Pattern | LOC BulletScript | LOC JSON | LOC C# | Tokens BulletScript | Tokens JSON | Tokens C# |");
out.push("| --- | --- | --- | --- | --- | --- | --- |");
for (const r of rows)
  out.push(`| ${r.id}${r.loops ? "" : " (control)"} | ${r.bulletscript.loc} | ${r.json.loc} | ${r.csharp.loc} | ${r.bulletscript.tokens} | ${r.json.tokens} | ${r.csharp.tokens} |`);
const tot = (label, rs) =>
  out.push(`| **${label}** | ${sum(rs,"bulletscript","loc")} | ${sum(rs,"json","loc")} | ${sum(rs,"csharp","loc")} | ${sum(rs,"bulletscript","tokens")} | ${sum(rs,"json","tokens")} | ${sum(rs,"csharp","tokens")} |`);
tot("Total, all 10", rows);
tot("Total, loops/derived (P03-P10)", rows.filter((r) => r.loops));
tot("Total, controls (P01-P02)", rows.filter((r) => !r.loops));
const L = rows.filter((r) => r.loops);
out.push("");
out.push(`BulletScript vs JSON, loops/derived: ${pct(sum(L,"bulletscript","loc"), sum(L,"json","loc"))} fewer lines, ${pct(sum(L,"bulletscript","tokens"), sum(L,"json","tokens"))} fewer tokens.`);
out.push(`BulletScript vs C#, loops/derived: ${pct(sum(L,"bulletscript","loc"), sum(L,"csharp","loc"))} fewer lines, ${pct(sum(L,"bulletscript","tokens"), sum(L,"csharp","tokens"))} fewer tokens.`);

fs.mkdirSync(path.join(root, "results"), { recursive: true });
fs.writeFileSync(path.join(root, "results", "table6_loc_tokens.md"), out.join("\n") + "\n");
fs.writeFileSync(path.join(root, "results", "counts.csv"),
  "pattern,treatment,loc,tokens\n" + rows.flatMap((r) => treatments.map(([d]) => `${r.id},${d},${r[d].loc},${r[d].tokens}`)).join("\n") + "\n");
console.log(out.join("\n"));
