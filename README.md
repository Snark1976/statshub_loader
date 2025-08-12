# StatsHubLoader

## Описание

StatsHubLoader — это приложение для выгрузки данных с маркетплейсов (Wildberries, Ozon, Яндекс Маркет) через их API и сохранения в ClickHouse. Проект
разработан на .NET 9.0 с использованием C# 13 и предназначен для создания масштабируемой системы, которая позволит другим проектам анализировать
данные и строить дашборды. На начальном этапе реализована интеграция с Wildberries, с планом добавления Ozon и Яндекс Маркет.

### Основные компоненты

- **API-клиенты маркетплейсов**: Интеграция с API Wildberries (`WbApiClient`), с будущей поддержкой Ozon (`OzonApiClient`) и Яндекс Маркет
  (`YmApiClient`).
- **RabbitMQ**: Асинхронная обработка задач через очередь сообщений (`statshub_queue`).
- **Redis**: Кэширование (`RedisCache`) и распределённые блокировки (`DistributedLockViaRedis`).
- **ClickHouse**: Хранение больших объёмов данных с высокой производительностью (`ClickHouseRepository`).
- **Docker Compose**: Управление сервисами (приложение, RabbitMQ, Redis, ClickHouse).

### Технологии

- `ASP.NET 9.0`
- `RabbitMQ`
- `Redis`
- `ClickHouse`
- `Docker` и `Docker Compose`

### Структура проекта

```
StatsHubLoader/
├── src/
│   ├── StatsHubLoader.Application/
│   │   ├── Collectors/
│   │   │   └── Wildberries/                        # Сборщики данных Wildberries
│   │   ├── DistributedLock.cs                      # Распределенная блокировка обработки селлеров
│   │   ├── RedisDistributedLockFactory.cs          # Фабрика распределённых блокировок
│   │   └── StatsCollectorFactory.cs                # Фабрика сборщиков данных
│   ├── StatsHubLoader.Domain/
│   │   ├── DTO/                                    # Например, объекты, получаемые от маркетплейсов. 
│   │   ├── Exceptions/                             # Исключения. 
│   │   ├── Entities/                               # Основные сущности, в том числе объекты ClickHouse
│   │   │   └── SellerTask.cs                       # Сущность для задач продавца
│   │   └── Interfaces/
│   │       ├── ICache.cs                           # Интерфейс кэширования
│   │       ├── IDistributedLock.cs                 # Интерфейс распределённой блокировки
│   │       ├── IDistributedLockFactory.cs          # Фабрика блокировок
│   │       ├── IMessageConsumer.cs                 # Интерфейс потребителя сообщений
│   │       ├── IRateLimiterPool.cs                 # Интерфейс частоты запросов
│   │       ├── IRepository.cs                      # Интерфейс репозитория
│   │       ├── IStatsCollector.cs                  # Интерфейс сборщика данных
│   │       └── IStatsCollectorFactory.cs           # Фабрика сборщиков
│   ├── StatsHubLoader.Infrastructure/
│   │   ├── DataBase/
│   │   │   ├── Attributes/                         # Атрибуты моделей Clichouse
│   │   │   ├── Enums/                              # Перечисления для репозитория Clickhous
│   │   │   ├── ClickHouseQueryBuilder.cs           # Настройки ClickHouse
│   │   │   └── ClickHouseRepository.cs             # Репозиторий для ClickHouse
│   │   ├── DistributedCache/
│   │   │   ├── RedisCache.cs                       # Кэш на основе Redis
│   │   │   └── RedisConnectionFactory.cs           # Фабрика подключений Redis
│   │   ├── Http/
│   │   │   ├── ApiClients/                         # Клиенты доступа к внешним API
│   │   │   ├── CustomHttpHandler.cs                # Кастомный HTTP-обработчик
│   │   │   ├── CustomHttpHandlerConfiguration.cs
│   │   │   ├── HttpMetrics.cs                      # Менеджер метрик HTTP-запросов
│   │   │   ├── HttpRequestOptionsExtensions.cs     # Расширение стандартного HTTP-запроса
│   │   │   ├── HttpServiceCollectionExtensions.cs  # Регистрация служб, связанных с HTTP-обработчиком
│   │   │   ├── RateLimiterPool.cs                  # Ограничитель частоты HTTP-запросов
│   │   │   └── ResiliencePipelineFactory.cs        # Политики повторений запросов при сбоях
│   │   ├── MessagingQueue/
│   │   │   ├── RabbitMqConfiguration.cs            # Настройки RabbitMQ
│   │   │   └── RabbitMqConsumer.cs                 # Потребитель сообщений RabbitMQ
│   └── StatsHubLoader.Worker/
│       ├── Endpoints/                              # Логика воркера
│       │   └── DebugEndpoints.cs                   # Енпоинты для отладки
│       ├── Worker.cs                               # Логика воркера
│       ├── WorkerConfiguration.cs                  # Настройки воркера
│       ├── Program.cs                              # Точка входа
│       ├── appsettings.json                        # Базовая конфигурация
│       └── appsettings.Development.json            # Подстройка конфигурации под текущее окружение
├── tests/
│   └── StatsHubLoader.Tests/
│       ├── Infrastructure/                         # Классы, необходимые для запуска тестов
│       ├── IntegrationTests/                       # Тесты, использующие внение зависимости (напр., контейнеры)
│       └── UnitTests/                              # Тесты без внешних зависимостей
├── .env                                            # Подстройка конфигурации под запуск в контейнерах
├── Dockerfile                                      # Docker-образ приложения
├── docker-compose.yml                              # Конфигурация для разработки
├── docker-compose.prod.yml                         # Переопределения для продакшена
├── StatsHubLoader.sln                              # Файл решения
└── README.md                                       # Документация
```

