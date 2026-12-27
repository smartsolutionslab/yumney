# Frontend rules (Angular / Nx)

Loaded when working under `client/`. Repo-wide architecture, limits and the Git workflow live in the
root `CLAUDE.md`.

## Workspace

- Nx monorepo, Angular 22, Micro-Frontends via `@angular-architects/native-federation`.
  - `apps/shell` — host app; `apps/recipes`, `apps/shopping`, `apps/account` — MFEs.
  - `libs/shared` — models, API client, auth, i18n, state; `libs/ui` — shared components (Storybook).
- **Yarn only** (never npm). `yarn.lock` is committed; there is no `package-lock.json`.
- Run commands from `client/`. CI runs exactly these, so run them before calling work done:

```bash
yarn sync:i18n:check                                   # i18n keys in sync
yarn prettier --check "**/*.{ts,html,scss,json}"       # formatting
yarn nx affected -t lint typecheck --base=origin/develop
yarn nx affected -t test --base=origin/develop
```

Or run `/verify` from the repo root, which also covers the backend.

## Naming

| Element | Convention | Example |
|---------|-----------|---------|
| Component | kebab-case file, PascalCase class | `recipe-import.component.ts` |
| Service | kebab-case + `.service.ts` | `recipe-api.service.ts` |
| Signal | camelCase | `recipeList = signal<Recipe[]>([])` |
| Observable | Suffix `$` | `recipes$` |
| Event handler | Prefix `on` | `onImportClick()` |
| Component prefix | `yn-` | `<yn-button>` |

## Code style

- ESLint + @angular-eslint + Prettier.
- Single quotes, trailing commas, 2-space indent, max 140 chars per line.
- Max 50 lines per method; the other limits (300 lines per file, 4 parameters, nesting 3, complexity 10)
  are in the root `CLAUDE.md`.
- State with Angular Signals.

## i18n

- Every UI string goes through a Transloco key — never hardcoded. German and English at minimum.
- After adding keys, run `yarn sync:i18n:check` (CI fails when the language files drift).

## Security

- Never disable Angular sanitization.
- No tokens in `localStorage` — auth uses an HttpOnly cookie.

## Testing

- Vitest (via Nx) + Angular `TestBed`; `HttpTestingController` or `vi.fn()` for API mocking; Playwright for E2E (`apps/shell-e2e`).
- Naming: `it('should {behavior} when {condition}')`.
- Coverage gates: services 80 % (blocks), components 70 % (warns).
