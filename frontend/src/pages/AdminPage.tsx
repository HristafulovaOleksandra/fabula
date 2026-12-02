import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import type { AdminUser, AgeRating, ContentDecisionInput, ModerationFinding, ModerationReport, QueueItem, TrustLevel, UserRole } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Avatar } from '../components/Avatar'
import { AGE_LABELS } from '../components/ageRating'
import { Mascot } from '../components/Brand'
import { FlaggedText } from './editor/ModerationSummary'
import { AdminMlStats } from './AdminMlStats'
import { AdminLibrary } from './AdminLibrary'
import styles from './AdminPage.module.css'

type Tab = 'queue' | 'history' | 'users' | 'ml' | 'library'

const ROLE_LABELS: Record<UserRole, string> = { Student: 'Учень', Author: 'Автор', Admin: 'Адміністратор' }

const TRUST_LABELS: Record<TrustLevel, string> = {
  Trusted: 'Надійний автор',
  Normal: '',
  Warning: 'Часто потрапляє на перевірку',
  Danger: 'Проблемний автор',
}

const TRUST_CLASS: Record<TrustLevel, string> = {
  Trusted: styles.trustGood,
  Normal: '',
  Warning: styles.trustWarn,
  Danger: styles.trustBad,
}

const errorText = (caught: unknown) => (caught instanceof ApiError ? caught.message : 'Щось пішло не так.')

const AGES: AgeRating[] = ['All', 'Teen', 'Mature']

type ItemChoice = AgeRating | 'Blocked'

const VERDICT_TEXT: Record<string, string> = { Ok: 'без зауважень', Review: 'сумнівно', Blocked: 'неприпустимо' }

const contentOf = (finding: ModerationFinding) => finding.text ?? finding.imagePath ?? ''

function FindingRow({ finding, choice, onChoice, readOnly }: { finding: ModerationFinding; choice: ItemChoice; onChoice: (value: ItemChoice) => void; readOnly: boolean }) {
  return (
    <li className={choice === 'Blocked' ? styles.findingBlocked : undefined}>
      <div className={styles.findingHead}>
        <b>{finding.location}</b>
        {!readOnly && (
          <select value={choice} onChange={(e) => onChoice(e.target.value as ItemChoice)} aria-label="Рішення для цього місця">
            {AGES.map((age) => (
              <option key={age} value={age}>
                {AGE_LABELS[age]}
              </option>
            ))}
            <option value="Blocked">Заблокувати</option>
          </select>
        )}
      </div>
      {finding.text && (
        <span>
          <FlaggedText text={finding.text} words={finding.words} />
        </span>
      )}
      {finding.imagePath && <img src={finding.imagePath} alt="" className={styles.findingImage} />}
      <small>
        Модель: {AGE_LABELS[finding.modelAge]}, {VERDICT_TEXT[finding.modelVerdict]}
        {finding.reasons.length > 0 ? ` · ${finding.reasons.join(', ')}` : ''}
        {finding.decided ? ` · рішення адміна: ${finding.verdict === 'Blocked' ? 'заблоковано' : AGE_LABELS[finding.age]}` : ''}
      </small>
    </li>
  )
}