## Установка и настройка

### Требования

- Docker и Docker Compose
- .NET SDK 9.0
- Git

### Клонирование репозитория

```bash
  git clone https://github.com/statshub-ru/-statshub_loader.git
  cd statshub_loader
```

### Конфигурация

- Конфигурация задается в файлах `appsettings.json` и `appsettings.Development.json`(находятся в `src/StatsHubLoader.Worker/`) и `.env` (находится в
  корне проекта)
- `appsettings.json` содержит базовые значения всех настроек проекта и готов к запуску из консоли или IDE в режиме разработки. Старайтесь вносить
  изменения в этот файл только при добавлении новых настроек, а подстройку под свое окружение осуществляйте с помощью редактирования файлов
  `appsettings.Development.json` и`.env`
- В `appsettings.Development.json` можно переопределить любую настройку из `appsettings.json` под ваше окружение и ваши требования к запускаемому
  приложению
- `compose.yml` использует настройки из `.env`, поэтому `.env` позволяет задать отдельную конфигурацию для запуска проекта в контейнерах. Для этого
  переименуйте `.env.example` на `.env` и внесите нужные изменения
- не добавляйте свои изменения в файлах `appsettings.Development.json` и `.env` в репозиторий - это настройки под ваше окружение. Эти файлы уже
  добавлены в .gitignore
- Подготовка к публикации:
    - В файле `.env` задайте безопасные пароли для доступа к контейнерам и измените значения `ASPNETCORE_ENVIRONMENT` и `DOTNET_ENVIRONMENT` на
      `Production`
    - Создайте версию `compose.yml` с закрытыми внешними портами и добавленным постоянным хранилищем (пример: `compose.prod.yml`).

## Запуск

### Разработка

```bash
  docker-compose down
  docker-compose build --no-cache
  docker-compose up
```

При запуске в режиме разработки на порту 5000 доступны ендпоинты и Swagger для отладки: [http://localhost:5000/swagger/index.html]()

### Продакшен

1. Настройте `.env` (см. выше).
2. Запустите сервисы:

```bash
  docker-compose -f compose.prod.yml down
  docker-compose -f compose.prod.yml build --no-cache
  docker-compose -f compose.prod.yml up
```

## Расширение функционала

Для добавления нового датасета требуется:

- добавить (если требуется) новые DTO в `StatsHubLoader.Domain.DTO`;
- добавить (если требуется) новые методы выгрузки данных в `StatsHubLoader.Infrastructure.Http`;
- добавить новую сущность (объект БД) в `StatsHubLoader.Domain.Entities`;
- добавить (если требуются специфичные действия с БД) новый репозиторий в `StatsHubLoader.Infrastructure.ClickHouse`;
- добавить новый загрузчик в `StatsHubLoader.Application.Collectors`;
- зарегистрировать новый загрузчик и его новые зависимости в `DI` в `StatsHubLoader.Worker.Ppogram.cs`;
- использовать новый загрузчик в `StatsHubLoader.Application.StatsCollectorFactory.cs`;

## Запуск тестов

Проект использует `xUnit` для модульного и интеграционного тестирования. Все тесты находятся в проекте `StatsHubLoader.Tests`.

### Предварительные требования

- Установите [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).
- Убедитесь, что Docker установлен и запущен, так как интеграционные тесты используют `Testcontainers` для запуска контейнеров `ClickHouse`,
  `RabbitMQ` и `Redis`.
- Выполните восстановление пакетов `NuGet` перед запуском тестов (опционально):

```bash
  dotnet restore  
```

### Запуск всех тестов

Для запуска **всех** тестов (модульных и интеграционных) выполните следующую команду из корневой папки проекта:

```bash
  dotnet test
```

Запуск всех тестов с подробными логами:

```bash
  dotnet test --logger "console;verbosity=detailed"
```

### Запуск интеграционных тестов

Для запуска только интеграционных тестов, находящихся в пространстве имён `StatsHubLoader.Tests.IntegrationTests`, используйте фильтр:

```bash
  dotnet test --filter "FullyQualifiedName~IntegrationTests" --logger "console;verbosity=detailed"
```

### Запуск модульных тестов

Для запуска только модульных тестов, находящихся в пространстве имён `StatsHubLoader.Tests.UnitTests`, используйте фильтр:

```bash
  dotnet test --filter "FullyQualifiedName~UnitTests" --logger "console;verbosity=detailed"
```

### Примечания

- **Требования к Docker**: Интеграционные тесты создают и удаляют Docker-контейнеры для ClickHouse (порт 8123), RabbitMQ (порт 5672) и Redis (порт
  6379). Убедитесь, что Docker Desktop (или аналог) работает перед запуском интеграционных тестов.
- **Лицензия Fluent Assertions**: Тесты используют библиотеку `FluentAssertions`, которая требует коммерческую лицензию для использования в
  коммерческих целях. Подробности на [сайте Xceed](https://xceed.com/products/unit-testing/fluent-assertions/).
- **Подробные логи**: Используйте флаг `--logger "console;verbosity=detailed"` для вывода полной информации о выполнении тестов, включая инициализацию
  контейнеров и вызовы методов.
- **Выборочный запуск теста**: Для запуска конкретного теста используйте фильтр `FullyQualifiedName`. Пример:

```bash
  dotnet test --filter "FullyQualifiedName=StatsHubLoader.Tests.IntegrationTests.WorkerIntegrationTests.ProcessMessageAsync_ReceivesTaskAndSavesToClickHouse" --logger "console;verbosity=detailed"
```