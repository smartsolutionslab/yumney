using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands.Handlers;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Commands;

public class CheckOffMergedItemCommandHandlerTests
{
	private readonly IShoppingEventStore eventStore = Substitute.For<IShoppingEventStore>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly CheckOffMergedItemCommandHandler handler;

	public CheckOffMergedItemCommandHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		handler = new CheckOffMergedItemCommandHandler(eventStore, currentUser);
	}

	[Fact]
	public async Task HandleAsync_NoLedger_ReturnsSuccessWithoutSaving()
	{
		eventStore.FindAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<CancellationToken>()).Returns((ShoppingLedger?)null);

		var result = await handler.HandleAsync(new CheckOffMergedItemCommand(ItemName.From("Milk"), Unit.From("L"), IsChecked: true));

		result.ShouldSucceed();
		await eventStore.DidNotReceive().SaveAsync(Arg.Any<ShoppingLedger>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_Checked_BuysTheRemainingAmountAndSaves()
	{
		var ledger = LedgerWithMilkOnList();

		await handler.HandleAsync(new CheckOffMergedItemCommand(ItemName.From("Milk"), Unit.From("L"), IsChecked: true));

		ledger.UncommittedEvents.OfType<ShoppingItemBought>().Single().Quantity
			.Should().Be(Quantity.Of(Amount.From(2), Unit.From("L")));
		await eventStore.Received(1).SaveAsync(ledger, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_Unchecked_TakesThePurchaseBack()
	{
		var ledger = LedgerWithMilkOnList();
		ledger.MarkBought(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("L")));
		ledger.MarkCommitted();

		await handler.HandleAsync(new CheckOffMergedItemCommand(ItemName.From("Milk"), Unit.From("L"), IsChecked: false));

		ledger.UncommittedEvents.OfType<ShoppingItemUndoBought>().Should().ContainSingle();
	}

	private ShoppingLedger LedgerWithMilkOnList()
	{
		var ledger = ShoppingLedger.Create(OwnerIdentifier.From("user-123"));
		ledger.AddItem(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("L")), ItemSource.Manual);
		ledger.MarkCommitted();
		eventStore.FindAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<CancellationToken>()).Returns(ledger);
		return ledger;
	}
}
