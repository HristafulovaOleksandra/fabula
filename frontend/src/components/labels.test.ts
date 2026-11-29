import { describe, expect, it } from 'vitest'
import type { StoryCharacter } from '../api/types'
import { daysLabel, pluralUk } from '../api/wallet'
import { availableStates, isBuiltInState, stateImage, stateLabel } from '../pages/editor/characterStates'
import { AGE_LABELS } from './ageRating'
import { formatDue } from './assignmentFormat'
import { framedImageStyle, sceneBackgroundFraming } from './coverFraming'
import { placementStyle } from './stageLayout'
import { isPrivatePublished, storyStatusLabel } from './storyStatus'

describe('storyStatusLabel', () => {
  it('names every status in Ukrainian', () => {
    expect(storyStatusLabel({ status: 'Draft', visibility: 'Public' })).toBe('Чернетка')
    expect(storyStatusLabel({ status: 'PendingModeration', visibility: 'Public' })).toBe('На перевірці')
    expect(storyStatusLabel({ status: 'Published', visibility: 'Public' })).toBe('Опубліковано')
    expect(storyStatusLabel({ status: 'Blocked', visibility: 'Public' })).toBe('Заблоковано')
  })

  it('shows a published private story as private', () => {
    expect(storyStatusLabel({ status: 'Published', visibility: 'Private' })).toBe('Приватно')
    expect(storyStatusLabel({ status: 'Draft', visibility: 'Private' })).toBe('Чернетка')
    expect(isPrivatePublished({ status: 'Blocked', visibility: 'Private' })).toBe(false)
  })
})

describe('daysLabel', () => {
  it.each([
    [1, '1 день'],
    [2, '2 дні'],
    [4, '4 дні'],
    [5, '5 днів'],
    [11, '11 днів'],
    [14, '14 днів'],
    [21, '21 день'],
    [22, '22 дні'],
    [100, '100 днів'],
    [111, '111 днів'],
    [0, '0 днів'],
  ])('%i → %s', (days, label) => {
    expect(daysLabel(days)).toBe(label)
  })
})

describe('pluralUk', () => {
  it('chooses the Ukrainian form for crystals', () => {
    expect([1, 3, 5, 12, 21, 67, 102].map((n) => `${n} ${pluralUk(n, 'кристал', 'кристали', 'кристалів')}`)).toEqual([
      '1 кристал',
      '3 кристали',
      '5 кристалів',
      '12 кристалів',
      '21 кристал',
      '67 кристалів',
      '102 кристали',
    ])
  })
})

describe('age and due date labels', () => {
  it('maps age ratings to labels', () => {
    expect(AGE_LABELS).toEqual({ All: '6+', Teen: '12+', Mature: '16+' })
  })

  it('formats the due date of homework', () => {
    expect(formatDue(null)).toBe('без терміну')
    expect(formatDue('2026-12-05')).toBe('до 5 грудня')
  })
})

describe('framing and stage placement', () => {
  it('uses the same focus for position and zoom origin', () => {
    expect(framedImageStyle({ focusX: 20, focusY: 70, zoom: 1.5 })).toEqual({
      objectPosition: '20% 70%',
      transformOrigin: '20% 70%',
      transform: 'scale(1.5)',
    })
  })

  it('reads the framing of a scene background', () => {
    expect(sceneBackgroundFraming({ backgroundFocusX: 10, backgroundFocusY: 90, backgroundZoom: 2 })).toEqual({
      focusX: 10,
      focusY: 90,
      zoom: 2,
    })
  })

  it('places a character by percent of the stage', () => {
    expect(placementStyle({ x: -10, y: 30, scale: 2 })).toEqual({ left: '-10%', bottom: '30%', height: '150%', '--scale': 2 })
  })
})

describe('character states', () => {
  const character: StoryCharacter = {
    id: '1',
    name: 'Anna',
    voice: 'af_heart',
    states: [
      { id: 'a', key: 'neutral', imagePath: '/uploads/neutral.webp' },
      { id: 'b', key: 'happy', imagePath: '/uploads/happy.webp' },
      { id: 'c', key: 'angry', imagePath: '/uploads/angry.webp' },
    ],
  }

  it('knows the four built-in states', () => {
    expect(isBuiltInState('sad')).toBe(true)
    expect(isBuiltInState('angry')).toBe(false)
    expect(stateLabel('surprised')).toBe('Здивована')
    expect(stateLabel('angry')).toBe('angry')
  })

  it('lists built-in states first, then custom ones', () => {
    expect(availableStates(character)).toEqual(['neutral', 'happy', 'sad', 'surprised', 'angry'])
  })

  it('falls back to the neutral picture', () => {
    expect(stateImage(character, 'happy')).toBe('/uploads/happy.webp')
    expect(stateImage(character, 'sad')).toBe('/uploads/neutral.webp')
    expect(stateImage({ ...character, states: [] }, 'sad')).toBeNull()
  })
})
