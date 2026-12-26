using Aspire.Hosting.Azure;
using SmartSolutionsLab.Yumney.AppHost;
using SmartSolutionsLab.Yumney.AppHost.Options;

var builder = DistributedApplication.CreateBuilder(args);
var isRunMode = builder.ExecutionContext.IsRunMode;
var options = AppHostOptions.FromConfiguration(builder.Configuration);

if (builder.ExecutionContext.IsPublishMode)
{
	builder.AddAzureContainerAppEnvironment("cae");
}

var postgresUser = builder.AddParameter("PostgresUser");
var postgresPassword = builder.AddParameter("PostgresPassword", secret: true);
var keycloakPassword = builder.AddParameter("KeycloakPassword", secret: true);
var messagingPassword = builder.AddParameter("MessagingPassword", secret: true);
var redisPassword = builder.AddParameter("RedisPassword", secret: true);

// Run mode: default matches the literal in Realms/yumney-realm.json so the dev
// stack works out of the box. Publish mode: no default — value must be supplied
// via Container App secret backed by Key Vault.
var yumneyApiClientSecret = isRunMode
	? builder.AddParameter("YumneyApiClientSecret", "dev-only-keycloak-client-secret", secret: true)
	: builder.AddParameter("YumneyApiClientSecret", secret: true);

IResourceBuilder<IResourceWithConnectionString> recipesDb, shoppingDb, usersDb, mealplanDb, keycloakDb;
IResourceBuilder<AzurePostgresFlexibleServerResource> azurePostgres;

if (!options.DatabaseOnly)
{
	var postgres = builder.AddAzurePostgresFlexibleServer("postgres")
		.WithPasswordAuthentication(userName: postgresUser, password: postgresPassword)
		.RunAsContainer(pg =>
		{
			pg.WithImageTag("17-alpine");
			if (!options.E2ETests)
			{
				pg.WithDataVolume();
				pg.WithLifetime(ContainerLifetime.Persistent);
				pg.WithPgAdmin();
			}
		});
	recipesDb = postgres.AddDatabase("recipesdb");
	shoppingDb = postgres.AddDatabase("shoppingdb");
	usersDb = postgres.AddDatabase("usersdb");
	mealplanDb = postgres.AddDatabase("mealplandb");
	keycloakDb = postgres.AddDatabase("keycloakdb");
	azurePostgres = postgres;
}
else
{
	var postgres = builder.AddPostgres("postgres");
	recipesDb = postgres.AddDatabase("recipesdb");
	shoppingDb = postgres.AddDatabase("shoppingdb");
	usersDb = postgres.AddDatabase("usersdb");
	mealplanDb = postgres.AddDatabase("mealplandb");
	keycloakDb = postgres.AddDatabase("keycloakdb");

	builder.Build().Run();
	return;
}

var migrationRunner = builder
	.AddDotnetProject("yumney-migrations", "../Yumney.MigrationRunner/Yumney.MigrationRunner.csproj")
	.WithReference(recipesDb)
	.WithReference(shoppingDb)
	.WithReference(usersDb)
	.WithReference(mealplanDb)
	.WaitFor(recipesDb)
	.WaitFor(shoppingDb)
	.WaitFor(usersDb)
	.WaitFor(mealplanDb);

// Dashboard-only operational entries (run mode): one resource per maintenance
// task. Each sits idle until the dev clicks Start in the dashboard. Skipped in
// publish mode — these would otherwise deploy as live Container Apps that run
// their reset env-flag on startup and drop the target module DB on every
// Azure deploy (observed 2026-05-22: mealplandb + shoppingdb wiped each run).
if (isRunMode)
{
	DashboardResetEntries.AddResetEntries(builder, recipesDb, shoppingDb, usersDb, mealplanDb);
}

// ── Infrastructure ── (persistent with data volumes for dev, ephemeral for E2E)
var redis = builder
	.AddRedis("redis", password: redisPassword)
	.WithImageTag("alpine");
var messaging = builder
	.AddRabbitMQ("messaging", password: messagingPassword)
	.WithImageTag("4-management-alpine")
	.WithManagementPlugin();

// Pinned so a new Aspire.Hosting.Keycloak default cannot move Keycloak under
// us. Since 26.8.2 the Admin REST API only accepts tokens carrying the
// kc-admin-api client scope: the realm and the deploy workflow give it to the
// yumney-api service account (registration, account deletion).
var keycloak = builder
	.AddKeycloak("keycloak", port: 8080, adminPassword: keycloakPassword)
	.WithImageTag("26.8.3");

