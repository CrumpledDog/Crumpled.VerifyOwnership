using System.Text.RegularExpressions;
using Crumpled.VerifyOwnership.Dns;

namespace Crumpled.VerifyOwnership.DnsVerification
{
    /// <summary>
    /// What a DNS ownership-verification record looks like for each search engine. Only records matching these
    /// shapes are ever listed, created or deleted, so the backoffice can't be used to change other DNS.
    /// </summary>
    internal static partial class DnsVerificationRules
    {
        public const string Google = "google";
        public const string Bing = "bing";

        private const string GooglePrefix = "google-site-verification=";
        private const string BingTarget = "verify.bing.com";

        public static DnsRecordType? RecordType(string engine) => engine switch
        {
            Google => DnsRecordType.Txt,
            Bing => DnsRecordType.Cname,
            _ => null,
        };

        /// <summary>The record to create for a code, or null if the code isn't valid for the engine.</summary>
        public static DnsRecordDraft? CreateDraft(string engine, string code, string zoneName)
        {
            code = code.Trim();

            if (engine == Google)
            {
                // Search Console shows the whole record value; accept it with or without the prefix.
                if (code.StartsWith(GooglePrefix, StringComparison.Ordinal))
                {
                    code = code[GooglePrefix.Length..];
                }

                return GoogleToken().IsMatch(code)
                    ? new DnsRecordDraft { Type = DnsRecordType.Txt, Name = zoneName, Value = GooglePrefix + code }
                    : null;
            }

            return engine == Bing && BingCode().IsMatch(code)
                ? new DnsRecordDraft { Type = DnsRecordType.Cname, Name = $"{code}.{zoneName}", Value = BingTarget }
                : null;
        }

        /// <summary>The verification code a record holds, or null if it isn't a verification record.</summary>
        public static string? ReadCode(string engine, DnsRecord record, string zoneName)
        {
            if (record.Type != RecordType(engine))
            {
                return null;
            }

            var name = record.Name.TrimEnd('.');

            if (engine == Google)
            {
                if (!string.Equals(name, zoneName, StringComparison.OrdinalIgnoreCase)
                    || !record.Value.StartsWith(GooglePrefix, StringComparison.Ordinal))
                {
                    return null;
                }

                var token = record.Value[GooglePrefix.Length..];
                return GoogleToken().IsMatch(token) ? token : null;
            }

            var suffix = "." + zoneName;
            if (!string.Equals(record.Value.TrimEnd('.'), BingTarget, StringComparison.OrdinalIgnoreCase)
                || !name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var code = name[..^suffix.Length];
            return BingCode().IsMatch(code) ? code : null;
        }

        [GeneratedRegex(@"^[A-Za-z0-9_\-]{10,200}\z")]
        private static partial Regex GoogleToken();

        [GeneratedRegex(@"^[a-fA-F0-9]{32}\z")]
        private static partial Regex BingCode();
    }
}
