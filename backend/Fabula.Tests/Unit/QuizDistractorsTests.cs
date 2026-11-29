using Fabula.Api.Dictionary;

namespace Fabula.Tests.Unit;

public class QuizDistractorsTests : IDisposable
{
    private readonly string dictionaryPath = Path.Combine(Path.GetTempPath(), $"dictionary-{Guid.NewGuid():N}.tsv");
    private readonly string quizPath = Path.Combine(Path.GetTempPath(), $"quiz-{Guid.NewGuid():N}.tsv");
    private readonly QuizDistractors distractors;

    public QuizDistractorsTests()
    {
        File.WriteAllLines(dictionaryPath,
        [
            "ticket\tквиток",
            "train\tпоїзд",
            "bag\tсумка",
            "coat\tпальто",
            "pass\tквиток|перепустка",
            "quickly\tшвидко",
            "beautiful\tгарний",
            "run\tбігти",
            "philosophy\tфілософія",
            "london\tлондон",
        ]);
        File.WriteAllLines(quizPath,
        [
            "ticket\tnoun\tA1",
            "train\tnoun\tA1",
            "bag\tnoun\tA1",
            "coat\tnoun\tA2",
            "pass\tnoun\tA2",
            "philosophy\tnoun\tB2",
            "quickly\tadverb\tA1",
            "beautiful\tadjective\tA1",
            "run\tverb\tA1",
        ]);
        distractors = new QuizDistractors(new QuizWords(quizPath), new WordDictionary(dictionaryPath));
    }

    public void Dispose()
    {
        File.Delete(dictionaryPath);
        File.Delete(quizPath);
    }

    [Fact]
    public void Distractors_HaveTheSamePartOfSpeechAndCloseLevel()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var options = distractors.Options(new QuizPair("tickets", "квиток"), [], toUkrainian: false, 4, new Random(seed));

            Assert.Equal("tickets", options[0]);
            Assert.Equal(4, options.Count);
            Assert.Subset(new HashSet<string> { "tickets", "train", "bag", "coat" }, options.ToHashSet());
        }
    }

    [Fact]
    public void Distractors_PreferTheStudentsWordsOfTheSamePartOfSpeech()
    {
        var mine = new List<QuizPair> { new("quickly", "швидко"), new("coat", "пальто"), new("beautiful", "гарний") };

        var options = distractors.Options(new QuizPair("ticket", "квиток"), mine, toUkrainian: true, 4, new Random(1));

        Assert.Equal("квиток", options[0]);
        Assert.Equal("пальто", options[1]);
        Assert.DoesNotContain("швидко", options);
        Assert.DoesNotContain("гарний", options);
    }

    [Fact]
    public void Distractors_NeverRepeatTheCorrectTranslation()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var options = distractors.Options(new QuizPair("ticket", "квиток"), [new("pass", "квиток")], toUkrainian: false, 4, new Random(seed));

            Assert.DoesNotContain("pass", options);
        }
    }
}
