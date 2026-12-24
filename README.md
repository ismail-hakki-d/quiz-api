# QuizPulse — Real-Time Multiplayer Quiz & Competition Web API

> **Status:** Active Development (Draft README — live HTTPS URL, final Scalar link, board screenshots, and final AI usage disclosure will be completed prior to submission on **2027-01-08**.)

Backend Development (ASP.NET Core Web API) Final Project — Academic Year **2026–2027 Fall Semester**.

QuizPulse is a controller-based **.NET 10 (LTS)** REST API for creating quizzes, hosting live multiplayer game sessions via unique join codes, computing speed-weighted scores transactionally, serving cached leaderboards, and broadcasting real-time room updates with **SignalR**.

---

## Team & Responsibilities

| Member | Student ID | Primary Ownership |
| :--- | :---: | :--- |
| **İsmail Hakkı Dovanay** (`@ismail-hakki-d`) | `1031510107` | Project setup, Options/Logging/OpenAPI, EF Core entities & migrations, JWT auth & policies, Tags, Quizzes, Questions |
| **Yusuf Levent** (`@yusuf-levent`) | `1031510045` | Game sessions & state machine, speed-weighted scoring & answers, Leaderboards & caching, SignalR (`QuizHub`), Rate limiting, Health checks, Docker, CI/CD & README |

---

## Quick Links

- **Repository:** `https://github.com/ismail-hakki-d/quiz-api`
- **Live HTTPS API (Render):** _TBD — pending production deployment_
- **OpenAPI Spec (Local Dev):** `http://localhost:5094/openapi/v1.json`
- **Scalar API Reference (Local Dev):** `http://localhost:5094/scalar/v1`
- **Project Board (GitHub Projects — 5 columns):** _TBD — add board URL (`Backlog` → `To Do` → `In Progress` → `Review` → `Done`)_
- **ER Diagram:** [`docs/er-diagram.svg`](docs/er-diagram.svg)

---

## Tech Stack

- **Runtime & Framework:** .NET 10 (LTS), ASP.NET Core **Controller-based Web API** (no Minimal API endpoints)
- **Data Access (Planned in Branch 2):** Entity Framework Core 10 + PostgreSQL (Neon/Supabase in production, `postgres:17-alpine` locally via Docker Compose)
- **API Docs:** Built-in `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` with Bearer JWT security scheme transformer
- **Error Handling & Logging:** Global `IExceptionHandler` producing **RFC 9457 Problem Details** with `traceId`; structured console logging (`SimpleConsole` in Dev, `JsonConsole` in Prod)
- **Configuration:** Strongly-typed Options pattern (`JwtOptions`, `DatabaseOptions`, `CorsOptions`), User Secrets in Development, environment variables in Production
- **Auth & Security (Planned):** JWT Bearer authentication, `PasswordHasher<User>`, role (`Admin`/`Creator`/`Player`) and ownership policies, strict CORS whitelist (no `AllowAnyOrigin` in Prod), HTTPS redirection + HSTS in Production
- **Bonus Capabilities (In Progress / Planned):**
  - **Docker** multi-stage container build + Docker Compose orchestration (**implemented**)
  - **GitHub Actions CI** automated Release build & test workflow on PRs (**implemented**)
  - **SignalR** real-time quiz hub (`JoinRoom`, `LeaveRoom`, live questions & scoreboards) (*planned*)
  - **Caching** (`HybridCache` / `IMemoryCache`) for public quiz lists & global leaderboards (*planned*)
  - **Built-in Rate Limiting** & PostgreSQL **Health Checks** (`/health`) (*planned*)

---

## Architecture & Project Structure

The project follows a layered architecture (`Controllers → Services → Data/Entities`) keeping HTTP contracts strictly separated from persistence models via DTOs and validators:

```text
quiz-api/
├── .github/workflows/ci.yml      # GitHub Actions CI (.NET 10 build & test)
├── docs/er-diagram.svg           # Vector Entity-Relationship diagram
├── src/QuizPulse.Api/
│   ├── Controllers/              # [ApiController] REST endpoints
│   ├── Services/                 # Business logic & interfaces (DI)
│   ├── Data/                     # AppDbContext, EF configurations, migrations, seeder
│   ├── Entities/                 # Domain entities & enums
│   ├── DTOs/                     # Request / response contracts (entities never exposed)
│   ├── Validators/               # FluentValidation request validators
│   ├── Options/                  # JwtOptions, DatabaseOptions, CorsOptions
│   ├── Exceptions/               # AppException hierarchy (400/401/403/404/409)
│   ├── Middleware/               # GlobalExceptionHandler (RFC 9457 Problem Details)
│   ├── OpenApi/                  # BearerSecuritySchemeTransformer
│   ├── appsettings.json          # Base config (no secrets)
│   ├── appsettings.Development.json
│   ├── appsettings.Production.json
│   └── Program.cs
├── Dockerfile                    # Multi-stage .NET 10 build & non-root runtime
├── docker-compose.yml            # Local PostgreSQL 17 + API stack
├── .env.example                  # Template for local Docker environment variables
└── QuizPulse.sln
```

---

## Database Schema (ER Diagram)

![QuizPulse ER Diagram](docs/er-diagram.svg)

