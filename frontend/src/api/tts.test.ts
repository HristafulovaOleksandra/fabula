import { describe, expect, it } from 'vitest'
import { lineVoice, NARRATOR_VOICE, speechQuery, voiceLabel, WORD_VOICE } from './tts'

describe('speech helpers', () => {
  const cast = [
    { name: 'Anna', voice: 'bf_isabella' },
    { name: 'Guard', voice: 'am_michael' },
  ]

  it('uses the narrator voice for lines without a speaker', () => {
    expect(lineVoice('', cast)).toBe(NARRATOR_VOICE)
    expect(lineVoice(null, cast)).toBe(NARRATOR_VOICE)
    expect(lineVoice('  ', cast)).toBe(NARRATOR_VOICE)
  })

  it('uses the narrator voice the author picked for the story', () => {
    expect(lineVoice('', cast, 'bm_george')).toBe('bm_george')
    expect(lineVoice('Guard', cast, 'bm_george')).toBe('am_michael')
  })

  it('uses the voice the author picked for the character', () => {
    expect(lineVoice('Guard', cast)).toBe('am_michael')
    expect(lineVoice('Stranger', cast)).toBe(WORD_VOICE)
  })

  it('builds the same address for the same text so the audio is reused', () => {
    expect(speechQuery('Hello,   world ', 'af_heart')).toBe(speechQuery('Hello, world', 'af_heart'))
    expect(speechQuery('ticket', 'af_heart', true)).toContain('slow=true')
    expect(speechQuery('ticket', 'af_heart')).not.toContain('slow')
  })

  it('describes a voice in Ukrainian', () => {
    expect(voiceLabel({ id: 'bm_george', name: 'George', female: false, british: true })).toBe('George · чоловічий, британський')
  })
})
