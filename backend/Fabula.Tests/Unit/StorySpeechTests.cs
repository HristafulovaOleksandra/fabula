using Fabula.Api.Entities;
using Fabula.Api.Tts;

namespace Fabula.Tests.Unit;

public class StorySpeechTests
{
    private static Scene NewScene(Guid id, params (string Speaker, string Text)[] lines) => new()
    {
        Id = id,
        Title = "Scene",
        Lines = lines.Select((l, i) => new Line { Order = i, Speaker = l.Speaker, Text = l.Text }).ToList()
    };

    [Fact]
    public void Items_FollowPlayOrder_WithNarratorAndCharacterVoices()
    {
        var start = Guid.NewGuid();
        var second = Guid.NewGuid();
        var unreachable = Guid.NewGuid();
        var story = new Story
        {
            Title = "T",
            StartSceneId = start,
            NarratorVoice = "bm_george",
            Cast = [new StoryCharacter { Name = "Anna", Order = 0, Voice = "af_bella" }, new StoryCharacter { Name = "Tom", Order = 1 }]
        };
        var first = NewScene(start, ("", "It was   late."), ("Anna", "Hello!"));
        first.Choices = [new Choice { Text = "Go", Order = 0, NextSceneId = second }];
        var rule = new Line { Order = 1, Speaker = "", Text = "Rule text", Kind = LineKind.Rule };
        var next = NewScene(second, ("Tom", "Hi."), ("Stranger", "Who?"));
        next.Lines.Add(rule);
        story.Scenes = [NewScene(unreachable, ("", "Never.")), next, first];

        var items = StorySpeech.Items(story, StorySpeech.PlayOrder(story));

        Assert.Equal(
        [
            new SpeechItem("It was late.", "bm_george"),
            new SpeechItem("Hello!", "af_bella"),
            new SpeechItem("Hi.", Voices.Auto(1)),
            new SpeechItem("Who?", Voices.Words)
        ], items);
    }

    [Fact]
    public void NarratorVoice_DefaultsToEmma()
    {
        Assert.Equal(Voices.Narrator, StorySpeech.VoiceFor(new Story { Title = "T" }, "  "));
    }
}
