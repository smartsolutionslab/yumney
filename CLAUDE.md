# Yumney – Project Rules for Claude Code

Do not add Co-Authored-By lines to git commit messages.

Yumney is a Progressive Web App that extracts recipes from any URL using LLM, generates shopping lists, provides
step-by-step cooking instructions, and manages a personal recipe collection. "From URL to cook-ready recipe in
seconds – no ads, no blabla."

## Where the rules live

| File | Loaded | Covers |
|---|---|---|
| `CLAUDE.md` (this file) | always | architecture, project map, limits, workflow, security |
| [`src/CLAUDE.md`](src/CLAUDE.md) | when working in `src/` | DDD, value objects, guards, C# naming and style, mapping, query plumbing, errors, API design |
| [`tests/CLAUDE.md`](tests/CLAUDE.md) | when working in `tests/` | test conventions and helpers (imports `src/CLAUDE.md`) |
| [`client/CLAUDE.md`](client/CLAUDE.md) | when working in `client/` | Angular / Nx conventions, frontend checks |
| [`docs/adr/`](docs/adr/) | on demand | why things are the way they are (persistence per aggregate, capability surface, LLM access) |

Rules marked 🔒 are enforced by `tests/Yumney.Architecture.Tests`: a violation fails the build with a message that
says which rule broke. `ProjectMapTests` also keeps the project map below in sync with `src/` and `tests/`.

## Definition of done — verify before you say it works

Run `/verify` (skill in `.claude/skills/verify/`). It runs what CI runs, limited to what changed:
`dotnet format --verify-no-changes`, build and tests of the affected projects (same selection as CI via
`scripts/ci-affected.py`), the architecture tests, and `nx affected` lint / typecheck / test for the client.
Report failures with their output; never call work done with a red check.

## Architecture

### Style: modular monolith with per-module hosts (Aspire-orchestrated)

Each module ships its own ASP.NET Core host (`Yumney.{Module}.Api`). They run as independent processes, orchestrated
locally and in production by .NET Aspire (`Yumney.AppHost`). A single YARP reverse proxy (`Yumney.Gateway`) is the
public entry point. EF migrations across all module DBs are run by a one-shot worker (`Yumney.MigrationRunner`).
`Yumney.Mcp.Server` exposes the modules' capabilities to external LLM clients over MCP (see ADR 0002).

The modules share the repo, the release pipeline and the Aspire deployment unit. Each module owns its own database
(`recipesdb`, `shoppingdb`, `usersdb`, `mealplandb`); cross-module queries at the persistence layer are forbidden.
Shopping is event-sourced, the rest are state-based — see
[ADR 0001](docs/adr/0001-persistence-paradigm-per-aggregate.md).

- **Backend:** ASP.NET Core 11, Minimal APIs, Clean Architecture, .NET Aspire
- **Frontend:** Angular 19+ Micro-Frontends (Native Federation), Nx monorepo
- **Database:** PostgreSQL 16 (EF Core, code-first)
- **LLM:** Microsoft.Extensions.AI `IChatClient` via Aspire client integrations (OpenAI, Ollama); JSON-schema
  structured output; in-app chat tools as `AIFunction`s (see [ADR 0003](docs/adr/0003-llm-access-via-microsoft-extensions-ai.md))
- **Auth:** Keycloak via .NET Aspire (OIDC, JWT Bearer)
- **Hosting:** Azure (Container Apps, PostgreSQL Flex, Key Vault, Blob Storage, App Insights)

### Project map

