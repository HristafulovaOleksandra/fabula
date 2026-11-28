import { describe, expect, it } from 'vitest'
import { formatWhen } from './NotificationBell'

describe('formatWhen', () => {
  const now = new Date('2026-11-29T12:00:00Z')

  it('shows recent times in minutes and hours', () => {
    expect(formatWhen('2026-11-29T11:59:40Z', now)).toBe('щойно')
    expect(formatWhen('2026-11-29T11:35:00Z', now)).toBe('25 хв тому')
    expect(formatWhen('2026-11-29T09:00:00Z', now)).toBe('3 год тому')
  })

  it('shows the date for older notifications', () => {
    expect(formatWhen('2026-11-20T09:00:00Z', now)).toBe(new Date('2026-11-20T09:00:00Z').toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' }))
  })
})
