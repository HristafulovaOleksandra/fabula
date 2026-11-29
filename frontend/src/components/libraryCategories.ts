export const NO_CATEGORY = 'Без теми'
export const OWN_BACKGROUNDS = 'Мої фони'

export function categoriesOf(items: { category: string | null }[]): string[] {
  const names = [...new Set(items.map((item) => item.category ?? NO_CATEGORY))]
  return names.sort((a, b) => (a === NO_CATEGORY ? 1 : b === NO_CATEGORY ? -1 : a.localeCompare(b, 'uk')))
}

export function backgroundTab(background: { isLibrary: boolean; category: string | null }) {
  return background.isLibrary ? (background.category ?? NO_CATEGORY) : OWN_BACKGROUNDS
}

export function backgroundTabs(backgrounds: { isLibrary: boolean; category: string | null }[]) {
  const library = categoriesOf(backgrounds.filter((b) => b.isLibrary))
  return backgrounds.some((b) => !b.isLibrary) ? [...library, OWN_BACKGROUNDS] : library
}

export function previewState<T extends { key: string; imagePath: string | null }>(states: T[]): T | undefined {
  return states.find((s) => s.key === 'neutral' && s.imagePath) ?? states.find((s) => s.imagePath)
}
