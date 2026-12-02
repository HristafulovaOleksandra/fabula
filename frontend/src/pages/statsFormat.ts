export function percent(part: number, total: number) {
  return total === 0 ? null : Math.round((part / total) * 100)
}

export function ratioText(part: number, total: number) {
  const value = percent(part, total)
  return value === null ? '–' : `${part} / ${total} (${value}%)`
}
