---
title: Reference
description: Services, endpoints, and generated API and architecture reference.
---

Information-oriented, look-it-up material.

- [Services and resources](/reference/services) — every resource in the AppHost graph at a glance.

Four further reference sections are **generated from the app itself**:

- [Catalog API](/reference/api) — built from the catalog service's OpenAPI document.
- [Architecture](/reference/architecture) — built from the Aspire app model (the resource graph).
- [Configuration](/reference/configuration) — the settings the AppHost injects into each resource,
  from the same app model.
- [Integrations](/reference/integrations) — the Aspire packages the app is composed from, discovered
  from its project files and enriched live from NuGet.

All four are produced by small, reusable Pennington integrations rather than hand-written, so they
stay in step with the code.
