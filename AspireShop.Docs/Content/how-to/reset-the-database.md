---
title: Reset the database
description: Drop and re-seed the catalog database from the dashboard.
order: 1
uid: how-to.reset-the-database
---

The catalog database is seeded by the **`catalogdbmanager`** resource. The AppHost wires a
custom dashboard command so you can reset it without restarting anything.

> [!NOTE]
> This wipes the catalog and re-seeds it from the initial migration. Basket contents (in Redis)
> are unaffected.

## From the dashboard

1. Open the Aspire dashboard.
2. Find the **`catalogdbmanager`** resource.
3. Use its **Reset Database** command (the `DatabaseLightning` action).

Behind the scenes that calls the manager's `/reset-db` endpoint, wired in the AppHost:

```csharp
var catalogDbManager = builder.AddProject<Projects.AspireShop_CatalogDbManager>("catalogdbmanager")
    .WithReference(catalogDb)
    .WaitFor(catalogDb)
    .WithHttpHealthCheck("/health")
    .WithHttpCommand("/reset-db", "Reset Database", commandOptions: new() { IconName = "DatabaseLightning" });
```

## Verify

Once the command completes, reload the storefront — the catalog is back to its seeded state.
