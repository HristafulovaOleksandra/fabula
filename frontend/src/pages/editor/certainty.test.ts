import { describe, expect, it } from 'vitest'
import { aboveTarget, aboveTitle, type Calibration } from './certainty'
import { isAboveLevel } from './lineAnalysis'

const calibration: Calibration = {
  redFrom: 0.8,
  scales: {
    dialogue: {
      edges: [0.911, 1.2478, 1.9034, 2.5],
      bins: [
        { maxMargin: 0.1, certainty: 0.55 },
        { maxMargin: 0.3, certainty: 0.77 },
        { maxMargin: 0.8, certainty: 0.9 },
        { maxMargin: null, certainty: 0.99 },
      ],
    },
    narration: {
      edges: [0.5, 1.5, 2.5, 3.5],
      bins: [
        { maxMargin: 0.45, certainty: 0.7 },
        { maxMargin: null, certainty: 0.95 },
      ],
    },
  },
}

describe('isAboveLevel', () => {
  it('compares CEFR levels in order', () => {
    expect(isAboveLevel('B1', 'A2')).toBe(true)
    expect(isAboveLevel('A2', 'A2')).toBe(false)
    expect(isAboveLevel('A1', 'C')).toBe(false)
    expect(isAboveLevel('C', 'B2')).toBe(true)
    expect(isAboveLevel(null, 'A1')).toBe(false)
  })
})

describe('aboveTarget', () => {
  it('is empty when the line fits the story level', () => {
    expect(aboveTarget(calibration, 'A2', 1.1, false, 'A2')).toBeNull()
    expect(aboveTarget(calibration, null, null, false, 'A2')).toBeNull()
  })

  it('is orange when the score is just over the border', () => {
    expect(aboveTarget(calibration, 'B1', 1.3, false, 'A2')).toEqual({ kind: 'maybe', certainty: 0.55 })
    expect(aboveTarget(calibration, 'B1', 1.5, false, 'A2')).toEqual({ kind: 'maybe', certainty: 0.77 })
  })

  it('is red when the score is far over the border', () => {
    expect(aboveTarget(calibration, 'B2', 1.9, false, 'A2')).toEqual({ kind: 'sure', certainty: 0.9 })
    expect(aboveTarget(calibration, 'C', 3.8, false, 'A2')).toEqual({ kind: 'sure', certainty: 0.99 })
  })

  it('uses the narration scale for lines without a speaker', () => {
    expect(aboveTarget(calibration, 'B1', 1.8, true, 'A2')).toEqual({ kind: 'maybe', certainty: 0.7 })
    expect(aboveTarget(calibration, 'B1', 2.0, true, 'A2')).toEqual({ kind: 'sure', certainty: 0.95 })
  })

  it('stays red without the calibration table', () => {
    expect(aboveTarget(null, 'B1', 1.3, false, 'A2')).toEqual({ kind: 'sure', certainty: null })
    expect(aboveTarget(calibration, 'B1', null, false, 'A2')).toEqual({ kind: 'sure', certainty: null })
  })
})

describe('aboveTitle', () => {
  it('explains the colour to the author', () => {
    expect(aboveTitle({ kind: 'sure', certainty: 0.9 }, 'A2')).toBe('складніше за рівень історії A2, впевненість моделі 90%')
    expect(aboveTitle({ kind: 'maybe', certainty: 0.554 }, 'B1')).toBe('можливо, складніше за рівень історії B1, впевненість моделі 55%')
    expect(aboveTitle({ kind: 'sure', certainty: null }, 'A2')).toBe('складніше за рівень історії A2')
  })
})
