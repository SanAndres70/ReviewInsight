import { useMutation } from '@tanstack/react-query'
import { useLocation } from 'react-router-dom'
import { useState, type FormEvent } from 'react'
import { apiClient } from '../../shared/api/client'
import { useAuth } from '../../features/auth/use-auth'
import { PageHeader } from '../../shared/ui/PageHeader'
import { AnalysisReport } from '../../features/analyze/AnalysisReport'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ErrorPanel } from '../../shared/ui/ErrorPanel'
import type { ProductAnalysisResult } from '../../shared/types/api'

interface AnalyzeLocationState {
  result?: ProductAnalysisResult
}

export function AnalyzePage() {
  const { accessToken } = useAuth()
  const location = useLocation()
  const locationState = (location.state as AnalyzeLocationState | null) ?? null
  const [url, setUrl] = useState('')
  const [forceRefresh] = useState(false)
  const [latestResult, setLatestResult] = useState<ProductAnalysisResult | null>(
    locationState?.result || null,
  )

  const analyzeMutation = useMutation({
    mutationFn: async () => {
      if (!accessToken) {
        throw new Error('Missing access token.')
      }

      const trimmedUrl = url.trim()

      return apiClient.analyzeProduct(accessToken, {
        url: trimmedUrl,
        forceRefresh,
      })
    },
    onSuccess: (result) => {
      setLatestResult(result)
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void analyzeMutation.mutateAsync()
  }

  return (
    <div className="page-stack">
      <PageHeader
        eyebrow="Анализ"
        title="Разберите товар по ссылке"
        description="Вставьте ссылку на страницу товара и получите сводку по отзывам, ключевые плюсы и минусы, а также детали по тональности."
      />

      <section className="surface analyze-hero">
        <div className="analyze-intro-copy">
          <p className="eyebrow">Новый анализ</p>
          <h3>Один URL на входе. Полный разбор отзывов на выходе.</h3>
        </div>
        <div className="client-config-panel">
          <span className="pill">Результат</span>
          <div className="config-grid">
            <div>
              <span>Выход</span>
              <strong>Summary, аспекты, отзывы, магазины</strong>
            </div>
          </div>
        </div>
      </section>

      <section className="surface analyze-entry-card">
        <form className="analyze-form" onSubmit={handleSubmit}>
          <label className="field grow">
            <span>Ссылка на товар</span>
            <input
              type="url"
              value={url}
              onChange={(event) => setUrl(event.target.value)}
              placeholder="https://www.mvideo.ru/products/..."
              autoComplete="url"
              required
            />
          </label>

          <button
            type="submit"
            className="primary-button analyze-submit-button"
            disabled={analyzeMutation.isPending || !url.trim()}
          >
            {analyzeMutation.isPending ? 'Анализируем...' : 'Запустить анализ'}
          </button>
        </form>

        {analyzeMutation.isPending ? (
          <div className="inline-loading-panel">
            <span className="loading-orbit inline" aria-hidden="true" />
            <div>
              <strong>Собираем отзывы и строим отчёт</strong>
            </div>
          </div>
        ) : null}

        {analyzeMutation.isError ? <ErrorPanel error={analyzeMutation.error} /> : null}
      </section>

      {latestResult ? (
        <AnalysisReport result={latestResult} title="Результат анализа" />
      ) : (
        <EmptyState
          title="Пока нет отчёта"
          detail="Вставьте ссылку на поддерживаемый товар и запустите анализ, чтобы увидеть сводку по отзывам."
        />
      )}
    </div>
  )
}
