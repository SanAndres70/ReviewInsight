# ReviewInsight Backend

## Цель работы
Цель работы — разработать backend-приложение на C# / .NET 8 Web API, которое анализирует отзывы о товаре по ссылке на страницу товара и возвращает структурированную оценку пользовательского мнения.

Проект объединяет:
- получение реальных отзывов из внешних источников по URL товара;
- анализ тональности отзывов через ML.NET или ONNX-модель;
- выделение плюсов, минусов и спорных аспектов товара;
- генерацию итогового текстового резюме;
- JWT-аутентификацию пользователей;
- сохранение пользователей, кэша анализа и истории запросов в PostgreSQL.

Главная идея backend-части — не работа с заранее подготовленным JSON-файлом, а анализ реальных отзывов по ссылке на товар. JSON-источники и sample-файлы остаются вспомогательными для отладки и тестов.

## Краткое описание функций

`Program.cs`
Точка входа в Web API. Загружает конфигурацию из `appsettings.json` и опционального `appsettings.Local.json`, регистрирует Application и Infrastructure слои, настраивает JWT Bearer authentication, Swagger, глобальную обработку ошибок, статические файлы и HTTP endpoints. При запуске может применить EF Core migrations и заполнить demo-данные, если это включено в секции `Database`.

`AddApplication(...)`
Регистрирует сервисы Application-слоя: `IAuthService`, `IProductAnalysisService`, `IAspectExtractionService`, rule-based summary generator, memory cache и настройки `AnalysisCacheOptions`.

`AddInfrastructure(...)`
Регистрирует PostgreSQL `ReviewInsightDbContext`, репозитории, внешние клиенты, источники отзывов, JWT/token/hash сервисы, нормализатор URL, sentiment providers и summary providers. Выбор ML.NET / ONNX и RuleBased / Ollama выполняется через factory-регистрации по конфигурации.

`ProductController.Analyze(...)`
Endpoint `POST /api/product/analyze-by-url`. Проверяет JWT, валидирует URL, преобразует DTO в domain request, добавляет `UserId` из токена и запускает анализ товара через `IProductAnalysisService`.

`ProductController.GetHistory(...)`
Endpoint `GET /api/product/history`. Возвращает страницу истории анализов текущего пользователя с фильтром по названию товара, сортировкой, `skip` и `take`.

`ProductController.GetHistoryReport(...)`
Endpoint `GET /api/product/history/{historyEntryId}`. Возвращает сохраненный полный отчет анализа из истории пользователя.

`ProductController.DeleteHistoryEntry(...)`
Endpoint `DELETE /api/product/history/{historyEntryId}`. Удаляет одну запись истории текущего пользователя.

`ProductController.ClearHistory(...)`
Endpoint `DELETE /api/product/history`. Очищает историю пользователя полностью или только записи, подходящие под фильтр `productName`.

`ProductController.ReanalyzeHistoryEntry(...)`
Endpoint `POST /api/product/history/{historyEntryId}/reanalyze`. Берет URL из записи истории и запускает новый анализ с `ForceRefresh = true`, обходя кэш.

`AuthController.Register(...)`
Endpoint `POST /api/auth/register`. Регистрирует пользователя, валидирует email, имя и пароль, хэширует пароль, сохраняет пользователя в PostgreSQL и возвращает JWT.

`AuthController.Login(...)`
Endpoint `POST /api/auth/login`. Проверяет email и пароль, после успешной авторизации возвращает JWT и профиль пользователя.

`AuthController.Me(...)`
Endpoint `GET /api/auth/me`. По JWT возвращает профиль текущего пользователя.

`ProductAnalysisService.AnalyzeByUrlAsync(...)`
Главный метод бизнес-логики анализа. Нормализует URL, проверяет memory cache и persistent cache, получает отзывы из подходящего источника, анализирует тональность каждого текстового отзыва, считает положительные / отрицательные / неопределенные отзывы, выделяет аспекты, генерирует summary, сохраняет результат в кэш и добавляет запись в историю пользователя.

`ProductAnalysisService.GetHistoryAsync(...)`
Возвращает историю анализов пользователя с нормализацией параметров пагинации и сортировки.

`ProductAnalysisService.GetHistoryReportAsync(...)`
Возвращает сохраненный отчет из истории и помечает его `CacheStatus = History`.

