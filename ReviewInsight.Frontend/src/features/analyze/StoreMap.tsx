import { useEffect, useId, useRef, useState } from 'react'
import type { ClientConfig, StoreAvailability } from '../../shared/types/api'
import {
  formatPickupDate,
  formatStoreAvailabilityType,
  getStoreDisplayName,
} from '../../shared/lib/stores'

declare global {
  interface Window {
    ymaps?: {
      ready: (callback: () => void) => void
      Map: new (container: string, state: unknown, options?: unknown) => YandexMapInstance
      Placemark: new (coordinates: number[], properties?: unknown, options?: unknown) => unknown
      geocode: (query: string, options?: unknown) => Promise<YandexGeocodeResult>
    }
    __reviewInsightYmapsReady?: () => void
  }
}

interface YandexMapInstance {
  geoObjects: {
    add: (placemark: unknown) => void
    removeAll: () => void
    getBounds: () => number[][] | null
  }
  setBounds: (bounds: number[][], options?: unknown) => void
}

interface YandexGeocodeResult {
  geoObjects: {
    get: (index: number) => {
      geometry: {
        getCoordinates: () => number[]
      }
    } | null
  }
}

let loadedYandexMaps: Window['ymaps'] | null = null
let yandexMapsScriptPromise: Promise<NonNullable<Window['ymaps']>> | null = null

function buildMapsLink(store: StoreAvailability) {
  const query = store.mapQuery || store.address || store.name || getStoreDisplayName(store)

  if (!query) {
    return ''
  }

  return `https://yandex.ru/maps/?text=${encodeURIComponent(query)}`
}

async function loadYandexMaps(apiKey: string) {
  if (loadedYandexMaps) {
    return loadedYandexMaps
  }

  if (!yandexMapsScriptPromise) {
    yandexMapsScriptPromise = new Promise((resolve, reject) => {
      window.__reviewInsightYmapsReady = () => {
        if (!window.ymaps) {
          reject(new Error('Yandex Maps API не вернул объект ymaps.'))
          return
        }

        window.ymaps.ready(() => {
          if (!window.ymaps) {
            reject(new Error('Yandex Maps API не вернул объект ymaps.'))
            return
          }

          loadedYandexMaps = window.ymaps
          resolve(window.ymaps)
        })
      }

      const script = document.createElement('script')
      script.src = `https://api-maps.yandex.ru/2.1/?apikey=${encodeURIComponent(apiKey)}&lang=ru_RU&onload=__reviewInsightYmapsReady`
      script.async = true
      script.onerror = () => reject(new Error('Не удалось загрузить Yandex Maps API.'))
      document.head.appendChild(script)
    })
  }

  return yandexMapsScriptPromise
}

async function resolveCoordinates(
  ymaps: NonNullable<Window['ymaps']>,
  store: StoreAvailability,
) {
  if (typeof store.latitude === 'number' && typeof store.longitude === 'number') {
    return [store.latitude, store.longitude]
  }

  const query = store.mapQuery || store.address || store.name || getStoreDisplayName(store)
  if (!query) {
    return null
  }

  try {
    const result = await ymaps.geocode(query, { results: 1 })
    const first = result.geoObjects.get(0)
    return first ? first.geometry.getCoordinates() : null
  } catch {
    return null
  }
}

