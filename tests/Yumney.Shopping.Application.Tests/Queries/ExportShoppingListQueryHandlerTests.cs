using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Queries;

public class ExportShoppingListQueryHandlerTests
{
	private readonly IShoppingLedgerReadModelRepository readModel = Substitute.For<IShoppingLedgerReadModelRepository>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly ExportShoppingListQueryHandler handler;

	public ExportShoppingListQueryHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		handler = new ExportShoppingListQueryHandler(readModel, currentUser);
	}

	[Fact]
	public async Task HandleAsync_NoItems_ReturnsEmptyString()
	{
		readModel.GetByOwnerAsync(
				OwnerIdentifier.From("user-123"),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto([]));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		result.ShouldSucceed().Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_AllBought_ReturnsEmptyString()
	{
		List<MergedShoppingItemDto> items = [
			new("Milk", 2, 2, "L", "dairy", true, []),
		];
		readModel.GetByOwnerAsync(
				OwnerIdentifier.From("user-123"),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto(items));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		result.ShouldSucceed().Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_OpenItems_FormatsGroupedByCategory()
	{
		var items = new List<MergedShoppingItemDto>
		{
			new("Chicken", 500, 500, "g", "meat-fish", false, []),
			new("Milk", 2, 2, "L", "dairy", false, []),
			new("Onion", 3, 3, "pc", "produce", false, []),
		};
		readModel.GetByOwnerAsync(
				OwnerIdentifier.From("user-123"),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto(items));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		result.ShouldSucceed().Should().Contain("Produce");
		result.ShouldSucceed().Should().Contain("Dairy");
		result.ShouldSucceed().Should().Contain("Meat & Fish");
		result.ShouldSucceed().Should().Contain("Onion");
		result.ShouldSucceed().Should().Contain("Milk");
		result.ShouldSucceed().Should().Contain("Chicken");
	}

	[Fact]
	public async Task HandleAsync_ExcludesBoughtItems()
	{
		List<MergedShoppingItemDto> items =
		[
			new("Milk", 2, 2, "L", "dairy", true, []),
			new("Eggs", 6, 6, "pc", "dairy", false, []),
		];
		readModel.GetByOwnerAsync(OwnerIdentifier.From("user-123"), Arg.Any<bool>(), Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto(items));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		result.ShouldSucceed().Should().Contain("Eggs");
		result.ShouldSucceed().Should().NotContain("Milk");
	}

	[Fact]
	public async Task HandleAsync_RoundsQuantitiesUpToUnitStep()
	{
		var items = new List<MergedShoppingItemDto>
		{
			new("Milk", 5.33m, 5.4m, "l", "dairy", false, []),
			new("Butter", 0.3m, 0.5m, "tbsp", "dairy", false, []),
			new("Yoghurt", 1.2m, 2m, "pack", "dairy", false, []),
		};
		readModel.GetByOwnerAsync(
				OwnerIdentifier.From("user-123"),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto(items));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		var text = result.ShouldSucceed();
		text.Should().Contain("5.4 l Milk");
		text.Should().Contain("0.5 tbsp Butter");
		text.Should().Contain("2 pack Yoghurt");
	}

	[Fact]
	public async Task HandleAsync_OrderedByCategoryDisplayOrder()
	{
		List<MergedShoppingItemDto> items =
		[
			new("Soap", 1, 1, "pc", "household", false, []),
			new("Onion", 1, 1, "pc", "produce", false, []),
		];
		readModel.GetByOwnerAsync(
				OwnerIdentifier.From("user-123"),
				Arg.Any<bool>(),
				Arg.Any<CancellationToken>())
			.Returns(new MergedShoppingListDto(items));

		var result = await handler.HandleAsync(new ExportShoppingListQuery());

		var produceIndex = result.ShouldSucceed().IndexOf("Produce", StringComparison.Ordinal);
		var householdIndex = result.ShouldSucceed().IndexOf("Household", StringComparison.Ordinal);
		produceIndex.Should().BeLessThan(householdIndex);
	}
}
