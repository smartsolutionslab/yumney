# Backend rules (C#)

Loaded when working under `src/` (and imported by `tests/CLAUDE.md`). Repo-wide architecture,
limits and workflow live in the root `CLAUDE.md`. Rules marked 🔒 are enforced by
`tests/Yumney.Architecture.Tests` — a violation fails the build with an explanatory message.

## Cross-Module Dependencies 🔒

> 🔒 Enforced by `Modules_ShouldNotDependOn_*, ModuleApplication_ShouldNotDependOn_*`.

When module **A** needs data or behaviour from module **B**, the contract is **owned by the consumer (A)**, not by `Yumney.Shared`. `Shared` cannot reference any module's `Domain`, so contracts living in Shared are forced to use primitives — which violates the "Value Objects in Service Interfaces" rule above.

The pattern, per provider:

```
Yumney.{Consumer}.Application/
  Interfaces/I{Provider}{What}.cs        → contract, using consumer's Domain VOs
  DTOs/{Provider}{What}Result.cs         → consumer-flavoured result DTO

Yumney.{Consumer}.Infrastructure/
  ExternalServices/Http{Provider}{What}.cs → adapter; today calls
                                              the provider's REST endpoint,
                                              tomorrow could be in-process

Yumney.{Provider}.Client/                → typed HTTP client for the provider's
  I{Provider}Client.cs, *Response.cs       REST API (wire shapes only, primitives).
                                           Referenced by consumer *.Infrastructure,
                                           never by *.Application or *.Domain.
```

The adapter wraps the provider's typed client (`IRecipesClient`, `IShoppingClient`, `IMealPlanClient`,
`IUsersClient`) and maps its wire shapes onto the consumer's DTOs and value objects — see
`Yumney.Recipes.Infrastructure/ExternalServices/Http*.cs` for examples.

Concrete example — MealPlan needs a recipe's ingredients:

```csharp
// in Yumney.MealPlan.Application/Interfaces/IRecipeIngredientLookup.cs
public interface IRecipeIngredientLookup
{
    Task<IReadOnlyList<RecipeIngredientLookupResult>> LookupAsync(
        SlotRecipeIdentifier recipe,
        CancellationToken cancellationToken = default);
}
```

Rules:

- **The provider doesn't know who consumes it.** Recipes exposes its REST endpoint (`GET /api/v1/recipes/{id}`); MealPlan, Shopping, etc. each define their own `IRecipeIngredientLookup` shape if they need to read ingredients. No shared "lookup" interface tries to satisfy everyone.
- **No cross-module project references** between `*.Application` projects. The adapter calls the provider over HTTP (or another transport) — not via a direct project reference.
- **Transport is hidden in the adapter.** A consumer can swap `Http{Provider}{What}` for an `InProcess{Provider}{What}` (when the runtime topology collapses to a single host) without touching any handler.
- **`Yumney.Shared.Common` does NOT host cross-module service interfaces.** It's reserved for primitive cross-cutting types (`Result`, `Guard`, `ICurrentUser`, paging helpers).
- **Async cross-module side effects use Integration Events**, not contracts. See the next subsection.

## Event Communication

Three event types with distinct purposes:

- **Domain Events** (`IDomainEvent` → `IDomainEventHandler<T>`) — within a module, dispatched by `IDomainEventDispatcher` after EF Core `SaveChanges`. Example: `RecipeImportedEvent` triggers side effects inside the Recipes module.
- **Integration Events** (`IIntegrationEvent` → `IIntegrationEventHandler<T>`) — **cross-module** public contract, published via `IEventBus`. Concrete event records live in `Yumney.Shared.Events.Contracts` (namespace `SmartSolutionsLab.Yumney.Shared.Events.Contracts`); the `IIntegrationEvent` / `IntegrationEvent` base + handler interfaces stay in `Yumney.Shared.Events`. Fields must be primitives or shared types only — never a module's Domain types. Producer + consumer projects (`*.Application`, `*.Infrastructure`) reference `Yumney.Shared.Events.Contracts` directly; `*.Domain` MUST NOT (enforced by `LayerDependencyTests.Domain_ShouldNotDependOn_EventsContracts`). Example: Recipes publishes `RecipeDeletedIntegrationEvent` → Shopping subscribes.
- **Module Events** (`IModuleEvent` → `IModuleEventHandler<T>`) — **in-module** bus envelope wrapping a Domain event so projection handlers can subscribe asynchronously. Live in `Yumney.{Module}.Infrastructure/Persistence/EventStore/Events/` and named `*ModuleEvent`. They MUST NOT cross module boundaries; the wrapper exists so the read-model pipeline can ride the same bus as integration events. Example: `EfCoreShoppingEventStore` publishes `ShoppingItemConsumedModuleEvent` → `IngredientBalanceProjectionHandler` updates the read model. Every event type has its own queue, so module events arrive **in any order and sometimes twice**: a projection must work its rows out from the event store (under `LockProjectionAsync`), never apply the delivered event to the row.

