using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace SmartSolutionsLab.Yumney.ServiceDefaults;

public static class Extensions
{
	extension(IHostApplicationBuilder builder)
	{
		public IHostApplicationBuilder AddServiceDefaults()
		{
			builder.ConfigureOpenTelemetry();
			builder.AddDefaultHealthChecks();
			builder.Services.AddServiceDiscovery();
			builder.Services.ConfigureHttpClientDefaults(http =>
			{
				http.AddStandardResilienceHandler();
				http.AddServiceDiscovery();
			});

			return builder;
		}

		public IHostApplicationBuilder ConfigureOpenTelemetry()
		{
			builder.Logging.AddOpenTelemetry(logging =>
			{
				logging.IncludeFormattedMessage = true;
				logging.IncludeScopes = true;
			});

			builder.Services.AddOpenTelemetry().WithMetrics(metrics =>
				{
					metrics.AddAspNetCoreInstrumentation()
						.AddHttpClientInstrumentation()
						.AddRuntimeInstrumentation()
						.AddMeter("Yumney.*");
				})
				.WithTracing(tracing =>
				{
					tracing.AddSource(builder.Environment.ApplicationName)
						.AddSource("Yumney.*")
						.AddSource("Microsoft.EntityFrameworkCore")
						.AddAspNetCoreInstrumentation()
						.AddHttpClientInstrumentation();
				});

			builder.AddOpenTelemetryExporters();

			return builder;
		}

		public IHostApplicationBuilder AddDefaultHealthChecks()
		{
			builder.Services.AddHealthChecks()
				.AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

			return builder;
		}
	}

	public static WebApplication MapDefaultEndpoints(this WebApplication app)
	{
		app.MapHealthChecks("/health");
		app.MapHealthChecks("/alive", new HealthCheckOptions
		{
			Predicate = r => r.Tags.Contains("live"),
		});

		// Readiness probe — runs only the checks that exercise real
		// dependencies a request needs (DbContext, Redis), so a load balancer
		// can hold off traffic until the host can actually serve it.
		// Liveness ("/alive") is intentionally minimal; restarting on a
		// downed dependency would just cycle the host without recovering.
		app.MapHealthChecks("/ready", new HealthCheckOptions
		{
			Predicate = r => r.Tags.Contains("ready"),
		});

		return app;
	}

	private static IHostApplicationBuilder AddOpenTelemetryExporters(this IHostApplicationBuilder builder)
	{
		var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

		if (useOtlpExporter)
		{
			builder.Services
				.AddOpenTelemetry()
				.UseOtlpExporter();
		}

		return builder;
	}
}
