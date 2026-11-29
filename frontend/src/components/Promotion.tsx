import { useEffect, useState } from 'react'
import { api, ApiError } from '../api/client'
import type { MyPromotions, PromotionStatus, StorySummary } from '../api/types'
import { notifyWalletChanged, pluralUk } from '../api/wallet'
import { Crystals } from './Brand'
import { StoryCard, StoryGrid } from './StoryCard'
import styles from './Promotion.module.css'

function formatDate(value: string) {
  return new Date(value).toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' })
}

export function PromotedSection() {
  const [stories, setStories] = useState<StorySummary[] | null>(null)

  useEffect(() => {
    api<StorySummary[]>('/promotions')
      .then(setStories)
      .catch(() => setStories(null))
  }, [])

  if (!stories || stories.length === 0) return null

  return (
    <section className={styles.promoted}>
      <h2>Варто прочитати</h2>
      <StoryGrid>
        {stories.map((story) => (
          <StoryCard key={story.id} story={story} to={`/stories/${story.id}`} footer={story.authorUsername} />
        ))}
      </StoryGrid>
    </section>
  )
}

export function useMyPromotions() {
  const [promotions, setPromotions] = useState<MyPromotions | null>(null)
  const reload = () => {
    api<MyPromotions>('/promotions/mine')
      .then(setPromotions)
      .catch(() => setPromotions(null))
  }
  useEffect(reload, [])
  return { promotions, reload }
}

export function StudioPromoteRow({
  story,
  promotions,
  onChanged,
}: {
  story: StorySummary
  promotions: MyPromotions
  onChanged: () => void
}) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const active = promotions.active.find((item) => item.storyId === story.id)

  if (story.status !== 'Published' || story.visibility !== 'Public') return null

  if (active) {
    return <span className={styles.rowActive} title="Історія в блоці «Варто прочитати» в бібліотеці">Просувається до {formatDate(active.endsAt)}</span>
  }

  const blocker =
    promotions.freeSlots === 0
      ? `Усі місця зайняті${promotions.nextSlotAt ? `, звільниться ${formatDate(promotions.nextSlotAt)}` : ''}`
      : promotions.balance < promotions.price
        ? `Не вистачає кристалів: потрібно ${promotions.price}`
        : null

  const promote = async () => {
    if (!window.confirm(`Просувати «${story.title}» ${promotions.days} ${pluralUk(promotions.days, 'день', 'дні', 'днів')} за ${promotions.price} кристалів?`)) return
    setBusy(true)
    setError(null)
    try {
      await api<PromotionStatus>(`/stories/${story.id}/promotion`, { method: 'POST' })
      notifyWalletChanged()
      onChanged()
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : 'Не вдалося запустити просування.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className={styles.row}>
      <button type="button" className={`btn btn-ghost ${styles.rowButton}`} disabled={busy || blocker !== null} onClick={promote} title={blocker ?? undefined}>
        Просувати · <Crystals amount={promotions.price} />
      </button>
      {(error ?? blocker) && <span className={styles.blocker}>{error ?? blocker}</span>}
    </div>
  )
}

export function PromoteBox({ storyId }: { storyId: string }) {
  const [status, setStatus] = useState<PromotionStatus | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api<PromotionStatus>(`/stories/${storyId}/promotion`)
      .then(setStatus)
      .catch(() => setStatus(null))
  }, [storyId])

  if (!status) return null

  const promote = async () => {
    if (!window.confirm(`Просувати історію ${status.days} ${pluralUk(status.days, 'день', 'дні', 'днів')} за ${status.price} кристалів?`)) return
    setBusy(true)
    setError(null)
    try {
      setStatus(await api<PromotionStatus>(`/stories/${storyId}/promotion`, { method: 'POST' }))
      notifyWalletChanged()
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : 'Не вдалося запустити просування.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className={styles.box}>
      <b>Просування</b>
      {status.active && status.endsAt ? (
        <span>Історія в блоці «Варто прочитати» до {formatDate(status.endsAt)}.</span>
      ) : (
        <>
          <span>
            {status.days} {pluralUk(status.days, 'день', 'дні', 'днів')} у блоці «Варто прочитати» вгорі бібліотеки ·{' '}
            <Crystals amount={status.price} />
          </span>
          {status.blocker ? (
            <span className={styles.blocker}>
              {status.blocker}
              {status.freeSlots === 0 && status.nextSlotAt && ` Місце звільниться ${formatDate(status.nextSlotAt)}.`}
            </span>
          ) : (
            <button type="button" className="btn btn-ghost" disabled={busy} onClick={promote}>
              Просувати
            </button>
          )}
        </>
      )}
      {error && <span className="error-text">{error}</span>}
    </div>
  )
}
