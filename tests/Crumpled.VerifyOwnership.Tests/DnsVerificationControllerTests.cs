using Crumpled.VerifyOwnership.Controllers;
using Crumpled.VerifyOwnership.Dns;
using Crumpled.VerifyOwnership.Models;
using Crumpled.VerifyOwnership.Services;
using Crumpled.VerifyOwnership.ViewModels;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Crumpled.VerifyOwnership.Tests;

public class DnsVerificationControllerTests
{
    private const string Token = "abcDEF123_-xyz";

    private readonly IDnsProvider _provider = Substitute.For<IDnsProvider>();
    private readonly IVerificationEntryStore _entries = Substitute.For<IVerificationEntryStore>();

    public DnsVerificationControllerTests()
    {
        _provider.Key.Returns("fake");
        _provider.GetZonesAsync(Arg.Any<CancellationToken>()).Returns([new DnsZone { Id = "z1", Name = "example.com" }]);
        Records(DnsRecordType.Txt);
    }

    private DnsVerificationController Sut() => new([_provider], _entries);

    private static DnsRecord Txt(string id, string value) =>
        new() { Id = id, Type = DnsRecordType.Txt, Name = "example.com", Value = value };

    private void Records(DnsRecordType type, params DnsRecord[] records) =>
        _provider.GetRecordsAsync("z1", type, Arg.Any<CancellationToken>()).Returns(records);

    private static int? Status(IActionResult result) => result switch
    {
        ObjectResult o => o.StatusCode,
        StatusCodeResult s => s.StatusCode,
        _ => null,
    };

    [Fact]
    public void WithoutProviders_TheListIsEmpty() =>
        Assert.Empty(new DnsVerificationController([], _entries).DnsProviders().Providers);

    [Fact]
    public async Task Records_ListOnlyVerificationRecordsWithTheirNames()
    {
        Records(DnsRecordType.Txt, Txt("spf", "v=spf1 -all"), Txt("g", $"google-site-verification={Token}"));
        _entries.GetEntries("google-dns").Returns([new VerificationEntry { Id = $"example.com/{Token}", PersonName = "Alice", DateAdded = DateTimeOffset.UtcNow }]);

        var result = Assert.IsType<OkObjectResult>(await Sut().DnsRecords("fake", "z1", "google", default));

        var record = Assert.Single(Assert.IsType<DnsVerificationRecordsResponseModel>(result.Value).Records);
        Assert.Equal("g", record.RecordId);
        Assert.Equal("Alice", record.PersonName);
    }

    [Fact]
    public async Task Create_WritesTheRecordAndSavesTheName()
    {
        await Sut().CreateDnsRecord("fake", "z1", "google", new() { Code = Token, PersonName = " Alice " }, default);

        await _provider.Received(1).CreateRecordAsync("z1", Arg.Is<DnsRecordDraft>(d => d.Value == $"google-site-verification={Token}"), Arg.Any<CancellationToken>());
        _entries.Received(1).SetEntries("google-dns", Arg.Is<IEnumerable<VerificationEntry>>(e => e.Single().PersonName == "Alice"));
    }

    [Theory]
    [InlineData(true, " note ", "note")]
    [InlineData(true, " ", null)]
    [InlineData(false, "note", null)]
    public async Task Create_SendsACommentOnlyWhereSupported(bool supported, string comment, string? expected)
    {
        _provider.SupportsComments.Returns(supported);

        await Sut().CreateDnsRecord("fake", "z1", "google", new() { Code = Token, PersonName = "Alice", Comment = comment }, default);

        await _provider.Received(1).CreateRecordAsync("z1", Arg.Is<DnsRecordDraft>(d => d.Comment == expected), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_AdoptsARecordThatIsAlreadyThere()
    {
        Records(DnsRecordType.Txt, Txt("g", $"google-site-verification={Token}"));

        await Sut().CreateDnsRecord("fake", "z1", "google", new() { Code = Token, PersonName = "Alice" }, default);

        await _provider.DidNotReceiveWithAnyArgs().CreateRecordAsync(default!, default!, default);
        _entries.ReceivedWithAnyArgs(1).SetEntries(default!, default!);
    }

    [Theory]
    [InlineData("spf")]
    [InlineData("unknown")]
    public async Task Delete_RefusesAnythingButAVerificationRecord(string recordId)
    {
        Records(DnsRecordType.Txt, Txt("spf", "v=spf1 -all"));

        var result = await Sut().DeleteDnsRecord("fake", "z1", "google", recordId, default);

        Assert.Equal(404, Status(result));
        await _provider.DidNotReceiveWithAnyArgs().DeleteRecordAsync(default!, default!, default);
    }

    [Fact]
    public async Task Delete_RemovesTheRecordAndItsName()
    {
        Records(DnsRecordType.Txt, Txt("g", $"google-site-verification={Token}"));

        var result = await Sut().DeleteDnsRecord("fake", "z1", "google", "g", default);

        Assert.IsType<OkResult>(result);
        await _provider.Received(1).DeleteRecordAsync("z1", "g", Arg.Any<CancellationToken>());
        _entries.Received(1).SetEntries("google-dns", Arg.Is<IEnumerable<VerificationEntry>>(e => !e.Any()));
    }

    [Theory]
    [InlineData("other", "z1", "google")]
    [InlineData("fake", "z2", "google")]
    [InlineData("fake", "z1", "yahoo")]
    public async Task UnknownProviderZoneOrEngine_IsNotFound(string provider, string zone, string engine)
    {
        var result = await Sut().CreateDnsRecord(provider, zone, engine, new() { Code = Token, PersonName = "Alice" }, default);

        Assert.Equal(404, Status(result));
        await _provider.DidNotReceiveWithAnyArgs().CreateRecordAsync(default!, default!, default);
    }

    [Fact]
    public async Task ProviderFailures_BecomeAProblemResponse()
    {
        _provider.GetZonesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DnsProviderException("Refused."));

        var result = Assert.IsType<ObjectResult>(await Sut().DnsZones("fake", default));

        Assert.Equal(502, result.StatusCode);
        Assert.Equal("Refused.", Assert.IsType<ProblemDetails>(result.Value).Detail);
    }
}
