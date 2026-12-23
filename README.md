# Job Radar

A personal, cloud-native .NET system that collects new .NET jobs in Germany every day from public job APIs, removes duplicates across sources, scores each job against my filters and sends the matches to Telegram. It runs on .NET Aspire and Azure Functions, with SQL Server and an Azure Storage queue in between.

**Status: v0.1 (local).** The whole pipeline runs on one machine through the Aspire AppHost. Hosting on Azure and a public, aggregate-only dashboard of the German .NET job market come in v0.2.

## Architecture

```mermaid
flowchart LR
    subgraph AppHost["Aspire AppHost (local)"]
        direction LR
        MIG["migrations<br/>(EF Core worker, runs once)"]
        subgraph FN["functions (Azure Functions, isolated worker)"]
            FETCH["FetchJobs<br/>timer, daily"]
            PROC["ProcessJob<br/>queue trigger"]
        end
        Q[("raw-jobs<br/>Storage queue (Azurite)")]
        SQL[("jobradar<br/>SQL Server")]
    end
    BA["BA Jobsuche API"] --> FETCH
    AN["Arbeitnow API"] --> FETCH
    FETCH -- "new jobs only" --> Q
    Q --> PROC
    PROC -- "dedupe, score, store" --> SQL
    PROC -- "matches" --> TG["Telegram bot<br/>(or the log)"]
    MIG -. "schema first" .-> SQL
```

- **FetchJobs** runs once a day, asks every source for jobs published since yesterday, skips the ones already stored and puts the rest on the queue. One failing source never stops the others.
- **ProcessJob** handles one job per message. It is idempotent: a job seen twice is stored once and alerted once, the same job from a second source is stored as a duplicate of the first, and a failed alert is retried without a new row. A malformed message ends in `raw-jobs-poison` after 5 attempts.
- **migrations** applies the EF Core migrations and exits; the Functions app starts only after it has finished.

Design decisions are in [docs/adr](docs/adr) and the full design is in [docs/design.md](docs/design.md).

## Run it locally

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), Docker, and [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) v4 (`func`).

```bash
dotnet run --project src/JobRadar.AppHost
```

The Aspire dashboard link is printed in the console. `migrations` should show **Finished** and `functions` **Running**.

To run the fetch now instead of waiting for the timer (this calls the real job APIs, so do it sparingly):

```bash
curl -X POST http://localhost:7071/admin/functions/FetchJobs -H "Content-Type: application/json" -d "{}"
```

### Telegram (optional)

Without Telegram settings, alerts are written to the log. To get them on your phone, create a bot with BotFather and store its token and your chat id in the AppHost user-secrets:

```bash
dotnet user-secrets set Telegram:BotToken <bot-token> --project src/JobRadar.AppHost
dotnet user-secrets set Telegram:ChatId <chat-id> --project src/JobRadar.AppHost
```

The token reaches the Functions app as a secret Aspire parameter. It is never written to the repository.

### Company boards (optional)

The list of companies is a personal setting. It lives in the AppHost user-secrets, never in the repository:

```bash
dotnet user-secrets set Sources:Boards:Greenhouse:0 <board> --project src/JobRadar.AppHost
dotnet user-secrets set Sources:Boards:Teamtailor:0 career.example.com --project src/JobRadar.AppHost
```

| List | Value |
|---|---|
| `Sources:Boards:SmartRecruiters` | `{company}` from `jobs.smartrecruiters.com/{company}` |
| `Sources:Boards:Greenhouse` | `{board}` from `job-boards.greenhouse.io/{board}` |
| `Sources:Boards:Ashby` | `{board}` from `jobs.ashbyhq.com/{board}` |
| `Sources:Boards:Teamtailor` | the career site's host name |

### Feed for another system (optional)

With `Radar:Feed:Enabled=true` on the AppHost, every matching job goes, with its full text, to the `found-jobs` Storage queue. A job can arrive more than once, so the receiver must ignore repeats. `Radar:QueuePort` gives the local queue a fixed port.

## Configuration

Defaults live in [`src/JobRadar.Functions/appsettings.json`](src/JobRadar.Functions/appsettings.json).

| Setting | Default | Meaning |
|---|---|---|
| `Radar:Search:Keywords` | `.NET`, `C#`, `ASP.NET` | What each source is asked for |
| `Radar:Search:MaxPagesPerKeyword` | `5` | Page cap per keyword and source |
| `Radar:Filters:Must` | `.NET`, `C#` | At least one must appear in the title or description |
| `Radar:Filters:Bonus` | `English`, `visa`, `relocation`, `Azure`, `Angular` | +10 to the score each |
| `Radar:Filters:Exclude` | `Werkstudent`, `Working Student`, `Praktikum`, `Internship`, `Ausbildung`, `Trainee` | Any of these in the title rejects the job |
| `Radar:Filters:Cities` | empty (any city) | Allowed cities |
| `Radar:Filters:AllowRemote` | `true` | Remote jobs pass the city filter |
| `Radar:Filters:Threshold` | `50` | Minimum score for an alert. Every job with a must keyword scores 50, so 50 alerts on all of them; raise it to 60 to require at least one bonus word |
| `Radar:FetchSchedule` | `0 0 5 * * *` | Timer cron |

On Azure the schedule is in **UTC** (on your own PC it follows the local time): 05:00 UTC is 06:00 in Berlin in winter and 07:00 in summer. The Functions host reads it from its own settings, so the AppHost passes it as `Radar__FetchSchedule`; set `Radar:FetchSchedule` in the AppHost configuration to change it.

## Data sources

- **[BA Jobsuche](https://github.com/bundesAPI/jobsuche-api)** (Bundesagentur für Arbeit). The API is unofficial and documented by the bundesAPI community. Job Radar calls it once a day, pauses between pages and caps the number of pages. This project is not affiliated with or endorsed by the Bundesagentur für Arbeit.
- **[Arbeitnow](https://www.arbeitnow.com)**, through its public job board API. Thanks to Arbeitnow for offering it.

- **[JobTech JobSearch](https://jobsearch.api.jobtechdev.se)** (Arbetsförmedlingen), the open API behind Platsbanken, for jobs in Sweden.
- **Company job boards**: the public feeds of SmartRecruiters, Greenhouse, Ashby and Teamtailor. Each configured company is its own source, so one broken board never stops the others. Jobs outside `Sources:Boards:Countries` are dropped. The boards list every open job, so the first run for a company takes all of them and later runs only the new ones.

Job Radar stores job metadata only: title, company, city, country, link and the computed score. It stores no descriptions and no personal data.

## Tests

```bash
dotnet test --solution JobRadar.slnx
```

- Unit tests: `Core`, `Sources` (recorded API responses, no network) and `Functions` (Telegram formatting, DI wiring, the queue message contract).
- `JobRadar.Data.Tests` runs the EF Core repository against SQL Server in a Testcontainers container (needs Docker).
- `JobRadar.IntegrationTests` starts the whole AppHost and drives a job through the queue to the database (needs Docker and `func`). It never calls the real job APIs.

CI runs the unit tests first, then the two Docker-based suites in a separate job.

## License

[MIT](LICENSE)
