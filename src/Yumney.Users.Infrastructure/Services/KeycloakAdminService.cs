using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Users.Application.Commands;
using SmartSolutionsLab.Yumney.Users.Application.Interfaces;
using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;

namespace SmartSolutionsLab.Yumney.Users.Infrastructure.Services;

#pragma warning disable SA1311 // Static readonly fields should begin with upper-case letter (editorconfig requires camelCase for private fields)
#pragma warning disable SA1601
public sealed partial class KeycloakAdminService(
	HttpClient httpClient,
	IOptions<KeycloakOptions> options,
	ILogger<KeycloakAdminService> logger)
	: IKeycloakAdminService
{
	private static readonly JsonSerializerOptions jsonOptions = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	};

	private static readonly string[] verifyEmailActions = ["VERIFY_EMAIL"];

	public async Task<Result<KeycloakUserId>> CreateUserAsync(
		Email email,
		Password password,
		DisplayName displayName,
		CancellationToken cancellationToken = default)
	{
		using var activity = UsersDiagnostics.ActivitySource.StartActivity("keycloak.create_user");
		activity?.SetTag("keycloak.email", email.Value);

		var url = $"/admin/realms/{options.Value.Realm}/users";
		var content = JsonContent.Create(BuildUserPayload(email, password, displayName), options: jsonOptions);

		var sent = await SendAsync(
			HttpMethod.Post, url, content, "create_user", RegistrationErrors.IdentityProviderUnavailable, cancellationToken);
		if (sent is not HttpResponseMessage response)
		{
			activity?.SetStatus(ActivityStatusCode.Error, sent.AsError().Message);
			return sent.AsError();
		}

		var result = await HandleUserCreationResponseAsync(response, cancellationToken);
		var creationError = result.Value as ApiError;
		activity?.SetStatus(creationError is null ? ActivityStatusCode.Ok : ActivityStatusCode.Error, creationError?.Message);
		return result;
	}

	public async Task<Result<KeycloakUserId>> FindUserByEmailAsync(Email email, CancellationToken cancellationToken = default)
	{
		using var activity = UsersDiagnostics.ActivitySource.StartActivity("keycloak.find_user");
		activity?.SetTag("keycloak.email", email.Value);

		var encodedEmail = Uri.EscapeDataString(email.Value);
		var url = $"/admin/realms/{options.Value.Realm}/users?email={encodedEmail}&exact=true";

		var sent = await SendAsync(
			HttpMethod.Get, url, null, "search_users", VerificationErrors.IdentityProviderUnavailable, cancellationToken);
		if (sent is not HttpResponseMessage response)
		{
			activity?.SetStatus(ActivityStatusCode.Error, sent.AsError().Message);
			return sent.AsError();
		}

		if (!response.IsSuccessStatusCode)
		{
			LogSearchUsersFailed(response.StatusCode);
			activity?.SetStatus(ActivityStatusCode.Error, $"HTTP {response.StatusCode}");
			return VerificationErrors.IdentityProviderUnavailable;
		}

		var users = await response.Content.ReadFromJsonAsync<KeycloakUserRepresentation[]>(jsonOptions, cancellationToken);
		if (users is null || users.Length == 0)
		{
			activity?.SetStatus(ActivityStatusCode.Error, "User not found");
			return VerificationErrors.UserNotFound;
		}

		activity?.SetStatus(ActivityStatusCode.Ok);
		return KeycloakUserId.From(users[0].Id);
	}

	public async Task<Result> SendVerificationEmailAsync(KeycloakUserId keycloakUserId, CancellationToken cancellationToken = default)
	{
		using var activity = UsersDiagnostics.ActivitySource.StartActivity("keycloak.send_verification_email");

		var url = $"/admin/realms/{options.Value.Realm}/users/{keycloakUserId.Value}/execute-actions-email";
		var content = JsonContent.Create(verifyEmailActions, options: jsonOptions);

		var sent = await SendAsync(
			HttpMethod.Put, url, content, "send_verification", VerificationErrors.IdentityProviderUnavailable, cancellationToken);
		if (sent is not HttpResponseMessage response)
		{
			activity?.SetStatus(ActivityStatusCode.Error, sent.AsError().Message);
			return sent.AsError();
		}

		if (!response.IsSuccessStatusCode)
		{
			var body = await response.Content.ReadAsStringAsync(cancellationToken);
			activity?.SetStatus(ActivityStatusCode.Error, $"HTTP {response.StatusCode}");
			LogSendVerificationFailed(response.StatusCode, body);
			return VerificationErrors.SendFailed;
		}

		activity?.SetStatus(ActivityStatusCode.Ok);
		return Result.Ok;
	}

	private static object BuildUserPayload(Email email, Password password, DisplayName displayName)
	{
		return new
		{
			username = email.Value,
			email = email.Value,
			enabled = true,
			emailVerified = false,
			firstName = displayName.Value,
			requiredActions = verifyEmailActions,
			credentials = new[]
			{
				new { type = "password", value = password.Value, temporary = false },
			},
		};
	}

	private async Task<Result<HttpResponseMessage>> SendAsync(
		HttpMethod method,
		string url,
		HttpContent? content,
		string operation,
		ApiError transportFailureError,
		CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(method, url) { Content = content };

		try
		{
			return await httpClient.SendAsync(request, cancellationToken);
		}
		catch (KeycloakTokenUnavailableException)
		{
			return transportFailureError;
		}
		catch (HttpRequestException ex)
		{
			LogTransportError(ex, operation);
			return transportFailureError;
		}
	}

	private async Task<Result<KeycloakUserId>> HandleUserCreationResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
	{
		if (response.StatusCode == HttpStatusCode.Conflict) return RegistrationErrors.EmailAlreadyExists;

		if (!response.IsSuccessStatusCode)
		{
			var body = await response.Content.ReadAsStringAsync(cancellationToken);
			LogCreateUserFailed(response.StatusCode, body);
			return RegistrationErrors.UserCreationFailed;
		}

		return ExtractKeycloakUserId(response);
	}

	private Result<KeycloakUserId> ExtractKeycloakUserId(HttpResponseMessage response)
	{
		var locationHeader = response.Headers.Location?.ToString();
		if (!locationHeader.HasValue())
		{
			LogMissingLocationHeader();
			return RegistrationErrors.UserCreationFailed;
		}

		var keycloakUserIdString = locationHeader!.Split('/').LastOrDefault();
		if (!keycloakUserIdString.HasValue())
		{
			LogMalformedLocationHeader(locationHeader);
			return RegistrationErrors.UserCreationFailed;
		}

		return KeycloakUserId.From(keycloakUserIdString!);
	}

	private sealed record KeycloakUserRepresentation(
		[property: JsonPropertyName("id")] string Id,
		[property: JsonPropertyName("email")] string Email);

	[LoggerMessage(Level = LogLevel.Error, Message = "Failed to search Keycloak users. Status: {StatusCode}")]
	private partial void LogSearchUsersFailed(HttpStatusCode statusCode);

	[LoggerMessage(Level = LogLevel.Error, Message = "Failed to send verification email. Status: {StatusCode}, Body: {Body}")]
	private partial void LogSendVerificationFailed(HttpStatusCode statusCode, string body);

	[LoggerMessage(Level = LogLevel.Error, Message = "Keycloak HTTP transport error during {Operation}")]
	private partial void LogTransportError(Exception ex, string operation);

	[LoggerMessage(Level = LogLevel.Error, Message = "Failed to create Keycloak user. Status: {StatusCode}, Body: {Body}")]
	private partial void LogCreateUserFailed(HttpStatusCode statusCode, string body);

	[LoggerMessage(Level = LogLevel.Error, Message = "Keycloak did not return a Location header after user creation")]
	private partial void LogMissingLocationHeader();

	[LoggerMessage(Level = LogLevel.Error, Message = "Malformed Location header: {LocationHeader}")]
	private partial void LogMalformedLocationHeader(string locationHeader);
}
