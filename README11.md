# Multi-Purpose Event Solution

This repository is a layered ASP.NET Core Web API built around user accounts and token-based authentication. The implemented API supports account registration, issuing JWT access tokens, and refreshing tokens. SQL Server stores user and token records; BCrypt hashes passwords before they are persisted.

The repository also contains the beginnings of other features and deployment infrastructure. This guide distinguishes what is wired and usable from what is currently scaffolding, so readers can understand both the system and its present boundaries.

> **Current scope:** The runnable product in this solution is the .NET API. Although the root `package.json` lists Angular packages, there is no Angular workspace or frontend source code checked in.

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
├── App.Infrastructure.Tests/        xUnit tests for infrastructure-related behavior
├── docs/architecture.md             Project, request-flow, and deployment diagrams
├── infra/azure-sql.bicep            Azure SQL server/database template
├── k8s/                             Kubernetes Deployment and Service manifests
├── .github/workflows/               GitHub Actions CI and CD workflow definitions
├── Dockerfile                       Container build for the API
└── MultiPurposeEventSolution.slnx    .NET solution and project list
```

### What each project is responsible for

**`App.API` — the web boundary.** `Program.cs` configures the web host, dependency injection, JWT bearer authentication, CORS, Swagger, and Serilog request logging. Controllers translate HTTP requests into application-service calls. `CommonResponseMiddleware` wraps JSON responses in the common response shape, while exception middleware maps known errors and unexpected exceptions to JSON error responses.

**`App.Application` — use-case orchestration.** This project contains request and response DTOs, service interfaces, and services such as `UserService` and `AuthService`. Services coordinate the use cases and map between API-facing data and domain models. The registration mapping uses `PasswordHashResolver` to hash the incoming password through the domain password-service contract.

**`App.Domain` — business rules and contracts.** This project defines user and token domain models, user roles, repository/service abstractions, and use cases for registration, looking up users, generating tokens, and refreshing them. The use cases depend on abstractions rather than directly opening database connections or implementing cryptography.

**`App.Infrastructure` — external technology.** This project implements the repository and security contracts. `ApplicationDBContext` maps the relational model with EF Core; repositories read and write users and user tokens; `PasswordService` uses BCrypt; and `TokenService` generates and validates JWTs and creates random refresh tokens. The EF model also includes catalog, cart, order, and payment tables, though corresponding application workflows are not currently exposed by this API.

**`App.Infrastructure.Tests` — automated checks.** The xUnit project uses Moq and Bogus for repository-oriented tests and checks token-expiry mapping. These tests are not end-to-end tests against a live API or SQL Server.

### Important architectural note

The project references currently include a direct reference from `App.Application` to `App.Infrastructure`, as well as the expected reference to `App.Domain`. That dependency is shown as it exists in the repository; it is not the dependency direction usually recommended for a strict Clean Architecture design. The root `Program.cs` is also outside the solution projects; `App.API/App.API.csproj` is the actual web host to run.

For visual diagrams of project references, request sequences, and deployment, see [Architecture and workflows](docs/architecture.md).

## Business flows

### 1. Registering a user

1. The client sends `POST /api/User/register-user` with the user's name, email, password, phone number, and role list.
2. `UserController` passes the request DTO to `UserService`.
3. AutoMapper converts the DTO into a domain user. During this mapping, `PasswordHashResolver` calls the password service so the plain-text password is replaced by a BCrypt hash.
4. `RegisterUserUseCase` requires an email and at least one role, checks that roles are recognized, and looks up the email to prevent duplicate registration.
5. `UserRepository` maps the domain user to the EF entity, assigns the requested database role, stamps the creation time, and saves the new record.
6. The API returns the result through its JSON response middleware. Duplicate registration and validation errors are translated by exception middleware.

### 2. Signing in and receiving tokens

1. The client calls `GET /api/Token/generate-token` with `email` and `password` query parameters.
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
| `GET /api/Token/generate-token` | Verifies credentials supplied as query parameters and returns access and refresh tokens. |
| `POST /api/Token/token-refresh` | Validates and replaces an access/refresh-token pair. Request body: `RefreshTokenRequestDto`. |

`PoetryController` is also present, with poem read/create/update/delete routes, and `IPoetryService` describes the expected operations. However, the repository does not contain a poetry-service implementation or register one in dependency injection. Those routes are not a completed, wired feature and should not be presented as working functionality.

> **Credential handling:** The sign-in endpoint currently places the email and password in URL query parameters. URLs can be recorded in browser history, proxies, and logs. In addition, `TokenController` currently writes the supplied email and password to an information-level log message. Before exposing this API to real users, change sign-in to accept credentials in a POST request body and remove sensitive values from logs.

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

When the host starts, use the local address it prints and open `/swagger` to explore the API. Database schema setup/migrations must be applied to the configured SQL Server before database-backed calls can succeed.

## Run tests

Run the current test project with:

```powershell
dotnet test .\App.Infrastructure.Tests\App.Infrastructure.Tests.csproj --configuration Release
```

The test project covers repository-facing behavior and token mapping. It does not currently run integration tests against a live SQL Server or end-to-end HTTP tests against the API.

## CI and deployment

The repository includes automation and infrastructure files for an intended Azure deployment:

- `.github/workflows/ci.yml` runs restore, Release build, tests with coverage, and SonarQube analysis on a self-hosted Windows runner.
- `.github/workflows/cd.yml` describes deploying Azure SQL from `infra/azure-sql.bicep`, selecting an AKS cluster, applying the Kubernetes resources, waiting for rollout, and running EF Core migrations.
- `Dockerfile` builds and publishes the API container.
- `k8s/deployment.yaml` requests two API replicas; `k8s/service.yaml` exposes them through a Kubernetes `LoadBalancer` service.

These files describe intended infrastructure but the deployment is not currently turnkey. In particular:

1. The CD workflow listens for a workflow named `CI - build, test and push image to ACR`, but the checked-in CI workflow is named `CI - Build, Test, and SonarQube Analysis`.
2. The Dockerfile uses .NET 9 SDK/runtime images, while the projects target `net10.0`.
3. The checked-in CI workflow does not build and push the container image that the CD workflow expects in ACR.
4. Azure, AKS, SQL, and SonarQube secrets and environment values must be configured outside source control. The API also requires a production connection string and JWT signing secret.

Resolve these mismatches and provision the required GitHub secrets before treating the CD workflow as a working release pipeline. See [the deployment flow diagram and notes](docs/architecture.md#ci-and-deployment-workflow) for the visual overview.
