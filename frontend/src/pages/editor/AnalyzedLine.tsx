import type { ChangeEvent } from 'react'
import type { AnalyzedWord, CefrLevel, FlaggedWord, GrammarHit } from '../../api/types'
import { pluralUk } from '../../api/wallet'
import { findTargetWords } from '../../components/targetWords'
import { AutoGrowTextarea } from './AutoGrowTextarea'
import { aboveTarget, aboveTitle, useCalibration } from './certainty'
import { NO_EXAMPLE_TITLE, UNCERTAIN_TITLE, grammarName, useGrammarCatalog } from './grammar'
import { replaceWord } from './lineEdit'
import { useLineAnalysis } from './lineAnalysis'
import styles from './Editor.module.css'

interface AnalyzedLineProps {
  text: string
  target: CefrLevel
  narration: boolean
  placeholder: string
  targetWords: string[]
  allowedWords: string[]
  grammar?: string[]
  detailed?: boolean
  onChange: (text: string) => void
  onAllow: (lemma: string) => void
  onOpen?: () => void
}

const FLAG_LABELS: Record<FlaggedWord['kind'], string> = {
  mild: 'груба лексика → 12+',
  strong: 'сильна лайка → 16+',
  sexual: 'сексуальний зміст – заборонено',
  hate: 'ненависть до групи – заборонено',
}

const FLAG_SHORT: Record<FlaggedWord['kind'], string> = {
  mild: '12+',
  strong: '16+',
  sexual: 'заборонено',
  hate: 'заборонено',
}

const hitNote = (hit: GrammarHit) => [hit.uncertain ? ' (можливо)' : '', hit.hasExample ? '' : ' · без прикладу'].join('')

const hitTitle = (hit: GrammarHit) =>
  [
    'Граматика історії є в цій репліці',
    hit.uncertain ? UNCERTAIN_TITLE : null,
    hit.hasExample ? null : NO_EXAMPLE_TITLE,
  ]
    .filter(Boolean)
    .join('. ')

export function LevelBadge({ text, target, narration }: { text: string; target: CefrLevel; narration: boolean }) {
  const state = useLineAnalysis(text, target, narration)
  const calibration = useCalibration()
  if (state.status === 'empty') return <span className={`${styles.levelBadge} ${styles.levelMuted}`}>–</span>
  if (state.status === 'pending')
    return (
      <span className={`${styles.levelBadge} ${styles.levelMuted}`} title="Модель оцінює рівень…">
        …
      </span>
    )
  if (state.status === 'error') {
    return (
      <span className={`${styles.levelBadge} ${styles.levelMuted}`} title="ML-сервіс зараз недоступний">
        ?
      </span>
    )
  }
  const { analysis } = state
  if (analysis.tooShort || !analysis.level) {
    return (
      <span className={`${styles.levelBadge} ${styles.levelMuted}`} title="Коротка репліка (1–2 слова) – рівень не оцінюється">
        –
      </span>
    )
  }
  const above = aboveTarget(calibration, analysis.level, analysis.score, narration, target)
  return (
    <span
      className={`${styles.levelBadge} ${above ? (above.kind === 'sure' ? styles.levelAbove : styles.levelMaybe) : styles.levelOk}`}
      title={`Рівень за моделлю: ${analysis.level}${above ? ` – ${aboveTitle(above, target)}` : ''}`}
    >
      {analysis.level}
    </span>
  )
}

