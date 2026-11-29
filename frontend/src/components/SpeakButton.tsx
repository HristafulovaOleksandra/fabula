import { useRef, useState, type MouseEvent } from 'react'
import { ApiError } from '../api/client'
import { playSpeech } from '../api/tts'
import { Speaker } from './Brand'
import styles from './SpeakButton.module.css'

type Status = 'idle' | 'loading' | 'playing' | 'error'

export function SpeakButton({
  text,
  voice,
  slow = false,
  alternateSlow = false,
  label,
  size = 20,
  className,
}: {
  text: string
  voice: string
  slow?: boolean
  alternateSlow?: boolean
  label?: string
  size?: number
  className?: string
}) {
  const [status, setStatus] = useState<Status>('idle')
  const [error, setError] = useState<string | null>(null)
  const presses = useRef(0)

  const speak = async (event: MouseEvent) => {
    event.stopPropagation()
    const slowNow = slow || (alternateSlow && presses.current % 2 === 1)
    presses.current += 1
    setStatus('loading')
    setError(null)
    try {
      const audio = await playSpeech(text, voice, slowNow)
      if (!audio) {
        setStatus('idle')
        return
      }
      setStatus('playing')
      audio.addEventListener('ended', () => setStatus('idle'), { once: true })
      audio.addEventListener('pause', () => setStatus('idle'), { once: true })
    } catch (caught) {
      setStatus('error')
      setError(caught instanceof ApiError ? caught.message : 'Не вдалося відтворити звук.')
    }
  }

  const title = error ?? (slow ? 'Прослухати повільно' : alternateSlow ? 'Прослухати (ще раз — повільніше)' : 'Прослухати')
  return (
    <button
      type="button"
      className={`${styles.button} ${status === 'playing' ? styles.playing : ''} ${status === 'loading' ? styles.loading : ''} ${className ?? ''}`}
      onClick={speak}
      onKeyDown={(event) => event.stopPropagation()}
      title={title}
      aria-label={label ? `${title}: ${label}` : title}
    >
      <Speaker size={size} />
      {slow && <span className={styles.slow}>повільно</span>}
      {status === 'error' && <span className={styles.error}>!</span>}
    </button>
  )
}
