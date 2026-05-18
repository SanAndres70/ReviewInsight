import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState, type FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { apiClient } from '../../shared/api/client'
import { useAuth } from '../../features/auth/use-auth'
import { PageHeader } from '../../shared/ui/PageHeader'
import { ErrorPanel } from '../../shared/ui/ErrorPanel'
import { EmptyState } from '../../shared/ui/EmptyState'
import { HistoryCard } from '../../features/history/HistoryCard'

const PAGE_SIZE = 12

export function HistoryListPage() {
  const { accessToken } = useAuth()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const [searchDraft, setSearchDraft] = useState(searchParams.get('productName') || '')

  const productName = searchParams.get('productName') || ''
  const sortBy = searchParams.get('sortBy') || 'createdAtUtc'
  const descending = searchParams.get('descending') !== 'false'
  const rawPage = Number(searchParams.get('page') || '1')
  const page = Number.isFinite(rawPage) && rawPage > 0 ? rawPage : 1
  const skip = (Math.max(1, page) - 1) * PAGE_SIZE

  const historyQuery = useQuery({
    queryKey: ['history', productName, sortBy, descending, page],
    queryFn: async () => {
      if (!accessToken) {
        throw new Error('Missing access token.')
      }

      return apiClient.getHistory(accessToken, {
        productName,
        sortBy,
        descending,
        skip,
        take: PAGE_SIZE,
      })
    },
  })

  const deleteMutation = useMutation({
    mutationFn: async (historyEntryId: string) => {
      if (!accessToken) {
        throw new Error('Missing access token.')
      }

      return apiClient.deleteHistoryEntry(accessToken, historyEntryId)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['history'] })
    },
  })

  const clearMutation = useMutation({
    mutationFn: async () => {
      if (!accessToken) {
        throw new Error('Missing access token.')
      }

      return apiClient.clearHistory(accessToken, productName || undefined)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['history'] })
    },
  })

  const reanalyzeMutation = useMutation({
    mutationFn: async (historyEntryId: string) => {
      if (!accessToken) {
        throw new Error('Missing access token.')
      }

      return apiClient.reanalyzeHistoryEntry(accessToken, historyEntryId)
    },
    onSuccess: async (result) => {
      await queryClient.invalidateQueries({ queryKey: ['history'] })
      navigate('/analyze', { state: { result } })
    },
  })

  const totalPages = useMemo(() => {
    if (!historyQuery.data) {
      return 1
    }

    return Math.max(1, Math.ceil(historyQuery.data.totalCount / PAGE_SIZE))
  }, [historyQuery.data])

  function updateParams(next: Record<string, string | null>) {
    const params = new URLSearchParams(searchParams)

    for (const [key, value] of Object.entries(next)) {
      if (!value) {
        params.delete(key)
      } else {
        params.set(key, value)
      }
    }

    setSearchParams(params)
  }

  function handleSearchSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    updateParams({
      productName: searchDraft || null,
      page: '1',
    })
  }

  const isMutating =
    deleteMutation.isPending || clearMutation.isPending || reanalyzeMutation.isPending

  return (
    <div className="page-stack">
      <PageHeader
        eyebrow="История"
        title="Сохранённые отчёты"
        description="Все прошлые анализы текущего пользователя: поиск по товарам, сортировка, повторный запуск и удаление отчётов."
        actions={
          <button
            type="button"
            className="danger-button"
            onClick={() => clearMutation.mutate()}
            disabled={isMutating || (historyQuery.data?.totalCount ?? 0) === 0}
          >
            {clearMutation.isPending ? 'Очищаем...' : productName ? 'Очистить фильтр' : 'Очистить всё'}
          </button>
        }
      />

      <section className="surface history-hero">
        <div>
          <p className="eyebrow">Библиотека отчётов</p>
          <h3>Возвращайтесь к прошлым анализам без повторного ввода ссылки.</h3>
          <p className="muted">
            Здесь сохраняются готовые отчёты, из которых можно быстро открыть детали,
            перезапустить анализ или удалить запись из истории.
          </p>
        </div>
        <div className="history-summary-grid">
          <div>
            <span>Записей</span>
            <strong>{historyQuery.data?.totalCount ?? '...'}</strong>
          </div>
          <div>
            <span>Фильтр</span>
            <strong>{productName || 'Не задан'}</strong>
          </div>
        </div>
      </section>

      <section className="surface history-toolbar-card">
        <form className="history-toolbar" onSubmit={handleSearchSubmit}>
          <label className="field grow">
            <span>Поиск по товару</span>
            <input
              type="text"
              value={searchDraft}
              onChange={(event) => setSearchDraft(event.target.value)}
              placeholder="Например, Samsung или Dyson"
            />
          </label>

          <label className="field">
            <span>Сортировка</span>
            <select
              value={sortBy}
              onChange={(event) => updateParams({ sortBy: event.target.value, page: '1' })}
            >
              <option value="createdAtUtc">Дата создания</option>
              <option value="sentimentScore">Оценка настроения</option>
              <option value="productName">Название товара</option>
            </select>
          </label>

          <label className="field">
            <span>Порядок</span>
            <select
              value={descending ? 'desc' : 'asc'}
              onChange={(event) =>
                updateParams({
                  descending: String(event.target.value === 'desc'),
                  page: '1',
                })
              }
            >
              <option value="desc">Сначала новые</option>
              <option value="asc">Сначала старые</option>
            </select>
          </label>

          <button type="submit" className="primary-button history-apply-button">
            Применить
          </button>
        </form>
      </section>

      {historyQuery.isLoading ? (
        <section className="surface inline-loading-panel block">
          <span className="loading-orbit inline" aria-hidden="true" />
          <div>
            <strong>Загружаем историю</strong>
            <p className="muted">Подтягиваем сохранённые отчёты и параметры текущего фильтра.</p>
          </div>
        </section>
      ) : null}
      {historyQuery.isError ? <ErrorPanel error={historyQuery.error} /> : null}
      {deleteMutation.isError ? <ErrorPanel error={deleteMutation.error} compact /> : null}
      {clearMutation.isError ? <ErrorPanel error={clearMutation.error} compact /> : null}
      {reanalyzeMutation.isError ? <ErrorPanel error={reanalyzeMutation.error} compact /> : null}

      {historyQuery.data && historyQuery.data.items.length === 0 ? (
        <EmptyState
          title="История пуста"
          detail="После первого анализа здесь появятся сохранённые отчёты."
        />
      ) : null}

      {historyQuery.data?.items.length ? (
        <>
          <div className="history-list">
            {historyQuery.data.items.map((item) => (
              <HistoryCard
                key={item.id}
                item={item}
                isBusy={isMutating}
                onDelete={(historyEntryId) => deleteMutation.mutate(historyEntryId)}
                onReanalyze={(historyEntryId) => reanalyzeMutation.mutate(historyEntryId)}
              />
            ))}
          </div>

          <section className="surface pagination-bar">
            <span className="muted">
              Всего: {historyQuery.data.totalCount} · Страница {page} из {totalPages}
            </span>
            <div className="pagination-actions">
              <button
                type="button"
                className="ghost-button"
                disabled={page <= 1}
                onClick={() => updateParams({ page: String(page - 1) })}
              >
                Назад
              </button>
              <button
                type="button"
                className="ghost-button"
                disabled={page >= totalPages}
                onClick={() => updateParams({ page: String(page + 1) })}
              >
                Вперёд
              </button>
            </div>
          </section>
        </>
      ) : null}
    </div>
  )
}
