import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import { errorText, upload } from '../api/studio'
import type { LibraryAdmin, LibraryBackgroundAdmin, LibraryCharacterAdmin } from '../api/types'
import { pluralUk } from '../api/wallet'
import { CategoryTabs, countBy } from '../components/ImageLibrary'
import { NO_CATEGORY } from '../components/libraryCategories'
import { stateLabel } from './editor/characterStates'
import styles from './AdminLibrary.module.css'

type Kind = 'backgrounds' | 'characters'

const KIND_TABS: Record<Kind, string> = { backgrounds: 'Фони', characters: 'Персонажі' }

const NEW_CATEGORY = '__new__'

function CategoryInput({ value, onChange, categories }: { value: string; onChange: (value: string) => void; categories: string[] }) {
  const known = value === '' || categories.includes(value)
  const [custom, setCustom] = useState(!known)

  useEffect(() => {
    if (!known) setCustom(true)
  }, [known])

  if (custom) {
    return (
      <span className={styles.customCategory}>
        <input autoFocus maxLength={40} placeholder="Нова категорія" value={value} onChange={(e) => onChange(e.target.value)} />
        <button
          type="button"
          aria-label="Повернутися до списку категорій"
          onClick={() => {
            setCustom(false)
            onChange('')
          }}
        >
          ✕
        </button>
      </span>
    )
  }

  return (
    <select
      value={value === '' ? NO_CATEGORY : value}
      onChange={(e) => {
        if (e.target.value === NEW_CATEGORY) {
          setCustom(true)
          onChange('')
        } else {
          onChange(e.target.value === NO_CATEGORY ? '' : e.target.value)
        }
      }}
    >
      {[...categories.filter((c) => c !== NO_CATEGORY), NO_CATEGORY].map((category) => (
        <option key={category} value={category}>
          {category}
        </option>
      ))}
      <option value={NEW_CATEGORY}>Нова категорія…</option>
    </select>
  )
}

function AddForm({ kind, categories, category, onAdded }: { kind: Kind; categories: string[]; category: string; onAdded: (category: string) => void }) {
  const [name, setName] = useState('')
  const [newCategory, setNewCategory] = useState(category)
  const [file, setFile] = useState<File | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [inputKey, setInputKey] = useState(0)

  useEffect(() => setNewCategory(category), [category])

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    if (!file) return
    setBusy(true)
    setError(null)
    try {
      const form = new FormData()
      form.append('name', name.trim() || file.name.replace(/\.[^.]+$/, '').slice(0, 60))
      form.append('category', newCategory.trim())
      form.append('file', file)
      await upload(`/admin/library/${kind}`, form)
      setName('')
      setFile(null)
      setInputKey((key) => key + 1)
      onAdded(newCategory.trim() || NO_CATEGORY)
    } catch (caught) {
      setError(errorText(caught))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className={`sticker ${styles.addForm}`} onSubmit={submit}>
      <b>{kind === 'backgrounds' ? 'Новий фон' : 'Новий персонаж'}</b>
      <label className="field">
        {kind === 'backgrounds' ? 'Назва' : "Ім'я"}
        <input maxLength={kind === 'backgrounds' ? 80 : 60} value={name} onChange={(e) => setName(e.target.value)} placeholder="З назви файлу" />
      </label>
      <label className="field">
        Категорія
        <CategoryInput value={newCategory} onChange={setNewCategory} categories={categories} />
      </label>
      <label className="field">
        {kind === 'backgrounds' ? 'Картинка (png, jpg, webp до 5 МБ)' : 'Картинка стану «звичайний» (png або webp з прозорим фоном)'}
        <input key={inputKey} type="file" accept="image/png,image/jpeg,image/webp" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
      </label>
      <button type="submit" className="btn" disabled={!file || busy}>
        {busy ? 'Завантажуємо…' : 'Додати'}
      </button>
      {error && <span className="error-text">{error}</span>}
    </form>
  )
}

