import { useEffect, useState } from 'react'
import { isRule, studio } from '../../api/studio'
import type { GrammarInfo, Line, Scene, StoryDetail, Tag } from '../../api/types'

export const MAX_GRAMMAR_TAGS = 3
export const MIN_GRAMMAR_LINES = 3
const SUGGEST_MIN_LINES = 3
const SUGGEST_MIN_EXTRA = 0.1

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
}

export function grammarUsage(story: StoryDetail, baseRates: Record<string, number>) {
  const checked = story.scenes.flatMap((scene) => scene.lines.filter((line) => line.levelChecked && !isRule(line)).map((line) => ({ scene, line })))
  const chosen = storyGrammarCodes(story)
  const placesOf = (code: string) => checked.filter(({ line }) => line.grammarTags?.includes(code))
  const used: GrammarUsage[] = chosen.map((code) => ({ code, places: placesOf(code) }))
  const suggestions: GrammarSuggestion[] =
    checked.length === 0
      ? []
      : Object.entries(baseRates)
          .filter(([code]) => !chosen.includes(code))
          .map(([code, baseRate]) => {
            const places = placesOf(code)
            return { code, places, baseRate, share: places.length / checked.length }
          })
          .filter((item) => item.places.length >= SUGGEST_MIN_LINES && item.share >= Math.max(2 * item.baseRate, item.baseRate + SUGGEST_MIN_EXTRA))
          .sort((a, b) => b.share - b.baseRate - (a.share - a.baseRate))
  return { checked: checked.length, used, suggestions }
}
