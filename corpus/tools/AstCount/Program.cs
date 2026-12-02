// Roslyn syntax-node count for the body of Build(...) in every corpus/csharp/P*.cs file (Section 3.3.5).
//   dotnet run --project corpus/tools/AstCount -- corpus/csharp > corpus/results/ast_csharp.csv
// Needs the NuGet package Microsoft.CodeAnalysis.CSharp (restore with internet access).
// Count = the body block itself plus every syntax node beneath it (tokens and trivia are not nodes).
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

string dir = args.Length > 0 ? args[0] : "corpus/csharp";
foreach (var file in Directory.GetFiles(dir, "P*.cs").OrderBy(f => f))
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
    var build = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text == "Build");
    int nodes = 1 + build.Body!.DescendantNodes().Count();
    Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)},csharp,{nodes}");
}
