import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api } from '../api/client'
import { DEFAULT_STORY_TITLE, errorText, studio } from '../api/studio'
import type { AdminOverview, Assignment, PlacementStatus, QueueItem, RecentStory, StudioOverview, StudioStory, User } from '../api/types'
import { profileApi } from '../api/profile'
import { useWallet } from '../api/wallet'
import { formatDue } from '../components/assignmentFormat'
import { StateBadge } from '../components/Assignments'
import { Mascot } from '../components/Brand'
import { CompletedBadge, StoryCard, StoryGrid } from '../components/StoryCard'
import { StreakWeek } from '../components/StreakWeek'
import { isPrivatePublished, storyStatusLabel } from '../components/storyStatus'
import styles from './HomePage.module.css'

function LevelCheckCard() {
  const [status, setStatus] = useState<PlacementStatus | null>(null)

  useEffect(() => {
    api<PlacementStatus>('/placement/status')
      .then(setStatus)
      .catch(() => setStatus(null))
  }, [])

  if (!status?.due) return null
  return (
    <section className={`sticker ${styles.onboarding}`}>
      <Mascot mood="thinking" size={90} />
      <div>
        <h2>Час перевірити рівень</h2>
        <p>
          Від останнього тесту ти пройшов(-ла) {status.storiesSince} історій. Можливо, твій рівень {status.level} уже підріс — короткий тест покаже, і добірка «Для
          тебе» підлаштується.
        </p>
      </div>
      <Link to="/welcome?step=test" className="btn">
        Пройти тест
      </Link>
    </section>
  )
}

function lastPlayed(value: string) {
  const startOfDay = (date: Date) => new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
  const days = Math.round((startOfDay(new Date()) - startOfDay(new Date(value))) / 86_400_000)
  if (days <= 0) return 'сьогодні'
  if (days === 1) return 'вчора'
  return new Date(value).toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' })
}

function RecentReading({ hideWhenEmpty = false }: { hideWhenEmpty?: boolean }) {
  const [recent, setRecent] = useState<RecentStory[] | null>(null)

  useEffect(() => {
    api<RecentStory[]>('/play/recent')
      .then(setRecent)
      .catch(() => setRecent([]))
  }, [])

  if (hideWhenEmpty && recent !== null && recent.length === 0) return null

  return (
    <section className={styles.section}>
      <h2>Нещодавно ти читав(-ла)</h2>
      {recent === null ? (
        <p>Завантажуємо…</p>
      ) : recent.length === 0 ? (
        <div className={`sticker ${styles.empty}`}>
          <Mascot mood="thinking" size={110} />
          <p>
            Тут поки немає історій. Обери першу в <Link to="/library">бібліотеці</Link>.
          </p>
        </div>
      ) : (
        <StoryGrid>
          {recent.map((item) => (
            <StoryCard
              key={item.story.id}
              story={item.story}
              to={`/stories/${item.story.id}`}
              badge={item.completed ? <CompletedBadge /> : undefined}
              footer={`Востаннє ${lastPlayed(item.lastPlayedAt)}`}
            />
          ))}
        </StoryGrid>
      )}
    </section>
  )
}

function Homework() {
  const [items, setItems] = useState<Assignment[]>([])

  useEffect(() => {
    profileApi
      .myAssignments()
      .then((list) => setItems(list.filter((item) => item.state !== 'Done')))
      .catch(() => setItems([]))
  }, [])

  if (items.length === 0) return null

  return (
    <section className={styles.section}>
      <h2>Домашні завдання</h2>
      <StoryGrid>
        {items.map((item) => (
          <StoryCard
            key={item.id}
            story={item.story}
            to={`/stories/${item.story.id}`}
            badge={<StateBadge state={item.state} />}
            footer={`від ${item.teacher.username} · ${formatDue(item.dueDate)}`}
          />
        ))}
      </StoryGrid>
    </section>
  )
}

function StreakBox() {
  const wallet = useWallet(true)
  return <div className={`sticker ${styles.streakBox}`}>{wallet ? <StreakWeek wallet={wallet} /> : <p>Завантажуємо серію…</p>}</div>
}

