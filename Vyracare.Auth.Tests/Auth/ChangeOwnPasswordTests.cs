using Vyracare.Auth.Features.Auth.Self;
using Vyracare.Auth.Features.Auth.Shared.Domain;
using Vyracare.Auth.Features.Auth.Shared.Ports;
using Vyracare.Auth.Infrastructure.Security;

namespace Vyracare.Auth.Tests.Auth;

public sealed class ChangeOwnPasswordTests
{
    [Fact]
    public async Task CorrectCurrentPasswordChangesOnlyOwnCredentialAndKeepsLegacyCompatibility()
    {
        var hasher = new AdaptivePasswordHasher();
        var old = new Sha256PasswordHasher().Hash("old-password");
        var repo = new Repository(old);
        var result = await new ChangePasswordHandler(repo, hasher).HandleAsync("user-a", "tenant-a", "member-a", new("old-password", "new-password"));
        Assert.True(result.IsSuccess);
        Assert.True(hasher.Verify("new-password", repo.User.PasswordHash!));
        Assert.False(hasher.Verify("old-password", repo.User.PasswordHash!));
    }

    [Fact]
    public async Task WrongPasswordNeverWritesCredential()
    {
        var hasher = new AdaptivePasswordHasher();
        var old = hasher.Hash("old-password");
        var repo = new Repository(old);
        var result = await new ChangePasswordHandler(repo, hasher).HandleAsync("user-a", "tenant-a", "member-a", new("wrong-password", "new-password"));
        Assert.False(result.IsSuccess);
        Assert.Equal(0, repo.Writes);
        Assert.Equal(old, repo.User.PasswordHash);
    }

    [Theory]
    [InlineData("user-b", "tenant-a", "member-a")]
    [InlineData("user-a", "tenant-b", "member-a")]
    [InlineData("user-a", "tenant-a", "member-b")]
    [InlineData("user-a", "", "member-a")]
    public async Task RejectsOtherIdentityOrMissingContext(string id, string tenant, string member)
    {
        var hasher = new AdaptivePasswordHasher();
        var repo = new Repository(hasher.Hash("old-password"));
        var result = await new ChangePasswordHandler(repo, hasher).HandleAsync(id, tenant, member, new("old-password", "new-password"));
        Assert.False(result.IsSuccess);
        Assert.Equal(0, repo.Writes);
    }

    [Fact]
    public async Task ConcurrentCredentialChangeDoesNotOverwriteNewerHash()
    {
        var hasher = new AdaptivePasswordHasher();
        var repo = new Repository(hasher.Hash("old-password")) { Race = true };
        var result = await new ChangePasswordHandler(repo, hasher).HandleAsync("user-a", "tenant-a", "member-a", new("old-password", "new-password"));
        Assert.False(result.IsSuccess);
        Assert.Equal("changed-concurrently", repo.User.PasswordHash);
    }

    private sealed class Repository(string hash) : IUserRepository
    {
        public User User { get; } = new() { Id = "user-a", Active = true, PasswordHash = hash, TenantAccess = new("tenant-a", "member-a", "Member", "Active", DateTime.UtcNow, DateTime.UtcNow) };
        public int Writes { get; private set; }
        public bool Race { get; init; }
        public Task<User?> GetByIdAsync(string id) => Task.FromResult(id == User.Id ? User : null);
        public Task<bool> ChangeOwnPasswordAsync(string id, string tenantId, string membershipId, string previousHash, string newHash)
        {
            Writes++;
            if (Race) User.PasswordHash = "changed-concurrently";
            if (id != User.Id || tenantId != User.TenantAccess!.TenantId || membershipId != User.TenantAccess.MembershipId || previousHash != User.PasswordHash) return Task.FromResult(false);
            User.PasswordHash = newHash;
            return Task.FromResult(true);
        }
        public Task<User?> GetByEmailAsync(string email) => Task.FromResult<User?>(null);
        public Task<IReadOnlyCollection<User>> SearchActiveAsync(string? search, int limit) => Task.FromResult<IReadOnlyCollection<User>>([]);
        public Task<IReadOnlyCollection<User>> SearchAllAsync(string? search, int limit) => Task.FromResult<IReadOnlyCollection<User>>([]);
        public Task<bool> UpdateAsync(User user) => Task.FromResult(false);
        public Task<bool> SetActiveAsync(string id, bool active) => Task.FromResult(false);
        public Task<bool> DeleteAsync(string id) => Task.FromResult(false);
        public Task<User> AddAsync(User user) => Task.FromResult(user);
        public Task<bool> SetPasswordIfEmptyAsync(string email, string passwordHash) => Task.FromResult(false);
        public Task<bool> UpdatePasswordAsync(string email, string passwordHash) => Task.FromResult(false);
    }
}
