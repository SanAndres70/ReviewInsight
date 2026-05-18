import { appConfig } from '../config/env'
import type { ProblemDetailsDto } from '../types/api'

export class ApiError extends Error {
  status: number
  problem: ProblemDetailsDto | null

  constructor(status: number, message: string, problem: ProblemDetailsDto | null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

interface RequestOptions extends RequestInit {
  accessToken?: string | null
}

function buildUrl(path: string) {
  if (appConfig.apiBaseUrl) {
    return new URL(path, appConfig.apiBaseUrl).toString()
  }

  return path
}

export async function requestJson<T>(path: string, options: RequestOptions = {}) {
  const headers = new Headers(options.headers)
  headers.set('Accept', 'application/json')

  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  if (options.accessToken) {
    headers.set('Authorization', `Bearer ${options.accessToken}`)
  }

  const response = await fetch(buildUrl(path), {
    ...options,
    headers,
  })

  if (response.status === 204) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') || ''
  const isJson = contentType.includes('application/json')
  const payload = isJson ? await response.json() : await response.text()

  if (!response.ok) {
    const problem = typeof payload === 'object' ? (payload as ProblemDetailsDto) : null
    const fallbackMessage = typeof payload === 'string' ? payload : response.statusText
    const message = problem?.detail || problem?.title || fallbackMessage || 'API request failed'
    throw new ApiError(response.status, message, problem)
  }

  return payload as T
}