export function StudentHome({ user }: { user: User }) {
  const wallet = useWallet(true)
  const playedToday = wallet?.streak.playedToday ?? false

  return (
    <div className="page">
      <section className={styles.dashboard}>
        <div className={`sticker ${styles.greeting}`}>
          <Mascot mood={playedToday ? 'celebrate' : 'happy'} size={150} className={styles.greetingCat} />
          <div>
            <h1>Привіт, {user.username}!</h1>
            <p className={styles.lead}>
              {playedToday
                ? 'Сьогодні ти вже читав(-ла). Можеш узяти ще одну історію — просто для задоволення.'
                : 'Одна коротка історія — і вогник сьогоднішнього дня загориться.'}
            </p>
            <Link to="/library" className="btn">
              До бібліотеки
            </Link>
          </div>
        </div>
        <StreakBox />
      </section>
      {(!user.level || user.favoriteTopics.length === 0) && (
        <section className={`sticker ${styles.onboarding}`}>
          <Mascot mood="thinking" size={90} />
          <div>
            <h2>Познайомимось?</h2>
            <p>
              {user.favoriteTopics.length === 0
                ? 'Обери улюблені теми і пройди короткий тест — так добірка «Для тебе» підбере історії саме твого рівня.'
                : 'Пройди короткий тест рівня — так добірка «Для тебе» підбере історії саме твого рівня.'}
            </p>
          </div>
          <Link to="/welcome" className="btn">
            Почати
          </Link>
        </section>
      )}
      {user.level && user.favoriteTopics.length > 0 && <LevelCheckCard />}
      <Homework />
      <RecentReading />
    </div>
  )
}

function levelSummary(item: StudioStory) {
  if (item.totalLines === 0) return 'Ще немає реплік'
  if (item.uncheckedLines > 0) return `Модель ще оцінює ${item.uncheckedLines} з ${item.totalLines} реплік`
  if (item.hardLines === 0) return `Усі репліки (${item.totalLines}) відповідають рівню ${item.story.level}`
  return `${item.hardLines} з ${item.totalLines} реплік складніші за ${item.story.level}`
}

export function AuthorHome({ user }: { user: User }) {
  const navigate = useNavigate()
  const [overview, setOverview] = useState<StudioOverview | null>(null)
  const [creating, setCreating] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api<StudioOverview>('/studio/overview')
      .then(setOverview)
      .catch(() => setError('Не вдалося завантажити твої історії.'))
  }, [])

  const create = async () => {
    setCreating(true)
    try {
      const story = await studio.createStory(DEFAULT_STORY_TITLE)
      navigate(`/studio/stories/${story.id}`)
    } catch (caught) {
      setError(errorText(caught))
      setCreating(false)
    }
  }

  return (
    <div className="page">
      <section className={styles.dashboard}>
        <div className={`sticker ${styles.greeting}`}>
          <Mascot mood="happy" size={150} className={styles.greetingCat} />
          <div>
            <h1>Привіт, {user.username}!</h1>
            <p className={styles.lead}>Тут твої історії, учні й читачі. Модель підкаже, де текст складніший за рівень історії.</p>
            <div className={styles.actions}>
              <button type="button" className="btn" onClick={create} disabled={creating}>
                + Нова історія
              </button>
              <Link to="/studio" className="btn btn-ghost">
                Мої історії
              </Link>
            </div>
          </div>
        </div>
        <StreakBox />
      </section>

      {error && <p className="error-text">{error}</p>}

      {overview && (
        <>
          <section className={styles.section}>
            <h2>Продовжити роботу</h2>
            {overview.recentStories.length === 0 ? (
              <div className={`sticker ${styles.empty}`}>
                <Mascot mood="thinking" size={110} />
                <p>У тебе ще немає історій. Натисни «Нова історія», щоб почати.</p>
              </div>
            ) : (
              <StoryGrid>
                {overview.recentStories.map((item) => (
                  <StoryCard
                    key={item.story.id}
                    story={item.story}
                    to={`/studio/stories/${item.story.id}`}
                    badge={
                      <span className={`${styles.status} ${item.story.status === 'Published' && !isPrivatePublished(item.story) ? styles.statusDone : ''}`}>
                        {storyStatusLabel(item.story)}
                      </span>
                    }
                    footer={
                      <span className={item.hardLines > 0 && item.uncheckedLines === 0 ? styles.warning : undefined}>{levelSummary(item)}</span>
                    }
                  />
                ))}
              </StoryGrid>
            )}
          </section>

          <section className={styles.section}>
            <h2>Учні й читачі</h2>
            <div className={styles.counters}>
              <div className="sticker">
                <b>{overview.storyCount}</b>
                <span>
                  історій: {overview.publishedCount} опубліковано, {overview.draftCount} чернеток
                </span>
              </div>
              <div className="sticker">
                <b>{overview.studentCount}</b>
                <span>учнів</span>
              </div>
              <div className="sticker">
                <b>{overview.pendingInvitationCount}</b>
                <span>запрошень чекають відповіді</span>
              </div>
              <div className="sticker">
                <b>{overview.followerCount}</b>
                <span>підписників</span>
              </div>
            </div>
            <Link to="/profile" className={styles.more}>
              Запросити учнів або переглянути список — у профілі
            </Link>
          </section>
        </>
      )}

      <RecentReading hideWhenEmpty />
    </div>
  )
}

