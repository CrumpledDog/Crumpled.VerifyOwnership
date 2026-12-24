using System.Collections.Concurrent;
using Crumpled.VerifyOwnership.Dns;
using Umbraco.Cms.Core.Composing;

namespace Crumpled.VerifyOwnership.DemoSite;

// An in-memory DNS host, so the DNS parts of the dashboard can be worked on without a real account. It is only
// registered when the "Demo:FakeDnsProvider" setting is on.
public class FakeDnsProviderComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        if (builder.Config.GetValue<bool>("Demo:FakeDnsProvider"))
        {
            builder.Services.AddSingleton<IDnsProvider, FakeDnsProvider>();
        }
    }
}

public class FakeDnsProvider : IDnsProvider
{
    private readonly ConcurrentDictionary<string, DnsRecord> _records = new();

    public string Key => "fake";

    public string DisplayName => "Demo DNS";

    public bool IsConfigured => true;

    public bool SupportsComments => true;

    public Task<IReadOnlyList<DnsZone>> GetZonesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DnsZone>>([new DnsZone { Id = "com", Name = "example.com" }, new DnsZone { Id = "org", Name = "example.org" }]);

    public Task<IReadOnlyList<DnsRecord>> GetRecordsAsync(string zoneId, DnsRecordType type, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DnsRecord>>(_records
            .Where(r => r.Key.StartsWith(zoneId + "/", StringComparison.Ordinal) && r.Value.Type == type)
            .Select(r => r.Value)
            .ToArray());

    public Task<DnsRecord> CreateRecordAsync(string zoneId, DnsRecordDraft record, CancellationToken cancellationToken = default)
    {
        var created = new DnsRecord { Id = Guid.NewGuid().ToString("N"), Type = record.Type, Name = record.Name, Value = record.Value, Comment = record.Comment, CreatedOn = DateTimeOffset.UtcNow };
        _records[$"{zoneId}/{created.Id}"] = created;
        return Task.FromResult(created);
    }

    public Task DeleteRecordAsync(string zoneId, string recordId, CancellationToken cancellationToken = default)
    {
        _records.TryRemove($"{zoneId}/{recordId}", out _);
        return Task.CompletedTask;
    }
}
