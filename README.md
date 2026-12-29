<a id="bg"></a>

# 🅿️ Parko

**Български** | [English](#en)

Уеб система за управление на паркинг със 100 места, изградена с ASP.NET Core MVC.

## Концепция

Parko обслужва два вида потребители. **Клиентът** си прави профил, паркира автомобил на свободно място, заявява плащане и излиза. **Администраторът** регистрира и освобождава автомобили, потвърждава плащанията, управлява бариерата, касата и VIP клиентите.

> Плащанията и бариерата са симулирани. Няма връзка с платежен доставчик или физическо устройство.

## Възможности

### Клиенти (роля `User`)
- Регистрация, вход и закриване на профил
- Карта на паркинга: свободни (зелени), заети (червени) и VIP (жълти) места
- Паркиране на избрано свободно място (до 12 активни автомобила на профил)
- Заявка за плащане (PAY, SMS или карта), която се потвърждава от администратор
- Отваряне на бариерата след потвърдено плащане
- История с активните и последните 12 приключени паркирания, с търсене по номер или модел и странициране (по 5)

### Администратори (роля `Administrator`)
- При вход се отваря администраторското табло с обобщени данни за профилите, автомобилите, заетите места, клиентите и плащанията
- Регистриране и освобождаване на автомобили
- Одобряване и отхвърляне на заявки за плащане
- Управление на бариерата
- Касови смени и отчети
- Страница „Search“ (само за администратор): търсене във всички категории или поотделно в потребители, автомобили, места, клиенти, плащания и VIP автомобили; показват се до 100 резултата за категория
- Потребители: търсене по име или имейл, странициране (по 10), изтриване
- VIP клиенти и автомобили: търсене по име, телефон, имейл или номер, странициране (по 10)

## Тарифи

| Престой | Цена |
|---|---|
| До 15 минути | Безплатно |
| До 6 часа | 1.20 € на започнат час (след безплатните минути) |
| Над 6 и до 12 часа | 1.00 € на започнат час за целия престой (след безплатните минути) |
| Над 12 часа | 12.00 € на всеки започнат 12-часов период |
| Допълнително време | 0.02 € на минута |

След потвърдено плащане клиентът има 10 безплатни минути да излезе. Допълнителното време се начислява само за минутите след тях.

## VIP абонаменти

Плановете са с 40, 60 или 80 точки на месец. Една точка покрива таксата за едно платено паркиране. Първо се изразходват месечните точки, после допълнително добавените. Месечните точки се подновяват при първото обръщение към VIP данните през новия месец. Добавените точки не се нулират.

## Технологии

- C# / .NET 8
- ASP.NET Core MVC и Razor (Areas, sections, partial views)
- ASP.NET Core Identity
- Entity Framework Core 8 и SQL Server
- Bootstrap и jQuery Validation
- Тестове: xUnit, Moq, MyTested.AspNetCore.Mvc, SQLite (in-memory), coverlet

## Архитектура и слоеве

| Слой | Папки | Отговорност |
|---|---|---|
| Представяне | `Views/`, `Areas/Admin/Views/`, `wwwroot/` | Razor изгледи и клиентски скриптове |
| Контролери | `Controllers/`, `Areas/Admin/Controllers/` | HTTP заявки, оторизация, валидация на входа |
| Бизнес логика | `Services/` | Паркиране, плащания, цени, профили |
| Данни | `Data/`, `Migrations/` | `ParkoDbContext`, ограничения, миграции |
| Модели | `Models/` | Entity класове, view модели, `PagedList<T>` |

Зависимостите се подават чрез Dependency Injection (регистрират се в `Program.cs`).

`ParkingController` и `VipController` все още използват и директно `ParkoDbContext`. Изнасянето на тези заявки в услуги е възможно бъдещо подобрение.

### Основни таблици

`Car`, `ParkingSpace`, `Client`, `VipCarRecord`, `VipPoint`, `CashRegisterShift`, `CashRegisterPayment` и таблиците на ASP.NET Core Identity.

## Услуги

| Услуга | Какво прави |
|---|---|
| `ParkingService` | Регистриране и освобождаване на автомобили, заявки за плащане, бариера, каса, VIP точки, история |
| `ParkingPricing` | Статичен клас за изчисляване на таксата и допълнителното време |
| `IAccountService` / `AccountService` | Регистрация, вход, изход, закриване на профил |
| `IUserManagementService` / `UserManagementService` | Списък с потребители (търсене и странициране) и изтриване |
| `IdentitySeeder` | Създава ролите и администраторския профил |

## Валидации

**В браузъра:** jQuery Validation Unobtrusive по атрибутите на view моделите.

**На сървъра:**
- Data Annotations и `ModelState`
- Регистрационният номер се нормализира (без интервали и тирета, главни букви, приличащите си кирилски букви стават латински) и трябва да е от 4 до 12 знака
- Моделът на автомобила е до 35 знака
- Един автомобил не може да е паркиран два пъти, а едно място не може да е заето от два автомобила
- Времето за бариерата е от 1 до 15 минути

**В базата:**
- Уникални филтрирани индекси за активен номер и активно място
- Уникален VIP номер и най-много една отворена касова смяна
- Check ограничения за номер на място (1–100), VIP точки и планове, година на автомобила, дължини и неотрицателна цена

**Пароли:** поне 8 знака при регистрация. Извън Development се изискват и цифра, малка буква, главна буква и специален знак. След 5 грешни опита профилът се заключва за 10 минути.

## Сигурност и грешки

- **SQL Injection:** заявките в приложението са с LINQ
- **XSS:** Razor кодира изхода автоматично
- **CSRF:** всички POST действия имат `[ValidateAntiForgeryToken]`
- **Достъп:** `[Authorize]` и роли
- **Грешки:** собствени страници за 404, 403 и 500 (страницата за необработена грешка се показва извън Development)

## Начални данни (seed)

| Данни | Къде |
|---|---|
| 100 паркоместа | `ParkoDbContext` (`HasData`) |
| Първа касова смяна | `ParkoDbContext` (`HasData`) |
| Роли `User` и `Administrator` | `IdentitySeeder` при стартиране |
| Администраторски профил (`admin@parko.local`) | `IdentitySeeder` при стартиране |

`IdentitySeeder` също дава роля `User` на профили без роля и прехвърля старата роля `Admin` към `Administrator`. Примерни клиенти и автомобили не се създават.

## Стартиране

### Изисквания
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server Express (по подразбиране `.\SQLEXPRESS`)

### Стъпки

1. Клонирайте хранилището:
   ```bash
   git clone https://github.com/YuliyanKyorov/Parko.git
   cd Parko
   ```
2. При нужда променете `DefaultConnection` в `Parko/appsettings.json`.
3. Стартирайте приложението:
   ```bash
   dotnet run --project Parko --launch-profile https
   ```
4. Отворете `https://localhost:7000`.

Базата данни се създава и мигрира автоматично при стартиране.

### Администраторски профил

В среда **Development**, ако не е зададено друго, се създава профил с потребител `admin` и парола `admin`. Той е само за локална разработка.

В други среди паролата е задължителна. Задайте я чрез променливи на средата:

```
AdminAccount__UserName=<потребител>
AdminAccount__Password=<силна парола>
```

## Тестове и покритие

```bash
dotnet test Parko.Tests --collect:"XPlat Code Coverage"
```

Отчетът `coverage.cobertura.xml` се записва в `Parko.Tests/TestResults/`.

| Тестов файл | Какво проверява |
|---|---|
| `ParkingServiceValidationTests` | Паркиране, плащания, освобождаване, VIP точки, каса, история |
| `ParkingPricingTests` | Тарифи и безплатни минути |
| `AccountServiceTests` | Регистрация, вход, изход, закриване на профил |
| `UserManagementServiceTests` | Списък, търсене, странициране и изтриване на потребители |
| `AccountControllerTests` | Проверки на MVC действията с MyTested.AspNetCore.Mvc и пренасочване след вход |

**Цел:** поне 65% покритие на бизнес логиката в `Services/`. Измереният процент още не е записан тук.

## Структура на проекта

```
Parko/
├── Parko/               # Уеб приложение
│   ├── Areas/Admin/     # Администрация на потребители и VIP клиенти
│   ├── Controllers/
│   ├── Data/            # DbContext
│   ├── Migrations/
│   ├── Models/
│   ├── Services/        # Бизнес логика и ценообразуване
│   ├── Views/
│   └── wwwroot/
├── Parko.Tests/         # Тестове
└── Parko.slnx
```

## Автор

[YuliyanKyorov](https://github.com/YuliyanKyorov)

---

<a id="en"></a>

# 🅿️ Parko

[Български](#bg) | **English**

A web-based management system for a 100-space parking lot, built with ASP.NET Core MVC.

## Concept

Parko serves two kinds of users. A **customer** creates an account, parks a vehicle in a free space, requests a payment and leaves. An **administrator** checks vehicles in and out, confirms payments, and manages the barrier, the cash register and VIP clients.

> Payments and the barrier are simulated. There is no connection to a payment provider or a physical device.

## Features

### Customers (`User` role)
- Register, log in and close the account
- Parking map: available (green), occupied (red) and VIP (yellow) spaces
- Park in a chosen free space (up to 12 active vehicles per account)
- Request a payment (PAY, SMS or card), which an administrator confirms
- Open the barrier after the payment is confirmed
- History of active and the last 12 completed visits, with search by plate or model and paging (5 per page)

### Administrators (`Administrator` role)
- Sign-in opens the admin dashboard, with summary counts for accounts, vehicles, occupied spaces, clients and payments
- Check vehicles in and out
- Approve or reject payment requests
- Control the barrier
- Cash register shifts and reports
- “Search” page (administrator only): search all categories or filter by user accounts, cars, parking spaces, clients, payments or VIP vehicles; up to 100 results per category
- Users: search by username or email, paging (10 per page), delete
- VIP clients and vehicles: search by name, phone, email or plate, paging (10 per page)

## Pricing

| Stay | Price |
|---|---|
| Up to 15 minutes | Free |
| Up to 6 hours | €1.20 per started hour (after the free minutes) |
| Over 6 and up to 12 hours | €1.00 per started hour for the whole stay (after the free minutes) |
| Over 12 hours | €12.00 per started 12-hour period |
| Additional time | €0.02 per minute |

After a payment is confirmed, the customer has 10 free minutes to leave. Additional time is charged only for the minutes after that.

## VIP subscriptions

Plans include 40, 60 or 80 points per month. One point covers the fee for one paid parking session. Monthly points are used first, then extra added points. Monthly points are renewed the first time VIP data is accessed in a new month. Added points do not reset.

## Tech stack

- C# / .NET 8
- ASP.NET Core MVC and Razor (Areas, sections, partial views)
- ASP.NET Core Identity
- Entity Framework Core 8 and SQL Server
- Bootstrap and jQuery Validation
- Testing: xUnit, Moq, MyTested.AspNetCore.Mvc, SQLite (in-memory), coverlet

## Architecture and layers

| Layer | Folders | Responsibility |
|---|---|---|
| Presentation | `Views/`, `Areas/Admin/Views/`, `wwwroot/` | Razor views and client scripts |
| Controllers | `Controllers/`, `Areas/Admin/Controllers/` | HTTP requests, authorization, input validation |
| Business logic | `Services/` | Parking, payments, pricing, accounts |
| Data | `Data/`, `Migrations/` | `ParkoDbContext`, constraints, migrations |
| Models | `Models/` | Entities, view models, `PagedList<T>` |

Dependencies are provided through Dependency Injection (registered in `Program.cs`).

`ParkingController` and `VipController` still also use `ParkoDbContext` directly. Moving those queries into services is a possible future improvement.

### Main tables

`Car`, `ParkingSpace`, `Client`, `VipCarRecord`, `VipPoint`, `CashRegisterShift`, `CashRegisterPayment` and the ASP.NET Core Identity tables.

## Services

| Service | Purpose |
|---|---|
| `ParkingService` | Check-in and check-out, payment requests, barrier, cash register, VIP points, history |
| `ParkingPricing` | Static class that calculates the parking fee and additional time |
| `IAccountService` / `AccountService` | Register, log in, log out, close account |
| `IUserManagementService` / `UserManagementService` | User list (search and paging) and deletion |
| `IdentitySeeder` | Creates the roles and the administrator account |

## Validation

**Client side:** jQuery Validation Unobtrusive, driven by view model attributes.

**Server side:**
- Data Annotations and `ModelState`
- License plates are normalized (spaces and hyphens removed, upper case, look-alike Cyrillic letters mapped to Latin) and must be 4 to 12 characters
- Vehicle model is up to 35 characters
- A vehicle cannot be parked twice, and a space cannot hold two vehicles
- Barrier time is 1 to 15 minutes

**Database:**
- Unique filtered indexes for the active plate and the active space
- Unique VIP plate and at most one open cash register shift
- Check constraints for space number (1–100), VIP points and plans, vehicle year, lengths and non-negative price

**Passwords:** at least 8 characters at registration. Outside Development a digit, a lowercase letter, an uppercase letter and a special character are also required. After 5 failed attempts the account is locked for 10 minutes.

## Security and error handling

- **SQL Injection:** application queries use LINQ
- **XSS:** Razor encodes output automatically
- **CSRF:** every POST action has `[ValidateAntiForgeryToken]`
- **Access:** `[Authorize]` and roles
- **Errors:** custom 404, 403 and 500 pages (the unhandled-error page is shown outside Development)

## Seed data

| Data | Where |
|---|---|
| 100 parking spaces | `ParkoDbContext` (`HasData`) |
| First cash register shift | `ParkoDbContext` (`HasData`) |
| `User` and `Administrator` roles | `IdentitySeeder` on startup |
| Administrator account (`admin@parko.local`) | `IdentitySeeder` on startup |

`IdentitySeeder` also gives the `User` role to accounts without a role and migrates the old `Admin` role to `Administrator`. No sample clients or vehicles are created.

## Getting started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server Express (default instance name: `.\SQLEXPRESS`)

### Steps

1. Clone the repository:
   ```bash
   git clone https://github.com/YuliyanKyorov/Parko.git
   cd Parko
   ```
2. If needed, change `DefaultConnection` in `Parko/appsettings.json`.
3. Run the application:
   ```bash
   dotnet run --project Parko --launch-profile https
   ```
4. Open `https://localhost:7000`.

The database is created and migrated automatically on startup.

### Administrator account

In the **Development** environment, unless configured otherwise, an account is created with username `admin` and password `admin`. Use it for local development only.

In other environments a password is required. Set it with environment variables:

```
AdminAccount__UserName=<username>
AdminAccount__Password=<strong password>
```

## Tests and coverage

```bash
dotnet test Parko.Tests --collect:"XPlat Code Coverage"
```

The `coverage.cobertura.xml` report is written to `Parko.Tests/TestResults/`.

| Test file | What it checks |
|---|---|
| `ParkingServiceValidationTests` | Parking, payments, check-out, VIP points, cash register, history |
| `ParkingPricingTests` | Rates and free minutes |
| `AccountServiceTests` | Register, log in, log out, close account |
| `UserManagementServiceTests` | User list, search, paging and deletion |
| `AccountControllerTests` | MVC action tests with MyTested.AspNetCore.Mvc and redirect after login |

**Target:** at least 65% coverage of the business logic in `Services/`. The measured percentage is not recorded here yet.

## Project structure

```
Parko/
├── Parko/               # Web application
│   ├── Areas/Admin/     # User and VIP client administration
│   ├── Controllers/
│   ├── Data/            # DbContext
│   ├── Migrations/
│   ├── Models/
│   ├── Services/        # Business logic and pricing
│   ├── Views/
│   └── wwwroot/
├── Parko.Tests/         # Tests
└── Parko.slnx
```

## Author

[YuliyanKyorov](https://github.com/YuliyanKyorov)

[![Architecture diagram of yuliyankyorov/parko](https://gitdiagram.com/yuliyankyorov/parko/diagram.png)](https://gitdiagram.com/yuliyankyorov/parko?utm_source=readme&utm_medium=picture)
