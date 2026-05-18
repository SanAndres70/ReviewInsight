import type { StoreAvailability } from '../types/api'

export function getStoreDisplayName(store: StoreAvailability) {
  const name = store.name.trim()
  if (name) {
    return name
  }

  return store.storeId ? `Магазин М.Видео ${store.storeId}` : 'Магазин М.Видео'
}

export function formatStoreAvailabilityType(value: string) {
  const normalized = value.trim().toUpperCase()

  if (normalized === 'SHOP' || normalized === 'PICKUP') {
    return 'Самовывоз'
  }

  if (normalized === 'DELIVERY') {
    return 'Доставка'
  }

  return value.trim() || 'В наличии'
}

export function formatPickupDate(value: string) {
  const parsed = new Date(value)

  if (Number.isNaN(parsed.getTime())) {
    return value
  }

  return new Intl.DateTimeFormat('ru-RU', {
    dateStyle: 'medium',
  }).format(parsed)
}
