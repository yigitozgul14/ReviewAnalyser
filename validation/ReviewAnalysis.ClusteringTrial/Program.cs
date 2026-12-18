// Clustering trial (2026-12-17): can similar review sentences be grouped into topics without labels?
// Result: about half of the groups were useful; the project uses fixed categories instead (see TASARIM.md).
// Usage (from the validation folder): dotnet run --project ReviewAnalysis.ClusteringTrial -- [app] [server] [--name]

using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CsvHelper;
using HdbscanSharp.Runner;
using UMAP;

var app = args.ElementAtOrDefault(0) ?? "Procreate Pocket";
var server = args.ElementAtOrDefault(1) ?? "http://127.0.0.1:51056";
var maxRating = 3;
Console.OutputEncoding = System.Text.Encoding.UTF8;

// 1) Read the reviews
using var csv = new CsvReader(new StreamReader("veri/yorumlar.csv"), CultureInfo.InvariantCulture);
var reviews = csv.GetRecords<Review>().Where(r => r.appName == app && r.rating <= maxRating).ToList();

// 2) Split into sentences: one review can contain several complaints
var sentences = new List<Sentence>();
for (var i = 0; i < reviews.Count; i++)
    foreach (var s in Regex.Split(reviews[i].title + ". " + reviews[i].content, @"(?<=[.!?…])\s+|\n+"))
        if (s.Trim().Length >= 20) sentences.Add(new Sentence(i, s.Trim()));
Console.WriteLine($"{app}: {reviews.Count} reviews (1-{maxRating} stars), {sentences.Count} sentences");

// 3) Embedding
var whole = await EmbedAsync("yorum", "review", reviews.Select(r => r.title + ". " + r.content).ToList());
var parts = await EmbedAsync("cumle", "sentence", sentences.Select(s => s.Text).ToList());

// 4) Group and compare
Report("A) whole review + HDBSCAN", Hdbscan(whole, 4), i => i, i => reviews[i].title + ". " + reviews[i].content);
Report("B) sentence + HDBSCAN", Hdbscan(parts, 5), i => sentences[i].Review, i => sentences[i].Text);
Report("C) sentence + UMAP + HDBSCAN", Hdbscan(Reduce(parts), 5), i => sentences[i].Review, i => sentences[i].Text);
foreach (var t in new[] { 0.60, 0.68 })
    Report($"D) sentence + average similarity threshold {t}", Agglomerative(parts, t), i => sentences[i].Review, i => sentences[i].Text);

// Write the sentence -> group mapping to a file for manual checking
var chosen = Agglomerative(parts, 0.60);
File.WriteAllText("veri/gruplar.json", JsonSerializer.Serialize(sentences.Select((x, i) => new { r = x.Review, g = chosen[i], t = x.Text })));

// 5) Ask Phi-3.5 to name the groups of the chosen method; needs "foundry model load phi-3.5-mini" first.
if (args.Contains("--name"))
{
    var labels = Agglomerative(parts, 0.60);
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
    Console.WriteLine("\n===== GROUP NAMES (D 0.60 + Phi-3.5)");
    foreach (var g in labels.Select((l, i) => (l, i)).Where(x => x.l != 0).GroupBy(x => x.l, x => x.i)
        .OrderByDescending(g => g.Select(i => sentences[i].Review).Distinct().Count()))
    {
        // The 6 sentences that represent the group best: the ones closest to its centre
        var center = new float[parts[0].Length];
        foreach (var i in g) for (var k = 0; k < center.Length; k++) center[k] += parts[i][k];
        var examples = g.OrderByDescending(i => Cos(center, parts[i])).Take(6).Select(i => "- " + sentences[i].Text[..Math.Min(160, sentences[i].Text.Length)]);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = await http.PostAsJsonAsync(server + "/v1/chat/completions", new
        {
            model = "phi-3.5-mini-instruct-trtrtx-gpu", temperature = 0, max_tokens = 24,
            messages = new[]
            {
                new { role = "system", content = "You read sentences from app reviews that were grouped together. If they describe one specific, fixable problem or request (for example: crashes, missing dark mode, slow tool), reply: ISSUE: <2 to 5 word name>. If they are only general anger, praise or background story, reply: GENERAL. Reply with nothing else." },
                new { role = "user", content = string.Join("\n", examples) }
            }
        });
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        var name = json.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!.Trim().Split('\n')[0];
        var versions = string.Join(" ", g.Select(i => sentences[i].Review).Distinct().GroupBy(r => reviews[r].version).OrderBy(v => v.Key).Select(v => $"{v.Key}:{v.Count()}"));
        Console.WriteLine($"{g.Select(i => sentences[i].Review).Distinct().Count(),3} reviews | {name} | {versions} | {sw.Elapsed.TotalSeconds:F1} s | e.g.: {examples.First()[2..]}");
    }
}

