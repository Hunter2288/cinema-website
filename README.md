# «Показ Тіней» — кінотеатр просто неба

Вебзастосунок для перегляду фільмів і сеансів, бронювання місць, купівлі квитків та керування кінопоказами. Інтерфейс написаний на HTML, CSS і JavaScript; API — на ASP.NET Core 10; основна база даних — Microsoft SQL Server.

## Можливості

- Каталог фільмів, сторінки фільмів і розклад сеансів.
- Реєстрація та вхід, профіль користувача, відгуки й історія квитків.
- Вибір місць із тимчасовим резервуванням перед оформленням замовлення.
- Замовлення квитків, промокоди, скасування та керування замовленнями.
- Адмін-панель для фільмів, сеансів, замовлень, запитів і ролей.
- Заявки на приватні покази та менеджерський процес їх опрацювання.
- API health endpoint, журналювання помилок і сповіщення про їхню частоту.

> Інтеграція онлайн-оплати карткою зараз вимкнена: API використовує шлюз, який повертає повідомлення про недоступність оплати. Не вводьте реальні платіжні дані.

## Структура репозиторію

| Шлях | Що містить |
|---|---|
| `frontend/` | Сторінки, стилі, JavaScript, зображення та перевірки інтерфейсу |
| `pokaz-tiney-main/PokazTiney.Api/` | ASP.NET Core API, контролери, моделі, сервіси та міграції EF Core |
| `pokaz-tiney-main/PokazTiney.UnitTests/` | Модульні та інтеграційні тести API |
| `database/` | SQL Server: схема, початкові дані, генератор сеансів, міграційні SQL-скрипти, резервне копіювання |
| `load-tests/` | Сценарії навантажувальних перевірок k6 |
| `docs/` | Налаштування CI, розгортання, робочий процес і матеріали для staging |
| `.github/workflows/` | GitHub Actions для збірки та тестів |

## Вимоги

- .NET 10 SDK.
- SQL Server 2019 або новіший (наприклад, SQL Server Express або SQL Server у Docker).
- Для сторінок — локальний статичний вебсервер, наприклад Live Server у VS Code.
- Для навантажувальних сценаріїв — k6 (необов’язково).

## Запуск локально

### 1. Підготувати базу даних

API у середовищі Development використовує SQL Server. Створіть базу та таблиці EF Core міграціями. Задайте рядок підключення через User Secrets:

```powershell
cd pokaz-tiney-main/PokazTiney.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "Server=.\SQLEXPRESS;Database=PokazTiney;Trusted_Connection=True;TrustServerCertificate=True"
dotnet ef database update
```

Якщо `dotnet ef` ще не встановлено:

```powershell
dotnet tool install --global dotnet-ef
```

Для SQL Server у Docker можна використати такий приклад. Замініть пароль на власний і не публікуйте його:

```powershell
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Your_strong_Passw0rd" `
  -p 1433:1433 --name pokaz-sql -d mcr.microsoft.com/mssql/server:2022-latest
```

Тоді задайте підключення до `localhost,1433` замість `.\SQLEXPRESS`:

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=PokazTiney;User Id=sa;Password=Your_strong_Passw0rd;TrustServerCertificate=True"
```

### 2. Запустити API

```powershell
dotnet run --launch-profile http
```

Локальний API доступний за адресою `http://localhost:5289`; Swagger у Development — `http://localhost:5289/swagger`, перевірка стану — `http://localhost:5289/health`.

### 3. Запустити сайт

Відкрийте `frontend/` через Live Server або інший статичний вебсервер. Для `localhost` файл `frontend/config.js` використовує API `http://localhost:5289/api`. Для іншого хоста адресу API можна задати через `window.APP_CONFIG.apiBaseUrl` перед завантаженням `config.js`.

Якщо браузер блокує запити з іншого origin, додайте точний origin фронтенду до `Cors:AllowedOrigins` у конфігурації API. Для локальної розробки дозволені HTTP-origin з `localhost`.

## Облікові записи та вхід

