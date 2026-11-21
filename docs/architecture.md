# Architecture and workflows

This is the current architecture reference for the checked-in solution. It uses the uploaded architecture brief and portfolio PDF as background, but the live project files take precedence where those source documents describe older behavior. In particular, sign-in now uses a JSON POST body, project dependencies point inward, the container targets .NET 10, and AutoMapper is on patched version 16.3.0.

## Contents

1. [Scope and system context](#scope-and-system-context)
2. [Projects and dependency rules](#projects-and-dependency-rules)
3. [Runtime workflows](#runtime-workflows)
4. [Cross-cutting behavior](#cross-cutting-behavior)
5. [Data architecture](#data-architecture)
6. [Security architecture](#security-architecture)
7. [Deployment architecture](#deployment-architecture)
8. [Testing strategy](#testing-strategy)
9. [Design decisions and trade-offs](#design-decisions-and-trade-offs)
10. [Current limitations and follow-up](#current-limitations-and-follow-up)
11. [Glossary](#glossary)

## Scope and system context

The runnable product in this solution is a .NET 10 ASP.NET Core Web API. Its implemented business scope is user registration, credential verification, JWT access-token issuing, and refresh-token exchange backed by SQL Server.

Catalog, cart, order, and payment tables are present in the EF Core model, but corresponding API workflows are not implemented. A poetry controller/interface exists without a registered service implementation. The root `package.json` lists Angular packages, but no Angular workspace or frontend source is included.

```mermaid
flowchart LR
	Client[HTTP client]
	Swagger[Swagger UI]
	API[Multi-Purpose Event API<br/>ASP.NET Core / .NET 10]
	DB[(SQL Server)]

	Client -->|HTTPS + JSON| API
	Swagger -->|HTTP + JSON| API
	API -->|EF Core| DB
```

## Projects and dependency rules

Project-reference arrows below point from the referencing project toward the project it depends on.

```mermaid
flowchart TB
	Client[HTTP client / Swagger UI] --> API[App.API<br/>host, controllers, middleware]
	API --> APP[App.Application<br/>services, DTOs, mappings]
	API --> INFRA[App.Infrastructure<br/>EF Core, repositories, security]
	APP --> DOMAIN[App.Domain<br/>use cases, entities, contracts]
	INFRA --> DOMAIN
	INFRA --> DB[(SQL Server)]
	TESTS[App.Infrastructure.Tests] -. references .-> API
	TESTS -. references .-> APP
	TESTS -. references .-> DOMAIN
	TESTS -. references .-> INFRA
```

The production project dependencies follow the Clean Architecture direction:

- `App.API` is the composition root. It references Application and Infrastructure and wires their registrations during startup.
- `App.Application` references Domain only. It coordinates use cases through application services, DTOs, and mappings.
- `App.Infrastructure` references Domain and implements its repository and security-service contracts.
- `App.Domain` has no project references; it owns the core use cases, models, roles, and abstractions.
- `App.Infrastructure.Tests` is an outer test project and references the production projects to test them.

### Project responsibilities

| Project | Main responsibilities | Representative contents |
| --- | --- | --- |
| `App.API` | HTTP boundary and dependency composition | `Program.cs`, controllers, JWT bearer setup, Swagger, CORS, Serilog, response/error middleware |
| `App.Application` | Use-case orchestration and transport models | `AuthService`, `UserService`, DTOs, service interfaces, AutoMapper profile and password-hash resolver |
| `App.Domain` | Business rules and contracts | User/token models, `RoleEnum`, registration and token use cases, repository/service interfaces |
| `App.Infrastructure` | Technical adapters | EF Core `ApplicationDBContext`, repositories, entity mappings, BCrypt password service, JWT/token service |
| `App.Infrastructure.Tests` | Automated checks | xUnit tests with Moq and Bogus, including controller contract checks |

## Runtime workflows

The API uses controller routes under `/api/[controller]`. Sign-in credentials are sent in the request body; the GET/query-string behavior shown in the older uploaded architecture files is no longer current.

### User registration

```mermaid
sequenceDiagram
	actor Client
	participant API as App.API / UserController
	participant App as App.Application / UserService
	participant Map as AutoMapper / PasswordHashResolver
	participant UC as App.Domain / RegisterUserUseCase
	participant Repo as App.Infrastructure / UserRepository
	participant DB as SQL Server

	Client->>API: POST /api/User/register-user
	API->>App: RegisterUserAsync(RegisterUserDto)
	App->>Map: Map request to UserDomain
	Map->>Map: Hash password with BCrypt service
	Map-->>App: UserDomain with password hash
	App->>UC: RegisterUserAsync(user)
	UC->>Repo: Look up email
	Repo->>DB: Query user and role records
	DB-->>Repo: Existing user or no match
	Repo-->>UC: Lookup result
	UC->>UC: Validate email and requested roles
	UC->>Repo: Add user
	Repo->>DB: Insert user and save
	DB-->>Repo: Save result
	Repo-->>UC: Registration result
	UC-->>App: Registration result
	App-->>API: Result
	API-->>Client: Common JSON response
```

Registration requires an email and at least one role, checks the requested role names against `RoleEnum`, and rejects an existing email. In the current repository implementation, the user repository assigns the first requested role when it persists the account. The password is BCrypt-hashed during request-to-domain mapping before persistence.

### Sign in and issue tokens

```mermaid
sequenceDiagram
	actor Client
	participant API as App.API / TokenController
	participant App as App.Application / AuthService
	participant UC as App.Domain / GenerateTokenUseCase
	participant UserRepo as App.Infrastructure / UserRepository
	participant Security as BCrypt + TokenService
	participant TokenRepo as App.Infrastructure / UserTokenRepository
	participant DB as SQL Server

	Client->>API: POST /api/Token/generate-token (JSON body)
	API->>App: GenerateTokenAsync(email, password)
	App->>UC: ExecuteAsync(email, password)
	UC->>UserRepo: Find user by email
	UserRepo->>DB: Read user and role data
	DB-->>UserRepo: User record
	UserRepo-->>UC: UserDomain
	UC->>Security: Verify submitted password
	UC->>Security: Generate signed JWT and random refresh token
	UC->>TokenRepo: Persist token pair and expiry
	TokenRepo->>DB: Replace previous token row and save
	DB-->>TokenRepo: Save result
	UC-->>App: Token pair
	App-->>API: TokenResponseDto
	API-->>Client: JSON token response
```

The request body is `GenerateTokenRequestDto` and requires both `Email` and `Password`. The controller forwards credentials to the application service and does not log the credential values.

### Refresh tokens

1. The client sends `POST /api/Token/token-refresh` with an access token and refresh token in a JSON body.
2. The token service validates the access token signature, issuer, and audience; lifetime validation is intentionally skipped for this refresh path.
3. The use case obtains the user ID from the token claims and loads the user's persisted token pair.
4. The refresh is rejected if the submitted pair does not match the stored pair or the stored refresh-token expiry has passed.
5. On success, the system generates and persists a replacement pair, invalidating the old pair.

## Cross-cutting behavior

- **Dependency injection:** `App.API` calls `AddApplication()` and `AddInfrastructure(...)`, then scans the Application and Infrastructure assemblies for AutoMapper profiles.
- **Mapping:** AutoMapper converts request DTOs to domain models and domain models to persistence entities. `PasswordHashResolver` performs registration password hashing during the DTO mapping.
- **Responses:** `CommonResponseMiddleware` wraps JSON responses in the common response DTO. Exception middleware maps known exceptions and unexpected failures to JSON error responses.
- **Logging:** Serilog request logging is enabled by the API host. The token controller no longer logs credentials.
- **API description:** Swagger/OpenAPI is registered by the API host and exposed at `/swagger`.
- **CORS:** the API currently allows any origin, method, and header. Replace this broad policy with an origin allowlist before production use.

## Data architecture

`ApplicationDBContext` uses EF Core and SQL Server. Authentication workflows use users, roles, and user-token records. The same EF model also contains catalog, cart, order, and payment tables, but the API does not currently expose those business workflows.

Each user has the latest access/refresh-token pair persisted in the user-token table. Signing in or refreshing replaces the previous record. The current repository stores token values directly rather than storing only a cryptographic hash of the refresh token; hashing refresh tokens at rest is a recommended hardening step.

There are no EF Core migration files checked into the repository. A compatible database schema must be provisioned separately before database-backed endpoints can operate. The checked-in CD database-update command is not sufficient to initialize the schema in its current form.

## Security architecture

| Area | Current implementation | Important boundary |
| --- | --- | --- |
| Passwords | BCrypt hash is produced during registration mapping and verified during sign-in. | Plain passwords must never be logged or persisted. |
| Sign-in request | `POST /api/Token/generate-token` binds `GenerateTokenRequestDto` from JSON; required properties are validated by the API controller behavior. | Send requests over HTTPS. Existing GET/query-parameter clients must be migrated. |
| Access tokens | `TokenService` issues signed JWTs with configured issuer, audience, expiry, and user claims. The API validates incoming signed tokens with configured validation parameters. | Keep JWT signing material in a secret store/environment, not source control. |
| Refresh tokens | Random refresh tokens are checked against the stored token pair and expiry; refresh rotates the pair. | Current stored refresh token is not hashed at rest; consider hashing and constant-time comparison. |
| Error details | The exception middleware only includes full exception details in Development. | Do not enable Development settings in production. |
| Cross-origin access | CORS is currently configured with AllowAnyOrigin/Method/Header. | Replace with an allowlist for deployed clients. |

## Deployment architecture

```mermaid
flowchart LR
	Push[Push or pull request to main] --> CI[GitHub Actions CI]
	CI --> Restore[Restore and Release build]
	Restore --> Tests[Tests with coverage]
	Tests --> Sonar[SonarQube analysis]
	Sonar --> Gate{Successful main push<br/>and opt-in enabled?}
	Gate -->|Yes| SQL[Deploy Azure SQL via Bicep]
	SQL --> AKS[Set AKS context]
	AKS --> K8S[Apply Deployment and Service]
	K8S --> Rollout[Wait for rollout]
	ACR[(Expected ACR image<br/>not published by current CI)] -. required .-> K8S
```

| Asset | Purpose |
| --- | --- |
| `Dockerfile` | Multi-stage .NET 10 image build and publish for `App.API` |
| `infra/azure-sql.bicep` | Azure SQL server and database template |
| `k8s/deployment.yaml` | Two API pod replicas and a replaceable image marker |
| `k8s/service.yaml` | Kubernetes `LoadBalancer` service on port 80 |
| `.github/workflows/ci.yml` | Restore, Release build, tests/coverage, and SonarQube analysis |
| `.github/workflows/cd.yml` | Gated workflow intended to provision SQL and deploy to AKS |

The CD workflow name matches the CI workflow. It runs only after a successful CI push to `main` and only when the repository variable `ENABLE_AZURE_DEPLOYMENT` is explicitly set to `true`. Keep that variable disabled until image publishing, runtime settings, and schema deployment have been completed and tested.

Current deployment prerequisites:

1. CI does not build or push the ACR image referenced by CD.
2. Kubernetes pods do not receive the SQL connection string or JWT configuration. Pass required settings using Kubernetes Secrets or an approved secret store.
3. No EF migrations are checked in, and the CD `dotnet ef database update` command has no explicit project/startup-project arguments. Add migrations and a tested schema deployment step.
4. Configure Azure, SQL, AKS, SonarQube, and JWT values as protected repository/environment secrets. Never write secrets to source files or workflow logs.

## Testing strategy

`App.Infrastructure.Tests` is an xUnit project using Moq and Bogus. Existing tests cover repository-facing behavior, token-expiry mapping, and controller contract checks for POST-body sign-in, required credentials, forwarding behavior, and absence of credential logging. The suite does not currently run integration tests against a live SQL Server or end-to-end HTTP tests across registration and token workflows.

## Design decisions and trade-offs

| Decision | Benefit | Trade-off or next step |
| --- | --- | --- |
| Separate API, Application, Domain, and Infrastructure projects | Distinct responsibilities and replaceable infrastructure adapters. | Preserve inward dependencies as features are added. |
| Put repository and security contracts in Domain | Business use cases do not depend on EF Core or token implementation details. | Concrete adapter registration is composed by the API host. |
| Use EF Core with SQL Server | Relational persistence with a mature ORM and tooling. | Add migrations and integration tests to make schema changes repeatable. |
| BCrypt-hash account passwords | Salted password hashing is deliberately expensive. | Avoid logging password/hash material and use a strong password policy. |
| JWT access tokens with server-side refresh state | Fast access-token validation while retaining control over refresh. | Current design limits each user to one active token pair and stores refresh tokens un-hashed. |
| Hash during DTO mapping | Password is hashed before persistence mapping. | Hashing is implicit in mapping; an explicit application/use-case step may be easier to audit. |

## Current limitations and follow-up

1. Add an ACR image-publishing job to CI and ensure its tag matches the CD input.
2. Provide SQL/JWT runtime configuration to Kubernetes pods through protected secrets.
3. Add EF migrations and configure a tested database deployment command before enabling CD.
4. Keep `ENABLE_AZURE_DEPLOYMENT` disabled until deployment prerequisites work end-to-end.
5. Narrow the permissive CORS policy, hash refresh tokens at rest, and add integration/end-to-end tests before production use.
6. Poetry routes, commerce workflows, and an Angular frontend are not implemented as complete features.

## Glossary

| Term | Meaning |
| --- | --- |
| ACR | Azure Container Registry |
| AKS | Azure Kubernetes Service |
| BCrypt | Adaptive salted password-hashing algorithm |
| CI/CD | Continuous Integration / Continuous Delivery |
| DTO | Data Transfer Object used at an application boundary |
| EF Core | Entity Framework Core object-relational mapper |
| JWT | Signed JSON Web Token used for authentication |
| Refresh token | Random credential exchanged for a replacement access/refresh pair |
