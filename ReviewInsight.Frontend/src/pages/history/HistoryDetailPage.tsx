import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { apiClient } from '../../shared/api/client'
import { useAuth } from '../../features/auth/use-auth'
import { PageHeader } from '../../shared/ui/PageHeader'
import { ErrorPanel } from '../../shared/ui/ErrorPanel'
import { AnalysisReport } from '../../features/analyze/AnalysisReport'
import { EmptyState } from '../../shared/ui/EmptyState'

export function HistoryDetailPage() {
  const { historyEntryId } = useParams<{ historyEntryId: string }>()
  const { accessToken } = useAuth()
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  const detailQuery = useQuery({
    queryKey: ['history-detail', historyEntryId],
    queryFn: async () => {
      if (!accessToken || !historyEntryId) {
        throw new Error('Missing history entry context.')
      }

      return apiClient.getHistoryDetail(accessToken, historyEntryId)
    },
    enabled: Boolean(accessToken && historyEntryId),
  })

  const deleteMutation = useMutation({
    mutationFn: async () => {
      if (!accessToken || !historyEntryId) {
        throw new Error('Missing history entry context.')
      }

      return apiClient.deleteHistoryEntry(accessToken, historyEntryId)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['history'] })
      navigate('/history', { replace: true })
    },
  })

  const reanalyzeMutation = useMutation({
    mutationFn: async () => {
      if (!accessToken || !historyEntryId) {
        throw new Error('Missing history entry context.')
      }

      return apiClient.reanalyzeHistoryEntry(accessToken, historyEntryId)
    },
    onSuccess: async (result) => {
      queryClient.setQueryData(['history-detail', historyEntryId], result)
      await queryClient.invalidateQueries({ queryKey: ['history'] })
    },
  })

  return (
    <div className="page-stack">
      <PageHeader
        eyebrow="Детали отчёта"
        title="Сохранённый анализ"
        actions={
          <div className="inline-actions">
            <Link className="secondary-button" to="/history">
              К истории
            </Link>
            <button
              type="button"
              className="ghost-button"
              onClick={() => reanalyzeMutation.mutate()}
              disabled={reanalyzeMutation.isPending || deleteMutation.isPending}
            >
              {reanalyzeMutation.isPending ? 'Перезапускаем...' : 'Запустить заново'}
            </button>
            <button
              type="button"
              className="danger-button"
              onClick={() => deleteMutation.mutate()}
              disabled={reanalyzeMutation.isPending || deleteMutation.isPending}
            >
              {deleteMutation.isPending ? 'Удаляем...' : 'Удалить'}
            </button>
          </div>
        }
      />

      <section className="surface history-detail-hero">
        <div>
          <p className="eyebrow">История пользователя</p>
          <h3>Откройте сохранённый отчёт или обновите его по текущим данным.</h3>
          <p className="muted">
            После повторного анализа карточка обновится на этой странице,
            а история получит свежий результат.
          </p>
        </div>
      </section>

      {detailQuery.isLoading ? (
        <section className="surface inline-loading-panel block">
          <span className="loading-orbit inline" aria-hidden="true" />
          <div>
            <strong>Загружаем отчёт</strong>
            <p className="muted">Получаем сохранённый анализ и связанные данные из истории.</p>
          </div>
        </section>
      ) : null}
      {detailQuery.isError ? <ErrorPanel error={detailQuery.error} /> : null}
      {deleteMutation.isError ? <ErrorPanel error={deleteMutation.error} compact /> : null}
      {reanalyzeMutation.isError ? <ErrorPanel error={reanalyzeMutation.error} compact /> : null}

      {detailQuery.data ? (
        <AnalysisReport
          result={detailQuery.data}
          title={reanalyzeMutation.isSuccess ? 'Обновлённый результат' : 'Сохранённый результат'}
        />
      ) : null}

      {!detailQuery.isLoading && !detailQuery.isError && !detailQuery.data ? (
        <EmptyState title="Отчёт не найден" detail="Запрошенная запись истории не вернулась из API." />
      ) : null}
    </div>
  )
}
