using Asp.Versioning;
using Crumpled.VerifyOwnership.Dns;
using Crumpled.VerifyOwnership.DnsVerification;
using Crumpled.VerifyOwnership.Models;
using Crumpled.VerifyOwnership.Services;
using Crumpled.VerifyOwnership.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Web.Common.Authorization;

namespace Crumpled.VerifyOwnership.Controllers
{
    /// <summary>
    /// DNS verification records, read and written through whichever <see cref="IDnsProvider"/>s are installed.
    /// Changing DNS is an administrative action, so this needs access to the Settings section.
    /// </summary>
    [ApiVersion("1.0")]
    [ApiExplorerSettings(GroupName = "Crumpled.VerifyOwnership")]
    [Authorize(Policy = AuthorizationPolicies.SectionAccessSettings)]
    public class DnsVerificationController : CrumpledVerifyOwnershipApiControllerBase
    {
        private const string RecordsRoute = "dns/providers/{providerKey}/zones/{zoneId}/{engine}/records";

        // The names saved against records live in one document, so changes to it are made one at a time.
        private static readonly SemaphoreSlim NamesLock = new(1, 1);

        private readonly IDnsProvider[] _providers;
        private readonly IVerificationEntryStore _entries;

        public DnsVerificationController(IEnumerable<IDnsProvider> providers, IVerificationEntryStore entries)
        {
            _providers = providers.ToArray();
            _entries = entries;
        }

        [HttpGet("dns/providers")]
        [ProducesResponseType<DnsProvidersResponseModel>(StatusCodes.Status200OK)]
        public DnsProvidersResponseModel DnsProviders() => new()
        {
            Providers = _providers
                .Select(p => new DnsProviderModel
                {
                    Key = p.Key,
                    DisplayName = p.DisplayName,
                    IsConfigured = p.IsConfigured,
                    SupportsComments = p.SupportsComments,
                })
                .ToArray(),
        };

