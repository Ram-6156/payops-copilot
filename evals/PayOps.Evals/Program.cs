using System.Globalization;
using System.Text.Json;
using PayOps.Evals;

// Runs every case in evals/cases.json against a running API and writes evals/results/<model>.md.
// Usage: dotnet run --project evals/PayOps.Evals [-- http://localhost:5161]

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; // reports must read the same on any machine (en-IN printed 2,17,154)
var baseUrl = args.FirstOrDefault() ?? "http://localhost:5161";
var root = FindRepoRoot();

var cases = JsonSerializer.Deserialize<List<EvalCase>>(
    await File.ReadAllTextAsync(Path.Combine(root, "evals", "cases.json")), EvalRunner.Json)!;

using var http = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromMinutes(10) }; // local models can be slow
var results = await new EvalRunner(http).RunAsync(cases);

var outFile = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "evals", "results")).FullName, EvalReport.FileName(results));
await File.WriteAllTextAsync(outFile, EvalReport.Build(results, baseUrl));
Console.WriteLine();
Console.WriteLine($"Passed {EvalReport.Share(results, s => s.Passed)}. Report: {outFile}");

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "evals", "cases.json"))) return dir.FullName;
    throw new FileNotFoundException("Run from inside the repository: evals/cases.json not found.");
}
