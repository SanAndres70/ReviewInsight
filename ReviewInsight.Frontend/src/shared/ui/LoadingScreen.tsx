export function LoadingScreen({ label = 'Загрузка' }: { label?: string }) {
  return (
    <div className="screen-center">
      <div className="loading-card">
        <span className="loading-orbit" aria-hidden="true" />
        <div>
          <p className="eyebrow">ReviewInsight</p>
          <h1>{label}</h1>
          <p className="muted">Подтягиваем конфигурацию, сессию и данные анализа.</p>
        </div>
      </div>
    </div>
  )
}