export function StoreMap({
  stores,
  clientConfig,
}: {
  stores: StoreAvailability[]
  clientConfig: ClientConfig | null
}) {
  const mapId = useId().replace(/:/g, '-')
  const mapInstanceRef = useRef<YandexMapInstance | null>(null)
  const [status, setStatus] = useState('Карта появится после анализа.')
  const canRenderMap = Boolean(
    clientConfig?.hasYandexMapsApiKey && clientConfig.yandexMapsApiKey.trim(),
  )

  useEffect(() => {
    let cancelled = false

    async function renderMap() {
      if (mapInstanceRef.current) {
        mapInstanceRef.current.geoObjects.removeAll()
      }

      if (!stores.length) {
        setStatus('Нет данных по магазинам для отображения на карте.')
        return
      }

      if (!clientConfig) {
        setStatus('Загружаем конфигурацию карты...')
        return
      }

      if (!clientConfig.hasYandexMapsApiKey || !clientConfig.yandexMapsApiKey.trim()) {
        setStatus('Ключ Yandex Maps не задан. Список магазинов и ссылки на карты доступны ниже.')
        return
      }

      setStatus('Подключаем Yandex Maps и подготавливаем точки магазинов...')

      try {
        const ymaps = await loadYandexMaps(clientConfig.yandexMapsApiKey)

        if (!ymaps || cancelled) {
          return
        }

        if (!mapInstanceRef.current) {
          mapInstanceRef.current = new ymaps.Map(
            mapId,
            {
              center: [55.751244, 37.618423],
              zoom: 10,
              controls: ['zoomControl', 'typeSelector', 'fullscreenControl'],
            },
            {
              suppressMapOpenBlock: true,
            },
          )
        } else {
          mapInstanceRef.current.geoObjects.removeAll()
        }

        const maxStoresOnMap = Math.max(1, clientConfig.maxStoresOnMap || 30)
        const storesForMap = stores.slice(0, maxStoresOnMap)
        let pointsCount = 0

        for (const store of storesForMap) {
          const coordinates = await resolveCoordinates(ymaps, store)

          if (cancelled || !coordinates) {
            continue
          }

          const placemark = new ymaps.Placemark(
            coordinates,
            {
              balloonContentHeader: getStoreDisplayName(store),
              balloonContentBody: [
                store.address ? `<div>${store.address}</div>` : '',
                store.metro ? `<div>Метро: ${store.metro}</div>` : '',
                store.openingHours ? `<div>График: ${store.openingHours}</div>` : '',
                store.earliestPickupDate
                  ? `<div>Самовывоз: ${formatPickupDate(store.earliestPickupDate)}</div>`
                  : '',
              ].join(''),
            },
            {
              preset: store.isOpen24Hours
                ? 'islands#redStretchyIcon'
                : 'islands#darkOrangeCircleDotIcon',
            },
          )

          mapInstanceRef.current.geoObjects.add(placemark)
          pointsCount += 1
        }

        if (!mapInstanceRef.current || cancelled) {
          return
        }

        const bounds = mapInstanceRef.current.geoObjects.getBounds()
        if (!bounds || pointsCount === 0) {
          setStatus('Не удалось геокодировать адреса магазинов. Используйте список и ссылки ниже.')
          return
        }

        mapInstanceRef.current.setBounds(bounds, {
          checkZoomRange: true,
          zoomMargin: 32,
        })

        setStatus(
          stores.length > storesForMap.length
            ? `На карте показаны первые ${storesForMap.length} магазинов из ${stores.length}.`
            : `На карте показаны ${pointsCount} магазинов.`,
        )
      } catch {
        if (!cancelled) {
          setStatus('Не удалось загрузить карту. Список магазинов и внешние ссылки остаются доступными.')
        }
      }
    }

    void renderMap()

    return () => {
      cancelled = true
    }
  }, [clientConfig, mapId, stores])

  return (
    <section className={`store-map-panel ${canRenderMap ? '' : 'store-map-panel-list-only'}`}>
      {canRenderMap ? (
        <>
          <div className="store-map-state">
            <p className="eyebrow">Карта магазинов</p>
            <p className="muted">{status}</p>
          </div>
          <div id={mapId} className="store-map-canvas" aria-label="Карта доступных магазинов" />
        </>
      ) : null}
      <div className="store-map-links">
        {stores.slice(0, 6).map((store) => {
          const mapsLink = buildMapsLink(store)

          return (
            <article key={store.storeId} className="store-map-link-card">
              <div>
                <div className="store-card-header">
                  <strong>{getStoreDisplayName(store)}</strong>
                  <span className="pill">{formatStoreAvailabilityType(store.availabilityType)}</span>
                </div>
                {store.address ? <p className="muted small">{store.address}</p> : null}
                <div className="store-meta-list">
                  {store.metro ? <span>Метро: {store.metro}</span> : null}
                  {store.openingHours ? <span>{store.openingHours}</span> : null}
                  {store.earliestPickupDate ? (
                    <span>Самовывоз: {formatPickupDate(store.earliestPickupDate)}</span>
                  ) : null}
                </div>
              </div>
              <div className="inline-actions">
                {mapsLink ? (
                  <a className="secondary-button" href={mapsLink} target="_blank" rel="noreferrer">
                    Яндекс Карты
                  </a>
                ) : null}
                {store.storeUrl ? (
                  <a
                    className="ghost-button"
                    href={store.storeUrl}
                    target="_blank"
                    rel="noreferrer"
                  >
                    Карточка магазина
                  </a>
                ) : null}
              </div>
            </article>
          )
        })}
      </div>
    </section>
  )
}
