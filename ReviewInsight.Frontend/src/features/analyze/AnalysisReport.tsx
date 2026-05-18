import { Link, useLocation } from 'react-router-dom'
import type { ProductAnalysisResult } from '../../shared/types/api'
import { formatPercent, formatScore } from '../../shared/lib/format'
import {
  formatPickupDate,
  formatStoreAvailabilityType,
  getStoreDisplayName,
} from '../../shared/lib/stores'

function AspectList({
  title,
  items,
  tone,
}: {
  title: string
  items: string[]
  tone: 'positive' | 'negative' | 'neutral'
}) {
  if (!items.length) {
    return null
  }

  return (
    <section className="surface aspect-list-card">
      <div className="section-heading">
        <h3>{title}</h3>
      </div>
      <div className="tag-list">
        {items.map((item) => (
          <span key={item} className={`tag ${tone}`}>
            {item}
          </span>
        ))}
      </div>
    </section>
  )
}

function getCacheStatusView(cacheStatus: string) {
  const normalized = cacheStatus.trim().toLowerCase()

  if (normalized === 'history') {
    return {
      label: 'Взято из истории',
      className: 'history',
      message: 'Эта ссылка уже была в вашей истории, поэтому сайт показал сохранённый отчёт без повторного анализа.',
    }
  }

  if (normalized === 'hit') {
    return {
      label: 'Взято из кэша',
      className: 'cached',
      message: 'Отчёт найден в кэше, повторный сбор отзывов не запускался.',
    }
  }

  if (normalized === 'bypass') {
    return {
      label: 'Повторный анализ',
      className: 'fresh',
      message: '',
    }
  }

  return {
    label: 'Новый анализ',
    className: 'fresh',
    message: '',
  }
}