function StoryDecision({ item, readOnly, onDone }: { item: QueueItem; readOnly: boolean; onDone: () => void }) {
  const storyId = item.story!.id
  const [report, setReport] = useState<ModerationReport | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [choices, setChoices] = useState<Record<string, ItemChoice>>({})
  const [touched, setTouched] = useState<Set<string>>(new Set())
  const [storyAge, setStoryAge] = useState<AgeRating | ''>('')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api<ModerationReport>(`/stories/${storyId}/moderation`, { method: 'POST' })
      .then((loaded) => {
        setReport(loaded)
        setChoices(Object.fromEntries(loaded.findings.map((finding) => [contentOf(finding), finding.verdict === 'Blocked' && finding.decided ? 'Blocked' : finding.age])))
      })
      .catch((caught) => setError(errorText(caught)))
  }, [storyId])

  const choose = (finding: ModerationFinding, value: ItemChoice) => {
    const key = contentOf(finding)
    setChoices((current) => ({ ...current, [key]: value }))
    setTouched((current) => new Set(current).add(key))
  }

  const items: ContentDecisionInput[] = (report?.findings ?? [])
    .filter((finding) => !storyAge || touched.has(contentOf(finding)))
    .map((finding) => {
      const choice = choices[contentOf(finding)] ?? finding.age
      return { content: contentOf(finding), age: choice === 'Blocked' ? finding.modelAge : choice, blocked: choice === 'Blocked' }
    })
  const blockedCount = items.filter((entry) => entry.blocked).length
  const resultingAge = (() => {
    const ages = (report?.findings ?? []).map((finding) => {
      const choice = choices[contentOf(finding)] ?? finding.age
      if (choice === 'Blocked') return 0
      const age = AGES.indexOf(choice)
      return storyAge && !touched.has(contentOf(finding)) ? Math.min(age, AGES.indexOf(storyAge)) : age
    })
    return AGES[Math.max(storyAge ? AGES.indexOf(storyAge) : 0, ...ages, 0)]
  })()

  const decide = async (block: boolean) => {
    if (block && !window.confirm('Заблокувати всю історію? Автор зможе оскаржити рішення.')) return
    setBusy(true)
    setError(null)
    try {
      await api(`/admin/queue/${item.id}/decide`, {
        method: 'POST',
        body: { block, storyAge: storyAge || null, items: block ? [] : items, note },
      })
      onDone()
    } catch (caught) {
      setError(errorText(caught))
      setBusy(false)
    }
  }

  if (error && !report) return <p className="error-text">{error}</p>
  if (!report) return <p className={styles.muted}>Модель перевіряє історію…</p>
  return (
    <>
      <ul className={styles.findings}>
        {report.findings.map((finding, index) => (
          <FindingRow
            key={`${finding.location}-${index}`}
            finding={finding}
            readOnly={readOnly}
            choice={choices[contentOf(finding)] ?? finding.age}
            onChoice={(value) => choose(finding, value)}
          />
        ))}
        {report.findings.length === 0 && <li>Зараз модель нічого не знаходить – автор, мабуть, уже виправив історію.</li>}
      </ul>
      {!readOnly && (
        <>
          <div className={styles.decision}>
            <label className={styles.ageField}>
              Вік усієї історії
              <select value={storyAge} onChange={(e) => setStoryAge(e.target.value as AgeRating | '')}>
                <option value="">за рішеннями по місцях</option>
                {AGES.map((age) => (
                  <option key={age} value={age}>
                    {AGE_LABELS[age]}
                  </option>
                ))}
              </select>
            </label>
            <span className={styles.muted}>
              {blockedCount > 0 ? `Історію буде заблоковано (місць: ${blockedCount})` : `Після рішення історія матиме позначку ${AGE_LABELS[resultingAge]}`}
            </span>
          </div>
          <div className={styles.decision}>
            <input maxLength={1000} placeholder="Коментар для автора (необов'язково)" value={note} onChange={(e) => setNote(e.target.value)} />
            <button type="button" className={`btn ${blockedCount > 0 ? styles.reject : ''}`} disabled={busy} onClick={() => decide(false)}>
              {blockedCount > 0 ? 'Застосувати й заблокувати' : 'Схвалити'}
            </button>
            <button type="button" className={`btn ${styles.reject}`} disabled={busy} onClick={() => decide(true)}>
              Заблокувати історію
            </button>
          </div>
        </>
      )}
      {error && <p className="error-text">{error}</p>}
    </>
  )
}

