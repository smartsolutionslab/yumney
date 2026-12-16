---
name: verify
description: Run the Yumney CI checks locally for what changed (format, affected build + tests, architecture tests, nx affected lint/typecheck/test) before reporting work as done. Use after implementing or changing code, before committing or opening a PR, and whenever the user asks to verify, check, or "run CI locally". Pass "full" to also run the Aspire integration tests.
---

# Verify — CI locally, limited to what changed

Run every step from the **repo root** (the directory with `Yumney.slnx`). Run the steps in order and do not stop at
the first failure: collect all results, then report. Never call work done while a step is red.

## 1. Select what is affected

```bash
git fetch origin develop --quiet
python3 scripts/ci-affected.py --base origin/develop --working-tree
```

This is the same selection CI uses, plus uncommitted and untracked files (`--working-tree`). Read these outputs:

| Output | Meaning |
|---|---|
| `backend_matrix` | JSON list of `{name, projects}`; `projects` is a space-separated list of test `.csproj` paths |
| `changed_csharp` | changed `.cs` files, or `ALL` |
| `frontend_affected` | `true` → run step 4 |
| `run_integration` | `true` → integration tests are relevant (step 5, only with `full`) |

If `reason` says "global build input changed", everything is selected. Say so, because a full run takes a while.

## 2. Backend formatting

```bash
# changed_csharp = ALL
dotnet format Yumney.slnx --verify-no-changes
# otherwise
dotnet format Yumney.slnx --verify-no-changes --include <changed_csharp files>
```

On failure, run the same command without `--verify-no-changes` to fix it, then re-check.

## 3. Backend build and tests

Run `dotnet test <project>` for every test project in `backend_matrix`. **Always** include
`tests/Yumney.Architecture.Tests` even if it is not in the matrix: it checks the CLAUDE.md rules, and its failure
messages say which rule broke and how to fix it.

The build uses `TreatWarningsAsErrors`, so analyzer warnings (StyleCop and others) fail it.

## 4. Frontend (only if `frontend_affected=true`)

From `client/`:

```bash
yarn sync:i18n:check
yarn prettier --check "**/*.{ts,html,scss,json}"
yarn nx affected -t lint typecheck --base=origin/develop
yarn nx affected -t test --base=origin/develop
```

Note: `nx affected` only sees committed and working-tree changes relative to `origin/develop`, which is the same
base as step 1.

## 5. Integration tests (only with argument `full` and `run_integration=true`)

```bash
dotnet test tests/Yumney.Integration.Tests
```

This needs Docker, because the Aspire fixture starts Postgres, Keycloak, Redis and RabbitMQ. It is slow. Without
`full`, list it as "not run" in the report instead.

## Report

End with one table: step | result (pass / fail / skipped and why) | for failures, the first relevant error lines.
Then state plainly whether everything that ran is green. Mention steps that were skipped.
