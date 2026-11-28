import { describe, expect, it } from 'vitest'
import type { Line, Scene, StoryDetail, Tag } from '../../api/types'
import { grammarUsage, storyGrammarCodes } from './grammar'

function line(grammarTags: string[], levelChecked = true): Line {
  return { id: null, speaker: 'Anna', text: 'Text', level: 'A2', levelScore: 1, levelChecked, grammarTags }
}

function scene(id: string, lines: Line[]): Scene {
  return { id, title: id, lines } as unknown as Scene
}

const grammarTag = (id: number, code: string): Tag => ({ id, name: code, kind: 'Grammar', status: 'Approved', code })

function story(scenes: Scene[], tags: Tag[]): StoryDetail {
  return { scenes, tags } as unknown as StoryDetail
}

const rates = { present_simple: 0.65, past_simple: 0.14, modal_verbs: 0.23, questions: 0.32 }

describe('grammar of a story', () => {
  it('takes only grammar tags of the story', () => {
    const tags: Tag[] = [{ id: 1, name: 'Adventure', kind: 'Genre', status: 'Approved' }, grammarTag(20, 'past_simple')]
    expect(storyGrammarCodes({ tags })).toEqual(['past_simple'])
  })

  it('counts checked lines with the chosen grammar', () => {
    const result = grammarUsage(
      story([scene('A', [line(['past_simple']), line(['present_simple']), line(['past_simple'], false)])], [grammarTag(20, 'past_simple')]),
      rates,
    )
    expect(result.checked).toBe(2)
    expect(result.used).toHaveLength(1)
    expect(result.used[0].places).toHaveLength(1)
  })

  it('suggests grammar that is much more frequent than in ordinary dialogues', () => {
    const lines = [
      line(['modal_verbs', 'present_simple']),
      line(['modal_verbs']),
      line(['modal_verbs', 'questions']),
      line(['present_simple']),
      line(['modal_verbs']),
      line(['present_simple']),
    ]
    const result = grammarUsage(story([scene('A', lines)], []), rates)
    expect(result.suggestions.map((s) => s.code)).toEqual(['modal_verbs'])
    expect(result.suggestions[0].places).toHaveLength(4)
  })

  it('never suggests grammar that is common everywhere or already chosen', () => {
    const lines = Array.from({ length: 6 }, () => line(['present_simple', 'past_simple']))
    const result = grammarUsage(story([scene('A', lines)], [grammarTag(20, 'past_simple')]), rates)
    expect(result.suggestions).toEqual([])
  })

  it('does not count rule cards as lines', () => {
    const rule = { ...line(['past_simple']), kind: 'Rule' as const }
    const result = grammarUsage(story([scene('A', [line(['past_simple']), rule])], [grammarTag(20, 'past_simple')]), rates)
    expect(result.checked).toBe(1)
  })

  it('needs at least three lines for a suggestion', () => {
    const result = grammarUsage(story([scene('A', [line(['modal_verbs']), line(['modal_verbs'])])], []), rates)
    expect(result.suggestions).toEqual([])
  })
})
