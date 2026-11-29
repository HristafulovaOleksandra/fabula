import { useEffect, useState } from 'react'
import { errorText, studio } from '../api/studio'
import type { LibraryCharacter } from '../api/types'
import { pluralUk } from '../api/wallet'
import { categoriesOf, previewState } from './libraryCategories'
import styles from './ImageLibrary.module.css'

export function CategoryTabs({
  tabs,
  active,
  counts,
  labels,
  onChange,
}: {
  tabs: string[]
  active: string | null
  counts?: Record<string, number>
  labels?: Record<string, string>
  onChange: (tab: string) => void
}) {
  if (tabs.length < 2) return null
  return (
    <div className={styles.tabs} role="tablist">
      {tabs.map((tab) => (
        <button
          type="button"
          role="tab"
          aria-selected={tab === active}
          key={tab}
          className={`${styles.tab} ${tab === active ? styles.tabOn : ''}`}
          onClick={() => onChange(tab)}
        >
          {labels?.[tab] ?? tab}
          {counts?.[tab] !== undefined && <span className={styles.count}> {counts[tab]}</span>}
        </button>
      ))}
    </div>
  )
}

export function countBy<T>(items: T[], key: (item: T) => string) {
  return items.reduce<Record<string, number>>((result, item) => {
    const name = key(item)
    result[name] = (result[name] ?? 0) + 1
    return result
  }, {})
}

export function LibraryCharacterDialog({ storyId, onClose, onAdded }: { storyId: string; onClose: () => void; onAdded: (name: string) => Promise<void> }) {
  const [characters, setCharacters] = useState<LibraryCharacter[] | null>(null)
  const [tab, setTab] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    studio
      .libraryCharacters()
      .then(setCharacters)
      .catch((caught) => setError(errorText(caught)))
  }, [])

  const tabs = characters ? categoriesOf(characters) : []
  const active = tab ?? tabs[0] ?? null
  const shown = (characters ?? []).filter((c) => c.category === active)

  const choose = async (character: LibraryCharacter) => {
    setBusy(true)
    setError(null)
    try {
      const created = await studio.characterFromLibrary(storyId, character.id)
      await onAdded(created.name)
    } catch (caught) {
      setError(errorText(caught))
      setBusy(false)
    }
  }

  return (
    <div className={styles.backdrop} onPointerDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`sticker ${styles.dialog}`} role="dialog" aria-modal="true" aria-label="Готові персонажі">
        <h3>Готові персонажі</h3>
        <div>
          <CategoryTabs tabs={tabs} active={active} counts={countBy(characters ?? [], (c) => c.category)} onChange={setTab} />
          {characters?.length === 0 && <p>У бібліотеці поки немає персонажів.</p>}
          {error && <p className="error-text">{error}</p>}
        </div>
        <div className={styles.characterGrid}>
          {shown.map((character) => (
            <button type="button" key={character.id} className={styles.characterTile} disabled={busy} onClick={() => choose(character)}>
              <img src={previewState(character.states)?.imagePath ?? ''} alt="" loading="lazy" />
              <b>{character.name}</b>
              <small>
                {character.states.length} {pluralUk(character.states.length, 'стан', 'стани', 'станів')}
              </small>
            </button>
          ))}
        </div>
        <div className={styles.actions}>
          <button type="button" className="btn btn-ghost" onClick={onClose}>
            Закрити
          </button>
        </div>
      </div>
    </div>
  )
}