`ProductAnalysisService.DeleteHistoryEntryAsync(...)`
Удаляет одну запись истории. Если запись не найдена, выбрасывает `KeyNotFoundException`.

`ProductAnalysisService.ClearHistoryAsync(...)`
Удаляет все записи истории пользователя или записи по фильтру названия товара.

`ProductAnalysisService.ReanalyzeFromHistoryAsync(...)`
Повторно анализирует товар из истории, используя исходный URL и принудительное обновление.

`AuthService.RegisterAsync(...)`
Нормализует и валидирует email, display name и password. Проверяет уникальность email, создает пользователя, хэширует пароль и возвращает `AuthResult` с JWT.

`AuthService.LoginAsync(...)`
Нормализует email, проверяет пароль через `IPasswordHashService` и возвращает JWT при успешном входе.

`ReviewSourceRouterService.GetReviewsByUrlAsync(...)`
Определяет источник отзывов по домену URL. Для `mvideo.ru` использует `MvideoReviewSourceService`, для `eldorado.ru` — `EldoradoReviewSourceService`, остальные домены возвращают ошибку `404`.

`MvideoReviewSourceService.GetReviewsByUrlAsync(...)`
Получает отзывы М.Видео. Основной путь — внутренний BFF API М.Видео, fallback — Playwright/HTML-парсинг при необходимости. Из результата формируется `ProductReviewSet`: название товара, URL, изображение, общее количество отзывов, текстовые отзывы и доступность в магазинах.

`MvideoReviewsApiClient`
HTTP-клиент для BFF API М.Видео. Запрашивает отзывы по `productId`, обрабатывает страницы результатов и различает статусы: отсутствие отзывов, блокировку источника, timeout и upstream-ошибки.

`MvideoStoreAvailabilityClient`
Получает данные о наличии товара в магазинах М.Видео, если это включено в конфигурации.

`EldoradoReviewSourceService`
Источник для `eldorado.ru`. На текущий момент сайт блокируется antibot-защитой, поэтому backend явно возвращает ошибку внешнего источника.

`MlNetReviewSentimentService`
ML.NET-реализация анализа тональности отзыва. Используется по умолчанию при `SentimentModel:Provider = MlNet`.

`OnnxReviewSentimentService`
ONNX Runtime-реализация анализа тональности. Использует `RubertTokenizerService` и файлы модели из `SentimentApi/Data/OnnxSentiment`.

`RuleBasedAspectExtractionService.Extract(...)`
Выделяет аспекты товара из проанализированных отзывов: плюсы, минусы, спорные характеристики и детальные aspect insights с количеством положительных и отрицательных упоминаний.

`RuleBasedSummaryGenerationService.GenerateAsync(...)`
Формирует локальное rule-based резюме анализа, если LLM-провайдер не включен.

`OllamaSummaryGenerationService.GenerateAsync(...)`
Генерирует summary через локальный LLM endpoint Ollama / DeepSeek. Если результат слишком короткий или слабый, выполняется повторная попытка; при неудаче используется rule-based fallback.

`ProductAnalysisPersistenceRepository`
Работает с PostgreSQL: сохраняет persistent cache, получает кэшированные отчеты, добавляет историю пользователя, возвращает страницы истории, детали истории, удаляет записи и очищает историю.

`UserRepository`
Работает с таблицей пользователей: поиск по email, поиск по id и создание пользователя.

`GlobalExceptionHandler`
Единая обработка исключений. Преобразует исключения в `ProblemDetails` с HTTP-статусами: `400`, `401`, `404`, `409`, `502`, `504`, `500`.

## Выбранные внешние API и источники данных

### М.Видео Reviews BFF API
Основной рабочий источник отзывов — внутренний API М.Видео:

```text
GET https://www.mvideo.ru/bff/reviews/aplaut?context=product&contextId={productId}&filter=&sort=helpfulness:desc&page={page}&perPage=20
```

`productId` извлекается из ссылки на товар через `MvideoUrlHelper`. Backend получает страницы отзывов, анализирует только текстовые отзывы и учитывает, что на странице могут быть rating-only записи без текста.

Важная семантика:
- `totalReviews` — все найденные записи отзывов, включая отзывы без текста;
- `processedReviewsCount` — только текстовые отзывы, которые реально прошли анализ;
- `reviews[]` — только обработанные текстовые отзывы.

