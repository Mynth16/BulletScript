// GenCap: writes corpus/capacity/cap_n<N>.json for the capacity test (one file per N).
//   dotnet run --project corpus/tools/GenCap                  (default level list)
//   dotnet run --project corpus/tools/GenCap -- 10 20 40      (explicit levels)
// cap.bs is a hand-written template ("VAR n = ...;"); the C# treatment is CapSources.Build(b, n).
using BulletScript.Benchmark;

int[] levels = args.Length > 0
    ? args.Select(int.Parse).ToArray()
    : new[] { 10, 20, 40, 80, 160, 320, 640, 1280, 2560, 5120 };

var d = new DirectoryInfo(AppContext.BaseDirectory);
while (d != null && !Directory.Exists(Path.Combine(d.FullName, "csharp"))) d = d.Parent;
string root = d?.FullName ?? throw new Exception("corpus root not found");
string dir = Path.Combine(root, "capacity");
Directory.CreateDirectory(dir);

foreach (int n in levels)
{
    string path = Path.Combine(dir, $"cap_n{n}.json");
    File.WriteAllText(path, CapSources.JsonText(n));
    Console.WriteLine($"{path}  ({n * CapSources.Fires} events)");
}
return 0;
