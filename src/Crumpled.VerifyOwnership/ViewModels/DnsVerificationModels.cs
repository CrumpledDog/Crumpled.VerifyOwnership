using System.ComponentModel.DataAnnotations;

namespace Crumpled.VerifyOwnership.ViewModels
{
    public class DnsProvidersResponseModel
    {
        public required IReadOnlyList<DnsProviderModel> Providers { get; init; }
    }

    public class DnsProviderModel
    {
        public required string Key { get; init; }

        public required string DisplayName { get; init; }

        public required bool IsConfigured { get; init; }

        public required bool SupportsComments { get; init; }
    }

    public class DnsZonesResponseModel
    {
        public required IReadOnlyList<DnsZoneModel> Zones { get; init; }
    }

    public class DnsZoneModel
    {
        public required string Id { get; init; }

        public required string Name { get; init; }
    }

    public class DnsVerificationRecordsResponseModel
    {
        public required IReadOnlyList<DnsVerificationRecordModel> Records { get; init; }
    }

    public class DnsVerificationRecordModel
    {
        public required string RecordId { get; init; }

        public required string Code { get; init; }

        /// <summary>The record's fully qualified name.</summary>
        public required string Name { get; init; }

        public required string Value { get; init; }

        /// <summary>Who the code belongs to: the record's comment, or the name stored in Umbraco. Null if neither.</summary>
        public string? PersonName { get; init; }

        public DateTimeOffset? DateAdded { get; init; }
    }

    public class DnsVerificationRecordRequestModel
    {
        [Required(AllowEmptyStrings = false)]
        [StringLength(300)]
        public required string Code { get; init; }

        [Required(AllowEmptyStrings = false)]
        [StringLength(100)] // the longest record comment DNS hosts commonly accept
        public required string PersonName { get; init; }
    }
}
