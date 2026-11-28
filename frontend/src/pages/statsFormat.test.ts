import { describe, expect, it } from 'vitest'
import { formatDuration } from '../components/assignmentFormat'
import { percent, ratioText } from './statsFormat'

describe('stats format', () => {
  it('shows a dash when there is nothing to count', () => {
    expect(percent(0, 0)).toBeNull()
    expect(ratioText(0, 0)).toBe('—')
  })

  it('rounds the share to whole percent', () => {
    expect(percent(2, 3)).toBe(67)
    expect(ratioText(2, 3)).toBe('2 / 3 (67%)')
  })

  it('formats durations', () => {
    expect(formatDuration(45)).toBe('45 с')
    expect(formatDuration(120)).toBe('2 хв')
    expect(formatDuration(135)).toBe('2 хв 15 с')
  })
})
