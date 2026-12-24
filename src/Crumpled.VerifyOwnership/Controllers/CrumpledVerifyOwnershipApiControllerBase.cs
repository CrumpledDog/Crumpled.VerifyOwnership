using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Api.Common.Attributes;
using Umbraco.Cms.Api.Common.Filters;
using Umbraco.Cms.Web.Common.Routing;

namespace Crumpled.VerifyOwnership.Controllers
{
    [ApiController]
    [BackOfficeRoute("crumpledverifyownership/api/v{version:apiVersion}")]
    [MapToApi(Constants.ApiName)]
    [JsonOptionsName(Umbraco.Cms.Core.Constants.JsonOptionsNames.BackOffice)]
    // Each controller declares its own [Authorize] policy: a test fails for any that does not.
    public class CrumpledVerifyOwnershipApiControllerBase : ControllerBase
    {
    }
}
