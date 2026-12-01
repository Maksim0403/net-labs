# Лабораторна робота № 09 — Аутентифікація та авторизація в мікросервісній архітектурі

Комплексний захист мікросервісної платформи (`Shipping` / `orders-api`, `Fleet` / `products-api`, `Reviews`, `Payments` / `payments-api`, `Platform.Aggregator`, `Platform.ApiGateway`) за трьома підходами прогресивної складності:
1. **ASP.NET Identity + JWT** (`Services/Auth/Auth.Api`)
2. **Duende IdentityServer (OAuth 2.0 / OIDC)** (`Platform.IdentityServer`)
3. **Keycloak + Pulumi IaC** (`infra/keycloak` + `Platform.Shared.Auth`)

---

## Архітектура рішення

```mermaid
flowchart TB
    Client["Client (Browser / Postman / Swagger UI)"] -->|HTTP + Bearer JWT| GW["Platform.ApiGateway (YARP, :5000)"]

    subgraph IdPs["Identity Providers (3 підходи)"]
        Auth["Auth.Api (:5011)\nASP.NET Identity + JWT"]
        IDS["Platform.IdentityServer (:5010)\nDuende OAuth 2.0 / OIDC"]
        KC["Keycloak (:8080)\nRealm: DevRealmDrivers (Pulumi IaC)"]
    end

    Client -->|Login / Register / Refresh| GW
    GW -->|/auth/**, /users/**| Auth
    Client -->|Auth Code + PKCE| IDS
    Client -->|Auth Code / OIDC| KC

    GW -->|Validate JWT + X-User-Id| Orders["Shipping.Api / orders-api"]
    GW -->|Validate JWT + X-User-Id| Products["Fleet.Api / products-api"]
    GW -->|Validate JWT + X-User-Id| Payments["Payments.Api (:5003) / payments-api"]
    GW -->|/api/deliveries/**| Agg["Platform.Aggregator"]

    Agg -->|Client Credentials /connect/token| IDS
    Agg -->|Bearer M2M JWT| Orders
    Agg -->|Bearer M2M JWT| Products

    Orders -.->|Local JWT + RequirePermission| SharedAuth["Platform.Shared.Auth"]
    Products -.->|Local JWT + RequirePermission| SharedAuth
    Payments -.->|Local JWT + RequirePermission| SharedAuth
```

---

## Sequence-діаграми OAuth 2.0 Flows

### 1. Authorization Code Flow (+ PKCE для Public Clients / Swagger UI)

```mermaid
sequenceDiagram
    autonumber
    actor User as Користувач
    participant App as Client (Swagger / Postman)
    participant IdP as IdentityServer / Keycloak
    participant GW as API Gateway (:5000)
    participant API as Microservice (Orders / Products)

    User->>App: Натискає Authorize
    App->>App: Генерує code_verifier та code_challenge (S256)
    App->>IdP: GET /connect/authorize (client_id, redirect_uri, scope, code_challenge)
    IdP-->>User: Сторінка входу (Quickstart UI / Keycloak)
    User->>IdP: Вводить логін та пароль
    IdP-->>App: Redirect із authorization code
    App->>IdP: POST /connect/token (code, code_verifier, client_id)
    IdP-->>App: access_token (JWT) + id_token (+ refresh_token)
    App->>GW: Запит з Authorization: Bearer <access_token>
    GW->>API: Проксіює запит (+ X-User-Id)
    API->>API: Локальна валідація JWT + [RequirePermission]
    API-->>App: 200 OK або 403 Forbidden
```

### 2. Client Credentials Flow (Service-to-Service у `Platform.Aggregator`)

```mermaid
sequenceDiagram
    autonumber
    participant GW as API Gateway
    participant Agg as Platform.Aggregator
    participant Cache as IMemoryCache
    participant IDS as Duende IdentityServer
    participant API as Orders / Products API

    GW->>Agg: GET /api/deliveries/...
    Agg->>Cache: Перевірка кешованого M2M токена
    alt Токен відсутній або прострочений
        Agg->>IDS: POST /connect/token (grant_type=client_credentials, client_id=aggregator_service, scope=orders_api products_api)
        IDS-->>Agg: access_token (без sub користувача)
        Agg->>Cache: Зберігає токен (TTL = expires_in - 30s)
    end
    Agg->>API: Запит з Authorization: Bearer <access_token>
    API->>API: Локальна валідація JWT + scope check
    API-->>Agg: 200 OK
```

