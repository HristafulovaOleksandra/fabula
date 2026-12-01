import { describe, expect, it } from 'vitest'
import type { Line, Scene, StoryDetail, Tag } from '../../api/types'
import { benjaminiHochberg, binomialTail, grammarUsage, storyGrammarCodes } from './grammar'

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
    expect(result.suggestions[0].strong).toBe(false)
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

  it('gives only a quiet hint for 3 passive lines out of 15', () => {
    const lines = [...Array.from({ length: 3 }, () => line(['passive'])), ...Array.from({ length: 12 }, () => line(['present_simple']))]
    const result = grammarUsage(story([scene('A', lines)], []), { ...dialogueRates, passive: 0.045 })
    const passive = result.suggestions.find((s) => s.code === 'passive')
    expect(passive?.strong).toBe(false)
    expect(passive?.pValue).toBeCloseTo(0.0277, 3)
  })

  it('gives a strong hint when the grammar is far too frequent to be chance', () => {
    const lines = [...Array.from({ length: 8 }, () => line(['passive'])), ...Array.from({ length: 7 }, () => line(['present_simple']))]
    const result = grammarUsage(story([scene('A', lines)], []), { ...dialogueRates, passive: 0.045 })
    expect(result.suggestions[0]).toMatchObject({ code: 'passive', strong: true })
  })

  it('does not suggest a tag that is already chosen even if it is strong', () => {
    const lines = Array.from({ length: 10 }, () => line(['passive']))
    const result = grammarUsage(story([scene('A', lines)], [grammarTag(30, 'passive')]), { ...dialogueRates, passive: 0.045 })
    expect(result.suggestions.map((s) => s.code)).not.toContain('passive')
  })
})

const dialogueRates = {
  present_simple: 0.6,
  present_continuous: 0.061,
  past_simple: 0.128,
  past_continuous: 0.008,
  present_perfect: 0.07,
  past_perfect: 0.003,
  future_will: 0.099,
  going_to: 0.016,
  modal_verbs: 0.227,
  conditionals: 0.033,
  comparison: 0.048,
  relative_clauses: 0.052,
  imperative: 0.097,
  questions: 0.348,
  there_is: 0.033,
}

describe('binomial tail', () => {
  it('matches known values', () => {
    expect(binomialTail(3, 10, 0.1)).toBeCloseTo(0.0702, 4)
    expect(binomialTail(4, 7, 0.23)).toBeCloseTo(0.0536, 3)
  })

  it('handles the edges', () => {
    expect(binomialTail(0, 10, 0.2)).toBe(1)
    expect(binomialTail(11, 10, 0.2)).toBe(0)
    expect(binomialTail(1, 10, 0)).toBe(0)
    expect(binomialTail(5, 10, 1)).toBe(1)
  })

  it('stays stable for long stories', () => {
    expect(binomialTail(1, 2000, 0.6)).toBeCloseTo(1, 6)
    expect(binomialTail(300, 2000, 0.1)).toBeLessThan(1e-6)
  })
})

describe('Benjamini-Hochberg', () => {
  it('keeps p-values under the step-up line', () => {
    expect(benjaminiHochberg([0.01, 0.04, 0.03, 0.5], 0.05)).toEqual(new Set([0]))
    expect(benjaminiHochberg([0.01, 0.02, 0.03], 0.05)).toEqual(new Set([0, 1, 2]))
  })

  it('finds nothing when every p-value is large', () => {
    expect(benjaminiHochberg([0.2, 0.6, 0.9], 0.05).size).toBe(0)
  })
})