Both `IIntegrationEvent` and `IModuleEvent` extend `IBusEvent`, the common tag carried by anything `IEventBus.PublishAsync(...)` accepts. Use the specialised marker on concrete types — never `IBusEvent` directly.

In-process implementations (`InProcessDomainEventDispatcher`, `InProcessEventBus`) resolve handlers from DI. The dispatcher is always registered via `AddInProcessDomainEventDispatcher()`; the bus is registered via `AddInProcessEventBus()` only when no distributed bus is in play (today, `AddWolverineEventBus(...)` in `AddYumneyDefaults` provides `IEventBus` for production hosts). Swappable to RabbitMQ/MassTransit later without changing module code.


## DDD Rules (CRITICAL)

### Value Objects – EVERYWHERE

**RULE: Every business concept gets a Value Object. No primitive types for things with meaning.**

```csharp
// ❌ FORBIDDEN – Primitive Obsession
public string Title { get; }
public int Servings { get; }
public decimal Amount { get; }

// ✅ REQUIRED – Value Objects
public RecipeTitle Title { get; }
public Servings Servings { get; }
public Amount Amount { get; }
```

### Composite Value Objects – NO primitive parameters

```csharp
// ❌ FORBIDDEN
public Quantity(decimal amount, string unit) { }

// ✅ REQUIRED – Value Objects as parameters
public Quantity(Amount amount, Unit unit) { }
```

### Value Objects in Commands, Events, and Service Interfaces 🔒

> 🔒 Enforced by `NoCommandOrQueryRecord_TakesPrimitiveWhereVoIsExpected`.

Commands, events, and service/repository interfaces MUST use value object types
for all business-meaningful parameters. No primitive types (`string`, `int`, etc.)
for concepts that carry domain meaning.

API endpoints receive request DTOs (primitives), validate via FluentValidation,
then map to commands with value objects.

```csharp
// ❌ FORBIDDEN – Primitives in commands
public sealed record RegisterUserCommand(string Email, string Password, string DisplayName);

// ✅ REQUIRED – Value objects in commands
public sealed record RegisterUser(string Email, string Password, string DisplayName); // API DTO in *.Api/Requests
public sealed record RegisterUserCommand(Email Email, Password Password, DisplayName DisplayName); // Command
```

```csharp
// ❌ FORBIDDEN – Primitives in service interfaces
Task<Result<string>> CreateUserAsync(string email, string password, string displayName);

// ✅ REQUIRED – Value objects in service interfaces
Task<Result<KeycloakUserId>> CreateUserAsync(Email email, Password password, DisplayName displayName);
```

### Domain Model Structure – by Aggregate, NOT by type

```
// ❌ FORBIDDEN
Domain/Entities/Recipe.cs
Domain/ValueObjects/RecipeTitle.cs
Domain/Events/RecipeImportedEvent.cs

// ✅ REQUIRED
Domain/Recipe/Recipe.cs
Domain/Recipe/RecipeTitle.cs
Domain/Recipe/Events/RecipeImportedEvent.cs
```

Only create subdirectories for: Events/, Handlers/, Rules/

### Natural Method Names

Methods should read like natural language:

```csharp
// ❌ Technical, unnatural
recipe.SetTitle(title);
recipe.UpdateServings(4);

// ✅ Natural language
recipe.RenameAs(title);
recipe.AdjustServingsTo(newServings);
recipe.AddIngredient(name, quantity);
```

### Domain Methods – Always Return a Value 🔒

> 🔒 Enforced by `NoDomainAggregateOrEntity_HasPublicOrInternalVoidMethod`.

**RULE: Domain aggregate and entity methods MUST return a value. No `void` methods.**

Aggregate methods return the aggregate itself (`this`) for fluent chaining.
Entity `internal` methods return the entity itself (`this`).
This makes handler code more expressive and enables method chaining.

```csharp
// ❌ FORBIDDEN – void methods on aggregates/entities
public void AssignRecipe(DayOfWeek day, Guid recipeId, string title) { ... }
public void CheckOffItem(ShoppingListItemIdentifier item) { ... }
internal void MarkAsCooked() { State = MealState.Cooked; }

// ✅ REQUIRED – return self for fluent chaining
public WeeklyPlan AssignRecipe(DayOfWeek day, Guid recipeId, string title) { ... return this; }
public ShoppingList CheckOffItem(ShoppingListItemIdentifier item) { ... return this; }
internal MealSlot MarkAsCooked() { State = MealState.Cooked; return this; }
```

