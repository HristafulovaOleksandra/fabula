import { useEffect, useState } from 'react'
import { isRule, studio } from '../../api/studio'
import type { GrammarInfo, Line, Scene, StoryDetail, Tag } from '../../api/types'

export const MAX_GRAMMAR_TAGS = 3
export const UNCERTAIN_TITLE = 'Для цієї конструкції модель частіше помиляється, варто перевірити'
export const NO_EXAMPLE_TITLE = 'Модель бачить конструкцію, але не може показати слова, варто перевірити'
export const MIN_GRAMMAR_LINES = 3
const SUGGEST_MIN_LINES = 3
const SUGGEST_MIN_EXTRA = 0.1
const SUGGEST_FDR = 0.05
const MIN_BASE_RATE = 1e-9

export interface GrammarCatalog {
  tags: Tag[]
  baseRates: Record<string, number>
}

let catalog: Promise<GrammarCatalog> | null = null

function loadCatalog() {
  catalog ??= Promise.all([studio.tags(), studio.grammarInfo().catch(() => null)])
    .then(([tags, info]: [Tag[], GrammarInfo | null]) => ({
      tags: tags.filter((tag) => tag.kind === 'Grammar' && tag.code),
      baseRates: info?.baseRates ?? {},
    }))
    .catch((error) => {
      catalog = null
      throw error
    })
  return catalog
}

export function useGrammarCatalog() {
  const [value, setValue] = useState<GrammarCatalog | null>(null)
  useEffect(() => {
    let active = true
    loadCatalog()
      .then((result) => active && setValue(result))
      .catch(() => active && setValue({ tags: [], baseRates: {} }))
    return () => {
      active = false
    }
  }, [])
  return value
}

export const grammarName = (catalog: GrammarCatalog | null, code: string) => catalog?.tags.find((tag) => tag.code === code)?.name ?? code

export const storyGrammarCodes = (story: Pick<StoryDetail, 'tags'>) =>
  story.tags.filter((tag) => tag.kind === 'Grammar' && tag.code).map((tag) => tag.code as string)

export interface GrammarPlace {
  scene: Scene
  line: Line
}

export interface GrammarUsage {
  code: string
  places: GrammarPlace[]
}

export interface GrammarSuggestion extends GrammarUsage {
  share: number
  baseRate: number
  pValue: number
  strong: boolean
}

export function binomialTail(k: number, n: number, p: number): number {
  if (k <= 0) return 1
  if (k > n || p <= 0) return 0
  if (p >= 1) return 1
  const logRatio = Math.log(p) - Math.log1p(-p)
  let logPmf = n * Math.log1p(-p)
  let cdf = 0
  for (let i = 0; i < k; i++) {
    cdf += Math.exp(logPmf)
    logPmf += Math.log((n - i) / (i + 1)) + logRatio
  }
  return Math.min(1, Math.max(0, 1 - cdf))
}

export function benjaminiHochberg(pValues: number[], alpha: number): Set<number> {
  const order = pValues.map((p, index) => [p, index] as const).sort((a, b) => a[0] - b[0])
  let cut = -1
  order.forEach(([p], rank) => {
    if (p <= ((rank + 1) / order.length) * alpha) cut = rank
  })
  return new Set(order.slice(0, cut + 1).map(([, index]) => index))
}

const moreThanUsual = (count: number, share: number, baseRate: number) =>
  count >= SUGGEST_MIN_LINES && share >= Math.max(2 * baseRate, baseRate + SUGGEST_MIN_EXTRA)

export function grammarUsage(story: StoryDetail, baseRates: Record<string, number>) {
  const checked = story.scenes.flatMap((scene) => scene.lines.filter((line) => line.levelChecked && !isRule(line)).map((line) => ({ scene, line })))
  const chosen = storyGrammarCodes(story)
  const placesOf = (code: string) => checked.filter(({ line }) => line.grammarTags?.includes(code))
  const used: GrammarUsage[] = chosen.map((code) => ({ code, places: placesOf(code) }))
  if (checked.length === 0) return { checked: 0, used, suggestions: [] as GrammarSuggestion[] }
  const candidates = Object.entries(baseRates)
    .filter(([code]) => !chosen.includes(code))
    .map(([code, baseRate]) => {
      const places = placesOf(code)
      const pValue = binomialTail(places.length, checked.length, Math.max(baseRate, MIN_BASE_RATE))
      return { code, places, baseRate, share: places.length / checked.length, pValue }
    })
  const significant = benjaminiHochberg(
    candidates.map((item) => item.pValue),
    SUGGEST_FDR,
  )
  const suggestions: GrammarSuggestion[] = candidates
    .map((item, index) => ({ ...item, strong: significant.has(index) && item.places.length > 0 }))
    .filter((item) => item.strong || moreThanUsual(item.places.length, item.share, item.baseRate))
    .sort((a, b) => Number(b.strong) - Number(a.strong) || b.share - b.baseRate - (a.share - a.baseRate))
  return { checked: checked.length, used, suggestions }
}
