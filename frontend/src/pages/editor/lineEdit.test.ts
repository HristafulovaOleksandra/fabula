import { describe, expect, it } from 'vitest'
import { replaceWord } from './lineEdit'

describe('replaceWord', () => {
  it('replaces only the chosen word', () => {
    expect(replaceWord('My backpack is in my backpack.', 3, 11, 'bag')).toBe('My bag is in my backpack.')
  })

  it('keeps a capital letter at the start of a sentence', () => {
    expect(replaceWord('Afterwards, we went home.', 0, 10, 'later')).toBe('Later, we went home.')
  })

  it('works with phrases', () => {
    expect(replaceWord('You must dismount here.', 9, 17, 'get off')).toBe('You must get off here.')
  })
})