export function AnalyzedLine({
  text,
  target,
  narration,
  placeholder,
  targetWords,
  allowedWords,
  grammar = [],
  detailed = false,
  onChange,
  onAllow,
  onOpen,
}: AnalyzedLineProps) {
  const state = useLineAnalysis(text, target, narration)
  const calibration = useCalibration()
  const catalog = useGrammarCatalog()
  const offset = text.length - text.trimStart().length
  const targets = new Set(targetWords.map((w) => w.trim().toLowerCase()))
  const allowed = new Set(allowedWords)
  const words = state.status === 'ready' ? state.analysis.words : []
  const targetMatches = findTargetWords(text, targetWords)
  const insideTarget = (start: number, end: number) => targetMatches.some((m) => start < m.end && end > m.start)
  const hard = words.filter(
    (word: AnalyzedWord) => word.aboveTarget && !allowed.has(word.lemma) && !targets.has(word.lemma) && !insideTarget(word.start + offset, word.end + offset),
  )
  const flagged = state.status === 'ready' ? (state.analysis.moderation?.words ?? []) : []
  const grammarHits = state.status === 'ready' ? (state.analysis.grammar ?? []) : []
  const grammarSpans = detailed
    ? grammarHits.filter((hit) => grammar.includes(hit.tag)).flatMap((hit) => hit.spans.map((span) => ({ start: span.start + offset, end: span.end + offset })))
    : []
  type MarkKind = 'target' | 'hard' | 'grammar' | FlaggedWord['kind']
  const priority = (kind: MarkKind) => (kind === 'grammar' ? 2 : kind === 'target' || kind === 'hard' ? 1 : 0)
  const marked: { start: number; end: number; kind: MarkKind }[] = [
    ...flagged.map((word) => ({
      start: word.start + offset,
      end: word.end + offset,
      kind: word.kind,
    })),
    ...targetMatches.map((m) => ({
      start: m.start,
      end: m.end,
      kind: 'target' as const,
    })),
    ...hard.map((word) => ({
      start: word.start + offset,
      end: word.end + offset,
      kind: 'hard' as const,
    })),
    ...grammarSpans.map((span) => ({ ...span, kind: 'grammar' as const })),
  ].sort((a, b) => a.start - b.start || priority(a.kind) - priority(b.kind))

  const segments: { text: string; kind: MarkKind | null }[] = []
  let cursor = 0
  marked.forEach(({ start, end, kind }) => {
    if (start < cursor || end > text.length) return
    segments.push({ text: text.slice(cursor, start), kind: null }, { text: text.slice(start, end), kind })
    cursor = end
  })
  segments.push({
    text: text.slice(cursor) + (text.endsWith('\n') ? ' ' : ''),
    kind: null,
  })

  const excused = words
    .filter((word) => word.aboveTarget && !hard.includes(word))
    .map((word) => ({
      word,
      kind: allowed.has(word.lemma) ? ('allowed' as const) : ('target' as const),
    }))
  const sentences = state.status === 'ready' && state.analysis.sentences.length > 1 ? state.analysis.sentences : []
  const lineAbove =
    state.status === 'ready' && state.analysis.level !== null && state.analysis.score !== null
      ? aboveTarget(calibration, state.analysis.level, state.analysis.score, narration, target) !== null
      : false
  const reasonHint =
    lineAbove && hard.length === 0
      ? 'Складних слів немає – рівень вищий через довжину і будову речення (підрядні частини, кілька дій в одному реченні). Спробуй розбити речення на коротші.'
      : null
  const withSimpler = hard.filter((word) => word.simpler.length > 0).length

  const editor = (
    <div className={`${styles.highlightBox} ${narration ? styles.narration : ''}`}>
      <div className={styles.highlightMirror} aria-hidden="true">
        {segments.map((segment, index) =>
          segment.kind ? (
            <mark
              key={index}
              className={
                segment.kind === 'target'
                  ? styles.targetMark
                  : segment.kind === 'grammar'
                    ? styles.grammarMark
                    : segment.kind === 'hard'
                      ? undefined
                      : styles[`flag_${segment.kind}`]
              }
            >
              {segment.text}
            </mark>
          ) : (
            <span key={index}>{segment.text}</span>
          ),
        )}
      </div>
      <AutoGrowTextarea
        rows={2}
        maxLength={500}
        placeholder={placeholder}
        value={text}
        onChange={(e: ChangeEvent<HTMLTextAreaElement>) => onChange(e.target.value)}
      />
    </div>
  )

  if (!detailed) {
    const worstFlag = flagged.find((word) => word.kind === 'sexual' || word.kind === 'hate') ?? flagged.find((word) => word.kind === 'strong') ?? flagged[0]
    return (
      <div className={styles.lineEditor}>
        {editor}
        {(hard.length > 0 || flagged.length > 0) && (
          <button type="button" className={styles.lineSummary} onClick={onOpen}>
            {hard.length > 0 && (
              <span className={styles.summaryHard}>
                {hard.length} {pluralUk(hard.length, 'складне слово', 'складні слова', 'складних слів')}
                {withSimpler > 0 && <> · {withSimpler} з аналогами</>}
              </span>
            )}
            {worstFlag && <span className={`${styles.summaryFlag} ${styles[`flag_${worstFlag.kind}`]}`}>вміст {FLAG_SHORT[worstFlag.kind]}</span>}
            <span className={styles.summaryOpen}>Деталі</span>
          </button>
        )}
      </div>
    )
  }

  return (
    <div className={styles.lineEditor}>
      {editor}
      {sentences.length > 0 && (
        <section className={styles.lineSection}>
          <h4>Рівень речень</h4>
          <ol className={styles.sentenceList}>
            {sentences.map((sentence, index) => {
              const above = aboveTarget(calibration, sentence.level, sentence.score, narration, target)
              return (
                <li key={`${sentence.start}-${index}`}>
                  <span
                    className={`${styles.sentenceLevel} ${above ? (above.kind === 'sure' ? styles.sentenceAbove : styles.sentenceMaybe) : ''}`}
                    title={above ? aboveTitle(above, target) : undefined}
                  >
                    {sentence.level}
                  </span>
                  <span>{text.trim().slice(sentence.start, sentence.end)}</span>
                </li>
              )
            })}
          </ol>
        </section>
      )}
      {reasonHint && <p className={styles.levelReason}>{reasonHint}</p>}
      <section className={styles.lineSection}>
        <h4>Складні слова</h4>
        {state.status === 'pending' && <p className={styles.hint}>Модель аналізує репліку…</p>}
        {state.status === 'error' && <p className={styles.hint}>ML-сервіс зараз недоступний.</p>}
        {state.status === 'ready' && hard.length === 0 && (
          <p className={styles.hint}>{excused.length > 0 ? 'Інших складних слів немає.' : `Усі слова відповідають рівню історії ${target}.`}</p>
        )}
        {hard.length > 0 && (
          <ul className={styles.wordCards}>
            {hard.map((word, index) => (
              <li key={`${word.start}-${index}`} className={styles.wordCard}>
                <span className={styles.wordCardHead}>
                  <b>{word.text}</b>
                  <span
                    className={styles.wordLevel}
                    title={word.rare ? 'Рідкісне слово, якого немає в словнику CEFR-J' : word.phrase ? 'Рівень словосполучення за CEFR-J' : 'Рівень слова за CEFR-J'}
                  >
                    {word.rare ? 'рідкісне' : word.phrase ? `вираз · ${word.level}` : word.level}
                  </span>
                </span>
                {word.simpler.length > 0 ? (
                  <span className={styles.simplerList}>
                    Замінити на:
                    {word.simpler.map((option) => (
                      <button
                        key={option}
                        type="button"
                        className={styles.simplerButton}
                        onClick={() => onChange(replaceWord(text, word.start + offset, word.end + offset, option))}
                      >
                        {option}
                      </button>
                    ))}
                  </span>
                ) : (
                  <span className={styles.hint}>Простішого аналога не знайдено</span>
                )}
                <button type="button" className={styles.keepWord} title="Не підсвічувати це слово в цій історії" onClick={() => onAllow(word.lemma)}>
                  Залишити
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>
      {excused.length > 0 && (
        <section className={styles.lineSection}>
          <h4>Цільові й дозволені слова</h4>
          <ul className={styles.wordCards}>
            {excused.map(({ word, kind }, index) => (
              <li key={`${word.start}-${index}`} className={`${styles.wordCard} ${styles.wordCardExcused}`}>
                <span className={styles.wordCardHead}>
                  <b>{word.text}</b>
                  <span className={styles.wordLevel}>{word.rare ? 'рідкісне' : word.level}</span>
                </span>
                <span className={styles.hint}>{kind === 'target' ? 'цільове слово історії' : 'залишене кнопкою «Залишити»'}</span>
              </li>
            ))}
          </ul>
          <p className={styles.hint}>
            Ці слова складніші за рівень історії {target}, але не підсвічуються і не підвищують рівень репліки: модель оцінює речення так, ніби на їхньому місці
            стоїть просте слово.
          </p>
        </section>
      )}
      {state.status === 'ready' && (
        <section className={styles.lineSection}>
          <h4>Граматика</h4>
          {grammar.length > 0 && (
            <div className={styles.grammarChips}>
              {grammar.map((code) => {
                const hit = grammarHits.find((item) => item.tag === code)
                const state = !hit ? styles.grammarMissing : hit.uncertain ? styles.grammarUncertain : styles.grammarFound
                return (
                  <span key={code} className={`${styles.grammarTagChip} ${state}`} title={hit ? hitTitle(hit) : 'Граматики історії в цій репліці немає'}>
                    {grammarName(catalog, code)}
                    {hit && hitNote(hit)}
                  </span>
                )
              })}
            </div>
          )}
          {grammarSpans.length > 0 && <p className={styles.hint}>Зеленим підкреслено слова граматики історії.</p>}
          {grammarHits.some((hit) => hit.uncertain || !hit.hasExample) && (
            <p className={styles.hint}>
              «можливо» – для цієї конструкції модель частіше помиляється; «без прикладу» – модель бачить конструкцію, але не може показати слова. Такі теги
              варто перевірити.
            </p>
          )}
          {grammarHits.some((hit) => !grammar.includes(hit.tag)) ? (
            <p className={styles.hint}>
              {grammar.length > 0 ? 'Ще модель бачить: ' : 'Модель бачить: '}
              {grammarHits
                .filter((hit) => !grammar.includes(hit.tag))
                .map((hit) => grammarName(catalog, hit.tag) + hitNote(hit))
                .join(', ')}
              .
            </p>
          ) : (
            grammarHits.length === 0 && <p className={styles.hint}>Модель не знайшла граматичних конструкцій зі списку.</p>
          )}
        </section>
      )}
      {flagged.length > 0 && (
        <section className={styles.lineSection}>
          <h4>Вміст</h4>
          <div className={styles.hardWords}>
            {flagged.map((word, index) => (
              <span key={`flag-${word.start}-${index}`} className={`${styles.flagChip} ${styles[`flag_${word.kind}`]}`}>
                <b>{word.text}</b> {FLAG_LABELS[word.kind]}
              </span>
            ))}
          </div>
        </section>
      )}
    </div>
  )
}
