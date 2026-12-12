# ADR 0002: A migration worker instead of migrate-on-startup

**Status:** accepted, 12 Dec 2026

The schema is applied by `JobRadar.MigrationService`, a small worker that runs `Database.MigrateAsync()` once and exits. The AppHost starts the Functions app only after the worker has finished (`WaitForCompletion`). The alternative, calling `Migrate()` when the Functions host starts, breaks as soon as there is more than one instance. Flex Consumption can scale the queue trigger out to several instances, and each of them would race to apply the same migration. It would also put DDL rights and migration time on the hot path of every cold start. A separate step runs once per deployment, fails loudly in one place, and lets the Functions identity keep data-only permissions. The cost is one more project and one more resource in the AppHost.