function QueueCard({ item, onDone, readOnly }: { item: QueueItem; onDone: () => void; readOnly: boolean }) {
  const [note, setNote] = useState('')
  const [open, setOpen] = useState(!readOnly)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const decideTag = async (decision: 'approve' | 'reject') => {
    setBusy(true)
    setError(null)
    try {
      await api(`/admin/queue/${item.id}/${decision}`, { method: 'POST', body: { note } })
      onDone()
    } catch (caught) {
      setError(errorText(caught))
      setBusy(false)
    }
  }

  const kind = item.tag ? 'Тег' : item.status === 'Appealed' || item.authorMessage ? 'Оскарження' : 'Історія на перевірці'
  return (
    <article className={`sticker ${styles.card}`}>
      <div className={styles.cardHead}>
        <span className={`${styles.kind} ${item.status === 'Appealed' ? styles.kindAppeal : ''}`}>{kind}</span>
        <span className={styles.muted}>{new Date(item.createdAt).toLocaleString('uk-UA')}</span>
      </div>
      {item.story && (
        <>
          <h3>
            {item.story.title}{' '}
            <span className={styles.muted}>
              · автор {item.story.authorUsername} · {AGE_LABELS[item.story.ageRating]}
              {item.story.visibility === 'Private' ? ' · приватна' : ''}
            </span>
          </h3>
          <div className={styles.links}>
            <Link to={`/play/${item.story.id}`} target="_blank">
              Переглянути в програвачі
            </Link>
            {readOnly && (
              <button type="button" className={styles.linkButton} onClick={() => setOpen(!open)}>
                {open ? 'Сховати знахідки моделі' : 'Що знайшла модель'}
              </button>
            )}
          </div>
        </>
      )}
      {item.tag && (
        <h3>
          «{item.tag.name}» <span className={styles.muted}>· {item.tag.kind === 'Genre' ? 'жанр' : 'тема'} · автор {item.tag.creatorUsername ?? '–'}</span>
        </h3>
      )}
      {item.reason && <p className={styles.reason}>Причина: {item.reason}</p>}
      {item.authorMessage && <p className={styles.appeal}>Пояснення автора: «{item.authorMessage}»</p>}
      {item.story && open && <StoryDecision item={item} readOnly={readOnly} onDone={onDone} />}
      {readOnly && (
        <p className={styles.muted}>
          {item.status === 'Approved' ? 'Схвалено' : 'Відхилено'}
          {item.reviewedBy ? ` · ${item.reviewedBy}` : ' · автоматично'}
          {item.resolutionNote ? ` · «${item.resolutionNote}»` : ''}
        </p>
      )}
      {!readOnly && item.tag && (
        <div className={styles.decision}>
          <input maxLength={1000} placeholder="Коментар для автора (необов'язково)" value={note} onChange={(e) => setNote(e.target.value)} />
          <button type="button" className="btn" disabled={busy} onClick={() => decideTag('approve')}>
            Схвалити
          </button>
          <button type="button" className={`btn ${styles.reject}`} disabled={busy} onClick={() => decideTag('reject')}>
            Відхилити
          </button>
        </div>
      )}
      {error && <p className="error-text">{error}</p>}
    </article>
  )
}

function Queue({ history }: { history: boolean }) {
  const [items, setItems] = useState<QueueItem[] | null>(null)
  const load = useCallback(() => {
    api<QueueItem[]>(`/admin/queue${history ? '?history=true' : ''}`)
      .then(setItems)
      .catch(() => setItems([]))
  }, [history])

  useEffect(() => {
    load()
  }, [load])

  if (!items) return <p>Завантажуємо…</p>
  if (items.length === 0) {
    return (
      <div className={`sticker ${styles.empty}`}>
        <Mascot mood="happy" size={110} />
        <p>{history ? 'Ще немає ухвалених рішень.' : 'Черга порожня – усе перевірено.'}</p>
      </div>
    )
  }
  return (
    <div className={styles.list}>
      {items.map((item) => (
        <QueueCard key={item.id} item={item} readOnly={history} onDone={load} />
      ))}
    </div>
  )
}

