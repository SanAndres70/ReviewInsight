import { Link } from 'react-router-dom'
import type { PropsWithChildren } from 'react'

export function AuthPageFrame({
  title,
  subtitle,
  switchLabel,
  switchHref,
  switchText,
  children,
}: PropsWithChildren<{
  title: string
  subtitle: string
  switchLabel: string
  switchHref: string
  switchText: string
}>) {
  return (
    <main className="auth-screen">
      <header className="auth-screen-header">
        <Link to="/welcome" className="landing-brand-link">
          ReviewInsight
        </Link>
      </header>

      <section className="auth-panel auth-panel-single">
        <div className="surface auth-card">
          <p className="eyebrow">Access</p>
          <h2>{title}</h2>
          {subtitle ? <p className="muted auth-card-subtitle">{subtitle}</p> : null}
          {children}
          <p className="auth-switch">
            {switchLabel} <Link to={switchHref}>{switchText}</Link>
          </p>
        </div>
      </section>
    </main>
  )
}
