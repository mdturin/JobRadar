# Job Radar: design

## 1. Intent

Job Radar is a personal, cloud-native .NET system on Azure. It exists to exercise the Azure building blocks end to end: serverless functions, containers, messaging, observability and infrastructure as code, all running as a live system.

**What it does.** Job Radar runs once a day:
1. It pulls **every new .NET/C# job in Germany** from two public job APIs. This is a broad market search, not the personal filter.
2. It removes duplicates and **stores every job**, so the database describes the German .NET job market.
3. It scores each job against narrower personal filters (cities, English-friendly, visa sponsorship, seniority). Each new match goes to its single user on Telegram.
4. A public dashboard shows **aggregate statistics of the German .NET job market**: jobs per day, jobs per city, the most-asked skills and the share of English-friendly jobs. It shows only aggregates, never personal data. The dashboard counts all fetched .NET jobs, not only the matches.

**Users:** one. There is no sign-up, no other users and no stored personal data.

**What someone looking at the repo should see**
1. A live dashboard URL running on Azure.
2. A README with an architecture diagram, showing Azure Functions, Container Apps, a queue, a database, OpenTelemetry and Bicep.
3. A local run with one command (`aspire run`, or `dotnet run` on the AppHost) that starts the whole system with emulators.
4. Green CI, tests, and deployment from GitHub Actions.
5. Short ADRs explaining *why* each piece is a Function or a container.

## 2. Goals, non-goals, anti-goals

**Goals (v1)**
- **Fetching:** a timer-triggered Azure Function runs once a day. It pulls from the Bundesagentur für Arbeit Jobsuche API and the Arbeitnow API through a pluggable `IJobSource` interface, and puts one message per new job on a queue.
- **Processing:** a queue-triggered Azure Function takes each message and runs four steps:
  1. Normalises the job.
  2. Removes duplicates, both within a source and across sources.
  3. Scores the job against the filters.
  4. Stores it, and sends a Telegram alert when the score passes the threshold.
- **Web:** one ASP.NET Core container app that serves a read-only stats API and the public dashboard. It scales to zero.
- **Orchestration:** a .NET Aspire AppHost wires everything together. Locally it uses Azurite for the queue and a SQL Server container for the database. In Azure, `azd up` provisions everything through Bicep, with the Web app on Container Apps and the Functions app on Flex Consumption (see §5, Hosting).
- **Observability:** OpenTelemetry traces, metrics and logs. Locally they go to the Aspire dashboard, and in Azure to Application Insights. One trace should follow a job from fetch to alert.
- **Resilience:** retries with backoff on the source APIs, a poison queue for messages that keep failing, and idempotent processing so that the same job never alerts twice.
- **CI/CD:** GitHub Actions builds, tests and deploys with `azd`. The deploy step uses OIDC federated credentials, so the repo holds no stored Azure secrets.
- **Docs:** README (diagram, live link, screenshots, one-command run), ADRs, a cost note, and a data-source note.

**Non-goals (v1)**
- Multiple users, sign-up or authentication. The dashboard is public and read-only, and alerts go to the single user only.
- Applying to jobs automatically or tracking applications.
- Scraping web pages. Only JSON APIs are used.
- LLM-based scoring. The filters are rules. LLM scoring could come in v2.
- Any frontend framework. The dashboard is server-rendered (see §5).

**Anti-goals (a failure even if it works)**
- **Hammering the BA API.** It is unofficial and undocumented, so Job Radar calls it once a day, with a page cap, a delay between calls and a generic User-Agent. The README says it is unofficial and not affiliated with the BA.
- **Showing or storing personal data.** The dashboard has aggregates only. The Telegram chat id and bot token are secrets, never in the repo.
- **A cloud bill.** **€5 per month is a hard cap**, and the target is €0 inside the free grants. A design that needs a paid tier or an always-on replica to work is wrong.
- **Looking like a tutorial:** no default template UI, and no README that is just setup steps.

## 3. Constraints

- **Stack:** .NET 10, C#, .NET Aspire (latest stable at build time), Azure Functions on the isolated worker model, ASP.NET Core and EF Core.
- **Secrets:** the Telegram bot token stays out of the repo. Locally it goes into user-secrets, and in Azure into a Container Apps secret or Key Vault.
- **Licence:** MIT.

**Facts checked 12 Dec 2026** (re-check before relying on them)
- **BA Jobsuche API**
  - **Access:** the community docs (github.com/bundesAPI/jobsuche-api) say the BA offers no official API. The interface uses a public `X-API-Key: jobboerse-jobsuche` header against `rest.arbeitsagentur.de/jobboerse/jobsuche-service/` (v0.1 uses `pc/v6/jobs`; `pc/v4/jobs` returns 403).
  - **Terms:** no terms were found that allow or forbid using it.
- **Arbeitnow API:** free, no key, documented. It asks users to link back to Arbeitnow, so the dashboard footer does.
- **Azure Container Apps:** every subscription gets 180,000 vCPU-seconds and 360,000 GiB-seconds free per month. Jobs and scaled-to-zero apps are not charged while idle.
- **Aspire and Azure Functions:** they integrate through `AddAzureFunctionsProject`. When this was checked, the Learn page said **preview**. Functions projects deploy as containers to Container Apps.

## 4. Approaches considered

