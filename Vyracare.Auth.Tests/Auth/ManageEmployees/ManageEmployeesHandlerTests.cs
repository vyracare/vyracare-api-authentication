using Vyracare.Auth.Common.Results;
using Vyracare.Auth.Features.Auth.ManageEmployees;
using Vyracare.Auth.Features.Auth.Shared.Domain;
using Vyracare.Auth.Features.Auth.Shared.Ports;

namespace Vyracare.Auth.Tests.Auth.ManageEmployees;

public sealed class ManageEmployeesHandlerTests
{
    [Fact]
    public async Task Deve_listar_ativos_e_inativos_sem_credenciais()
    {
        var repository = new Repository();
        foreach (var user in repository.Users) user.TenantAccess = new TenantAccess("tenant-a", "member", "Member", "Active", DateTime.UtcNow, DateTime.UtcNow);
        repository.Users.Add(new User { Id = "3", Email = "outro@example.invalid", TenantAccess = new TenantAccess("tenant-b", "member", "Member", "Active", DateTime.UtcNow, DateTime.UtcNow) });
        var result = await new ListManagedEmployeesHandler(repository).HandleAsync("tenant-a", null, 100);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value!.Count);
        Assert.Contains(result.Value, employee => !employee.Active);
    }

    [Fact]
    public async Task Deve_rejeitar_listagem_sem_empresa()
    {
        var result = await new ListManagedEmployeesHandler(new Repository()).HandleAsync("", null, 100);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Nao_deve_recuperar_funcionario_de_outra_empresa()
    {
        var repository = new Repository();
        repository.Users[0].TenantAccess = new TenantAccess("tenant-a", "member", "Member", "Active", DateTime.UtcNow, DateTime.UtcNow);
        var result = await new GetManagedEmployeeHandler(repository).HandleAsync("1", "tenant-b");
        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task Deve_editar_dados_sem_alterar_senha()
    {
        var repository = new Repository();
        var result = await new UpdateEmployeeHandler(repository, new Tenancy()).HandleAsync("1", new UpdateEmployeeRequest(
            "Nome atualizado", "novo@vyracare.com", "11999999999", "Clinico", "Saude", "Gestor", true), "admin-2", "tenant-a");

        Assert.True(result.IsSuccess);
        Assert.Equal("Nome atualizado", repository.Users[0].FullName);
        Assert.Equal("hash-original", repository.Users[0].PasswordHash);
    }

    [Fact]
    public async Task Deve_sincronizar_perfil_e_impedir_edicao_de_outra_empresa()
    {
        var repository = new Repository();
        var tenancy = new Tenancy();
        var handler = new UpdateEmployeeHandler(repository, tenancy);
        var request = new UpdateEmployeeRequest("Nome", "admin@vyracare.com", null, null, null, "Administrador", true);
        var forbidden = await handler.HandleAsync("1", request, "outro", "tenant-b");
        Assert.Equal(UseCaseErrorType.NotFound, forbidden.ErrorType);
        Assert.Empty(tenancy.Changes);
        var result = await handler.HandleAsync("1", request, "outro", "tenant-a");
        Assert.True(result.IsSuccess);
        Assert.Equal(("Member", "Administrator"), Assert.Single(tenancy.Changes));
        Assert.Equal("Administrator", repository.Users[0].TenantAccess!.Role);
    }

    [Fact]
    public async Task Deve_compensar_perfil_quando_persistencia_falha()
    {
        var repository = new Repository { FailUpdate = true };
        var tenancy = new Tenancy();
        var result = await new UpdateEmployeeHandler(repository, tenancy).HandleAsync("1",
            new UpdateEmployeeRequest("Nome", "admin@vyracare.com", null, null, null, "Administrador", true), "outro", "tenant-a");
        Assert.False(result.IsSuccess);
        Assert.Equal(new[] { ("Member", "Administrator"), ("Administrator", "Member") }, tenancy.Changes);
    }

    [Fact]
    public async Task Deve_impedir_autoinativacao()
    {
        var repository = new Repository();
        var result = await new ChangeEmployeeStatusHandler(repository)
            .HandleAsync("1", new ChangeEmployeeStatusRequest(false), "1", "tenant-a");

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorType.Validation, result.ErrorType);
        Assert.True(repository.Users[0].Active);
    }

    [Fact]
    public async Task Deve_alterar_status_apenas_na_empresa_atual()
    {
        var repository = new Repository();
        var handler = new ChangeEmployeeStatusHandler(repository);

        var denied = await handler.HandleAsync("1", new ChangeEmployeeStatusRequest(false), "admin", "tenant-b");
        Assert.Equal(UseCaseErrorType.NotFound, denied.ErrorType);
        Assert.True(repository.Users[0].Active);

        var updated = await handler.HandleAsync("1", new ChangeEmployeeStatusRequest(false), "admin", "tenant-a");
        Assert.True(updated.IsSuccess);
        Assert.False(updated.Value!.Active);
        Assert.Equal("hash-original", repository.Users[0].PasswordHash);
    }

    [Fact]
    public async Task Deve_impedir_inativacao_do_proprietario()
    {
        var repository = new Repository();
        var owner = repository.Users[0];
        owner.TenantAccess = owner.TenantAccess! with { Role = "Owner" };

        var result = await new ChangeEmployeeStatusHandler(repository)
            .HandleAsync("1", new ChangeEmployeeStatusRequest(false), "admin", "tenant-a");

        Assert.Equal(UseCaseErrorType.Validation, result.ErrorType);
        Assert.True(owner.Active);
    }

    [Fact]
    public async Task Deve_recusar_inativacao_quando_o_vinculo_muda_antes_da_gravacao()
    {
        var repository = new Repository { FailUpdate = true };
        var result = await new ChangeEmployeeStatusHandler(repository)
            .HandleAsync("1", new ChangeEmployeeStatusRequest(false), "admin", "tenant-a");

        Assert.Equal(UseCaseErrorType.NotFound, result.ErrorType);
        Assert.True(repository.Users[0].Active);
    }

    [Fact]
    public async Task Deve_impedir_autoinativacao_tambem_na_edicao_completa()
    {
        var repository = new Repository();
        var result = await new UpdateEmployeeHandler(repository, new Tenancy()).HandleAsync("1", new UpdateEmployeeRequest(
            "Admin", "admin@vyracare.com", null, null, null, "Administrador", false), "1", "tenant-a");

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorType.Validation, result.ErrorType);
        Assert.True(repository.Users[0].Active);
    }

    [Fact]
    public async Task Deve_excluir_outro_funcionario()
    {
        var repository = new Repository();

        var result = await new DeleteEmployeeHandler(repository).HandleAsync("2", "1");

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(repository.Users, user => user.Id == "2");
    }

    [Fact]
    public async Task Deve_impedir_autoexclusao()
    {
        var repository = new Repository();

        var result = await new DeleteEmployeeHandler(repository).HandleAsync("1", "1");

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorType.Validation, result.ErrorType);
        Assert.Contains(repository.Users, user => user.Id == "1");
    }

    [Fact]
    public async Task Deve_retornar_nao_encontrado_ao_excluir_funcionario_inexistente()
    {
        var result = await new DeleteEmployeeHandler(new Repository()).HandleAsync("missing", "1");

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseErrorType.NotFound, result.ErrorType);
    }

    private sealed class Repository : IUserRepository
    {
        public bool FailUpdate { get; init; }
        public List<User> Users { get; } =
        [
            new() { Id = "1", FullName = "Admin", Email = "admin@vyracare.com", PasswordHash = "hash-original", Active = true, TenantAccess = new TenantAccess("tenant-a", "member", "Member", "Active", DateTime.UtcNow, DateTime.UtcNow) },
            new() { Id = "2", FullName = "Inativo", Email = "inativo@vyracare.com", Active = false }
        ];

        public Task<User?> GetByEmailAsync(string email) => Task.FromResult(Users.FirstOrDefault(user => user.Email == email));
        public Task<User?> GetByIdAsync(string id) => Task.FromResult(Users.FirstOrDefault(user => user.Id == id));
        public Task<User?> GetByIdInTenantAsync(string id, string tenantId) => Task.FromResult(Users.FirstOrDefault(user => user.Id == id && user.TenantAccess?.TenantId == tenantId));
        public Task<bool> UpdateEmployeeInTenantAsync(User user, string tenantId, string expectedRole) => Task.FromResult(!FailUpdate && user.TenantAccess?.TenantId == tenantId);
        public Task<IReadOnlyCollection<User>> SearchActiveAsync(string? search, int limit) => Task.FromResult<IReadOnlyCollection<User>>(Users.Where(user => user.Active).Take(limit).ToArray());
        public Task<IReadOnlyCollection<User>> SearchAllAsync(string? search, int limit) => Task.FromResult<IReadOnlyCollection<User>>(Users.Take(limit).ToArray());
        public Task<IReadOnlyCollection<User>> SearchAllInTenantAsync(string tenantId, string? search, int limit) => Task.FromResult<IReadOnlyCollection<User>>(Users.Where(user => user.TenantAccess?.TenantId == tenantId).Take(limit).ToArray());
        public Task<User> AddAsync(User user) => Task.FromResult(user);
        public Task<bool> UpdateAsync(User user) => Task.FromResult(true);
        public async Task<bool> SetActiveInTenantAsync(string id, string tenantId, string expectedRole, bool active)
        {
            var user = await GetByIdInTenantAsync(id, tenantId);
            if (FailUpdate || user is null || user.TenantAccess?.Role != expectedRole) return false;
            user.Active = active;
            return true;
        }

        public Task<bool> SetActiveAsync(string id, bool active)
        {
            var user = Users.FirstOrDefault(item => item.Id == id);
            if (user is null) return Task.FromResult(false);
            user.Active = active;
            return Task.FromResult(true);
        }
        public Task<bool> DeleteAsync(string id)
        {
            var user = Users.FirstOrDefault(item => item.Id == id);
            if (user is null) return Task.FromResult(false);
            Users.Remove(user);
            return Task.FromResult(true);
        }
        public Task<bool> SetPasswordIfEmptyAsync(string email, string passwordHash) => Task.FromResult(false);
        public Task<bool> UpdatePasswordAsync(string email, string passwordHash) => Task.FromResult(false);
    }

    private sealed class Tenancy : ITenancyProvisioner
    {
        public List<(string From, string To)> Changes { get; } = [];
        public Task<TenantAccess> ProvisionOwnerAsync(string userId, Vyracare.Auth.Features.Auth.Register.OrganizationRegistration organization, string idempotencyKey) => throw new NotSupportedException();
        public Task CompensateOwnerAsync(string tenantId, string userId) => Task.CompletedTask;
        public Task ChangeMemberRoleAsync(string tenantId, string userId, string expectedRole, string role) { Changes.Add((expectedRole, role)); return Task.CompletedTask; }
    }
}
