using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReviewAnalysis.IntegrationTests;

internal static class ApiJson
{
    private static readonly JsonSerializerOptions Options =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static async Task<T> GetAsync<T>(this HttpClient client, string url) =>
        await client.GetFromJsonAsync<T>(url, Options)
        ?? throw new InvalidOperationException($"{url} returned null.");
}
