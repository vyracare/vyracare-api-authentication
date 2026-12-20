using Vyracare.Auth.Common.Results;
using Vyracare.Auth.Features.Auth.Shared.Domain;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Features.Auth.ManageEmployees;

/// <summary>
/// Exclui definitivamente um funcionário por decisão administrativa confirmada.
/// </summary>
public sealed class DeleteEmployeeHandler(IUserRepository repository, ITenancyProvisioner tenancy)
{
    /// <summary>
    /// Impede a autoexclusão, valida a existência do funcionário e remove seu cadastro.
    /// </summary>
    public async Task<UseCaseResult<bool>> HandleAsync(string id, string? requesterId, string tenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Validation, "Company context is required");
        }

        if (string.Equals(id, requesterId, StringComparison.Ordinal))
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Validation, "You cannot delete your own user");
        }

        var user = await repository.GetByIdInTenantAsync(id, tenantId);
        if (user?.TenantAccess is null)
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.NotFound, "Employee not found");
        }

        var tenantRole = user.TenantAccess.Role;
        if (string.Equals(tenantRole, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Validation, "Owner access cannot be removed");
        }

        IReadOnlyCollection<TenantAccess> memberships;
        try
        {
            memberships = await tenancy.GetMembershipsAsync(id);
        }
        catch
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Unavailable, "Company membership could not be verified");
        }

        var currentMembership = memberships.FirstOrDefault(membership =>
            string.Equals(membership.TenantId, tenantId, StringComparison.Ordinal) &&
            string.Equals(membership.MembershipId, user.TenantAccess.MembershipId, StringComparison.Ordinal) &&
            string.Equals(membership.Role, tenantRole, StringComparison.OrdinalIgnoreCase));
        if (currentMembership is null)
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Conflict, "Company membership changed; reload the employee before deleting");
        }

        var remainingMemberships = memberships
            .Where(membership => !string.Equals(membership.TenantId, tenantId, StringComparison.Ordinal))
            .ToArray();
        if (remainingMemberships.Length > 0)
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Conflict, "Employee belongs to another company; remove the company membership instead of deleting the shared account");
        }

        bool membershipRemoved;
        try
        {
            membershipRemoved = await tenancy.RemoveMemberAsync(tenantId, id, currentMembership.MembershipId, currentMembership.Role);
        }
        catch
        {
            try
            {
                var membershipsAfterAttempt = await tenancy.GetMembershipsAsync(id);
                membershipRemoved = !membershipsAfterAttempt.Any(membership =>
                    string.Equals(membership.TenantId, tenantId, StringComparison.Ordinal) &&
                    string.Equals(membership.MembershipId, currentMembership.MembershipId, StringComparison.Ordinal));
            }
            catch
            {
                return UseCaseResult<bool>.Failure(UseCaseErrorType.Unavailable, "Company membership removal is unconfirmed; reconcile the account before retrying");
            }
        }

        if (!membershipRemoved)
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Conflict, "Company membership changed; reload the employee before deleting");
        }

        IReadOnlyCollection<TenantAccess> membershipsAfterRemoval;
        try
        {
            membershipsAfterRemoval = await tenancy.GetMembershipsAsync(id);
        }
        catch
        {
            return await RestoreMembershipAsync(id, tenantId, currentMembership, "Company membership removal could not be confirmed");
        }

        if (membershipsAfterRemoval.Any(membership =>
            string.Equals(membership.TenantId, tenantId, StringComparison.Ordinal) &&
            string.Equals(membership.MembershipId, currentMembership.MembershipId, StringComparison.Ordinal)))
        {
            return UseCaseResult<bool>.Failure(UseCaseErrorType.Conflict, "Company membership is still active; reload the employee before deleting");
        }

        if (membershipsAfterRemoval.Count > 0)
        {
            return await RestoreMembershipAsync(id, tenantId, currentMembership,
                "Another company membership appeared during deletion; the original membership was restored", UseCaseErrorType.Conflict);
        }

        bool deleted;
        try
        {
            deleted = await repository.DeleteInTenantAsync(id, tenantId, currentMembership.MembershipId, currentMembership.Role);
            if (!deleted) deleted = await repository.GetByIdAsync(id) is null;
        }
        catch
        {
            try
            {
                deleted = await repository.GetByIdAsync(id) is null;
            }
            catch
            {
                return UseCaseResult<bool>.Failure(UseCaseErrorType.Unavailable, "Employee deletion is unconfirmed; reconcile the account before retrying");
            }
        }

        if (deleted) return UseCaseResult<bool>.Success(true);
        return await RestoreMembershipAsync(id, tenantId, currentMembership, "Employee record could not be deleted");
    }

    private async Task<UseCaseResult<bool>> RestoreMembershipAsync(
        string userId,
        string tenantId,
        TenantAccess removedMembership,
        string failureMessage,
        UseCaseErrorType failureType = UseCaseErrorType.Unavailable)
    {
        try
        {
            var restored = await tenancy.ProvisionMemberAsync(tenantId, userId, removedMembership.Role);
            if (await repository.RestoreTenantAccessIfUnchangedAsync(
                userId, tenantId, removedMembership.MembershipId, restored))
            {
                return UseCaseResult<bool>.Failure(failureType, failureMessage);
            }
        }
        catch
        {
            // The account and Tenancy data require reconciliation if compensation also fails.
        }

        return UseCaseResult<bool>.Failure(UseCaseErrorType.Unavailable, "Employee removal failed and the company membership could not be restored; reconcile the account and Tenancy data");
    }
}