- Увійдіть на сторінці `frontend/login.html`; нового користувача можна зареєструвати там же.
- Початкові записи глядачів зі скрипту `database/seed.sql` (наприклад, `oleksiy.k@example.com`, `maria.s@example.com`, `iryna.p@example.com`) потрібні для демонстраційних відгуків. У цих записів порожній `PasswordHash`, тому пароль для входу відсутній і ввійти під ними не можна.
- Під час старту API у середовищі `Staging` запускається `StagingDataSeeder`: він додає демонстраційні акаунти `demo01@example.test`–`demo10@example.test` зі спільним тестовим паролем `DemoCinema2026!`, а також приклади заявок, замовлень і відгуків. Ці дані призначені лише для демонстрації та перевірок; не використовуйте ці облікові дані для реальних сервісів.
- Цей seeder не очищає базу й не створює дублікати вже наявних демозаписів: він додає відсутні записи, а частину каталогу може оновити. Пароль наявного акаунта через повторний запуск не скидається. Початкові глядачі з `database/seed.sql` — окремі записи з порожнім `PasswordHash`, під ними ввійти не можна.
- Адміністративний акаунт не створюється з демонстраційними даними. Параметри `AdminAccount__Email` і `AdminAccount__Password` потрібні окремо для створення першого адміністратора. Паролі користувачів зберігаються як хеші; наявний пароль із бази даних відновити з хеша неможливо.
- Щоб створити першого адміністратора, задайте для процесу API обидва параметри `AdminAccount__Email` і `AdminAccount__Password`. Пароль має містити щонайменше 12 символів. Наприклад, локально через User Secrets:

  ```powershell
  dotnet user-secrets set "AdminAccount:Email" "admin@example.com"
  dotnet user-secrets set "AdminAccount:Password" "Власний-Довгий-Пароль-123!"
  ```

  Після першого успішного запуску приберіть ці два bootstrap-секрети. Існуючий акаунт із заданою адресою не отримає новий пароль автоматично; якщо email уже належить не адміністратору, запуск зупиниться з помилкою.
- Адміністраторами та менеджерами керують через **Адмін-панель → Доступи та ролі**. Не змінюйте ролі прямим редагуванням БД, якщо можна використати цей інтерфейс.

## База даних і демонстраційні дані

`database/shema.sql` створює схему SQL Server, `database/seed.sql` додає початкових глядачів, фільми й відгуки, а `database/generate_sessions.sql` створює розклад на наступні сім днів. Скрипт початкових даних пропускає заповнення фільмів, якщо таблиця вже містить записи. Запускайте SQL-скрипти у SSMS або Azure Data Studio у такому порядку:

1. `database/shema.sql`
2. `database/seed.sql`
3. `database/generate_sessions.sql`

Для локального API рекомендовано застосовувати EF Core міграції (`dotnet ef database update`), а SQL-скрипти використовувати для відповідної ручної підготовки бази. Не застосовуйте обидва способи створення схеми до тієї самої порожньої бази.

У Production використовуйте SQL Server і керуйте застосуванням міграцій окремо від запуску сайту. У середовищі `Staging` застосунок налаштований на SQLite, застосовує міграції під час старту й викликає `StagingDataSeeder`. Seeder запускається при кожному старті, але працює переважно як дозаповнення: не скидає базу, а відсутні демозаписи додає. Докладніше про секрети, пошту, CORS і staging — у [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md) та [`docs/staging-catalog.md`](docs/staging-catalog.md).

Для резервної копії та відновлення дивіться `database/backup_pokaz_tiney.ps1` і `database/restore_pokaz_tiney_copy.ps1`. Спершу перевірте параметри й шляхи скриптів для вашого сервера.

## Тести та CI

Запустити тести й збірку локально:

```powershell
dotnet test pokaz-tiney-main/PokazTiney.slnx --configuration Release
```

GitHub Actions на push до `main` і `lab/devops-workflow`, а також для pull request до `main`, відновлює пакети, збирає solution у Release і запускає наявні тестові проєкти. Поточна CI перевірка не розгортає застосунок. Деталі — у [`docs/GIT_WORKFLOW.md`](docs/GIT_WORKFLOW.md).

У сценаріях k6 віддалений API вимкнений за замовчуванням. Дозволяйте його лише для ізольованого тестового середовища, встановивши `ALLOW_REMOTE_TEST_API=true`.

## Конфігурація та безпека

- Не додавайте рядки підключення, паролі, SMTP-дані чи платіжні ключі до Git. Для розробки використовуйте User Secrets, для хостингу — захищені змінні середовища.
- Для розгорнутого API задайте `ConnectionStrings__Default`, дозволені origin через `ALLOWED_ORIGINS` або `Cors__AllowedOrigins`, а також потрібні SMTP-параметри. Перелік наведено у [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md).
- Ліміти запитів застосовуються до входу/реєстрації та відновлення пароля.
- API має `GET /health`; endpoint перевіряє доступність бази даних.
- CI не є автоматичним розгортанням; інструкції репозиторію описують необхідну конфігурацію хостингу.

## Корисні посилання

- [Налаштування розгортання](docs/DEPLOYMENT.md)
- [Git workflow](docs/GIT_WORKFLOW.md)
- [Staging catalog](docs/staging-catalog.md)
- [Діаграма розгортання](docs/deployment-diagram.md)
