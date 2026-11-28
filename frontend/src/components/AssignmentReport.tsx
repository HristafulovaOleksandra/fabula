import { useEffect, useState } from 'react'
import { api } from '../api/client'
import type { AssignmentReport as Report, ReportWord } from '../api/types'
import { pluralUk } from '../api/wallet'
import { formatDue } from './assignmentFormat'
import { ArrowRight } from './Brand'
import styles from './Assignments.module.css'

function formatDate(value: string) {
  return new Date(value).toLocaleString('uk-UA', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })
}

function formatDuration(seconds: number) {
  const minutes = Math.floor(seconds / 60)
  const rest = seconds % 60
  if (minutes === 0) return `${rest} с`
  return rest === 0 ? `${minutes} хв` : `${minutes} хв ${rest} с`
}

function quizText(word: ReportWord) {
  if (word.learned) return 'вивчено'
  if (word.quizSeen === 0) return 'ще не тренував(-ла)'
  return `тест: ${word.quizCorrect} з ${word.quizSeen}`
}

export function AssignmentReportDialog({ assignmentId, onClose }: { assignmentId: string; onClose: () => void }) {
  const [report, setReport] = useState<Report | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api<Report>(`/assignments/${assignmentId}/report`)
      .then(setReport)
      .catch(() => setError('Не вдалося завантажити звіт.'))
  }, [assignmentId])

  const learned = report?.words.filter((word) => word.learned).length ?? 0
  const session = report?.session

  return (
    <div className={styles.backdrop} onPointerDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`sticker ${styles.dialog} ${styles.report}`} role="dialog" aria-modal="true" aria-label="Звіт про домашнє завдання">
        {error && <p className="error-text">{error}</p>}
        {!report && !error && <p>Завантажуємо звіт…</p>}
        {report && (
          <>
            <h3>{report.storyTitle}</h3>
            <p className={styles.hint}>
              Учень {report.studentUsername} · призначено {formatDate(report.assignedAt)} · {formatDue(report.dueDate)}
            </p>

            <div className={styles.reportStats}>
              <div>
                <b>{session ? formatDuration(session.seconds) : '—'}</b>
                <span>на проходження</span>
              </div>
              {session && session.understanding > 0 && (
                <div>
                  <b className={session.mistakes.length > 0 ? styles.mistakeCount : undefined}>
                    {session.understanding - session.mistakes.length} / {session.understanding}
                  </b>
                  <span>правильних виборів на розуміння</span>
                </div>
              )}
              <div>
                <b>{report.attempts}</b>
                <span>{pluralUk(report.attempts, 'спроба', 'спроби', 'спроб')} · до кінця: {report.finishedAttempts}</span>
              </div>
              <div>
                <b>
                  {report.targetWordsAdded} / {report.targetWordCount}
                </b>
                <span>цільових слів у словнику</span>
              </div>
              <div>
                <b>{learned}</b>
                <span>{pluralUk(learned, 'слово вивчено', 'слова вивчено', 'слів вивчено')}</span>
              </div>
            </div>

            {session ? (
              <section className={styles.reportSection}>
                <h4>Проходження</h4>
                <p>
                  Виконано {formatDate(session.finishedAt)}. Кінцівка: <b>{session.ending ?? '—'}</b>
                </p>
                <ol className={styles.path}>
                  {session.scenes.map((scene, index) => (
                    <li key={`${scene}-${index}`}>
                      <b>{scene}</b>
                      {session.choices[index] && (
                        <span>
                          <ArrowRight />«{session.choices[index]}»
                        </span>
                      )}
                    </li>
                  ))}
                </ol>
              </section>
            ) : (
              <p>Учень ще не пройшов історію до кінця.</p>
            )}

            {session && session.understanding > 0 && (
              <section className={styles.reportSection}>
                <h4>Помилки в розумінні</h4>
                {session.mistakes.length === 0 ? (
                  <p className={styles.wordLearned}>Усі вибори на розуміння правильні.</p>
                ) : (
                  <ul className={styles.mistakes}>
                    {session.mistakes.map((mistake, index) => (
                      <li key={`${mistake.sceneId}-${index}`}>
                        <span className={styles.hint}>Сцена «{mistake.sceneTitle}»</span>
                        {mistake.prompt && (
                          <q>
                            {mistake.speaker && <b>{mistake.speaker}: </b>}
                            {mistake.prompt}
                          </q>
                        )}
                        <span>
                          Обрав(-ла): <b className={styles.mistakeCount}>«{mistake.chosen}»</b>
                        </span>
                        {mistake.correct.length > 0 && (
                          <span>
                            Правильно: <b className={styles.wordLearned}>{mistake.correct.map((text) => `«${text}»`).join(' або ')}</b>
                          </span>
                        )}
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            )}

            <section className={styles.reportSection}>
              <h4>Слова з цієї історії в словнику учня</h4>
              {report.words.length === 0 ? (
                <p className={styles.hint}>Учень не додав жодного слова з цієї історії.</p>
              ) : (
                <ul className={styles.words}>
                  {report.words.map((word) => (
                    <li key={word.word}>
                      <span>
                        <b>{word.word}</b> — {word.translation || '…'}
                        {word.isTarget && <span className={styles.targetMark}>цільове</span>}
                      </span>
                      <span className={word.learned ? styles.wordLearned : styles.hint}>{quizText(word)}</span>
                    </li>
                  ))}
                </ul>
              )}
            </section>

            <div className={styles.actions}>
              <button type="button" className="btn" onClick={onClose}>
                Закрити
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  )
}
