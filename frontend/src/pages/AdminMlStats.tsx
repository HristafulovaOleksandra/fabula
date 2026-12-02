import { Fragment, useCallback, useEffect, useState } from 'react'
import { api, ApiError, tokenStore } from '../api/client'
import type { CefrLevel, GrammarStat, MlStats, MlTraining, NamedCount, ReviewLine, StoryMlDetail, StoryStatus } from '../api/types'
import { AGE_LABELS } from '../components/ageRating'
import { aboveTarget, aboveTitle, useCalibration } from './editor/certainty'
import styles from './AdminMlStats.module.css'

const STATUS_LABELS: Record<StoryStatus, string> = {
  Draft: 'Чернетки',
  PendingModeration: 'На перевірці',
  Published: 'Опубліковані',
  Blocked: 'Заблоковані',
}

const VERDICT_LABELS: Record<string, string> = { Ok: 'Без зауважень', Review: 'На перевірку', Blocked: 'Неприпустимі' }

const LEVELS: CefrLevel[] = ['A1', 'A2', 'B1', 'B2', 'C']
const ATTENTION_SHARE = 0.4

async function saveLabel(lineId: string, level: CefrLevel | null) {
  await api(`/admin/ml-stats/lines/${lineId}/level`, { method: 'PUT', body: { level } })
}

async function download(path: string, name: string) {
  const token = tokenStore.get()
  const response = await fetch(`/api${path}`, { headers: token ? { Authorization: `Bearer ${token}` } : {} })
  if (!response.ok) throw new ApiError(response.status, 'Не вдалося завантажити файл.')
  const url = URL.createObjectURL(await response.blob())
  const link = document.createElement('a')
  link.href = url
  link.download = name
  link.click()
  URL.revokeObjectURL(url)
}

function LabelPicker({ lineId, model, value, onSaved }: { lineId: string; model: CefrLevel | null; value: CefrLevel | null; onSaved: (level: CefrLevel | null) => void }) {
  const [current, setCurrent] = useState<CefrLevel | null>(value)
  const [busy, setBusy] = useState(false)
  const pick = async (level: CefrLevel | null) => {
    setBusy(true)
    try {
      await saveLabel(lineId, level)
      setCurrent(level)
      onSaved(level)
    } finally {
      setBusy(false)
    }
  }
  return (
    <span className={styles.picker} aria-label="Правильний рівень на думку адміна">
      {LEVELS.map((level) => (
        <button
          key={level}
          type="button"
          disabled={busy}
          className={`${current === level ? styles.pickOn : ''} ${model === level ? styles.pickModel : ''}`}
          title={model === level ? 'Так вважає модель' : undefined}
          onClick={() => pick(current === level ? null : level)}
        >
          {level}
        </button>
      ))}
    </span>
  )
}

