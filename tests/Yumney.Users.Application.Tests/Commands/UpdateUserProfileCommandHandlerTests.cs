using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Users.Application.Commands;
using SmartSolutionsLab.Yumney.Users.Application.Commands.Handlers;
using SmartSolutionsLab.Yumney.Users.Application.DTOs;
using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;
using Xunit;

namespace SmartSolutionsLab.Yumney.Users.Application.Tests.Commands;

public class UpdateUserProfileCommandHandlerTests
{
	private readonly IAppUserProfileRepository profiles = Substitute.For<IAppUserProfileRepository>();
	private readonly IUsersUnitOfWork unitOfWork = Substitute.For<IUsersUnitOfWork>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly UpdateUserProfileCommandHandler handler;

	public UpdateUserProfileCommandHandlerTests()
	{
		currentUser.UserId.Returns("kc-user-123");
		currentUser.Email.Returns("test@example.com");
		unitOfWork.Profiles.Returns(profiles);
		handler = new UpdateUserProfileCommandHandler(unitOfWork, currentUser);
	}

	[Fact]
	public async Task HandleAsync_UpdatesDefaultServings()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(defaultServings: 6));

		result.ShouldSucceed().DefaultServings.Should().Be(6);
		await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_UpdatesDietaryType()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(dietaryType: "vegetarian"));

		result.ShouldSucceed().DietaryProfile.DietaryType.Should().Be("vegetarian");
	}

	[Fact]
	public async Task HandleAsync_UpdatesRestrictions()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(restrictions: ["gluten-free", "nut-allergy"]));

		result.ShouldSucceed().DietaryProfile.Restrictions.Should().BeEquivalentTo(["gluten-free", "nut-allergy"]);
	}

	[Fact]
	public async Task HandleAsync_UpdatesWeeklyBalanceGoals()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(minVeggieMeals: 3, maxRedMeatMeals: 2));

		result.ShouldSucceed().DietaryProfile.MinVeggieMeals.Should().Be(3);
		result.ShouldSucceed().DietaryProfile.MaxRedMeatMeals.Should().Be(2);
	}

	[Fact]
	public async Task HandleAsync_UpdatesCookingEffort()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(cookingEffort: "quick-weekdays"));

		result.ShouldSucceed().DietaryProfile.CookingEffort.Should().Be("quick-weekdays");
	}

	[Fact]
	public async Task HandleAsync_ReturnsMappedDto()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command());

		result.ShouldSucceed().DisplayName.Should().Be("Test User");
		result.ShouldSucceed().Email.Should().Be("test@example.com");
		result.ShouldSucceed().PreferredLanguage.Should().Be("en");
		result.ShouldSucceed().PreferredUnitSystem.Should().Be("metric");
	}

	[Fact]
	public async Task HandleAsync_UpdatesDisplayName()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(displayName: "Renamed"));

		result.ShouldSucceed().DisplayName.Should().Be("Renamed");
	}

	[Fact]
	public async Task HandleAsync_UpdatesPreferredLanguage()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(preferredLanguage: "de"));

		result.ShouldSucceed().PreferredLanguage.Should().Be("de");
	}

	[Fact]
	public async Task HandleAsync_UpdatesPreferredUnitSystem()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(preferredUnitSystem: "imperial"));

		result.ShouldSucceed().PreferredUnitSystem.Should().Be("imperial");
	}

	[Fact]
	public async Task HandleAsync_UpdatesTheme()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(theme: "dark"));

		result.ShouldSucceed().Theme.Should().Be("dark");
	}

	[Fact]
	public async Task HandleAsync_UpdatesVoiceSettings()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(
			voiceSettings: new VoiceSettingsDto(false, "fast", true)));

		result.ShouldSucceed().VoiceSettings.Enabled.Should().BeFalse();
		result.ShouldSucceed().VoiceSettings.Speed.Should().Be("fast");
		result.ShouldSucceed().VoiceSettings.AutoReadInCookMode.Should().BeTrue();
	}

	[Fact]
	public async Task HandleAsync_UpdatesNotificationPreferences()
	{
		CreateProfile();

		var result = await handler.HandleAsync(Command(
			notificationPreferences: new NotificationPreferencesDto(false, false)));

		result.ShouldSucceed().NotificationPreferences.TimerHapticFeedback.Should().BeFalse();
		result.ShouldSucceed().NotificationPreferences.TimerSoundAlerts.Should().BeFalse();
	}

	private static UpdateUserProfileCommand Command(
		string? displayName = null,
		string? preferredLanguage = null,
		string? preferredUnitSystem = null,
		int defaultServings = 4,
		string? theme = null,
		VoiceSettingsDto? voiceSettings = null,
		NotificationPreferencesDto? notificationPreferences = null,
		string? dietaryType = null,
		IReadOnlyList<string>? restrictions = null,
		int? minVeggieMeals = null,
		int? maxRedMeatMeals = null,
		string? cookingEffort = null) =>
		new(
			displayName is null ? null : DisplayName.From(displayName),
			preferredLanguage is null ? null : PreferredLanguage.From(preferredLanguage),
			preferredUnitSystem is null ? null : PreferredUnitSystem.From(preferredUnitSystem),
			DefaultServings.From(defaultServings),
			theme is null ? null : Theme.From(theme),
			voiceSettings is null ? null : new VoiceSettings(voiceSettings.Enabled, VoiceSpeed.From(voiceSettings.Speed), voiceSettings.AutoReadInCookMode),
			notificationPreferences is null ? null : new NotificationPreferences(notificationPreferences.TimerHapticFeedback, notificationPreferences.TimerSoundAlerts),
			DietaryProfile.From(
				dietaryType is null ? null : DietaryType.From(dietaryType),
				(restrictions ?? []).Select(DietaryRestriction.From).ToList(),
				WeeklyBalanceGoals.From(minVeggieMeals, maxRedMeatMeals),
				cookingEffort is null ? null : CookingEffortPreference.From(cookingEffort)));

	private AppUserProfile CreateProfile()
	{
		var profile = AppUserProfile.Create(
			KeycloakUserId.From("kc-user-123"),
			DisplayName.From("Test User"));

		profiles.GetByKeycloakUserIdAsync(Arg.Any<KeycloakUserId>(), Arg.Any<CancellationToken>())
			.Returns(profile);

		return profile;
	}
}
