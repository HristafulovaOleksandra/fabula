import type { StorySummary } from '../api/types'

const STATUS_LABELS: Record<StorySummary['status'], string> = {
  Draft: 'Чернетка',
  PendingModeration: 'На перевірці',
  Published: 'Опубліковано',
  Blocked: 'Заблоковано',
}

export function isPrivatePublished(story: Pick<StorySummary, 'status' | 'visibility'>) {
  return story.status === 'Published' && story.visibility === 'Private'
}

export function storyStatusLabel(story: Pick<StorySummary, 'status' | 'visibility'>) {
  return isPrivatePublished(story) ? 'Приватно' : STATUS_LABELS[story.status]
}
