using Vyracare.Auth.Features.Auth.Shared.Domain;

namespace Vyracare.Auth.Features.Auth.Shared.Ports;

/// <summary>
/// Define a porta de persistência usada pelos casos de uso de autenticação.
/// Os handlers dependem desta interface para não conhecer detalhes de MongoDB ou qualquer outra tecnologia.
/// </summary>
public interface IUserRepository
{
    Task<bool> ChangeOwnPasswordAsync(string id, string tenantId, string membershipId, string previousHash, string newHash) => Task.FromResult(false);
    Task<string?> GetOwnPhotoAsync(string id, string tenantId, string membershipId) => Task.FromResult<string?>(null);
    Task<bool> SetOwnPhotoAsync(string id, string tenantId, string membershipId, string photo) => Task.FromResult(false);
    /// <summary>
    /// Recupera um usuário a partir do e-mail informado.
    /// </summary>
    /// <param name="email">E-mail usado como critério de busca.</param>
    /// <returns>Usuário encontrado ou <see langword="null"/> quando não existir.</returns>
    Task<User?> GetByEmailAsync(string email);

    /// <summary>
    /// Pesquisa usuarios ativos por nome, e-mail ou telefone para selecao operacional.
    /// </summary>
    Task<IReadOnlyCollection<User>> SearchActiveAsync(string? search, int limit);

    Task<IReadOnlyCollection<User>> SearchActiveInTenantAsync(string tenantId, string? search, int limit) =>
        throw new NotSupportedException();

    /// <summary>
    /// Pesquisa usuarios para a gestao administrativa, incluindo registros inativos.
    /// </summary>
    Task<IReadOnlyCollection<User>> SearchAllAsync(string? search, int limit);

    /// <summary>Pesquisa funcionarios exclusivamente na empresa informada.</summary>
    Task<IReadOnlyCollection<User>> SearchAllInTenantAsync(string tenantId, string? search, int limit) =>
        throw new NotSupportedException();

    /// <summary>
    /// Recupera um usuario pelo identificador persistido.
    /// </summary>
    Task<User?> GetByIdAsync(string id);

    Task<User?> GetByIdInTenantAsync(string id, string tenantId) => throw new NotSupportedException();
    Task<bool> UpdateEmployeeInTenantAsync(User user, string tenantId, string expectedRole) => throw new NotSupportedException();
    Task<bool> SetActiveInTenantAsync(string id, string tenantId, string expectedRole, bool active) =>
        throw new NotSupportedException();

    /// <summary>
    /// Atualiza os dados cadastrais e de acesso sem alterar a credencial do usuario.
    /// </summary>
    Task<bool> UpdateAsync(User user);

    /// <summary>
    /// Altera somente o status operacional do usuario.
    /// </summary>
    Task<bool> SetActiveAsync(string id, bool active);

    /// <summary>
    /// Exclui definitivamente o usuário identificado.
    /// </summary>
    Task<bool> DeleteAsync(string id);
    Task<bool> DeleteInTenantAsync(string id, string tenantId, string membershipId, string expectedRole) => Task.FromResult(false);
    Task<bool> RestoreTenantAccessIfUnchangedAsync(string id, string expectedTenantId, string expectedMembershipId, TenantAccess restoredAccess) => Task.FromResult(false);

    /// <summary>
    /// Persiste um novo usuário na base.
    /// </summary>
    /// <param name="user">Entidade de domínio pronta para gravação.</param>
    /// <returns>A própria entidade com eventuais ajustes feitos pelo repositório, como o identificador.</returns>
    Task<User> AddAsync(User user);

    /// <summary>Atualiza a projecao de acesso ao tenant depois do provisionamento.</summary>
    Task<bool> SetTenantAccessAsync(string id, TenantAccess tenantAccess) => Task.FromResult(false);

    /// <summary>
    /// Define a senha do usuário somente se ele ainda não possuir um hash persistido.
    /// Esse método protege o fluxo de primeiro acesso contra sobrescrita indevida.
    /// </summary>
    /// <param name="email">E-mail do usuário que receberá a senha.</param>
    /// <param name="passwordHash">Hash calculado da nova senha.</param>
    /// <returns><see langword="true"/> quando a senha foi gravada; caso contrário, <see langword="false"/>.</returns>
    Task<bool> SetPasswordIfEmptyAsync(string email, string passwordHash);

    /// <summary>
    /// Atualiza a senha de um usuário existente independentemente de ele já possuir senha cadastrada.
    /// Esse método é usado no fluxo de recuperação.
    /// </summary>
    /// <param name="email">E-mail do usuário que terá a senha alterada.</param>
    /// <param name="passwordHash">Hash calculado da nova senha.</param>
    /// <returns><see langword="true"/> quando o usuário foi encontrado; caso contrário, <see langword="false"/>.</returns>
    Task<bool> UpdatePasswordAsync(string email, string passwordHash);
}
