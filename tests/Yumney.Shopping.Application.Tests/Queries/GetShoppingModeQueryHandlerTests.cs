using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Queries;

public class GetShoppingModeQueryHandlerTests
{
	private readonly IShoppingEventStore eventStore = Substitute.For<IShoppingEventStore>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly GetShoppingModeQueryHandler handler;

	public GetShoppingModeQueryHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		handler = new GetShoppingModeQueryHandler(eventStore, currentUser);
	}

	[Fact]
	public async Task HandleAsync_NoLedger_ReturnsInactive()
	{
		eventStore.FindAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<CancellationToken>()).Returns((ShoppingLedger?)null);

		var result = await handler.HandleAsync(new GetShoppingModeQuery());

		result.ShouldSucceed().IsActive.Should().BeFalse();
	}

	[Fact]
	public async Task HandleAsync_InShoppingMode_ReturnsActive()
	{
		var ledger = ShoppingLedger.Create(OwnerIdentifier.From("user-123")).StartShoppingMode();
		eventStore.FindAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<CancellationToken>()).Returns(ledger);

		var result = await handler.HandleAsync(new GetShoppingModeQuery());

		result.ShouldSucceed().IsActive.Should().BeTrue();
	}

	[Fact]
	public async Task HandleAsync_ItemAddedWhileShopping_CountsItAsPendingChange()
	{
		var ledger = ShoppingLedger.Create(OwnerIdentifier.From("user-123")).StartShoppingMode();
		ledger.AddItem(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("L")), ItemSource.Manual);
		eventStore.FindAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<CancellationToken>()).Returns(ledger);

		var result = await handler.HandleAsync(new GetShoppingModeQuery());

		result.ShouldSucceed().PendingChangesCount.Should().Be(1);
	}
}
