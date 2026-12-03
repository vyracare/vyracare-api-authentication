using Vyracare.Auth.Common.Results;
using Vyracare.Auth.Features.Auth.Shared;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Features.Auth.Self;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed class ChangePasswordHandler(IUserRepository users, IPasswordHasher hasher)
{
    public async Task<UseCaseResult<MessageResponse>> HandleAsync(string userId, string tenantId, string membershipId, ChangePasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(membershipId))
            return UseCaseResult<MessageResponse>.Failure(UseCaseErrorType.Unauthorized, "Tenant context required");
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6 || request.NewPassword.Length > 1024)
            return UseCaseResult<MessageResponse>.Failure(UseCaseErrorType.Validation, "A senha deve ter entre 6 e 1024 caracteres");

        var user = await users.GetByIdAsync(userId);
        if (user is null || !user.Active || user.TenantAccess is null || user.TenantAccess.TenantId != tenantId || user.TenantAccess.MembershipId != membershipId)
            return UseCaseResult<MessageResponse>.Failure(UseCaseErrorType.Unauthorized, "Invalid tenant context");
        var previousHash = user.PasswordHash;
        if (string.IsNullOrEmpty(previousHash) || !hasher.Verify(request.CurrentPassword, previousHash))
            return UseCaseResult<MessageResponse>.Failure(UseCaseErrorType.Unauthorized, "Senha atual incorreta");
        if (!await users.ChangeOwnPasswordAsync(userId, tenantId, membershipId, previousHash, hasher.Hash(request.NewPassword)))
            return UseCaseResult<MessageResponse>.Failure(UseCaseErrorType.Conflict, "A credencial foi alterada; tente novamente");
        return UseCaseResult<MessageResponse>.Success(new MessageResponse("Senha alterada"));
    }
}
