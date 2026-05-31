# Wex Card API

An ASP.NET Core 10 Web API for managing credit cards and purchase transactions with real-time currency conversion via the [US Treasury Reporting Rates of Exchange API](https://fiscaldata.treasury.gov/datasets/treasury-reporting-rates-exchange/treasury-reporting-rates-of-exchange).

---

## Requirements Implemented

| # | Requirement | Status |
|---|---|---|
| 1 | Create a Card with a credit limit | ✅ |
| 2 | Store a Purchase Transaction | ✅ |
| 3 | Retrieve a Transaction in a specified currency | ✅ |
| 4 | Retrieve the Available Balance of a Card in a specified currency | ✅ |

---

## Running the Application

### Option A — Docker

```bash
docker compose up --build
```

Open **http://localhost:8080** for the UI or **http://localhost:8080/swagger** for the API docs.

### Option B — .NET SDK

```bash
dotnet run --project src/WexCardApi
```

Open **http://localhost:5000** for the UI or **http://localhost:5000/swagger** for the API docs.

---

## Running Tests

```bash
dotnet test
```

---

## Project Structure

```
WexCardApi/
├── src/WexCardApi/
│   ├── Controllers/
│   │   ├── CardsController.cs          # Req #1, #4
│   │   └── TransactionsController.cs   # Req #2, #3
│   ├── Data/
│   │   └── AppDbContext.cs
│   ├── DTOs/
│   │   └── Dtos.cs
│   ├── Middleware/
│   │   └── GlobalExceptionMiddleware.cs
│   ├── Models/
│   │   ├── Card.cs
│   │   └── Transaction.cs
│   ├── Services/
│   │   ├── CardService.cs
│   │   ├── TransactionService.cs
│   │   ├── TreasuryExchangeRateService.cs
│   │   ├── TreasuryModels.cs
│   │   └── Exceptions.cs
│   ├── wwwroot/
│   │   └── index.html                  # Simple web UI
│   └── Program.cs
└── tests/WexCardApi.Tests/
    ├── Controllers/
    │   └── IntegrationTests.cs
    ├── Services/
    │   ├── CardServiceTests.cs
    │   └── TransactionServiceTests.cs
    └── TestDbContextFactory.cs
```

---

## API Endpoints

### Cards

| Method | Route | Description |
|--------|-------|-------------|
| `POST` | `/api/cards` | Create a new card |
| `GET` | `/api/cards/{cardId}` | Get card by ID |
| `GET` | `/api/cards/{cardId}/balance?currency=` | Get available balance in specified currency |

### Transactions

| Method | Route | Description |
|--------|-------|-------------|
| `POST` | `/api/cards/{cardId}/transactions` | Store a purchase transaction |
| `GET` | `/api/cards/{cardId}/transactions/{txId}?currency=` | Retrieve transaction with currency conversion |

---

## Currency Format

The `currency` parameter must use the **Country-Currency** format from the Treasury API:

| Currency | Value |
|----------|-------|
| Euro | `Euro Zone-Euro` |
| Australian Dollar | `Australia-Dollar` |
| Japanese Yen | `Japan-Yen` |
| Canadian Dollar | `Canada-Dollar` |
| British Pound | `United Kingdom-Pound` |

A full list is available at the [Treasury Fiscal Data API](https://api.fiscaldata.treasury.gov/services/api/fiscal_service/v1/accounting/od/rates_of_exchange?fields=country_currency_desc&sort=country_currency_desc&page[size]=200).

---

## Design Decisions

- **SQLite** — zero-dependency, file-based database. Can be swapped to PostgreSQL or SQL Server by changing the EF Core provider and connection string.
- **Global Exception Middleware** — maps domain exceptions (`CurrencyConversionException`) to 422 and external API failures to 502, keeping controllers clean.
- **Typed HttpClient** — `TreasuryExchangeRateService` is registered as a typed HttpClient, making it easy to mock in tests.
- **`EnsureCreated()`** — used for simplicity. In a real production deployment this would be replaced with EF Core migrations.
- **Currency conversion** — transactions use the most recent Treasury rate on or before the transaction date within the prior 6 months. Balance uses the latest available rate.