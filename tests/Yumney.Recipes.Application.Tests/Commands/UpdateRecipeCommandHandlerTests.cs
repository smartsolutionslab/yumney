using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Recipes.Application.Commands;
using SmartSolutionsLab.Yumney.Recipes.Application.Commands.Handlers;
using SmartSolutionsLab.Yumney.Recipes.Application.DTOs;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.TestBuilders.Recipes;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Application.Tests.Commands;

public class UpdateRecipeCommandHandlerTests
{
	private readonly IRecipeRepository recipes = Substitute.For<IRecipeRepository>();
	private readonly IRecipesUnitOfWork unitOfWork = Substitute.For<IRecipesUnitOfWork>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly UpdateRecipeCommandHandler handler;

	public UpdateRecipeCommandHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		unitOfWork.Recipes.Returns(recipes);
		handler = new UpdateRecipeCommandHandler(unitOfWork, currentUser);
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_ReturnsSuccess()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed();
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_ReturnsDtoWithMatchingIdentifier()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().Identifier.Should().Be(recipe.Id.Value);
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_ReturnsDtoWithUpdatedTitle()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().Title.Should().Be("Updated Pasta");
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_ReturnsDtoWithUpdatedIngredients()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().Ingredients.Should().HaveCount(1);
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_ReturnsDtoWithUpdatedSteps()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().Steps.Should().HaveCount(1);
	}

	[Fact]
	public async Task HandleAsync_RecipeNotFound_ThrowsEntityNotFoundException()
	{
		var recipeId = RecipeIdentifier.New();
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>())
			.Returns<Recipe>(_ => throw new EntityNotFoundException(nameof(Recipe), recipeId.Value));

		var command = CreateValidCommand(recipeId);

		var act = () => handler.HandleAsync(command);

		await act.Should().ThrowAsync<EntityNotFoundException>();
	}

	[Fact]
	public async Task HandleAsync_WrongOwner_ReturnsAccessDenied()
	{
		var recipe = RecipeTestData.CreateRecipe("other-user");
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipe.Id);

		var result = await handler.HandleAsync(command);

		result.ShouldFail().Should().Be(UpdateRecipeErrors.AccessDenied);
	}

	[Fact]
	public async Task HandleAsync_RecipeNotFound_DoesNotCallUpdateAsync()
	{
		var recipeId = RecipeIdentifier.New();
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>())
			.Returns<Recipe>(_ => throw new EntityNotFoundException(nameof(Recipe), recipeId.Value));

		var command = CreateValidCommand(recipeId);

		try { await handler.HandleAsync(command); } catch (EntityNotFoundException) { }

		await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_WrongOwner_DoesNotCallUpdateAsync()
	{
		var recipe = RecipeTestData.CreateRecipe("other-user");
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipe.Id);

		await handler.HandleAsync(command);

		await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_ValidCommand_CallsUpdateAsync()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipeId);

		await handler.HandleAsync(command);

		await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesTitle()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Title.Should().Be("New Title");
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesDescription()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Description.Should().Be("New description");
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesServings()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Servings.Should().Be(6);
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesPrepTimeMinutes()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().PrepTimeMinutes.Should().Be(15);
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesCookTimeMinutes()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().CookTimeMinutes.Should().Be(30);
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesDifficulty()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Difficulty.Should().Be("hard");
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_UpdatesImageUrl()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().ImageUrl.Should().Be("https://example.com/new.jpg");
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_ReplacesIngredients()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Ingredients[0].Name.Should().Be("Butter");
	}

	[Fact]
	public async Task HandleAsync_FullUpdateCommand_ReplacesSteps()
	{
		var result = await ExecuteFullUpdateAsync();

		result.ShouldSucceed().Steps[0].Description.Should().Be("Melt butter");
	}

	[Fact]
	public async Task HandleAsync_ForwardsCancellationTokenToGetByIdForUpdate()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);
		var cts = new CancellationTokenSource();
		var command = CreateValidCommand(recipeId);

		await handler.HandleAsync(command, cts.Token);

		await recipes.Received(1).GetByIdForUpdateAsync(recipeId, cts.Token);
	}

	[Fact]
	public async Task HandleAsync_ForwardsCancellationTokenToUpdate()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);
		var cts = new CancellationTokenSource();
		var command = CreateValidCommand(recipeId);

		await handler.HandleAsync(command, cts.Token);

		await unitOfWork.Received(1).SaveChangesAsync(cts.Token);
	}

	[Fact]
	public async Task HandleAsync_PreservesSourceUrl()
	{
		var recipe = RecipeTestData.CreateRecipeWithSourceUrl();
		var recipeId = recipe.Id;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipeId);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().SourceUrl.Should().Be("https://example.com/recipe");
	}

	[Fact]
	public async Task HandleAsync_NullOptionalFields_ClearsExistingValues()
	{
		var recipe = RecipeBuilder.A()
			.WithTitle("Original")
			.WithDescription("Old description")
			.WithServings(4)
			.WithTiming(prepMinutes: 10, cookMinutes: 20)
			.WithDifficulty("easy")
			.WithImageUrl("https://example.com/old.jpg")
			.Build();

		var recipeId = recipe.Id;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = new UpdateRecipeCommand(
			recipeId,
			RecipeTitle.From("Updated"),
			[new SaveRecipeIngredientItem(IngredientName.From("Butter"), null)],
			[new SaveRecipeStepItem(StepNumber.From(1), StepDescription.From("Melt"))]);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().Description.Should().BeNull();
		result.ShouldSucceed().Servings.Should().BeNull();
		result.ShouldSucceed().PrepTimeMinutes.Should().BeNull();
		result.ShouldSucceed().CookTimeMinutes.Should().BeNull();
		result.ShouldSucceed().Difficulty.Should().BeNull();
		result.ShouldSucceed().ImageUrl.Should().BeNull();
	}

	[Fact]
	public async Task HandleAsync_PreservesCreatedAt()
	{
		var recipe = RecipeTestData.CreateRecipe();
		var recipeId = recipe.Id;
		var originalCreatedAt = recipe.CreatedAt;
		recipes.GetByIdForUpdateAsync(recipeId, Arg.Any<CancellationToken>()).Returns(recipe);

		var command = CreateValidCommand(recipeId);

		var result = await handler.HandleAsync(command);

		result.ShouldSucceed().CreatedAt.Should().Be(originalCreatedAt);
	}

	private static UpdateRecipeCommand CreateValidCommand(RecipeIdentifier identifier)
	{
		return new UpdateRecipeCommand(
			identifier,
			RecipeTitle.From("Updated Pasta"),
			[new SaveRecipeIngredientItem(IngredientName.From("Spaghetti"), Quantity.Of(Amount.From(400), Unit.Gram))],
			[new SaveRecipeStepItem(StepNumber.From(1), StepDescription.From("Cook pasta"))]);
	}

	private static UpdateRecipeCommand CreateFullUpdateCommand(RecipeIdentifier identifier)
	{
		return new UpdateRecipeCommand(
			identifier,
			RecipeTitle.From("New Title"),
			[new SaveRecipeIngredientItem(IngredientName.From("Butter"), Quantity.Of(Amount.From(200), Unit.Gram))],
			[new SaveRecipeStepItem(StepNumber.From(1), StepDescription.From("Melt butter"))],
			RecipeDescription.From("New description"),
			Servings.From(6),
			TimingInfo.Of(PreparationTime.From(15), CookingTime.From(30)),
			Difficulty.From("hard"),
			ImageUrl.From("https://example.com/new.jpg"));
	}

	private async Task<Result<RecipeDetailDto>> ExecuteFullUpdateAsync()
	{
		var recipe = RecipeTestData.CreateRecipe();
		recipes.GetByIdForUpdateAsync(recipe.Id, Arg.Any<CancellationToken>()).Returns(recipe);
		var command = CreateFullUpdateCommand(recipe.Id);

		return await handler.HandleAsync(command);
	}
}
