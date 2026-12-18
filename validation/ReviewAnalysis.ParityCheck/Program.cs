using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

// Checks that the .NET classifier makes exactly the same decisions as Python on the 140 test reviews.
// Usage: dotnet run -- <data folder> [embedding server]
//   without a server: uses the embeddings already stored in vektorler.json (no GPU needed)
//   with a server:    embeds the reviews live through Foundry Local
var dataFolder = args[0];
var server = args.ElementAtOrDefault(1);
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var model = JsonSerializer.Deserialize<CategoryModel>(File.ReadAllText(Path.Combine(dataFolder, "model.json")))!;
var reviews = JsonSerializer.Deserialize<List<Review>>(File.ReadAllText(Path.Combine(dataFolder, "test.json")), jsonOptions)!;
var pythonDecisions = JsonSerializer.Deserialize<string[][]>(File.ReadAllText(Path.Combine(dataFolder, "python-kararlari.json")))!;
var classifier = new ReviewClassifier(model);

var stopwatch = System.Diagnostics.Stopwatch.StartNew();
var texts = reviews.Select(r => r.Text[..Math.Min(560, r.Text.Length)]).ToArray();
var embeddings = server is null ? LoadStoredEmbeddings(dataFolder) : await EmbedAsync(server, texts.Select(t => model.Instruction + t).ToArray());

var same = 0;
for (var i = 0; i < texts.Length; i++)
{
    var categories = classifier.Classify(texts[i], embeddings[i]);
    if (categories.SequenceEqual(pythonDecisions[i])) same++;
    else Console.WriteLine($"difference {i}: .NET=[{string.Join(",", categories)}] Python=[{string.Join(",", pythonDecisions[i])}]");
}
Console.WriteLine($".NET and Python made the same decision for {same}/{reviews.Count} reviews ({(server is null ? "stored" : "live")} embeddings, {stopwatch.Elapsed.TotalSeconds:F1} s)");

static double[][] LoadStoredEmbeddings(string dataFolder)
{
    using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataFolder, "vektorler.json")));
    return file.RootElement.GetProperty("test_ins").EnumerateArray()
        .Select(v => v.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToArray();
}

static async Task<double[][]> EmbedAsync(string server, string[] inputs)
{
    using var http = new HttpClient { BaseAddress = new Uri(server), Timeout = TimeSpan.FromMinutes(2) };
    var result = new List<double[]>();
    foreach (var batch in inputs.Chunk(16))
    {
        var response = await http.PostAsJsonAsync("/v1/embeddings", new { model = "qwen3-embedding-0.6b-cuda-gpu", input = batch });
        response.EnsureSuccessStatusCode();
        var data = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray()
            .OrderBy(d => d.GetProperty("index").GetInt32());
        result.AddRange(data.Select(d => d.GetProperty("embedding").EnumerateArray().Select(x => x.GetDouble()).ToArray()));
    }
    return result.ToArray();
}

// Embedding (normalised) + keyword rule flags -> one logistic regression per category -> categories above the threshold.
class ReviewClassifier(CategoryModel model)
{
    private readonly Regex[] _rules = model.Categories
        .Select(c => new Regex(c.Rule, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToArray();

    public List<string> Classify(string text, double[] embedding)
    {
        var length = Math.Sqrt(embedding.Sum(x => x * x));
        var features = embedding.Select(x => x / length)
            .Concat(_rules.Select(rule => rule.IsMatch(text) ? model.RuleWeight : 0)).ToArray();
        return model.Categories
            .Where(c => Sigmoid(c.Bias + c.Weights.Zip(features, (w, f) => w * f).Sum()) > model.Threshold)
            .Select(c => c.Code).ToList();
    }

    private static double Sigmoid(double z) => 1 / (1 + Math.Exp(-z));
}

record Review(string Id, string App, string Text);

// model.json was written by the Python training script; its keys are kept as they are.
record CategoryModel(
    [property: JsonPropertyName("talimat")] string Instruction,
    [property: JsonPropertyName("kuralAgirligi")] double RuleWeight,
    [property: JsonPropertyName("esik")] double Threshold,
    [property: JsonPropertyName("konular")] CategoryWeights[] Categories);

record CategoryWeights(
    [property: JsonPropertyName("kod")] string Code,
    [property: JsonPropertyName("ad")] string Name,
    [property: JsonPropertyName("kural")] string Rule,
    [property: JsonPropertyName("agirliklar")] double[] Weights,
    [property: JsonPropertyName("sabit")] double Bias);
