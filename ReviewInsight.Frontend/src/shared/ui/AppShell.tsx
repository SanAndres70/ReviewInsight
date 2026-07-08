import { NavLink } from 'react-router-dom'
import type { PropsWithChildren } from 'react'
import { useAuth } from '../../features/auth/use-auth'

export function AppShell({ children }: PropsWithChildren) {
  const { currentUser, logout } = useAuth()

  return (
    <div className="app-shell">
      <aside className="sidebar surface">
        <div className="brand-block">
          <p className="eyebrow">ReviewInsight</p>
          <h1>Анализ отзывов по ссылкам</h1>
        </div>

        <nav className="sidebar-nav">
          <NavLink
            to="/analyze"
            className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}
          >
            Анализ
          </NavLink>
          <NavLink
            to="/history"
            className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}
          >
            История
          </NavLink>
        </nav>

        <div className="sidebar-footer">
          <div>
            <p className="sidebar-user">{currentUser?.displayName}</p>
            <p className="muted small">{currentUser?.email}</p>
          </div>
          <button type="button" className="ghost-button" onClick={logout}>
            Выйти
          </button>
        </div>
      </aside>

      <main className="main-content">{children}</main>
    </div>
  )
}
