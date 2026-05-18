export interface ProblemDetailsDto {
  title?: string
  detail?: string
  status?: number
}

export interface UserProfile {
  id: string
  email: string
  displayName: string
  createdAtUtc: string
}

export interface AuthResponse {
  accessToken: string
  expiresAtUtc: string
  user: UserProfile
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RegisterRequest {
  email: string
  password: string
  displayName: string
}

export interface AnalyzeProductByUrlRequest {
  url: string
  forceRefresh: boolean
}

export interface ProductAspectInsight {
  aspect: string
  positiveMentions: number
  negativeMentions: number
  totalMentions: number
  positiveShare: number
  negativeShare: number
  dominantSentiment: string
  positiveExamples: string[]
  negativeExamples: string[]
}

export interface StoreAvailability {
  storeId: string
  name: string
  address: string
  metro: string
  openingHours: string
  storeUrl: string
  mapQuery: string
  availabilityType: string
  earliestPickupDate: string
  isOpen24Hours: boolean
  latitude: number | null
  longitude: number | null
}

export interface AnalyzedReview {
  text: string
  sentiment: string
  probability: number
}

export interface ProductAnalysisResult {
  productName: string
  productImageUrl?: string | null
  url: string
  totalReviews: number
  processedReviewsCount: number
  positiveCount: number
  negativeCount: number
  uncertainCount: number
  sentimentScore: number
  pros: string[]
  cons: string[]
  controversial: string[]
  aspectInsights: ProductAspectInsight[]
  summary: string
  summarySource: string
  cacheStatus: string
  availableStoresCount: number
  stores: StoreAvailability[]
  reviews: AnalyzedReview[]
}

export interface ProductAnalysisHistoryItem {
  id: string
  normalizedUrl: string
  productName: string
  productUrl: string
  summary: string
  summarySource: string
  sentimentScore: number
  totalReviews: number
  processedReviewsCount: number
  positiveCount: number
  negativeCount: number
  uncertainCount: number
  availableStoresCount: number
  createdAtUtc: string
}

export interface ProductAnalysisHistoryPage {
  productNameQuery: string
  sortBy: string
  descending: boolean
  skip: number
  take: number
  totalCount: number
  items: ProductAnalysisHistoryItem[]
}

export interface ProductAnalysisHistoryQuery {
  productName?: string
  sortBy?: string
  descending?: boolean
  skip?: number
  take?: number
}

export interface ClientConfig {
  yandexMapsApiKey: string
  hasYandexMapsApiKey: boolean
  maxStoresOnMap: number
}
