using Fabula.Api.Moderation;

namespace Fabula.Tests.Unit;

public class AuthorTrustTests
{
    private static readonly TrustSettings Settings = new(180, 3, 2, 2, 3, 0.5, 3, 0.25);

    [Theory]
    [InlineData(5, 0, 0, 0, TrustLevel.Trusted)]
    [InlineData(2, 0, 0, 0, TrustLevel.Normal)]
    [InlineData(5, 1, 0, 0, TrustLevel.Normal)]
    [InlineData(5, 2, 0, 0, TrustLevel.Warning)]
    [InlineData(5, 1, 1, 0, TrustLevel.Warning)]
    [InlineData(5, 0, 0, 1, TrustLevel.Warning)]
    [InlineData(5, 2, 2, 0, TrustLevel.Danger)]
    [InlineData(2, 3, 0, 0, TrustLevel.Danger)]
    [InlineData(10, 3, 0, 0, TrustLevel.Warning)]
    public void Classify_UsesFlagsRejectionsAndPublished(int published, int flags, int rejected, int blocked, TrustLevel expected) =>
        Assert.Equal(expected, AuthorTrust.Classify(published, flags, rejected, blocked, Settings));
}
