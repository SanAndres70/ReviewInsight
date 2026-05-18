import { Link } from 'react-router-dom'
import type { ProductAnalysisHistoryItem } from '../../shared/types/api'
import { formatDateTime, formatScore } from '../../shared/lib/format'

export function HistoryCard({
  item,
  onDelete,
  onReanalyze,
  isBusy,
}: {
  item: ProductAnalysisHistoryItem
  onDelete: (id: string) => void
  onReanalyze: (id: string) => void
  isBusy: boolean
}) {
  return (
    <article className="surface history-card">
      <div className="history-card-main">
        <div className="history-card-title">
          <div>
            <p className="eyebrow">Сохранённый отчёт</p>
            <h3>{item.productName}</h3>
          </div>
          <span className="pill">Оценка {formatScore(item.sentimentScore)}</span>
        </div>
        <p className="muted">{item.summary}</p>
        <div className="history-stats">
          <span>{formatDateTime(item.createdAtUtc)}</span>
          <span>{item.processedReviewsCount} текстовых отзывов</span>
          <span>{item.availableStoresCount} магазинов</span>
          <span>{item.summarySource}</span>
        </div>
      </div>

      <div className="history-card-actions">
        <Link className="secondary-button" to={`/history/${item.id}`}>
          Открыть
        </Link>
        <button
          type="button"
          className="ghost-button"
          onClick={() => onReanalyze(item.id)}
          disabled={isBusy}
        >
          Повторить
        </button>
        <button
          type="button"
          className="danger-button"
          onClick={() => onDelete(item.id)}
          disabled={isBusy}
        >
          Удалить
        </button>
      </div>
    </article>
  )
}
