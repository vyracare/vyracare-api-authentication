using Vyracare.Auth.Infrastructure.Security;

namespace Vyracare.Auth.Tests.Infrastructure.Security;

public sealed class AdaptivePasswordHasherTests
{
    [Fact]
    public void AcceptsLegacyAndUsesSaltedAdaptiveHashes()
    {
        var hasher = new AdaptivePasswordHasher();
        var legacy = new Sha256PasswordHasher().Hash("old-password");
        Assert.True(hasher.Verify("old-password", legacy));
        Assert.False(hasher.Verify("wrong", legacy));
        var first = hasher.Hash("new-password");
        var second = hasher.Hash("new-password");
        Assert.NotEqual(first, second);
        Assert.True(hasher.Verify("new-password", first));
        Assert.False(hasher.Verify("old-password", first));
        Assert.False(hasher.Verify("anything", "not-base64"));
    }
}
