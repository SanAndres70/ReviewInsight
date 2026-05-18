# ReviewInsight Frontend

## Цель работы
Цель работы — разработать frontend-приложение на React / TypeScript / Vite для сервиса ReviewInsight, которое позволяет пользователю авторизоваться, отправить ссылку на товар, получить структурированный анализ отзывов и работать с историей прошлых анализов.

Frontend является отдельным SPA-проектом внутри текущего репозитория и взаимодействует с backend только через HTTP API. Код backend-проектов, DTO-сборки и серверные классы во frontend не импортируются.

Проект объединяет:
- публичный стартовый экран;
- регистрацию и вход пользователя;
- хранение JWT-сессии на стороне клиента;
- запуск анализа товара по URL;
- отображение summary, оценки, аспектов, отзывов и наличия в магазинах;
- список истории анализов текущего пользователя;
- детальную карточку сохраненного отчета;
- повторный запуск анализа из истории;
- удаление одной записи или очистку истории.

Главная идея frontend-части — дать пользователю полноценный интерфейс для уже существующего backend API, а не отдельную демо-страницу или статический mock.

## Технологии
- React 19
- TypeScript
- Vite
- React Router
- TanStack Query
- ESLint
- CSS без отдельного UI framework

## Структура frontend

```text
ReviewInsight.Frontend
├── package.json
├── vite.config.ts
├── eslint.config.js
├── index.html
├── public
│   ├── favicon.svg
│   └── icons.svg
└── src
    ├── App.tsx
    ├── main.tsx
    ├── app
    │   ├── providers
    │   └── router
    ├── features
    │   ├── analyze
    │   ├── auth
    │   └── history
    ├── pages
    │   ├── analyze
    │   ├── auth
    │   └── history
    └── shared
        ├── api
        ├── config
        ├── lib
        ├── styles
        ├── types
        └── ui
```

## Краткое описание функций

`main.tsx`
Точка входа frontend-приложения. Подключает React, общий CSS и корневой компонент `App`.

`App.tsx`
Подключает общие providers приложения и маршрутизацию.

`AppProviders`
Оборачивает приложение в `QueryClientProvider`, `BrowserRouter` и `AuthProvider`. Здесь задается общий клиент TanStack Query для серверного состояния.

`AppRouter`
Описывает маршруты SPA:
- `/welcome` — публичный стартовый экран;
- `/login` — вход;
- `/register` — регистрация;
- `/analyze` — запуск анализа товара;
- `/history` — список истории;
- `/history/:historyEntryId` — детальный сохраненный отчет;
- `/stores-map` — экран списка магазинов.

Также содержит `ProtectedLayout`, который закрывает рабочие экраны от неавторизованных пользователей, и `PublicOnlyRoute`, который перенаправляет авторизованного пользователя с login/register на `/analyze`.

`AuthProvider`
Хранит состояние текущей сессии: JWT access token, профиль пользователя, признак завершенной проверки авторизации. При старте читает токен из storage и проверяет пользователя через `GET /api/auth/me`.

`useAuth`
Hook для доступа к auth-состоянию из страниц и компонентов.

`LandingPage`
Публичный экран `/welcome`. Показывает стартовое позиционирование ReviewInsight и ведет пользователя к входу или регистрации.

`LoginPage`
Форма входа. Отправляет `POST /api/auth/login`, сохраняет JWT и переводит пользователя в рабочую часть приложения.

`RegisterPage`
Форма регистрации. Отправляет `POST /api/auth/register`, сохраняет JWT и переводит пользователя в рабочую часть приложения.

`AppShell`
Общий layout авторизованной части: боковая навигация, пункты `Анализ` и `История`, данные текущего пользователя и кнопка выхода.

`AnalyzePage`
Главный рабочий экран. Получает client config, принимает ссылку на товар, запускает `POST /api/product/analyze-by-url`, показывает loading/error/empty состояния и передает результат в `AnalysisReport`.

`AnalysisReport`
Отрисовывает полный отчет анализа:
- товар, URL и изображение;
- оценку настроения;
- количество найденных и обработанных отзывов;
- summary;
- статус результата: новый анализ, кэш, история или повторный анализ;
- плюсы, минусы и спорные темы;
- детальный разбор по аспектам;
- отзывы в выборке;
- наличие в магазинах.

Компонент не показывает пустые секции, если backend не вернул для них данные.

`StoreMapPage`
Отдельный экран доступных магазинов для выбранного товара. Если ключ Yandex Maps не задан, экран показывает список магазинов без пустой панели карты.

`StoreMap`
Показывает магазины, ссылки на карты и, при наличии ключа Yandex Maps, может отрисовать карту. Данные магазинов нормализуются для читаемого отображения: `SHOP` превращается в `Самовывоз`, пустые адреса не выводятся.