function EditFields({
  item,
  kind,
  categories,
  onSaved,
  onCancel,
}: {
  item: { id: string; name: string; category: string }
  kind: Kind
  categories: string[]
  onSaved: () => void
  onCancel: () => void
}) {
  const [name, setName] = useState(item.name)
  const [category, setCategory] = useState(item.category === NO_CATEGORY ? '' : item.category)
  const [error, setError] = useState<string | null>(null)

  const save = async () => {
    setError(null)
    try {
      await api(`/admin/library/${kind}/${item.id}`, { method: 'PUT', body: { name: name.trim(), category: category.trim() || null } })
      onSaved()
    } catch (caught) {
      setError(errorText(caught))
    }
  }

  return (
    <div className={styles.editFields}>
      <input aria-label="Назва" maxLength={kind === 'backgrounds' ? 80 : 60} value={name} onChange={(e) => setName(e.target.value)} />
      <CategoryInput value={category} onChange={setCategory} categories={categories} />
      <div className={styles.row}>
        <button type="button" className="btn" disabled={!name.trim()} onClick={save}>
          Зберегти
        </button>
        <button type="button" className={styles.linkButton} onClick={onCancel}>
          Скасувати
        </button>
      </div>
      {error && <span className="error-text">{error}</span>}
    </div>
  )
}

function BackgroundCard({ item, categories, onChanged }: { item: LibraryBackgroundAdmin; categories: string[]; onChanged: () => void }) {
  const [editing, setEditing] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const remove = async () => {
    const text =
      item.usedInScenes > 0
        ? `Фон «${item.name}» використовують ${item.usedInScenes} ${pluralUk(item.usedInScenes, 'сцена', 'сцени', 'сцен')}. Він зникне з бібліотеки, але в цих сценах лишиться. Прибрати?`
        : `Видалити фон «${item.name}»? Файл буде видалено.`
    if (!window.confirm(text)) return
    try {
      await api(`/admin/library/backgrounds/${item.id}`, { method: 'DELETE' })
      onChanged()
    } catch (caught) {
      setError(errorText(caught))
    }
  }

  return (
    <li className={`sticker ${styles.card}`}>
      <img className={styles.backgroundImage} src={item.imagePath} alt="" loading="lazy" />
      {editing ? (
        <EditFields item={item} kind="backgrounds" categories={categories} onCancel={() => setEditing(false)} onSaved={onChanged} />
      ) : (
        <>
          <b>{item.name}</b>
          <small className={styles.muted}>
            {item.usedInScenes > 0 ? `У ${item.usedInScenes} ${pluralUk(item.usedInScenes, 'сцені', 'сценах', 'сценах')}` : 'Ще не використовується'}
          </small>
          <div className={styles.row}>
            <button type="button" className={styles.linkButton} onClick={() => setEditing(true)}>
              Змінити
            </button>
            <button type="button" className={`${styles.linkButton} ${styles.danger}`} onClick={remove}>
              Видалити
            </button>
          </div>
        </>
      )}
      {error && <span className="error-text">{error}</span>}
    </li>
  )
}

