import type { ReactNode } from 'react'

export function EmptyState({
  title,
  detail,
  action,
}: {
  title: string
  detail: string
  action?: ReactNode
}) {
  return (
    <section className="surface empty-state">
      <p className="eyebrow">Пусто</p>
      <h3>{title}</h3>
      <p className="muted">{detail}</p>
      {action ? <div>{action}</div> : null}
    </section>
  )
}