```
src/
├── Yumney.AppHost/                  # Aspire orchestration: Postgres x4, Keycloak, Redis, RabbitMQ, LLM, all hosts
├── Yumney.ServiceDefaults/          # Aspire host defaults (telemetry, health, resilience, Keycloak JWT)
├── Yumney.Gateway/                  # YARP reverse proxy: public entry point, routing to module hosts, browser login (ADR 0004)
├── Yumney.MigrationRunner/          # One-shot worker running EF migrations across all module DBs
├── Yumney.Mcp.Server/               # MCP server: discovers module capabilities, proxies tool calls to REST (OAuth via Keycloak)
│
├── Yumney.Shared/                   # Cross-cutting helpers (Common/: EnumExtensions, ICurrentUser, LlmResponseParser)
├── Yumney.Shared.Abstractions/      # Domain primitives: AggregateRoot, Entity, IDomainEvent, IValueObject, …
├── Yumney.Shared.AI/                # IChatClient registration (AddYumneyChatClient), LlmTasks, LlmJson structured output
├── Yumney.Shared.Capabilities/      # Capability descriptors / metadata for LLM-callable endpoints (chat, MCP)
├── Yumney.Shared.CQRS/              # ICommandHandler / IQueryHandler + logging decorators
├── Yumney.Shared.Events/            # IEventBus, IIntegrationEvent / IModuleEvent / IDomainEvent + handler interfaces
├── Yumney.Shared.Events.Contracts/  # Concrete cross-module integration event records
├── Yumney.Shared.Events.InProcess/  # InProcessDomainEventDispatcher / InProcessEventBus
├── Yumney.Shared.Events.Wolverine/  # Wolverine + RabbitMQ implementation of IEventBus / consumers
├── Yumney.Shared.Guards/            # Ensure.That(...) parameter-validation DSL
├── Yumney.Shared.Hosting/           # IEndpointModule + module registration helpers for hosts
├── Yumney.Shared.Modules/           # IModule (module composition contract)
├── Yumney.Shared.Outcomes/          # Result / Result<T> / ApiError
├── Yumney.Shared.Paging/            # Page, PageSize, PagedResult, SortingOptions
├── Yumney.Shared.Persistence/       # IUnitOfWork, EF event-store + inbox helpers
├── Yumney.Shared.Quantities/        # IngredientCategory, Freshness, ShelfLife, QuantityRounder
├── Yumney.Shared.Web/               # Per-host wiring: AddYumneyDefaults, ResultExtensions, validation, capability manifest
│
├── Yumney.Recipes.Domain/           # ┐
├── Yumney.Recipes.Application/      # │
├── Yumney.Recipes.Infrastructure/   # │ Recipes module (state-based)
├── Yumney.Recipes.Extraction/       # │ LLM adapters: scraping, extraction, chat service + chat tools (IChatTool)
├── Yumney.Recipes.Api/              # │ host
├── Yumney.Recipes.Client/           # ┘ typed HTTP client other modules use to call Recipes
├── Yumney.Shopping.{Domain,Application,Infrastructure,Extraction,Api,Client}/   # event-sourced; read model in Infrastructure
├── Yumney.MealPlan.{Domain,Application,Infrastructure,Extraction,Api,Client}/
└── Yumney.Users.{Domain,Application,Infrastructure,Api,Client}/                 # profile, preferences, Keycloak admin
tests/
├── Yumney.{Recipes,Shopping,MealPlan,Users}.{Domain,Application,Infrastructure}.Tests/   # per module and layer
├── Yumney.{Recipes,Shopping,Users}.Api.Tests/
├── Yumney.Shared.Tests/ · Yumney.Shared.Guards.Tests/ · Yumney.Shared.Events.Tests/ · Yumney.Shared.Events.Contracts.Tests/
├── Yumney.Gateway.Tests/ · Yumney.Mcp.Server.Tests/
├── Yumney.Integration.Tests/        # Aspire-fixture cross-module + contract tests
├── Yumney.Architecture.Tests/       # CLAUDE.md rule enforcement (layers, naming, void methods, project map, …)
├── Yumney.TestBuilders/             # Shared builders + fake IChatClients
└── Shared/                          # ResultAssertions, linked into every test project
client/                              # Angular Nx workspace — see client/CLAUDE.md
docs/                                # adr/, design/, mcp/, runbooks/
scripts/                             # ci-affected.py, check-coverage-thresholds.py, setup scripts
```

### Module layout