// Aspire serves Keycloak over HTTPS with the developer certificate when one is
// trusted, which turns http://localhost:8080 into an HTTPS-only port. The
// frontends (client/**/app-config.json) and the E2E runs talk to Keycloak over
// plain HTTP, so keep it on HTTP locally; publish mode is unaffected.
if (isRunMode)
{
#pragma warning disable ASPIRECERTIFICATES001 // certificate APIs are experimental
	keycloak.WithoutHttpsCertificate();
#pragma warning restore ASPIRECERTIFICATES001
}

if (isRunMode && !options.E2ETests)
{
	redis.WithLifetime(ContainerLifetime.Persistent).WithDataVolume();
	messaging.WithLifetime(ContainerLifetime.Persistent).WithDataVolume();
	keycloak.WithLifetime(ContainerLifetime.Persistent).WithDataVolume();
}

keycloak.WithRealmImport("Realms");

if (isRunMode && !options.E2ETests)
{
	builder
		.AddContainer("mailpit", "axllent/mailpit", "v1.22")
		.WithHttpEndpoint(port: 8025, targetPort: 8025, name: "ui")
		.WithEndpoint(port: 1025, targetPort: 1025, name: "smtp")
		.WithLifetime(ContainerLifetime.Persistent);
}

if (!isRunMode)
{
	// The host comes from the Flexible Server's Bicep output, so a freshly
	// provisioned server is picked up without a separately maintained value.
	keycloak
		.WithEnvironment("KC_DB", "postgres")
		.WithEnvironment("KC_DB_URL_HOST", azurePostgres.Resource.HostName)
		.WithEnvironment("KC_DB_URL_DATABASE", "keycloakdb")
		.WithEnvironment("KC_DB_USERNAME", postgresUser)
		.WithEnvironment("KC_DB_PASSWORD", postgresPassword)
		.WithEnvironment("KC_DB_POOL_MAX_SIZE", "10")
		.WithEnvironment("KC_HTTP_ENABLED", "true")
		.WithEnvironment("KC_PROXY_HEADERS", "xforwarded")
		.WithEnvironment("KC_HOSTNAME_STRICT", "false")
		.WithEndpoint("http", endpoint => endpoint.IsExternal = true);

	// None of the three is set up as a cluster. Container Apps would otherwise
	// scale each to ten replicas: a second Redis or RabbitMQ holds its own data,
	// so sessions and events get lost, and a second Keycloak does not know the
	// logins in progress on the first.
	redis.PublishAsScaledContainerApp(min: 1, max: 1);
	messaging.PublishAsScaledContainerApp(min: 1, max: 1);
	keycloak.PublishAsScaledContainerApp(min: 1, max: 1);
}

var apiEnvironment = builder.Environment.EnvironmentName;

// SMTP for outbound app email. In dev the mailpit container exposes
// 1025 on the host so the users-api process (running on host) reaches
// it at `localhost:1025`. In publish mode a Container App secret
// supplies real production credentials. The Users module is the only
// consumer today (GDPR account-deletion confirmation, US-567).
var usersApi = builder
	.AddDotnetProject("users-api", "../Yumney.Users.Api/Yumney.Users.Api.csproj")
	.WithEnvironment("ASPNETCORE_ENVIRONMENT", apiEnvironment)
	.WithEnvironment("Keycloak__ClientSecret", yumneyApiClientSecret)
	.WithEnvironment("Smtp__Host", "localhost")
	.WithEnvironment("Smtp__Port", "1025")
	.WithEnvironment("Smtp__FromAddress", "noreply@yumney.local")
	.WithEnvironment("Smtp__FromDisplayName", "Yumney")
	.AsYumneyApi(options, usersDb, keycloak, redis, messaging, migrationRunner);

// Shared LLM resources registered once — Aspire's parameter / ollama
// collections refuse duplicate names, so each `WithLlmProvider` consumer
// gets the same handle here rather than creating its own.
var llm = builder.BuildLlmResources(options);

// Shopping needs the LLM for its item categorizer fallback; without it every
// item unknown to the static resolver silently lands in "Other".
var shoppingApi = builder
	.AddDotnetProject("shopping-api", "../Yumney.Shopping.Api/Yumney.Shopping.Api.csproj")
	.WithEnvironment("ASPNETCORE_ENVIRONMENT", apiEnvironment)
	.AsYumneyApi(options, shoppingDb, keycloak, redis, messaging, migrationRunner)
	.WithLlmProvider(llm)
	.WithReference(usersApi);

