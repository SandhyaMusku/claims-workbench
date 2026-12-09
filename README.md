# ProtectYou Claims Workbench

A locally runnable claims workbench for adjusters. It includes a claims caseload and detail UI, a REST API, SQLite persistence, and seeded sample data.

## Requirements

- .NET 8 SDK
- Node.js and npm versions supported by Angular 22

## Run locally

From the repository root, start the API:

```powershell
dotnet restore .\backend\ClaimsWorkbench.Api\ClaimsWorkbench.Api.csproj
dotnet run --project .\backend\ClaimsWorkbench.Api\ClaimsWorkbench.Api.csproj --launch-profile http
```

The API listens at `http://localhost:5124`. In Development, Swagger UI is available at `http://localhost:5124/swagger`. The SQLite database (`claims.db`) is created and seeded on startup.

In another terminal, start the frontend:

```powershell
Set-Location .\frontend
npm ci
npm.cmd start
```

Open `http://localhost:4200/claims`. The frontend calls the API at `http://localhost:5124/api`.

Run the backend tests from the repository root:

```powershell
dotnet test .\backend\ClaimsWorkbench.Tests\ClaimsWorkbench.Tests.csproj
```

Run the frontend checks from `frontend`:

```powershell
npm.cmd test
npm.cmd run build
```

## Design and trade-offs

- **Backend:** ASP.NET Core 8 with controller-based REST endpoints and a service layer. Keeping one API and service boundary makes the adjuster workflow easy to run and reason about locally; separate services would add deployment and coordination overhead for this assessment.
- **Frontend:** Angular, organized around pages, components, API access, and types. It provides a structured client for the caseload and claim-detail workflows; React would also have been viable.
- **Database:** EF Core with SQLite so the application persists data without requiring a separately installed database. SQLite is appropriate for this local assessment, but a production multi-user workload would need a managed relational database and migrations.
- **Claim updates:** Status changes and repairer assignments use optimistic concurrency with a row version. Status changes and their audit events are saved together; a stale update returns a conflict so an adjuster can reload rather than overwrite newer work.
- **Exposure:** The caseload summary groups reserve amounts by status and reports open exposure for New, UnderReview, and Approved claims.
- **Documents and partner messages:** Document metadata is stored in SQLite and file content is stored locally. Repairer messages are recorded on the claim timeline; delivery to an external partner is not implemented.

## Known gaps and next steps

- Authentication and authorization are not implemented. The current adjuster identity is a placeholder, and the frontend uses a fixed adjuster ID.
- SQLite initialization uses `EnsureCreated` and deterministic sample data rather than schema migrations or production data management.
- Uploaded files use local disk storage; production should use managed object storage with access controls, retention, and malware scanning.
- Repairer messaging is a timeline record only; real partner delivery should use an integration boundary with retries and monitoring.
- Add broader API and UI workflow tests, user/market authorization, and operational logging/health checks before production use.

## Assessment walkthrough

Demonstrate the caseload and exposure summary, open a claim, update its status with the current row version, add a note, and show how stale edits are rejected. Explain the technology and persistence choices above, then cover the known gaps and next steps.
