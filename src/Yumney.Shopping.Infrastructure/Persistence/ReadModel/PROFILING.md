# Ledger projection profiling

`ShoppingLedgerProjectionHandler` (merged list) and `IngredientBalanceProjectionHandler`
(pantry) run once per ledger event. Both work the owner's rows out from the
stored history, so the result does not depend on the order of delivery.

## Expected commands per event

| Step | Commands |
|---|---|
| Lock the owner's projection | 1 |
| Read the owner's ledger events | 1 |
| Read the owner's rows | 1 |
| Look up remembered foods (pantry only, if a name is not in the catalogue) | 1–2 |
| Write changed rows | 1 batch, none if nothing changed |

Inbox bookkeeping comes on top. The number of commands must not grow with the
number of events or rows; if it does, look for a query inside a loop.
`QueryCountingInterceptor` counts commands in tests, see
`ShoppingLedgerReadModelQueryBudgetTests`.

## What grows

The time per event grows with the length of the owner's history, as it already
does for every command, which loads the same events to rebuild the
`ShoppingLedger`. If that becomes noticeable, snapshots of the ledger help both
sides; going back to counting along per event would bring the ordering bugs back.
