import { useState, type InputHTMLAttributes } from 'react'
import eyeClosed from '../assets/brand/eye-closed.webp'
import eyeOpen from '../assets/brand/eye-open.webp'
import styles from './PasswordInput.module.css'

export function PasswordInput(props: Omit<InputHTMLAttributes<HTMLInputElement>, 'type'>) {
  const [visible, setVisible] = useState(false)
  const label = visible ? 'Сховати пароль' : 'Показати пароль'
  return (
    <span className={styles.wrap}>
      <input {...props} type={visible ? 'text' : 'password'} className={`${props.className ?? ''} ${styles.input}`} />
      <button type="button" className={styles.toggle} aria-label={label} aria-pressed={visible} title={label} onClick={() => setVisible(!visible)}>
        <img src={visible ? eyeOpen : eyeClosed} alt="" width={22} height={22} />
      </button>
    </span>
  )
}
