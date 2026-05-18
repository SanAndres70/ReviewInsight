import { requestJson } from './http'
import type {
  AnalyzeProductByUrlRequest,
  AuthResponse,
  ClientConfig,
  LoginRequest,
  ProductAnalysisHistoryPage,
  ProductAnalysisHistoryQuery,
  ProductAnalysisResult,
  RegisterRequest,
  UserProfile,
} from '../types/api'

function buildQuery(params: ProductAnalysisHistoryQuery) {
  const search = new URLSearchParams()

  if (params.productName) {
    search.set('productName', params.productName)
  }

  if (params.sortBy) {
    search.set('sortBy', params.sortBy)
  }

  if (typeof params.descending === 'boolean') {
    search.set('descending', String(params.descending))
  }

  if (typeof params.skip === 'number') {
    search.set('skip', String(params.skip))
  }

  if (typeof params.take === 'number') {
    search.set('take', String(params.take))
  }

  const query = search.toString()
  return query ? `?${query}` : ''
}

export const apiClient = {
  getClientConfig() {
    return requestJson<ClientConfig>('/api/client-config')
  },
  login(payload: LoginRequest) {
    return requestJson<AuthResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify(payload),
    })
  },
  register(payload: RegisterRequest) {
    return requestJson<AuthResponse>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify(payload),
    })
  },
  getMe(accessToken: string) {
    return requestJson<UserProfile>('/api/auth/me', {
      accessToken,
    })
  },
  analyzeProduct(accessToken: string, payload: AnalyzeProductByUrlRequest) {
    return requestJson<ProductAnalysisResult>('/api/product/analyze-by-url', {
      method: 'POST',
      accessToken,
      body: JSON.stringify(payload),
    })
  },
  getHistory(accessToken: string, query: ProductAnalysisHistoryQuery) {
    return requestJson<ProductAnalysisHistoryPage>(`/api/product/history${buildQuery(query)}`, {
      accessToken,
    })
  },
  getHistoryDetail(accessToken: string, historyEntryId: string) {
    return requestJson<ProductAnalysisResult>(`/api/product/history/${historyEntryId}`, {
      accessToken,
    })
  },
  deleteHistoryEntry(accessToken: string, historyEntryId: string) {
    return requestJson<void>(`/api/product/history/${historyEntryId}`, {
      method: 'DELETE',
      accessToken,
    })
  },
  clearHistory(accessToken: string, productName?: string) {
    const search = productName ? `?productName=${encodeURIComponent(productName)}` : ''
    return requestJson<void>(`/api/product/history${search}`, {
      method: 'DELETE',
      accessToken,
    })
  },
  reanalyzeHistoryEntry(accessToken: string, historyEntryId: string) {
    return requestJson<ProductAnalysisResult>(`/api/product/history/${historyEntryId}/reanalyze`, {
      method: 'POST',
      accessToken,
    })
  },
}
