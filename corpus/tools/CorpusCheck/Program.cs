// CorpusCheck: builds the JSON baselines and checks that the BulletScript, JSON and C#
// versions of every pattern spawn exactly the same bullets.
//
//   dotnet run --project corpus/tools/CorpusCheck -- gen-json     (re-create corpus/json/*.json)
//   dotnet run --project corpus/tools/CorpusCheck -- check        (equivalence + determinism)
//   dotnet run --project corpus/tools/CorpusCheck -- dump         (write corpus/events/*.csv)
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BulletScript.Compiler;
using Corpus;

string root = FindCorpusRoot();
var csharp = new Dictionary<string, Action<PatternBuilder>>
{
    ["P01_ring"] = P01_Ring.Build,        ["P02_fan"] = P02_Fan.Build,
    ["P03_speed_rings"] = P03_SpeedRings.Build, ["P04_spiral"] = P04_Spiral.Build,
    ["P05_pulses"] = P05_Pulses.Build,    ["P06_growing"] = P06_Growing.Build,
    ["P07_flower"] = P07_Flower.Build,    ["P08_windmill"] = P08_Windmill.Build,
    ["P09_two_phase"] = P09_TwoPhase.Build, ["P10_boss"] = P10_Boss.Build,
};
var ids = csharp.Keys.OrderBy(k => k).ToList();
string mode = args.Length > 0 ? args[0] : "check";

Table FromBs(string id)
{
    var prog = BulletScriptCompiler.CompileSource(File.ReadAllText(Path.Combine(root, "bulletscript", id + ".bs")), 60.0);
    var list = prog.Patterns.Single().Value;
    var bul = prog.Bullets.ToDictionary(b => b.Id);
    var pts = prog.SpawnPoints.ToDictionary(p => p.Id);
    return new Table(
        prog.Bullets.Select(b => $"{b.Name}|{b.Speed}|{b.Size}|{b.LifetimeMs}|{b.Sprite}").ToList(),
        list.Select(i => new Row(bul[i.BulletId].Name, pts[i.SpawnPointId].Name, i.AngleDegrees, i.DelayMs, i.Speed)).ToList());
}

Table FromJson(string id)
{
    using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "json", id + ".json")));
    var r = doc.RootElement;
    var bul = r.GetProperty("bullets").EnumerateArray().ToDictionary(b => b.GetProperty("id").GetInt32());
    var pts = r.GetProperty("spawnPoints").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetInt32());
    var ev = r.GetProperty("patterns").EnumerateObject().Single().Value;
    return new Table(
        r.GetProperty("bullets").EnumerateArray().Select(b =>
            $"{b.GetProperty("name").GetString()}|{b.GetProperty("speed").GetDouble()}|{b.GetProperty("size").GetDouble()}|{b.GetProperty("lifetimeMs").GetDouble()}|{b.GetProperty("sprite").GetString()}").ToList(),
        ev.EnumerateArray().Select(e =>
        {
            var b = bul[e.GetProperty("bulletId").GetInt32()];
            double sp = e.TryGetProperty("speed", out var s) ? s.GetDouble() : b.GetProperty("speed").GetDouble();
            return new Row(b.GetProperty("name").GetString()!, pts[e.GetProperty("spawnPointId").GetInt32()].GetProperty("name").GetString()!,
                e.GetProperty("angleDegrees").GetDouble(), e.GetProperty("delayMs").GetDouble(), sp);
        }).ToList());
}

Table FromCs(string id)
{
    var b = new PatternBuilder();
    csharp[id](b);
    return new Table(
        b.Bullets.Select(x => $"{x.Name}|{x.Speed}|{x.Size}|{x.LifetimeMs}|{x.Sprite}").ToList(),
        b.Events.Select(e => new Row(b.Bullets[e.BulletId].Name, b.Points[e.PointId].Name, e.AngleDeg, e.DelayMs, e.Speed)).ToList());
}

List<Row> Sorted(Table t) => t.Rows.OrderBy(r => Math.Round(r.DelayMs, 3)).ThenBy(r => Math.Round(r.Angle, 3))
    .ThenBy(r => r.Point).ThenBy(r => r.Bullet).ThenBy(r => r.Speed).ToList();

string Compare(Table a, Table b)
{
    if (!a.Bullets.OrderBy(x => x).SequenceEqual(b.Bullets.OrderBy(x => x))) return "bullet table differs";
    var x = Sorted(a); var y = Sorted(b);
    if (x.Count != y.Count) return $"row count {x.Count} vs {y.Count}";
    for (int i = 0; i < x.Count; i++)
    {
        if (x[i].Bullet != y[i].Bullet || x[i].Point != y[i].Point) return $"row {i}: bullet/point differs";
        if (Math.Abs(x[i].DelayMs - y[i].DelayMs) > 1.0) return $"row {i}: delay {x[i].DelayMs} vs {y[i].DelayMs}";
        double da = Math.Abs(x[i].Angle - y[i].Angle); da = Math.Min(da, 360 - da);
        if (da > 0.01) return $"row {i}: angle {x[i].Angle} vs {y[i].Angle}";
        if (Math.Abs(x[i].Speed - y[i].Speed) > 1e-6) return $"row {i}: speed {x[i].Speed} vs {y[i].Speed}";
    }
    return "";
}

