import { ApiError } from '../api/http'

const statusCopy: Record<number, { title: string; detail: string }> = {
  400: {
    title: 'Запрос отклонён',
    detail: 'Проверьте формат ссылки или обязательные поля формы.',
  },
  401: {
    title: 'Сессия недействительна',
    detail: 'Токен устарел или отсутствует. Войдите заново.',
  },
  404: {
    title: 'Отзывы не найдены',
    detail: 'Источник не вернул пригодные отзывы для анализа по этой ссылке.',
  },
  502: {
    title: 'Ошибка источника',
    detail: 'Внешний источник сейчас недоступен или заблокировал запрос.',
  },
  504: {
    title: 'Таймаут источника',
    detail: 'Источник ответил слишком поздно. Повторите запрос чуть позже.',
  },
}

function resolveCopy(error: unknown) {
  if (error instanceof ApiError) {
    const preset = statusCopy[error.status]

    if (preset) {
      return {
        title: preset.title,
        detail: error.problem?.detail || preset.detail,
      }
    }

    return {
      title: error.problem?.title || 'Ошибка API',
      detail: error.problem?.detail || error.message,
    }
  }

  if (error instanceof Error) {
    return {
      title: 'Непредвиденная ошибка',
      detail: error.message,
    }
  }

  return {
    title: 'Непредвиденная ошибка',
    detail: 'Не удалось обработать запрос.',
  }
}

export function ErrorPanel({
  error,
  title,
  compact = false,
}: {
  error: unknown
  title?: string
  compact?: boolean
}) {
  const copy = resolveCopy(error)

  return (
    <section className={`surface error-panel ${compact ? 'compact' : ''}`}>
      <p className="eyebrow">Состояние запроса</p>
      <h3>{title || copy.title}</h3>
      <p className="muted">{copy.detail}</p>
    </section>
  )
}
