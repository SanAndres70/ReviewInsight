import { useQuery } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router-dom'
import { StoreMap } from '../../features/analyze/StoreMap'
import { apiClient } from '../../shared/api/client'
import { formatScore } from '../../shared/lib/format'
import { EmptyState } from '../../shared/ui/EmptyState'
import { PageHeader } from '../../shared/ui/PageHeader'
import type { ProductAnalysisResult } from '../../shared/types/api'

interface StoreMapLocationState {
  result?: ProductAnalysisResult
  backTo?: string
}

export function StoreMapPage() {
  const location = useLocation()
  const locationState = (location.state as StoreMapLocationState | null) ?? null
  const result = locationState?.result ?? null
  const backTo = locationState?.backTo || '/analyze'

  const clientConfigQuery = useQuery({
    queryKey: ['client-config'],
    queryFn: apiClient.getClientConfig,
    enabled: Boolean(result),
  })

  if (!result) {
    return (
      <div className="page-stack">
        <EmptyState
          title="Карта недоступна"
          detail="Сначала откройте анализ товара или сохранённый отчёт, а затем переходите к карте магазинов."
          action={
            <Link to="/analyze" className="primary-button">
              К анализу
            </Link>
          }
        />
      </div>
    )
  }

  return (
    <div className="page-stack">
      <PageHeader
        eyebrow="Магазины"
        title="Наличие в магазинах"
        description="Список доступных магазинов для выбранного товара."
        actions={
          <Link to={backTo} className="secondary-button">
            Назад
          </Link>
        }
      />

      <section className="surface store-map-screen">
        <StoreMap stores={result.stores} clientConfig={clientConfigQuery.data ?? null} />
      </section>

      <section className="surface product-spotlight">
        <p className="eyebrow">Товар</p>
        <div className="product-spotlight-layout">
          <div>
            <h3>{result.productName}</h3>
            <div className="product-spotlight-meta">
              <span className="pill">Оценка {formatScore(result.sentimentScore)}</span>
              <span className="pill">{result.availableStoresCount} магазинов</span>
            </div>
            <a className="external-link" href={result.url} target="_blank" rel="noreferrer">
              {result.url}
            </a>
          </div>
          {result.productImageUrl ? (
            <div className="product-image-frame compact">
              <img
                src={result.productImageUrl}
                alt={result.productName}
                className="product-image"
                loading="lazy"
              />
            </div>
          ) : null}
        </div>
      </section>
    </div>
  )
}
