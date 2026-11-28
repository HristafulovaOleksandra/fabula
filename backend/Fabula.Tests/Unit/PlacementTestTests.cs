using System.Text;
using Fabula.Api.Entities;
using Fabula.Api.Placement;

namespace Fabula.Tests.Unit;

public class PlacementTestTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"placement-{Guid.NewGuid():N}.csv");

    public void Dispose() => File.Delete(path);

    private PlacementTest LoadBank(params string[] rows)
    {
        File.WriteAllText(path, "﻿level;instruction;question;option1;option2;option3;option4;correct\n" + string.Join("\n", rows), Encoding.UTF8);
        return PlacementTest.Load(path);
    }

    private PlacementTest FullBank()
    {
        var rows = new List<string>();
        foreach (var level in new[] { "A1", "A2", "B1", "B2", "C" })
        {
            for (var i = 0; i < 4; i++)
            {
                rows.Add($"{level};Обери;Question {level} {i};right;wrong;wrong2;wrong3;1");
            }
        }

        return LoadBank(rows.ToArray());
    }

    private static Dictionary<int, int> Answers(IEnumerable<PlacementQuestion> questions, Func<PlacementQuestion, bool> answerRight) =>
        questions.ToDictionary(q => q.Id, q => answerRight(q) ? q.Correct : -1);

    [Fact]
    public void Load_SkipsBrokenRowsAndReportsThem()
    {
        var bank = LoadBank(
            "A1;Обери;Good question;yes;no;;;1",
            "Z9;Обери;Unknown level;yes;no;;;1",
            "A2;Обери;Only one option;yes;;;;1",
            "B1;Обери;Correct out of range;yes;no;;;5",
            "B2;Обери;\"Quoted; with semicolon\";yes;no;;;2");

        Assert.Equal(2, bank.Questions.Count);
        Assert.Equal(3, bank.Problems.Count);
        Assert.Equal("Quoted; with semicolon", bank.Questions[1].Text);
        Assert.Equal(1, bank.Questions[1].Correct);
    }

    [Fact]
    public void Load_MissingFile_GivesProblemInsteadOfCrash()
    {
        var bank = PlacementTest.Load(Path.Combine(Path.GetTempPath(), "no-such-file.csv"));
        Assert.Empty(bank.Questions);
        Assert.NotEmpty(bank.Problems);
    }

    [Fact]
    public void Draw_TakesEightQuestionsByQuota()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(42));

        Assert.Equal(8, drawn.Count);
        var perLevel = drawn.GroupBy(q => q.Level).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(1, perLevel[CefrLevel.A1]);
        Assert.Equal(2, perLevel[CefrLevel.A2]);
        Assert.Equal(2, perLevel[CefrLevel.B1]);
        Assert.Equal(2, perLevel[CefrLevel.B2]);
        Assert.Equal(1, perLevel[CefrLevel.C]);
        Assert.True(bank.MatchesQuota(drawn.Select(q => q.Id)));
    }

    [Fact]
    public void MatchesQuota_RejectsIncompleteOrUnknownSets()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(1));

        Assert.False(bank.MatchesQuota(drawn.Skip(1).Select(q => q.Id)));
        Assert.False(bank.MatchesQuota(drawn.Select(q => q.Id).Append(9999)));
    }

    [Fact]
    public void Evaluate_AllCorrect_GivesC()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(7));
        Assert.Equal(CefrLevel.C, bank.Evaluate(Answers(drawn, _ => true)).Level);
    }

    [Fact]
    public void Evaluate_NothingCorrect_GivesA1()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(7));
        Assert.Equal(CefrLevel.A1, bank.Evaluate(Answers(drawn, _ => false)).Level);
    }

    [Fact]
    public void Evaluate_HalfOfLevelIsEnough()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(3));
        var firstB1 = drawn.First(q => q.Level == CefrLevel.B1);
        var answers = Answers(drawn, q => q.Level <= CefrLevel.A2 || q.Id == firstB1.Id);

        Assert.Equal(CefrLevel.B1, bank.Evaluate(answers).Level);
    }

    [Fact]
    public void Evaluate_StopsAtFirstFailedLevel()
    {
        var bank = FullBank();
        var drawn = bank.Draw(new Random(5));
        var answers = Answers(drawn, q => q.Level != CefrLevel.A2);

        Assert.Equal(CefrLevel.A1, bank.Evaluate(answers).Level);
    }

    [Fact]
    public void RealBank_HasFourQuestionsPerLevelWithoutProblems()
    {
        var bank = PlacementTest.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "placement-test.csv"));

        Assert.Empty(bank.Problems);
        Assert.Equal(20, bank.Questions.Count);
        Assert.All(bank.Questions.GroupBy(q => q.Level), group => Assert.Equal(4, group.Count()));
        Assert.All(bank.Questions, q => Assert.False(string.IsNullOrWhiteSpace(q.Instruction)));
    }
}