async Task<float[][]> EmbedAsync(string cachePrefix, string kind, List<string> texts)
{
    var cache = $"veri/{cachePrefix}-{Regex.Replace(app, @"\W", "")}.json";
    if (File.Exists(cache)) return JsonSerializer.Deserialize<float[][]>(File.ReadAllText(cache))!;
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var all = new List<float[]>();
    foreach (var batch in texts.Chunk(16))
    {
        var res = await http.PostAsJsonAsync(server + "/v1/embeddings", new { model = "qwen3-embedding-0.6b-cuda-gpu", input = batch });
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        all.AddRange(json.GetProperty("data").EnumerateArray().OrderBy(d => d.GetProperty("index").GetInt32())
            .Select(d => Normalize(d.GetProperty("embedding").EnumerateArray().Select(x => x.GetSingle()).ToArray())));
    }
    Console.WriteLine($"embedding: {texts.Count} {kind}s, {sw.Elapsed.TotalSeconds:F1} s, {all[0].Length} dimensions");
    File.WriteAllText(cache, JsonSerializer.Serialize(all));
    return all.ToArray();
}

static float[] Normalize(float[] v) { var n = MathF.Sqrt(v.Sum(x => x * x)); return v.Select(x => x / n).ToArray(); }
static double Cos(float[] a, float[] b) => System.Numerics.Tensors.TensorPrimitives.Dot(a, b);

static int[] Hdbscan(float[][] v, int min) =>
    HdbscanRunner.Run(v.Length, min, min, (a, b) => Math.Max(0, 1 - Cos(Normalize(v[a]), Normalize(v[b]))), null).Labels;

static float[][] Reduce(float[][] v)
{
    var umap = new Umap(Umap.DistanceFunctions.CosineForNormalizedVectors, dimensions: 5, numberOfNeighbors: 10);
    var epochs = umap.InitializeFit(v);
    for (var i = 0; i < epochs; i++) umap.Step();
    return umap.GetEmbedding();
}

// Every sentence starts as its own group; the two most similar groups merge until the average similarity drops below the threshold.
static int[] Agglomerative(float[][] v, double threshold)
{
    var groups = v.Select((x, i) => (Sum: (float[])x.Clone(), Items: new List<int> { i })).ToList();
    var n = groups.Count;
    var sim = new double[n, n];
    for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) sim[i, j] = i == j ? -1 : Cos(v[i], v[j]);
    var alive = Enumerable.Repeat(true, n).ToArray();
    while (true)
    {
        double best = -1; int a = -1, b = -1;
        for (var i = 0; i < n; i++) if (alive[i]) for (var j = i + 1; j < n; j++) if (alive[j] && sim[i, j] > best) { best = sim[i, j]; a = i; b = j; }
        if (best < threshold) break;
        for (var k = 0; k < groups[a].Sum.Length; k++) groups[a].Sum[k] += groups[b].Sum[k];
        groups[a].Items.AddRange(groups[b].Items);
        alive[b] = false;
        for (var j = 0; j < n; j++)
            if (alive[j] && j != a) sim[a, j] = sim[j, a] = Cos(groups[a].Sum, groups[j].Sum) / (groups[a].Items.Count * (double)groups[j].Items.Count);
    }
    var labels = new int[n];
    var no = 0;
    for (var i = 0; i < n; i++) if (alive[i]) { var l = groups[i].Items.Count >= 4 ? ++no : 0; foreach (var x in groups[i].Items) labels[x] = l; }
    return labels;
}

void Report(string title, int[] labels, Func<int, int> reviewOf, Func<int, string> textOf)
{
    var groups = labels.Select((l, i) => (l, i)).Where(x => x.l != 0).GroupBy(x => x.l, x => x.i)
        .OrderByDescending(g => g.Select(reviewOf).Distinct().Count()).ToList();
    Console.WriteLine($"\n===== {title}: {groups.Count} groups, left outside {100.0 * labels.Count(l => l == 0) / labels.Length:F0}%");
    foreach (var g in groups.Take(26))
    {
        Console.WriteLine($"-- {g.Select(reviewOf).Distinct().Count()} reviews");
        foreach (var i in g.Take(4)) { var t = Regex.Replace(textOf(i), @"\s+", " "); Console.WriteLine("     " + t[..Math.Min(110, t.Length)]); }
    }
}

record Review(string reviewId, string appName, int rating, string version, string title, string content, DateTimeOffset updatedAt);
record Sentence(int Review, string Text);
