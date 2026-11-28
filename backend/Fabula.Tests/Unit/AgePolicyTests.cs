using Fabula.Api.Entities;
using Fabula.Api.Moderation;

namespace Fabula.Tests.Unit;

public class AgePolicyTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [Theory]
    [InlineData("2016-11-28", 10)]
    [InlineData("2016-11-29", 9)]
    [InlineData("2010-11-28", 16)]
    [InlineData("2010-11-29", 15)]
    public void YearsOld_CountsFullYearsOnly(string birthDate, int expected)
    {
        Assert.Equal(expected, AgePolicy.YearsOld(DateOnly.Parse(birthDate), Today));
    }

    [Fact]
    public void YearsOld_UnknownBirthDate_IsNull()
    {
        Assert.Null(AgePolicy.YearsOld(null, Today));
    }

    [Theory]
    [InlineData("2016-01-01", AgeRating.All)]
    [InlineData("2014-11-28", AgeRating.Teen)]
    [InlineData("2011-01-01", AgeRating.Teen)]
    [InlineData("2010-11-28", AgeRating.Mature)]
    [InlineData("1990-05-05", AgeRating.Mature)]
    public void Allowed_DependsOnAge(string birthDate, AgeRating expected)
    {
        Assert.Equal(expected, AgePolicy.Allowed(DateOnly.Parse(birthDate), Today));
    }

    [Fact]
    public void Allowed_WithoutBirthDate_OnlyForEveryone()
    {
        Assert.Equal(AgeRating.All, AgePolicy.Allowed(null, Today));
    }

    [Fact]
    public void Upto_ReturnsEveryRatingUpToMaximum()
    {
        Assert.Equal([AgeRating.All], AgePolicy.Upto(AgeRating.All));
        Assert.Equal([AgeRating.All, AgeRating.Teen], AgePolicy.Upto(AgeRating.Teen));
        Assert.Equal([AgeRating.All, AgeRating.Teen, AgeRating.Mature], AgePolicy.Upto(AgeRating.Mature));
    }

    [Theory]
    [InlineData(AgeRating.All, "6+")]
    [InlineData(AgeRating.Teen, "12+")]
    [InlineData(AgeRating.Mature, "16+")]
    public void Label_MatchesInterface(AgeRating rating, string expected)
    {
        Assert.Equal(expected, AgePolicy.Label(rating));
    }

    [Fact]
    public void BirthDateProblem_RejectsTooYoungAndTooOld()
    {
        var now = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.NotNull(AgePolicy.BirthDateProblem(now.AddYears(-3)));
        Assert.NotNull(AgePolicy.BirthDateProblem(now.AddYears(-101)));
        Assert.NotNull(AgePolicy.BirthDateProblem(now.AddDays(1)));
        Assert.Null(AgePolicy.BirthDateProblem(now.AddYears(-5)));
        Assert.Null(AgePolicy.BirthDateProblem(now.AddYears(-30)));
    }
}
