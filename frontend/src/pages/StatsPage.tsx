import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/client'
import type { StatsPeriod, StudentStats } from '../api/types'
import { pluralUk } from '../api/wallet'
import { formatDuration } from '../components/assignmentFormat'
import { ratioText } from './statsFormat'
import styles from './StatsPage.module.css'

const PERIODS: { value: StatsPeriod; label: string }[] = [
  { value: 'Month', label: 'За місяць' },
  { value: 'All', label: 'За весь час' },
]

function Tile({ value, label }: { value: string | number; label: string }) {
  return (
    <div className={`sticker ${styles.tile}`}>
      <b>{value}</b>
      <span>{label}</span>
    </div>
  )
}

export function StatsPage() {
  const { studentId } = useParams()
  const [period, setPeriod] = useState<StatsPeriod>('Month')
  const [stats, setStats] = useState<StudentStats | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const path = studentId ? `/stats/students/${studentId}` : '/stats'
    setError(null)
    api<StudentStats>(`${path}?period=${period}`)
      .then(setStats)
      .catch(() => setError(studentId ? 'Статистика доступна лише для твоїх учнів.' : 'Не вдалося завантажити статистику.'))
  }, [studentId, period])

  return (
    <div className={`page ${styles.page}`}>
      <div className={styles.header}>
        <div>
          <h1>{studentId ? `Статистика учня ${stats?.username ?? ''}` : 'Моя статистика'}</h1>
          <p className={styles.lead}>{period === 'Month' ? 'Останні 30 днів' : 'Від початку навчання на Fabula'}</p>
        </div>
        <div className={styles.tabs} role="tablist">
          {PERIODS.map((item) => (
            <button
              key={item.value}
              type="button"
              role="tab"
              aria-selected={period === item.value}
              className={period === item.value ? styles.active : ''}
              onClick={() => setPeriod(item.value)}
            >
              {item.label}
            </button>
          ))}
        </div>
      </div>

      {error && <p className="error-text">{error}</p>}
      {!stats && !error && <p>Завантаження…</p>}
      {stats && !error && (
        <>
          <h2 className={styles.groupTitle}>Історії</h2>
          <div className={styles.tiles}>
            <Tile value={stats.storiesCompleted} label={`${pluralUk(stats.storiesCompleted, 'історію', 'історії', 'історій')} пройдено до кінця`} />
            <Tile value={stats.attempts} label={`${pluralUk(stats.attempts, 'спроба', 'спроби', 'спроб')} загалом`} />
            <Tile value={stats.averageSeconds === null ? '–' : formatDuration(stats.averageSeconds)} label="у середньому на історію" />
            <Tile value={ratioText(stats.understandingCorrect, stats.understandingTotal)} label="правильних виборів на розуміння" />
          </div>

          <h2 className={styles.groupTitle}>Слова</h2>
          <div className={styles.tiles}>
            <Tile value={stats.wordsAdded} label={`${pluralUk(stats.wordsAdded, 'нове слово', 'нові слова', 'нових слів')} у словнику`} />
            <Tile value={stats.wordsLearned} label={pluralUk(stats.wordsLearned, 'слово вивчено', 'слова вивчено', 'слів вивчено')} />
            <Tile value={ratioText(stats.quizCorrect, stats.quizAnswers)} label="правильних відповідей у тесті словника" />
            <Tile value={stats.wordsInDictionary} label="слів у словнику зараз" />
          </div>

          <h2 className={styles.groupTitle}>Регулярність</h2>
          <div className={styles.tiles}>
            <Tile value={stats.activeDays} label={`${pluralUk(stats.activeDays, 'день', 'дні', 'днів')} з виконаною щоденною ціллю`} />
            <Tile value={stats.currentStreak} label={`${pluralUk(stats.currentStreak, 'день', 'дні', 'днів')} у поточній серії`} />
            <Tile value={stats.longestStreak} label={`${pluralUk(stats.longestStreak, 'день', 'дні', 'днів')} – найдовша серія`} />
          </div>

          <section className={`sticker ${styles.storiesCard}`}>
            <h2>Пройдені історії</h2>
            {stats.stories.length === 0 ? (
              <p className={styles.hint}>За цей час не пройдено жодної історії.</p>
            ) : (
              <>
                <ul className={styles.stories}>
                  {stats.stories.map((story) => (
                    <li key={story.storyId} className={story.hard ? styles.hardRow : ''}>
                      <div className={styles.storyHead}>
                        <span className="level-badge">{story.level}</span>
                        <Link to={`/stories/${story.storyId}`}>{story.title}</Link>
                        {story.hard && <span className={styles.hardBadge}>важкувато</span>}
                      </div>
                      <div className={styles.storyMeta}>
                        <span>{new Date(story.finishedAt).toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' })}</span>
                        <span>{formatDuration(story.seconds)}</span>
                        <span>
                          нових слів: <b>{story.newWords}</b>, вивчено: <b>{story.learnedWords}</b>
                        </span>
                        {story.understandingTotal > 0 && (
                          <span>
                            розуміння:{' '}
                            <b>
                              {story.understandingCorrect} / {story.understandingTotal}
                            </b>
                          </span>
                        )}
                      </div>
                    </li>
                  ))}
                </ul>
                <p className={styles.hint}>
                  «Важкувато» – за історію в словник додано {stats.hardWordsThreshold} або більше нових слів: можливо, рівень поки зависокий.
                </p>
              </>
            )}
          </section>
        </>
      )}
    </div>
  )
}
