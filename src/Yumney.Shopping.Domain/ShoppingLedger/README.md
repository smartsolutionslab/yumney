# ShoppingLedger — event-sourced aggregate

`ShoppingLedger` is persisted as an event stream, not a state row.
Commands produce `ShoppingItemAdded`, `ShoppingItemBought`,
`ShoppingItemConsumed`, etc.; the aggregate is rebuilt by replaying
those events via `EventSourcedAggregate<ShoppingLedgerIdentifier>`.
`ShoppingEventStore` handles persistence; `ShoppingLedgerProjectionHandler`
(merged list) and `IngredientBalanceProjectionHandler` (pantry) maintain the
read model. All of them work item states out with `LedgerItems`.

## List entry and stock

Each food and unit has one entry on the list and one stock at home:

- Adding an item that is still open increases the entry; adding it after it was
  bought starts a new entry.
- Ticking buys what is still open, unticking takes back only what was bought for
  the current entry. Earlier purchases stay in the stock.
- Removing an item takes what is still open off the list first. Only what goes
  beyond that reduces the stock (at home = bought − consumed − removed).

## Why event-sourcing here

The ledger answers "what did the user shop for, when, from which
source?" over time — the history _is_ the business value. Removing
an item is a past event, not a state mutation. Reporting, replay
for read-model drift, and integration-event publication to other
modules all require a durable stream.

See [ADR 0001](../../../docs/adr/0001-persistence-paradigm-per-aggregate.md)
for the project-wide rule.
