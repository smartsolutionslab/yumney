using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Application.Queries;
using SmartSolutionsLab.Yumney.Recipes.Application.Queries.Handlers;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Recipes.Domain.RecipeFavorite;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Common;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Application.Tests.Queries;

public class GetRecipeByIdQueryHandlerTests
{
	private readonly IRecipeRepository recipes = Substitute.For<IRecipeRepository>();
	private readonly IRecipeFavoriteRepository favorites = Substitute.For<IRecipeFavoriteRepository>();
	private readonly IRecipeViewTracker viewTracker = Substitute.For<IRecipeViewTracker>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly GetRecipeByIdQueryHandler handler;

	public GetRecipeByIdQueryHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		handler = new GetRecipeByIdQueryHandler(recipes, favorites, viewTracker, currentUser);
	}

	[Fact]
	public async Task HandleAsync_RecipeExists_ReturnsSuccessResult()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed();
		await viewTracker.Received(1).TrackAsync(Arg.Any<OwnerIdentifier>(), recipe, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_RecipeExists_ReturnsMappedTitle()
	{
		var recipe = RecipeTestData.CreateRecipe(title: "Pasta Carbonara");
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed().Title.Should().Be("Pasta Carbonara");
	}

	[Fact]
	public async Task HandleAsync_RecipeExists_ReturnsMappedIdentifier()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed().Identifier.Should().Be(recipe.Id.Value);
	}

	[Fact]
	public async Task HandleAsync_RecipeNotFound_ThrowsEntityNotFoundException()
	{
		var recipeId = RecipeIdentifier.New();
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>())
			.Returns<Recipe>(_ => throw new EntityNotFoundException(nameof(Recipe), recipeId.Value));

		var act = () => handler.HandleAsync(new(recipeId));

		await act.Should().ThrowAsync<EntityNotFoundException>();
	}

	[Fact]
	public async Task HandleAsync_WrongOwner_ReturnsAccessDeniedFailure()
	{
		var recipe = RecipeTestData.CreateRecipe("other-user");
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldFail().Should().Be(GetRecipeByIdErrors.AccessDenied);
	}

	[Fact]
	public async Task HandleAsync_FavoritedRecipe_ReturnsIsFavoriteTrue()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		favorites
			.IsFavoritedAsync(Arg.Any<OwnerIdentifier>(), recipe.Id, Arg.Any<CancellationToken>())
			.Returns(true);

		var result = await handler.HandleAsync(new(recipe.Id));

		result.ShouldSucceed().IsFavorite.Should().BeTrue();
	}

	[Fact]
	public async Task HandleAsync_NotFavoritedRecipe_ReturnsIsFavoriteFalse()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		favorites
			.IsFavoritedAsync(Arg.Any<OwnerIdentifier>(), recipe.Id, Arg.Any<CancellationToken>())
			.Returns(false);

		var result = await handler.HandleAsync(new(recipe.Id));

		result.ShouldSucceed().IsFavorite.Should().BeFalse();
	}

	[Fact]
	public async Task HandleAsync_AccessDenied_DoesNotQueryFavoriteState()
	{
		var recipe = RecipeTestData.CreateRecipe("other-user");
		recipes.GetByIdAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);

		await handler.HandleAsync(new(recipe.Id));

		await favorites.DidNotReceive().IsFavoritedAsync(
			Arg.Any<OwnerIdentifier>(),
			Arg.Any<RecipeIdentifier>(),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_RecipeWithAllFields_MapsOptionalFieldsCorrectly()
	{
		var recipe = RecipeTestData.CreateRecipeWithOptionals();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		var dto = result.ShouldSucceed();
		dto.Description.Should().Be("A test recipe");
		dto.Servings.Should().Be(4);
		dto.PrepTimeMinutes.Should().Be(10);
		dto.CookTimeMinutes.Should().Be(20);
		dto.Difficulty.Should().Be("easy");
		dto.ImageUrl.Should().Be("https://example.com/image.jpg");
		dto.SourceUrl.Should().Be("https://example.com/recipe");
	}

	[Fact]
	public async Task HandleAsync_RecipeWithoutOptionals_MapsNullFields()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		var dto = result.ShouldSucceed();
		dto.Description.Should().BeNull();
		dto.Servings.Should().BeNull();
		dto.PrepTimeMinutes.Should().BeNull();
		dto.CookTimeMinutes.Should().BeNull();
		dto.Difficulty.Should().BeNull();
		dto.ImageUrl.Should().BeNull();
		dto.SourceUrl.Should().BeNull();
	}

	[Fact]
	public async Task HandleAsync_RecipeWithIngredients_MapsIngredientsCorrectly()
	{
		var recipe = RecipeTestData.CreateRecipeWithIngredients();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed().Ingredients.Should().HaveCount(2);
		result.ShouldSucceed().Ingredients[0].Name.Should().Be("Flour");
		result.ShouldSucceed().Ingredients[0].Amount.Should().Be(500m);
		result.ShouldSucceed().Ingredients[0].Unit.Should().Be("g");
		result.ShouldSucceed().Ingredients[1].Name.Should().Be("Eggs");
		result.ShouldSucceed().Ingredients[1].Amount.Should().BeNull();
		result.ShouldSucceed().Ingredients[1].Unit.Should().BeNull();
	}

	[Fact]
	public async Task HandleAsync_RecipeWithSteps_MapsStepsCorrectly()
	{
		var recipe = RecipeTestData.CreateRecipeWithSteps();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed().Steps.Should().HaveCount(2);
		result.ShouldSucceed().Steps[0].Number.Should().Be(1);
		result.ShouldSucceed().Steps[0].Description.Should().Be("Mix flour");
		result.ShouldSucceed().Steps[1].Number.Should().Be(2);
		result.ShouldSucceed().Steps[1].Description.Should().Be("Add eggs");
	}

	[Fact]
	public async Task HandleAsync_Always_CallsRepositoryWithCorrectIdentifier()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		await handler.HandleAsync(new(recipeId));

		await recipes.Received(1).GetByIdAsync(recipeId, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_RecipeExists_MapsCreatedAt()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var result = await handler.HandleAsync(new(recipeId));

		result.ShouldSucceed().CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
	}

	[Fact]
	public async Task HandleAsync_WithCancellationToken_ForwardsToRepository()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		var cts = new CancellationTokenSource();
		recipes.GetByIdAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		await handler.HandleAsync(new(recipeId), cts.Token);

		await recipes.Received(1).GetByIdAsync(recipeId, cts.Token);
	}
}
