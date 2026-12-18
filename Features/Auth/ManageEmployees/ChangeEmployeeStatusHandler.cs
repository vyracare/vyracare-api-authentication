using Vyracare.Auth.Common.Results;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Features.Auth.ManageEmployees;

/// <summary>
/// Ativa ou inativa um funcionario, impedindo a autoinativacao do administrador atual.
/// </summary>
public sealed class ChangeEmployeeStatusHandler(IUserRepository repository)
{
    /// <summary>
    /// Altera somente o status operacional e rejeita a autoinativacao do solicitante.
    /// </summary>
    public async Task<UseCaseResult<EmployeeManagementResponse>> HandleAsync(
        string id,
        ChangeEmployeeStatusRequest request,
        string? requesterId,
        string tenantId)
    {
        if (!request.Active && string.Equals(id, requesterId, StringComparison.Ordinal))
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "You cannot deactivate your own user");
        }

        var user = await repository.GetByIdInTenantAsync(id, tenantId);
        if (user?.TenantAccess is null)
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.NotFound, "Employee not found");
        }

        var expectedRole = user.TenantAccess.Role;
        if (!request.Active && string.Equals(expectedRole, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.Validation, "Owner access cannot be removed");
        }

        if (!await repository.SetActiveInTenantAsync(id, tenantId, expectedRole, request.Active))
        {
            return UseCaseResult<EmployeeManagementResponse>.Failure(UseCaseErrorType.NotFound, "Employee not found");
        }

        user.Active = request.Active;
        return UseCaseResult<EmployeeManagementResponse>.Success(EmployeeManagementMapper.ToResponse(user));
    }
}
