using Aspire.Hosting.Dotnet;

namespace SmartSolutionsLab.Yumney.AppHost;

// Run mode only: exposes each module's Scalar UI and OpenAPI document through
// the gateway under /api-docs/{module}/. Keycloak answers the OAuth token
// request with CORS headers only for the gateway origin, so Scalar's
// "Authorize" flow fails when the UI is opened on a module's own random port.
// The routes are injected as environment variables, not appsettings, so they
// never exist in a published gateway.
internal static class ApiDocsRoutes
{
	private const string ApiSuffix = "-api";

	private static readonly string[] DocumentedSegments = ["scalar", "openapi"];

	public static string ScalarUrl(string apiResourceName) =>
		$"http://localhost:{AppHostExtensions.GatewayPort}{PathPrefix(apiResourceName)}/scalar/v1";

	public static IResourceBuilder<DotnetProjectResource> WithApiDocsRoutes(
		this IResourceBuilder<DotnetProjectResource> gateway,
		params IResourceBuilder<DotnetProjectResource>[] apis)
	{
		foreach (var api in apis)
		{
			var apiResourceName = api.Resource.Name;
			foreach (var segment in DocumentedSegments)
			{
				var route = $"ReverseProxy__Routes__{apiResourceName}-docs-{segment}";
				gateway
					.WithEnvironment($"{route}__ClusterId", apiResourceName)
					.WithEnvironment($"{route}__Match__Path", $"{PathPrefix(apiResourceName)}/{segment}/{{**remainder}}")
					.WithEnvironment($"{route}__Transforms__0__PathRemovePrefix", PathPrefix(apiResourceName));
			}
		}

		return gateway;
	}

	private static string PathPrefix(string apiResourceName)
	{
		var module = apiResourceName.EndsWith(ApiSuffix, StringComparison.Ordinal)
			? apiResourceName[..^ApiSuffix.Length]
			: apiResourceName;
		return $"/api-docs/{module}";
	}
}
