# Architecture Decisions

These decisions describe the implementation and its trade-offs for the take-home assessment.

## 2026-12-09 — Use one ASP.NET Core API with a service layer

- **Context:** The Angular client needs a consistent contract for caseload, claim detail, status changes, and claim activity.
- **Decision:** Use one ASP.NET Core 8 controller API, with services owning query and workflow logic. Persist claim state and timeline events through EF Core.
- **Alternatives:** Separate microservices or direct database access from controllers.
- **Consequences:** One local process is simple to run and keeps related writes together. It does not provide independent service scaling or deployment; those are not justified for this assessment.

## 2026-12-09 — Use Angular for the adjuster client

- **Context:** The workbench needs a structured caseload and detail workflow with reusable UI pieces and a defined API client.
- **Decision:** Use Angular with page/component, API, and type boundaries.
- **Alternatives:** React or a server-rendered UI.
- **Consequences:** The client has a clear place for navigation and API integration, but requires Node/npm in addition to the .NET SDK. The API URL is currently configured for local development.

## 2026-12-09 — Use EF Core with SQLite for local persistence

- **Context:** The application must run locally without a separately provisioned database.
- **Decision:** Use EF Core and a SQLite database created and seeded at startup.
- **Alternatives:** PostgreSQL or SQL Server would be more representative of a shared production deployment but require additional local setup.
- **Consequences:** Setup is self-contained and data persists between runs. Schema evolution currently relies on `EnsureCreated`, and SQLite-specific constraints mean this is not a production deployment strategy. The summary aggregates decimal exposure in application memory because SQLite does not support the required decimal `SUM` translation in this implementation.

## 2026-12-09 — Guard claim writes with optimistic concurrency

- **Context:** Multiple adjusters may work from a stale claim detail view.
- **Decision:** Include a row-version token in claim responses and require it for status changes and repairer assignment. Persist a status change and its audit event in one `SaveChanges` operation.
- **Alternatives:** Last-write-wins updates or pessimistic locking.
- **Consequences:** Stale edits are rejected with a conflict so the client can reload. This protects the claim row but does not replace authentication or authorization, which are not implemented.

## 2026-12-09 — Keep document bytes local and partner delivery out of scope

- **Context:** The workflow includes documents and repairer communication, but no external storage or partner integration is provided.
- **Decision:** Store document metadata in SQLite and content under a local uploads directory. Represent repairer messages as timeline events.
- **Alternatives:** Cloud object storage and a partner API/message broker.
- **Consequences:** The local demonstration covers the workflow without external dependencies. Production requires managed storage, access controls, retention/scanning, and reliable asynchronous partner delivery with retries.
