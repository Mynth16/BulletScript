// Chapter 3 JSON schema: one entry can carry a radial count and spread, no loops or variables.
// Used for the code-size metrics (the flat one-entry-per-bullet files in corpus/json are what the
// runtime benchmark loaded). Files are written with System.Text.Json indented output, the standard
// formatter for JSON, because Section 3.3.5 requires every file to go through a standard formatter.
using System.Text.Json;
using System.Text.Json.Nodes;
using BulletScript.Compiler;
using BulletScript.Compiler.Ast;

static class Authored
{
    static double Norm(double d) { d %= 360.0; return d < 0 ? d + 360.0 : d; }

    public static void Generate(string root, IEnumerable<string> ids)
    {
        Directory.CreateDirectory(Path.Combine(root, "json_authored"));
        foreach (var id in ids)
        {
            var prog = BulletScriptCompiler.CompileSource(File.ReadAllText(Path.Combine(root, "bulletscript", id + ".bs")), 60.0);
            var (name, list) = prog.Patterns.Single();
            var bs = prog.Bullets.ToDictionary(b => b.Id);
            var events = new JsonArray();
            int i = 0, entries = 0;
            while (i < list.Count)
            {
                var a = list[i];
                if (a.Accel != 0 || a.SpeedLimit != null || a.TurnDegreesPerSec != 0)
                    throw new Exception("corpus patterns use no accel/limit/turn");
                int j = i + 1;
                double step = 0;
                if (j < list.Count && Same(a, list[j]))
                {
                    step = Norm(list[j].AngleDegrees - a.AngleDegrees);
                    while (j < list.Count && Same(a, list[j]) && Math.Abs(Norm(list[j].AngleDegrees - list[j - 1].AngleDegrees) - step) < 1e-9) j++;
                }
                int count = j - i;
                var e = new JsonObject
                {
                    ["bulletId"] = a.BulletId,
                    ["spawnPointId"] = a.SpawnPointId,
                    ["delayMs"] = Math.Round(a.DelayMs, 6),
                    ["angleDegrees"] = Math.Round(a.AngleDegrees, 6),
                };
                if (Math.Abs(a.Speed - bs[a.BulletId].Speed) > 1e-9) e["speed"] = Math.Round(a.Speed, 6);
                if (count > 1) { e["count"] = count; e["spreadDegrees"] = Math.Round(count * step, 6); }
                events.Add(e);
                entries++;
                i = j;
            }
            var doc = new JsonObject
            {
                ["bullets"] = new JsonArray(prog.Bullets.Select(b => (JsonNode)new JsonObject
                { ["id"] = b.Id, ["name"] = b.Name, ["speed"] = b.Speed, ["size"] = b.Size, ["sprite"] = b.Sprite, ["lifetimeMs"] = b.LifetimeMs }).ToArray()),
                ["spawnPoints"] = new JsonArray(prog.SpawnPoints.Select(p => (JsonNode)new JsonObject
                { ["id"] = p.Id, ["name"] = p.Name, ["x"] = p.X, ["y"] = p.Y }).ToArray()),
                ["patterns"] = new JsonObject { [name] = events },
            };
            File.WriteAllText(Path.Combine(root, "json_authored", id + ".json"),
                doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Console.WriteLine($"{id}.json  ({entries} entries for {list.Count} bullets)");
        }
    }

    static bool Same(Instruction a, Instruction b) =>
        a.BulletId == b.BulletId && a.SpawnPointId == b.SpawnPointId && Math.Abs(a.DelayMs - b.DelayMs) < 1e-9
        && Math.Abs(a.Speed - b.Speed) < 1e-9 && b.Accel == 0 && b.SpeedLimit == null && b.TurnDegreesPerSec == 0;

    // Expands count/spread exactly as the BulletScript SPAWN does: copy k = angle + k * spread / count.
    public static Table Read(string root, string id)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "json_authored", id + ".json")));
        var r = doc.RootElement;
        var bul = r.GetProperty("bullets").EnumerateArray().ToDictionary(b => b.GetProperty("id").GetInt32());
        var pts = r.GetProperty("spawnPoints").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetInt32());
        var ev = r.GetProperty("patterns").EnumerateObject().Single().Value;
        var rows = new List<Row>();
        foreach (var e in ev.EnumerateArray())
        {
            var b = bul[e.GetProperty("bulletId").GetInt32()];
            double sp = e.TryGetProperty("speed", out var s) ? s.GetDouble() : b.GetProperty("speed").GetDouble();
            int count = e.TryGetProperty("count", out var c) ? c.GetInt32() : 1;
            double spread = e.TryGetProperty("spreadDegrees", out var sd) ? sd.GetDouble() : 0;
            double step = count > 1 ? spread / count : 0;
            for (int k = 0; k < count; k++)
                rows.Add(new Row(b.GetProperty("name").GetString()!, pts[e.GetProperty("spawnPointId").GetInt32()].GetProperty("name").GetString()!,
                    Norm(e.GetProperty("angleDegrees").GetDouble() + k * step), e.GetProperty("delayMs").GetDouble(), sp));
        }
        return new Table(r.GetProperty("bullets").EnumerateArray().Select(b =>
            $"{b.GetProperty("name").GetString()}|{b.GetProperty("speed").GetDouble()}|{b.GetProperty("size").GetDouble()}|{b.GetProperty("lifetimeMs").GetDouble()}|{b.GetProperty("sprite").GetString()}").ToList(), rows);
    }

    // AST node count for a .bs file: every instance of a BulletScript.Compiler.Ast class reachable from the program node.
    public static int BsAstNodes(string source)
    {
        var program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        int n = 0;
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        void Walk(object? o)
        {
            if (o == null || o is string || o.GetType().IsPrimitive || o.GetType().IsEnum) return;
            if (o is System.Collections.IEnumerable en) { foreach (var x in en) Walk(x); return; }
            if (o.GetType().Namespace != "BulletScript.Compiler.Ast" || !seen.Add(o)) return;
            n++;
            foreach (var p in o.GetType().GetProperties())
                if (p.GetIndexParameters().Length == 0) Walk(p.GetValue(o));
        }
        Walk(program);
        return n;
    }
}
