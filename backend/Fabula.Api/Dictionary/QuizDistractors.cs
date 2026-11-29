namespace Fabula.Api.Dictionary;

public record QuizPair(string English, string Ukrainian);

public class QuizDistractors(QuizWords quizWords, WordDictionary dictionary)
{
    private const int LevelRadius = 1;
    private const int SampleSize = 60;

    public IReadOnlyList<string> Options(QuizPair target, IReadOnlyList<QuizPair> userWords, bool toUkrainian, int count, Random random)
    {
        var (lemma, translations) = dictionary.Lookup(target.English);
        var forbidden = new HashSet<string>(translations, StringComparer.OrdinalIgnoreCase) { target.Ukrainian };
        var forbiddenEnglish = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { target.English, lemma };
        var kinds = quizWords.Find(lemma);
        var options = new List<string> { toUkrainian ? target.Ukrainian : target.English };

        void Offer(IEnumerable<QuizPair> candidates)
        {
            foreach (var candidate in candidates)
            {
                if (options.Count >= count)
                {
                    return;
                }

                var value = toUkrainian ? candidate.Ukrainian : candidate.English;
                if (string.IsNullOrWhiteSpace(value)
                    || forbidden.Contains(candidate.Ukrainian)
                    || forbiddenEnglish.Contains(candidate.English)
                    || forbiddenEnglish.Contains(dictionary.Lookup(candidate.English).Lemma)
                    || options.Contains(value, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                options.Add(value);
            }
        }

        var shuffledUser = userWords.OrderBy(_ => random.Next()).ToList();
        if (kinds.Count > 0)
        {
            var positions = kinds.Select(k => k.Pos).ToHashSet();
            Offer(shuffledUser.Where(w => quizWords.Find(dictionary.Lookup(w.English).Lemma).Any(k => positions.Contains(k.Pos))));
            Offer(kinds
                .SelectMany(kind => quizWords.Similar(kind, LevelRadius))
                .DistinctBy(candidate => candidate.Word)
                .OrderBy(_ => random.Next())
                .Take(SampleSize)
                .Select(candidate => new QuizPair(candidate.Word, dictionary.Translate(candidate.Word).FirstOrDefault() ?? "")));
        }

        Offer(shuffledUser);
        for (var attempt = 0; options.Count < count && attempt < 50; attempt++)
        {
            if (dictionary.RandomEntry(random) is { } entry)
            {
                Offer([new QuizPair(entry.Word, entry.Translation)]);
            }
        }

        return options;
    }
}