---

## Порівняльна таблиця трьох підходів

| Критерій | ASP.NET Identity + JWT | Duende IdentityServer (OAuth 2.0) | Keycloak + Pulumi (IaC) |
|---|---|---|---|
| **Модель** | Власний auth-сервіс у рішенні | Enterprise .NET OIDC/OAuth 2.0 фреймворк | Зовнішній open-source IdP (контейнер) |
| **Контроль схеми БД** | Повний (`AspNetUsers`, `RefreshTokens`) | Розділений (Identity + Config + Operational) | Керується Keycloak (PostgreSQL) |
| **Підтримка OAuth2 / OIDC** | Власні JWT + HttpOnly refresh cookies | Повна (Auth Code + PKCE, Client Credentials) | Повна + UMA Authorization Services |
| **Provisioning** | C# `DbInitializer` / EF Migrations | C# `Config.cs` + `SeedData.cs` | Декларативний IaC (`pulumi up`) |
| **Плюси** | Простота, повний контроль, легкий старт | Нативна інтеграція з .NET та ASP.NET Identity | Vendor-agnostic, UI, централізовані ролі й permissions |
| **Мінуси** | Потрібно самостійно підтримувати flows | Потребує ліцензії для production* | Додатковий контейнер і складніша конфігурація |
| **Коли застосовувати** | Один продукт, швидкий старт | .NET-екосистема з багатьма клієнтами | Поліглотна/enterprise платформа з IaC |

> **Ліцензування Duende IdentityServer:** Починаючи з v5+, Duende IdentityServer потребує комерційної ліцензії для production-використання, але надає **безкоштовну Community Edition** для організацій та розробників з річним доходом менше 1 млн USD (достатньо для розробки та цієї лабораторної роботи).

---

## Матриця Permissions та тестові користувачі

### Матриця доступу (Таблиці 3.3.1–3.3.3)

| Сервіс | Endpoint | Permission | `admin` | `manager` | `user` | `guest` |
|---|---|---|---|---|---|---|
| `orders-api` (`Shipping.Api`) | `GET /orders` | `orders:read` | ✓ | ✓ | ✓ | ✗ |
| `orders-api` (`Shipping.Api`) | `POST /orders` | `orders:create` | ✓ | ✗ | ✓ | ✗ |
| `orders-api` (`Shipping.Api`) | `PUT /orders/{id}` | `orders:update` | ✓ | ✓ | ✗ | ✗ |
| `orders-api` (`Shipping.Api`) | `DELETE /orders/{id}` | `orders:delete` | ✓ | ✗ | ✗ | ✗ |
| `orders-api` (`Shipping.Api`) | `POST /orders/{id}/approve` | `orders:approve` | ✓ | ✓ | ✗ | ✗ |
| `products-api` (`Fleet.Api`) | `GET /products` | `products:read` | ✓ | ✓ | ✓ | ✓ |
| `products-api` (`Fleet.Api`) | `POST /products` | `products:create` | ✓ | ✗ | ✗ | ✗ |
| `products-api` (`Fleet.Api`) | `PUT /products/{id}` | `products:update` | ✓ | ✓ | ✗ | ✗ |
| `products-api` (`Fleet.Api`) | `DELETE /products/{id}` | `products:delete` | ✓ | ✗ | ✗ | ✗ |
| `products-api` (`Fleet.Api`) | `POST /products/{id}/publish` | `products:publish` | ✓ | ✓ | ✗ | ✗ |
| `payments-api` (`Payments.Api`) | `GET /payments` | `payments:read` | ✓ | ✗ | ✗ | ✗ |
| `payments-api` (`Payments.Api`) | `POST /payments/process` | `payments:process` | ✓ | ✗ | ✗ | ✗ |
| `payments-api` (`Payments.Api`) | `POST /payments/refund` | `payments:refund` | ✓ | ✗ | ✗ | ✗ |

### Тестові користувачі

- **ASP.NET Identity (`Auth.Api`):**
  - `admin` / `Admin123!` (ролі: `Admin`, `User`)
  - `user` / `User1234!` (роль: `User`)
- **Duende IdentityServer (`Platform.IdentityServer`):**
  - `alice` / `Alice123!` (роль: `Admin`)
  - `bob` / `Bob12345!` (роль: `Manager`)
