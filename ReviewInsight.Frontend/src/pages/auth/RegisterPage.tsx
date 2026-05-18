import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { AuthPageFrame } from '../../features/auth/AuthPageFrame'
import { useAuth } from '../../features/auth/use-auth'
import { ErrorPanel } from '../../shared/ui/ErrorPanel'

export function RegisterPage() {
  const { register } = useAuth()
  const navigate = useNavigate()
  const [displayName, setDisplayName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [error, setError] = useState<unknown>(null)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError(null)
    setIsSubmitting(true)

    try {
      await register({ displayName, email, password })
      navigate('/analyze', { replace: true })
    } catch (submitError) {
      setError(submitError)
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <AuthPageFrame
      title="Создать аккаунт"
      subtitle=""
      switchLabel="Уже зарегистрированы?"
      switchHref="/login"
      switchText="Перейти ко входу"
    >
      <form className="auth-form" onSubmit={handleSubmit}>
        <label className="field">
          <span>Имя</span>
          <input
            type="text"
            value={displayName}
            onChange={(event) => setDisplayName(event.target.value)}
            placeholder="Андрей"
            autoComplete="name"
            required
          />
        </label>

        <label className="field">
          <span>Email</span>
          <input
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="you@example.com"
            autoComplete="email"
            required
          />
        </label>

        <label className="field">
          <span>Пароль</span>
          <input
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            placeholder="Минимум 8 символов, буквы и цифры"
            autoComplete="new-password"
            required
          />
        </label>

        <button type="submit" className="primary-button auth-submit-button" disabled={isSubmitting}>
          {isSubmitting ? 'Создаём аккаунт...' : 'Зарегистрироваться'}
        </button>
      </form>

      {error ? <ErrorPanel error={error} compact /> : null}
    </AuthPageFrame>
  )
}
