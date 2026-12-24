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

        /// <summary>Who the code belongs to, or null for a record that wasn't added from the backoffice.</summary>
        public string? PersonName { get; init; }

        public DateTimeOffset? DateAdded { get; init; }

        /// <summary>The note stored with the record, if the provider supports them.</summary>
        public string? Comment { get; init; }
    }

    public class DnsVerificationRecordRequestModel
    {
        [Required(AllowEmptyStrings = false)]
        [StringLength(300)]
        public required string Code { get; init; }

        [Required(AllowEmptyStrings = false)]
        [StringLength(200)]
        public required string PersonName { get; init; }

        /// <summary>Stored with the record when the provider supports comments, otherwise ignored.</summary>
        [StringLength(100)]
        public string? Comment { get; init; }
    }
}
