# Mutation Testing Policy

Mutation tests measure how well the test suite would catch real regressions: Stryker mutates production code (flip operators, invert conditions, swap return values) and re-runs the suite per mutation. A "killed" mutation = a test caught it. The mutation score is the fraction killed.

A failing mutation gate is a louder signal than a coverage gate — coverage just measures lines executed, not whether the tests would catch a bug in those lines.

## Per-layer targets

| Layer | High | Low | Break (CI fail) |
|---|---|---|---|
| Domain | 85 | 75 | **75** |
| Shared (libraries) | 85 | 75 | **75** |
| Application | 75 | 60 | **60** |
| Infrastructure | 60 | 45 | 0 (advisory — replays + EF + Wolverine paths are hard to mutate cleanly) |
| Api | 65 | 50 | 5–15 (advisory — minimal logic, most behaviour delegated to handlers) |

Targets match the issue #467 proposal. The Domain and Application targets are blocking; Infrastructure/Api stay advisory until we have a deterministic mutation strategy for the bus/handler dispatch layers.

## Current state vs. targets

Configs in `tests/Yumney.*/stryker-config.json`. Snapshot:

| Project | Current `break` | Target | Gap |
|---|---:|---:|---|
| Yumney.Recipes.Domain | 75 | 75 | ✓ |
| Yumney.Shopping.Domain | 75 | 75 | ✓ |
| Yumney.Users.Domain | 75 | 75 | ✓ |
| Yumney.MealPlan.Domain | 75 | 75 | ✓ |
| Yumney.Shared | 75 | 75 | ✓ |
| Yumney.Shared.Events | 75 | 75 | ✓ |
| Yumney.Shared.Events.Contracts | 75 | 75 | ✓ |
| Yumney.Shared.Guards | 75 | 75 | ✓ |
| Yumney.Recipes.Application | 60 | 60 | ✓ |
| Yumney.MealPlan.Application | 60 | 60 | ✓ |
| Yumney.Shopping.Application | 60 | 60 | ✓ |
| Yumney.Users.Application | 60 | 60 | ✓ |

Every Domain, Shared and Application project now gates at its layer's low target (#884). To raise one further: read the Stryker HTML report (uploaded as `stryker-report-{project}` artifact on every PR run), find the surviving mutants, add tests that kill them, raise the `break` value.

## How to enforce

Mutation testing is too expensive for every PR, so the backend matrix runs on a PR only when it carries the `mutation` label (plus weekly and on dispatch). The `Mutation Gate` job runs on every PR and is the one status branch protection requires:

| PR | `Mutation Gate` |
|---|---|
| without the `mutation` label | passes; the job summary says the tests were not run |
| with the label, every project at or above `break` | passes |
| with the label, a project below `break` (or a job failed) | fails, so the PR cannot merge |

To turn it on: GitHub → repo **Settings** → **Branches** → rule for `develop` → **Status checks** → add `Mutation Gate` as required. Label a PR `mutation` when it touches Domain, Shared or Application code whose tests matter.

## Raising a break threshold

1. Pull the latest mutation report for the project (Stryker HTML, downloadable from the GitHub Actions run artifacts).
2. Identify surviving mutants — they're highlighted in red in the HTML.
3. Add tests that kill them. Common patterns:
   - **Boundary mutants** (`>` → `>=`): add a test at the boundary value.
   - **Conditional mutants** (negated `if`): assert both branches.
   - **Statement removal**: assert side effect (event emitted, repository called).
4. Re-run locally: `cd tests/Yumney.Foo.Tests && dotnet stryker`.
5. Once the project's actual score exceeds the new target, raise `break` in `stryker-config.json`.

Don't raise `break` aggressively to "force" coverage work — a build that fails on every commit isn't useful. Raise in 5–10 point increments.

## What this policy does NOT enforce

- **Mutation testing on the frontend.** StrykerJS + Vitest has a known destructure bug that we hit; the workflow runs the JS suite advisory-only (see comment in the workflow). Re-enable when [stryker-mutator/stryker-js#X] lands.
- **Per-file targets.** Stryker supports `mutate` patterns to scope coverage to specific files; we use whole-project breaks today. Per-file granularity is a follow-up if specific hot paths need stronger guarantees.