function Users() {
  const { user: me } = useAuth()
  const [query, setQuery] = useState('')
  const [risk, setRisk] = useState(false)
  const [users, setUsers] = useState<AdminUser[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(
    (q: string) => {
      api<AdminUser[]>(`/admin/users?q=${encodeURIComponent(q)}${risk ? '&sort=risk' : ''}`)
        .then(setUsers)
        .catch((caught) => setError(errorText(caught)))
    },
    [risk],
  )

  useEffect(() => {
    const timer = window.setTimeout(() => load(query.trim()), 300)
    return () => window.clearTimeout(timer)
  }, [query, load])

  const change = async (target: AdminUser, path: string, body: unknown, confirmText: string) => {
    if (!window.confirm(confirmText)) return
    setError(null)
    try {
      await api(`/admin/users/${target.id}/${path}`, { method: 'PUT', body })
      load(query.trim())
    } catch (caught) {
      setError(errorText(caught))
    }
  }

  return (
    <div>
      <div className={styles.userTools}>
        <input className={styles.search} type="search" placeholder="Нік або пошта" value={query} onChange={(e) => setQuery(e.target.value)} />
        <label className={styles.check}>
          <input type="checkbox" checked={risk} onChange={(e) => setRisk(e.target.checked)} />
          Лише автори, спершу проблемні
        </label>
      </div>
      <p className={styles.legend}>
        <span className={styles.trustBad}>червоний</span> – історії часто блокують або відхиляють, <span className={styles.trustWarn}>помаранчевий</span> – часто
        потрапляють на перевірку, <span className={styles.trustGood}>зелений</span> – щонайменше 3 опубліковані історії без жодного запиту за пів року (їхні історії трохи
        вище в бібліотеці).
      </p>
      {error && <p className="error-text">{error}</p>}
      {!users ? (
        <p>Завантажуємо…</p>
      ) : (
        <ul className={styles.users}>
          {users.map((target) => (
            <li key={target.id} className={`${target.isBlocked ? styles.blockedUser : ''} ${target.trust ? TRUST_CLASS[target.trust.level] : ''}`}>
              <Avatar avatar={target.avatar} username={target.username} size={40} />
              <div className={styles.userInfo}>
                <Link to={`/authors/${target.username}`}>
                  <b>{target.username}</b>
                </Link>
                <small>
                  {target.email} · історій: {target.storyCount}
                  {target.isTeacher ? ' · викладач' : ''}
                  {target.isBlocked ? ' · заблоковано' : ''}
                </small>
                {target.trust && (target.trust.level !== 'Normal' || target.trust.flags > 0) && (
                  <small className={styles.trustLine}>
                    {TRUST_LABELS[target.trust.level] && <b>{TRUST_LABELS[target.trust.level]} · </b>}
                    опубліковано {target.trust.published}, на перевірці за пів року {target.trust.flags}, відхилено {target.trust.rejected}
                    {target.trust.blocked > 0 ? `, заблоковано зараз ${target.trust.blocked}` : ''}
                  </small>
                )}
              </div>
              <select
                value={target.role}
                disabled={target.id === me?.id}
                onChange={(e) =>
                  change(target, 'role', { role: e.target.value }, `Змінити роль ${target.username} на «${ROLE_LABELS[e.target.value as UserRole]}»? Користувачеві доведеться увійти знову.`)
                }
                aria-label="Роль"
              >
                {(Object.keys(ROLE_LABELS) as UserRole[]).map((role) => (
                  <option key={role} value={role}>
                    {ROLE_LABELS[role]}
                  </option>
                ))}
              </select>
              {target.id !== me?.id && (
                <button
                  type="button"
                  className={styles.linkButton}
                  onClick={() =>
                    change(
                      target,
                      'blocked',
                      { blocked: !target.isBlocked },
                      target.isBlocked ? `Розблокувати ${target.username}?` : `Заблокувати ${target.username}? Користувач не зможе увійти.`,
                    )
                  }
                >
                  {target.isBlocked ? 'Розблокувати' : 'Заблокувати'}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

export function AdminPage() {
  const [tab, setTab] = useState<Tab>('queue')
  return (
    <div className="page">
      <h1>Адмін панель</h1>
      <div className={styles.tabs} role="tablist">
        {(
          [
            ['queue', 'Черга'],
            ['history', 'Рішення'],
            ['users', 'Користувачі'],
            ['ml', 'Статистика ML'],
            ['library', 'Бібліотека зображень'],
          ] as const
        ).map(([value, label]) => (
          <button key={value} type="button" role="tab" aria-selected={tab === value} className={tab === value ? styles.tabOn : ''} onClick={() => setTab(value)}>
            {label}
          </button>
        ))}
      </div>
      {tab === 'queue' && <Queue history={false} />}
      {tab === 'history' && <Queue history />}
      {tab === 'users' && <Users />}
      {tab === 'ml' && <AdminMlStats />}
      {tab === 'library' && <AdminLibrary />}
    </div>
  )
}