        [HttpGet("dns/providers/{providerKey}/zones")]
        [ProducesResponseType<DnsZonesResponseModel>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
        public async Task<IActionResult> DnsZones(string providerKey, CancellationToken cancellationToken)
        {
            if (Find(providerKey) is not { } provider)
            {
                return Missing("There is no DNS provider with that key.");
            }

            try
            {
                var zones = await provider.GetZonesAsync(cancellationToken);
                return Ok(new DnsZonesResponseModel
                {
                    Zones = zones.Select(z => new DnsZoneModel { Id = z.Id, Name = z.Name }).ToArray(),
                });
            }
            catch (DnsProviderException ex)
            {
                return ProviderFailed(ex);
            }
        }

        [HttpGet(RecordsRoute)]
        [ProducesResponseType<DnsVerificationRecordsResponseModel>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
        public Task<IActionResult> DnsRecords(string providerKey, string zoneId, string engine, CancellationToken cancellationToken) =>
            WithZone(providerKey, zoneId, engine, cancellationToken, async (provider, zone, type) =>
            {
                var records = await provider.GetRecordsAsync(zone.Id, type, cancellationToken);
                var names = (_entries.GetEntries(NamesKey(engine)) ?? []).ToDictionary(e => e.Id, StringComparer.Ordinal);

                return Ok(new DnsVerificationRecordsResponseModel
                {
                    Records = records
                        .Select(record => (record, code: DnsVerificationRules.ReadCode(engine, record, zone.Name)))
                        .Where(x => x.code is not null)
                        .Select(x =>
                        {
                            var saved = names.GetValueOrDefault(NameId(zone.Name, x.code!));
                            return new DnsVerificationRecordModel
                            {
                                RecordId = x.record.Id,
                                Code = x.code!,
                                Name = x.record.Name,
                                Value = x.record.Value,
                                PersonName = x.record.Comment ?? saved?.PersonName,
                                DateAdded = x.record.CreatedOn ?? saved?.DateAdded,
                            };
                        })
                        .ToArray(),
                });
            });

        [HttpPost(RecordsRoute)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
        public Task<IActionResult> CreateDnsRecord(
            string providerKey,
            string zoneId,
            string engine,
            DnsVerificationRecordRequestModel model,
            CancellationToken cancellationToken) =>
            WithZone(providerKey, zoneId, engine, cancellationToken, async (provider, zone, type) =>
            {
                if (DnsVerificationRules.CreateDraft(engine, model.Code, zone.Name) is not { } draft)
                {
                    return Problem(
                        engine == DnsVerificationRules.Bing
                            ? "A Bing code is 32 hexadecimal characters."
                            : "Enter the google-site-verification value shown by Search Console.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                var code = DnsVerificationRules.ReadCode(engine, ToRecord(draft), zone.Name)!;
                var existing = await provider.GetRecordsAsync(zone.Id, type, cancellationToken);

                var personName = model.PersonName.Trim();
                var record = existing.FirstOrDefault(r => string.Equals(DnsVerificationRules.ReadCode(engine, r, zone.Name), code, StringComparison.Ordinal));
                bool nameIsOnRecord;

                if (record is null)
                {
                    nameIsOnRecord = provider.SupportsComments;
                    await provider.CreateRecordAsync(zone.Id, draft with { Comment = nameIsOnRecord ? personName : null }, cancellationToken);
                }
                else
                {
                    // A record someone already added by hand is adopted rather than duplicated, comment and all.
                    nameIsOnRecord = record.Comment is not null;
                }

                // The name is only kept in Umbraco when the record can't carry it.
                await SaveNameAsync(engine, NameId(zone.Name, code), nameIsOnRecord ? null : personName, cancellationToken);
                return Ok();
            });

        [HttpDelete(RecordsRoute + "/{recordId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
        public Task<IActionResult> DeleteDnsRecord(
            string providerKey,
            string zoneId,
            string engine,
            string recordId,
            CancellationToken cancellationToken) =>
            WithZone(providerKey, zoneId, engine, cancellationToken, async (provider, zone, type) =>
            {
                // Read the record again rather than trusting the id: only a verification record may be deleted.
                var records = await provider.GetRecordsAsync(zone.Id, type, cancellationToken);
                var record = records.FirstOrDefault(r => string.Equals(r.Id, recordId, StringComparison.Ordinal));

                if (record is null || DnsVerificationRules.ReadCode(engine, record, zone.Name) is not { } code)
                {
                    return Missing("That verification record no longer exists.");
                }

                await provider.DeleteRecordAsync(zone.Id, record.Id, cancellationToken);
                await SaveNameAsync(engine, NameId(zone.Name, code), personName: null, cancellationToken);
                return Ok();
            });

        private static DnsRecord ToRecord(DnsRecordDraft draft) =>
            new() { Id = string.Empty, Type = draft.Type, Name = draft.Name, Value = draft.Value };

        private static string NamesKey(string engine) => engine + "-dns";

        private static string NameId(string zoneName, string code) => $"{zoneName.ToLowerInvariant()}/{code}";

        private IDnsProvider? Find(string providerKey) =>
            _providers.FirstOrDefault(p => string.Equals(p.Key, providerKey, StringComparison.OrdinalIgnoreCase));

        private ObjectResult Missing(string detail) => Problem(detail, statusCode: StatusCodes.Status404NotFound);

        private ObjectResult ProviderFailed(DnsProviderException ex) =>
            Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);

        // The zone must be one the provider lists, and its name comes from the provider rather than the request.
        private async Task<IActionResult> WithZone(
            string providerKey,
            string zoneId,
            string engine,
            CancellationToken cancellationToken,
            Func<IDnsProvider, DnsZone, DnsRecordType, Task<IActionResult>> action)
        {
            if (Find(providerKey) is not { } provider || DnsVerificationRules.RecordType(engine) is not { } type)
            {
                return Missing("There is no DNS provider or search engine with that key.");
            }

            try
            {
                var zones = await provider.GetZonesAsync(cancellationToken);
                var zone = zones.FirstOrDefault(z => string.Equals(z.Id, zoneId, StringComparison.Ordinal));

                return zone is null
                    ? Missing("That domain isn't available from this provider.")
                    : await action(provider, zone, type);
            }
            catch (DnsProviderException ex)
            {
                return ProviderFailed(ex);
            }
        }

        private async Task SaveNameAsync(string engine, string id, string? personName, CancellationToken cancellationToken)
        {
            await NamesLock.WaitAsync(cancellationToken);
            try
            {
                var key = NamesKey(engine);
                var entries = (_entries.GetEntries(key) ?? []).Where(e => e.Id != id).ToList();

                if (personName is not null)
                {
                    entries.Add(new VerificationEntry { Id = id, PersonName = personName, DateAdded = DateTimeOffset.UtcNow });
                }

                _entries.SetEntries(key, entries);
            }
            finally
            {
                NamesLock.Release();
            }
        }
    }
}
