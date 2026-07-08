export function formatDateTime(value: string) {
  return new Intl.DateTimeFormat('ru-RU', {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(new Date(value))
}

export function formatScore(value: number) {
  return new Intl.NumberFormat('ru-RU', {
    maximumFractionDigits: 2,
    minimumFractionDigits: 2,
  }).format(value)
}

export function formatPercent(value: number) {
  const normalized = Math.abs(value) <= 1 ? value * 100 : value
  const bounded = Math.min(100, Math.max(0, normalized))
  return `${Math.round(bounded)}%`
}
