using Crumpled.VerifyOwnership.Dns;
using Crumpled.VerifyOwnership.DnsVerification;

namespace Crumpled.VerifyOwnership.Tests;

public class DnsVerificationRulesTests
{
    private const string BingCode = "7B5625FF68322EE169CF17B5C4D878B3";

    private static DnsRecord Record(DnsRecordType type, string name, string value) =>
        new() { Id = "r", Type = type, Name = name, Value = value };

    [Theory]
    [InlineData("abcDEF123_-xyz")]
    [InlineData(" google-site-verification=abcDEF123_-xyz ")]
    public void GoogleDraft_IsATextRecordAtTheApex(string code)
    {
        var draft = DnsVerificationRules.CreateDraft("google", code, "example.com")!;

        Assert.Equal(DnsRecordType.Txt, draft.Type);
        Assert.Equal("example.com", draft.Name);
        Assert.Equal("google-site-verification=abcDEF123_-xyz", draft.Value);
    }

    [Fact]
    public void BingDraft_IsAnAliasNamedAfterTheCode()
    {
        var draft = DnsVerificationRules.CreateDraft("bing", BingCode, "example.com")!;

        Assert.Equal(DnsRecordType.Cname, draft.Type);
        Assert.Equal($"{BingCode}.example.com", draft.Name);
        Assert.Equal("verify.bing.com", draft.Value);
    }

    [Theory]
    [InlineData("google", "short")]
    [InlineData("google", "v=spf1 include:example.net -all")]
    [InlineData("bing", "www")]
    [InlineData("yahoo", "abcDEF123_-xyz")]
    public void InvalidCodes_HaveNoDraft(string engine, string code) =>
        Assert.Null(DnsVerificationRules.CreateDraft(engine, code, "example.com"));

    [Theory]
    [InlineData("google", DnsRecordType.Txt, "example.com", "v=spf1 -all")]
    [InlineData("google", DnsRecordType.Txt, "sub.example.com", "google-site-verification=abcDEF123_-xyz")]
    [InlineData("google", DnsRecordType.Cname, "example.com", "google-site-verification=abcDEF123_-xyz")]
    [InlineData("bing", DnsRecordType.Cname, "www.example.com", "verify.bing.com")]
    [InlineData("bing", DnsRecordType.Cname, "7B5625FF68322EE169CF17B5C4D878B3.example.com", "example.net")]
    [InlineData("bing", DnsRecordType.Cname, "7B5625FF68322EE169CF17B5C4D878B3.example.net", "verify.bing.com")]
    public void OtherRecords_AreNotVerificationRecords(string engine, DnsRecordType type, string name, string value) =>
        Assert.Null(DnsVerificationRules.ReadCode(engine, Record(type, name, value), "example.com"));

    [Fact]
    public void ReadCode_IgnoresCaseAndTrailingDots() =>
        Assert.Equal(
            BingCode,
            DnsVerificationRules.ReadCode("bing", Record(DnsRecordType.Cname, $"{BingCode}.EXAMPLE.com.", "Verify.Bing.com."), "example.com"));
}
