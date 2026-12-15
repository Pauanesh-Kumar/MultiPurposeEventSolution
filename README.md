# Multi-Purpose Event Solution

A .NET 10 ASP.NET Core API for the Angular creative-work platform, with SQL Server persistence, JWT authentication, optional AI features, and a local ML.NET recommendation model.

**Freelancer portfolio:** [Project overview PNG](docs/freelancer-portfolio.png) · [Animated portfolio GIF](docs/freelancer-portfolio.gif) · [Interactive case study](docs/freelancer-portfolio.html).

**Status:** Authentication, type-aware Creativity workflows, attachments and interactions are implemented in the API. The UI also integrates optional AI questions, writing suggestions and author sentiment summaries through the API, with local ML.NET poetry recommendations. Commerce workflows and production-ready Azure deployment remain incomplete. The Angular frontend is maintained separately at [Pauanesh-Kumar/Pauanesh-Kumar-MultiPurposeEvent-UI](https://github.com/Pauanesh-Kumar/Pauanesh-Kumar-MultiPurposeEvent-UI); `App.Presentation` is excluded from backend repository clones.

## Table of contents

- [Overview](#overview)
- [Features](#features)
- [Architecture at a glance](#architecture-at-a-glance)
- [Technology stack](#technology-stack)
- [Project structure](#project-structure)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [API reference](#api-reference)
- [Authentication flow](#authentication-flow)
- [Testing](#testing)
- [CI/CD and deployment](#cicd-and-deployment)
- [Known limitations and roadmap](#known-limitations-and-roadmap)
- [Author](#author)

## Overview

A client can register an account, sign in with an email and password to receive an access and refresh token pair, and exchange a valid pair for a replacement. Registration validates the email and the requested roles, rejects a duplicate email, and hashes the password with BCrypt before it is stored. Sign-in verifies that hash, issues a signed JWT access token and a random refresh token, and saves the pair on the server so every refresh attempt can be checked against stored state.

The solution separates HTTP handling, application orchestration, business rules, and technical details into four .NET projects. Authors can create and manage creative work of different types—such as poetry, stories, songs, visual art, and photography—with ownership and visibility enforced by domain use cases.

### AI and Angular integration

The Angular UI calls this API; this API stores user and creativity data in SQL Server and calls the separate [AI service](https://github.com/Pauanesh-Kumar/MultiPurposeEvent.Ai/tree/CoreMvcRepository) server-to-server for public questions, optional writing review and author comment sentiment. The service key stays on the backend. Public poetry recommendations use a separate local ML.NET model in this API. Event RAG and event agents belong to the AI service; Angular `/messages` is user-to-user messaging.

For the complete three-project view, read [architecture](https://github.com/Pauanesh-Kumar/MultiPurposeEvent.Ai/blob/CoreMvcRepository/docs/ARCHITECTURE.md), [developer guide](https://github.com/Pauanesh-Kumar/MultiPurposeEvent.Ai/blob/CoreMvcRepository/docs/DEVELOPER-GUIDE.md), [integration setup](https://github.com/Pauanesh-Kumar/MultiPurposeEvent.Ai/blob/CoreMvcRepository/docs/MULTIPURPOSE-INTEGRATION.md), and [testing and results](https://github.com/Pauanesh-Kumar/MultiPurposeEvent.Ai/blob/CoreMvcRepository/docs/TESTING-AND-RESULTS.md). These guides describe data flow, configuration, commands and verification limits across the separate repositories.

## Features

**Implemented**

- User registration, JWT access/refresh-token rotation, BCrypt password hashing, and centralized API responses/errors
- Type-aware creativity authoring, public/private/draft visibility, owner-only updates, media uploads, reactions and comments
- Optional AI public Q&A over recent public creations and authenticated AI writing review through the separate AI service
- Author-only feedback summaries with reaction aggregates and optional AI-service sentiment (trained ML.NET model or chat inference)
- In-process ML.NET poetry recommendations trained from public poems and personalized using browser reactions
- Swagger / OpenAPI documentation, Serilog request logging, and xUnit coverage for API/domain behaviors

**Present but not yet exposed or complete**

- EF Core entities for catalog, cart, order, and payment (no API workflows yet)
- Azure delivery assets: .NET 10 Docker image, SQL Bicep template, Kubernetes manifests, CI workflow, and a gated CD workflow (deployment prerequisites remain; see roadmap)

## Architecture at a glance

```mermaid
flowchart LR
    UI["Angular 20 UI<br/>feed, questions, editor, messages"] -->|"HTTP / JSON / JWT"| API
    subgraph MAIN["Main API - .NET 10"]
        API["App.API<br/>controllers and composition"] --> APP["App.Application<br/>orchestration"]
        APP --> DOMAIN["App.Domain<br/>use cases and ports"]
        API --> INFRA["App.Infrastructure<br/>HTTP and EF adapters"]
        INFRA -. "implements" .-> DOMAIN
        INFRA --> REC["ML.NET model and trainer<br/>public poetry recommendations"]
    end
    INFRA --> SQL[("SQL Server<br/>creativity, media, messages")]
    REC -->|"public poetry and reactions"| SQL
    INFRA -->|"service key: Q&A, review, sentiment"| AI["Separate AI API<br/>.NET 11"]
    AI --> PG[("PostgreSQL / pgvector<br/>AI data and temporary search")]
    AI --> PROVIDER["Chat and embeddings<br/>local Ollama or configured provider"]
```

Solid arrows show requests or data access; the dotted arrow shows an implemented Domain contract. The main API's ML.NET poetry recommendations are separate from AI-service sentiment and event models.

- **Angular UI** calls the main API; AI service credentials remain server-side and are never placed in browser configuration.
- **App.API** hosts HTTP controllers, middleware, authentication, and dependency composition. Application orchestrates use cases; Domain owns business rules and ports; Infrastructure implements persistence, AI HTTP and recommendation adapters, including the hosted ML.NET trainer.
- **AI service** handles optional public Q&A, writing review, and comment sentiment. Creativity recommendations currently cover public poetry only and use a separate in-process ML.NET model; event RAG/agents are outside this application.

Project dependencies point inward: Application depends on Domain, and Infrastructure implements Domain contracts. The API is the composition root and references both Application and Infrastructure to wire implementations into the dependency-injection container. Domain has no project dependencies.

For end-to-end workflows, security/data boundaries, AI data handling, and deployment notes, see [docs/architecture.md](docs/architecture.md). The UI-specific view is in the [Angular architecture guide](https://github.com/Pauanesh-Kumar/Pauanesh-Kumar-MultiPurposeEvent-UI/blob/master/docs/architecture.md).

## Technology stack

| Area | Technology |
| --- | --- |
| Runtime and API | .NET 10, ASP.NET Core controllers, Swagger / OpenAPI |
| Data access | Entity Framework Core (EF Core) with the SQL Server provider |
| Authentication | JWT bearer authentication, BCrypt password hashing, cryptographically random refresh tokens |
| AI and recommendations | Separate AI service for Q&A, writing review and optional sentiment; API-local ML.NET poetry recommendations |
| Mapping and logging | AutoMapper, Serilog (console and file sinks, request logging) |
| Testing | xUnit, Moq, Bogus, coverlet coverage collection |
| Delivery | Docker, GitHub Actions, SonarQube, Azure Bicep, Kubernetes |

## Project structure

```text
MultiPurposeEventSolution/
├── App.API/                      HTTP host, controllers, middleware, settings
├── App.Application/              DTOs, service interfaces, services, mappings
├── App.Domain/                   Domain models, contracts, roles, use cases
├── App.Infrastructure/           EF Core, SQL mappings, repositories, security services
├── App.Infrastructure.Tests/     xUnit tests for API, repository, and domain use cases
├── docs/architecture.md          Final architecture, workflows, security and deployment notes
├── docs/freelancer-portfolio.png Static portfolio cover
├── docs/freelancer-portfolio.gif Animated portfolio walkthrough
├── docs/freelancer-portfolio.html Interactive, self-contained portfolio page
├── infra/azure-sql.bicep         Azure SQL server and database template
├── k8s/                          Kubernetes Deployment and Service manifests
├── .github/workflows/            GitHub Actions CI and CD workflows
├── Dockerfile                    Container build for the API
└── MultiPurposeEventSolution.slnx  Solution and project list
```

## Getting started

### Prerequisites

- .NET 10 SDK
- A reachable SQL Server instance (local, container, or Azure SQL)
- PowerShell (the commands below use PowerShell)

### 1. Clone the repository

```powershell
git clone https://github.com/Pauanesh-Kumar/MultiPurposeEventSolution.git
cd MultiPurposeEventSolution
```

### 2. Set configuration values

Use .NET user-secrets for local development. Replace the placeholders with your own values; the token lifetimes shown are examples. Database credentials and a signing key were previously committed to this repository and remain in its Git history: rotate the database passwords and signing key in every affected environment, and invalidate tokens signed with the old key. Removing them from current files does not revoke them. Audit existing administrator accounts because earlier public registration permitted users to request that role. The tracked database connection strings are intentionally empty. For production supply `ConnectionStrings__DatabaseConnection` and the JWT settings through a secret manager or environment variables; .NET user-secrets apply only in Development.

```powershell
cd .\App.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DatabaseConnection" "<your SQL Server connection string>"
dotnet user-secrets set "Jwt:Secret" "<a long, random signing key>"
dotnet user-secrets set "Jwt:Issuer" "<issuer>"
dotnet user-secrets set "Jwt:Audience" "<audience>"
dotnet user-secrets set "Jwt:TokenExpiryInMinutes" "30"
dotnet user-secrets set "Jwt:RefreshTokenExpiryInDays" "7"
cd ..
```

### 3. Prepare the database

Provision the existing application schema (including `dbo.Users`, roles, and token tables) before using database-backed API features. The repository has no baseline EF Core migrations for that legacy schema. To add type-aware Creativity storage to an existing application database, run the idempotent SQL Server upgrade script from the repository root:


```powershell
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261121_CreateCreativities.sql
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261207_CreateCreativityInteractions.sql
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261208_AddCreativityReactions.sql
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261209_AddCreativityCommentThreads.sql
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261212_CreateDirectMessages.sql
sqlcmd -S <server> -d <database> -E -b -i .\App.Infrastructure\Data\Sql\20261214_CreateCreativityMedia.sql
```

The fifth script creates the direct-messages table. The second script adds separate likes and comments tables; deleting a creation also deletes its interactions. The third script adds reactions and retains existing likes as Like. The fourth adds one-level comment replies and preserves existing comments as top-level entries. Apply all scripts in order to each target database before deploying this version. Back up the database and validate upgrades on a copy first. Public comments are immediately visible and unmoderated. Anonymous likes use a browser-stored identifier, which is not an identity guarantee; clearing browser storage permits another like. Anonymous write endpoints have per-process IP rate limits, so production deployments should also configure shared rate limiting and moderation.

Use your approved SQL authentication method instead of `-E` when required. The script creates `dbo.Creativities` with a `Type` column and author/type/date index. If the earlier Poetry table exists, it renames it and assigns existing entries the `Poetry` type. If both tables exist, it stops for manual resolution. It does not bootstrap the rest of the application schema. The upgrade has not been integration-tested against a live SQL Server; back up the database and validate the script on an isolated copy before applying it.

### Creativity file attachments

A creation can have one uploaded file, separate from its optional external media URL. The author can add, replace or remove it when creating or editing. Supported extensions are JPG/JPEG, PNG, WebP, MP4, WebM, PDF and DOCX, up to 25 MiB. The server verifies the file signature and stores the bytes in SQL Server; this is not malware scanning. Use trusted uploads and add malware scanning and appropriate storage quotas before production. Existing files are deleted with their creation.

`PUT /api/Creativity/{id}/media` accepts multipart field `file`; `DELETE` removes it. Both require the author's bearer token. `GET /api/Creativity/{id}/media` returns metadata; `GET /api/Creativity/{id}/media/content` returns the file and supports byte ranges. Public files are accessible to anyone; private and draft files are accessible only to the author. PDF and DOCX are served as downloads. The UI loads private files as authenticated blobs, so they are downloaded before playback; public videos can be streamed using range requests. The server loads each file into memory, so the 25 MiB limit is important.

Creation/update and upload are separate requests. If upload fails, the work is already saved; retry in the form or edit it later. Back up the SQL database, including media, before schema upgrades.

### Creativity recommendations

The main API periodically trains an ML.NET text-featurization model from up to 1,000 most recently updated public poems in SQL Server. It refreshes at startup and checks for additions, edits, visibility changes and deletions every minute. The model is in memory and retrains after a restart. No private or draft content is used. At request time, the API queries the current public poems again before returning results. `/api/creativity-recommendations?visitorId=<browser-guid>` ranks unseen poems by content similarity to the positive reactions from that browser; the identifier is not an authenticated user profile, and clearing browser storage resets it. Without usable positive reactions or a trained model, it returns recent public poems and explicitly labels the response `recent`. With no unseen public poems it returns an empty list. Negative and emotional reactions are not treated as positive. The legacy `/api/poetry-recommendations` route remains an alias. This content-similarity model is not collaborative filtering or a quality guarantee.

### 4. Build and run

```powershell
dotnet restore .\MultiPurposeEventSolution.slnx
dotnet build .\MultiPurposeEventSolution.slnx --configuration Release
dotnet run --project .\App.API\App.API.csproj --launch-profile https
```

Open `/swagger` on the address the host prints to explore the API. `App.API/App.API.csproj` is the web host; the root `Program.cs` is not part of the solution. Angular's development configuration expects the API at `https://localhost:7074`; use the `https` API launch profile and trust the local ASP.NET Core development certificate if necessary (`dotnet dev-certs https --trust`). If a different API profile is used, update the Angular development API address to match.

## Configuration

| Key | Meaning |
| --- | --- |
| `ConnectionStrings__DatabaseConnection` | SQL Server connection string used by EF Core |
| `Jwt__Secret` | Private key that signs and validates JWTs; keep it secret and strong |
| `Jwt__Issuer` | Issuer written to and expected in access tokens |
| `Jwt__Audience` | Audience written to and expected in access tokens |
| `Jwt__TokenExpiryInMinutes` | Lifetime of an access token, in minutes |
| `Jwt__RefreshTokenExpiryInDays` | Lifetime of a refresh token, in days |
| `AiSentiment__BaseUrl` / `AiSentiment__ApiKey` | Optional. URL and optional `X-Api-Key` for the AI service; used server-side by author-only `GET api/Creativity/{id}/feedback-summary`. Empty disables comment analysis. `AiSentiment:Mode` selects `MlNet` (default) or `Chat`; timeout and batch size are configurable. ML sentiment requires a trained model in the AI application's PostgreSQL database. |
| `AiWriting__BaseUrl` / `AiWriting__ApiKey` | AI service URL and required service key for writing review and public Q&A. HTTPS is required except for loopback HTTP in Development. Configure the AI service's supported provider/chat deployment. `AiWriting:TimeoutSeconds` defaults to 45. Never put the key in Angular. |
| `Cors__FrontendOrigin` | The single Angular UI origin allowed to call the API from a browser (for example `https://ui.example.com`, no trailing slash). Empty or `*` blocks all cross-origin calls. Development uses `http://localhost:4200`. |

In hosted environments, set these as environment variables or protected secrets. Never commit credentials or signing keys. The AI API's opt-in JWT mode needs the same rotated secret, issuer and active-environment audience; see its README. A shared HS256 secret lets each holder sign tokens, so use asymmetric signing for stronger service separation. Review the tracked environment-specific configuration and rotate any exposed database credentials as well.

### Creativity sentiment integration

For local chat sentiment, the AI service preserves readable Unicode in the comment prompt, including Hindi, while keeping the comment JSON-escaped. If the summary reports the AI service unavailable, check the AI API, Ollama model availability and available memory. Main API sentiment results are cached in memory for 24 hours; restart the main API after correcting a provider or model issue to clear earlier cached results. Labels remain estimates, including for mixed or ambiguous comments.

The signed-in author opens `/user/creativity/summary/{id}` in the separate Angular frontend. The main API checks ownership, loads SQL Server reactions and comments, then calls the AI API server-to-server using `AiSentiment:ApiKey`. By default `AiSentiment:Mode=MlNet` calls `/api/ml/sentiment`, which requires a model trained on labelled feedback in the AI application's PostgreSQL database. The opt-in `AiSentiment:Mode=Chat` calls `/api/sentiment/chat` instead: it sends comment text to the configured chat provider, returns an estimated label without a fabricated confidence score, and may be slow or inaccurate, especially for mixed-language text. For local Ollama set `AiSentiment:TimeoutSeconds` appropriately. A remote chat provider receives the comments; obtain consent and follow its data-handling policy. A missing model, rate limit or unavailable AI service is reported instead of suppressing reaction data. Results are not a substitute for human review. See `docs/MULTIPURPOSE-INTEGRATION.md` in the AI checkout for setup and limitations.

The create and edit forms can optionally request suggestions via authenticated `POST /api/writing-assistant/review`. Clicking the button sends the draft, including private or unpublished text, to the AI service and its configured model provider; suggestions are displayed separately and are never applied automatically. Do not send sensitive material without appropriate permission. The service does not store drafts itself, but provider data handling and retention depend on the configured deployment. This path has mocked contract tests, not a live end-to-end verification.

### Public questions and private messages

`/questions` asks the main API, which sends excerpts (up to 3,000 characters each) from the 50 newest public creations to the AI service. The AI service embeds the question and candidates per request and uses a temporary PostgreSQL pgvector table to select up to five semantically similar works. This requires a working chat model and a 1,536-dimensional embedding model; embedding up to 51 inputs per request adds latency and provider costs. The main API rechecks all supplied items before returning the generated answer and links. If a source changed or became private or was deleted during the call, it returns 409 and the user can retry. No persistent creativity vector index is maintained, so removal from this flow requires no index cleanup. Older works are not searched, and answers and citations can be incorrect. Content public at retrieval can still be sent to the model provider before a subsequent visibility change. General AI knowledge is not verified against external sources. Public poetry similarity recommendations are implemented separately by the main API's local ML.NET model (see [Creativity recommendations](#creativity-recommendations)).

`/messages` supports name search, conversations and 10-second polling for signed-in users. The main API stores messages in SQL Server and only returns each participant's copy. Deleting a conversation hides existing messages for that user; the other participant retains their copy until they delete it too, after which messages deleted by both are physically removed. New messages can start a new visible conversation. Database backups may retain deleted content; messages are not end-to-end encrypted and are not sent to AI. Access controls, retention, backups, user blocking, abuse handling and distributed rate limiting must be assessed before production use.

The AI service also supports opt-in local Ollama inference; see its `docs/MULTIPURPOSE-INTEGRATION.md`. Set `AiWriting:TimeoutSeconds` on the main API when local inference needs more than the default 45 seconds. Changing embedding models requires a separate event knowledge index or re-embedding existing event knowledge; embeddings from different models must not be mixed.

Apply the direct-messages SQL upgrade to each target database after taking and verifying a backup. A real three-service/provider end-to-end run is still required. Automated tests use SQLite and mocked AI responses.

## API reference

| Method and route | Purpose | Input |
| --- | --- | --- |
| `POST /api/User/register-user` | Registers a user | Body: `RegisterUserDto` (name, email, password, phone number, role list containing only `User`) |
| `POST /api/Token/generate-token` | Verifies credentials and returns an access and refresh token pair | JSON body: `GenerateTokenRequestDto` (`email`, `password`) |
| `POST /api/Token/token-refresh` | Validates a token pair and returns a replacement | Body: `RefreshTokenRequestDto` (access token, refresh token) |
| `POST /api/public-questions` | Answer a public question with optional recent public creation sources | JSON `question`, maximum 1,000 characters |
| `POST /api/writing-assistant/review` | Request optional writing suggestions | Bearer token and JSON `text`, maximum 20,000 characters |
| `GET /api/direct-messages/users?query=...` | Search users by name | Bearer token; 2–100 characters |
| `GET /api/direct-messages/conversations` | List conversations visible to the caller | Bearer token |
| `GET`, `POST`, `DELETE /api/direct-messages/conversations/{peerId}` | Read, send, or delete caller's copy | Bearer token; POST JSON `content`, up to 2,000 characters; GET optionally `before` message ID |
| `GET /api/Creativity/author/{authorId}?type=Story` | Lists an author's work, optionally filtered by type | Optional bearer token |
| `GET /api/Creativity/{id}` | Reads public work or the authenticated author's own work | Optional bearer token |
| `POST /api/Creativity` | Creates creative work for the authenticated user | Bearer token and JSON including type |
| `PUT /api/Creativity/{id}` | Updates work owned by the authenticated user | Bearer token and JSON including type |
| `DELETE /api/Creativity/{id}` | Deletes work owned by the authenticated user | Bearer token |

AI-facing endpoints include public `POST /api/public-questions`, authenticated `POST /api/writing-assistant/review`, and author-only `GET /api/Creativity/{id}/feedback-summary`; local creativity suggestions use `GET /api/creativity-recommendations` (public poetry only; `/api/poetry-recommendations` remains an alias).

| Additional GET route | Purpose | Input |
| --- | --- | --- |
| `GET /api/Creativity/{id}/feedback-summary` | Author-only reaction summary and optional AI comment sentiment | Bearer token; creation owner only |
| `GET /api/creativity-recommendations` | Recent or browser-preference-ranked public poetry | `visitorId` GUID; optional `count` from 1–20 |

See [AI and Angular integration](#ai-and-angular-integration) and the [AI architecture](docs/architecture.md#ai-architecture-and-workflows) for payload flow, modes and privacy boundaries.

Sign-in now requires a POST with a JSON body; existing GET/query-string clients must be updated. Send credentials only over HTTPS. For example:

```json
{
  "email": "user@example.com",
  "password": "<your password>"
}
```

The request and response schemas are available in Swagger. Every create and update request must include a `type`: `Poetry`, `Story`, `Song`, `VisualArt`, `Photography`, or `Other`. Updates must also explicitly include `status` (`Public`, `Private`, or `Draft`) so an omitted value cannot publish private work. The database stores type separately from status. Other users see only public items; updates and deletes are author-only, and inaccessible IDs return 404. `mediaUrl` stores an optional external link; each creation may also have one file through the separate authenticated media endpoints. Existing clients must replace `/api/Poetry` with `/api/Creativity` and send `type` and, for updates, `status`.

For example, send this JSON to `POST /api/Creativity` with an authenticated bearer token. A `PUT /api/Creativity/{id}` uses the same fields and requires the explicit status shown here:

```json
{
  "type": "Story",
  "title": "A new beginning",
  "content": "A short creative work.",
  "category": "Fiction",
  "mediaUrl": "https://example.com/artwork.jpg",
  "status": "Draft"
}
```

The API assigns the author and timestamps; do not send them as client-controlled values. `category`, `tags`, `dedication`, `mood`, and `mediaUrl` are optional. A create request without status defaults to `Public`; send `Draft` or `Private` explicitly when appropriate. Author lists are ordered by creation time, newest first. JSON responses use the common `Success`, `Data`, and `Message` envelope; successful deletion returns HTTP 204 with no body. File attachments use the separate authenticated media endpoints documented in [Creativity file attachments](#creativity-file-attachments). See [the architecture reference](docs/architecture.md#creativity-authoring-and-visibility) for the full flow.

## Authentication flow

1. **Register.** The password is hashed with BCrypt during mapping, the email and roles are validated, and a duplicate email is rejected.
2. **Sign in.** The stored BCrypt hash is verified, then a signed JWT and a random refresh token are created and saved, replacing any previous pair for that user.
3. **Refresh.** The access token's signature, issuer, and audience are validated (an expired access token is allowed at this step), the stored pair must match, and the refresh-token expiry must not have passed. A new pair replaces the old one.

Protected requests are authenticated by the JWT bearer middleware. Registration and token workflow diagrams are in [docs/architecture.md](docs/architecture.md#runtime-workflows); AI flows are documented in [AI architecture and workflows](docs/architecture.md#ai-architecture-and-workflows).

## Testing

```powershell
dotnet test .\App.Infrastructure.Tests\App.Infrastructure.Tests.csproj --configuration Release
```

The tests use xUnit, Moq, and Bogus. Creativity use-case tests verify type filtering, visibility rules, owner restrictions, server-controlled timestamps, and invalid types. The suite does not run integration tests against a live SQL Server or end-to-end HTTP tests against the API.

## CI/CD and deployment

| File | Purpose |
| --- | --- |
| `.github/workflows/ci.yml` | Restore, Release build, tests with coverage, and SonarQube analysis on a self-hosted Windows runner |
| `.github/workflows/cd.yml` | Gated workflow intended to provision Azure SQL and deploy Kubernetes resources to AKS; it is not production-ready yet |
| `Dockerfile` | Multi-stage image build for `App.API` |
| `infra/azure-sql.bicep` | Azure SQL server and database template |
| `k8s/deployment.yaml` | Two API replicas with a replaceable container-image marker |
| `k8s/service.yaml` | `LoadBalancer` service exposing port 80 |

These files describe the intended Azure deployment, which is not yet turnkey. The CD workflow matches the CI workflow name and runs only after a successful push to `main` when the repository variable `ENABLE_AZURE_DEPLOYMENT` is explicitly set to `true`. Leave it disabled until the remaining deployment issues are resolved. Configure Azure, AKS, SQL, SonarQube, and JWT values as protected repository or environment secrets, never in checked-in files or workflow logs.

## Known limitations and roadmap

| Priority | Limitation | Planned fix |
| --- | --- | --- |
| Medium | CI does not build or push the container image referenced by CD | Add an ACR image-publishing job and align its tag with the CD workflow |
| Medium | Kubernetes pods do not receive the SQL connection string or JWT settings | Supply runtime values through Kubernetes Secrets or an approved secret store |
| Medium | No baseline EF Core migrations exist for the legacy application schema; the Creativity SQL script only upgrades the creative-work table | Establish a baseline migration strategy and configure tested schema deployment before enabling CD |
| Medium | `ENABLE_AZURE_DEPLOYMENT` must remain disabled until all deployment prerequisites are fixed | Enable the repository variable only after reviewing the deployment workflow end-to-end |
| Low | No integration or end-to-end tests | Add tests against a real SQL Server and the HTTP API |

## Author

Pauanesh Kumar, Senior .NET Architect and Technical Lead. GitHub: [Pauanesh-Kumar](https://github.com/Pauanesh-Kumar).
