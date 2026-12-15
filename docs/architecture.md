# Architecture and workflows

This is the current architecture reference for the checked-in solution. It uses the uploaded architecture brief and portfolio PDF as background, but the live project files take precedence where those source documents describe older behavior. In particular, sign-in now uses a JSON POST body, project dependencies point inward, the container targets .NET 10, and AutoMapper is on patched version 16.3.0.

## Contents

1. [Scope and system context](#scope-and-system-context)
2. [Projects and dependency rules](#projects-and-dependency-rules)
3. [Runtime workflows](#runtime-workflows)
4. [Cross-cutting behavior](#cross-cutting-behavior)
5. [Data architecture](#data-architecture)
6. [AI architecture and workflows](#ai-architecture-and-workflows)
7. [Security architecture](#security-architecture)
8. [Deployment architecture](#deployment-architecture)
9. [Testing strategy](#testing-strategy)
10. [Design decisions and trade-offs](#design-decisions-and-trade-offs)
11. [Current limitations and follow-up](#current-limitations-and-follow-up)
12. [Glossary](#glossary)

## Scope and system context

The system combines the Angular 20 browser UI, the .NET 10 ASP.NET Core main API, and a separately deployed AI service. The main API implements authentication, type-aware Creativity, attachments and public interactions backed by SQL Server. The Angular UI and AI service have independent repositories and release lifecycles; `App.Presentation` is excluded from backend repository clones.

The main API proxies public Q&A, optional writing review and optional feedback sentiment to the AI service. Browser requests go only to the main API, which owns the service credentials. Public poetry recommendations instead use the API's in-process ML.NET model. Event RAG/agents belong to the separate AI service; they are not the Angular `/questions` feature. Catalog, cart, order and payment tables exist without API workflows. The database has no baseline EF migration; checked-in SQL scripts extend an already-provisioned application database.

```mermaid
flowchart LR
	Client[HTTP client]
	Swagger[Swagger UI]
	API[Multi-Purpose Event API<br/>ASP.NET Core / .NET 10]
	DB[(SQL Server)]

	Client -->|Bearer token + JSON| API
	Swagger -->|HTTP + JSON| API
	API -->|Domain contracts| Infra[Infrastructure adapters]
	Infra -->|EF Core| DB
```

The preceding diagram is an API-only request view; the integrated topology below adds the Angular UI, AI service and local recommendation model.

### Full application topology

```mermaid
flowchart LR
	UI["Angular 20<br/>public, author and messaging UI"] -->|"HTTP / JSON / JWT"| API
	subgraph Main["Main API - .NET 10"]
		API["Controllers and DI"] --> APP["Application orchestration"]
		API --> PORTS["Domain use cases and ports"]
		APP --> PORTS
		API --> INFRA["Infrastructure adapters"]
		INFRA -. "implements" .-> PORTS
		INFRA --> ML["ML.NET trainer and model"]
	end
	INFRA --> SQL[("SQL Server: creativity, media, messages")]
	ML -->|"public poetry and reactions"| SQL
	INFRA -->|"service key: Q&A, review, sentiment"| AI["Separate AI API - .NET 11"]
	AI --> PG[("PostgreSQL / pgvector")]
	AI --> Provider["Local Ollama or configured model provider"]
```

The dotted arrow denotes contract implementation; it is not an HTTP request. The model and trainer shown inside the main API recommend public poetry, not AI-service event recommendations.

## Projects and dependency rules

Project-reference arrows below point from the referencing project toward the project it depends on.

```mermaid
flowchart TB
	Client[HTTP client / Swagger UI] --> API[App.API<br/>host, controllers, middleware]
	API --> APP[App.Application<br/>services, DTOs, mappings]
	API --> INFRA[App.Infrastructure<br/>EF Core, AI HTTP, ML.NET, security]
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
- `App.Infrastructure` references Domain and implements persistence, security, AI HTTP and recommendation contracts; it owns the hosted ML.NET trainer.
- `App.Domain` has no project references; it owns the core use cases, models, roles, and abstractions.
- `App.Infrastructure.Tests` is an outer test project and references the production projects to test them.

### Project responsibilities

| Project | Main responsibilities | Representative contents |
| --- | --- | --- |
| `App.API` | HTTP boundary and dependency composition | `Program.cs`, controllers, JWT bearer setup, Swagger, CORS, Serilog, response/error middleware |
| `App.Application` | Use-case orchestration and transport models | `AuthService`, `UserService`, `CreativityService`, DTOs, service interfaces, AutoMapper profile and password-hash resolver |
| `App.Domain` | Business rules and contracts | User/token and Creativity models, `RoleEnum`, registration, token and Creativity use cases, repository/service interfaces |
| `App.Infrastructure` | Technical adapters | EF Core repositories, AI HTTP clients, ML.NET recommendation model and hosted trainer, BCrypt password and JWT services |
| `App.Infrastructure.Tests` | Automated checks | xUnit tests with Moq and Bogus, including controller contract checks |

## Runtime workflows

Creativity attachments are stored in SQL Server's `CreativityMedia` table, one per creation, after applying `20261214_CreateCreativityMedia.sql`. Authenticated owners can upload, replace and remove files; content reads recheck current publication status and ownership. Only selected image, video and document types are accepted, with signature and size checks. The binary endpoint bypasses the JSON response envelope and supports HTTP ranges. Documents download, and private UI media is fetched with authorization. File validation is not malware scanning; production deployments need additional scanning and quotas.

The API host runs the Infrastructure creativity recommendation worker, which checks the latest 1,000 public poems at startup and every minute. It fits an ML.NET text feature model only when the corpus changes and atomically swaps in-memory vectors. Requests fetch current public candidates and browser reactions from SQL Server, score unseen poems against positive reactions, and label cold-start results as recent. No private content enters training. The browser identifier is not a user account, and the in-memory model is rebuilt per API instance after restart.

The API uses controller routes under `/api/[controller]`. Sign-in credentials are sent in the request body; the GET/query-string behavior shown in the older uploaded architecture files is no longer current.

### AI architecture and workflows

The Angular UI calls only the main API. AI endpoints, provider credentials and model selection are configured on the server; no AI key or direct AI-service URL is shipped to the browser. The main API validates the AI-service response and returns bounded results to the UI.

```mermaid
flowchart LR
    subgraph Angular[Angular browser UI]
        Questions[/questions/]
        Review[Create/edit writing review]
        Summary[Author feedback summary]
        Feed[Public poetry feed]
    end
    subgraph MainAPI[ASP.NET Core main API]
        QAPI[Public questions controller]
        WAPI[Writing assistant controller]
        FAPI[Feedback summary controller]
        RecAPI[Creativity recommendations controller]
        App[Application orchestration and domain use cases]
        Ports[Domain AI, recommendation and repository ports]
        AIAdapter[Infrastructure AI HTTP adapters]
        DataAdapter[Infrastructure EF repositories and recommendation adapter]
        Model[Infrastructure ML.NET model and hosted trainer]
    end
    SQL[(Main SQL Server)]
    AI[Separate AI service]
    AIPG[(AI service PostgreSQL / temporary pgvector search)]
    Provider[Local Ollama or configured chat and embedding provider]
    Questions --> QAPI --> App
    Review --> WAPI --> Ports
    Summary --> FAPI --> App
    Feed --> RecAPI --> Ports
    App --> Ports
    Ports -->|resolved at runtime| AIAdapter
    Ports -->|resolved at runtime| DataAdapter
    AIAdapter -->|Q&A, review, sentiment| AI
    AI --> AIPG
    AI --> Provider
    DataAdapter --> SQL
    DataAdapter --> Model
    Model -->|public corpus| SQL
```

| Feature and UI | Main API behavior | AI/model behavior and boundaries |
| --- | --- | --- |
| Public Q&A at `/questions` | `POST /api/public-questions` retrieves up to 50 recent public creations, sends excerpts capped at 3,000 characters, then validates returned answer/source IDs and rechecks the source snapshot before returning links. A changed/deleted/restricted source returns 409. | The AI service embeds the question and candidates per request, selects up to five relevant works using temporary PostgreSQL/pgvector storage, and generates an answer. Older works are not searched; answers/citations can be wrong. No persistent creativity vector index is maintained. |
| Writing suggestions on create/edit | Authenticated `POST /api/writing-assistant/review` forwards text to the configured AI service; response is bounded and shown separately by Angular. | Drafts may be private/unpublished. The user explicitly requests a review; suggestions are never applied automatically. Provider retention/data handling depends on deployment. Do not send sensitive content without permission. |
| Author feedback at `/user/creativity/summary/{id}` | `GET /api/Creativity/{id}/feedback-summary` enforces author ownership, loads reactions/comments from SQL Server, aggregates reaction categories and asks the configured sentiment analyzer to classify comment batches. | `AiSentiment:Mode=MlNet` (default) calls the AI service's trained sentiment model; optional `Chat` mode calls chat inference and intentionally has no fabricated confidence score. Results may be unavailable, rate-limited, or inaccurate; the UI presents status and estimates. |
| Creativity recommendations (public poetry only) | `GET /api/creativity-recommendations` (legacy alias `/api/poetry-recommendations`) queries current public poetry and browser reaction IDs, excludes seen entries and returns `similar` or `recent` mode. | A hosted API worker trains an ML.NET text-feature model on at most the 1,000 most recently updated public poems at startup and every minute. It remains in memory per API instance. Positive reactions seed similarity; no private/draft text is trained. Cold starts or no positive seeds fall back to recent items. |

AI integration configuration uses `AiWriting:BaseUrl`/`ApiKey` and `AiSentiment:BaseUrl`/`ApiKey`/`Mode`. Writing and Q&A enforce HTTPS except for loopback HTTP in Development; the sentiment client accepts HTTP or HTTPS, so configure HTTPS for production. Writing and Q&A share the bounded `writing-ai` HTTP client; sentiment has a separate timeout, truncates each comment to 2,000 characters, and caches validated labels by SHA-256 text hash for 24 hours. The default sentiment batch limit is 15 new texts in ML mode and 5 in Chat mode; configuration may set a batch from 1 to 50. Only `Positive`, `Neutral`, and `Negative` labels are accepted; Chat mode does not invent a confidence score. See the [backend README](../README.md#ai-and-angular-integration) and AI application's integration guide for service setup.

### Creativity authoring and visibility

```mermaid
sequenceDiagram
	actor Author
	participant Client as HTTP client
	participant API as CreativityController
	participant App as CreativityService
	participant UC as Domain use case
	participant Repo as CreativityRepository
	participant DB as SQL Server

	Author->>Client: Create/edit/delete own creative work
	Client->>API: POST/PUT/DELETE /api/Creativity (Bearer JWT)
	API->>API: Read UserId claim from validated token
	API->>App: Command plus trusted author ID
	App->>UC: Execute business rule
	UC->>Repo: Persist only when caller owns the work
	Repo->>DB: Save work, type and timestamps
	DB-->>Repo: Persistence result
	Repo-->>UC: Saved work or result
	UC-->>App: Result
	App-->>API: Response DTO
	API-->>Client: HTTP response
	Client-->>Author: Display result
```

`GET /api/Creativity/author/{authorId}` supports optional `?type=Story`; `GET /api/Creativity/{id}` reads a single item. Supported types are `Poetry`, `Story`, `Song`, `VisualArt`, `Photography`, and `Other`. Anonymous users see only public work, while authors can see their private work and drafts. Writes require authentication and ownership; missing or non-owned IDs return 404. Both create and update require a type. Create defaults to public if status is omitted; updates require an explicit status to avoid accidentally publishing private work. An optional `mediaUrl` is stored as a link. Separately, each creation may have one validated upload stored in SQL Server through the media endpoints; the UI supports image/video/document files with a 25 MiB limit. Existing `/api/Poetry` clients must switch to `/api/Creativity`.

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
- **CORS:** the `FrontendOnly` policy allows only the single origin in `Cors:FrontendOrigin`, the methods GET/POST/PUT/DELETE, and the `Authorization` and `Content-Type` headers, without credentials. A middleware also returns 403 for browser requests carrying a different `Origin` (same-origin Swagger and requests without an `Origin` header pass). CORS is a browser control; JWT authorization remains the real access protection.
- **AI adapters:** controllers and application orchestration use Domain ports. Infrastructure HTTP adapters call the AI service with server-side credentials for Q&A, writing review and sentiment. Infrastructure also owns the local recommendation adapter, ML.NET model and hosted trainer; recommendations do not call the external AI service.

## Data architecture

`ApplicationDBContext` uses EF Core and SQL Server. Authentication workflows use users, roles, and user-token records. Creative work is stored in `dbo.Creativities`, with a `Type` column and an index by author, type, and creation time. The author foreign key references `dbo.Users`. Catalog, cart, order, and payment tables do not yet have API workflows.

Each user has the latest access/refresh-token pair persisted in the user-token table. Signing in or refreshing replaces the previous record. The current repository stores token values directly rather than storing only a cryptographic hash of the refresh token; hashing refresh tokens at rest is a recommended hardening step.

There is no baseline EF migration history for the application schema. `App.Infrastructure/Data/Sql/20261121_CreateCreativities.sql` creates the creative-work table or upgrades an existing `dbo.Poems` table with type `Poetry`, assuming `dbo.Users` already exists. Follow-on scripts create interactions, reactions, comment threads, direct messages, and media. These main-API features use SQL Server; the separate AI service owns its PostgreSQL model/training and temporary pgvector state. The scripts have not been integration-tested against live SQL Server; back up and validate them on an isolated copy before applying. The CD database-update command cannot initialize the full schema as written.

## Security architecture

| Area | Current implementation | Important boundary |
| --- | --- | --- |
| Passwords | BCrypt hash is produced during registration mapping and verified during sign-in. | Plain passwords must never be logged or persisted. |
| Sign-in request | `POST /api/Token/generate-token` binds `GenerateTokenRequestDto` from JSON; required properties are validated by the API controller behavior. | Send requests over HTTPS. Existing GET/query-parameter clients must be migrated. |
| Access tokens | `TokenService` issues signed JWTs with configured issuer, audience, expiry, and user claims. The API validates incoming signed tokens with configured validation parameters. | Keep JWT signing material in a secret store/environment, not source control. |
| Refresh tokens | Random refresh tokens are checked against the stored token pair and expiry; refresh rotates the pair. | Current stored refresh token is not hashed at rest; consider hashing and constant-time comparison. |
| Creativity ownership | Authenticated write actions derive `AuthorId` from the validated JWT `UserId` claim; non-public reads are author-only. | Keep authorization checks in domain use cases even if the UI also hides other authors' controls. |
| AI service credentials | The main API sends `X-Api-Key` server-to-server. Writing and Q&A require HTTPS except local loopback in Development; sentiment accepts HTTP or HTTPS. | Configure sentiment with HTTPS in production; keep keys in secret configuration, rotate them, and never expose them in Angular or logs. |
| AI content handling | Public Q&A sends recent public excerpts; writing review sends the submitted draft; sentiment sends public comments from the author's creativity summary. | Public visibility does not imply consent to provider retention; private drafts require explicit user action. Assess provider policies, retention and consent before deployment. Model results are advisory, not verified facts. |
| Error details | The exception middleware only includes full exception details in Development. | Do not enable Development settings in production. |
| Cross-origin access | CORS is restricted to one configured Angular origin, specific methods and headers. | Set `Cors__FrontendOrigin` for each deployed environment. |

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
3. No baseline EF migrations exist for the legacy schema. The Creativity SQL script only upgrades the creative-work table; establish a full schema migration strategy before using CD database updates.
4. Configure Azure, SQL, AKS, SonarQube, and JWT values as protected repository/environment secrets. Never write secrets to source files or workflow logs.

## Testing strategy

`App.Infrastructure.Tests` is an xUnit project using Moq and Bogus. Tests cover repository-facing behavior, token-expiry mapping, controller contract checks for POST-body sign-in, and Creativity type filtering, visibility, ownership, validation, and timestamps. The suite does not currently run integration tests against a live SQL Server or end-to-end HTTP tests.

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
5. Set `Cors__FrontendOrigin` to the deployed UI origin, hash refresh tokens at rest, and add integration/end-to-end tests before production use.
6. Catalog, cart, order, and payment API workflows are not implemented; type-aware Creativity is implemented in the API.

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
