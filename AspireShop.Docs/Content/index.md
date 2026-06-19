---
title: Aspire Shop documentation
description: How to run the Aspire Shop sample, its service architecture, and its APIs.
---

**Aspire Shop** is a small e-commerce sample built with [.NET Aspire](https://github.com/microsoft/aspire-samples).
A Blazor storefront talks to a catalog REST API and a basket gRPC service, backed by
PostgreSQL and Redis — all orchestrated by a single Aspire AppHost.

These docs are themselves part of the app: they run as another resource in the AppHost and,
in later sections, generate their API and architecture reference straight from the running
system's own metadata.

## Start here

- **[Run the shop](/tutorials/run-the-shop)** — clone, start the AppHost, open the dashboard.
- **[How-to guides](/how-to)** — focused recipes (reset the database, call the catalog API).
- **[Reference](/reference)** — services, endpoints, and (generated) API + resource reference.
- **[Explanation](/explanation/architecture)** — the architecture and why it's shaped this way.
