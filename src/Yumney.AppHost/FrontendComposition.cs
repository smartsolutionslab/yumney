using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;
using SmartSolutionsLab.Yumney.AppHost.Options;

namespace SmartSolutionsLab.Yumney.AppHost;

internal static class FrontendComposition
{
	private const string GatewayName = "yumney-gateway";
	private const string DevServerUrl = "http://localhost:4200";
	private const string GatewayProject = "../Yumney.Gateway/Yumney.Gateway.csproj";

	// Wires the frontend layer for `aspire run` (incl. E2E): four MFEs +
	// the Yumney.Gateway project. Sets the MCP public-URL env var so
	// in-browser OIDC discovery hits the gateway origin even though YARP
	// rewrites the Host header.
	public static IDistributedApplicationBuilder AddRunModeFrontend(
		this IDistributedApplicationBuilder builder,
		AppHostOptions options,
		IResourceBuilder<DotnetProjectResource> recipesApi,
		IResourceBuilder<DotnetProjectResource> shoppingApi,
		IResourceBuilder<DotnetProjectResource> usersApi,
		IResourceBuilder<DotnetProjectResource> mealplanApi,
		IResourceBuilder<DotnetProjectResource> mcpServer,
		IResourceBuilder<KeycloakResource> keycloak,
		IResourceBuilder<RedisResource> redis)
	{
		var shell = AddMfes(builder, options);

		var gateway = builder.AddDotnetProject(GatewayName, GatewayProject)
			.WithHttpEndpoint(port: AppHostExtensions.GatewayPort)
			.WithReference(recipesApi)
			.WithReference(shoppingApi)
			.WithReference(usersApi)
			.WithReference(mealplanApi)
			.WithReference(mcpServer)
			.WithReference(shell)
			.WithReference(keycloak)
			.WithReference(redis)
			.WaitFor(keycloak)
			.WaitFor(redis)
			.WithLocalDevelopmentAccess(options)
			.WithApiDocsRoutes(recipesApi, shoppingApi, usersApi, mealplanApi);

		// MCP's OAuth challenge advertises the public discovery URL via
		// resource_metadata. Without this env var it would build the URL
		// from the inbound request's Host header — which YARP rewrites to
		// the MCP container's internal DNS name, so Claude/ChatGPT can't
		// reach it.
		mcpServer.WithEnvironment("McpServer__PublicUrl", ReferenceExpression.Create($"{gateway.GetEndpoint("http")}/mcp"));

		return builder;
	}

	// Wires the frontend layer for publish mode (Azure Container Apps): a
	// Dockerfile-built static-site container + the same Yumney.Gateway
	// project as in run mode.
	public static IDistributedApplicationBuilder AddPublishModeFrontend(
		this IDistributedApplicationBuilder builder,
		IResourceBuilder<DotnetProjectResource> recipesApi,
		IResourceBuilder<DotnetProjectResource> shoppingApi,
		IResourceBuilder<DotnetProjectResource> usersApi,
		IResourceBuilder<DotnetProjectResource> mealplanApi,
		IResourceBuilder<DotnetProjectResource> mcpServer,
		IResourceBuilder<KeycloakResource> keycloak,
		IResourceBuilder<RedisResource> redis)
	{
		var frontend = builder
			.AddDockerfile("yumney-frontend", "../../client", "docker/Dockerfile")
			.WithHttpEndpoint(targetPort: 80);

		// The routes live in the gateway's appsettings.json, shared with run mode.
		var gateway = builder.AddDotnetProject(GatewayName, GatewayProject)
			.WithHttpEndpoint()
			.WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
			.WithEnvironment("ReverseProxy__Clusters__shell__Destinations__primary__Address", frontend.GetEndpoint("http"))
			.WithReference(recipesApi)
			.WithReference(shoppingApi)
			.WithReference(usersApi)
			.WithReference(mealplanApi)
			.WithReference(mcpServer)
			.WithReference(keycloak)
			.WithReference(redis)
			.WithExternalHttpEndpoints()
			.WithHttpProbe(ProbeType.Liveness, "/alive", initialDelaySeconds: 10, periodSeconds: 30, timeoutSeconds: 3, endpointName: "http");
		gateway.PublishAsScaledContainerApp(min: 1, max: 5, concurrentRequests: 100);

		// See run-mode comment in AddRunModeFrontend. In publish mode the
		// gateway endpoint resolves to the externally-published Container
		// Apps URL, so MCP's OAuth discovery advertises a URL Claude can
		// actually fetch.
		mcpServer.WithEnvironment("McpServer__PublicUrl", ReferenceExpression.Create($"{gateway.GetEndpoint("http")}/mcp"));

		frontend.PublishAsScaledContainerApp(min: 1, max: 5, concurrentRequests: 100);

		return builder;
	}

	// Set here rather than in the gateway's appsettings, so a published gateway
	// neither proxies Keycloak nor accepts calls from the local dev server.
	private static IResourceBuilder<DotnetProjectResource> WithLocalDevelopmentAccess(
		this IResourceBuilder<DotnetProjectResource> gateway,
		AppHostOptions options)
	{
		if (options.E2ETests) gateway.WithEnvironment("E2ETests", "true");

		return gateway
			.WithEnvironment("ASPNETCORE_ENVIRONMENT", gateway.ApplicationBuilder.Environment.EnvironmentName)
			.WithEnvironment("Session__AppUrl", DevServerUrl)
			.WithEnvironment("Cors__AllowedOrigins__0", DevServerUrl)
			.WithEnvironment("ReverseProxy__Routes__keycloak-route__ClusterId", "keycloak")
			.WithEnvironment("ReverseProxy__Routes__keycloak-route__Match__Path", "/realms/{**remainder}");
	}

	private static IResourceBuilder<JavaScriptAppResource> AddMfes(IDistributedApplicationBuilder builder, AppHostOptions options)
	{
		var addMfe = (string name, string script, int port) =>
#pragma warning disable ASPIREBROWSERLOGS001
			builder.AddJavaScriptApp(name, "../../client", script)
				.WithYarn()
				.WithEnvironment("NX_DAEMON", "false")
				.WithEnvironment("NX_ISOLATE_PLUGINS", "false")
				.WithHttpEndpoint(targetPort: port)
				.WithBrowserLogs();
#pragma warning restore ASPIREBROWSERLOGS001

		// E2E mode runs against a production build (`yarn build:all`
		// co-locates every MFE in `dist/apps/shell/browser`) so PWA tests
		// exercise the real shape.
		if (options.E2ETests)
		{
			return addMfe("shell", "serve:shell:dist", 4200);
		}

		var shell = addMfe("shell", "serve:shell", 4200);
		addMfe("recipes-mfe", "serve:recipes", 4201);
		addMfe("shopping-mfe", "serve:shopping", 4202);
		addMfe("account-mfe", "serve:account", 4203);
		return shell;
	}
}