string Num(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

if (mode == "gen-json")
{
    Directory.CreateDirectory(Path.Combine(root, "json"));
    foreach (var id in ids)
    {
        var prog = BulletScriptCompiler.CompileSource(File.ReadAllText(Path.Combine(root, "bulletscript", id + ".bs")), 60.0);
        var (name, list) = prog.Patterns.Single();
        var sb = new StringBuilder();
        sb.Append("{\n  \"bullets\": [\n");
        sb.Append(string.Join(",\n", prog.Bullets.Select(b =>
            $"    {{ \"id\": {b.Id}, \"name\": \"{b.Name}\", \"speed\": {Num(b.Speed)}, \"size\": {Num(b.Size)}, \"sprite\": \"{b.Sprite}\", \"lifetimeMs\": {Num(b.LifetimeMs)} }}")));
        sb.Append("\n  ],\n  \"spawnPoints\": [\n");
        sb.Append(string.Join(",\n", prog.SpawnPoints.Select(p =>
            $"    {{ \"id\": {p.Id}, \"name\": \"{p.Name}\", \"x\": {Num(p.X)}, \"y\": {Num(p.Y)} }}")));
        sb.Append($"\n  ],\n  \"patterns\": {{\n    \"{name}\": [\n");
        var bs = prog.Bullets.ToDictionary(b => b.Id);
        sb.Append(string.Join(",\n", list.Select(i =>
        {
            string sp = Math.Abs(i.Speed - bs[i.BulletId].Speed) > 1e-9 ? $", \"speed\": {Num(i.Speed)}" : "";
            return $"      {{ \"bulletId\": {i.BulletId}, \"spawnPointId\": {i.SpawnPointId}, \"angleDegrees\": {Num(i.AngleDegrees)}, \"delayMs\": {Num(i.DelayMs)}{sp} }}";
        })));
        sb.Append("\n    ]\n  }\n}\n");
        File.WriteAllText(Path.Combine(root, "json", id + ".json"), sb.ToString());
        Console.WriteLine($"{id}.json  ({list.Count} events)");
    }
    return 0;
}

if (mode == "gen-json-authored") { Authored.Generate(root, ids); return 0; }
if (mode == "bs-ast")
{
    foreach (var id in ids)
        Console.WriteLine($"{id},bulletscript,{Authored.BsAstNodes(File.ReadAllText(Path.Combine(root, "bulletscript", id + ".bs")))}");
    return 0;
}

if (mode == "dump")
{
    Directory.CreateDirectory(Path.Combine(root, "events"));
    foreach (var id in ids)
        foreach (var (tag, t) in new[] { ("bulletscript", FromBs(id)), ("json", FromJson(id)), ("csharp", FromCs(id)) })
            File.WriteAllLines(Path.Combine(root, "events", $"{id}_{tag}.csv"),
                new[] { "time_ms,spawn_point,bullet_type,angle_deg,speed" }.Concat(Sorted(t).Select(r =>
                    $"{Num(r.DelayMs)},{r.Point},{r.Bullet},{Num(r.Angle)},{Num(r.Speed)}")));
    Console.WriteLine("wrote corpus/events/*.csv");
    return 0;
}

// check
int failures = 0;
Console.WriteLine("Equivalence (BulletScript vs JSON vs C#)");
foreach (var id in ids)
{
    var bs = FromBs(id);
    string d1 = Compare(bs, FromJson(id));
    string d2 = Compare(bs, FromCs(id));
    string d3 = File.Exists(Path.Combine(root, "json_authored", id + ".json")) ? Compare(bs, Authored.Read(root, id)) : "";
    bool ok = d1 == "" && d2 == "" && d3 == "";
    if (!ok) failures++;
    Console.WriteLine($"  {id,-16} {bs.Rows.Count,4} bullets   json:{(d1 == "" ? "ok" : d1)}   csharp:{(d2 == "" ? "ok" : d2)}   json_authored:{(d3 == "" ? "ok" : d3)}");
}

Console.WriteLine("Determinism (10 compiles each, SHA-256 of the output)");
foreach (var id in ids)
{
    string src = File.ReadAllText(Path.Combine(root, "bulletscript", id + ".bs"));
    var hashes = new HashSet<string>();
    for (int k = 0; k < 10; k++)
    {
        var p = BulletScriptCompiler.CompileSource(src, 60.0);
        string s = JsonSerializer.Serialize(new { p.Bullets, p.SpawnPoints, p.Patterns });
        hashes.Add(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))));
    }
    if (hashes.Count != 1) failures++;
    Console.WriteLine($"  {id,-16} {(hashes.Count == 1 ? "identical" : "DIFFERENT")}");
}
Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} FAILURE(S)");
return failures == 0 ? 0 : 1;

static string FindCorpusRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d != null && !(Directory.Exists(Path.Combine(d.FullName, "bulletscript")) && Directory.Exists(Path.Combine(d.FullName, "csharp"))))
        d = d.Parent;
    return d?.FullName ?? throw new Exception("corpus root not found");
}

// One normalized row per spawned bullet, identical for all three treatments.
record Row(string Bullet, string Point, double Angle, double DelayMs, double Speed);
record Table(List<string> Bullets, List<Row> Rows);
