using Fabula.Api.Data;
using Fabula.Api.Dictionary;

namespace Fabula.Tests.Unit;

public class WordDictionaryTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"dictionary-{Guid.NewGuid():N}.tsv");
    private readonly WordDictionary dictionary;

    public WordDictionaryTests()
    {
        File.WriteAllLines(path,
        [
            "ticket\tквиток",
            "platform\tплатформа",
            "platforms\tплатформа",
            "city\tмісто",
            "wait\tчекати",
            "new\tновий",
            "news\tновини",
            "box\tкоробка|ящик",
        ]);
        dictionary = new WordDictionary(path);
    }

    public void Dispose() => File.Delete(path);

    [Theory]
    [InlineData("tickets", "ticket")]
    [InlineData("Ticket", "ticket")]
    [InlineData("cities", "city")]
    [InlineData("waited", "wait")]
    [InlineData("waiting", "wait")]
    [InlineData("boxes", "box")]
    public void Lookup_StripsSimpleEndings(string word, string lemma)
    {
        var (foundLemma, translations) = dictionary.Lookup(word);
        Assert.Equal(lemma, foundLemma);
        Assert.NotEmpty(translations);
    }

    [Fact]
    public void Lookup_PrefersBaseFormWithSameTranslation()
    {
        Assert.Equal("platform", dictionary.Lookup("platforms").Lemma);
    }

    [Fact]
    public void Lookup_KeepsWordWhenBaseFormMeansSomethingElse()
    {
        var (lemma, translations) = dictionary.Lookup("news");
        Assert.Equal("news", lemma);
        Assert.Equal(["новини"], translations);
    }

    [Fact]
    public void Lookup_UnknownWord_ReturnsNoTranslations()
    {
        var (lemma, translations) = dictionary.Lookup("critique");
        Assert.Equal("critique", lemma);
        Assert.Empty(translations);
    }

    [Fact]
    public void Lookup_ReturnsSeveralTranslations()
    {
        Assert.Equal(["коробка", "ящик"], dictionary.Translate("box"));
    }

    [Fact]
    public void RealDictionary_IsLoaded()
    {
        var real = new WordDictionary(Path.Combine(AppContext.BaseDirectory, "Resources", "en-uk.tsv"));
        Assert.Equal("квиток", real.Translate("tickets")[0]);
        Assert.NotNull(real.RandomEntry(new Random(1)));
    }
}

public class LikePatternTests
{
    [Theory]
    [InlineData("train", "%train%")]
    [InlineData("100%", @"%100\%%")]
    [InlineData("my_story", @"%my\_story%")]
    [InlineData(@"back\slash", @"%back\\slash%")]
    public void Contains_EscapesSpecialCharacters(string text, string expected)
    {
        Assert.Equal(expected, LikePattern.Contains(text));
    }
}
