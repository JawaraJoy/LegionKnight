# Rename Player rollout

Shipped builds retain direct Unity Player Names writes until release of the Android build containing the new dialog.

At release, close direct Player writes to the Player Names update route in production Access Control. Preserve reads, service-token writes and all other policy statements. Verify a direct write is refused and a Cloud Code rename succeeds on test accounts.

Refresh the legacy name index after closing direct writes and before enabling new rename submissions. The baseline covers 8,784 accounts checked on 2026-11-16. Enumerate the project's Authentication users, temporarily authorize one operator in private Game Data aj_name_migration_v1/operator with an expiry, and send batches of at most 64 IDs to IndexPlayerNames. Use only completed reads, retry incomplete batches and honor rate limits. Group the returned IDs by bucket and key. Write each dictionary to private Game Data aj_legacy_names_v1_<bucket> with key names and verify it by reading it back. Revoke the operator grant when finished. Existing owners of shared names keep their names.

The priced client reads an account quote before confirmation. The first successful manual change under this policy is free, including for an existing account. Each subsequent change costs 800 Diamonds. Synchronization and requests for the current name do not use the free change. The old registry request format can redeem the free change, then requires a client that displays the price. The direct-write cutoff above is still required when shipping the client.

For a paid confirmation, any needed local earned Diamonds are moved into the account wallet with a journaled transfer ID. The rename service reserves the price there, verifies the Unity name change and records the result. A rejected change releases the reservation. Network retries recover the same transfer and rename receipts.
