import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import type { ReactElement } from 'react'
import { AnalyzePage } from '../../pages/analyze/AnalyzePage'
import { StoreMapPage } from '../../pages/analyze/StoreMapPage'
import { HistoryDetailPage } from '../../pages/history/HistoryDetailPage'
import { HistoryListPage } from '../../pages/history/HistoryListPage'
import { LandingPage } from '../../pages/auth/LandingPage'
import { LoginPage } from '../../pages/auth/LoginPage'
import { RegisterPage } from '../../pages/auth/RegisterPage'
import { useAuth } from '../../features/auth/use-auth'
import { AppShell } from '../../shared/ui/AppShell'
import { LoadingScreen } from '../../shared/ui/LoadingScreen'

function ProtectedLayout() {
  const { isAuthResolved, isAuthenticated } = useAuth()
  const location = useLocation()

  if (!isAuthResolved) {
    return <LoadingScreen label="Проверяем сессию" />
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  }

  return (
    <AppShell>
      <Outlet />
    </AppShell>
  )
}

function PublicOnlyRoute({ children }: { children: ReactElement }) {
  const { isAuthResolved, isAuthenticated } = useAuth()

  if (!isAuthResolved) {
    return <LoadingScreen label="Проверяем сессию" />
  }

  if (isAuthenticated) {
    return <Navigate to="/analyze" replace />
  }

  return children
}

function RootRedirect() {
  const { isAuthResolved, isAuthenticated } = useAuth()

  if (!isAuthResolved) {
    return <LoadingScreen label="Инициализируем приложение" />
  }

  return <Navigate to={isAuthenticated ? '/analyze' : '/welcome'} replace />
}

export function AppRouter() {
  return (
    <Routes>
      <Route path="/" element={<RootRedirect />} />
      <Route
        path="/welcome"
        element={
          <PublicOnlyRoute>
            <LandingPage />
          </PublicOnlyRoute>
        }
      />
      <Route
        path="/login"
        element={
          <PublicOnlyRoute>
            <LoginPage />
          </PublicOnlyRoute>
        }
      />
      <Route
        path="/register"
        element={
          <PublicOnlyRoute>
            <RegisterPage />
          </PublicOnlyRoute>
        }
      />
      <Route element={<ProtectedLayout />}>
        <Route path="/analyze" element={<AnalyzePage />} />
        <Route path="/stores-map" element={<StoreMapPage />} />
        <Route path="/history" element={<HistoryListPage />} />
        <Route path="/history/:historyEntryId" element={<HistoryDetailPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
