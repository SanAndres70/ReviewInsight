# Отчет по лабораторной работе №5 Попов Андрей

## Тема: Разработка пользовательского интерфейса web-приложения и его интеграция с серверной частью для сервиса анализа отзывов ReviewInsight

### 1. Разработана клиентская часть SPA-приложения.

- [Исходный код фронтенда](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/tree/feature/frontend/ReviewInsight.Frontend?ref_type=heads)

Frontend реализован как отдельный React / TypeScript / Vite проект внутри общего репозитория. Приложение работает как SPA и взаимодействует с backend только через HTTP API.

### 2. Реализованы основные страницы приложения.

- [Страницы frontend-приложения](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/tree/feature/frontend/ReviewInsight.Frontend/src/pages?ref_type=heads)

Реализованы страницы:

- публичный стартовый экран `/welcome`;
- вход пользователя `/login`;
- регистрация пользователя `/register`;
- анализ товара по ссылке `/analyze`;
- история анализов `/history`;
- детальный отчет из истории `/history/:historyEntryId`;
- экран магазинов `/stores-map`.

### 3. Реализовано API-взаимодействие с backend.

- [API-клиент frontend](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/tree/feature/frontend/ReviewInsight.Frontend/src/shared/api?ref_type=heads)
- [Типы API-контрактов](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/shared/types/api.ts?ref_type=heads)

Frontend интегрирован со следующими endpoint-ами:

- `POST /api/auth/register`;
- `POST /api/auth/login`;
- `GET /api/auth/me`;
- `GET /api/client-config`;
- `POST /api/product/analyze-by-url`;
- `GET /api/product/history`;
- `GET /api/product/history/{historyEntryId}`;
- `DELETE /api/product/history/{historyEntryId}`;
- `DELETE /api/product/history`;
- `POST /api/product/history/{historyEntryId}/reanalyze`.

### 4. Реализована авторизация пользователя.

- [Auth context](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/tree/feature/frontend/ReviewInsight.Frontend/src/features/auth?ref_type=heads)
- [Protected routing](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/app/router/AppRouter.tsx?ref_type=heads)

После входа или регистрации frontend сохраняет JWT access token, проверяет текущего пользователя через `GET /api/auth/me` и закрывает рабочие страницы от неавторизованного доступа.

### 5. Реализован сценарий анализа товара по ссылке.

- [AnalyzePage.tsx](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/pages/analyze/AnalyzePage.tsx?ref_type=heads)
- [AnalysisReport.tsx](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/features/analyze/AnalysisReport.tsx?ref_type=heads)

Пользователь может вставить ссылку на товар, запустить анализ и получить структурированный отчет: общую оценку, краткое summary, плюсы, минусы, спорные аспекты, обработанные отзывы, данные о наличии в магазинах.

### 6. Реализована история анализов.

- [HistoryListPage.tsx](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/pages/history/HistoryListPage.tsx?ref_type=heads)
- [HistoryDetailPage.tsx](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/pages/history/HistoryDetailPage.tsx?ref_type=heads)
- [HistoryCard.tsx](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/features/history/HistoryCard.tsx?ref_type=heads)

История поддерживает просмотр списка отчетов, фильтрацию по названию товара, сортировку, пагинацию, просмотр детального отчета, повторный анализ, удаление одной записи и очистку истории.

### 7. Реализованы переиспользуемые UI-компоненты.

- [UI-компоненты](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/tree/feature/frontend/ReviewInsight.Frontend/src/shared/ui?ref_type=heads)

Вынесены общие элементы интерфейса: layout авторизованной части, заголовок страницы, экран загрузки, панель ошибки и пустое состояние.

### 8. Реализован адаптивный дизайн.

- [global.css](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/shared/styles/global.css?ref_type=heads)

Интерфейс адаптирован под desktop и мобильные экраны. Для приложения реализованы отдельные состояния загрузки, ошибок, пустой истории, отсутствия отзывов, timeout backend, недоступности внешнего источника и отсутствия Yandex Maps API key.

### 9. Настроена интеграция с backend через Vite proxy и конфигурацию клиента.

- [Program.cs](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/SentimentApi/Program.cs?ref_type=heads)
- [vite.config.ts](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/vite.config.ts?ref_type=heads)
- [Конфигурация frontend](https://git.iu7.bmstu.ru/pap24s096/techinsight_server/-/blob/feature/frontend/ReviewInsight.Frontend/src/shared/config/env.ts?ref_type=heads)

Backend предоставляет `GET /api/client-config`, через который frontend получает настройки клиентской части. Для локального запуска frontend использует Vite proxy для запросов `/api`, а также поддерживает настройку base URL через переменную окружения.

### 10. Видео-демонстрация работоспособности приложения.

- [Ссылка на видео](https://disk.yandex.ru/d/3sJJHfYKEHGknQ)