```
Yumney.{Module}.Domain/          {Aggregate}/ with the root, child entities, value objects, and only
                                 the subfolders Events/, Rules/, Handlers/  (by aggregate, NOT by type)
Yumney.{Module}.Application/     Commands/, Queries/, DTOs/, Interfaces/, IntegrationEventHandlers/
Yumney.{Module}.Infrastructure/  Persistence/, Services/, ExternalServices/ (adapters for other modules)
Yumney.{Module}.Extraction/      LLM-backed implementations of Application interfaces (+ TestStubs/ for E2E)
Yumney.{Module}.Api/             {Module}Endpoints*.cs, Requests/, Requests/Validator/
Yumney.{Module}.Client/          typed HTTP client + wire shapes of this module's REST API, for other modules
```

### Layer dependencies 🔒

> 🔒 Enforced by `LayerDependencyTests` and `ExternalDependencyIsolationTests`.

```
Domain         → Shared only (PURE: no Events.Contracts, no CQRS, no Events)
Application    → Domain + Shared (+ FluentValidation)
Infrastructure → Application + Domain + Shared (+ EF Core, external libs, other modules' *.Client)
Extraction     → Application + Shared.AI (+ Microsoft.Extensions.AI, AngleSharp) — the only home of LLM / scraping libs
Api            → Application + Shared (Requests/ may use Domain for VO conversion; never Infrastructure)

Yumney.{Module}.Api (host) → its Application + Infrastructure + Extraction + Shared.Web (composition root)
Yumney.Gateway             → ServiceDefaults + YARP + Redis for login sessions (no domain logic)
Yumney.MigrationRunner     → all *.Infrastructure
Yumney.AppHost             → all hosts + Gateway + MigrationRunner + Mcp.Server + ServiceDefaults
```

