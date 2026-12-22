using System.Text.Json;
using JobRadar.Sources.Boards;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests.Boards;

public class LongDescriptionTests
{
    private const int StorageQueueMessageLimit = 64 * 1024;

    [Fact]
    public async Task A_long_job_still_fits_in_a_queue_message()
    {
        // 'ü' is the worst case: JSON writes it as six characters.
        var item = $$"""{"id":"1","title":".NET","url":"https://example.com/1","content_html":"{{new string('ü', 50_000)}}"}""";
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json($$"""{"title":"Example","items":[{{item}}]}"""));

        var job = Assert.Single(await FetchAll(new TeamtailorSource(new HttpClient(handler), "career.example.com", Countries)));

        Assert.True(JsonSerializer.SerializeToUtf8Bytes(job).Length < StorageQueueMessageLimit);
    }
}
