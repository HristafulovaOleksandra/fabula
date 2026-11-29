import { useEffect, useState } from 'react'
import { api, ApiError, tokenStore } from './client'

export interface Voice {
  id: string
  name: string
  female: boolean
  british: boolean
}

export interface VoiceList {
  characters: Voice[]
  narrator: string
  words: string
}

export const NARRATOR_VOICE = 'bf_emma'
export const WORD_VOICE = 'af_heart'
export const AUTOPLAY_KEY = 'fabula.autoplay'
const MAX_CACHED = 60

export function voiceLabel(voice: Voice) {
  return `${voice.name} · ${voice.female ? 'жіночий' : 'чоловічий'}, ${voice.british ? 'британський' : 'американський'}`
}

export function speechQuery(text: string, voice: string, slow = false) {
  const params = new URLSearchParams({ text: text.replace(/\s+/g, ' ').trim(), voice })
  if (slow) params.set('slow', 'true')
  return `/api/tts?${params.toString()}`
}

const cache = new Map<string, Promise<string>>()
let current: HTMLAudioElement | null = null
let ticket = 0

function load(url: string) {
  const cached = cache.get(url)
  if (cached) return cached
  const token = tokenStore.get()
  const request = fetch(url, { headers: token ? { Authorization: `Bearer ${token}` } : {} }).then(async (response) => {
    if (!response.ok) {
      const data = await response.json().catch(() => null)
      throw new ApiError(response.status, data?.detail ?? 'Озвучка зараз недоступна.')
    }
    return URL.createObjectURL(await response.blob())
  })
  cache.set(url, request)
  request.catch(() => cache.delete(url))
  if (cache.size > MAX_CACHED) {
    const [oldest] = cache.keys()
    cache.get(oldest)?.then((objectUrl) => URL.revokeObjectURL(objectUrl)).catch(() => undefined)
    cache.delete(oldest)
  }
  return request
}

export function prefetchSpeech(text: string, voice: string) {
  if (text.trim()) load(speechQuery(text, voice)).catch(() => undefined)
}

export function stopSpeech() {
  ticket += 1
  current?.pause()
  current = null
}

export async function playSpeech(text: string, voice: string, slow = false): Promise<HTMLAudioElement | null> {
  stopSpeech()
  const mine = ticket
  const url = await load(speechQuery(text, voice, slow))
  if (mine !== ticket) return null
  const audio = new Audio(url)
  current = audio
  await audio.play()
  return audio
}

export function useVoices() {
  const [voices, setVoices] = useState<VoiceList | null>(null)
  useEffect(() => {
    api<VoiceList>('/tts/voices')
      .then(setVoices)
      .catch(() => setVoices(null))
  }, [])
  return voices
}

export function lineVoice(speaker: string | null, characters: { name: string; voice: string }[], narrator = NARRATOR_VOICE) {
  if (!speaker?.trim()) return narrator
  return characters.find((c) => c.name === speaker)?.voice ?? WORD_VOICE
}

export function readAutoplay() {
  try {
    return localStorage.getItem(AUTOPLAY_KEY) !== 'off'
  } catch {
    return true
  }
}

export function writeAutoplay(on: boolean) {
  try {
    localStorage.setItem(AUTOPLAY_KEY, on ? 'on' : 'off')
  } catch {
    return
  }
}