function CharacterCard({ item, categories, onChanged }: { item: LibraryCharacterAdmin; categories: string[]; onChanged: () => void }) {
  const [editing, setEditing] = useState(false)
  const [stateKey, setStateKey] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [inputKey, setInputKey] = useState(0)

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true)
    setError(null)
    try {
      await action()
      onChanged()
    } catch (caught) {
      setError(errorText(caught))
    } finally {
      setBusy(false)
    }
  }

  const addState = (file: File | undefined) => {
    if (!file || !stateKey.trim()) return
    const form = new FormData()
    form.append('key', stateKey.trim())
    form.append('file', file)
    run(async () => {
      await upload(`/admin/library/characters/${item.id}/states`, form)
      setStateKey('')
      setInputKey((key) => key + 1)
    })
  }

  const remove = () => {
    const used = item.usedInStories > 0 ? ` Його використовують ${item.usedInStories} ${pluralUk(item.usedInStories, 'історія', 'історії', 'історій')} – там він лишиться.` : ''
    if (window.confirm(`Видалити персонажа «${item.name}» з бібліотеки?${used}`)) {
      run(() => api(`/admin/library/characters/${item.id}`, { method: 'DELETE' }))
    }
  }

  return (
    <li className={`sticker ${styles.card}`}>
      <div className={styles.states}>
        {item.states.map((state) => (
          <figure key={state.id} className={styles.state}>
            <img src={state.imagePath ?? ''} alt="" loading="lazy" />
            <figcaption>
              {stateLabel(state.key)}
              {item.states.length > 1 && (
                <button
                  type="button"
                  aria-label={`Прибрати стан ${stateLabel(state.key)}`}
                  disabled={busy}
                  onClick={() => window.confirm(`Прибрати стан «${stateLabel(state.key)}»?`) && run(() => api(`/admin/library/characters/${item.id}/states/${state.id}`, { method: 'DELETE' }))}
                >
                  ✕
                </button>
              )}
            </figcaption>
          </figure>
        ))}
      </div>
      {editing ? (
        <EditFields item={item} kind="characters" categories={categories} onCancel={() => setEditing(false)} onSaved={onChanged} />
      ) : (
        <>
          <b>{item.name}</b>
          <small className={styles.muted}>
            {item.usedInStories > 0 ? `В ${item.usedInStories} ${pluralUk(item.usedInStories, 'історії', 'історіях', 'історіях')}` : 'Ще не використовується'}
          </small>
          <div className={styles.addState}>
            <input
              list="library-state-keys"
              maxLength={30}
              placeholder="Новий стан"
              value={stateKey}
              onChange={(e) => setStateKey(e.target.value)}
              aria-label="Назва стану"
            />
            <label className={`btn btn-ghost ${styles.fileButton} ${!stateKey.trim() || busy ? styles.disabled : ''}`}>
              + Картинка
              <input key={inputKey} type="file" accept="image/png,image/webp" hidden disabled={!stateKey.trim() || busy} onChange={(e) => addState(e.target.files?.[0])} />
            </label>
          </div>
          <div className={styles.row}>
            <button type="button" className={styles.linkButton} onClick={() => setEditing(true)}>
              Змінити
            </button>
            <button type="button" className={`${styles.linkButton} ${styles.danger}`} disabled={busy} onClick={remove}>
              Видалити
            </button>
          </div>
        </>
      )}
      {error && <span className="error-text">{error}</span>}
    </li>
  )
}

export function AdminLibrary() {
  const [library, setLibrary] = useState<LibraryAdmin | null>(null)
  const [kind, setKind] = useState<Kind>('backgrounds')
  const [category, setCategory] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(() => {
    api<LibraryAdmin>('/admin/library')
      .then(setLibrary)
      .catch((caught) => setError(errorText(caught)))
  }, [])

  useEffect(load, [load])

  if (error) return <p className="error-text">{error}</p>
  if (!library) return <p>Завантажуємо…</p>

  const items: { category: string }[] = kind === 'backgrounds' ? library.backgrounds : library.characters
  const counts = countBy(items, (item) => item.category)
  const tabs = library.categories.filter((c) => counts[c])
  const active = category && tabs.includes(category) ? category : (tabs[0] ?? NO_CATEGORY)

  return (
    <div className={styles.library}>
      <CategoryTabs
        tabs={Object.keys(KIND_TABS)}
        active={kind}
        counts={{ backgrounds: library.backgrounds.length, characters: library.characters.length }}
        labels={KIND_TABS}
        onChange={(next) => setKind(next as Kind)}
      />
      <AddForm
        kind={kind}
        categories={library.categories}
        category={active === NO_CATEGORY ? '' : active}
        onAdded={(added) => {
          setCategory(added)
          load()
        }}
      />
      <CategoryTabs tabs={tabs} active={active} counts={counts} onChange={setCategory} />
      {items.length === 0 && <p className={styles.muted}>Тут поки порожньо.</p>}
      <ul className={kind === 'backgrounds' ? styles.backgroundGrid : styles.characterGrid}>
        {kind === 'backgrounds'
          ? library.backgrounds
              .filter((b) => b.category === active)
              .map((item) => <BackgroundCard key={item.id} item={item} categories={library.categories} onChanged={load} />)
          : library.characters
              .filter((c) => c.category === active)
              .map((item) => <CharacterCard key={item.id} item={item} categories={library.categories} onChanged={load} />)}
      </ul>
      <datalist id="library-state-keys">
        {['neutral', 'happy', 'sad', 'surprised'].map((key) => (
          <option key={key} value={key}>
            {stateLabel(key)}
          </option>
        ))}
      </datalist>
    </div>
  )
}
