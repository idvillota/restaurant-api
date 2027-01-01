using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Restaurant.Api.Authorization;
using Restaurant.Api.Controllers;
using Restaurant.Application.Authorization;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Features.Sales.Bills;

namespace Restaurant.Tests.Unit.Api.Controllers;

public sealed class TenantSettingsControllerTests
{
    [Fact]
    public void Controller_requires_authentication_and_writes_require_settings_tenant()
    {
        Assert.NotNull(typeof(TenantSettingsController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(typeof(TenantSettingsController).GetCustomAttribute<RequireFeatureAttribute>());

        AssertWriteRequiresSettingsTenant(nameof(TenantSettingsController.Update));
        AssertWriteRequiresSettingsTenant(nameof(TenantSettingsController.SetLogo));
        AssertWriteRequiresSettingsTenant(nameof(TenantSettingsController.RemoveLogo));

        var get = typeof(TenantSettingsController).GetMethod(nameof(TenantSettingsController.Get));
        Assert.NotNull(get);
        Assert.Null(get!.GetCustomAttribute<RequireFeatureAttribute>());
    }

    [Fact]
    public async Task Get_returns_full_settings_when_caller_can_manage_settings()
    {
        var full = FullSettings();
        var service = new Mock<ITenantSettingsService>();
        service.Setup(s => s.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(full);

        var controller = CreateController(service.Object, FeatureCodes.SettingsTenant);
        var result = await controller.Get();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<TenantSettingsDto>(ok.Value);
        Assert.Equal("900123", body.TaxId);
        Assert.Equal("1876", body.DianResolutionNumber);
        Assert.Equal("secret-key", body.BreBKey);
        service.Verify(s => s.GetAsync(It.IsAny<CancellationToken>()), Times.Once);
        service.Verify(s => s.GetOperatingAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Get_returns_operating_settings_when_caller_cannot_manage_settings()
    {
        var operating = FullSettings().ToOperatingRead();
        var service = new Mock<ITenantSettingsService>();
        service.Setup(s => s.GetOperatingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(operating);

        var controller = CreateController(service.Object, FeatureCodes.ServiceSalon);
        var result = await controller.Get();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var body = Assert.IsType<TenantSettingsDto>(ok.Value);
        Assert.True(body.CounterServiceEnabled);
        Assert.Equal(string.Empty, body.TaxId);
        Assert.Null(body.BreBKey);
        service.Verify(s => s.GetOperatingAsync(It.IsAny<CancellationToken>()), Times.Once);
        service.Verify(s => s.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static void AssertWriteRequiresSettingsTenant(string methodName)
    {
        var method = typeof(TenantSettingsController).GetMethod(methodName);
        Assert.NotNull(method);
        var attribute = method!.GetCustomAttribute<RequireFeatureAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal(FeatureAuthorizationPolicies.For(FeatureCodes.SettingsTenant), attribute!.Policy);
    }

    private static TenantSettingsController CreateController(ITenantSettingsService service, string permission)
    {
        var controller = new TenantSettingsController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(PermissionClaims.Type, permission),
                    ],
                    authenticationType: "test")),
                },
            },
        };
        return controller;
    }

    private static TenantSettingsDto FullSettings() =>
        new()
        {
            TenantId = Guid.NewGuid(),
            TradeName = "Raiz",
            TaxId = "900123",
            DianResolutionNumber = "1876",
            BreBKey = "secret-key",
            CounterServiceEnabled = true,
        };
}
