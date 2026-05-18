import { Link } from 'react-router-dom'

export function LandingPage() {
  return (
    <main className="landing-layout">
      <header className="landing-header">
        <p className="landing-brand">ReviewInsight</p>
        <Link to="/login" className="secondary-button landing-login-button">
          Войти
        </Link>
      </header>

      <section className="landing-hero">
        <div className="landing-copy">
          <p className="landing-overline">Product Review Analysis</p>
          <h1>REVIEWINSIGHT</h1>
          <p className="landing-subtitle">Анализ отзывов по реальным ссылкам</p>
          <p className="landing-lead">
            Вставляете ссылку на товар и получаете структурированный разбор отзывов,
            ключевые аспекты, итог по настроению.
          </p>
        </div>
      </section>
    </main>
  )
}
