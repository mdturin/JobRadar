using System.Runtime.CompilerServices;
using JobRadar.Core.Fetching;

namespace JobRadar.Core.Tests.Fakes;

public sealed class FakeJobSource(string name, IEnumerable<string> ids, Exception? failAfter = null) : IJobSource
{
    public string Name => name;

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var id in ids)
        {
            await Task.Yield();
            yield return new JobPosting(name, id, $".NET job {id}", "ACME", "Berlin", CountryCodes.Germany, false, null, null, new Uri($"https://example.com/{name}/{id}"));
        }

        if (failAfter is not null)
        {
            throw failAfter;
        }
    }
}
