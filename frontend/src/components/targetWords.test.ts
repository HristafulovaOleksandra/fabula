import { describe, expect, it } from 'vitest'
import { findTargetWords } from './targetWords'

const found = (text: string, words: string[]) =>
  findTargetWords(text, words).map((match) => [text.slice(match.start, match.end), match.word])

describe('findTargetWords', () => {
  it('finds a word regardless of capital letters', () => {
    expect(found('Ticket, please. Your TICKET is here.', ['ticket'])).toEqual([
      ['Ticket', 'ticket'],
      ['TICKET', 'ticket'],
    ])
  })

  it('finds simple English endings', () => {
    expect(found('Two tickets. She boxes. He walked, then waited, still walking.', ['ticket', 'box', 'walk', 'wait'])).toEqual([
      ['tickets', 'ticket'],
      ['boxes', 'box'],
      ['walked', 'walk'],
      ['waited', 'wait'],
      ['walking', 'walk'],
    ])
  })

  it('does not match inside a longer word', () => {
    expect(found('The cathedral is near the cat.', ['cat'])).toEqual([['cat', 'cat']])
  })

  it('finds a phrase with any spaces between its parts', () => {
    expect(found('The security  guard and two security guards.', ['security guard'])).toEqual([
      ['security  guard', 'security guard'],
      ['security guards', 'security guard'],
    ])
  })

  it('prefers the longer target when targets overlap', () => {
    expect(found('Call the security guard.', ['guard', 'security guard'])).toEqual([['security guard', 'security guard']])
  })

  it('returns correct positions', () => {
    const [match] = findTargetWords('I lost my ticket.', ['ticket'])

    expect(match).toEqual({ start: 10, end: 16, word: 'ticket' })
  })

  it('ignores empty targets and treats special characters literally', () => {
    expect(findTargetWords('Anything here.', ['', '   '])).toEqual([])
    expect(() => findTargetWords('Is it C++ or (c)?', ['c++', '(c'])).not.toThrow()
    expect(found('My arm hurts.', ['a.m'])).toEqual([])
    expect(found('Meet at 9 a.m tomorrow.', ['a.m'])).toEqual([['a.m', 'a.m']])
  })
})
