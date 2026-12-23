using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.TestBuilders.Shopping;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Queries;

public class GetShoppingListByIdQueryHandlerTests
{
	private readonly IShoppingListEventStore eventStore = Substitute.For<IShoppingListEventStore>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();
	private readonly GetShoppingListByIdQueryHandler handler;

	public GetShoppingListByIdQueryHandlerTests()
	{
		currentUser.UserId.Returns("user-123");
		handler = new GetShoppingListByIdQueryHandler(eventStore, currentUser);
	}

	[Fact]
	public async Task HandleAsync_ExistingList_ReturnsItsCurrentState()
	{
		var list = ShoppingListBuilder.A().OwnedBy("user-123").WithTitle("Test List").WithItem("Milk").WithItem("Bread").Build();
		list.CheckOffItem(list.Items[0].Id);
		eventStore.LoadAsync(list.Identifier, Arg.Any<CancellationToken>()).Returns(list);

		var result = await handler.HandleAsync(new GetShoppingListByIdQuery(list.Identifier));

		var dto = result.ShouldSucceed();
		dto.Title.Should().Be("Test List");
		dto.Items.Select(item => (item.Name, item.IsChecked)).Should().Equal(("Milk", true), ("Bread", false));
	}

	[Fact]
	public async Task HandleAsync_NotFound_ThrowsEntityNotFoundException()
	{
		var listId = ShoppingListIdentifier.New();
		eventStore.LoadAsync(listId, Arg.Any<CancellationToken>()).ThrowsAsync(new EntityNotFoundException(nameof(ShoppingList), listId.Value));

		var act = () => handler.HandleAsync(new GetShoppingListByIdQuery(listId));

		await act.Should().ThrowAsync<EntityNotFoundException>();
	}

	[Fact]
	public async Task HandleAsync_DifferentOwner_ReturnsAccessDenied()
	{
		var list = ShoppingListBuilder.A().OwnedBy("other-user").WithItem("Milk").Build();
		eventStore.LoadAsync(list.Identifier, Arg.Any<CancellationToken>()).Returns(list);

		var result = await handler.HandleAsync(new GetShoppingListByIdQuery(list.Identifier));

		result.ShouldFail().Should().Be(GetShoppingListByIdErrors.AccessDenied);
	}

	[Fact]
	public async Task HandleAsync_ForwardsCancellationToken()
	{
		var list = ShoppingListBuilder.A().OwnedBy("user-123").WithItem("Milk").Build();
		eventStore.LoadAsync(list.Identifier, Arg.Any<CancellationToken>()).Returns(list);
		using var cancellation = new CancellationTokenSource();

		await handler.HandleAsync(new GetShoppingListByIdQuery(list.Identifier), cancellation.Token);

		await eventStore.Received(1).LoadAsync(list.Identifier, cancellation.Token);
	}
}