var recipesApi = builder
	.AddDotnetProject("recipes-api", "../Yumney.Recipes.Api/Yumney.Recipes.Api.csproj")
	.WithEnvironment("ASPNETCORE_ENVIRONMENT", apiEnvironment)
	.AsYumneyApi(options, recipesDb, keycloak, redis, messaging, migrationRunner)
	.WithLlmProvider(llm)
	.WithReference(shoppingApi)
	.WithReference(usersApi);
var mealplanApi = builder
	.AddDotnetProject("mealplan-api", "../Yumney.MealPlan.Api/Yumney.MealPlan.Api.csproj")
	.WithEnvironment("ASPNETCORE_ENVIRONMENT", apiEnvironment)
	.AsYumneyApi(options, mealplanDb, keycloak, redis, messaging, migrationRunner)
	.WithLlmProvider(llm)
	.WithReference(recipesApi)
	.WithReference(shoppingApi)
	.WithReference(usersApi);

// Reverse reference: chat tools in Recipes call mealplan-api for get_weekly_plan
// (and future planner tools). Cannot inline above because mealplanApi is
// declared after recipesApi.
recipesApi.WithReference(mealplanApi);

// Reverse reference: shopping-api's CreateShoppingListFromRecipes handler
// calls recipes-api over HTTP via HttpRecipeIngredientLookup. Without this
// reference Aspire doesn't register service discovery for "recipes-api" in
// the shopping host, so cross-module HTTP calls fall through to DNS for
// the literal hostname "recipes-api" and hit the 30s Polly timeout. Same
// recipesApi-declared-after-shoppingApi inline-impossibility as above.
shoppingApi.WithReference(recipesApi);

// minReplicas = 1 keeps APIs warm to avoid ACA cold-starts tripping the
// 10 s Polly timeout on cross-module calls. Migration runner stays at 0.
// Images are pushed to the ACR provisioned by AddAzureContainerAppEnvironment("cae");
// ACA pulls via the environment's managed identity — no registry credentials
// baked into the revisions.
recipesApi.PublishAsScaledContainerApp(min: 1, max: 10, concurrentRequests: 20);
shoppingApi.PublishAsScaledContainerApp(min: 1, max: 5, concurrentRequests: 50);
usersApi.PublishAsScaledContainerApp(min: 1, max: 3, concurrentRequests: 50);
mealplanApi.PublishAsScaledContainerApp(min: 1, max: 3, concurrentRequests: 50);

// Migration runner is a one-shot worker — Container Apps Job is the right
// resource type. Default trigger is Manual (default replica timeout 30 min);
// the workflow triggers it via `az containerapp job start` after aspire deploy
// finishes. Previously published as a regular Container App with min=0/max=1
// which left it dormant on every deploy and silently skipped migrations.
#pragma warning disable ASPIREAZURE002 // PublishAsAzureContainerAppJob is in preview but stable enough for our needs
migrationRunner.PublishAsAzureContainerAppJob();
#pragma warning restore ASPIREAZURE002

// MCP server: aggregates capability manifests, exposes /mcp + dashboard link.
var mcpServer = builder.AddDotnetProject("mcp-server", "../Yumney.Mcp.Server/Yumney.Mcp.Server.csproj")
	.WithEnvironment("ASPNETCORE_ENVIRONMENT", apiEnvironment)
	.WithReference(keycloak)
	.WithReference(redis)
	.WithReference(recipesApi)
	.WithReference(shoppingApi)
	.WithReference(mealplanApi)
	.WithUrl("/mcp", "MCP Endpoint");

// Same cold-start guard as the APIs, smaller cap (per-user, rarely concurrent).
mcpServer.PublishAsScaledContainerApp(min: 1, max: 3);
if (!isRunMode) mcpServer.WithHealthProbes();

if (isRunMode)
{
	builder.AddRunModeFrontend(options, recipesApi, shoppingApi, usersApi, mealplanApi, mcpServer, keycloak, redis);
}
else
{
	builder.AddPublishModeFrontend(recipesApi, shoppingApi, usersApi, mealplanApi, mcpServer, keycloak, redis);
}

builder.Build().Run();
