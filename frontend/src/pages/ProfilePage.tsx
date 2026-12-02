import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import { profileApi } from '../api/profile'
import type { Assignment, NameVisibility, PlacementStatus, PublicUser, TeachingLink, User, WalletTransaction } from '../api/types'
import { AssignDialog, AssignmentList } from '../components/Assignments'
import { REASON_LABELS, useWallet } from '../api/wallet'
import { Crystals } from '../components/Brand'
import { StreakWeek } from '../components/StreakWeek'
import { useAuth } from '../auth/useAuth'
import { Avatar } from '../components/Avatar'
import type { Framing } from '../components/coverFraming'
import { FrameDialog } from '../components/FrameDialog'
import { PasswordInput } from '../components/PasswordInput'
import styles from './ProfilePage.module.css'

const ROLE_LABELS: Record<User['role'], string> = { Student: 'Учень', Author: 'Автор', Admin: 'Адміністратор' }

const VISIBILITY: { value: NameVisibility; label: string }[] = [
  { value: 'Private', label: 'Лише я' },
  { value: 'Teachers', label: 'Мої викладачі' },
  { value: 'Public', label: 'Усі' },
]

type Message = { ok: boolean; text: string } | null

const errorText = (error: unknown) => (error instanceof ApiError ? error.message : 'Щось пішло не так. Спробуй ще раз.')

function Status({ message }: { message: Message }) {
  if (!message) return null
  return <p className={message.ok ? 'success-text' : 'error-text'}>{message.text}</p>
}

function personName(person: PublicUser) {
  return person.displayName ? `${person.displayName} (${person.username})` : person.username
}

