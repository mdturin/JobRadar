using System.Text.Json;

namespace JobRadar.Functions.Tests;

public class ProcessJobMessageTests
{
    [Fact]
    public void Parse_reads_a_queue_message()
    {
        const string message = """{"source":"ba","sourceId":"1","title":".NET Dev","company":"ACME","city":null,"country":null,"isRemote":true,"description":null,"postedOn":"2026-12-11","url":"https://example.com/1"}""";

        var job = ProcessJobFunction.Parse(message);

        Assert.Equal("ba", job.Source);
        Assert.True(job.IsRemote);
        Assert.Equal(new DateOnly(2026, 12, 11), job.PostedOn);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"source":"ba","sourceId":"1","company":"ACME","country":"DE","isRemote":false,"url":"https://example.com/1"}""")]
    public void Parse_malformed_message_throws_so_it_goes_to_poison(string message)
    {
        Assert.ThrowsAny<JsonException>(() => ProcessJobFunction.Parse(message));
    }
}
