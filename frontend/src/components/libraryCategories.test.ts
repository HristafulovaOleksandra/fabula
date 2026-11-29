import { describe, expect, it } from 'vitest'
import { backgroundTab, backgroundTabs, categoriesOf, NO_CATEGORY, OWN_BACKGROUNDS, previewState } from './libraryCategories'

describe('image library categories', () => {
  it('sorts categories and puts the no-theme group last', () => {
    expect(categoriesOf([{ category: 'Фентезі' }, { category: null }, { category: 'Навчання' }, { category: 'Фентезі' }])).toEqual([
      'Навчання',
      'Фентезі',
      NO_CATEGORY,
    ])
  })

  it('adds own backgrounds as the last tab only when the author has some', () => {
    const library = { isLibrary: true, category: 'Подорожі' }
    const own = { isLibrary: false, category: null }
    expect(backgroundTabs([library])).toEqual(['Подорожі'])
    expect(backgroundTabs([own, library])).toEqual(['Подорожі', OWN_BACKGROUNDS])
    expect(backgroundTab(own)).toBe(OWN_BACKGROUNDS)
    expect(backgroundTab({ isLibrary: true, category: null })).toBe(NO_CATEGORY)
  })

  it('previews the neutral state or the first state with a picture', () => {
    expect(previewState([{ key: 'happy', imagePath: '/h.webp' }, { key: 'neutral', imagePath: '/n.webp' }])?.imagePath).toBe('/n.webp')
    expect(previewState([{ key: 'neutral', imagePath: null }, { key: 'sad', imagePath: '/s.webp' }])?.imagePath).toBe('/s.webp')
  })
})
