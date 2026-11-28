import { useEffect } from 'react'
import type { CefrLevel } from '../../api/types'
import { AnalyzedLine, LevelBadge } from './AnalyzedLine'
import styles from './Editor.module.css'

export interface EditableLine {
  id: string | null
  speaker: string | null
  text: string
}

interface LineDialogProps {
  line: EditableLine
  number: number
  speakers: string[]
  target: CefrLevel
  targetWords: string[]
  allowedWords: string[]
  grammar: string[]
  onChange: (line: EditableLine) => void
  onAllow: (lemma: string) => void
  onClose: () => void
}

export function LineDialog({ line, number, speakers, target, targetWords, allowedWords, grammar, onChange, onAllow, onClose }: LineDialogProps) {
  useEffect(() => {
    const closeOnEscape = (event: KeyboardEvent) => event.key === 'Escape' && onClose()
    window.addEventListener('keydown', closeOnEscape)
    return () => window.removeEventListener('keydown', closeOnEscape)
  }, [onClose])

  return (
    <div className={styles.dialogBackdrop} onPointerDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`sticker ${styles.lineDialog}`} role="dialog" aria-modal="true" aria-label={`Репліка ${number}`}>
        <div className={styles.lineDialogHead}>
          <h3>Репліка {number}</h3>
          <select value={line.speaker ?? ''} onChange={(e) => onChange({ ...line, speaker: e.target.value || null })} aria-label="Хто говорить">
            <option value="">Оповідач</option>
            {[...new Set([...speakers, ...(line.speaker ? [line.speaker] : [])])].map((name) => (
              <option key={name} value={name}>
                {name}
              </option>
            ))}
          </select>
          <LevelBadge text={line.text} target={target} narration={!line.speaker} />
        </div>
        <AnalyzedLine
          detailed
          text={line.text}
          target={target}
          narration={!line.speaker}
          placeholder={line.speaker ? 'Що каже персонаж англійською' : 'Опис того, що відбувається'}
          targetWords={targetWords}
          allowedWords={allowedWords}
          grammar={grammar}
          onChange={(text) => onChange({ ...line, text })}
          onAllow={onAllow}
        />
        <div className={styles.lineDialogActions}>
          <button type="button" className="btn" onClick={onClose}>
            Готово
          </button>
        </div>
      </div>
    </div>
  )
}
