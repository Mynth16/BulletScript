// ScheduleCheck: loads all 30 (pattern x treatment) schedules through the benchmark sources and
// compares them with the CorpusCheck equivalence rule (same bullet table, same spawn count,
// angles within 0.01 deg, delays within 1 ms). Also checks the count against corpus/events.
//
//   dotnet run --project corpus/tools/ScheduleCheck
using BulletScript.Benchmark;

string root = FindCorpusRoot();
int failures = 0;
Console.WriteLine("Schedules (BulletScript vs JSON vs C#), expected count from corpus/events");
foreach (var id in Treatments.PatternIds)
{
    var bs = Sources.Load(root, id, Treatments.BulletScript);
    var js = Sources.Load(root, id, Treatments.Json);
    var cs = Sources.Load(root, id, Treatments.CSharp);
    string d1 = Compare(bs, js), d2 = Compare(bs, cs);
    string cnt = "";
    foreach (var s in new[] { bs, js, cs })
    {
        int expected = File.ReadAllLines(Path.Combine(root, "events", $"{id}_{s.Treatment}.csv")).Length - 1;
        if (expected != s.Events.Length) cnt += $" {s.Treatment}:{s.Events.Length}!={expected}";
    }
    bool ok = d1 == "" && d2 == "" && cnt == "";
    if (!ok) failures++;
    Console.WriteLine($"  {id,-16} {bs.Events.Length,4}   json:{(d1 == "" ? "ok" : d1)}   csharp:{(d2 == "" ? "ok" : d2)}   counts:{(cnt == "" ? "ok" : cnt)}");
}
Console.WriteLine("Capacity pattern (in-memory bs / json / C#)");
foreach (int n in new[] { 10, 37 })
{
    var bs = BsSource.FromSource(CapSources.WithN(File.ReadAllText(Path.Combine(root, "capacity", "cap.bs")), n), "cap", "cap");
    var js = JsonSource.Parse(CapSources.JsonText(n), "cap", "cap");
    var b = new Corpus.PatternBuilder(); CapSources.Build(b, n);
    var cs = CsSource.FromBuilder("cap", b, System.Diagnostics.Stopwatch.GetTimestamp());
    string d1 = Compare(bs, js), d2 = Compare(bs, cs);
    if (d1 != "" || d2 != "" || bs.Events.Length != n * CapSources.Fires) failures++;
    Console.WriteLine($"  n={n,-4} {bs.Events.Length,6}   json:{(d1 == "" ? "ok" : d1)}   csharp:{(d2 == "" ? "ok" : d2)}");
}
Console.WriteLine(failures == 0 ? "ALL 30 SCHEDULES MATCH" : $"{failures} FAILURE(S)");
return failures == 0 ? 0 : 1;

static string Key(Schedule s, int i)
{
    var b = s.Bullets[i];
    return $"{b.Name}|{b.Speed}|{b.Size}|{b.LifetimeMs}|{b.Sprite}";
}

static List<(string Bullet, string Point, double Angle, double Ms, double Speed)> Rows(Schedule s) =>
    s.Events.Select(e => (s.Bullets[e.Pool].Name, s.PointNames[e.Pt],
            (e.Angle * 180.0 / Math.PI + 360.0) % 360.0, e.T * 1000.0, (double)e.Speed))
        .OrderBy(r => Math.Round(r.Item4, 0)).ThenBy(r => Math.Round(r.Item3, 1))
        .ThenBy(r => r.Item2).ThenBy(r => r.Item1).ThenBy(r => Math.Round(r.Item5, 4)).ToList();

static string Compare(Schedule a, Schedule b)
{
    var ka = Enumerable.Range(0, a.Bullets.Length).Select(i => Key(a, i)).OrderBy(x => x);
    var kb = Enumerable.Range(0, b.Bullets.Length).Select(i => Key(b, i)).OrderBy(x => x);
    if (!ka.SequenceEqual(kb)) return "bullet table differs";
    if (a.Events.Length != b.Events.Length) return $"row count {a.Events.Length} vs {b.Events.Length}";
    for (int i = 1; i < a.Events.Length; i++)
        if (a.Events[i].T < a.Events[i - 1].T || b.Events[i].T < b.Events[i - 1].T) return "not time-sorted";
    var x = Rows(a); var y = Rows(b);
    for (int i = 0; i < x.Count; i++)
    {
        if (x[i].Bullet != y[i].Bullet || x[i].Point != y[i].Point) return $"row {i}: bullet/point differs";
        if (Math.Abs(x[i].Ms - y[i].Ms) > 1.0) return $"row {i}: delay {x[i].Ms} vs {y[i].Ms}";
        double da = Math.Abs(x[i].Angle - y[i].Angle); da = Math.Min(da, 360 - da);
        if (da > 0.01) return $"row {i}: angle {x[i].Angle} vs {y[i].Angle}";
        if (Math.Abs(x[i].Speed - y[i].Speed) > 1e-4) return $"row {i}: speed {x[i].Speed} vs {y[i].Speed}";
    }
    return "";
}

static string FindCorpusRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d != null && !(Directory.Exists(Path.Combine(d.FullName, "bulletscript")) && Directory.Exists(Path.Combine(d.FullName, "csharp"))))
        d = d.Parent;
    return d?.FullName ?? throw new Exception("corpus root not found");
}
