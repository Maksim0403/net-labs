# Lab 09 Progress Audit

Audit basis: `01-instruction.html`, `02-structure.html`, and `03-criteria.html`.

| Requirement / criterion | Status | File(s) | What is left |
|---|---|---|---|
| Auth Service: ASP.NET Identity, separate `IdentityDb`, JWT, Identity migrations | partial | `Services/Auth/Auth.Api/`, `Platform.AppHost/AppHost.cs` | Compiles; runtime migration/endpoint verification and secret externalization remain. |
| JWT access 15 min, refresh 7 days, DB persistence and rotation | partial | `Services/Auth/Auth.Api/Services/`, `Models/RefreshToken.cs`, `Controllers/AuthController.cs` | Verify all refresh/revoke/logout paths and cookie-only behavior against the rubric; test expiry/rotation. |
| Register, login, refresh-token, revoke-token, logout | partial | `Services/Auth/Auth.Api/Controllers/AuthController.cs` | Execute endpoint-level tests and fix any behavioral gaps. |
| Email confirmation, resend, forgot/reset/change password | partial | `Services/Auth/Auth.Api/Controllers/AuthController.cs`, `Services/Auth/Auth.Api/Services/IEmailSender.cs` | Verify one-time token behavior, reset revocation, and response/security behavior. |
| Roles `User` / `Admin` and protected `/users` owner/admin endpoints | partial | `Services/Auth/Auth.Api/Data/DbInitializer.cs`, `Controllers/UsersController.cs` | Verify role seeding and every owner/admin rule with tests. |
| Duende IdentityServer: separate DB, ASP.NET Identity, EF configuration/operational stores | partial | `Platform.IdentityServer/`, `Platform.AppHost/AppHost.cs`, `Platform.IdentityServer/Migrations/` | Compiles; verify migrations and Quickstart login/consent flow at runtime. |
| Duende clients/resources: Authorization Code, Client Credentials, PKCE | partial | `Platform.IdentityServer/Config.cs`, `SeedData.cs` | Verify all three clients and real token flows; move credentials to secrets/config. |
| IdentityServer tokens, scope policies, Aggregator Client Credentials integration | partial | `Platform.Shared.Auth/`, `Platform.Aggregator/`, service `Program.cs` files | Verify downstream audience/scope policy behavior and end-to-end Aggregator calls. |
| Keycloak via Aspire with realm and service configuration | partial | `Platform.AppHost/AppHost.cs`, `Platform.Shared.Auth/` | Compiles; verify container connectivity, realm bootstrap, and runtime issuer settings. |
| Pulumi realm, resource servers, scopes, role/permission matrix | partial | `infra/keycloak/Program.cs`, `ClientFactory.cs` | Verify `pulumi up`; eliminate hardcoded secrets and confirm all policy relationships. |
| Pulumi clients and test users for all roles | partial | `infra/keycloak/Program.cs`, `ClientFactory.cs` | Verify users, clients, mappers, outputs, and provisioning idempotency. |
| Local permission checks and matrix (`manager` PUT orders = OK, DELETE = 403) | partial | `Platform.Shared.Auth/Permissions/`, `Services/Shipping/`, `Services/Fleet/`, `Services/Payments/`, `tests/Platform.Auth.Tests/` | Orders/products matrix passes; Payments matrix still returns 401 for authenticated test tokens and needs fixture/runtime diagnosis. |
| orders-api, products-api, payments-api | partial | `Services/Shipping/Shipping.Api/`, `Services/Fleet/Fleet.Api/`, `Services/Payments/Payments.Api/` | Confirm naming/route compatibility with the Lab 09 contract and complete required endpoint coverage. |
| API Gateway and Aggregator integration | partial | `Platform.ApiGateway/`, `Platform.Aggregator/`, `Platform.AppHost/AppHost.cs` | Gateway and Aggregator compile; verify runtime YARP routing, authorization-before-proxying, forwarding, and token flow. |
| Tests | partial | `tests/Platform.Auth.Tests/`, `lab-09/requests.http` | Discover/run tests after the solution builds; add missing endpoint/integration coverage. Compilation fixes completed; matrix execution remains. |
| Postman/.http artifacts | done | `lab-09/postman/`, `lab-09/requests.http` | URLs, variables, auth flows, and manager 200/403 examples are present; runtime validation remains. |
| README in Ukrainian, Mermaid diagram, criteria mapping | done | `lab-09/README.md` | Replaced machine-specific absolute criteria links with portable repository-relative links. |

## Ordered remaining tasks

1. Build the solution and resolve compilation errors.
2. Run the existing auth and permission tests; fix the permission matrix first.
3. Verify/fix all required Auth Service flows and role/owner rules.
4. Verify/fix orders, products, and payments endpoint contracts and local policies.
5. Verify Duende migrations, clients, Authorization Code, PKCE, and Client Credentials flows.
6. Verify Aggregator and Gateway end-to-end routing/authentication.
7. Verify Keycloak Aspire startup and run `pulumi up` with secrets supplied externally.
8. Complete/repair Pulumi users, clients, scopes, and permission mappings.
9. Validate Postman and `.http` requests; update Ukrainian README and criteria links.
10. Run the full test/build validation and commit each completed task conventionally.

## Execution notes

- Build-errors item completed: added the missing Aspire PostgreSQL hosting package and aligned permission-test fixtures with current shipping DTOs. AppHost and `Platform.Auth.Tests` build successfully.
- Assumption: existing endpoint names (`Shipping` for orders and `Fleet` for products) are the established Lab 02/03 services and will be kept unless tests prove a compatibility gap.
- Permission item result: orders/products endpoint tests pass; 46/57 auth tests pass, with 11 Payments cases failing as 401 instead of expected 200/403.
- Authentication approaches item result: Auth.Api, IdentityServer, and Keycloak Pulumi projects compile; runtime provisioning/flow verification remains.
- Gateway/Aggregator item result: both projects compile; runtime integration remains.
- Postman/README item result: request artifacts cover the three auth approaches and permission examples; README criteria links are portable.
- Final validation: `dotnet build Platform.slnx --no-restore` succeeds. The permission test suite still has 11 Payments cases failing with 401; this remains the highest-priority follow-up.
