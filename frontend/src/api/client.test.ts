import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from './client'
import { errorText } from './studio'

const storage = new Map<string, string>()

function respond(status: number, body?: unknown) {
  const fetchMock = vi.fn(async () => new Response(body === undefined ? null : JSON.stringify(body), { status }))
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

async function failure(status: number, body?: unknown) {
  respond(status, body)
  return api<never>('/anything').catch((error: unknown) => error as ApiError)
}

beforeEach(() => {
  storage.clear()
  vi.stubGlobal('localStorage', {
    getItem: (key: string) => storage.get(key) ?? null,
    setItem: (key: string, value: string) => storage.set(key, value),
    removeItem: (key: string) => storage.delete(key),
  })
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('api', () => {
  it('sends JSON with the saved token and returns the answer', async () => {
    storage.set('fabula.token', 'abc')
    const fetchMock = respond(200, { ok: true })

    const result = await api('/stories', { method: 'POST', body: { title: 'X' } })

    expect(result).toEqual({ ok: true })
    expect(fetchMock).toHaveBeenCalledWith('/api/stories', {
      method: 'POST',
      headers: { Authorization: 'Bearer abc', 'Content-Type': 'application/json' },
      body: '{"title":"X"}',
    })
  })

  it('sends no token for a guest and accepts an empty answer', async () => {
    const fetchMock = respond(204)

    expect(await api('/profile', { method: 'DELETE' })).toBeNull()
    expect(fetchMock).toHaveBeenCalledWith('/api/profile', { method: 'DELETE', headers: {}, body: undefined })
  })

  it('shows the first validation error', async () => {
    const error = await failure(400, { title: 'One or more validation errors occurred.', errors: { Title: ['Назва надто довга.'] } })

    expect(error).toBeInstanceOf(ApiError)
    expect([error.status, error.message]).toEqual([400, 'Назва надто довга.'])
  })

  it('prefers the server explanation', async () => {
    expect((await failure(409, { title: 'Недостатньо кристалів.' })).message).toBe('Недостатньо кристалів.')
    expect((await failure(403, { title: 'X', detail: 'Історія доступна з 12 років.' })).message).toBe('Історія доступна з 12 років.')
  })

  it.each([
    [401, 'Потрібно увійти в акаунт.'],
    [403, 'Недостатньо прав для цієї дії.'],
    [404, 'Не знайдено.'],
    [429, 'Забагато спроб. Зачекай хвилину і спробуй знову.'],
    [500, 'Щось пішло не так. Спробуй ще раз.'],
  ])('explains status %i without details', async (status, message) => {
    expect((await failure(status)).message).toBe(message)
  })

  it('explains a missing server', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Promise.reject(new TypeError('Failed to fetch'))))

    const error = await api<never>('/anything').catch((e: unknown) => e as ApiError)

    expect([error.status, error.message]).toEqual([0, 'Сервер недоступний. Перевір, що бекенд запущено.'])
  })

  it('turns any error into text for the page', () => {
    expect(errorText(new ApiError(409, 'Недостатньо кристалів.'))).toBe('Недостатньо кристалів.')
    expect(errorText(new Error('boom'))).toBe('Щось пішло не так. Спробуй ще раз.')
  })
})
