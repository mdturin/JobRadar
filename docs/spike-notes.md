# Task 0 spike notes (12 Dec 2026)

## Tooling
- .NET SDK 10.0.401; Docker Desktop 29.9.3 (must be started by hand on this machine).
- Aspire.ProjectTemplates / Aspire packages: **17.0.1** (stable).
- Microsoft.Azure.Functions.Worker.ProjectTemplates: `dotnet new func --Framework net10.0` gives Worker 2.52.0, Worker.Sdk 2.0.7, OpenTelemetry worker 1.2.0.
- Azure Functions Core Tools **4.17.0** (npm `azure-functions-core-tools@4`; npm warned about its postinstall script, but `func` works: runtime 4.1055.300).
- Extensions: Storage.Queues 5.5.6, Timer 4.3.1.
- EF Core: use **10.0.16** (EF Core 11.x targets net11.0 only). Aspire.Microsoft.EntityFrameworkCore.SqlServer 17.0.1 has a net10.0 group.
- Test stack: xunit.v3 4.0.4, Testcontainers.MsSql 4.17.0, Aspire.Hosting.Testing 17.0.1.

## Aspire + Functions
- `Aspire.Hosting.Azure.Functions` 17.0.1 is **stable** (no longer preview).
- `aspire-apphost` template creates a `Microsoft.NET.Sdk` project with `Aspire.Hosting.AppHost` + `Aspire.Hosting.Dotnet` packages. In that mode `ProjectReference` does **not** generate `Projects.*` types.
  `Aspire.AppHost.Sdk/17.0.1` does generate them, but warns ASPIRE012 (obsolete). The supported form is path-based:
  `AddAzureFunctionsProject(name, projectPath)` and `AddDotnetProject(name, projectPath)`.
- Spike AppHost: `AddAzureStorage("storage").RunAsEmulator()` (Azurite 3.37.0) + `AddQueues("queues")` +
  `AddAzureFunctionsProject(...).WithHostStorage(storage).WithReference(queues)`. Result: `functions` reached Running;
  a plain-JSON message sent to `raw-jobs` was consumed (queue length 0, no poison queue) with host.json
  `extensions.queues.messageEncoding = "none"`.

## BA Jobsuche
- `pc/v4/jobs` now returns **403** ("No match found for request"). Current search endpoint: **`pc/v6/jobs`** (bundesAPI README).
- Header `X-API-Key: jobboerse-jobsuche` works. `was=.NET&angebotsart=1&veroeffentlichtseit=1&size=100` → 45 results (one day).
- v6 response: `{ ergebnisliste[], maxErgebnisse, page, size, facetten }`. Per job: `referenznummer`, `stellenangebotsTitel`,
  `firma`, `stellenlokationen[].adresse.{ort,plz,region,land}`, `datumErsteVeroeffentlichung` (yyyy-MM-dd),
  `veroeffentlichungszeitraum.von`, `homeofficemoeglich` (bool, optional), `homeofficetyp`, `externeURL` (optional),
  `gehaltsspanneVon/Bis` (optional; useful for v0.2 stats).
- No results: **HTTP 200** with `{maxErgebnisse:0,page,size}` and **no `ergebnisliste`**.
- Detail endpoint **exists and is JSON**: `pc/v4/jobdetails/{base64(referenznummer)}` → `stellenangebotsBeschreibung` (~2 KB text). v0.2 item.
- Fixtures: `ba-search-page1.json` (3 jobs; the 3rd has `homeofficemoeglich: true`), `ba-search-empty.json`.

## Arbeitnow
- `GET /api/job-board-api?page=N` → `{ data[300], links{first,last,prev,next}, meta{current_page, per_page:300, terms, info} }`.
- Job fields: `slug, company_name, title, description (HTML), remote, url, tags[], job_types[], location, created_at (unix s)`.
- Order is "by created_at" per `meta.info`, but page 1 was **not strictly descending**.
- Locations are **EU-wide** (NL, FR, UK, CH, …); only 59 of 300 on page 1 looked German. A Germany filter is required.
- Page 1 had no German .NET job, so `arbeitnow-page1.json` = 1 **synthetic** German .NET job (slug `synthetic-…`,
  "Example Software GmbH") + 1 real NL job + 1 real German non-.NET job. Descriptions trimmed < 500 chars.
