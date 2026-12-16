# Backend test rules

Loaded when working under `tests/`. Production-code rules apply to test code too:

@../src/CLAUDE.md

## Stack and shape

- xUnit + FluentAssertions + NSubstitute; Bogus for test data; Testcontainers for PostgreSQL.
- Naming: `{Method}_{Scenario}_{ExpectedResult}`.
- AAA pattern (Arrange / Act / Assert), one assert per test.
- Coverage gates (CI blocks): Domain 90 %, Application 80 %, Shared 90 %. Infrastructure 50 % only warns.
  Checked by `scripts/check-coverage-thresholds.py`.

## Test naming — no `sut` 🔒

> 🔒 Enforced by `NoTestFile_BindsSut` (single-letter lambdas: `NoTestFile_HasSingleLetterLambdaParameter`).

Test fixtures and locals use the type name (lowercased), not the conventional `sut`:

```csharp
// ❌ FORBIDDEN
var sut = new ImportRecipeCommandHandler(...);
sut.Handle(command);

// ✅ REQUIRED
var handler = new ImportRecipeCommandHandler(...);
handler.HandleAsync(command);
```

## Shared helpers — use them instead of rolling your own

| Need | Use |
|---|---|
| Assert a `Result` | `result.ShouldSucceed()` returns the value, `result.ShouldFail()` the `ApiError` (`tests/Shared/ResultAssertions.cs`, compiled into every `*.Tests` project via `tests/Directory.Build.props`) |
| Build domain objects | `tests/Yumney.TestBuilders/{Module}/` (`RecipeBuilder`, `IngredientBuilder`, `WeeklyPlanBuilder`, …) |
| Fake an `IChatClient` | `ScriptedChatClient` (canned replies) and `ToolCallingChatClient` (drives the function-calling loop) in `tests/Yumney.TestBuilders/Llm/` |

## Where a test goes

| What you test | Project |
|---|---|
| Aggregates, value objects, rules | `Yumney.{Module}.Domain.Tests` |
| Command / query handlers (NSubstitute for ports) | `Yumney.{Module}.Application.Tests` |
| EF repositories (Testcontainers), LLM adapters, HTTP adapters | `Yumney.{Module}.Infrastructure.Tests` |
| Request validators, endpoint wiring | `Yumney.{Module}.Api.Tests` |
| Cross-module flows and API contracts (Aspire fixture) | `Yumney.Integration.Tests` |
| A rule from `CLAUDE.md` that can be checked mechanically | `Yumney.Architecture.Tests` |

When you add a rule to any `CLAUDE.md` that a test can check, add the test to `Yumney.Architecture.Tests`
and mark the rule 🔒 with the test name. The failure message must say which rule was broken and how to fix it.
