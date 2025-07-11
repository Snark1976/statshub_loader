# StatsHubLoader

## Описание

StatsHubLoader — это приложение для выгрузки данных с маркетплейсов (Wildberries, Ozon, Яндекс Маркет) через их API и сохранения в ClickHouse. Проект разработан на .NET 9.0 с использованием C# 13 и предназначен для создания масштабируемой системы, которая позволит другим проектам анализировать данные и строить дашборды. На начальном этапе реализована интеграция с Wildberries, с планом добавления Ozon и Яндекс Маркет.

### Основные компоненты
- **API-клиенты маркетплейсов**: Интеграция с API Wildberries (`WbApiClient`), с будущей поддержкой Ozon (`OzonApiClient`) и Яндекс Маркет (`YmApiClient`).
- **RabbitMQ**: Асинхронная обработка задач через очередь сообщений (`statshub_queue`).
- **Redis**: Кэширование (`RedisCache`) и распределённые блокировки (`DistributedLockViaRedis`).
- **ClickHouse**: Хранение больших объёмов данных с высокой производительностью (`ClickHouseRepository`).
- **Docker Compose**: Управление сервисами (приложение, RabbitMQ, Redis, ClickHouse).

### Технологии
- .NET 9.0, C# 13
- RabbitMQ (Alpine-образы для легковесности)
- Redis
- ClickHouse
- Docker и Docker Compose
- Microsoft.Extensions.Configuration для управления настройками

### Структура проекта
```
StatsHubLoader/
├── src/
│   ├── StatsHubLoader.Domain/
│   │   ├── DTO/                        # Например, объекты, получаемые от маркетплейсов. 
│   │   ├── Entities/                   # Основные сущности, в том числе объекты ClickHouse
│   │   │   └── SellerTask.cs           # Сущность для задач продавца
│   │   └── Interfaces/
│   │       ├── ICache.cs               # Интерфейс кэширования
│   │       ├── IDistributedLock.cs     # Интерфейс распределённой блокировки
│   │       ├── IDistributedLockFactory.cs # Фабрика блокировок
│   │       ├── IMessageConsumer.cs     # Интерфейс потребителя сообщений
│   │       ├── IRepository.cs          # Интерфейс репозитория
│   │       ├── IStatsCollector.cs      # Интерфейс сборщика данных
│   │       └── IStatsCollectorFactory.cs # Фабрика сборщиков
│   ├── StatsHubLoader.Infrastructure/
│   │   ├── ClickHouse/
│   │   │   ├── ClickHouseConfiguration.cs # Настройки ClickHouse
│   │   │   └── ClickHouseRepository.cs # Репозиторий для ClickHouse
│   │   ├── Http/
│   │   │   ├── CustomHttpHandler.cs    # Кастомный HTTP-обработчик
│   │   │   └── WbApiClient.cs          # Клиент API Wildberries
│   │   ├── RabbitMQ/
│   │   │   ├── RabbitMqConfiguration.cs # Настройки RabbitMQ
│   │   │   └── RabbitMqConsumer.cs     # Потребитель сообщений RabbitMQ
│   │   ├── Redis/
│   │   │   ├── RedisDistributedLockFactory.cs # Фабрика распределённых блокировок
│   │   │   ├── DistributedLockViaRedis.cs # Блокировка через Redis
│   │   │   ├── RedisCache.cs           # Кэш на основе Redis
│   │   │   └── RedisConnectionFactory.cs # Фабрика подключений Redis
│   ├── StatsHubLoader.Application/
│   │   ├── Collectors/
│   │   │   └── Wildberries/            # Сборщики данных Wildberries
│   │   └── StatsCollectorFactory.cs    # Фабрика сборщиков данных
│   └── StatsHubLoader.Worker/
│       ├── Worker.cs                   # Логика воркера
│       ├── WorkerConfiguration.cs      # Настройки воркера
│       ├── Program.cs                  # Точка входа
│       ├── appsettings.json            # Конфигурация для продакшена
│       └── appsettings.Development.json # Конфигурация для разработки
├── Dockerfile                          # Docker-образ приложения
├── docker-compose.yml                  # Конфигурация для разработки
├── docker-compose.prod.yml             # Переопределения для продакшена
├── StatsHubLoader.sln                  # Файл решения
├── README.md                           # Документация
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

1. **Для разработки**:
    - Файлы `appsettings.json` и `appsettings.Development.json` находятся в `src/StatsHubLoader.Worker/`.
    - `appsettings.Development.json` использует простые учётные данные (`guest`/`guest` для RabbitMQ, без пароля для ClickHouse).
    - `docker-compose.yml` задаёт `ASPNETCORE_ENVIRONMENT=Development` и открывает порты для отладки:
        - RabbitMQ: `5672` (AMQP), `15672` (Management UI)
        - Redis: `6379`
        - ClickHouse: `8123` (HTTP), `9000` (TCP)

2. **Для продакшена**:
    - Создайте файл `.env` в корне проекта для безопасных паролей:
      ```env
      RABBITMQ_PASSWORD=your_secure_password_123
      CLICKHOUSE_PASSWORD=your_secure_password_456
      ```
    - `appsettings.json` использует безопасные учётные данные (`prod_user`, пароли из `.env`).
    - `docker-compose.prod.yml` задаёт `ASPNETCORE_ENVIRONMENT=Production`, закрывает внешние порты и добавляет постоянное хранилище.

## Запуск

### Разработка
   ```bash
   docker-compose down
   docker-compose build --no-cache
   docker-compose up
   ```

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
- Убедитесь, что Docker установлен и запущен, так как интеграционные тесты используют Testcontainers для запуска контейнеров ClickHouse, RabbitMQ и Redis.
- Выполните восстановление пакетов NuGet перед запуском тестов (опционально):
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

- **Требования к Docker**: Интеграционные тесты создают и удаляют Docker-контейнеры для ClickHouse (порт 8123), RabbitMQ (порт 5672) и Redis (порт 6379). Убедитесь, что Docker Desktop (или аналог) работает перед запуском интеграционных тестов.
- **Лицензия Fluent Assertions**: Тесты используют библиотеку `FluentAssertions`, которая требует коммерческую лицензию для использования в коммерческих целях. Для некоммерческого использования лицензия бесплатна. Подробности на [сайте Xceed](https://xceed.com/products/unit-testing/fluent-assertions/). Если проект коммерческий, свяжитесь с Xceed Sales (sales@xceed.com) для приобретения лицензии.
- **Подробные логи**: Используйте флаг `--logger "console;verbosity=detailed"` для вывода полной информации о выполнении тестов, включая инициализацию контейнеров и вызовы методов.
- **Выборочный запуск теста**: Для запуска конкретного теста используйте фильтр `FullyQualifiedName`. Пример:
  ```bash
  dotnet test --filter "FullyQualifiedName=StatsHubLoader.Tests.IntegrationTests.WorkerIntegrationTests.ProcessMessageAsync_ReceivesTaskAndSavesToClickHouse" --logger "console;verbosity=detailed"
  ```