import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import type { StorySummary } from '../api/types'
import { pluralUk } from '../api/wallet'
import { AGE_LABELS } from './ageRating'
import { Crystals } from './Brand'
import { RatingBadge } from './StarRating'
import { StoryCover } from './StoryCover'
import styles from './StoryCard.module.css'

interface StoryCardProps {
  story: StorySummary
  to: string
  badge?: ReactNode
  footer: ReactNode
}

export function StoryCard({ story, to, badge, footer }: StoryCardProps) {
  return (
    <Link to={to} className={`sticker ${styles.card}`}>
      <div className={styles.coverWrap}>
        <StoryCover story={story} />
        {badge && <span className={styles.corner}>{badge}</span>}
      </div>
      <div className={styles.meta}>
        <span className={styles.badges}>
          <span className="level-badge">{story.level}</span>
          {story.ageRating !== 'All' && <span className="age-badge" title="Вікова позначка">{AGE_LABELS[story.ageRating]}</span>}
        </span>
        <span className={styles.price}>
          <RatingBadge rating={story.rating} count={story.ratingCount} />
          {story.priceCrystals > 0 && <Crystals amount={story.priceCrystals} />}
        </span>
      </div>
      <h3>{story.title}</h3>
      <p className={styles.small}>
        {story.tags.filter((tag) => tag.kind !== 'Grammar').map((tag) => tag.name).join(' · ') || 'Без тегів'} · {story.sceneCount} {pluralUk(story.sceneCount, 'сцена', 'сцени', 'сцен')}
      </p>
      <p className={styles.small}>{footer}</p>
    </Link>
  )
}

export function CompletedBadge() {
  return <span className={styles.completed}>Пройдено</span>
}

export function StoryGrid({ children }: { children: ReactNode }) {
  return <div className={styles.grid}>{children}</div>
}