export function AnalysisReport({
  result,
  title = 'Latest analysis',
}: {
  result: ProductAnalysisResult
  title?: string
}) {
  const location = useLocation()
  const cacheStatusView = getCacheStatusView(result.cacheStatus)
  const hasAspectGroups = Boolean(
    result.pros.length || result.cons.length || result.controversial.length,
  )
  const hasReviews = result.reviews.length > 0
  const hasStores = result.stores.length > 0
  const metrics = [
    { label: 'Оценка настроения', value: formatScore(result.sentimentScore) },
    { label: 'Текстовые отзывы', value: `${result.processedReviewsCount} / ${result.totalReviews}` },
    { label: 'Позитивные', value: String(result.positiveCount) },
    { label: 'Негативные', value: String(result.negativeCount) },
    { label: 'Неопределённые', value: String(result.uncertainCount) },
    { label: 'Магазины', value: String(result.availableStoresCount) },
  ]

  return (
    <div className="report-stack">
      <section className="surface report-hero">
        <div className="report-hero-top">
          <div>
            <p className="eyebrow">{title}</p>
            <h3>{result.productName}</h3>
            <a className="external-link" href={result.url} target="_blank" rel="noreferrer">
              {result.url}
            </a>
          </div>
          {result.productImageUrl ? (
            <div className="product-image-frame">
              <img
                src={result.productImageUrl}
                alt={result.productName}
                className="product-image"
                loading="lazy"
              />
            </div>
          ) : null}
        </div>

        <div className="report-meta">
          <span className="pill">Сводка: {result.summarySource}</span>
          <span className={`pill status-pill ${cacheStatusView.className}`}>{cacheStatusView.label}</span>
        </div>

        {cacheStatusView.message ? (
          <div className="report-origin-notice">
            <strong>{cacheStatusView.label}</strong>
            <p>{cacheStatusView.message}</p>
          </div>
        ) : null}

        <div className="metric-grid">
          {metrics.map((metric) => (
            <div key={metric.label} className="metric-card">
              <span>{metric.label}</span>
              <strong>{metric.value}</strong>
            </div>
          ))}
        </div>

        <div className="summary-block">
          <p className="eyebrow">Итог</p>
          <p>{result.summary}</p>
        </div>
      </section>

      {hasAspectGroups ? (
        <div className="three-column-grid">
          <AspectList title="Плюсы" items={result.pros} tone="positive" />
          <AspectList title="Минусы" items={result.cons} tone="negative" />
          <AspectList title="Спорные темы" items={result.controversial} tone="neutral" />
        </div>
      ) : null}

      {result.aspectInsights.length ? (
        <section className="surface aspect-breakdown-section">
          <div className="section-heading">
            <h3>Разбор по аспектам</h3>
            <p className="muted">Главные темы, частота упоминаний и примеры отзывов.</p>
          </div>

          <div className="aspect-grid">
            {result.aspectInsights.map((aspect) => (
              <article key={aspect.aspect} className="aspect-card">
                <div className="aspect-card-header">
                  <div>
                    <h4>{aspect.aspect}</h4>
                    <p className="muted small">
                      Упоминания: {aspect.totalMentions} · Доминирует: {aspect.dominantSentiment}
                    </p>
                  </div>
                  <span className="pill">{formatPercent(aspect.positiveShare)} позитивных</span>
                </div>
                <div className="aspect-stats">
                  <span>+ {aspect.positiveMentions}</span>
                  <span>- {aspect.negativeMentions}</span>
                </div>
                <div className="example-columns">
                  <div>
                    <p className="eyebrow">Позитивные примеры</p>
                    <ul className="quote-list">
                      {aspect.positiveExamples.length ? (
                        aspect.positiveExamples.map((example) => <li key={example}>{example}</li>)
                      ) : (
                        <li className="muted">Нет примеров.</li>
                      )}
                    </ul>
                  </div>
                  <div>
                    <p className="eyebrow">Негативные примеры</p>
                    <ul className="quote-list">
                      {aspect.negativeExamples.length ? (
                        aspect.negativeExamples.map((example) => <li key={example}>{example}</li>)
                      ) : (
                        <li className="muted">Нет примеров.</li>
                      )}
                    </ul>
                  </div>
                </div>
              </article>
            ))}
          </div>
        </section>
      ) : null}

      {hasReviews || hasStores ? (
        <div className={`two-column-grid ${hasReviews && hasStores ? '' : 'single-column'}`}>
          {hasReviews ? (
            <section className="surface report-panel">
              <div className="section-heading">
                <h3>Отзывы в выборке</h3>
                <p className="muted">В отчёт попадают только обработанные текстовые отзывы.</p>
              </div>
              {result.productImageUrl ? (
                <div className="review-product-banner">
                  <div className="review-product-thumb">
                    <img
                      src={result.productImageUrl}
                      alt={result.productName}
                      className="product-image"
                      loading="lazy"
                    />
                  </div>
                  <div>
                    <p className="eyebrow">Товар</p>
                    <strong>{result.productName}</strong>
                  </div>
                </div>
              ) : null}
              <div className="review-list">
                {result.reviews.map((review, index) => (
                  <article key={`${review.text}-${index}`} className="review-card">
                    <div className="review-card-header">
                      <span className={`sentiment sentiment-${String(review.sentiment).toLowerCase()}`}>
                        {String(review.sentiment)}
                      </span>
                      <span className="muted small">
                        Вероятность: {Math.round(review.probability * 100)}%
                      </span>
                    </div>
                    <p>{review.text}</p>
                  </article>
                ))}
              </div>
            </section>
          ) : null}

          {hasStores ? (
            <section className="surface report-panel">
              <div className="section-heading">
                <h3>Наличие в магазинах</h3>
                <p className="muted">Доступные магазины по данным источника.</p>
              </div>
              <div className="store-availability-block">
                <div className="store-list">
                  {result.stores.slice(0, 4).map((store) => (
                    <article key={store.storeId} className="store-card">
                      <div className="store-card-header">
                        <div>
                          <h4>{getStoreDisplayName(store)}</h4>
                          {store.address ? <p className="muted small">{store.address}</p> : null}
                        </div>
                        <span className="pill">{formatStoreAvailabilityType(store.availabilityType)}</span>
                      </div>
                      <div className="store-meta-list">
                        {store.metro ? <span>Метро: {store.metro}</span> : null}
                        {store.openingHours ? <span>{store.openingHours}</span> : null}
                        {store.earliestPickupDate ? (
                          <span>Самовывоз: {formatPickupDate(store.earliestPickupDate)}</span>
                        ) : null}
                      </div>
                    </article>
                  ))}
                </div>
                <div className="inline-actions">
                  <Link
                    to="/stores-map"
                    state={{ result, backTo: location.pathname }}
                    className="primary-button"
                  >
                    Открыть магазины
                  </Link>
                </div>
              </div>
            </section>
          ) : null}
        </div>
      ) : null}
    </div>
  )
}