function queueKind(item: QueueItem) {
  if (item.tag) return 'Новий тег'
  return item.status === 'Appealed' ? 'Оскарження' : 'Історія на перевірці'
}

export function AdminHome({ user }: { user: User }) {
  const [overview, setOverview] = useState<AdminOverview | null>(null)
  const [queue, setQueue] = useState<QueueItem[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api<AdminOverview>('/admin/overview')
      .then(setOverview)
      .catch(() => setError('Не вдалося завантажити статистику.'))
    api<QueueItem[]>('/admin/queue')
      .then(setQueue)
      .catch(() => setQueue([]))
  }, [])

  return (
    <div className="page">
      <section className={`sticker ${styles.greeting} ${styles.adminGreeting}`}>
        <Mascot mood="happy" size={130} className={styles.greetingCat} />
        <div>
          <h1>Привіт, {user.username}!</h1>
          <p className={styles.lead}>Що відбувається на платформі і що чекає на твоє рішення.</p>
          <div className={styles.actions}>
            <Link to="/admin" className="btn">
              Адмін панель
            </Link>
            <Link to="/studio" className="btn btn-ghost">
              Мої історії
            </Link>
          </div>
        </div>
      </section>

      {error && <p className="error-text">{error}</p>}

      {overview && (
        <section className={styles.section}>
          <h2>Статистика</h2>
          <div className={styles.counters}>
            <div className="sticker">
              <b>{overview.users}</b>
              <span>
                користувачі · учні: {overview.students}, автори: {overview.authors}, адміни: {overview.admins}
              </span>
            </div>
            <div className="sticker">
              <b>+{overview.newUsersWeek}</b>
              <span>нові користувачі за 7 днів{overview.blockedUsers > 0 && ` · заблоковані: ${overview.blockedUsers}`}</span>
            </div>
            <div className="sticker">
              <b>{overview.publishedStories}</b>
              <span>опубліковані історії · чернетки: {overview.draftStories}</span>
            </div>
            <div className="sticker">
              <b>{overview.finishedWeek}</b>
              <span>проходження за 7 днів · усього: {overview.finishedTotal}</span>
            </div>
          </div>
        </section>
      )}

      {queue && (
        <section className={styles.section}>
          <h2>Запити на розгляд{queue.length > 0 && ` · ${queue.length}`}</h2>
          {queue.length === 0 ? (
            <div className={`sticker ${styles.empty}`}>
              <Mascot mood="detective" size={90} />
              <p>Черга порожня — усе розглянуто.</p>
            </div>
          ) : (
            <div className={`sticker ${styles.withCat}`}>
              <Mascot mood="detective" size={90} className={styles.sideCat} />
              <div>
                <ul className={styles.requests}>
                  {queue.slice(0, 5).map((item) => (
                    <li key={item.id} className="sticker">
                      <span className={`${styles.requestKind} ${item.status === 'Appealed' ? styles.requestAppeal : ''}`}>{queueKind(item)}</span>
                      <b>{item.story?.title ?? item.tag?.name}</b>
                      <span className={styles.requestReason}>{item.reason}</span>
                    </li>
                  ))}
                </ul>
                <Link to="/admin" className={styles.more}>
                  {queue.length > 5 ? `Усі ${queue.length} запитів — в Адмін панелі` : 'Розглянути в Адмін панелі'}
                </Link>
              </div>
            </div>
          )}
        </section>
      )}

      {overview && (
        <section className={styles.section}>
          <h2>Популярні історії</h2>
          {overview.popular.length === 0 ? (
            <div className={`sticker ${styles.empty}`}>
              <Mascot mood="thinking" size={90} />
              <p>Історії ще ніхто не пройшов до кінця.</p>
            </div>
          ) : (
            <StoryGrid>
              {overview.popular.map((item) => (
                <StoryCard key={item.story.id} story={item.story} to={`/stories/${item.story.id}`} footer={`Пройшли до кінця: ${item.readers}`} />
              ))}
            </StoryGrid>
          )}
        </section>
      )}
    </div>
  )
}
