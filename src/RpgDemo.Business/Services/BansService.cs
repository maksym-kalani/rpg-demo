using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Business.Models.Bans;
using RpgDemo.Business.Models.Common;
using RpgDemo.Data;
using RpgDemo.Data.Entities;
using AuthorizationException = RpgDemo.Business.Exceptions.AuthorizationException;

namespace RpgDemo.Business.Services;

public class BansService(
    UserManager<AppUser> userManager,
    AppDbContext dbContext,
    ILogger<BansService> logger) : IBansService
{
    private static readonly SortMap<UserBan> SortMap =
        new SortMap<UserBan>(nameof(UserBan.BannedAt), SortDirection.Desc, b => b.Id)
            .Add(nameof(UserBan.BannedAt), b => b.BannedAt)
            .Add(nameof(UserBan.BannedUntil), b => b.BannedUntil!);

    public async Task BanUserAsync(ClaimsPrincipal actingUserPrincipal, BanUserRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Banning user {UserId}", request.UserId);
        var actingUserId = actingUserPrincipal.GetUserId();

        if (request.UserId == actingUserId)
            throw new BusinessValidationException(StringConstants.CannotBanSelf);

        var now = DateTime.UtcNow;
        var bannedUntil = request.BannedUntil is { } until
            ? DateTime.SpecifyKind(until, DateTimeKind.Utc)
            : (DateTime?)null;
        if (bannedUntil is not null && bannedUntil <= now)
            throw new BusinessValidationException(StringConstants.BannedUntilMustBeFuture);

        var actor = await GetUserAsync(actingUserId);
        var target = await userManager.FindByIdAsync(request.UserId)
            ?? throw new NotFoundException(string.Format(StringConstants.UserNotFound, request.UserId));

        await EnsureCanActOnAsync(actor, target);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        var activeBan = await dbContext.UserBans
            .ActiveForUser(target.Id, now)
            .OrderByDescending(b => b.BannedAt)
            .FirstOrDefaultAsync(ct);

        if (activeBan is not null)
        {
            activeBan.UnbannedAt = now;
            activeBan.UnbannedByUserId = actor.Id;
            activeBan.UnbanReason = StringConstants.SupersededByNewBan;
        }

        dbContext.UserBans.Add(new UserBan
        {
            Id = Guid.NewGuid(),
            UserId = target.Id,
            BannedAt = now,
            BannedUntil = bannedUntil,
            Reason = request.Reason,
            BannedByUserId = actor.Id,
        });

        await EnsureSucceededAsync(await userManager.SetLockoutEnabledAsync(target, true));
        await EnsureSucceededAsync(await userManager.SetLockoutEndDateAsync(
            target, bannedUntil is null
                ? DateTimeOffset.MaxValue
                : new DateTimeOffset(bannedUntil.Value)));
        await EnsureSucceededAsync(await userManager.UpdateSecurityStampAsync(target));
        await RefreshTokenOps.RevokeAllActiveAsync(dbContext, target.Id, ct);
        await dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        logger.LogDebug("Banned user {UserId}", request.UserId);
    }

    public async Task UnbanUserAsync(ClaimsPrincipal actingUserPrincipal, UnbanUserRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Unbanning user {UserId}", request.UserId);
        var actingUserId = actingUserPrincipal.GetUserId();
        var actor = await GetUserAsync(actingUserId);
        var target = await userManager.FindByIdAsync(request.UserId)
            ?? throw new NotFoundException(string.Format(StringConstants.UserNotFound, request.UserId));

        await EnsureCanActOnAsync(actor, target);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var activeBan = await dbContext.UserBans
            .ActiveForUser(target.Id, now)
            .OrderByDescending(b => b.BannedAt)
            .FirstOrDefaultAsync(ct)
            ?? throw new BusinessValidationException(StringConstants.UserNotCurrentlyBanned);

        activeBan.UnbannedAt = now;
        activeBan.UnbannedByUserId = actor.Id;
        activeBan.UnbanReason = request.UnbanReason;

        await EnsureSucceededAsync(await userManager.SetLockoutEndDateAsync(target, null));
        await EnsureSucceededAsync(await userManager.ResetAccessFailedCountAsync(target));
        await dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        logger.LogDebug("Unbanned user {UserId}", request.UserId);
    }

    public async Task<PagedResponse<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Querying user bans");
        IQueryable<UserBan> query = dbContext.UserBans
            .Include(b => b.User)
            .Include(b => b.BannedByUser)
            .Include(b => b.UnbannedByUser);

        if (!string.IsNullOrWhiteSpace(request.TargetUserId))
            query = query.Where(b => b.UserId == request.TargetUserId);

        if (!string.IsNullOrWhiteSpace(request.IssuerUserId))
            query = query.Where(b => b.BannedByUserId == request.IssuerUserId);

        if (request.ActiveOnly)
            query = query.Active(DateTime.UtcNow);

        var result = await query.ToPagedResponseAsync(request, SortMap, b => b.ToResponse(), ct);
        logger.LogDebug("Retrieved {Count} of {Total} user bans", result.Items.Count, result.TotalCount);
        return result;
    }

    private async Task<AppUser> GetUserAsync(string userId) =>
        await userManager.FindByIdAsync(userId)
        ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);

    private async Task EnsureCanActOnAsync(AppUser actor, AppUser target)
    {
        var actorRoles = await userManager.GetRolesAsync(actor);
        var targetRoles = await userManager.GetRolesAsync(target);

        if (AppRoles.RankOf(targetRoles) >= AppRoles.RankOf(actorRoles))
            throw new AuthorizationException(StringConstants.InsufficientPrivilegeToBan);
    }

    private static Task EnsureSucceededAsync(IdentityResult result)
    {
        if (result.Succeeded)
            return Task.CompletedTask;

        throw new BusinessValidationException(string.Join(", ", result.Errors.Select(e => e.Description)));
    }
}