### Ollama / DeepSeek API
Для генерации расширенного summary может использоваться локальный LLM endpoint:

```text
POST http://localhost:11434/api/generate
```

Настройки задаются в секции `SummaryGeneration`: `Provider`, `Endpoint`, `Model`, `TimeoutSeconds`, `MaxAspectInsights`, `MaxReviewSnippets`.

### PostgreSQL
PostgreSQL используется как основное постоянное хранилище backend-части:
- пользователи;
- история анализов;
- persistent cache результатов анализа;
- обработанные отзывы;
- извлеченные аспекты.

## Инструкция запуска backend

1. Подготовить окружение

Нужно установить:
- .NET SDK 8;
- PostgreSQL;
- зависимости NuGet проекта;
- опционально Ollama / DeepSeek для LLM-summary;
- опционально Playwright browsers для fallback-парсинга.

2. Настроить PostgreSQL и JWT

Можно использовать переменные окружения:

```bash
export REVIEWINSIGHT_DB_CONNECTION="Host=localhost;Port=5432;Database=reviewinsight_db;Username=postgres;Password=postgres"
export REVIEWINSIGHT_JWT_SIGNING_KEY="длинный_секретный_ключ_для_JWT_минимум_32_символа"
```

Или создать `SentimentApi/appsettings.Local.json`.