function AvatarSection({ user, onChanged }: { user: User; onChanged: () => Promise<void> }) {
  const input = useRef<HTMLInputElement>(null)
  const [busy, setBusy] = useState(false)
  const [editing, setEditing] = useState(false)
  const [message, setMessage] = useState<Message>(null)
  const hasPhoto = !!user.avatar.path

  const pick = async (file: File | undefined) => {
    if (!file) return
    setBusy(true)
    setMessage(null)
    try {
      await profileApi.uploadAvatar(file)
      await onChanged()
      setEditing(true)
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    } finally {
      setBusy(false)
      if (input.current) input.current.value = ''
    }
  }

  const applyFraming = async (framing: Framing) => {
    try {
      await profileApi.frameAvatar(framing)
      await onChanged()
      setEditing(false)
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <div className={styles.identity}>
      <button
        type="button"
        className={styles.avatarButton}
        onClick={() => (hasPhoto ? setEditing(true) : input.current?.click())}
        title={hasPhoto ? 'Редагувати фото' : 'Додати фото'}
      >
        <Avatar avatar={user.avatar} username={user.username} size={170} />
      </button>
      <div className={styles.identityText}>
        <h1>{user.username}</h1>
        <div className={styles.badges}>
          <span className={`${styles.badge} ${styles.roleBadge}`}>{ROLE_LABELS[user.role]}</span>
          {user.isTeacher && <span className={`${styles.badge} ${styles.teacherBadge}`}>Викладач</span>}
        </div>
        <div className={styles.inlineActions}>
          {hasPhoto && (
            <button type="button" className="btn btn-ghost" onClick={() => setEditing(true)}>
              Редагувати фото
            </button>
          )}
          <button type="button" className={hasPhoto ? styles.linkButton : 'btn btn-ghost'} disabled={busy} onClick={() => input.current?.click()}>
            {busy ? 'Завантаження…' : hasPhoto ? 'Замінити фото' : 'Додати фото'}
          </button>
          {hasPhoto && (
            <button
              type="button"
              className={styles.linkButton}
              onClick={async () => {
                await profileApi.removeAvatar()
                await onChanged()
              }}
            >
              Прибрати фото
            </button>
          )}
        </div>
        <Status message={message} />
      </div>
      <input ref={input} type="file" accept="image/png,image/jpeg,image/webp" hidden onChange={(e) => pick(e.target.files?.[0])} />
      {editing && user.avatar.path && (
        <FrameDialog
          round
          title="Редагувати фото профілю"
          imagePath={user.avatar.path}
          initial={{ focusX: user.avatar.focusX, focusY: user.avatar.focusY, zoom: user.avatar.zoom }}
          onApply={applyFraming}
          onClose={() => setEditing(false)}
        />
      )}
    </div>
  )
}

function NameSection({ user, onChanged }: { user: User; onChanged: () => Promise<void> }) {
  const [name, setName] = useState(user.displayName)
  const [visibility, setVisibility] = useState(user.nameVisibility)
  const [message, setMessage] = useState<Message>(null)
  const dirty = name.trim() !== user.displayName || visibility !== user.nameVisibility

  const save = async (event: FormEvent) => {
    event.preventDefault()
    try {
      await profileApi.update(name.trim(), visibility)
      await onChanged()
      setMessage({ ok: true, text: 'Збережено' })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <form className={`sticker ${styles.card}`} onSubmit={save}>
      <h2>Ім'я</h2>
      <div className={styles.row}>
        <label className="field">
          Ім'я
          <input value={name} minLength={2} maxLength={100} required onChange={(e) => setName(e.target.value)} />
        </label>
        <label className="field">
          Хто бачить ім'я
          <select value={visibility} onChange={(e) => setVisibility(e.target.value as NameVisibility)}>
            {VISIBILITY.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </select>
        </label>
      </div>
      <div className={styles.inlineActions}>
        <button className="btn" disabled={!dirty || name.trim().length < 2}>
          Зберегти
        </button>
      </div>
      <Status message={message} />
    </form>
  )
}

function EmailSection({ user, onChanged }: { user: User; onChanged: () => Promise<void> }) {
  const [open, setOpen] = useState(false)
  const [newEmail, setNewEmail] = useState('')
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [sent, setSent] = useState(false)
  const [message, setMessage] = useState<Message>(null)

  const request = async (event: FormEvent) => {
    event.preventDefault()
    try {
      await profileApi.requestEmailChange(newEmail, password)
      setSent(true)
      setPassword('')
      setMessage({ ok: true, text: `Ми надіслали код на ${newEmail}. Він діє 10 хвилин.` })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  const confirm = async (event: FormEvent) => {
    event.preventDefault()
    try {
      await profileApi.confirmEmailChange(code)
      await onChanged()
      setOpen(false)
      setSent(false)
      setCode('')
      setNewEmail('')
      setMessage({ ok: true, text: 'Пошту змінено.' })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Пошта</h2>
      <p>
        <b>{user.email}</b>
      </p>
      {!open && (
        <div className={styles.inlineActions}>
          <button type="button" className="btn btn-ghost" onClick={() => setOpen(true)}>
            Змінити пошту
          </button>
        </div>
      )}
      {open && !sent && (
        <form className={styles.stack} onSubmit={request}>
          <div className={styles.row}>
            <label className="field">
              Нова пошта
              <input type="email" required value={newEmail} onChange={(e) => setNewEmail(e.target.value)} />
            </label>
            <label className="field">
              Поточний пароль
              <PasswordInput required autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} />
            </label>
          </div>
          <div className={styles.inlineActions}>
            <button className="btn">Надіслати код</button>
            <button type="button" className={styles.linkButton} onClick={() => setOpen(false)}>
              Скасувати
            </button>
          </div>
        </form>
      )}
      {open && sent && (
        <form className={styles.stack} onSubmit={confirm}>
          <label className="field">
            Код з листа
            <input inputMode="numeric" pattern="[0-9]{6}" maxLength={6} required value={code} onChange={(e) => setCode(e.target.value.replace(/\D/g, ''))} />
          </label>
          <div className={styles.inlineActions}>
            <button className="btn">Підтвердити</button>
            <button type="button" className={styles.linkButton} onClick={() => setSent(false)}>
              Надіслати новий код
            </button>
          </div>
        </form>
      )}
      <Status message={message} />
    </section>
  )
}

function PasswordSection() {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [repeat, setRepeat] = useState('')
  const [message, setMessage] = useState<Message>(null)

  const save = async (event: FormEvent) => {
    event.preventDefault()
    if (next !== repeat) {
      setMessage({ ok: false, text: 'Новий пароль і повтор не збігаються.' })
      return
    }
    try {
      await profileApi.changePassword(current, next)
      setCurrent('')
      setNext('')
      setRepeat('')
      setMessage({ ok: true, text: 'Пароль змінено.' })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <form className={`sticker ${styles.card}`} onSubmit={save}>
      <h2>Пароль</h2>
      <div className={styles.row}>
        <label className="field">
          Поточний пароль
          <PasswordInput required autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
        </label>
        <label className="field">
          Новий пароль
          <PasswordInput required minLength={8} autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
          <small>Щонайменше 8 символів</small>
        </label>
        <label className="field">
          Повтори новий
          <PasswordInput required minLength={8} autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} />
        </label>
      </div>
      <div className={styles.inlineActions}>
        <button className="btn">Змінити пароль</button>
      </div>
      <Status message={message} />
    </form>
  )
}

function PeopleList({ people, empty, action }: { people: { key: string; person: PublicUser; note?: string; href?: string; actions: React.ReactNode }[]; empty: string; action?: React.ReactNode }) {
  return (
    <>
      {people.length === 0 ? (
        empty && <p className={styles.hint}>{empty}</p>
      ) : (
        <ul className={styles.people}>
          {people.map(({ key, person, note, href, actions }) => (
            <li key={key}>
              <Avatar avatar={person.avatar} username={person.username} size={40} />
              <span className={styles.personName}>
                <span className={styles.nameLine}>
                  {href ? <Link to={href}>{personName(person)}</Link> : personName(person)}
                  {person.isTeacher && <span className={`${styles.badge} ${styles.teacherBadge}`}>Викладач</span>}
                </span>
                {note && <small>{note}</small>}
              </span>
              <span className={styles.personActions}>{actions}</span>
            </li>
          ))}
        </ul>
      )}
      {action}
    </>
  )
}

function TeachersSection({ onChanged }: { onChanged: () => Promise<void> }) {
  const [links, setLinks] = useState<TeachingLink[] | null>(null)
  const [message, setMessage] = useState<Message>(null)
  const load = useCallback(() => profileApi.teachers().then(setLinks), [])

  useEffect(() => {
    profileApi.teachers().then(setLinks).catch(() => setLinks([]))
  }, [])

  const act = async (work: Promise<unknown>, text: string) => {
    try {
      await work
      await load()
      await onChanged()
      setMessage({ ok: true, text })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  const pending = (links ?? []).filter((l) => l.status === 'Pending')
  const accepted = (links ?? []).filter((l) => l.status === 'Accepted')

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Мої викладачі</h2>
      {pending.length > 0 && (
        <>
          <h3>Запрошення</h3>
          <PeopleList
            empty=""
            people={pending.map((link) => ({
              key: link.id,
              person: link.teacher,
              href: `/authors/${link.teacher.username}`,
              note: 'хоче бути твоїм викладачем',
              actions: (
                <>
                  <button type="button" className="btn" onClick={() => act(profileApi.acceptLink(link.id), 'Запрошення прийнято.')}>
                    Прийняти
                  </button>
                  <button type="button" className={styles.linkButton} onClick={() => act(profileApi.removeLink(link.id), 'Запрошення відхилено.')}>
                    Відхилити
                  </button>
                </>
              ),
            }))}
          />
        </>
      )}
      <PeopleList
        empty={
          pending.length > 0 ? '' : "Поки немає викладачів. Коли викладач запросить тебе за поштою або ніком, запрошення з'явиться тут."
        }
        people={accepted.map((link) => ({
          key: link.id,
          person: link.teacher,
          href: `/authors/${link.teacher.username}`,
          actions: (
            <button
              type="button"
              className={styles.linkButton}
              onClick={() => window.confirm('Припинити навчання з цим викладачем?') && act(profileApi.removeLink(link.id), 'Зв’язок розірвано.')}
            >
              Вийти
            </button>
          ),
        }))}
      />
      <Status message={message} />
    </section>
  )
}

function StudentsSection({ onChanged, onAssigned }: { onChanged: () => Promise<void>; onAssigned: () => void }) {
  const [links, setLinks] = useState<TeachingLink[] | null>(null)
  const [assignTo, setAssignTo] = useState<PublicUser | null>(null)
  const [invitee, setInvitee] = useState('')
  const [message, setMessage] = useState<Message>(null)
  const load = useCallback(() => profileApi.students().then(setLinks), [])

  useEffect(() => {
    profileApi.students().then(setLinks).catch(() => setLinks([]))
  }, [])

  const invite = async (event: FormEvent) => {
    event.preventDefault()
    try {
      await profileApi.invite(invitee.trim())
      setInvitee('')
      await load()
      setMessage({ ok: true, text: 'Запрошення надіслано. Учень прийме його у своєму профілі.' })
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  const remove = async (id: string) => {
    if (!window.confirm('Прибрати цього учня?')) return
    try {
      await profileApi.removeLink(id)
      await load()
      await onChanged()
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Мої учні</h2>
      <PeopleList
        empty="Поки немає учнів."
        people={(links ?? []).map((link) => ({
          key: link.id,
          person: link.student,
          note: link.status === 'Pending' ? 'запрошення очікує відповіді' : undefined,
          actions: (
            <>
              {link.status === 'Accepted' && (
                <button type="button" className={styles.linkButton} onClick={() => setAssignTo(link.student)}>
                  Призначити історію
                </button>
              )}
              {link.status === 'Accepted' && (
                <Link to={`/stats/${link.student.id}`} className={styles.linkButton}>
                  Статистика
                </Link>
              )}
              <button type="button" className={styles.linkButton} onClick={() => remove(link.id)}>
                {link.status === 'Pending' ? 'Скасувати' : 'Прибрати'}
              </button>
            </>
          ),
        }))}
      />
      {assignTo && <AssignDialog student={assignTo} onClose={() => setAssignTo(null)} onAssigned={onAssigned} />}
      <form className={styles.inviteRow} onSubmit={invite}>
        <input placeholder="Пошта або нік учня" required minLength={3} value={invitee} onChange={(e) => setInvitee(e.target.value)} />
        <button className="btn">Запросити</button>
      </form>
      <Status message={message} />
    </section>
  )
}

function GivenAssignmentsSection({ version }: { version: number }) {
  const [items, setItems] = useState<Assignment[] | null>(null)

  useEffect(() => {
    profileApi.givenAssignments().then(setItems).catch(() => setItems([]))
  }, [version])

  const remove = async (id: string) => {
    if (!window.confirm('Прибрати це завдання?')) return
    await profileApi.removeAssignment(id)
    setItems((list) => (list ?? []).filter((item) => item.id !== id))
  }

  if (!items || items.length === 0) return null

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Домашні завдання учням</h2>
      <AssignmentList assignments={items} viewer="teacher" onRemove={remove} />
    </section>
  )
}

function MyAssignmentsSection() {
  const [items, setItems] = useState<Assignment[] | null>(null)

  useEffect(() => {
    profileApi.myAssignments().then(setItems).catch(() => setItems([]))
  }, [])

  if (!items || items.length === 0) return null

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Мої домашні завдання</h2>
      <AssignmentList assignments={items} viewer="student" />
    </section>
  )
}

function FollowsSection() {
  const [authors, setAuthors] = useState<PublicUser[] | null>(null)

  useEffect(() => {
    profileApi.follows().then(setAuthors).catch(() => setAuthors([]))
  }, [])

  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Підписки</h2>
      <PeopleList
        empty="Ти ще ні на кого не підписаний(-а). Підпишись на автора, щоб бачити його нові історії."
        people={(authors ?? []).map((author) => ({
          key: author.id,
          person: author,
          href: `/authors/${author.username}`,
          actions: (
            <button
              type="button"
              className={styles.linkButton}
              onClick={async () => {
                await profileApi.unfollow(author.username)
                setAuthors((list) => (list ?? []).filter((a) => a.id !== author.id))
              }}
            >
              Відписатися
            </button>
          ),
        }))}
      />
    </section>
  )
}

function DeleteSection() {
  const { logout } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const [password, setPassword] = useState('')
  const [message, setMessage] = useState<Message>(null)

  const remove = async (event: FormEvent) => {
    event.preventDefault()
    if (!window.confirm('Видалити акаунт назавжди? Твої історії, словник і прогрес зникнуть. Це не можна скасувати.')) return
    try {
      await profileApi.deleteAccount(password)
      logout()
      navigate('/')
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <section className={`sticker ${styles.card} ${styles.danger}`}>
      <h2>Видалення акаунта</h2>
      {!open ? (
        <div className={styles.inlineActions}>
          <button type="button" className={styles.dangerButton} onClick={() => setOpen(true)}>
            Видалити акаунт…
          </button>
        </div>
      ) : (
        <form className={styles.inviteRow} onSubmit={remove}>
          <PasswordInput placeholder="Пароль для підтвердження" required value={password} onChange={(e) => setPassword(e.target.value)} />
          <button className={`btn ${styles.deleteButton}`}>Видалити назавжди</button>
        </form>
      )}
      <Status message={message} />
    </section>
  )
}

function BirthDateSection({ onChanged }: { onChanged: () => Promise<void> }) {
  const [value, setValue] = useState('')
  const [today] = useState(() => new Date().toISOString().slice(0, 10))
  const [message, setMessage] = useState<Message>(null)

  const save = async (event: FormEvent) => {
    event.preventDefault()
    if (!window.confirm('Дату народження вказують один раз – змінити її потім не можна. Зберегти?')) return
    try {
      await api('/profile', { method: 'PATCH', body: { birthDate: value } })
      await onChanged()
    } catch (caught) {
      setMessage({ ok: false, text: errorText(caught) })
    }
  }

  return (
    <section className={`sticker ${styles.card} ${styles.attention}`}>
      <h2>Дата народження</h2>
      <p className={styles.hint}>
        Поки її не вказано, бібліотека показує лише історії 6+. Дату ніхто не бачить, вона потрібна лише для вікових позначок.
      </p>
      <form className={styles.inviteRow} onSubmit={save}>
        <input type="date" required max={today} value={value} onChange={(e) => setValue(e.target.value)} />
        <button className="btn">Зберегти</button>
      </form>
      <Status message={message} />
    </section>
  )
}

function LevelHistory() {
  const [status, setStatus] = useState<PlacementStatus | null>(null)

  useEffect(() => {
    api<PlacementStatus>('/placement/status')
      .then(setStatus)
      .catch(() => setStatus(null))
  }, [])

  if (!status?.level) return null
  return (
    <div className={styles.levelHistory}>
      <p className={styles.hint}>
        {status.testedAt ? `Тест пройдено ${new Date(status.testedAt).toLocaleDateString('uk-UA')}. ` : ''}
        Після нього пройдено історій: {status.storiesSince} з {status.retestAfter}
        {status.due ? ' – саме час перевірити рівень знову.' : ' – після цього запропонуємо перевірити рівень знову.'}
      </p>
      {status.history.length > 1 && (
        <ul>
          {status.history.map((entry) => (
            <li key={entry.takenAt}>
              {new Date(entry.takenAt).toLocaleDateString('uk-UA')}: <b>{entry.previousLevel ? `${entry.previousLevel} → ${entry.level}` : entry.level}</b>{' '}
              <span className={styles.hint}>
                ({entry.correct} з {entry.total} правильно)
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function LevelSection({ user }: { user: User }) {
  return (
    <section className={`sticker ${styles.card}`}>
      <h2>Мій рівень і теми</h2>
      <p className={styles.levelLine}>
        Рівень англійської:{' '}
        {user.level ? <span className="level-badge">{user.level}</span> : <b>ще не визначено – пройди вступний тест</b>}
      </p>
      <LevelHistory />
      <div className={styles.topicChips}>
        {user.favoriteTopics.length === 0 ? (
          <span className={styles.hint}>Улюблені теми ще не обрано.</span>
        ) : (
          user.favoriteTopics.map((topic) => (
            <span key={topic} className={styles.topicChip}>
              {topic}
            </span>
          ))
        )}
      </div>
      <div className={styles.inlineActions}>
        <Link to="/welcome?step=test" className="btn">
          {user.level ? 'Пройти тест ще раз' : 'Пройти тест'}
        </Link>
        <Link to="/welcome?step=topics" className="btn btn-ghost">
          Змінити теми
        </Link>
        <Link to="/stats" className="btn btn-ghost">
          Моя статистика
        </Link>
      </div>
    </section>
  )
}

function WalletSection({ withStreak }: { withStreak: boolean }) {
  const wallet = useWallet(true)
  const [history, setHistory] = useState<WalletTransaction[] | null>(null)

  useEffect(() => {
    api<WalletTransaction[]>('/wallet/transactions').then(setHistory).catch(() => setHistory([]))
  }, [wallet?.balance])

  if (!wallet) return null

  return (
    <section id="wallet" className={`sticker ${styles.card}`}>
      <h2>{withStreak ? 'Кристали і серія' : 'Кристали'}</h2>
      <p className={styles.walletBalance}>
        На рахунку: <Crystals amount={wallet.balance} size={22} />
      </p>
      {withStreak && <StreakWeek wallet={wallet} />}
      {history && history.length > 0 && (
        <ul className={styles.history}>
          {history.map((item) => (
            <li key={item.id}>
              <span>
                {REASON_LABELS[item.reason]}
                {item.storyTitle && <small> · {item.storyTitle}</small>}
                {item.amount === 0 && <small> · денний ліміт вичерпано</small>}
              </span>
              <time dateTime={item.createdAt}>{new Date(item.createdAt).toLocaleDateString('uk-UA')}</time>
              <b className={item.amount >= 0 ? styles.plus : styles.minus}>
                {item.amount >= 0 ? '+' : '−'}
                {Math.abs(item.amount)}
              </b>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

export function ProfilePage() {
  const { user, refresh } = useAuth()
  const [assignmentsVersion, setAssignmentsVersion] = useState(0)
  if (!user) return null

  return (
    <div className={`page ${styles.page}`}>
      <AvatarSection user={user} onChanged={refresh} />
      {!user.birthDate && <BirthDateSection onChanged={refresh} />}
      {user.role === 'Student' && <LevelSection user={user} />}
      <WalletSection withStreak={user.role !== 'Admin'} />
      <NameSection key={`${user.displayName}-${user.nameVisibility}`} user={user} onChanged={refresh} />
      {user.role === 'Student' ? (
        <>
          <TeachersSection onChanged={refresh} />
          <MyAssignmentsSection />
        </>
      ) : (
        <>
          <StudentsSection onChanged={refresh} onAssigned={() => setAssignmentsVersion((v) => v + 1)} />
          <GivenAssignmentsSection version={assignmentsVersion} />
        </>
      )}
      <FollowsSection />
      <EmailSection user={user} onChanged={refresh} />
      <PasswordSection />
      <DeleteSection />
    </div>
  )
}
