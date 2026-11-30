import { useState } from 'react'
import { isRule } from '../../api/studio'
import type { CefrLevel, StoryDetail } from '../../api/types'
import { aboveTarget, aboveTitle, useCalibration } from './certainty'
import { MAX_GRAMMAR_TAGS, MIN_GRAMMAR_LINES, grammarName, grammarUsage, useGrammarCatalog, type GrammarPlace } from './grammar'
import { LEVEL_ORDER, prefetchAnalyses, useLineAnalysis } from './lineAnalysis'
import { ModerationSummary } from './ModerationSummary'
import { storyIssues } from './storyIssues'
import styles from './Editor.module.css'

function LevelSummary({ story, onOpenScene }: { story: StoryDetail; onOpenScene: (sceneId: string) => void }) {
  const calibration = useCalibration()
  const lines = story.scenes.flatMap((scene) => scene.lines.filter((line) => !isRule(line)).map((line) => ({ scene, line })))
  const checked = lines.filter(({ line }) => line.levelChecked)
  const rated = checked
    .filter(({ line }) => line.level !== null)
    .map((item) => ({ ...item, above: aboveTarget(calibration, item.line.level, item.line.levelScore, !item.line.speaker, story.level) }))
  const short = checked.length - rated.length
  const pending = lines.length - checked.length
  const above = rated
    .filter((item) => item.above !== null)
    .sort((a, b) => (a.above?.kind === b.above?.kind ? 0 : a.above?.kind === 'sure' ? -1 : 1))
  const sure = above.filter((item) => item.above?.kind === 'sure').length
  const maybe = above.length - sure
  const share = checked.length === 0 ? 0 : Math.round((above.length / checked.length) * 100)
  const counts = LEVEL_ORDER.map((level) => {
    const atLevel = rated.filter(({ line }) => line.level === level)
    return {
      level,
      count: atLevel.length,
      sure: atLevel.filter((item) => item.above?.kind === 'sure').length,
      maybe: atLevel.filter((item) => item.above?.kind === 'maybe').length,
    }
  })
  const max = Math.max(1, ...counts.map((c) => c.count))

  return (
    <section className={styles.fieldset}>
      <h3>Рівень реплік за ML-моделлю</h3>
      {rated.length === 0 ? (
        <p className={styles.hint}>Ще немає оцінених реплік.</p>
      ) : (
        <>
          <p className={styles.levelVerdict}>
            Складніших за <b>{story.level}</b>: <b className={share > 0 ? styles.verdictBad : undefined}>{above.length}</b> з {checked.length} реплік
            історії ({share}%)
            {above.length > 0 && (
              <>
                {' '}
                — <span className={styles.sureText}>точно: {sure}</span>, <span className={styles.maybeText}>можливо: {maybe}</span>
              </>
            )}
            .
          </p>
          <div className={styles.levelBars}>
            {counts.map(({ level, count, sure: sureCount, maybe: maybeCount }) => {
              const plain = count - sureCount - maybeCount
              return (
                <div key={level} className={styles.levelBar}>
                  <span className={styles.levelBarTrack}>
                    <span className={styles.levelBarStack} style={{ height: `${(count / max) * 100}%` }}>
                      {sureCount > 0 && <span className={styles.levelBarAbove} style={{ flexGrow: sureCount }} />}
                      {maybeCount > 0 && <span className={styles.levelBarMaybe} style={{ flexGrow: maybeCount }} />}
                      {plain > 0 && <span className={styles.levelBarFill} style={{ flexGrow: plain }} />}
                    </span>
                  </span>
                  <b>{count}</b>
                  <span>{level}</span>
                </div>
              )
            })}
          </div>
          {above.length > 0 && (
            <p className={styles.legend}>
              <span className={styles.legendSure} /> модель права в 80% і більше таких випадків
              <span className={styles.legendMaybe} /> менше 80% — варто перечитати самому
            </p>
          )}
          {short > 0 && (
            <p className={styles.hint}>
              Коротких реплік (1–2 слова): {short} — модель їх не оцінює, у статистиці вони рахуються як нескладні.
            </p>
          )}
          {pending > 0 && <p className={styles.hint}>Ще оцінюються: {pending}. Онови сторінку за хвилину.</p>}
          {above.length > 0 && (
            <ul className={styles.aboveList}>
              {above.map(({ scene, line, above: mark }) => (
                <li key={line.id ?? `${scene.id}-${line.text}`}>
                  <span
                    className={`${styles.levelBadge} ${mark?.kind === 'maybe' ? styles.levelMaybe : styles.levelAbove}`}
                    title={mark ? `Рівень за моделлю: ${line.level} – ${aboveTitle(mark, story.level)}` : undefined}
                  >
                    {line.level}
                  </span>
                  <button type="button" className={styles.linkButton} onClick={() => onOpenScene(scene.id)}>
                    {scene.title}
                  </button>
                  <span className={styles.aboveText}>{line.text}</span>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </section>
  )
}

function GrammarLineText({ text, code, level, narration }: { text: string; code: string; level: CefrLevel; narration: boolean }) {
  const state = useLineAnalysis(text, level, narration)
  const offset = text.length - text.trimStart().length
  const spans =
    state.status === 'ready'
      ? (state.analysis.grammar ?? [])
          .filter((hit) => hit.tag === code)
          .flatMap((hit) => hit.spans.map((span) => ({ start: span.start + offset, end: span.end + offset })))
          .sort((a, b) => a.start - b.start)
      : []
  const parts: { text: string; mark: boolean }[] = []
  let cursor = 0
  spans.forEach(({ start, end }) => {
    if (start < cursor || end > text.length) return
    if (start > cursor) parts.push({ text: text.slice(cursor, start), mark: false })
    parts.push({ text: text.slice(start, end), mark: true })
    cursor = end
  })
  if (cursor < text.length) parts.push({ text: text.slice(cursor), mark: false })
  return (
    <span className={styles.aboveText}>
      {parts.map((part, index) =>
        part.mark ? (
          <mark key={index} className={styles.grammarPlaceMark}>
            {part.text}
          </mark>
        ) : (
          <span key={index}>{part.text}</span>
        ),
      )}
    </span>
  )
}

function GrammarPlaces({ places, code, level, onOpenScene }: { places: GrammarPlace[]; code: string; level: CefrLevel; onOpenScene: (sceneId: string) => void }) {
  const [open, setOpen] = useState(false)
  if (places.length === 0) return null
  const toggle = (opened: boolean) => {
    setOpen(opened)
    if (opened) {
      prefetchAnalyses(
        places.map(({ line }) => ({ text: line.text, narration: !line.speaker })),
        level,
      ).catch(() => undefined)
    }
  }
  return (
    <details className={styles.grammarPlaces} onToggle={(event) => toggle(event.currentTarget.open)}>
      <summary>Де саме</summary>
      {open && (
        <ul className={styles.aboveList}>
          {places.map(({ scene, line }, index) => (
            <li key={line.id ?? `${scene.id}-${index}`}>
              <button type="button" className={styles.linkButton} onClick={() => onOpenScene(scene.id)}>
                {scene.title}
              </button>
              <GrammarLineText text={line.text} code={code} level={level} narration={!line.speaker} />
            </li>
          ))}
        </ul>
      )}
    </details>
  )
}

function GrammarSummary({
  story,
  onOpenScene,
  onAddTag,
}: {
  story: StoryDetail
  onOpenScene: (sceneId: string) => void
  onAddTag: (tagId: number) => Promise<void>
}) {
  const catalog = useGrammarCatalog()
  const [adding, setAdding] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  if (!catalog) return null
  const { checked, used, suggestions } = grammarUsage(story, catalog.baseRates)
  const total = story.scenes.reduce((sum, scene) => sum + scene.lines.filter((line) => !isRule(line)).length, 0)
  const full = used.length >= MAX_GRAMMAR_TAGS

  const add = async (code: string) => {
    const tag = catalog.tags.find((t) => t.code === code)
    if (!tag) return
    setAdding(code)
    setError(null)
    try {
      await onAddTag(tag.id)
    } catch {
      setError('Не вдалося додати тег. Спробуй ще раз.')
    } finally {
      setAdding(null)
    }
  }

  return (
    <section className={styles.fieldset}>
      <h3>Граматика історії</h3>
      {used.length === 0 && <p className={styles.hint}>Граматичних тегів ще немає — їх можна обрати в «Про історію».</p>}
      {used.length > 0 && (
        <ul className={styles.grammarUsage}>
          {used.map(({ code, places }) => (
            <li key={code}>
              <span className={`${styles.grammarTagChip} ${styles.grammarFound}`}>{grammarName(catalog, code)}</span>
              <span>
                у <b>{places.length}</b> з {checked} реплік
              </span>
              {places.length < MIN_GRAMMAR_LINES && <span className={styles.grammarWarn}>Замало — додай ще кілька реплік з цією граматикою.</span>}
              <GrammarPlaces places={places} code={code} level={story.level} onOpenScene={onOpenScene} />
            </li>
          ))}
        </ul>
      )}
      {suggestions.length > 0 && (
        <>
          <h4 className={styles.grammarSubtitle}>Можна додати тег</h4>
          <p className={styles.hint}>Модель часто бачить у репліках граматику, якої немає в тегах історії.</p>
          <ul className={styles.grammarUsage}>
            {suggestions.map(({ code, places, baseRate }) => (
              <li key={code}>
                <span className={`${styles.grammarTagChip} ${styles.grammarMissing}`}>{grammarName(catalog, code)}</span>
                <span>
                  у <b>{places.length}</b> з {checked} реплік (у звичайних діалогах — близько {Math.round(baseRate * 100)}%)
                </span>
                <button
                  type="button"
                  className={styles.keepWord}
                  disabled={full || adding !== null}
                  title={full ? `У історії вже ${MAX_GRAMMAR_TAGS} граматичні теги` : undefined}
                  onClick={() => add(code)}
                >
                  {adding === code ? 'Додаю…' : 'Додати тег'}
                </button>
                <GrammarPlaces places={places} code={code} level={story.level} onOpenScene={onOpenScene} />
              </li>
            ))}
          </ul>
        </>
      )}
      {error && <p className={styles.grammarWarn}>{error}</p>}
      {checked < total && <p className={styles.hint}>Ще оцінюються: {total - checked}. Онови сторінку за хвилину.</p>}
    </section>
  )
}

export function CheckPanel({
  story,
  onOpenScene,
  onAddGrammarTag,
}: {
  story: StoryDetail
  onOpenScene: (sceneId: string) => void
  onAddGrammarTag: (tagId: number) => Promise<void>
}) {
  const { problems, notes } = storyIssues(story)
  const lines = story.scenes.reduce((sum, s) => sum + s.lines.filter((line) => !isRule(line)).length, 0)
  const rules = story.scenes.reduce((sum, s) => sum + s.lines.filter(isRule).length, 0)
  const choices = story.scenes.reduce((sum, s) => sum + s.choices.length, 0)

  return (
    <div className={styles.panel}>
      <h2>Перевірка історії</h2>
      <div className={styles.stats}>
        <span>Сцен: {story.scenes.length}</span>
        <span>Реплік: {lines}</span>
        {rules > 0 && <span>Правил: {rules}</span>}
        <span>Виборів: {choices}</span>
        <span>Цільових слів: {story.words.length}</span>
      </div>
      <ModerationSummary story={story} onOpenScene={onOpenScene} />
      <LevelSummary story={story} onOpenScene={onOpenScene} />
      <GrammarSummary story={story} onOpenScene={onOpenScene} onAddTag={onAddGrammarTag} />
      <section className={styles.fieldset}>
        <h3>{problems.length === 0 ? 'Проблем не знайдено' : `Проблеми (${problems.length})`}</h3>
        {problems.length > 0 && (
          <ul className={styles.problemList}>
            {problems.map((text) => (
              <li key={text}>{text}</li>
            ))}
          </ul>
        )}
      </section>
      {notes.length > 0 && (
        <section className={styles.fieldset}>
          <h3>Зауваження</h3>
          <ul className={styles.noteList}>
            {notes.map((text) => (
              <li key={text}>{text}</li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