**Exceptions:**
- `AggregateRoot` / `EventSourcedAggregate` base class infrastructure methods (`ClearDomainEvents`, `RaiseEvent`, `AddDomainEvent`) may remain `void`
- Private event handlers in event-sourced aggregates (`OnItemAdded`, `OnItemBought`, etc.) may remain `void`
- `Deconstruct` methods must be `void` (C# deconstruction protocol) — see "Use Destructuring and Tuples"
- Repository methods (`AddAsync`, `SaveChangesAsync`) are infrastructure, not domain — `Task` return is fine

### Repository Naming 🔒

> 🔒 Enforced by `NoSourceFile_DeclaresRepositoryVariableWithRedundantSuffix`.

Interface and class names contain "Repository", but variable names are ALWAYS the plural of the aggregate:

```csharp
// Interface & Class
public interface IRecipeRepository { }
public class RecipeRepository : IRecipeRepository { }

// ❌ FORBIDDEN variable names
IRecipeRepository recipeRepository
IRecipeRepository recipeRepo
IRecipeRepository repository

// ✅ REQUIRED variable names
IRecipeRepository recipes
IShoppingListRepository shoppingLists
IUserRepository users
```

### Use Destructuring and Tuples

```csharp
// ✅ Destructuring Commands
var (url, userId) = command;

// ✅ Tuple return values
public (Amount scaled, Unit adjustedUnit) ScaleBy(Servings original, Servings desired) { }
```

#### Prefer destructuring loop variables when the item is just a bag of parts 🔒

> 🔒 Enforced by `NoForeachDestructuring_NamesVariablesDifferentlyThanTheBoundDeconstructParameters`.

Prefer destructuring in the `foreach` header over repeating `item.X` when **all** of these hold:

- the element type already has a `Deconstruct` (positional record, or an entity whose fields map 1:1 onto the event/constructor being built),
- the body uses all or nearly all components (at most one `_` discard),
- every variable is **named after the `Deconstruct` parameter it binds to**: the camelCase field name, or the field name without its `Identifier` suffix (`RecipeIdentifier` → `recipeIdentifier` or `recipe`).

Keep `item.X` when any of these fail, when the body calls methods on the item or needs the item itself, or when the
element is an EF row / infrastructure class that would need a `Deconstruct` added just for one loop.

**Why the names must match:** deconstruction binds **by position**. Reordering two same-typed fields of a record
(`Name` and `Unit` are both `string`) still compiles and silently swaps the values at every destructuring site.
With matching names, the reorder becomes a visible name mismatch, and
`ClaudeMdRuleEnforcementTests.NoForeachDestructuring_NamesVariablesDifferentlyThanTheBoundDeconstructParameters`
fails the build. The test uses Roslyn's semantic model to find the `Deconstruct` each loop actually binds to; it checks
only `Deconstruct` methods declared in the solution, so dictionaries (`var (key, value)`) and tuples keep free names.

```csharp
// 🟡 Works, but repeats member access
foreach (var item in items)
{
    list.RaiseEvent(new ListItemAdded(item.Id, item.Name, item.Quantity, item.Category));
}

// ✅ Preferred — fields map 1:1 onto the event, names match the Deconstruct parameters
foreach (var (item, name, quantity, category) in items)
{
    list.RaiseEvent(new ListItemAdded(item, name, quantity, category));
}
```

`Deconstruct` on domain entities:

- Visibility matches who needs it — `internal` when only the aggregate destructures its children, `public` only if Application code needs it.
- Out parameters are the value-object types (never unwrapped primitives), in the same order as the matching constructor / event.
- Identifier-typed out parameters follow "Identifier-typed variable names": the domain noun (`item`), never `id` / `itemId`.
- It is the one `void` method allowed on entities (the C# deconstruction protocol requires `void`).

```csharp
internal void Deconstruct(
    out ShoppingListItemIdentifier item,
    out ItemName name,
    out Quantity? quantity,
    out IngredientCategory category)
{
    item = Id;
    name = Name;
    quantity = Quantity;
    category = Category;
}
```

```csharp
// ✅ MergedIngredientLine(string Name, decimal? Amount, string? Unit) — names match the fields
foreach (var (name, amount, unit) in mergedLines) { … }

// ❌ FORBIDDEN — names don't match the fields; a reorder of Name/Unit would go unnoticed
foreach (var (ingredient, quantity, measure) in mergedLines) { … }
```

## Guard System – Ensure.That() 🔒

> 🔒 Enforced by `NoSourceFileInInfrastructureOrApi_CallsEnsureThat`.

**Ensure.That() is the ONLY way for parameter validation in the Domain and Application layers.**
Infrastructure and Api do not call it at all: they validate at the boundary with FluentValidation
(Api request validators) or by constructing value objects, whose constructors call Ensure.That().

Location: `Yumney.Shared.Guards` (no Domain dependency)

```csharp
// ✅ REQUIRED – always use Ensure.That()
Ensure.That(title).IsNotNullOrWhiteSpace().HasMaxLength(200);
Ensure.That(servings).IsPositive();
Ensure.That(url).IsValidUrl();
Ensure.That(ingredients).IsNotEmpty();

// ❌ FORBIDDEN – no bare null checks
if (title == null) throw new ArgumentNullException(nameof(title));
if (string.IsNullOrEmpty(title)) throw new ArgumentException("...");
```

Use .AndReturn() for value extraction in Value Object constructors:
```csharp
public RecipeTitle(string value)
{
    Value = Ensure.That(value).IsNotNullOrWhiteSpace().HasMaxLength(200).AndReturn().Trim();
}
```


## Naming Conventions (C#)


| Element | Convention | Example |
|---------|-----------|---------|
| Namespace | PascalCase, mirror project structure | `Yumney.Recipes.Domain` |
| Class / Record | PascalCase, noun | `RecipeImportHandler` |
| Interface | I + PascalCase | `IRecipeRepository` |
| Method | PascalCase, verb-first | `ExtractRecipeAsync()` |
| Async method | Suffix `Async` | `FindByIdAsync()` |
| Property | PascalCase | `PreparationTimeMinutes` |
| Private field | `camelCase` | `context` |
| Local variable | camelCase | `extractedRecipe` |
| Command | Verb + Noun + `Command` | `ImportRecipeCommand` |
| Query | Get/Search + Noun + `Query` | `GetRecipeByIdQuery` |
| Handler | Command/Query + `Handler` | `ImportRecipeCommandHandler` |
| DTO | Suffix `Dto` | `RecipeDetailDto` |
| Validator | Name + `Validator` | `ImportRecipeCommandValidator` |
| Repository var | Plural of aggregate | `recipes`, `shoppingLists` |


## Lambda parameters and locals — no single-letter names 🔒

> 🔒 Enforced by `NoSourceFile_HasSingleLetterLambdaParameter`.

Lambda parameters, `foreach` iterators, and local variables must be named for what they hold. Single-letter names (`x`, `i`, `s`, `r`, `e`) are forbidden — they encode no information at the call site.

```csharp
// ❌ FORBIDDEN
recipes.Where(x => x.IsFavorite).Select(r => r.ToDto());
foreach (var i in ingredients) { … }
catch (DbUpdateException e) { … }

// ✅ REQUIRED
recipes.Where(recipe => recipe.IsFavorite).Select(recipe => recipe.ToDto());
foreach (var ingredient in ingredients) { … }
catch (DbUpdateException dbException) { … }
```

The only acceptable single-letter local is `_` for an explicitly discarded value (`out _`, `(_, value) = tuple`).

## Identifier-typed variable names

When a variable holds a value object whose **type** ends in `Identifier` (e.g. `RecipeIdentifier`, `OwnerIdentifier`, `ShoppingListIdentifier`), the **variable name** drops the `Identifier` suffix:

```csharp
// ❌ FORBIDDEN — variable name parrots the type
RecipeIdentifier recipeIdentifier = …;
OwnerIdentifier ownerIdentifier = …;
public void AssignRecipe(RecipeIdentifier recipeIdentifier, …) { }

// ✅ REQUIRED — variable name is the domain noun
RecipeIdentifier recipe = …;
OwnerIdentifier owner = …;
public void AssignRecipe(RecipeIdentifier recipe, …) { }
```

When the surrounding code already has a variable called `recipe` (the aggregate or DTO), use `recipeRef` for the identifier — never `recipeId` / `recipeIdentifier`:

```csharp
public void Cook(Recipe recipe, RecipeIdentifier recipeRef) { … }
```

The TYPE name `RecipeIdentifier` is mandated by the rule above; only the variable/parameter name shifts.

## API request types — no `Request` suffix 🔒

> 🔒 Enforced by `NoApiRequestType_HasRequestSuffixOrInfix`.

API request DTOs in `*.Api/Requests/` and their FluentValidation
validators in `*.Api/Requests/Validator/` carry **no `Request` suffix or
infix**. The `Requests` namespace already conveys "this is an API
request DTO"; repeating it on every type name is noise.

```csharp
// ❌ FORBIDDEN
public sealed record ImportRecipeRequest(string Url);
public sealed class ImportRecipeRequestValidator : AbstractValidator<ImportRecipeRequest> { … }

// ✅ REQUIRED
public sealed record ImportRecipe(string Url);
public sealed class ImportRecipeValidator : AbstractValidator<ImportRecipe> { … }
```

**Call-site qualification by location:**

| Code lives in | Qualification | Example |
|---|---|---|
| `*.Api/{Module}Endpoints.cs` | `using Requests = SmartSolutionsLab.Yumney.{Module}.Api.Requests;` then `Requests.X` | `Requests.ImportRecipe request, IValidator<Requests.ImportRecipe> validator` |
| `*.Api/Requests/` (request types themselves) | unqualified — same namespace | `List<SaveRecipeIngredient> Ingredients` |
| `*.Api/Requests/Validator/` | unqualified — sibling namespace, no ambiguity | `AbstractValidator<SaveRecipe>` |
| `*.Api.Tests/Requests/...` | partial qualifier `Api.Requests.X` resolved via parent-namespace lookup | `var request = new Api.Requests.ImportRecipe(...);` |

**Why the test files use `Api.Requests.X` instead of the alias:** the test
class's containing namespace ends in `Requests` (`SmartSolutionsLab.Yumney.{Module}.Api.Tests.Requests`),
so a `using Requests = ...Api.Requests;` alias would shadow the local
namespace and the compiler would refuse to resolve type members. The
partial qualifier `Api.Requests.X` resolves cleanly via the parent
namespace `SmartSolutionsLab.Yumney.{Module}.Api`.


## Code Style

- `.editorconfig` + `dotnet format` + StyleCop.Analyzers
- File-scoped namespaces
- Max 140 chars per line

### Braces – ALWAYS required, except short guard clauses

`for`, `foreach`, `while`, `using`, `lock` — **always require braces**, no exceptions.

`if` — braces required, **except** single-line guard clauses that exit immediately:

```csharp
// ✅ ALLOWED – short guard clause on one line, exits immediately
if (plan is null) return this;
if (!IsValid) throw new InvalidOperationException();
if (items.Count == 0) continue;
if (IsExtendedMode) return this;

// ✅ REQUIRED – braces on if with body logic
if (servings.HasValue)
{
    Servings = servings.Value;
}

// ❌ FORBIDDEN – multi-statement or non-exit without braces
if (condition)
    DoSomething();

// ❌ FORBIDDEN – foreach/for without braces
foreach (var item in items)
    item.Check();

// ✅ REQUIRED
foreach (var item in items)
{
    item.Check();
}
```

### Type declarations – `var` vs explicit type

`var` is allowed when the type is apparent from the right-hand side.
**Explicit type is REQUIRED for collection initializations with `[]`:**

```csharp
// ❌ FORBIDDEN – var with collection expression, type is hidden
var items = new[] { "a", "b" };
var slots = new List<MealSlot>();
var tags = new[] { tag1, tag2 };

// ✅ REQUIRED – explicit type with [] collection expressions
List<MealSlot> slots = [];
List<string> items = ["a", "b"];
Dictionary<string, int> counts = [];

// ✅ ALLOWED – var when type is apparent from right-hand side
var plan = WeeklyPlan.Create(owner, week);
var result = await handler.HandleAsync(command);
var slot = FindSlot(day, mealType);
```


## DTO ↔ Domain Mapping

Mappings between domain types and DTOs (and between DTOs and commands)
are centralised in **extension method classes**, never inlined inside
handlers, repositories, or endpoints. Each aggregate root gets one
mapper file.

### File location and naming

Mapping extension classes live in `*.Application/DTOs/` and are named `{Aggregate}MappingExtensions.cs`. Read-model-row → DTO mappings, when the EF entity lives in Infrastructure, sit alongside that entity in `*.Infrastructure/Persistence/ReadModel/`.

API request → command conversion does NOT use extension methods. Use the `Deconstruct` / `ToValueObjects()` pattern documented under "Request DTO → Value Object Conversion" — endpoints destructure the request and construct the command inline.

### Canonical signatures

```csharp
// Single — domain entity / aggregate to DTO
public static RecipeDto ToDto(this Recipe recipe);

// Collection — IEnumerable<TSource> to IReadOnlyList<TDto>
public static IReadOnlyList<RecipeDto> ToDtos(this IEnumerable<Recipe> recipes);

// Multiple DTO shapes for the same source — distinct method names
public static RecipeDetailDto ToDetailDto(this Recipe recipe, bool isFavorite);
public static RecipeSummaryDto ToSummaryDto(this Recipe recipe);
```

The collection method always returns `IReadOnlyList<TDto>` (not `IEnumerable`) — the consumer almost always wants a materialised list, and exposing `IEnumerable` invites repeat enumeration. Single-method calls inside `Select` are preferred over the collection method when the surrounding LINQ pipeline already materialises:

```csharp
// ✅ inside a LINQ chain
var dtos = recipes.Where(recipe => recipe.IsActive).Select(recipe => recipe.ToDto()).ToList();

// ✅ direct collection mapping
var dtos = recipes.ToDtos();
```

### What goes in a mapping extension vs handler logic

Mapping extensions contain **only** field-to-field projection plus pure transforms (string trimming, enum conversion, value-object unwrap). Anything that needs collaborators (a repository read, a `currentUser`, a `timeProvider`) stays in the handler — that's not mapping, it's orchestration.

```csharp
// ✅ Pure mapping — belongs in extension
public static RecipeDto ToDto(this Recipe recipe) =>
    new(recipe.Id.Value, recipe.Title.Value, recipe.Servings?.Value);

// ❌ Not pure — must NOT live in extension method
public static RecipeDetailDto ToDetailDto(this Recipe recipe, IFavoriteRepository favorites) { … }
```

Pass extra primitive context as a parameter when needed (`isFavorite`, `category`), don't inject services.

### No inline `new …Dto(...)` in handlers, endpoints, or repositories 🔒

> 🔒 Enforced by `NoSourceFile_ProjectsInlineDtoInsideLinqSelect`.

```csharp
// ❌ FORBIDDEN — inline projection
return recipes.Select(recipe => new RecipeDto(recipe.Id.Value, recipe.Title.Value, …)).ToList();

// ✅ REQUIRED — through an extension method
return recipes.Select(recipe => recipe.ToDto()).ToList();
// or
return recipes.ToDtos();
```

The single allowed exception is when the constructor call is the one statement in the mapper itself (the extension method body is the projection).

## Repository Query Plumbing — Apply* Extensions

Repositories that build paged read queries with **filter / search / sort**
keep the query plumbing in dedicated `*Extensions` static classes, one per
concern, sitting next to the repository in the same `Persistence/` folder.
The repository is left as a one-liner orchestrator.

### One concern → one file → one extension class

```
src/Yumney.{Module}.Infrastructure/Persistence/
├── {Aggregate}Repository.cs
├── FilterExtensions.cs       // ApplyFilter + per-axis ApplyTags / ApplyDifficulty / ...
├── SearchExtensions.cs       // ApplySearch
└── SortingExtensions.cs      // ApplySorting
```

### Multiple methods on one receiver → C# 14 `extension(T)` block

When a class hosts more than one `Apply*` instance-style method with the
same receiver type, group them inside an `extension(IQueryable<T> query)`
block so the receiver is declared once.

```csharp
// ✅ Multiple Apply* on the same receiver
public static class FilterExtensions
{
    extension(IQueryable<Recipe> query)
    {
        public IQueryable<Recipe> ApplyTags(IReadOnlyList<RecipeTag>? tags) { ... }
        public IQueryable<Recipe> ApplyDifficulty(Difficulty? difficulty) { ... }
        public IQueryable<Recipe> ApplyFavoritesOnly(bool? favoritesOnly, ...) { ... }

        public IQueryable<Recipe> ApplyFilter(RecipeFilter? filter, ...)
        {
            if (filter is null || filter.IsEmpty) return query;
            var (tags, difficulty, maxPrepTime, maxCookTime, favoritesOnly) = filter;
            return query
                .ApplyDifficulty(difficulty)
                .ApplyMaxPrepTime(maxPrepTime)
                .ApplyCookingTime(maxCookTime)
                .ApplyTags(tags)
                .ApplyFavoritesOnly(favoritesOnly, ...);
        }
    }
}
```

### Single method → classic `this T receiver` form

```csharp
// ✅ One Apply* on the receiver
public static class SearchExtensions
{
    public static IQueryable<Recipe> ApplySearch(this IQueryable<Recipe> query, SearchTerm? search)
    {
        if (search is null) return query;
        var pattern = $"%{search.Value}%";
        return query.Where(recipe => EF.Functions.ILike(recipe.Title, pattern) || ...);
    }
}
```

### Per-axis methods early-return when inactive

Each `Apply*` checks the inactive case (null, empty, `!= true`) and returns
the query unchanged. The orchestrator never has to know which axes are set.

```csharp
public IQueryable<Recipe> ApplyDifficulty(Difficulty? difficulty)
{
    if (difficulty is null) return query;
    return query.Where(recipe => recipe.Difficulty == difficulty);
}
```

### Cross-cutting subqueries are passed in, not embedded

When an axis needs to reach into another DbSet (e.g. favorites), the
repository builds the subquery and **passes it as a parameter**. The
extension class stays free of `DbContext` and stays unit-testable.

```csharp
// ❌ FORBIDDEN — extension class reaches into DbContext
public static IQueryable<Recipe> ApplyFavoritesOnly(this IQueryable<Recipe> query, bool? on, RecipesDbContext context) { ... }

// ✅ REQUIRED — repository owns the subquery, passes it in
private IQueryable<RecipeIdentifier> GetFavoriteRecipeIdsOfUserQuery(OwnerIdentifier owner) =>
    context.RecipeFavorites.Where(favorite => favorite.Owner == owner).Select(favorite => favorite.Recipe);

// in repository:
query = query
    .ApplySearch(search)
    .ApplyFilter(filter, GetFavoriteRecipeIdsOfUserQuery(owner))
    .ApplySorting(sorting);
```

### Rules of thumb

- Don't extract until there's at least one of: (a) a switch over `SortingOptions`, (b) a multi-axis filter VO, or (c) a search predicate beyond a single inline `Where`. Trivial single-axis sorts (`OrderByDescending(x => x.OccurredAt)`) stay inline.
- The orchestrator (`ApplyFilter` / `ApplySorting`) returns `IQueryable<T>` so it composes with the rest of the chain.
- Per-axis methods are named for the **field**, not the verb (`ApplyTags`, not `ApplyTagFilter`).
- The orchestrator deconstructs the filter VO via record `Deconstruct` and forwards each piece to the matching `Apply*`.

## Error Handling

### Result Pattern for expected errors

```csharp
public async Task<Result<ExtractedRecipeDto>> Handle(ImportRecipeCommand cmd)
{
    var (url, userId) = cmd;
    if (await recipes.ExistsWithUrl(url, userId))
        return Errors.Recipe.AlreadyImported;
    // ...
}
```

`Result` and `Result<T>` are C# union types (`Yumney.Shared.Outcomes`):
`union Result<T>(T, ApiError)` and `union Result(Success, ApiError)`. A value
and an `ApiError` convert implicitly, so there are no `Success(...)` / `Failure(...)`
factories — return the case itself. There is no `IsSuccess` / `IsFailure` /
`Error` and no typed `Value` — consumers match on the case:

```csharp
return recipe;                          // Result<RecipeDto>: the value
return Errors.Recipe.NotFound;          // either result: the ApiError
return Result.Ok;                       // Result without a value
return Task.FromResult<Result<ScrapedContent>>(content);   // name the result type where nothing else does
```

```csharp
// ✅ REQUIRED — match the success case, pass the failure on
var scrapeResult = await scraper.ScrapeAsync(url, cancellationToken);
if (scrapeResult is not ScrapedContent content) return scrapeResult.AsError();

// ✅ only the failure matters
if (result is ApiError error) return Results.Problem(error);

// ✅ both cases — the compiler checks the switch is exhaustive
return result switch
{
    RecipeDto recipe => recipe.Title,
    ApiError error => error.Message,
};

// ❌ FORBIDDEN — the union's own Value is an untyped object?
var content = (ScrapedContent)scrapeResult.Value!;
```

In tests, `result.ShouldSucceed()` returns the value and `result.ShouldFail()`
the error (`tests/Shared/ResultAssertions.cs`, compiled into every test project):

```csharp
result.ShouldSucceed().Title.Should().Be("Pasta Carbonara");
result.ShouldFail().Should().Be(ImportRecipeErrors.NoRecipeFound);
```

### Exceptions only for unexpected errors
- GuardException → 400 Bad Request (via Global Exception Handler)
- BusinessRuleValidationException → 422 Unprocessable Entity
- Custom domain exceptions: `RecipeNotFoundException`, `ExtractionFailedException`
- Global Exception Handler catches unhandled exceptions → 500

### Logging (Serilog)

```csharp
// ✅ Structured properties
_logger.LogInformation("Recipe {RecipeId} imported from {SourceUrl}", id, url);

// ❌ String interpolation
_logger.LogInformation($"Recipe {id} imported from {url}");
```

- Correct log levels: Debug/Information/Warning/Error/Fatal
- Correlation-ID in all entries
- NEVER log sensitive data

## API Design

- RESTful, resource-oriented
- Versioned: `/api/v1/recipes`
- JSON with camelCase properties
- OpenAPI documented, Scalar UI for dev
- RFC 7807 Problem Details for errors
- Pagination: `?page=1&pageSize=20`
- Plural resources: `/recipes`, `/shopping-lists`
- Kebab-case paths
- No verbs in URLs

### HTTP Status Codes

| Action | Success | Error |
|--------|---------|-------|
| GET list | 200 | - |
| GET single | 200 | 404 |
| POST create | 201 + Location | 400 / 409 |
| PUT update | 200 | 400 / 404 |
| DELETE | 204 | 404 |
| Validation | - | 422 |

### Endpoint Code Organization

Endpoints use **local static functions** colocated with their route mapping inside the `Map*Endpoints` method. Each route definition is immediately followed by its handler function.

```csharp
// ✅ REQUIRED — local function colocated with route
public static IEndpointRouteBuilder MapRecipesEndpoints(this IEndpointRouteBuilder app)
{
    var group = app.MapGroup("/recipes");

    group.MapPost("/", SaveRecipe)
        .WithName("SaveRecipe")
        .WithTags("Recipes")
        .Produces<SavedRecipeDto>(StatusCodes.Status201Created);

    static async Task<IResult> SaveRecipe(
        Requests.SaveRecipe request,
        IValidator<Requests.SaveRecipe> validator,
        ICommandHandler<SaveRecipeCommand, Result<SavedRecipeDto>> handler,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (validation.HasFailed()) return validation.ToValidationProblem();

        var (title, ingredients, steps, description, servings, timing, difficulty, imageUrl) = request;
        var command = new SaveRecipeCommand(title, ingredients, steps, description, servings, timing, difficulty, imageUrl);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.ToCreated(recipe => $"/api/v1/recipes/{recipe.Identifier}");
    }

    // next route + handler ...

    return app;
}
```

```csharp
// ❌ FORBIDDEN — separate private static methods at class level
public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
{
    app.MapPost("/", SaveAsync); // handler defined far away
    return app;
}
private static async Task<IResult> SaveAsync(...) { ... } // disconnected from route
```

### Result → HTTP Response Mapping

Handler results are mapped with the helpers in `Yumney.Shared.Web/ResultExtensions.cs`. Never match on the result's cases by hand in an endpoint, and never build a problem response from `ApiError` fields: the helpers add the `code` and `traceId` extensions that clients rely on.

| Success response | Helper |
|---|---|
| 200 OK | `result.ToOk()` |
| 201 Created | `result.ToCreated(recipe => $"/api/v1/recipes/{recipe.Identifier}")` or, for a constant URI, `result.ToCreated("/api/v1/users/me")` |
| 204 No Content | `result.ToNoContent()` |
| anything else | `result.ToResult(export => Results.Text(export, MediaTypes.TextPlain))` |
| problem from an `ApiError` | `Results.Problem(error)` |

```csharp
// ❌ FORBIDDEN — drops the code / traceId extensions
return Results.Problem(error.Message, statusCode: error.HttpStatusCode);

// ✅ REQUIRED
return result.ToCreated(recipe => $"/api/v1/recipes/{recipe.Identifier}");
return Results.Problem(error);
```

### Request DTO → Value Object Conversion

Request records with **different arity** after VO conversion add a custom `Deconstruct` method that returns value objects directly. Endpoints destructure with `var (...) = request;`.

```csharp
// ✅ Deconstruct — when arity differs (e.g., PrepTime + CookTime → Timing)
public sealed record SaveRecipe(string Title, ..., int? PrepTimeMinutes, int? CookTimeMinutes, ...)
{
    public void Deconstruct(out RecipeTitle title, ..., out TimingInfo? timing, ...)
    {
        title = RecipeTitle.From(Title);
        timing = TimingInfo.FromNullable(
            PreparationTime.FromNullable(PrepTimeMinutes),
            CookingTime.FromNullable(CookTimeMinutes));
    }
}

// In endpoint:
var (title, ingredients, steps, description, servings, timing, difficulty, imageUrl) = request;
```

Request records with **same arity** (no field merging) use `ToValueObjects()` to avoid ambiguity with the auto-generated `Deconstruct`.

```csharp
// ✅ ToValueObjects — when arity matches (same number of out params)
public sealed record RegisterUser(string Email, string Password, string DisplayName)
{
    public (Email Email, Password Password, DisplayName DisplayName) ToValueObjects() =>
        (Email.From(Email), Password.From(Password), DisplayName.From(DisplayName));
}

// In endpoint:
var (email, password, displayName) = request.ToValueObjects();
```

Request records that already use **domain types** (no VO conversion needed) use the auto-generated record `Deconstruct` directly.

```csharp
// ✅ Auto-generated Deconstruct — when request uses domain types
public sealed record AssignRecipe(DayOfWeek Day, Guid RecipeIdentifier, string RecipeTitle, MealType MealType);

// In endpoint:
var (day, recipeIdentifier, recipeTitle, mealType) = request;
```

Single-property requests keep `request.Property` access (C# doesn't support single-element destructuring).

