export function formatDue(date: string | null) {
  if (!date) return 'без терміну'
  return `до ${new Date(`${date}T00:00:00`).toLocaleDateString('uk-UA', { day: 'numeric', month: 'long' })}`
}

export function formatDuration(seconds: number) {
  const minutes = Math.floor(seconds / 60)
  const rest = seconds % 60
  if (minutes === 0) return `${rest} с`
  return rest === 0 ? `${minutes} хв` : `${minutes} хв ${rest} с`
}
