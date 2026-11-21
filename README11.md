# Multi-Purpose Event Solution

This repository is a layered ASP.NET Core Web API built around user accounts, token-based authentication, and user-authored creative work. SQL Server stores user, token, and typed creativity records; BCrypt hashes passwords before they are persisted.

Account registration, token issuance and refresh, and Creativity CRUD workflows are implemented. Catalog, cart, order, and payment tables are present but do not yet have API workflows. Azure deployment assets are included but are not production-ready. The Angular UI is a [separate repository](https://github.com/Pauanesh-Kumar/Pauanesh-Kumar-MultiPurposeEvent-UI); `App.Presentation` is excluded from backend repository clones.

## What the application does

A client can register an account, sign in with an email and password to receive an access/refresh-token pair, and exchange a valid pair for a replacement. Registration validates the email and requested roles, rejects a duplicate email, and hashes the submitted password. Authentication verifies that hash, creates a signed JWT and a random refresh token, and saves the pair so refresh attempts can be checked against server-side state.

The API is hosted by `App.API`. It delegates business operations to `App.Application`, which calls use cases in `App.Domain`. Database and security implementations live in `App.Infrastructure`. This separation keeps HTTP handling, application orchestration, business rules, and technical details in distinct projects.

## Project structure

```text
MultiPurposeEventSolution/
├── App.API/                         HTTP host, controllers, middleware, settings
├── App.Application/                 DTOs, service interfaces, services, mappings
├── App.Domain/                      Domain models, contracts, roles, use cases
├── App.Infrastructure/              EF Core, SQL mappings, repositories, security
├── App.Infrastructure.Tests/        xUnit tests for API, repository, and domain use cases
├── docs/architecture.md             Project, request-flow, and deployment diagrams
├── infra/azure-sql.bicep            Azure SQL server/database template
├── k8s/                             Kubernetes Deployment and Service manifests
├── .github/workflows/               GitHub Actions CI and CD workflow definitions
├── Dockerfile                       Container build for the API
└── MultiPurposeEventSolution.slnx    .NET solution and project list
```

### What each project is responsible for

**`App.API` — the web boundary.** `Program.cs` configures the web host, dependency injection, JWT bearer authentication, CORS, Swagger, and Serilog request logging. Controllers translate HTTP requests into application-service calls. `CommonResponseMiddleware` wraps JSON responses in the common response shape, while exception middleware maps known errors and unexpected exceptions to JSON error responses.

**`App.Application` — use-case orchestration.** This project contains request and response DTOs, service interfaces, and services such as `UserService`, `AuthService`, and `CreativityService`. Services coordinate the use cases and map between API-facing data and domain models. The registration mapping uses `PasswordHashResolver` to hash the incoming password through the domain password-service contract.

**`App.Domain` — business rules and contracts.** This project defines user and token domain models, user roles, repository/service abstractions, and use cases for registration, looking up users, generating tokens, and refreshing them. The use cases depend on abstractions rather than directly opening database connections or implementing cryptography.

**`App.Infrastructure` — external technology.** This project implements the repository and security contracts. `ApplicationDBContext` maps the relational model with EF Core; repositories read and write users and user tokens; `PasswordService` uses BCrypt; and `TokenService` generates and validates JWTs and creates random refresh tokens. The EF model also includes catalog, cart, order, and payment tables, though corresponding application workflows are not currently exposed by this API.

**`App.Infrastructure.Tests` — automated checks.** The xUnit project uses Moq and Bogus for repository-oriented tests, token-expiry mapping, and Creativity type and visibility/ownership rules. These tests are not end-to-end tests against a live API or SQL Server.


### Important architectural note

`App.Application` and `App.Infrastructure` depend on `App.Domain`; the API references both and serves as the composition root. The root `Program.cs` is outside the solution projects; `App.API/App.API.csproj` is the actual web host to run.

For visual diagrams of project references, request sequences, and deployment, see [Architecture and workflows](docs/architecture.md).

## Business flows

### Creativity authoring and visibility

1. The signed-in author submits the type, title, content, metadata, and status to `POST /api/Creativity`.
2. The API reads the author ID from the validated JWT `UserId` claim. The client cannot choose an author ID or creation timestamp.
3. The application service invokes the domain use case, which validates fields and sets server timestamps before the repository saves the work.
4. Public reads return public work; authors can also see their own private work and drafts. Updates and deletes require ownership. Updates must explicitly include a status so private work is not accidentally published.

Supported types are `Poetry`, `Story`, `Song`, `VisualArt`, `Photography`, and `Other`; type is independent of `Public`, `Private`, or `Draft` status. Both create and update require a type; create defaults to public if status is omitted. `mediaUrl` is an optional link, not an upload. Existing Poetry API clients must migrate to `/api/Creativity` and send the type and, for updates, status. See the [API example](README.md#api-reference).

### 1. Registering a user

1. The client sends `POST /api/User/register-user` with the user's name, email, password, phone number, and role list.
2. `UserController` passes the request DTO to `UserService`.
3. AutoMapper converts the DTO into a domain user. During this mapping, `PasswordHashResolver` calls the password service so the plain-text password is replaced by a BCrypt hash.
4. `RegisterUserUseCase` requires an email and at least one role, checks that roles are recognized, and looks up the email to prevent duplicate registration.
5. `UserRepository` maps the domain user to the EF entity, assigns the requested database role, stamps the creation time, and saves the new record.
6. The API returns the result through its JSON response middleware. Duplicate registration and validation errors are translated by exception middleware.

### 2. Signing in and receiving tokens

1. The client calls `POST /api/Token/generate-token` with `email` and `password` in a JSON body over HTTPS.
2. `TokenController` calls `AuthService`, which delegates to `GenerateTokenUseCase`.
3. The use case loads the user and asks `PasswordService` to verify the submitted password against the stored BCrypt hash.
4. If valid, `TokenService` creates a signed JWT access token and a cryptographically random refresh token.
5. The use case saves the token pair and its expiry using `UserTokenRepository`, replacing any previous stored pair for that user.
6. The API returns the tokens in a `TokenResponseDto`.

### 3. Refreshing tokens

1. The client sends `POST /api/Token/token-refresh` with the current access and refresh tokens in the request body.
2. The refresh use case validates the access token's signature/issuer/audience, reads the user ID from its claims, and loads the user's stored token record.
3. It rejects the request if the supplied pair does not match the stored pair or the refresh-token expiry has passed.
4. For a valid pair, it creates a replacement access/refresh pair and persists it, replacing the old record. The replacement pair is returned to the client.

The JWT bearer middleware validates access tokens on protected requests. The token service intentionally allows an expired access token during refresh validation; the refresh use case separately checks the stored refresh-token expiry and token-pair match.

## HTTP endpoints

| Method and route | What it does |
| --- | --- |
| `POST /api/User/register-user` | Registers a user. The request body is `RegisterUserDto`. |
| `POST /api/Token/generate-token` | Verifies credentials supplied in a `GenerateTokenRequestDto` JSON body and returns access and refresh tokens. |
| `POST /api/Token/token-refresh` | Validates and replaces an access/refresh-token pair. Request body: `RefreshTokenRequestDto`. |
| `GET /api/Creativity/author/{authorId}?type=Story` | Reads an author's work with optional type filtering. |
| `GET /api/Creativity/{id}` | Reads public work or the authenticated author's own work. |
| `POST /api/Creativity` | Creates typed work for the authenticated user. |
| `PUT /api/Creativity/{id}` | Updates work owned by the authenticated user. |
| `DELETE /api/Creativity/{id}` | Deletes work owned by the authenticated user. |

> **Credential handling:** Sign-in requires a POST JSON body. Existing GET/query-string clients must be updated, and clients should send credentials only over HTTPS.

## Technology used

- **Runtime and API:** .NET 10, ASP.NET Core controllers, Swagger/OpenAPI.
- **Data access:** Entity Framework Core with the SQL Server provider.
- **Authentication and credentials:** JWT bearer authentication, BCrypt password hashing, and cryptographically random refresh tokens.
- **Mapping and logging:** AutoMapper and Serilog (console/file sinks and request logging).
- **Tests:** xUnit, Moq, Bogus, and coverlet coverage collection.
- **Delivery assets:** Docker, GitHub Actions, Azure Bicep, and Kubernetes.

## Run the API locally

You need the .NET 10 SDK and a SQL Server instance that the API can reach. The API reads configuration from the standard .NET configuration system. Prefer .NET user-secrets for local development or environment variables in hosted environments.

Set these values before starting the API:

| Configuration key | Meaning |
| --- | --- |
| `ConnectionStrings__DatabaseConnection` | SQL Server connection string used by EF Core. |
| `Jwt__Secret` | Private signing key used to issue and validate JWTs. Keep it secret and use a strong value. |
| `Jwt__Issuer` | Issuer written to and expected in access tokens. |
| `Jwt__Audience` | Audience written to and expected in access tokens. |
| `Jwt__TokenExpiryInMinutes` | Lifetime of an access token, in minutes. |
| `Jwt__RefreshTokenExpiryInDays` | Refresh-token lifetime used by the token mapping configuration. |

Then restore, build, and run from the repository root:

```powershell
dotnet restore .\MultiPurposeEventSolution.slnx
dotnet build .\MultiPurposeEventSolution.slnx --configuration Release
dotnet run --project .\App.API\App.API.csproj
```

When the host starts, open `/swagger` to explore the API. Provision the existing application schema first. The script `App.Infrastructure/Data/Sql/20261121_CreateCreativities.sql` creates the creativity table or upgrades an existing Poetry table, retaining its data as type `Poetry`. It stops when both tables already exist and does not initialize the legacy application schema. The script has not been tested against live SQL Server; back up and validate on an isolated copy before applying it.

## Run tests

Run the current test project with:

```powershell
dotnet test .\App.Infrastructure.Tests\App.Infrastructure.Tests.csproj --configuration Release
```

The test project covers repository-facing behavior, token mapping, and Creativity type, visibility and ownership. It does not currently run integration tests against a live SQL Server or end-to-end HTTP tests against the API.

## CI and deployment

The repository includes automation and infrastructure files for an intended Azure deployment:

- `.github/workflows/ci.yml` runs restore, Release build, tests with coverage, and SonarQube analysis on a self-hosted Windows runner.
- `.github/workflows/cd.yml` is a gated workflow intended to deploy Azure SQL and Kubernetes resources to AKS; it is not production-ready until image publishing, runtime secrets, and schema deployment are configured.
- `Dockerfile` builds and publishes the API container.
- `k8s/deployment.yaml` requests two API replicas; `k8s/service.yaml` exposes them through a Kubernetes `LoadBalancer` service.

These files describe intended infrastructure but the deployment is not currently turnkey. In particular:

1. CD requires a successful CI run for a push to `main` and the repository variable `ENABLE_AZURE_DEPLOYMENT` set to `true`. Leave it disabled until deployment prerequisites are complete.
2. The checked-in CI workflow does not build and push the container image that the CD workflow expects in ACR.
3. CD does not supply the SQL connection string or JWT settings to Kubernetes, and no EF Core migrations are checked in; its database-update command is not ready to use.
4. Azure, AKS, SQL, and SonarQube secrets and environment values must be configured outside source control. The API also requires a production connection string and JWT signing secret.

Resolve these issues and provision the required GitHub secrets before enabling CD. See [the deployment flow diagram and notes](docs/architecture.md#ci-and-deployment-workflow) for the visual overview.