Core entities modeled across multiple `1:N` and two `M:N` relationships (`QuizTag`, `SessionParticipant`):
- `User` (`Admin | Creator | Player`)
- `Quiz` (`Easy | Medium | Hard`, `IsPublished`)
- `Tag` (linked to `Quiz` via `QuizTag`)
- `Question` (options JSON, `CorrectOptionIndex`, `TimeLimitSeconds`, `BasePoints`, `OrderIndex`)
- `GameSession` (`Waiting | Active | Finished`, unique `JoinCode`, `RowVersion` optimistic concurrency)
- `SessionParticipant` (links `User` and `GameSession` with unique `(SessionId, UserId)`)
- `PlayerAnswer` (unique `(ParticipantId, QuestionId)` guarding duplicate submissions)

---

## Getting Started

### Option 1: Docker Compose (Recommended — API + PostgreSQL)

1. Copy `.env.example` to `.env` (never commit `.env`):
   ```bash
   cp .env.example .env
   ```
   On Windows PowerShell:
   ```powershell
   Copy-Item .env.example .env
   ```
2. Update `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY` (minimum 32 characters) in `.env`.
3. Build and start both containers:
   ```bash
   docker compose up --build
   ```
4. The API listens on `http://localhost:${API_PORT:-8080}` (default `http://localhost:8080`) and PostgreSQL listens on `${POSTGRES_PORT:-5432}`.

### Option 2: Local .NET 10 SDK

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download) and a running PostgreSQL instance.

1. Configure **User Secrets** for Development (no secrets in `appsettings*.json`):
   ```bash
   dotnet user-secrets --project src/QuizPulse.Api set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=quizpulse;Username=quizpulse_user;Password=<your-local-password>"
   dotnet user-secrets --project src/QuizPulse.Api set "Jwt:SigningKey" "<a-random-32-plus-character-signing-key>"
   ```
2. Restore, build, and run:
   ```bash
   dotnet restore QuizPulse.sln
   dotnet build QuizPulse.sln
   dotnet run --project src/QuizPulse.Api
   ```
3. Explore OpenAPI & Scalar (Development only):
   - OpenAPI JSON: `http://localhost:5094/openapi/v1.json` (or `https://localhost:7018/openapi/v1.json`)
   - Scalar UI: `http://localhost:5094/scalar/v1` (or `https://localhost:7018/scalar/v1`)
   - Ready-to-run HTTP requests are included in `src/QuizPulse.Api/QuizPulse.Api.http`.

---

## Configuration & Secrets Policy

All secrets are excluded from version control.

| Config Key | Env Var Equivalent | Description |
| :--- | :--- | :--- |
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | PostgreSQL connection string (required) |
| `Jwt:Issuer` | `Jwt__Issuer` | Token issuer (default: `QuizPulse.Api`) |
| `Jwt:Audience` | `Jwt__Audience` | Token audience (default: `QuizPulse.Client`) |
| `Jwt:SigningKey` | `Jwt__SigningKey` | Symmetric signing key, **min 32 characters** (required) |
| `Jwt:ExpiryMinutes` | `Jwt__ExpiryMinutes` | Token lifetime in minutes (`5–1440`, default: `60`) |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0`, ... | Explicit origin whitelist (empty array in Production base config) |

---

## Planned API Surface

| Area | Base Route | Key Operations | Status |
| :--- | :--- | :--- | :---: |
| **Auth** | `/api/auth` | `POST /register`, `POST /login`, `GET /me` | Planned |
| **Tags** | `/api/tags` | `GET`, `POST`, `DELETE /{id}` (`Admin`) | Planned |
| **Quizzes** | `/api/quizzes` | Full CRUD, search/filter/pagination, `PATCH /{id}/publish` | Planned |
| **Questions** | `/api/quizzes/{quizId}/questions` | Full CRUD, answer hiding for non-owners, ordering | Planned |
| **Sessions & Answers** | `/api/sessions` | Create room, inspect by ID/code, join (`409` guards), `PATCH` status/next question, `POST /{id}/answers` | Planned |
| **Leaderboard** | `/api/leaderboard` | Global (cached), per-session scoreboard, `/me` player stats | Planned |
| **Real-Time Hub** | `/hubs/quiz` | SignalR `JoinRoom` / `LeaveRoom`, live questions & scoreboards | Planned |
| **Operations** | `/health` | API + PostgreSQL health check | Planned |

### Error Response Format (RFC 9457)

All error responses return standard `application/problem+json` via `GlobalExceptionHandler`, including `type`, `title`, `status`, `detail`, `instance`, and `traceId`. Authorization headers, tokens, passwords, and request bodies are never logged.

---

## CI/CD & Git Workflow

- **Branching Strategy:**
  - `main` — stable release branch (updated only via PR from `develop`)
  - `develop` — active integration branch
  - `feature/ismail/*` & `feature/yusuf/*` — scoped feature branches merged into `develop` via peer-reviewed Pull Requests
- **CI Pipeline (`.github/workflows/ci.yml`):**
  - Triggers on pushes and pull requests to `develop` and `main`
  - Runs `dotnet restore`, `dotnet build --configuration Release`, and executes `dotnet test` automatically once test projects exist under `tests/`

---

## AI Tool Usage Disclosure (Draft)

> _Draft statement — review and finalize before submission._

AI coding assistants were used during development for planning, boilerplate review, documentation drafting (including this README draft and the SVG ER diagram layout), and Docker/CI configuration checks. All generated code, architecture decisions, and Pull Requests are reviewed, tested, and understood by both team members prior to merging.
