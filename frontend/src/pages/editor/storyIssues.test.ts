import { describe, expect, it } from 'vitest'
import type { Choice, Line, Scene, StoryDetail } from '../../api/types'
import { reachableScenes, storyIssues } from './storyIssues'

function line(text: string): Line {
  return { id: null, speaker: 'Anna', text, level: null, levelScore: null, levelChecked: false }
}

function choice(text: string, nextSceneId: string | null): Choice {
  return { id: null, text, nextSceneId, priceCrystals: 0 }
}

function scene(id: string, lines: string[], choices: Choice[]): Scene {
  return {
    id,
    title: id,
    order: 0,
    backgroundId: null,
    backgroundImagePath: null,
    characters: [],
    lines: lines.map(line),
    choices,
    backgroundFocusX: 50,
    backgroundFocusY: 50,
    backgroundZoom: 1,
  }
}

function story(scenes: Scene[], startSceneId: string | null, words: string[] = ['ticket']): StoryDetail {
  return { scenes, startSceneId, words: words.map((word) => ({ word, translation: '' })) } as unknown as StoryDetail
}

const goodStory = () =>
  story(
    [
      scene('Start', ['Where is my ticket?'], [choice('Ask', 'Office'), choice('Run', 'Office')]),
      scene('Office', ['Here it is.'], [choice('Thanks', 'End')]),
      scene('End', ['Goodbye.'], []),
    ],
    'Start',
  )

describe('reachableScenes', () => {
  it('walks every choice from the start scene', () => {
    expect([...reachableScenes(goodStory())].sort()).toEqual(['End', 'Office', 'Start'])
  })

  it('survives loops between scenes', () => {
    const loop = story([scene('A', ['Hi.'], [choice('Go', 'B')]), scene('B', ['Hi.'], [choice('Back', 'A')])], 'A')

    expect([...reachableScenes(loop)].sort()).toEqual(['A', 'B'])
  })

  it('is empty without a start scene', () => {
    expect(reachableScenes(story([scene('A', ['Hi.'], [])], null)).size).toBe(0)
  })
})

describe('storyIssues', () => {
  it('finds nothing to block in a good story', () => {
    const issues = storyIssues(goodStory())

    expect(issues.problems).toEqual([])
    expect(issues.endings).toEqual(['End'])
    expect(issues.notes).toEqual(['Кінцівки: «End».'])
  })

  it('blocks an empty story', () => {
    expect(storyIssues(story([], null)).problems).toEqual(['В історії ще немає сцен.'])
  })

  it('blocks a story without a start scene', () => {
    expect(storyIssues(story([scene('A', ['Hi.'], [])], null)).problems).toContain('Не обрано початкову сцену.')
  })

  it('finds unreachable and empty scenes', () => {
    const issues = storyIssues(
      story([scene('Start', ['Hi.'], [choice('Go', 'End')]), scene('End', ['Bye.'], []), scene('Lost', [], [])], 'Start'),
    )

    expect([...issues.unreachable]).toEqual(['Lost'])
    expect(issues.problems).toEqual([
      'Сцена «Lost» недосяжна: жоден вибір до неї не веде.',
      'Сцена «Lost» порожня: немає ні реплік, ні виборів.',
    ])
  })

  it('blocks a story that never ends', () => {
    const loop = story([scene('A', ['Hi.'], [choice('Go', 'B')]), scene('B', ['Hi.'], [choice('Back', 'A')])], 'A')

    expect(storyIssues(loop).problems).toEqual(['Історія не має кінця: з кожної сцени є вибір далі.'])
  })

  it('notes choices that end the story and missing target words', () => {
    const issues = storyIssues(story([scene('Start', ['Hello there.'], [choice('Leave', null)])], 'Start', ['Ticket', 'hello']))

    expect(issues.problems).toEqual(['Історія не має кінця: з кожної сцени є вибір далі.'])
    expect(issues.notes).toEqual([
      'Вибір «Leave» у сцені «Start» завершує історію.',
      'Слово «Ticket» не трапляється в жодній репліці.',
    ])
  })

  it('notes a story without target words', () => {
    expect(storyIssues(story(goodStory().scenes, 'Start', [])).notes).toContain(
      'Не додано цільових слів — у програвачі нічого не підсвічуватиметься.',
    )
  })
})
