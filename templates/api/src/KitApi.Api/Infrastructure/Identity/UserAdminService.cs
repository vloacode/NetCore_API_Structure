using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using KitApi.Application.Abstractions.Persistence;
using KitApi.Application.Abstractions.Services;
using KitApi.Application.Common.Paging;
using KitApi.Application.Common.Results;
using KitApi.Application.Common.Security;
using KitApi.Application.Features.Auth;
using KitApi.Domain.Common;
using KitApi.Infrastructure.Persistence;

namespace KitApi.Infrastructure.Identity;

public sealed class UserAdminService(
    UserManager<AppUser> userManager,
    RoleManager<AppRole> roleManager,
    AppDbContext db,
    IUnitOfWork uow,
    SessionManager sessions,
    AccountEmails emails,
    ICurrentUserService currentUser,
    ISecurityAuditLog audit,
    TimeProvider clock) : IUserAdminService
{
    public async Task<Result<PagedResult<UserSummaryDto>>> GetPagedAsync(UserFilter filter, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var query = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
#if (sqlserver)
            query = query.Where(u => u.Email!.Contains(s) || u.FirstName!.Contains(s) || u.LastName!.Contains(s));
#endif
#if (postgresql)
            query = query.Where(u => EF.Functions.ILike(u.Email!, $"%{s}%") || EF.Functions.ILike(u.FirstName!, $"%{s}%") || EF.Functions.ILike(u.LastName!, $"%{s}%"));
#endif
        }

        if (filter.IsActive.HasValue)
            query = query.Where(u => u.IsActive == filter.IsActive);

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var role = filter.Role.Trim().ToUpperInvariant();
            query = query.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id &&
                                     db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == role)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(u => u.Email).ThenBy(u => u.Id)
            .Skip(filter.Skip).Take(filter.PageSize)
            .Select(u => new UserSummaryDto(
                u.Id,
                u.Email!,
                ((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim(),
                u.IsActive,
                u.EmailConfirmed,
                u.LockoutEnd != null && u.LockoutEnd > now,
                (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                 where ur.UserId == u.Id select r.Name!).ToList()))
            .ToListAsync(ct);

        return new PagedResult<UserSummaryDto>(items, filter.PageNumber, filter.PageSize, total);
    }

    public async Task<Result<UserDetailDto>> GetByIdAsync(EntityKey id, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        return user is null ? UserAdminErrors.NotFound(id) : await ToDetailAsync(user);
    }

    public async Task<Result<UserDetailDto>> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
            return AuthErrors.EmailInUse;

        var roles = request.Roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var missing = await MissingRolesAsync(roles);
        if (missing.Count > 0)
            return UserAdminErrors.RolesNotFound(missing);

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FirstName = request.FirstName?.Trim(),
            LastName = request.LastName?.Trim(),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        // Usuario + roles en una transacción (UserManager comparte el DbContext del UnitOfWork).
        var created = await uow.ExecuteInTransactionAsync(async _ =>
        {
            var result = await userManager.CreateAsync(user);   // sin contraseña: la define el usuario
            if (!result.Succeeded) return Result.Failure(Error.FromIdentity(result.Errors));

            if (roles.Count > 0)
            {
                result = await userManager.AddToRolesAsync(user, roles);
                if (!result.Succeeded) return Result.Failure(Error.FromIdentity(result.Errors));
            }
            return Result.Success();
        }, ct);

        if (created.IsFailure)
            return created.Error;

        // Efecto externo FUERA de la transacción.
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        await emails.SendSetPasswordAsync(user, token, ct);

        return await ToDetailAsync(user);
    }

    public async Task<Result> LockAsync(EntityKey id, LockUserRequest request, CancellationToken ct)
    {
        if (id == currentUser.UserId) return UserAdminErrors.CannotModifySelf;
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        if (user is null) return UserAdminErrors.NotFound(id);

        await userManager.SetLockoutEnabledAsync(user, true);
        await userManager.SetLockoutEndDateAsync(user, request.Until ?? DateTimeOffset.MaxValue);
        await sessions.RevokeAllAsync(user.Id, "Locked by admin", ct);
        await audit.WriteAsync(SecurityEventTypes.UserLocked, user.Id, request.Until is null ? "Sin fecha de fin" : $"Hasta {request.Until:O}", ct);
        return Result.Success();
    }

    public async Task<Result> UnlockAsync(EntityKey id, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        if (user is null) return UserAdminErrors.NotFound(id);

        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        await audit.WriteAsync(SecurityEventTypes.UserUnlocked, user.Id, null, ct);
        return Result.Success();
    }

    public async Task<Result> SetActiveAsync(EntityKey id, bool isActive, CancellationToken ct)
    {
        if (!isActive && id == currentUser.UserId) return UserAdminErrors.CannotModifySelf;
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        if (user is null) return UserAdminErrors.NotFound(id);

        user.IsActive = isActive;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded) return Error.FromIdentity(result.Errors);

        if (!isActive)
            await sessions.RevokeAllAsync(user.Id, "Deactivated by admin", ct);
        await audit.WriteAsync(isActive ? SecurityEventTypes.UserActivated : SecurityEventTypes.UserDeactivated, user.Id, null, ct);
        return Result.Success();
    }

    public async Task<Result> SetRolesAsync(EntityKey id, SetRolesRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        if (user is null) return UserAdminErrors.NotFound(id);

        var target = request.Roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var missing = await MissingRolesAsync(target);
        if (missing.Count > 0) return UserAdminErrors.RolesNotFound(missing);

        // Un admin no puede quitarse a sí mismo el rol Admin (evita quedarse sin administradores).
        if (id == currentUser.UserId && !target.Contains(AppRoles.Admin, StringComparer.OrdinalIgnoreCase))
            return UserAdminErrors.CannotModifySelf;

        var current = await userManager.GetRolesAsync(user);
        var toRemove = current.Except(target, StringComparer.OrdinalIgnoreCase).ToList();
        var toAdd = target.Except(current, StringComparer.OrdinalIgnoreCase).ToList();

        // Los roles nuevos llegan en el próximo refresh; quitar uno cierra las sesiones para que deje de valer ya.
        var result = await uow.ExecuteInTransactionAsync(async _ =>
        {
            if (toRemove.Count > 0)
            {
                var removed = await userManager.RemoveFromRolesAsync(user, toRemove);
                if (!removed.Succeeded) return Result.Failure(Error.FromIdentity(removed.Errors));
            }
            if (toAdd.Count > 0)
            {
                var added = await userManager.AddToRolesAsync(user, toAdd);
                if (!added.Succeeded) return Result.Failure(Error.FromIdentity(added.Errors));
            }
            return Result.Success();
        }, ct);

        if (result.IsSuccess && toRemove.Count > 0)
            await sessions.RevokeAllAsync(user.Id, "Roles removed", ct);
        if (result.IsSuccess && (toAdd.Count > 0 || toRemove.Count > 0))
            await audit.WriteAsync(SecurityEventTypes.UserRolesChanged, user.Id, $"Roles: {string.Join(", ", target)}", ct);
        return result;
    }

    public async Task<Result> SendPasswordResetAsync(EntityKey id, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id.ToInvariantString());
        if (user is null) return UserAdminErrors.NotFound(id);

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        await emails.SendPasswordResetAsync(user, token, ct);
        return Result.Success();
    }

    public async Task<Result> RevokeSessionsAsync(EntityKey id, CancellationToken ct)
    {
        if (await userManager.FindByIdAsync(id.ToInvariantString()) is null) return UserAdminErrors.NotFound(id);
        await sessions.RevokeAllAsync(id, "Revoked by admin", ct);
        await audit.WriteAsync(SecurityEventTypes.SessionsRevoked, id, "Por un administrador", ct);
        return Result.Success();
    }

    private async Task<List<string>> MissingRolesAsync(IEnumerable<string> roles)
    {
        var missing = new List<string>();
        foreach (var role in roles)
            if (!await roleManager.RoleExistsAsync(role)) missing.Add(role);
        return missing;
    }

    private async Task<UserDetailDto> ToDetailAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDetailDto(user.Id, user.Email!, user.FirstName, user.LastName, user.PhoneNumber,
            user.IsActive, user.EmailConfirmed, user.TwoFactorEnabled, user.LockoutEnd, user.AccessFailedCount,
            user.CreatedAt, user.LastLoginAt, roles.ToList());
    }
}