`HistoryListPage`
Экран истории анализов. Загружает `GET /api/product/history`, поддерживает фильтр по названию товара, сортировку, пагинацию, повторный запуск анализа, удаление одной записи и очистку истории.

`HistoryCard`
Карточка одной записи истории: название товара, summary, дата, оценка, количество отзывов, магазины и действия.

`HistoryDetailPage`
Детальный экран сохраненного отчета. Загружает `GET /api/product/history/{historyEntryId}`, показывает `AnalysisReport`, позволяет удалить запись или повторно запустить анализ по этой же ссылке.

`apiClient`
Типизированная обертка над HTTP endpoints backend. Содержит методы auth, анализа, истории и client config.

`requestJson`
Низкоуровневая функция HTTP-запросов. Добавляет JSON headers, JWT Bearer token при необходимости, парсит JSON и преобразует ошибки API в читаемые сообщения.

`types/api.ts`
Frontend-типы контрактов backend API: auth DTO, профиль пользователя, результат анализа, история, магазины и client config.

`format.ts`
Форматирование оценки и процентов. Процент нормализуется, чтобы значения вида `1` отображались как `100%`, а не `10000%`.

`stores.ts`
Форматирование данных магазинов: название магазина, тип доступности, дата самовывоза.

`global.css`
Общие стили приложения: layout, auth-экраны, форма анализа, карточки отчета, история, магазины, адаптация под мобильные экраны.

## Используемые backend endpoints

### Client config

`GET /api/client-config`
Возвращает настройки UI, включая наличие ключа Yandex Maps и лимит магазинов на карте.

### Auth

`POST /api/auth/register`
Регистрация пользователя.

```json
{
  "email": "user@example.com",
  "password": "password123",
  "displayName": "User"
}
```

`POST /api/auth/login`
Вход пользователя.

```json
{
  "email": "user@example.com",
  "password": "password123"
}
```

`GET /api/auth/me`
Получение текущего пользователя по JWT.

### Product analysis

`POST /api/product/analyze-by-url`
Запуск анализа товара по ссылке.

```json
{
  "url": "https://www.mvideo.ru/products/example/reviews",
  "forceRefresh": false
}
```

Frontend отправляет этот запрос только с Bearer token.

### History

`GET /api/product/history`
Получение страницы истории. Поддерживаются параметры:
- `productName`;
- `sortBy`;
- `descending`;
- `skip`;
- `take`.

`GET /api/product/history/{historyEntryId}`
Получение полного сохраненного отчета.

`DELETE /api/product/history/{historyEntryId}`
Удаление одной записи истории.

`DELETE /api/product/history`
Очистка истории полностью или по фильтру `productName`.

`POST /api/product/history/{historyEntryId}/reanalyze`
Повторный анализ товара из истории.

## Состояния интерфейса

Frontend обрабатывает:
- неавторизованного пользователя;
- загрузку проверки сессии;
- загрузку анализа;
- пустую историю;
- отсутствие отчета;
- ошибки регистрации и входа;
- ошибки валидации URL;
- отсутствие отзывов;
- недоступность внешнего источника;
- timeout backend;
- повторный результат из истории;
- кэшированный результат;
- отсутствие магазинов;
- отсутствие Yandex Maps API key.

## Инструкция запуска frontend

1. Установить зависимости.

```bash
cd ReviewInsight.Frontend
npm install
```

2. Запустить backend.

Надежный локальный запуск backend:

```bash
dotnet build ReviewInsight.sln /p:UseAppHost=false
cd SentimentApi
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5211 dotnet bin/Debug/net8.0/SentimentApi.dll
```

3. Запустить frontend.

```bash
cd ReviewInsight.Frontend
npm run dev:local
```

Локальный адрес frontend:

```text
http://127.0.0.1:5173/
```

4. Открыть приложение.

Если пользователь не авторизован, `/` перенаправит на `/welcome`.
После входа `/` перенаправит на `/analyze`.

## Проверка качества

Сборка frontend:

```bash
cd ReviewInsight.Frontend
npm run build
```

Линтер:

```bash
cd ReviewInsight.Frontend
npm run lint
```

Ожидаемый результат:
- TypeScript компилируется без ошибок;
- Vite собирает production bundle;
- ESLint не возвращает ошибок.

## Важные ограничения

- Frontend не содержит backend-логики анализа.
- Frontend не импортирует C# DTO или backend assemblies.
- Все данные приходят через HTTP API.
- История и повторный анализ требуют JWT.
- М.Видео является основным рабочим источником данных на стороне backend.
- Если backend не запущен, auth, анализ, история и магазины работать не будут.
- Если backend вернул пустые секции отчета, frontend не показывает пустые панели.
- Если повторная ссылка уже есть в истории пользователя, backend может вернуть `cacheStatus = History`, а frontend показывает это как `Взято из истории`.

