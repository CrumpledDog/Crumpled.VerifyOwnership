using System.Reflection;
using Crumpled.VerifyOwnership.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Web.Common.Authorization;

namespace Crumpled.VerifyOwnership.Tests;

public class ControllerAuthorizationTests
{
    [Fact]
    public void EveryControllerHasAnExplicitPolicy()
    {
        var controllers = typeof(CrumpledVerifyOwnershipApiControllerBase).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && t != typeof(CrumpledVerifyOwnershipApiControllerBase) && typeof(ControllerBase).IsAssignableFrom(t))
            .ToArray();

        Assert.NotEmpty(controllers);
        Assert.All(controllers, c => Assert.Contains(c.GetCustomAttributes<AuthorizeAttribute>(true), a => !string.IsNullOrEmpty(a.Policy)));
    }

    [Fact]
    public void ChangingDnsNeedsTheSettingsSection() =>
        Assert.Equal(
            AuthorizationPolicies.SectionAccessSettings,
            Assert.Single(typeof(DnsVerificationController).GetCustomAttributes<AuthorizeAttribute>(true)).Policy);
}