- **Keycloak (`Realm: DevRealmDrivers`, Pulumi IaC):**
  - `alice` / `Admin123!` (роль: `admin`)
  - `bob` / `Manager123!` (роль: `manager`)
  - `charlie` / `User1234!` (роль: `user`)
  - `dave` / `Guest123!` (роль: `guest`)

---

## Покрокова інструкція запуску

1. **Збірка та запуск тестів:**
   ```powershell
   dotnet build Platform.slnx
   dotnet test tests/Platform.Auth.Tests/Platform.Auth.Tests.csproj
   ```
2. **Запуск платформи через .NET Aspire:**
   ```powershell
   dotnet run --project Platform.AppHost/Platform.AppHost.csproj
   ```
   Порти після старту:
   - API Gateway: `http://localhost:5000`
   - Payments API: `http://localhost:5003`
   - Duende IdentityServer: `http://localhost:5010`
   - Auth Service: `http://localhost:5011`
   - Keycloak: `http://localhost:8080` (`admin` / `admin123`)
3. **Provisioning Keycloak через Pulumi:**
   ```powershell
   cd infra/keycloak
   ./deploy.ps1 -Action preview
   ./deploy.ps1 -Action up
   # Після демонстрації:
   ./deploy.ps1 -Action destroy
   ```
