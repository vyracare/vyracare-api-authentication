using Vyracare.Auth.Common.Results;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Features.Auth.ManageEmployees;

/// <summary>
/// Valida e atualiza os dados administrativos sem tocar na senha do funcionario.
/// </summary>
public sealed class UpdateEmployeeHandler(IUserRepository repository, ITenancyProvisioner tenancy)
{
    /// <summary>
    /// Valida a solicitacao, preserva a credencial e persiste os campos administrativos permitidos.
    /// </summary>
    public async Task<UseCaseResult<EmployeeManagementResponse>> HandleAsync(
        string id,
        UpdateEmployeeRequest request,
        string? requesterId,
        string tenantId)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.AccessLevel))
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "Name, email and access level are required");
        }

        if (!new[] { "Administrador", "Gestor", "Operacional", "Leitura" }.Contains(request.AccessLevel.Trim(), StringComparer.OrdinalIgnoreCase))
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "Invalid access level");

        var user = await repository.GetByIdInTenantAsync(id, tenantId);
        if (user is null)
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.NotFound, "Employee not found");
        }

        if (!request.Active && string.Equals(user.Id, requesterId, StringComparison.Ordinal))
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "You cannot deactivate your own user");
        }

        if (user.TenantAccess is null)
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.NotFound, "Employee not found");
        var oldRole = user.TenantAccess.Role;
        var isOwner = string.Equals(oldRole, "Owner", StringComparison.OrdinalIgnoreCase);
        if (isOwner && (!request.Active || !string.Equals(request.AccessLevel.Trim(), "Administrador", StringComparison.OrdinalIgnoreCase)))
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "Owner access cannot be removed");
        var newRole = isOwner ? "Owner" : string.Equals(request.AccessLevel.Trim(), "Administrador", StringComparison.OrdinalIgnoreCase) ? "Administrator" : "Member";

        var normalizedEmail = request.Email.Trim();
        var emailOwner = await repository.GetByEmailAsync(normalizedEmail);
        if (emailOwner is not null && emailOwner.Id != user.Id)
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Conflict, "Email already in use");
        }

        user.FullName = request.FullName.Trim();
        user.Email = normalizedEmail;
        user.Phone = request.Phone?.Trim();
        user.Role = request.Role?.Trim();
        user.Department = request.Department?.Trim();
        user.AccessLevel = request.AccessLevel.Trim();
        user.Active = request.Active;

        var roleChanged = !string.Equals(oldRole, newRole, StringComparison.Ordinal);
        if (roleChanged)
        {
            try { await tenancy.ChangeMemberRoleAsync(tenantId, id, oldRole, newRole); }
            catch { return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Unavailable, "Membership update failed"); }
        }
        user.TenantAccess = user.TenantAccess with { Role = newRole };
        try
        {
            if (!await repository.UpdateEmployeeInTenantAsync(user, tenantId, oldRole))
                throw new InvalidOperationException("Employee changed during update");
        }
        catch
        {
            if (roleChanged)
            {
                try { await tenancy.ChangeMemberRoleAsync(tenantId, id, newRole, oldRole); }
                catch { /* Reconciliation is required if compensation is unavailable. */ }
            }
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Unavailable, "Employee update failed");
        }
        return UseCaseResult<EmployeeManagementResponse>.Success(EmployeeManagementMapper.ToResponse(user));
    }
}