Пример:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=reviewinsight_db;Username=postgres;Password=postgres"
  },
  "Jwt": {
    "Issuer": "ReviewInsight",
    "Audience": "ReviewInsight.Client",
    "SigningKey": "длинный_секретный_ключ_для_JWT_минимум_32_символа",
    "AccessTokenLifetimeMinutes": 120
  },
  "Database": {
    "ApplyMigrationsOnStartup": true,
    "SeedDemoData": false
  },
  "SentimentModel": {
    "Provider": "MlNet"
  },
  "SummaryGeneration": {
    "Provider": "RuleBased"
  }
}
```

3. Восстановить зависимости и собрать решение

```bash
dotnet restore ReviewInsight.sln
dotnet build ReviewInsight.sln /p:UseAppHost=false
```

4. Применить миграции

Если `Database:ApplyMigrationsOnStartup = true`, миграции применятся при запуске API.

Также можно применить их вручную:

```bash
dotnet ef database update --project ReviewInsight.Infrastructure --startup-project SentimentApi
```

5. Запустить API

Надежный локальный запуск:

```bash
cd SentimentApi
dotnet bin/Debug/net8.0/SentimentApi.dll
```

После запуска:
- `GET /` возвращает `ReviewInsight API is running`;
- Swagger доступен в Development окружении;
- защищенные endpoints требуют заголовок `Authorization: Bearer <token>`.

## Описание HTTP endpoints

### Auth endpoints

`POST /api/auth/register`
Регистрация пользователя.

Тело запроса:

```json
{
  "email": "user@example.com",
  "password": "Password123",
  "displayName": "User"
}
```

Ответ содержит `accessToken`, `expiresAtUtc` и объект `user`.

`POST /api/auth/login`
Авторизация пользователя.

Тело запроса:

```json
{
  "email": "user@example.com",
  "password": "Password123"
}
```

`GET /api/auth/me`
Возвращает профиль текущего пользователя. Требует JWT.

### Product analysis endpoints

`POST /api/product/analyze-by-url`
Запускает анализ товара по ссылке. Требует JWT.

Тело запроса:

```json
{
  "url": "https://www.mvideo.ru/products/...",
  "forceRefresh": false
}
```

Ключевые поля ответа:
- `productName` — название товара;
- `productImageUrl` — изображение товара, если найдено;
- `url` — URL товара;
- `totalReviews` — все найденные записи отзывов;
- `processedReviewsCount` — количество текстовых отзывов, прошедших анализ;
- `positiveCount`, `negativeCount`, `uncertainCount` — распределение тональности;
- `sentimentScore` — процент положительных отзывов среди обработанных;
- `pros`, `cons`, `controversial` — краткие списки аспектов;
- `aspectInsights` — детальная статистика по аспектам;
- `summary` — итоговое резюме;
- `summarySource` — источник summary;
- `cacheStatus` — `Miss`, `Hit`, `Bypass` или `History`;
- `stores` — данные о доступности в магазинах;
- `reviews` — обработанные текстовые отзывы с тональностью.

`GET /api/product/history`
Возвращает историю анализов текущего пользователя. Требует JWT.

Query-параметры:
- `productName` — фильтр по названию товара;
- `sortBy` — `createdAtUtc`, `sentimentScore`, `productName`;
- `descending` — направление сортировки;
- `skip` — сколько записей пропустить;
- `take` — сколько записей вернуть.

`GET /api/product/history/{historyEntryId}`
Возвращает полный отчет из истории. Требует JWT.

`DELETE /api/product/history/{historyEntryId}`
Удаляет одну запись истории. Требует JWT.

`DELETE /api/product/history`
Очищает историю текущего пользователя. Если передан `productName`, удаляет только записи по фильтру.

`POST /api/product/history/{historyEntryId}/reanalyze`
Повторно анализирует товар из истории с обходом кэша. Требует JWT.

### Client config endpoint

`GET /api/client-config`
Возвращает backend-конфигурацию, нужную клиентскому UI, например наличие Yandex Maps API key и лимит магазинов на карте.

## Схема данных

### PostgreSQL: пользователи

Для хранения пользователей используется `UserEntity`.

```csharp
public sealed class UserEntity
{
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string DisplayName { get; set; }
    public string PasswordHash { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
```

Таблица нужна для регистрации, входа, проверки JWT-профиля и связи пользователя с историей анализов.

### PostgreSQL: persistent cache анализа

Для кэша используется `CachedProductAnalysisEntity`.

```csharp
public sealed class CachedProductAnalysisEntity
{
    public Guid Id { get; set; }
    public string NormalizedUrl { get; set; }
    public string CacheKeyVersion { get; set; }
    public string ProductName { get; set; }
    public string ProductUrl { get; set; }
    public string Source { get; set; }
    public string ReportJson { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
```

Кэш позволяет повторно использовать результат анализа между запусками API. TTL задается через `AnalysisCache:AbsoluteExpirationMinutes`.

### PostgreSQL: история анализов

Для истории пользователя используется `ProductAnalysisHistoryEntity`.

```csharp
public sealed class ProductAnalysisHistoryEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string NormalizedUrl { get; set; }
    public string ProductName { get; set; }
    public string ProductUrl { get; set; }
    public string Source { get; set; }
    public string ReportJson { get; set; }
    public string Summary { get; set; }
    public string SummarySource { get; set; }
    public double SentimentScore { get; set; }
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public int AvailableStoresCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
```

История хранит краткие поля для списка и полный `ReportJson` для детального просмотра.

### PostgreSQL: обработанные отзывы

Для сохранения обработанных отзывов используется `ProcessedReviewEntity`.

```csharp
public sealed class ProcessedReviewEntity
{
    public Guid Id { get; set; }
    public Guid AnalysisId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; }
    public string Sentiment { get; set; }
    public double SentimentScore { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
```

### PostgreSQL: аспекты анализа

Для сохранения аспектов используется `AnalysisAspectEntity`.

```csharp
public sealed class AnalysisAspectEntity
{
    public Guid Id { get; set; }
    public Guid AnalysisId { get; set; }
    public string AspectText { get; set; }
    public string AspectType { get; set; }
    public int MentionCount { get; set; }
    public int PositiveMentions { get; set; }
    public int NegativeMentions { get; set; }
}
```

### DTO результата анализа

Основной ответ API формируется через `ProductAnalysisResult`.

```csharp
public class ProductAnalysisResult
{
    public string ProductName { get; set; }
    public string? ProductImageUrl { get; set; }
    public string Url { get; set; }
    public int TotalReviews { get; set; }
    public int ProcessedReviewsCount { get; set; }
    public int PositiveCount { get; set; }
    public int NegativeCount { get; set; }
    public int UncertainCount { get; set; }
    public double SentimentScore { get; set; }
    public List<string> Pros { get; set; }
    public List<string> Cons { get; set; }
    public List<string> Controversial { get; set; }
    public List<ProductAspectInsightDto> AspectInsights { get; set; }
    public string Summary { get; set; }
    public string SummarySource { get; set; }
    public string CacheStatus { get; set; }
    public int AvailableStoresCount { get; set; }
    public List<StoreAvailabilityDto> Stores { get; set; }
    public List<AnalyzedReviewDto> Reviews { get; set; }
}
```

## Примеры пользовательских сценариев

Сценарий 1. Регистрация пользователя
Пользователь отправляет `POST /api/auth/register` с email, паролем и именем. `AuthService` валидирует данные, проверяет уникальность email, хэширует пароль, сохраняет пользователя в PostgreSQL и возвращает JWT.

Сценарий 2. Авторизация пользователя
Пользователь отправляет `POST /api/auth/login`. Backend находит пользователя по email, проверяет пароль и возвращает JWT. Далее клиент передает токен в `Authorization: Bearer <token>`.

Сценарий 3. Анализ товара по ссылке М.Видео
Пользователь отправляет `POST /api/product/analyze-by-url` с URL товара. `ProductAnalysisService` нормализует URL, проверяет кэш, через `ReviewSourceRouterService` выбирает М.Видео-источник, получает реальные отзывы, анализирует тональность, выделяет аспекты, генерирует summary, сохраняет результат в кэш и историю.

Сценарий 4. Повторный запрос того же товара
Если анализ уже есть в memory cache или PostgreSQL cache и `forceRefresh = false`, backend возвращает результат с `cacheStatus = Hit`. Новая запись истории при cache hit не создается.

Сценарий 5. Принудительное обновление анализа
Пользователь отправляет `forceRefresh = true` или вызывает reanalyze из истории. Backend обходит кэш, заново получает отзывы из источника, пересчитывает анализ и сохраняет новый результат.

Сценарий 6. Просмотр истории
Пользователь вызывает `GET /api/product/history`. Backend возвращает список сохраненных анализов текущего пользователя с пагинацией, сортировкой и фильтром по названию.

Сценарий 7. Просмотр детального отчета из истории
Пользователь вызывает `GET /api/product/history/{id}`. Backend достает сохраненный `ReportJson`, возвращает полный отчет и устанавливает `cacheStatus = History`.

Сценарий 8. Удаление истории
Пользователь вызывает `DELETE /api/product/history/{id}` для одной записи или `DELETE /api/product/history` для очистки истории. Backend удаляет только данные текущего пользователя.

## Что именно извлекается из внешнего источника

Для М.Видео backend извлекает:
- идентификатор товара из URL;
- название товара;
- изображение товара, если оно доступно;
- список отзывов;
- общее количество записей отзывов;
- текстовые отзывы для анализа;
- данные о доступности товара в магазинах, если включена опция `MvideoStoreAvailability:Enabled`.

Правила обработки:
- URL должен быть абсолютным;
- поддерживаются домены `mvideo.ru` и частично `eldorado.ru`;
- неподдержанный домен возвращает `404`;
- блокировка или ошибка внешнего источника возвращает `502`;
- timeout внешнего источника возвращает `504`;
- отзывы без текста учитываются в `totalReviews`, но не попадают в `reviews[]`;
- анализ тональности выполняется только для текстовых отзывов;
- fallback Playwright не сохраняет debug-файлы, пока `MvideoReviewDebug:SaveArtifactsOnNoReviews` не включен.

## Конфигурация backend

Основные секции `appsettings.json`:

`ConnectionStrings:DefaultConnection`
Строка подключения к PostgreSQL.

`Jwt`
Настройки JWT: issuer, audience, signing key и время жизни access token.

`SentimentModel`
Выбор sentiment provider:
- `MlNet` — ML.NET модель;
- `Onnx` — ONNX Runtime модель.

`SummaryGeneration`
Выбор summary provider:
- `RuleBased` — локальная генерация без LLM;
- `LocalLlm`, `Ollama`, `DeepSeek` — генерация через `OllamaSummaryGenerationService`.

`AnalysisCache`
Включение кэша, TTL и версия ключа кэша.

`Database`
Автоматическое применение миграций и заполнение demo-данных.

`MvideoStoreAvailability`
Включение и TTL получения доступности товара в магазинах.

`MvideoReviewDebug`
Настройка сохранения debug artifacts при проблемах с отзывами.

## Обработка ошибок

Глобальная обработка ошибок реализована в `GlobalExceptionHandler`.

Соответствие исключений и HTTP-статусов:
- `ArgumentException` → `400 Bad Request`;
- `AuthenticationException` → `401 Unauthorized`;
- `UnauthorizedAccessException` → `401 Unauthorized`;
- `ConflictException` → `409 Conflict`;
- unique constraint violation в PostgreSQL → `409 Conflict`;
- `KeyNotFoundException` → `404 Not Found`;
- `HttpRequestException` → `502 Bad Gateway`;
- `TaskCanceledException` → `504 Gateway Timeout`;
- `FileNotFoundException` → `500 Internal Server Error`;
- `InvalidOperationException` → `500 Internal Server Error`;
- `DbUpdateException` → `500 Internal Server Error`.

Ответы ошибок возвращаются в формате `ProblemDetails`.

## Структура backend-проекта

`SentimentApi/Program.cs` — запуск Web API, middleware, Swagger, JWT, endpoints и миграции.

`SentimentApi/Controllers/AuthController.cs` — HTTP endpoints регистрации, входа и профиля пользователя.

`SentimentApi/Controllers/ProductController.cs` — HTTP endpoints анализа товара и истории.

`SentimentApi/Mappers` — преобразование domain models в DTO и обратно.

`SentimentApi/Models/DTO` — внешние контракты API.

`SentimentApi/Infrastructure/GlobalExceptionHandler.cs` — единая обработка ошибок.

`ReviewInsight.Application/Services/ProductAnalysisService.cs` — основная бизнес-логика анализа товара.

`ReviewInsight.Application/Services/AuthService.cs` — бизнес-логика регистрации и авторизации.

`ReviewInsight.Application/Services/RuleBasedAspectExtractionService.cs` — выделение аспектов товара.

`ReviewInsight.Application/Services/RuleBasedSummaryGenerationService.cs` — fallback summary без LLM.

`ReviewInsight.Application/Models/Domain` — domain-модели анализа, отзывов, истории, пользователей и авторизации.

`ReviewInsight.Application/Services/Interfaces` — интерфейсы Application-слоя.

`ReviewInsight.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs` — регистрация инфраструктурных зависимостей.

`ReviewInsight.Infrastructure/Persistence/ReviewInsightDbContext.cs` — EF Core контекст PostgreSQL.

`ReviewInsight.Infrastructure/Persistence/Entities` — database entities.

`ReviewInsight.Infrastructure/Persistence/Migrations` — EF Core migrations.

`ReviewInsight.Infrastructure/Services/MvideoReviewSourceService.cs` — основной источник отзывов М.Видео.

`ReviewInsight.Infrastructure/Services/MvideoReviewsApiClient.cs` — HTTP-клиент BFF API отзывов М.Видео.

`ReviewInsight.Infrastructure/Services/MvideoPlaywrightReviewSourceService.cs` — fallback через Playwright.

`ReviewInsight.Infrastructure/Services/EldoradoReviewSourceService.cs` — обработка ссылок Эльдорадо.

`ReviewInsight.Infrastructure/Services/ReviewSourceRouterService.cs` — выбор источника по домену URL.

`ReviewInsight.Infrastructure/Services/MlNetReviewSentimentService.cs` — ML.NET sentiment provider.

`ReviewInsight.Infrastructure/Services/OnnxReviewSentimentService.cs` — ONNX sentiment provider.

`ReviewInsight.Infrastructure/Services/OllamaSummaryGenerationService.cs` — LLM summary provider.

`ReviewInsight.Infrastructure/Services/ProductAnalysisPersistenceRepository.cs` — кэш и история анализа в PostgreSQL.

`ReviewInsight.Infrastructure/Services/UserRepository.cs` — работа с пользователями в PostgreSQL.

`SentimentModelTrainer` — отдельный проект для обучения и экспорта ML/ONNX модели, не импортируется в API.

## Проверка backend

Базовая проверка:

```bash
dotnet test ReviewInsight.sln
```

Ручной smoke test:

1. Запустить PostgreSQL.
2. Настроить `appsettings.Local.json` или переменные окружения.
3. Собрать backend.
4. Запустить `SentimentApi`.
5. Проверить `GET /`.
6. Зарегистрировать пользователя через `POST /api/auth/register`.
7. Вызвать `GET /api/auth/me` с JWT.
8. Вызвать `POST /api/product/analyze-by-url` с ссылкой М.Видео.
9. Проверить `GET /api/product/history`.
