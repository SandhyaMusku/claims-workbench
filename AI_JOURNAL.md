# AI Working Journal

## 2026-12-09

### Backend foundation — `2075ef2`

- AI-assisted work added the ASP.NET Core API, claims services and controllers, EF Core/SQLite persistence, and deterministic sample data.
- Human direction: I chose lightweight scaffolding when asked how to create the missing structure, and explicitly asked not to add placeholder `Entities.cs` or `ClaimsDbContext.cs` files. Later implementation was driven by the actual claims workflow rather than preserving empty placeholders.
- I reported a missing EF Core namespace. The package inspection identified that the API had a SQLite provider dependency missing; after adding `Microsoft.EntityFrameworkCore.Sqlite` 8.0.34, the API build passed.

### API route verification

- I reported a 404 for `/api/claims/summary` using a URL with a doubled slash. The route was checked against the controller and local requests: the single-slash URL is the implemented endpoint; the doubled-slash URL is not. We kept the route contract and corrected the request rather than adding a duplicate route.

### Angular frontend — `d7b33cf`

- AI-assisted work created the Angular claims caseload and detail experience, API client/models, filtering, and pagination.
- Human direction: I asked for a more useful adjuster-facing presentation, then narrowed a follow-up to the back button. When an earlier styling attempt was overwritten during detail-page changes, I asked to reapply only the styling and preserve the Notes/Repairer content.
- The production build caught a component-style budget overrun. Instead of raising the budget, the CSS was trimmed until the build passed.
- The existing app test still expected the Angular starter heading after the page was rebranded. That mismatch was corrected to assert the current brand; the frontend build and its two tests then passed.

### Claim activity and repairer workflows — `4b51cb4`

- Added claim notes, document upload/download, repairer lookup/assignment, and repairer messages recorded on the claim timeline, with consistent exception-to-ProblemDetails handling.
- The running API held the normal build output open. Rather than stopping that process, I verified the backend build using a separate output path.

### Submission-readiness follow-up

- A review against the assessment found the root README and architecture decisions were still scaffold-era, the API request file referenced the removed WeatherForecast endpoint, and the backend test directory had no test project. I replaced the docs with the implemented design and trade-offs, added examples for the actual API routes, and created three SQLite-backed tests for valid transitions, invalid transitions, and stale row versions.
- The API had a Swashbuckle dependency but did not expose Swagger. I wired it for Development and consolidated the duplicate controller registration. Backend tests/build passed, frontend tests/build passed, and the updated API served its caseload and a ten-path Swagger document on an isolated local port. The usual API port was already occupied, so I left that existing process untouched.
- Postman artifacts and the misplaced backend TypeScript client were excluded from the submission changes.
- The assessment requires honest reflection on AI use. I directed the scope, checked route behavior, preserved user-authored UI content, and used build/test failures to guide corrections rather than treating generated output as automatically correct.