- ❌ Modules never reference another module's Domain, Application or Infrastructure, nor touch its DB.
- ✅ Synchronous cross-module reads/writes go through **consumer-defined contracts** (interface in the consumer's
  Application, adapter in its Infrastructure calling the provider's `*.Client`).
- ✅ Asynchronous side effects go through **integration events** in `Yumney.Shared.Events.Contracts`.
- Details, examples and the three event kinds (domain / integration / module): `src/CLAUDE.md`.

### Packages

All NuGet versions live in `Directory.Packages.props`; `.csproj` files use `<PackageReference Include="..." />`
without `Version`. Frontend: Yarn only (see `client/CLAUDE.md`).

## General conventions (backend and frontend)

- **English identifiers** – code and comments always in English.
- **No abbreviations** – except url, dto, i18n.
- **`Identifier`, not `Id`** – `RecipeIdentifier`, not `RecipeId`.
- **Self-documenting code** – comments only for "why", not "what".
- **i18n** – all UI strings via keys, DE + EN at minimum; LLM extraction handles any language.

### Limits

| Rule | Backend | Frontend |
|------|---------|----------|
| Max lines per file 🔒 (`FileSizeTests`) | 300 | 300 |
| Max lines per method | 30 | 50 |
| Max parameters | 4 | 4 |
| Max nesting depth | 3 | 3 |
| Cyclomatic complexity | ≤ 10 | ≤ 10 |
| Max chars per line | 140 | 140 |

## Git workflow

- `main` → production, `develop` → staging. Both protected: no direct pushes, PRs only
  (`feature → develop`, `develop → main`). Merges deploy automatically.
- **One user story per branch**, created from `develop`, short-lived (max 3 days):
  `{type}/{US-ID}-{short-description}`, e.g. `feat/US-010-url-input`, `chore/US-000-update-deps`.
- **Conventional Commits** referencing the story: `<type>(<scope>): <description> (US-XXX)`
  - Types: feat, fix, refactor, test, docs, style, chore, perf, ci
  - Scopes: the `scope-enum` in `commitlint.config.js` is the source of truth (recipes, shopping, mealplan, users,
    shared, api, mcp, shell, ui, infra, ci, …). Header max 120 chars.
- **Always rebase**, never merge or squash: `git fetch origin && git rebase origin/develop && git push --force-with-lease`.
- **PR → `develop`**: title `feat(scope): short description (US-XXX)`; body links the issue, summarises the change and
  gives a test plan. CI green + 1 approval; merge setting is rebase-and-fast-forward only.
- Work is tracked on the GitHub Project board: assign the issue when starting (In Progress); it moves to Done after merge.

## Testing

- Backend: xUnit + FluentAssertions + NSubstitute, Testcontainers, Bogus — details in `tests/CLAUDE.md`.
- Frontend: Jest (Nx) + Angular Testing Library, MSW, Playwright — details in `client/CLAUDE.md`.

| Coverage gate | Minimum | CI |
|------|---------|-----|
| Domain layer | 90 % | blocks |
| Application layer | 80 % | blocks |
| Shared libraries | 90 % | blocks |
| Angular services | 80 % | blocks |
| Infrastructure | 50 % | warns |
| Components | 70 % | warns |

## Security

- Auth: Keycloak (OIDC) via Aspire; JWT bearer tokens validated against Keycloak. The gateway holds the tokens of
  browser sessions behind an HttpOnly cookie (see [ADR 0004](docs/adr/0004-browser-login-through-the-gateway.md)). `ICurrentUser` (Shared) is
  implemented by `CurrentUserProvider` in Users.Infrastructure; the Users module syncs Keycloak claims into
  `AppUserProfile`.
- HTTPS only + HSTS. CORS only for allowed origins, enforced at the Gateway, not the APIs.
- Content-Security-Policy: `client/scripts/content-security-policy.mjs`, computed at build time and sent with the page.
  Inline scripts run only by hash; a new external source must be added there.
- Rate limiting: 10 imports/minute/user (the same policy also guards chat and intent parsing).
- No token in localStorage (HttpOnly cookie); never disable Angular sanitization.
- **Secrets never in code.** All credentials flow through Aspire `AddParameter(..., secret: true)`
  (`PostgresPassword`, `KeycloakPassword`, `MessagingPassword`, `RedisPassword`, `YumneyApiClientSecret`,
  `OpenAiApiKey`); in publish mode they come from Key Vault-backed Container App secrets.
  - The `yumney-api` client secret in `Realms/yumney-realm.json` is a dev placeholder. Keycloak imports the realm only
    once, so the deploy workflow sets the real secret and redirect URIs via the admin API — see
    [`docs/runbooks/staging-reset.md`](docs/runbooks/staging-reset.md).
  - `gitleaks` runs on every PR (`.github/workflows/secret-scan.yml`).

## Key technologies

| Area | Technology |
|------|-----------|
| ORM | Entity Framework Core |
| CQRS | Manual (`ICommandHandler` / `IQueryHandler`) |
| Event bus | In-process domain-event dispatcher; Wolverine + RabbitMQ for `IEventBus` in deployed hosts |
| Validation | FluentValidation (API boundary) + `Ensure.That()` (Domain / Application) |
| LLM | Microsoft.Extensions.AI (`IChatClient`) |
| HTML parsing | AngleSharp |
| Caching | Redis (`IDistributedCache`) |
| API docs | Scalar |
| Logging | Serilog (structured properties, never interpolation, never sensitive data) |
| API gateway | YARP |
| Orchestration | .NET Aspire |
| MFE | `@angular-architects/native-federation` |
| Monorepo | Nx |
| UI docs | Storybook |
| State | Angular Signals |
| i18n | Transloco |

## Working with Claude Code in this repo

- Team-shared harness config lives in `.claude/` (committed): `settings.json` (permission allowlist) and
  `skills/`. Personal overrides go into `.claude/settings.local.json` (git-ignored).
- MCP servers are declared in `.mcp.json`. The Aspire MCP server gives access to resource state, console and
  structured logs, and traces of a running AppHost — use it to diagnose runtime behaviour instead of guessing.
- Start sessions from the repo root so the shared settings and skills are picked up.