function ReviewQueue({ onChange }: { onChange: () => void }) {
  const [lines, setLines] = useState<ReviewLine[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState<Set<string>>(new Set())

  useEffect(() => {
    api<ReviewLine[]>('/admin/ml-stats/review')
      .then(setLines)
      .catch((caught) => setError(caught instanceof ApiError ? caught.message : 'Не вдалося завантажити репліки.'))
  }, [])

  if (error) return <p className="error-text">{error}</p>
  if (!lines) return <p className={styles.muted}>Шукаємо репліки, у яких модель найменш упевнена…</p>
  if (lines.length === 0) return <p className={styles.muted}>Немає реплік для розмітки.</p>
  return (
    <table className={styles.lines}>
      <thead>
        <tr>
          <th>Репліка</th>
          <th>Історія</th>
          <th>Модель</th>
          <th>Правильний рівень</th>
        </tr>
      </thead>
      <tbody>
        {lines.map((line) => (
          <tr key={line.id} className={done.has(line.id) ? styles.labeled : undefined}>
            <td>
              {line.speaker ? <b>{line.speaker}: </b> : <i>Оповідь: </i>}
              {line.text}
            </td>
            <td className={styles.muted}>
              {line.storyTitle} ({line.storyLevel})
            </td>
            <td>
              {line.level} <span className={styles.muted}>· {line.score?.toFixed(2)} · до межі {line.margin.toFixed(2)}</span>
            </td>
            <td>
              <LabelPicker
                lineId={line.id}
                model={line.level}
                value={line.correctLevel}
                onSaved={(level) => {
                  setDone((current) => {
                    const next = new Set(current)
                    if (level) next.add(line.id)
                    else next.delete(line.id)
                    return next
                  })
                  onChange()
                }}
              />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function TrainingPanel({ training, reload }: { training: MlTraining; reload: () => void }) {
  const [showQueue, setShowQueue] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const { feedback, moderation } = training
  const progress = Math.min(1, feedback.labeled / feedback.goal)
  const save = (path: string, name: string) => download(path, name).catch((caught) => setError(caught instanceof Error ? caught.message : 'Помилка.'))
  const maxChecked = Math.max(1, ...training.weeks.map((week) => week.checked))
  return (
    <>
      <section className={`sticker ${styles.panel} ${styles.wide}`}>
        <h3>Дані для донавчання моделі рівня</h3>
        <p className={styles.note}>
          Адмін позначає правильний рівень реплік – так збирається власна розмітка Fabula. Коли її буде щонайменше {feedback.goal} реплік, пороги моделі можна
          перекалібрувати так само, як на етапі 5 (на 300 репліках DailyDialog), а пізніше – донавчити модель на ігрових діалогах.
        </p>
        <div className={styles.progress}>
          <span style={{ width: `${progress * 100}%` }} />
        </div>
        <p className={styles.note}>
          Розмічено {feedback.labeled} з {feedback.goal}.{' '}
          {feedback.labeled > 0 && (
            <>
              Модель збіглася з адміном у {percent(feedback.exact, feedback.labeled)}, помилилась не більше ніж на рівень у {percent(feedback.withinOne, feedback.labeled)}; завищила{' '}
              {feedback.modelHigher}, занизила {feedback.modelLower}.
            </>
          )}
        </p>
        {feedback.pairs.length > 0 && (
          <p className={styles.note}>
            Найчастіші розбіжності:{' '}
            {feedback.pairs
              .filter((pair) => pair.model !== pair.correct)
              .slice(0, 5)
              .map((pair) => `модель ${pair.model ?? '–'} → адмін ${pair.correct} (${pair.count})`)
              .join('; ') || 'немає'}
          </p>
        )}
        <div className={styles.actions}>
          <button type="button" className="btn" onClick={() => setShowQueue(!showQueue)}>
            {showQueue ? 'Сховати' : `Розмітити сумнівні репліки (${training.reviewCandidates})`}
          </button>
          <button type="button" className="btn btn-ghost" onClick={() => save('/admin/ml-stats/export/levels.csv', 'fabula_level_labels.csv')}>
            Завантажити розмітку (CSV)
          </button>
          <button type="button" className="btn btn-ghost" onClick={() => save('/admin/ml-stats/export/moderation.csv', 'fabula_moderation_decisions.csv')}>
            Завантажити рішення модерації (CSV)
          </button>
        </div>
        {error && <p className="error-text">{error}</p>}
        {showQueue && (
          <>
            <p className={styles.note}>
              Спершу показано репліки, чиє число найближче до межі сусіднього рівня, – там модель найчастіше помиляється, тож розмітка цих реплік найкорисніша. Натисни
              правильний рівень; повторне натискання знімає позначку. Пунктиром позначено рівень моделі.
            </p>
            <ReviewQueue onChange={reload} />
          </>
        )}
      </section>

      <section className={styles.grid}>
        <div className={`sticker ${styles.panel}`}>
          <h3>Модерація: де модель помиляється</h3>
          <p className={styles.note}>
            Рішень адміна по місцях: {moderation.decisions}. Вік як у моделі – {moderation.kept}, знижено – {moderation.lowered} (хибна тривога), підвищено –{' '}
            {moderation.raised} (модель недооцінила), заблоковано – {moderation.blocked}.
          </p>
          {moderation.reasons.length > 0 && (
            <table className={styles.stories}>
              <thead>
                <tr>
                  <th>Причина від моделі</th>
                  <th>Рішень</th>
                  <th>Знижено</th>
                  <th>Заблоковано</th>
                </tr>
              </thead>
              <tbody>
                {moderation.reasons.map((reason) => (
                  <tr key={reason.reason} className={reason.decisions >= 3 && reason.lowered / reason.decisions >= 0.5 ? styles.attention : undefined}>
                    <td>{reason.reason}</td>
                    <td>{reason.decisions}</td>
                    <td>{percent(reason.lowered, reason.decisions)}</td>
                    <td>{reason.blocked}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p className={styles.note}>Причини, які адмін здебільшого знижує (виділено), – кандидати на вищий поріг у ML-сервісі.</p>
        </div>
        <div className={`sticker ${styles.panel}`}>
          <h3>Слова, які автори залишають</h3>
          <p className={styles.note}>
            Модель вважає їх складними, але автори натискають «Залишити». Слово, яке залишають у багатьох історіях, – кандидат на нижчий рівень у словнику CEFR-J для
            Fabula.
          </p>
          {training.allowedWords.length === 0 ? (
            <p className={styles.muted}>Поки немає.</p>
          ) : (
            <p className={styles.wordCloud}>
              {training.allowedWords.map((word) => (
                <span key={word.word}>
                  {word.word} <b>{word.stories}</b>
                </span>
              ))}
            </p>
          )}
        </div>
        <div className={`sticker ${styles.panel}`}>
          <h3>Тиждень за тижнем</h3>
          <p className={styles.note}>Якщо частка складніших за рівень реплік чи середнє число моделі різко змінюється – варто перевірити нові історії вручну.</p>
          <ul className={`${styles.bars} ${styles.weekBars}`}>
            {training.weeks.map((week) => (
              <li key={week.week}>
                <span className={styles.barName}>{new Date(week.week).toLocaleDateString('uk-UA', { day: '2-digit', month: '2-digit' })}</span>
                <span className={styles.barTrack}>
                  <span className={styles.barFill} style={{ width: `${(week.checked / maxChecked) * 100}%` }} />
                </span>
                <b>{week.checked}</b>
                <span className={styles.muted}>
                  {week.checked > 0 ? `складніші ${percent(week.above, week.checked)}, s̄ ${week.meanScore?.toFixed(2)}` : ''}
                </span>
              </li>
            ))}
          </ul>
        </div>
      </section>
    </>
  )
}

function percent(part: number, whole: number) {
  return whole === 0 ? '–' : `${Math.round((part / whole) * 100)}%`
}

function Bars({ items, label }: { items: NamedCount[]; label?: (name: string) => string }) {
  const max = Math.max(1, ...items.map((item) => item.count))
  return (
    <ul className={styles.bars}>
      {items.map((item) => (
        <li key={item.name}>
          <span className={styles.barName}>{label ? label(item.name) : item.name}</span>
          <span className={styles.barTrack}>
            <span className={styles.barFill} style={{ width: `${(item.count / max) * 100}%` }} />
          </span>
          <b>{item.count}</b>
        </li>
      ))}
    </ul>
  )
}

function GrammarNames({ codes, names, story }: { codes: string[]; names: Map<string, string>; story: string[] }) {
  if (codes.length === 0) return <span className={styles.muted}>–</span>
  return (
    <span className={styles.grammarList}>
      {codes.map((code) => (
        <span key={code} className={story.includes(code) ? styles.grammarOwn : styles.grammarOther}>
          {names.get(code) ?? code}
        </span>
      ))}
    </span>
  )
}

function GrammarPanel({ stats }: { stats: MlStats }) {
  const rows = [...stats.grammar].sort((a: GrammarStat, b: GrammarStat) => b.lines - a.lines)
  const checked = stats.grammarCheckedLines
  return (
    <section className={`sticker ${styles.panel} ${styles.wide}`}>
      <h3>
        Граматика{' '}
        <span className={stats.grammarModelName ? styles.online : styles.offline}>({stats.grammarModelName ?? 'модель недоступна'})</span>
      </h3>
      <p className={styles.note}>
        Хоча б одну конструкцію модель знайшла у {stats.linesWithGrammar} з {checked} оцінених реплік ({percent(stats.linesWithGrammar, checked)}).
      </p>
      <table className={styles.stories}>
        <thead>
          <tr>
            <th>Конструкція</th>
            <th>Реплік</th>
            <th>Частка</th>
            <th>У звичайних діалогах</th>
            <th>Історій з тегом</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.code}>
              <td>{row.name}</td>
              <td>{row.lines}</td>
              <td>{percent(row.lines, checked)}</td>
              <td className={styles.muted}>{row.baseRate === null ? '–' : `${Math.round(row.baseRate * 100)}%`}</td>
              <td>{row.stories}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}

function StoryLines({ storyId, names }: { storyId: string; names: Map<string, string> }) {
  const calibration = useCalibration()
  const [detail, setDetail] = useState<StoryMlDetail | null>(null)

  useEffect(() => {
    api<StoryMlDetail>(`/admin/ml-stats/stories/${storyId}`)
      .then(setDetail)
      .catch(() => setDetail(null))
  }, [storyId])

  if (!detail) return <p className={styles.muted}>Завантажуємо репліки…</p>
  const target = detail.story.level
  return (
    <table className={styles.lines}>
      <thead>
        <tr>
          <th>Сцена</th>
          <th>Репліка</th>
          <th>Рівень</th>
          <th>Число моделі</th>
          <th>Граматика</th>
          <th>Правильний рівень</th>
        </tr>
      </thead>
      <tbody>
        {detail.lines.map((line) => {
          const above = aboveTarget(calibration, line.level, line.score, !line.speaker, target)
          return (
            <tr key={line.id}>
              <td className={styles.muted}>{line.sceneTitle}</td>
              <td>
                {line.speaker ? <b>{line.speaker}: </b> : <i>Оповідь: </i>}
                {line.text}
              </td>
              <td>
                {line.level ? (
                  <span
                    className={`${styles.level} ${above ? (above.kind === 'sure' ? styles.levelSure : styles.levelMaybe) : ''}`}
                    title={above ? aboveTitle(above, target) : undefined}
                  >
                    {line.level}
                  </span>
                ) : (
                  <span className={styles.muted}>{line.checkedAt ? 'коротка' : 'не оцінено'}</span>
                )}
              </td>
              <td className={styles.muted}>{line.score?.toFixed(2) ?? '–'}</td>
              <td>
                <GrammarNames codes={line.grammarTags} names={names} story={detail.story.grammarTags} />
              </td>
              <td>{line.level && <LabelPicker lineId={line.id} model={line.level} value={line.correctLevel} onSaved={() => undefined} />}</td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

export function AdminMlStats() {
  const [stats, setStats] = useState<MlStats | null>(null)
  const [training, setTraining] = useState<MlTraining | null>(null)
  const [openStory, setOpenStory] = useState<string | null>(null)
  const [onlyAttention, setOnlyAttention] = useState(false)

  const loadTraining = useCallback(() => {
    api<MlTraining>('/admin/ml-stats/training')
      .then(setTraining)
      .catch(() => setTraining(null))
  }, [])

  useEffect(() => {
    api<MlStats>('/admin/ml-stats')
      .then(setStats)
      .catch(() => setStats(null))
    loadTraining()
  }, [loadTraining])

  if (!stats) return <p>Завантажуємо статистику…</p>

  const flagged = stats.adminApproved + stats.adminRejected
  const above = stats.stories.reduce((sum, story) => sum + story.aboveLevel, 0)
  const names = new Map(stats.grammar.map((g) => [g.code, g.name]))
  const needsAttention = (story: MlStats['stories'][number]) =>
    story.status === 'Published' && story.ratedLines >= 3 && story.aboveLevel / story.ratedLines >= ATTENTION_SHARE
  const attention = stats.stories.filter(needsAttention)
  const shownStories = onlyAttention ? attention : stats.stories

  return (
    <div className={styles.page}>
      <section className={styles.tiles}>
        <div className="sticker">
          <b className={stats.modelName ? styles.online : styles.offline}>{stats.modelName ?? 'недоступний'}</b>
          <span>ML-сервіс</span>
        </div>
        <div className="sticker">
          <b>
            {stats.ratedLines} / {stats.totalLines}
          </b>
          <span>реплік оцінено (коротких {stats.shortLines}, чекають {stats.uncheckedLines})</span>
        </div>
        <div className="sticker">
          <b>{percent(above, stats.ratedLines)}</b>
          <span>оцінених реплік складніші за рівень своєї історії</span>
        </div>
        <div className="sticker">
          <b>{stats.openItems}</b>
          <span>рішень чекають у черзі</span>
        </div>
      </section>

      <section className={styles.grid}>
        <div className={`sticker ${styles.panel}`}>
          <h3>Рівні реплік за моделлю CEFR</h3>
          <Bars items={stats.levels} />
        </div>
        <div className={`sticker ${styles.panel}`}>
          <h3>Оцінено реплік за 14 днів</h3>
          <Bars items={stats.checkedPerDay} label={(name) => new Date(name).toLocaleDateString('uk-UA', { day: 'numeric', month: 'short' })} />
        </div>
        <div className={`sticker ${styles.panel}`}>
          <h3>Вікові позначки історій</h3>
          <Bars items={stats.storyAges} label={(name) => AGE_LABELS[name as keyof typeof AGE_LABELS]} />
          <h3>Статуси історій</h3>
          <Bars items={stats.storyStatuses} label={(name) => STATUS_LABELS[name as StoryStatus]} />
        </div>
        <div className={`sticker ${styles.panel}`}>
          <h3>Модерація</h3>
          <Bars items={stats.imageVerdicts} label={(name) => `Картинки: ${VERDICT_LABELS[name]}`} />
          <p className={styles.note}>
            Рішення адміна щодо позначеного моделлю: відхилено {stats.adminRejected}, схвалено {stats.adminApproved}
            {flagged > 0 && <> – модель помилилась у {percent(stats.adminApproved, flagged)} випадків</>}. Автор сам виправив: {stats.autoResolved}.
          </p>
        </div>
      </section>

      {attention.length > 0 && (
        <section className={`sticker ${styles.panel} ${styles.wide} ${styles.attentionPanel}`}>
          <h3>Потребує уваги</h3>
          <p className={styles.note}>
            У {attention.length} опублікованих історіях щонайменше {Math.round(ATTENTION_SHARE * 100)}% реплік складніші за заявлений рівень: або рівень історії
            вказано неправильно, або автор не реагує на підказки. Відкрий історію в таблиці нижче й розміть кілька реплік – це покаже, чия правда.
          </p>
          <p className={styles.wordCloud}>
            {attention.map((story) => (
              <button
                key={story.id}
                type="button"
                className={styles.linkButton}
                onClick={() => {
                  setOnlyAttention(true)
                  setOpenStory(story.id)
                }}
              >
                {story.title} ({story.level}, {percent(story.aboveLevel, story.ratedLines)})
              </button>
            ))}
          </p>
        </section>
      )}

      {training && <TrainingPanel training={training} reload={loadTraining} />}

      <GrammarPanel stats={stats} />

      <section className={`sticker ${styles.panel} ${styles.wide}`}>
        <h3>Історії</h3>
        <label className={styles.filter}>
          <input type="checkbox" checked={onlyAttention} onChange={(e) => setOnlyAttention(e.target.checked)} />
          Лише ті, що потребують уваги
        </label>
        <table className={styles.stories}>
          <thead>
            <tr>
              <th>Історія</th>
              <th>Рівень</th>
              <th>Вік</th>
              <th>Статус</th>
              <th>Оцінено</th>
              <th>Складніші</th>
              <th>Граматика історії</th>
            </tr>
          </thead>
          <tbody>
            {shownStories.map((story) => (
              <Fragment key={story.id}>
                <tr className={`${styles.storyRow} ${needsAttention(story) ? styles.attention : ''}`} onClick={() => setOpenStory(openStory === story.id ? null : story.id)}>
                  <td>
                    <b>{story.title}</b> <span className={styles.muted}>· {story.authorUsername}</span>
                  </td>
                  <td>{story.level}</td>
                  <td>{AGE_LABELS[story.ageRating]}</td>
                  <td>{STATUS_LABELS[story.status]}</td>
                  <td>
                    {story.ratedLines}/{story.totalLines}
                  </td>
                  <td>{percent(story.aboveLevel, story.ratedLines)}</td>
                  <td>
                    {story.grammarTags.length === 0 ? (
                      <span className={styles.muted}>–</span>
                    ) : (
                      <>
                        <GrammarNames codes={story.grammarTags} names={names} story={story.grammarTags} />{' '}
                        <span className={styles.muted}>
                          у {story.grammarLines} з {story.ratedLines + story.shortLines} реплік
                        </span>
                      </>
                    )}
                  </td>
                </tr>
                {openStory === story.id && (
                  <tr>
                    <td colSpan={7}>
                      <StoryLines storyId={story.id} names={names} />
                    </td>
                  </tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  )
}
