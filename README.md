# 🅿️ Parko

Уеб система за управление на паркинг със 100 места, изградена с ASP.NET Core MVC.

## Възможности

### Клиенти
- Регистрация и вход в профил
- Карта на паркинга: свободни (зелени), заети (червени) и VIP (жълти) места
- Паркиране на избрано свободно място (до 12 активни автомобила на профил)
- Заявка за плащане (PAY, SMS или карта), която се потвърждава от администратор
- Отваряне на бариерата след потвърдено плащане
- История на последните 12 приключени паркирания

### Администратори
- Регистриране и освобождаване на автомобили
- Одобряване и отхвърляне на заявки за плащане
- Управление на бариерата
- Касови смени и отчети
- Управление на потребители, VIP клиенти и техните автомобили

> Плащанията и бариерата са симулирани. Няма връзка с платежен доставчик или физическо устройство.

## Тарифи

| Престой | Цена |
|---|---|
| До 15 минути | Безплатно |
| До 6 часа | 1.20 € на започнат час (след безплатните минути) |
| Над 6 и до 12 часа | 1.00 € на започнат час за целия престой (след безплатните минути) |
| Над 12 часа | 12.00 € на всеки започнат 12-часов период |
| Допълнително време | 0.02 € на минута |

## VIP абонаменти

Плановете са с 40, 60 или 80 точки на месец. Една точка покрива таксата за едно платено паркиране. Допълнително добавените точки не се нулират в началото на месеца.

## Технологии

- C# / .NET 8
- ASP.NET Core MVC и Razor
- ASP.NET Core Identity
- Entity Framework Core 8
- SQL Server
- Тестове: xUnit, Moq, MyTested.AspNetCore.Mvc, SQLite (in-memory)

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

## Тестове

```bash
dotnet test Parko.Tests
```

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

# 🅿️ Parko

**English** | 

A web-based management system for a 100-space parking lot, built with ASP.NET Core MVC.

## Features

### Customers
- Account registration and login
- Parking map: available (green), occupied (red) and VIP (yellow) spaces
- Park in a chosen free space (up to 12 active vehicles per account)
- Request a payment (PAY, SMS or card), which an administrator confirms
- Open the barrier after the payment is confirmed
- History of the last 12 completed parking sessions

### Administrators
- Check vehicles in and out
- Approve or reject payment requests
- Control the barrier
- Cash register shifts and reports
- Manage users, VIP clients and their vehicles

> Payments and the barrier are simulated. There is no connection to a payment provider or a physical device.

## Pricing

| Stay | Price |
|---|---|
| Up to 15 minutes | Free |
| Up to 6 hours | €1.20 per started hour (after the free minutes) |
| Over 6 and up to 12 hours | €1.00 per started hour for the whole stay (after the free minutes) |
| Over 12 hours | €12.00 per started 12-hour period |
| Additional time | €0.02 per minute |

## VIP subscriptions

Plans include 40, 60 or 80 points per month. One point covers the fee for one paid parking session. Extra added points do not reset at the start of the month.

## Tech stack

- C# / .NET 8
- ASP.NET Core MVC and Razor
- ASP.NET Core Identity
- Entity Framework Core 8
- SQL Server
- Testing: xUnit, Moq, MyTested.AspNetCore.Mvc, SQLite (in-memory)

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

## Tests

```bash
dotnet test Parko.Tests
```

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
