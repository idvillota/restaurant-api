using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Interfaces;
using Restaurant.Application.Common.Options;
using Restaurant.Application.Features.Auth;
using Restaurant.Domain.Common;
using Restaurant.Domain.Entities;
using Restaurant.Application.Authorization;
using Restaurant.Infrastructure.Authorization;
using Restaurant.Infrastructure.Persistence;
using Restaurant.Infrastructure.Persistence.Seeding;

namespace Restaurant.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRolePermissionService _rolePermissions;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IKitchenPrinterService _kitchenPrinters;
    private readonly IEmailSender _emailSender;
    private readonly PlatformOptions _platform;
    private readonly EmailOptions _email;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUnitOfWork unitOfWork,
        ApplicationDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IRolePermissionService rolePermissions,
        ICurrentTenantContext tenantContext,
        IKitchenPrinterService kitchenPrinters,
        IEmailSender emailSender,
        IOptions<PlatformOptions> platform,
        IOptions<EmailOptions> email,
        ILogger<AuthService> logger)
    {
        _unitOfWork = unitOfWork;
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _rolePermissions = rolePermissions;
        _tenantContext = tenantContext;
        _kitchenPrinters = kitchenPrinters;
        _emailSender = emailSender;
        _platform = platform.Value;
        _email = email.Value;
        _logger = logger;
    }

    public async Task<AuthResponseDto> RegisterTenantAsync(RegisterTenantDto dto, CancellationToken cancellationToken = default)
    {
        var users = _unitOfWork.Repository<User>();
        var tenants = _unitOfWork.Repository<Tenant>();
        var rolesRepo = _unitOfWork.Repository<Role>();
        var tenantUsers = _unitOfWork.Repository<TenantUser>();

        var normalizedEmail = NormalizeEmail(dto.AdminEmail);
        if (await users.Query().AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
            throw new InvalidOperationException("Email is already registered.");

        var slugBase = Slugify(dto.TenantName);
        var slug = await EnsureUniqueSlugAsync(tenants, slugBase, cancellationToken);

        var tenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = dto.TenantName.Trim(),
            Slug = slug,
        };

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = dto.AdminEmail.Trim(),
            NormalizedEmail = normalizedEmail,
            PasswordHash = _passwordHasher.Hash(dto.Password),
            DisplayName = dto.AdminDisplayName?.Trim(),
        };

        var roles = new[]
        {
            NewRole(tenant.Id, SystemRoles.Administrator),
            NewRole(tenant.Id, SystemRoles.Manager),
            NewRole(tenant.Id, SystemRoles.Waitress),
            NewRole(tenant.Id, SystemRoles.Cashier),
        };

        var tenantUser = new TenantUser
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            UserId = user.Id,
        };

        var adminRole = roles.First(r => r.Name == SystemRoles.Administrator);
        tenantUser.TenantUserRoles.Add(new TenantUserRole
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            TenantUserId = tenantUser.Id,
            RoleId = adminRole.Id,
        });

        // Set tenant before persistence so fail-closed filters apply to follow-up setup.
        _tenantContext.TenantId = tenant.Id;

        await tenants.AddAsync(tenant, cancellationToken);
        await users.AddAsync(user, cancellationToken);
        await rolesRepo.AddRangeAsync(roles, cancellationToken);
        await tenantUsers.AddAsync(tenantUser, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await IngredientMovementTypeBootstrap.EnsureForTenantAsync(_db, tenant.Id, cancellationToken);
        await ProductMovementTypeBootstrap.EnsureForTenantAsync(_db, tenant.Id, cancellationToken);
        await _kitchenPrinters.EnsureDefaultStationAsync(tenant.Id, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        await _rolePermissions.UpdateRolePermissionsAsync(
            adminRole.Id,
            new Application.Features.Organization.RolePermissions.UpdateRolePermissionsDto
            {
                FeatureCodes = Application.Authorization.FeatureCodes.All,
            },
            cancellationToken);
        await AssignDefaultRolePermissionsAsync(tenant.Id, roles.Where(r => r.Id != adminRole.Id), cancellationToken);

        var permissions = await _rolePermissions.GetPermissionCodesForUserAsync(user.Id, tenant.Id, cancellationToken);
        var token = _jwtTokenService.CreateAccessToken(
            user.Id,
            tenant.Id,
            user.Email,
            new[] { SystemRoles.Administrator },
            permissions);
        return new AuthResponseDto
        {
            AccessToken = token,
            UserId = user.Id,
            TenantId = tenant.Id,
            TenantSlug = tenant.Slug,
            Email = user.Email,
            Roles = new[] { SystemRoles.Administrator },
            Permissions = permissions,
            IsPlatformAdmin = IsPlatformAdminEmail(user.Email),
            Workspace = AuthWorkspaces.Restaurant,
            BrandTheme = UserPreferences.NormalizeBrandTheme(tenantUser.BrandTheme),
            ColorScheme = UserPreferences.NormalizeColorScheme(tenantUser.ColorScheme),
        };
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken cancellationToken = default)
    {
        var users = _unitOfWork.Repository<User>();

        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await users.Query().AsNoTracking().FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (user is null || !_passwordHasher.Verify(dto.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid credentials.");

        // Login has no tenant context yet — must ignore global tenant filters.
        var memberships = await _db.TenantUsers
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Include(tu => tu.Tenant)
            .Include(tu => tu.TenantUserRoles).ThenInclude(tur => tur.Role)
            .Where(tu => tu.UserId == user.Id && tu.IsActive && tu.Tenant.IsActive)
            .ToListAsync(cancellationToken);

        if (memberships.Count == 0)
            throw new UnauthorizedAccessException("No active tenant memberships.");

        var wantsConsole = string.Equals(
            dto.Workspace?.Trim(),
            AuthWorkspaces.Console,
            StringComparison.OrdinalIgnoreCase);
        if (wantsConsole)
        {
            if (!IsPlatformAdminEmail(user.Email))
                throw new UnauthorizedAccessException("Solo administradores de plataforma pueden entrar a Consola Hinova.");
            return BuildConsoleAuthResponse(user);
        }

        var isPlatformAdmin = IsPlatformAdminEmail(user.Email);
        TenantUser membership;
        if (!string.IsNullOrWhiteSpace(dto.TenantSlug))
        {
            var slug = dto.TenantSlug.Trim().ToLowerInvariant();
            membership = memberships.FirstOrDefault(m => m.Tenant.Slug == slug)
                ?? throw new UnauthorizedAccessException("Tenant not found for this account.");
        }
        else if (isPlatformAdmin)
        {
            throw new WorkspaceRequiredLoginException(ToTenantOptions(memberships));
        }
        else if (memberships.Count == 1)
        {
            membership = memberships[0];
        }
        else
        {
            throw new MultipleTenantsLoginException(ToTenantOptions(memberships));
        }

        return await BuildAuthResponseAsync(user, membership, cancellationToken);
    }

    public async Task<IReadOnlyList<LoginTenantOptionDto>> ListMyTenantsAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserOrThrowAsync(cancellationToken);
        EnsurePlatformAdminEmail(user.Email);

        var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);
        return memberships
            .Select(m => new LoginTenantOptionDto
            {
                Slug = m.Tenant.Slug,
                Name = m.Tenant.Name,
            })
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<AuthResponseDto> SwitchTenantAsync(
        SwitchTenantDto dto,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserOrThrowAsync(cancellationToken);
        EnsurePlatformAdminEmail(user.Email);

        var slug = dto.TenantSlug?.Trim().ToLowerInvariant() ?? string.Empty;
        if (slug.Length == 0)
            throw new InvalidOperationException("Debe indicar el local (tenantSlug).");

        var memberships = await LoadActiveMembershipsAsync(user.Id, cancellationToken);
        var membership = memberships.FirstOrDefault(m => m.Tenant.Slug == slug)
            ?? throw new UnauthorizedAccessException("Tenant not found for this account.");

        return await BuildAuthResponseAsync(user, membership, cancellationToken);
    }

    public async Task<AuthResponseDto> EnterConsoleAsync(CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserOrThrowAsync(cancellationToken);
        EnsurePlatformAdminEmail(user.Email);
        return BuildConsoleAuthResponse(user);
    }

    private async Task<User> GetCurrentUserOrThrowAsync(CancellationToken cancellationToken)
    {
        var userId = _tenantContext.UserId;
        if (userId is null || userId == Guid.Empty)
            throw new UnauthorizedAccessException("No hay sesión activa.");

        var user = await _unitOfWork.Repository<User>().Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        return user ?? throw new UnauthorizedAccessException("Usuario no encontrado.");
    }

    private void EnsurePlatformAdminEmail(string email)
    {
        if (!IsPlatformAdminEmail(email))
            throw new UnauthorizedAccessException("Solo administradores de plataforma pueden cambiar de local.");
    }

    private async Task<List<TenantUser>> LoadActiveMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await _db.TenantUsers
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Include(tu => tu.Tenant)
            .Include(tu => tu.TenantUserRoles).ThenInclude(tur => tur.Role)
            .Where(tu => tu.UserId == userId && tu.IsActive && tu.Tenant.IsActive)
            .ToListAsync(cancellationToken);

    private async Task<AuthResponseDto> BuildAuthResponseAsync(
        User user,
        TenantUser membership,
        CancellationToken cancellationToken)
    {
        var roles = membership.TenantUserRoles.Select(tur => tur.Role.Name).Distinct().ToList();
        var permissions = await _rolePermissions.GetPermissionCodesForUserAsync(
            user.Id,
            membership.TenantId,
            cancellationToken);
        var token = _jwtTokenService.CreateAccessToken(
            user.Id,
            membership.TenantId,
            user.Email,
            roles,
            permissions);
        return new AuthResponseDto
        {
            AccessToken = token,
            UserId = user.Id,
            TenantId = membership.TenantId,
            TenantSlug = membership.Tenant.Slug,
            Email = user.Email,
            Roles = roles,
            Permissions = permissions,
            IsPlatformAdmin = IsPlatformAdminEmail(user.Email),
            Workspace = AuthWorkspaces.Restaurant,
            BrandTheme = UserPreferences.NormalizeBrandTheme(membership.BrandTheme),
            ColorScheme = UserPreferences.NormalizeColorScheme(membership.ColorScheme),
        };
    }

    private AuthResponseDto BuildConsoleAuthResponse(User user)
    {
        var token = _jwtTokenService.CreateConsoleAccessToken(user.Id, user.Email);
        return new AuthResponseDto
        {
            AccessToken = token,
            UserId = user.Id,
            TenantId = Guid.Empty,
            TenantSlug = string.Empty,
            Email = user.Email,
            Roles = Array.Empty<string>(),
            Permissions = Array.Empty<string>(),
            IsPlatformAdmin = true,
            Workspace = AuthWorkspaces.Console,
            BrandTheme = UserPreferences.DefaultBrandTheme,
            ColorScheme = UserPreferences.DefaultColorScheme,
        };
    }

    private static List<LoginTenantOptionDto> ToTenantOptions(IEnumerable<TenantUser> memberships) =>
        memberships
            .Select(m => new LoginTenantOptionDto
            {
                Slug = m.Tenant.Slug,
                Name = m.Tenant.Name,
            })
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private bool IsPlatformAdminEmail(string email)
    {
        var allowed = _platform.AdminEmails ?? [];
        return allowed.Any(a => string.Equals(a.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private async Task AssignDefaultRolePermissionsAsync(
        Guid tenantId,
        IEnumerable<Role> roles,
        CancellationToken cancellationToken)
    {
        foreach (var role in roles)
        {
            if (!FeatureCatalog.DefaultFeaturesByRole.TryGetValue(role.Name, out var codes))
                continue;

            await _rolePermissions.UpdateRolePermissionsAsync(
                role.Id,
                new Application.Features.Organization.RolePermissions.UpdateRolePermissionsDto { FeatureCodes = codes },
                cancellationToken);
        }
    }

    private static Role NewRole(Guid tenantId, string name)
    {
        var normalized = name.Trim().ToUpperInvariant();
        return new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name,
            NormalizedName = normalized,
        };
    }

    private static async Task<string> EnsureUniqueSlugAsync(
        IRepository<Tenant> tenants,
        string baseSlug,
        CancellationToken cancellationToken)
    {
        var slug = baseSlug;
        var i = 0;
        while (await tenants.Query().AnyAsync(t => t.Slug == slug, cancellationToken))
        {
            i++;
            slug = $"{baseSlug}-{i}";
        }

        return slug;
    }

    public async Task<ForgotPasswordResultDto> RequestPasswordResetAsync(
        ForgotPasswordDto dto,
        CancellationToken cancellationToken = default)
    {
        var result = new ForgotPasswordResultDto();
        var normalizedEmail = NormalizeEmail(dto.Email);
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        // Always look successful to the client (no email enumeration).
        if (user is null)
        {
            _logger.LogInformation("Password reset requested for unknown email");
            return result;
        }

        var now = DateTime.UtcNow;
        var existing = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.UsedAtUtc == null && t.ExpiresAtUtc > now)
            .ToListAsync(cancellationToken);
        foreach (var old in existing)
            old.UsedAtUtc = now;

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var minutes = Math.Clamp(_email.ResetTokenMinutes, 5, 24 * 60);
        var entity = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashResetToken(rawToken),
            ExpiresAtUtc = now.AddMinutes(minutes),
            CreatedAtUtc = now,
        };
        _db.PasswordResetTokens.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        var baseUrl = (_email.PublicAppBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = "http://localhost:5173";
        var resetUrl = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        var subject = "Restablecer contraseña · Host";
        var plain = PasswordResetEmailContent.BuildPlainText(user.DisplayName, resetUrl, minutes);
        var html = PasswordResetEmailContent.BuildHtml(user.DisplayName, resetUrl, minutes);

        try
        {
            await _emailSender.SendAsync(user.Email, subject, plain, html, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password reset email for user {UserId}", user.Id);
            throw new InvalidOperationException(
                "No se pudo enviar el correo de recuperación. Intente más tarde o contacte al administrador.");
        }

        // Local/dev only: Logging provider does not send a real inbox message.
        if (string.Equals(_email.Provider, "Logging", StringComparison.OrdinalIgnoreCase))
            result.DevResetUrl = resetUrl;

        return result;
    }

    public async Task ResetPasswordAsync(ResetPasswordDto dto, CancellationToken cancellationToken = default)
    {
        var rawToken = dto.Token?.Trim() ?? string.Empty;
        if (rawToken.Length < 20)
            throw new InvalidOperationException("El enlace no es válido o ya expiró.");

        var hash = HashResetToken(rawToken);
        var now = DateTime.UtcNow;
        var token = await _db.PasswordResetTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.UsedAtUtc == null && t.ExpiresAtUtc > now,
                cancellationToken);

        if (token is null)
            throw new InvalidOperationException("El enlace no es válido o ya expiró.");

        token.User.PasswordHash = _passwordHasher.Hash(dto.NewPassword);
        token.User.UpdatedAtUtc = now;
        token.UsedAtUtc = now;

        // Invalidate any other outstanding tokens for this user.
        var others = await _db.PasswordResetTokens
            .Where(t => t.UserId == token.UserId && t.Id != token.Id && t.UsedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var other in others)
            other.UsedAtUtc = now;

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Password reset completed for user {UserId}", token.UserId);
    }

    private static string HashResetToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    private static string Slugify(string name)
    {
        var lower = name.Trim().ToLowerInvariant();
        var slug = Regex.Replace(lower, @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "tenant" : slug;
    }
}
