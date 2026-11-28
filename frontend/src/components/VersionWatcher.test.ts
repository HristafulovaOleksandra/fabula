import { describe, expect, it } from 'vitest'
import { isOutdated } from './VersionWatcher'

describe('site version', () => {
  it('is outdated only when the server reports another build', () => {
    expect(isOutdated('a', 'b')).toBe(true)
    expect(isOutdated('a', 'a')).toBe(false)
    expect(isOutdated('a', null)).toBe(false)
  })
})
