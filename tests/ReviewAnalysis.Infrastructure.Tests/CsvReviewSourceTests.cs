using CsvHelper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReviewAnalysis.Application.Abstractions;
using ReviewAnalysis.Infrastructure.ReviewSources;

namespace ReviewAnalysis.Infrastructure.Tests;

public sealed class CsvReviewSourceTests : IDisposable
{
    private const string Header = "appId,appName,category,appAverageRating,reviewId,rating,version,title,content,author,updatedAt,country";
    private const string ValidRow = "100,Sample App,Productivity,4.5,1,2,1.2.0,Crash,It crashes.,someone,2026-12-05T20:47:00-07:00,us";

    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public async Task Row_is_converted_to_an_incoming_review()
    {
        var result = await ReadAsync(Header, ValidRow);

        var expected = new IncomingReview(
            "100", "Sample App", "Productivity", "1", 2, "1.2.0", "Crash", "It crashes.",
            new DateTimeOffset(2026, 12, 5, 20, 47, 0, TimeSpan.FromHours(-7)), "us");
        Assert.Equal(expected, Assert.Single(result.Reviews));
        Assert.Equal(0, result.UnreadableRowCount);
    }

    [Fact]
    public async Task Quoted_content_keeps_commas_quotes_and_line_breaks()
    {
        var result = await ReadAsync(
            Header, "100,Sample App,Productivity,4.5,1,2,1.2.0,Crash,\"Slow, \"\"very\"\" slow\nand crashes\",someone,2026-12-05T20:47:00Z,us");

        Assert.Equal("Slow, \"very\" slow\nand crashes", Assert.Single(result.Reviews).Content);
    }

    [Theory]
    [InlineData("100,Sample App,Productivity,4.5,2,bad,1.2.0,Crash,It crashes.,someone,2026-12-05T20:47:00Z,us")]
    [InlineData("100,Sample App,Productivity,4.5,2,1,1.2.0,Crash,It crashes.,someone,not-a-date,us")]
    [InlineData("100,Sample App,Productivity,4.5,2,1,1.2.0,Cra\"sh,It crashes.,someone,2026-12-05T20:47:00Z,us")]
    [InlineData("100,Sample App")]
    public async Task Unreadable_row_is_counted_and_the_next_row_is_still_read(string unreadableRow)
    {
        var result = await ReadAsync(Header, unreadableRow, ValidRow);

        Assert.Equal(1, result.UnreadableRowCount);
        Assert.Equal("1", Assert.Single(result.Reviews).StoreReviewId);
    }

    [Fact]
    public async Task File_without_an_expected_column_is_rejected() =>
        await Assert.ThrowsAsync<HeaderValidationException>(() => ReadAsync("appId,appName", "100,Sample App"));

    private async Task<ReviewSourceResult> ReadAsync(params string[] lines)
    {
        await File.WriteAllTextAsync(_path, string.Join("\n", lines));
        var source = new CsvReviewSource(
            Options.Create(new CsvReviewSourceOptions { Path = _path }), NullLogger<CsvReviewSource>.Instance);

        return (await source.ReadAsync(CancellationToken.None))!;
    }
}
