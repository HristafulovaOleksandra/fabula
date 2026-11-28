import { useCallback, useEffect, useRef, useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { api } from '../api/client'
import bell from '../assets/brand/bell.webp'
import type { AppNotification, NotificationList } from '../api/types'
import styles from './NotificationBell.module.css'

const REFRESH_MS = 60_000

export function formatWhen(value: string, now = new Date()) {
  const date = new Date(value)
  const minutes = Math.round((now.getTime() - date.getTime()) / 60_000)
  if (minutes < 1) return 'щойно'
  if (minutes < 60) return `${minutes} хв тому`
  const hours = Math.round(minutes / 60)
  if (hours < 24) return `${hours} год тому`
  return date.toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' })
}

export function NotificationBell() {
  const [data, setData] = useState<NotificationList | null>(null)
  const [open, setOpen] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  const navigate = useNavigate()
  const location = useLocation()

  const reload = useCallback(() => {
    api<NotificationList>('/notifications')
      .then(setData)
      .catch(() => undefined)
  }, [])

  useEffect(() => {
    reload()
    const timer = window.setInterval(reload, REFRESH_MS)
    const onVisible = () => document.visibilityState === 'visible' && reload()
    document.addEventListener('visibilitychange', onVisible)
    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', onVisible)
    }
  }, [reload])

  useEffect(() => {
    reload()
    setOpen(false)
  }, [location.pathname, reload])

  useEffect(() => {
    if (!open) return
    const close = (event: PointerEvent) => !box.current?.contains(event.target as Node) && setOpen(false)
    document.addEventListener('pointerdown', close)
    return () => document.removeEventListener('pointerdown', close)
  }, [open])

  const openItem = (item: AppNotification) => {
    setOpen(false)
    if (item.link) navigate(item.link)
    if (!item.read) {
      setData((current) =>
        current && { unread: Math.max(0, current.unread - 1), items: current.items.map((n) => (n.id === item.id ? { ...n, read: true } : n)) },
      )
      api(`/notifications/${item.id}/read`, { method: 'POST' })
        .catch(() => undefined)
        .finally(reload)
    }
  }

  const readAll = async () => {
    await api('/notifications/read-all', { method: 'POST' }).catch(() => undefined)
    reload()
  }

  const unread = data?.unread ?? 0

  return (
    <div className={styles.box} ref={box}>
      <button
        type="button"
        className={styles.bell}
        aria-label={unread > 0 ? `Сповіщення, непрочитаних: ${unread}` : 'Сповіщення'}
        aria-expanded={open}
        onClick={() => setOpen((value) => !value)}
      >
        <img src={bell} alt="" aria-hidden="true" className={styles.icon} />
        {unread > 0 && <span className={styles.count}>{unread > 9 ? '9+' : unread}</span>}
      </button>
      {open && (
        <div className={`sticker ${styles.panel}`} role="dialog" aria-label="Сповіщення">
          <div className={styles.head}>
            <b>Сповіщення</b>
            {unread > 0 && (
              <button type="button" className={styles.readAll} onClick={readAll}>
                Прочитати всі
              </button>
            )}
          </div>
          {!data || data.items.length === 0 ? (
            <p className={styles.empty}>Поки що сповіщень немає.</p>
          ) : (
            <ul className={styles.list}>
              {data.items.map((item) => (
                <li key={item.id}>
                  <button type="button" className={`${styles.item} ${item.read ? '' : styles.unread}`} onClick={() => openItem(item)}>
                    <span>{item.text}</span>
                    <small>{formatWhen(item.createdAt)}</small>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  )
}