| | Approach | Trade-off |
|---|---|---|
| A | .NET Aspire + Container Apps only | A modern .NET signal with containers and observability, but no Functions |
| B | Azure Functions + Static Web Apps only | The cheapest option, but a very common project shape with no container or orchestration story |
| C | Plain containers + Terraform | Shows cloud-agnostic IaC, but has the most boilerplate and the least Azure depth |
| **A+B (chosen)** | Aspire orchestrates a Functions project (fetch + process) and a web container. The Functions app runs on Flex Consumption and the web app on Container Apps | Shows both serverless and containers, and gives a "why this piece is a Function" story. **Risk:** the Aspire–Functions integration may still be in preview |

**Why Flex Consumption for the Functions app:** with a €5 monthly cap, the Functions app cannot run as a container on Container Apps, because a timer trigger there may need an always-on replica (about $4 per month on its own).

**If Aspire cannot publish the Functions project to Flex Consumption** (preview gaps): the AppHost still runs the Functions project locally, and the Functions app gets its own Bicep module and `azd` service in Azure. This gets an ADR.

## 5. Design

### Components

```
JobRadar.AppHost        Aspire orchestration (local + azd)
JobRadar.ServiceDefaults OpenTelemetry, health checks, resilience defaults
JobRadar.Core           Domain: Job, JobSource, filters, scoring, dedupe (no Azure deps)
JobRadar.Sources        IJobSource implementations: BaJobsucheSource, ArbeitnowSource
JobRadar.Functions      FetchJobs (timer), ProcessJob (queue)
JobRadar.Web            Stats API + server-rendered dashboard (one container)
JobRadar.Data           EF Core DbContext + migrations
tests/                  Core unit tests, Sources contract tests, Aspire integration tests
```

### Flow

1. **`FetchJobs`** runs on a timer trigger once a day.
   - **For each source:** it pages through yesterday's and today's postings for the broad market search (.NET, C#, ASP.NET; all of Germany), up to a page cap.
   - **Then it enqueues one `RawJob` message for each job it has not seen**, checked by the source's job id.
   - **BA job descriptions:** the BA search returns only title, employer, place and a reference number, with no description.
     - If a JSON detail endpoint exists, fetch details only for BA jobs that pass the **must** filter, with a daily cap and a delay between calls.
     - If no JSON detail endpoint exists, BA jobs are scored on title and employer alone, and the skills chart uses Arbeitnow descriptions plus BA titles. HTML pages are never scraped.
     - Either way, the `IJobSource` contract has an optional description field, and the dashboard says which data each chart is based on.
2. **`ProcessJob`** runs on a queue trigger, once for each message. It goes through four steps:
   1. **Normalise:** fills in title, company, city, remote flag, language hints, posted date and URL.
   2. **Dedupe:**
      - The primary key is `(source, sourceId)`.
      - Across sources, a fingerprint hash of the normalised company, title and city marks a job that appears in both sources as one job.
   3. **Score:** applies the rule-based filters from configuration:
      - The **must** keywords decide whether a job counts at all.
      - The **bonus** keywords add to the score, for example "English", "visa" or "relocation".
      - The **exclude** keywords throw a job out, for example "Werkstudent" or "Praktikum".
      - Locations and remote jobs are also part of the filters.
   4. **Store and alert:**
      - It upserts the job.
      - If the score is at or above the threshold and no alert has been sent yet, it sends a Telegram message (title, company, city, score, why it matched, link) and records `AlertedAt`.
3. **Retries:** a failed message is retried. After the max dequeue count it goes to the poison queue.
4. **Web** reads aggregates from the database and serves them:
   - The stats API: `GET /api/stats/daily`, `/api/stats/cities`, `/api/stats/skills`.
   - The dashboard page, built with Razor Pages or Blazor static SSR and simple SVG or Chart.js charts.
   - It is public, read-only and output-cached.

### Storage

- **Azure SQL Database free offer**, with SQL Server locally. The stats are simple SQL aggregates.
  - The free offer's limits must be re-checked before deploying.
  - **If it does not fit:** use Azure Table Storage for jobs plus precomputed daily aggregates, and record that as an ADR.
- **Azure Storage Queue**, with Azurite locally. It is cheaper and simpler than Service Bus at this volume (see ADR 0001).

### Hosting in Azure

- **Container Apps environment:** a Consumption-only environment, holding the Web app (min replicas 0).
- **Azure Functions Flex Consumption:** the Functions app (timer + queue triggers).
- **Storage account:** the queue, plus Functions host storage.
- **Azure SQL:** the free offer.
- **Application Insights and Log Analytics:** stay inside the free ingestion allowance. Sampling is on.
- **Managed identity** for app-to-storage and app-to-SQL access wherever Aspire and azd support it. No connection-string secrets.

### Configuration

- **Filters** live in `appsettings.json` under `Radar:Filters`, so changing them means a commit, and the history is visible.
- **The Telegram token and chat id** are kept out of the repo: user-secrets locally, and app secrets in Azure.

### Testing

- **Unit:**
  - Scoring rules, dedupe fingerprinting, normalisation.
  - Both source parsers, run against recorded JSON fixtures. Fixtures are trimmed to job fields and contain no personal data.
- **Integration:** `Aspire.Hosting.Testing` starts the AppHost with Azurite and SQL and proves the pipeline: queue → process → stored → one alert, and still one alert when the same job arrives again.
- **No live calls to the BA or Arbeitnow in CI.**

## 6. Milestones

| Milestone | Scope |
|---|---|
| v0.1 local | AppHost, Core, both sources, both Functions, SQL, Telegram alert, unit and integration tests, CI build/test |
| v0.2 live | `azd` deploy to Azure, managed identity, App Insights, CD from GitHub Actions, Web dashboard live |
| v0.3 polish | README with diagram, screenshots and live link, ADRs, cost note |
