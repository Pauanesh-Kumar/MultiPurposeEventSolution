# Architecture and workflows

This document describes the project dependencies and automation in the repository. Project-reference arrows point from an outer project toward the inner project it uses, following the Clean Architecture dependency rule: source dependencies point inward.

## Solution/project diagram

```mermaid
flowchart LR
	Client[HTTP client / Swagger UI]
	API[App.API<br/>ASP.NET Core host + controllers]
	APP[App.Application<br/>services + DTOs + mapping]
	DOMAIN[App.Domain<br/>models + use cases + contracts]
	INFRA[App.Infrastructure<br/>EF Core + repositories + security services]
	SQL[(SQL Server)]
	TESTS[App.Infrastructure.Tests<br/>xUnit + Moq]

	Client -->|HTTP / JSON| API
	API --> APP
	API --> INFRA
	APP --> DOMAIN
	APP --> INFRA
	INFRA --> DOMAIN
	INFRA -->|EF Core| SQL
	TESTS -. references .-> API
	TESTS -. references .-> APP
	TESTS -. references .-> DOMAIN
	TESTS -. references .-> INFRA
```

`App.API` is the composition root: it references both `App.Application` and `App.Infrastructure`, then registers each layer's services. `App.Application` and `App.Infrastructure` both depend inward on `App.Domain`; the application layer does not reference infrastructure.

## Runtime request workflows

### User registration

```mermaid
sequenceDiagram
	actor Client
	participant API as App.API / UserController
	participant App as App.Application / UserService
	participant Map as User mapping + PasswordHashResolver
	participant UC as App.Domain / RegisterUserUseCase
	participant Repo as App.Infrastructure / UserRepository
	participant DB as SQL Server
	participant Password as BCrypt PasswordService

	Client->>API: POST /api/User/register-user
	API->>App: RegisterUserAsync(RegisterUserDto)
	App->>Map: Map DTO to UserDomain
	Map->>Password: HashPassword(plain password)
	Password-->>Map: BCrypt hash
	Map-->>App: UserDomain with hashed password
	App->>UC: RegisterUserAsync(user)
	UC->>Repo: Find user by email
	Repo->>DB: Query users and roles
	DB-->>Repo: Existing user or no match
	Repo-->>UC: Lookup result
	UC->>Repo: Add user with validated role
	Repo->>DB: Insert user and save changes
	DB-->>Repo: Saved row count
	Repo-->>UC: Result
	UC-->>App: Registration result
	App-->>API: Result
	API-->>Client: JSON response
```

### Access and refresh tokens

```mermaid
sequenceDiagram
	actor Client
	participant API as App.API / TokenController
	participant App as App.Application / AuthService
	participant UC as App.Domain / token use case
	participant Users as App.Infrastructure / UserRepository
	participant Security as App.Infrastructure / BCrypt + TokenService
	participant Tokens as App.Infrastructure / UserTokenRepository
	participant DB as SQL Server

	Client->>API: GET /api/Token/generate-token (email, password)
	API->>App: GenerateTokenAsync(email, password)
	App->>UC: ExecuteAsync(email, password)
	UC->>Users: Find user by email
	Users->>DB: Read user and role data
	DB-->>Users: User record
	Users-->>UC: UserDomain
	UC->>Security: VerifyPassword
	UC->>Security: Generate access and refresh tokens
	UC->>Tokens: Persist latest token pair and expiry
	Tokens->>DB: Replace previous token row and save
	DB-->>Tokens: Saved result
	UC-->>App: Token pair
	App-->>API: TokenResponseDto
	API-->>Client: JSON token response

	Client->>API: POST /api/Token/token-refresh
	API->>App: GenerateRefreshTokenAsync(access, refresh)
	App->>UC: Validate access token and stored refresh-token pair
	UC->>Security: ValidateAccessToken
	UC->>Tokens: Load persisted token by user ID
	Tokens->>DB: Read stored token
	DB-->>Tokens: Token record
	UC->>Security: Generate replacement pair
	UC->>Tokens: Persist replacement pair
	UC-->>App: New token pair
	App-->>API: TokenResponseDto
	API-->>Client: JSON token response
```

## Other repository areas

- `App.Infrastructure/Data/Entities` contains the EF Core model. In addition to users, roles, and user tokens, it includes catalog, cart, order, and payment entities; this repository does not currently expose a corresponding set of commerce API workflows.
- `PoetryController` and `IPoetryService` describe a poetry API surface, but an implementation and dependency-injection registration are absent. The routes should not be treated as operational until this is completed.
- The root `package.json` lists Angular CLI/Core packages, but there is no Angular project configuration or frontend source tree in the solution.
- `Program.cs` at the repository root is not one of the projects in the solution. `App.API/App.API.csproj` is the runnable web host.

## CI and deployment workflow

```mermaid
flowchart LR
	Push[Push or pull request to main] --> CI[GitHub Actions CI workflow]
	CI --> Restore[dotnet restore]
	Restore --> Build[Release build]
	Build --> Tests[dotnet test + coverage]
	Tests --> Sonar[SonarQube analysis]

	DeployTrigger[CD workflow_run trigger] --> Provision[Deploy Azure SQL via Bicep]
	Provision --> AKS[Set AKS context]
	AKS --> Apply[Apply API Deployment and Service]
	Apply --> Rollout[Wait for Kubernetes rollout]
	Rollout --> Migrate[Run EF Core migrations]
	Image[(Container image in ACR)] --> Apply
```

Deployment resources currently checked in:

- `Dockerfile`: multi-stage image build for `App.API`.
- `infra/azure-sql.bicep`: Azure SQL server/database resource template.
- `k8s/deployment.yaml`: two API pod replicas and a replaceable container-image marker.
- `k8s/service.yaml`: `LoadBalancer` service exposing port 80.
- `.github/workflows/ci.yml`: build, test/coverage, and SonarQube steps.
- `.github/workflows/cd.yml`: Azure SQL and AKS deployment steps.

### Integration caveats

1. The CD workflow's `workflow_run.workflows` value is `CI - build, test and push image to ACR`, while the checked-in CI workflow is named `CI - Build, Test, and SonarQube Analysis`. As written, the trigger does not identify the CI workflow in this repository.
2. The Dockerfile uses .NET 9 runtime/SDK images, while the `.csproj` files target `net10.0`. Align the image versions with the target framework before building/publishing the container.
3. The Kubernetes deployment replaces an image marker with an ACR image reference, but this repository's CI workflow does not build or push that image. Add/pin an image-publishing workflow and ensure its artifact/tag matches the CD input.
4. Configure Azure credentials, SQL settings, AKS details, SonarQube values, and JWT signing material as protected environment/repository secrets. Do not put credentials in checked-in config files or workflow logs.
