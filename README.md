# Multi-Purpose Event Solution

A layered ASP.NET Core Web API for user registration and JWT (JSON Web Token) authentication with refresh tokens, built on .NET 10 and SQL Server.

**Freelancer portfolio:** [Project overview PNG](docs/freelancer-portfolio.png) · [Animated portfolio GIF](docs/freelancer-portfolio.gif) · [Interactive case study](docs/freelancer-portfolio.html).

**Status:** The authentication API is implemented and runnable. Additional domain entities and the Azure deployment automation are present but still in progress (see [Known limitations and roadmap](#known-limitations-and-roadmap)).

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

The solution separates HTTP handling, application orchestration, business rules, and technical details into four projects, so each concern can be changed and tested on its own.

> **Current scope:** The runnable product is the .NET API. The root `package.json` lists Angular packages, but no Angular workspace or frontend source is checked in.

## Features

**Implemented**

- User registration with email and role validation, duplicate-email rejection, and BCrypt password hashing
- JWT access token issuing after credential verification
- Refresh-token flow that validates the stored token pair and replaces it with a new one
- Common JSON response wrapping and centralized exception handling
- Swagger / OpenAPI documentation and Serilog request logging
- xUnit test project for infrastructure-related behavior

**Present but not yet exposed or complete**

- EF Core entities for catalog, cart, order, and payment (no API workflows yet)
- `PoetryController` and `IPoetryService` (no implementation or DI registration)
- Azure delivery assets: .NET 10 Docker image, SQL Bicep template, Kubernetes manifests, CI workflow, and a gated CD workflow (deployment prerequisites remain; see roadmap)

## Architecture at a glance

```mermaid
flowchart LR
    Client[HTTP client / Swagger UI] --> API[App.API]
    API --> APP[App.Application]
    APP --> DOMAIN[App.Domain]
    INFRA[App.Infrastructure] --> DOMAIN
    INFRA --> SQL[(SQL Server)]
    API --> INFRA
```

- **App.API** hosts the web application, controllers, and middleware.
- **App.Application** orchestrates use cases with services, DTOs (Data Transfer Objects), and mappings.
- **App.Domain** holds models, contracts, roles, and use cases.
- **App.Infrastructure** implements data access (EF Core) and security (BCrypt, JWT).

Project dependencies point inward: Application depends on Domain, and Infrastructure implements Domain contracts. The API is the composition root and references both Application and Infrastructure to wire implementations into the dependency-injection container. Domain has no project dependencies.

For the full system context, project diagram, request sequences, security/data design, and deployment notes, see [docs/architecture.md](docs/architecture.md).

## Technology stack

| Area | Technology |
| --- | --- |
| Runtime and API | .NET 10, ASP.NET Core controllers, Swagger / OpenAPI |
| Data access | Entity Framework Core (EF Core) with the SQL Server provider |
| Authentication | JWT bearer authentication, BCrypt password hashing, cryptographically random refresh tokens |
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
├── App.Infrastructure.Tests/     xUnit tests for infrastructure-related behavior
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

Use .NET user-secrets for local development. Replace the placeholders with your own values; the token lifetimes shown are examples.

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

The repository currently contains the EF Core model but no checked-in EF Core migrations. Create/provision a SQL Server database whose schema matches `ApplicationDBContext` before using database-backed endpoints. The `dotnet ef database update` command cannot initialize this repository's schema until migrations are added.

### 4. Build and run

```powershell
dotnet restore .\MultiPurposeEventSolution.slnx
dotnet build .\MultiPurposeEventSolution.slnx --configuration Release
dotnet run --project .\App.API\App.API.csproj
```

Open `/swagger` on the address the host prints to explore the API. `App.API/App.API.csproj` is the runnable web host; the root `Program.cs` is not part of the solution.

## Configuration

| Key | Meaning |
| --- | --- |
| `ConnectionStrings__DatabaseConnection` | SQL Server connection string used by EF Core |
| `Jwt__Secret` | Private key that signs and validates JWTs; keep it secret and strong |
| `Jwt__Issuer` | Issuer written to and expected in access tokens |
| `Jwt__Audience` | Audience written to and expected in access tokens |
| `Jwt__TokenExpiryInMinutes` | Lifetime of an access token, in minutes |
| `Jwt__RefreshTokenExpiryInDays` | Lifetime of a refresh token, in days |

In hosted environments, set these as environment variables or protected secrets. Never commit credentials or signing keys.

## API reference

| Method and route | Purpose | Input |
| --- | --- | --- |
| `POST /api/User/register-user` | Registers a user | Body: `RegisterUserDto` (name, email, password, phone number, role list) |
| `POST /api/Token/generate-token` | Verifies credentials and returns an access and refresh token pair | JSON body: `GenerateTokenRequestDto` (`email`, `password`) |
| `POST /api/Token/token-refresh` | Validates a token pair and returns a replacement | Body: `RefreshTokenRequestDto` (access token, refresh token) |

Sign-in now requires a POST with a JSON body; existing GET/query-string clients must be updated. Send credentials only over HTTPS. For example:

```json
{
  "email": "user@example.com",
  "password": "<your password>"
}
```

The exact request and response schemas are available in Swagger. The `PoetryController` routes are present in code but are not a working feature (see the roadmap).

## Authentication flow

1. **Register.** The password is hashed with BCrypt during mapping, the email and roles are validated, and a duplicate email is rejected.
2. **Sign in.** The stored BCrypt hash is verified, then a signed JWT and a random refresh token are created and saved, replacing any previous pair for that user.
3. **Refresh.** The access token's signature, issuer, and audience are validated (an expired access token is allowed at this step), the stored pair must match, and the refresh-token expiry must not have passed. A new pair replaces the old one.

Protected requests are authenticated by the JWT bearer middleware. Registration and token workflow diagrams are in [docs/architecture.md](docs/architecture.md#runtime-request-workflows).

## Testing

```powershell
dotnet test .\App.Infrastructure.Tests\App.Infrastructure.Tests.csproj --configuration Release
```

The tests use xUnit, Moq, and Bogus to check repository-facing behavior and token-expiry mapping. They do not run integration tests against a live SQL Server or end-to-end HTTP tests against the API.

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
| Medium | No EF Core migrations are checked in, but CD attempts to run `dotnet ef database update` without the required project/startup options | Add and verify migrations, then configure a tested schema deployment step |
| Medium | `ENABLE_AZURE_DEPLOYMENT` must remain disabled until all deployment prerequisites are fixed | Enable the repository variable only after reviewing the deployment workflow end-to-end |
| Low | `PoetryController` has no registered implementation | Implement the service or remove the routes |
| Low | The root `package.json` lists Angular packages with no frontend | Remove it or add the Angular workspace |
| Low | No integration or end-to-end tests | Add tests against a real SQL Server and the HTTP API |

## Author

Pauanesh Kumar, Senior .NET Architect and Technical Lead. GitHub: [Pauanesh-Kumar](https://github.com/Pauanesh-Kumar).