4. **Демонстрація запитів:**
   - Імпортуйте [Platform.Lab09.postman_collection.json](file:///D:/Programming/.net-labs/lab-09/postman/Platform.Lab09.postman_collection.json) та [Platform.Lab09.postman_environment.json](file:///D:/Programming/.net-labs/lab-09/postman/Platform.Lab09.postman_environment.json) у Postman, або використайте [requests.http](file:///D:/Programming/.net-labs/lab-09/requests.http).

---

## Відповідність критеріям оцінювання (`03-criteria.html`)

| № | Критерій | Реалізація / Посилання |
|---|---|---|
| 1 | Auth Service на ASP.NET Identity з окремою базою через Aspire | [AppHost.cs](../Platform.AppHost/AppHost.cs), [ApplicationDbContext.cs](../Services/Auth/Auth.Api/Data/ApplicationDbContext.cs), [Program.cs](../Services/Auth/Auth.Api/Program.cs) |
| 2 | JWT-сервіс: access 15 хв і refresh 7 днів з ротацією та HttpOnly cookie | [JwtTokenService.cs](../Services/Auth/Auth.Api/Services/JwtTokenService.cs), [AuthController.cs](../Services/Auth/Auth.Api/Controllers/AuthController.cs) |
| 3 | Ендпоінти register / login / refresh-token / revoke-token / logout | [AuthController.cs](../Services/Auth/Auth.Api/Controllers/AuthController.cs), [AuthValidators.cs](../Services/Auth/Auth.Api/Validators/AuthValidators.cs) |
| 4 | Підтвердження email, відновлення та зміна пароля | [AuthController.cs](../Services/Auth/Auth.Api/Controllers/AuthController.cs), [IEmailSender.cs](../Services/Auth/Auth.Api/Services/IEmailSender.cs) |
| 5 | Ролі User / Admin та захищені ендпоінти /users | [DbInitializer.cs](../Services/Auth/Auth.Api/Data/DbInitializer.cs), [UsersController.cs](../Services/Auth/Auth.Api/Controllers/UsersController.cs) |
| 6 | Gateway маршрутизує /auth і /users, мікросервіси валідують JWT | [appsettings.json](../Platform.ApiGateway/appsettings.json), [Program.cs](../Platform.ApiGateway/Program.cs) |
| 7 | IdentityServer з окремою базою, ASP.NET Identity і EF-сховищами | [Program.cs](../Platform.IdentityServer/Program.cs), [SeedData.cs](../Platform.IdentityServer/SeedData.cs) |
| 8 | ApiResources, ApiScopes і три clients | [Config.cs](../Platform.IdentityServer/Config.cs) |
| 9 | Мікросервіси приймають токени IdentityServer зі scope-based політиками | [AuthenticationExtensions.cs](../Platform.Shared.Auth/Extensions/AuthenticationExtensions.cs), [ClientCredentialsTokenHandler.cs](../Platform.Aggregator/Security/ClientCredentialsTokenHandler.cs) |
| 10 | Keycloak розгорнуто через Aspire (Траєкторія А з PostgreSQL) | [AppHost.cs](../Platform.AppHost/AppHost.cs) |
| 11 | Pulumi описує realm, resource servers зі scopes і ролі за матрицею | [Program.cs](../infra/keycloak/Program.cs) |
| 12 | Clients і тестові користувачі створюються через Pulumi | [ClientFactory.cs](../infra/keycloak/ClientFactory.cs), [Program.cs](../infra/keycloak/Program.cs) |
| 13 | Permission-based авторизація `[RequirePermission]` на кожному ендпоінті | [PermissionAuthorization.cs](../Platform.Shared.Auth/Permissions/PermissionAuthorization.cs), [OrdersController.cs](../Services/Shipping/Shipping.Api/Controllers/OrdersController.cs), [ProductsController.cs](../Services/Fleet/Fleet.Api/Controllers/ProductsController.cs), [PaymentsController.cs](../Services/Payments/Payments.Api/Controllers/PaymentsController.cs) |

---

## Відповіді на контрольні питання

1. **Різниця між access token і refresh token:** Access token — короткоживучий токен (15 хв) для доступу до API без звернення до БД; refresh token — довгоживучий (7 днів), використовується лише для отримання нового access token. Короткий час життя зменшує вікно атаки у разі компрометації.
2. **HttpOnly cookie vs localStorage:** Cookie з прапорцем `HttpOnly` недоступний з JavaScript, що захищає refresh token від крадіжки через XSS-атаки.
3. **Token rotation:** При кожному оновленні старий refresh token негайно відкликається в БД (зберігається його SHA-256 хеш), а видається новий. Це дозволяє виявити повторне використання скомпрометованого токена.
4. **Authentication vs Authorization:** Authentication відповідає на питання «хто ви?» (перевірка особи й підпису токена — `401`), Authorization — «що вам дозволено?» (перевірка ролей/permissions — `403`).
5. **Authorization Code Flow:** Інтерактивний OAuth 2.0 flow з редіректом користувача через браузер на сторінку входу IdP та обміном одноразового `code` на токен; застосовується для веб/SPA/Swagger/Postman клієнтів.
6. **Client Credentials Flow:** M2M-сценарій (сервіс-до-сервісу, наприклад `Platform.Aggregator`), де клієнт автентифікується своїм `client_id` і `client_secret` без участі користувача.
7. **PKCE:** Proof Key for Code Exchange (`code_verifier` + `code_challenge` S256) запобігає перехопленню authorization code для public clients, які не можуть безпечно зберігати `client_secret`.
8. **Roles vs Permissions:** Ролі групують користувачів (`manager`, `admin`), а permissions описують гранульовані дії (`orders:update`, `orders:delete`). Контролери перевіряють саме permissions, щоб зміна прав ролі не вимагала переписування коду сервісів.
9. **Розподілена авторизація:** Keycloak централізовано керує ролями та їх мапінгом на scopes/permissions, а кожен мікросервіс локально перевіряє потрібний permission через `[RequirePermission]`.
10. **Офлайн-валідація JWT:** Токен містить підписані claims (`roles`, `authorization.permissions`, `scope`), тому сервіс перевіряє підпис локально через публічний ключ JWKS без HTTP-запиту до IdP на кожен запит.
11. **OpenID Connect (OIDC):** Надбудова над OAuth 2.0, яка додає автентифікацію користувача (`id_token`, `/userinfo`, `openid`/`profile` scopes, discovery document).
12. **IaC (Pulumi) для IdP:** Дозволяє версіонувати конфігурацію realm, клієнтів, ролей і політик у Git, проводити code review і відтворювано розгортати середовище командою `pulumi up`.
13. **Взаємодія API Gateway з IdP:** Gateway є єдиною точкою входу, валідує JWT на периметрі, збагачує запит заголовком `X-User-Id` і прокидає `Authorization` далі мікросервісам.
14. **Різні права для однієї ролі на різних endpoints:** Кожен endpoint вимагає свій окремий permission (`orders:update` vs `orders:delete`), а роль `manager` отримує лише частину з них.
15. **Resource Server vs Client у Keycloak:** Client — застосунок, що запитує токени від імені користувача або сервісу (`orders.postman`, `orders.swagger`); Resource Server — захищений API (`orders-api`, `products-api`, `payments-api`), який визначає ресурси, scopes і політики доступу.

