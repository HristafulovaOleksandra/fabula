namespace Fabula.Api.Dictionary;

public record QuizWord(string Word, string Pos, int Level);

public class QuizWords
{
    private static readonly string[] Levels = ["A1", "A2", "B1", "B2", "C"];
    private readonly Dictionary<string, List<QuizWord>> byWord = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<QuizWord>> byPos = new(StringComparer.Ordinal);

    public QuizWords(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        foreach (var line in File.ReadLines(path))
        {
            var parts = line.Split('\t');
            var level = parts.Length == 3 ? Array.IndexOf(Levels, parts[2]) : -1;
            if (level < 0)
            {
                continue;
            }

            var entry = new QuizWord(parts[0], parts[1], level);
            Add(byWord, entry.Word, entry);
            Add(byPos, entry.Pos, entry);
        }
    }

    public IReadOnlyList<QuizWord> Find(string lemma) =>
        byWord.TryGetValue(lemma.Trim().ToLowerInvariant(), out var found) ? found : [];

    public IEnumerable<QuizWord> Similar(QuizWord word, int levelRadius) =>
        byPos.TryGetValue(word.Pos, out var same)
            ? same.Where(candidate => candidate.Word != word.Word && Math.Abs(candidate.Level - word.Level) <= levelRadius)
            : [];

    private static void Add(Dictionary<string, List<QuizWord>> index, string key, QuizWord entry)
    {
        if (!index.TryGetValue(key, out var list))
        {
            index[key] = list = [];
        }

        list.Add(entry);
    }
}
