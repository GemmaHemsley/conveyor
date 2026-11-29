# Conveyor

A job queue built on SQL Server, written in .NET 10. Jobs live in a single table. Any number of workers can pull jobs from it at the same time, and each job is claimed by exactly one worker. A small HTTP API reports on job status.

This is a learning project. The goal is to understand how a queue works underneath: locking, atomic updates, worker loops, and dependency injection. It does not wrap an existing queue library.

## How it works

```
 API process                                   Worker process(es)
 ───────────                                   ──────────────────
 GET /jobs/{id}                                 loop: dequeue → work → complete / fail
      │                                                │
      └────────►  IJobQueue (Conveyor.Core)  ◄─────────┘
                          │
                          ▼
                    SQL Server: dbo.Jobs
```

The API and the worker never talk to each other. The `dbo.Jobs` table is where they meet: the worker changes a job's status as it works, and the API reads that status.

### Job lifecycle

```
Queued ──► Processing ──► Complete
                    └───► Failed
```

### The dequeue

Claiming a job is a single atomic statement. A worker can't read a row and then lose a race to update it:

```sql
WITH next AS (
    SELECT TOP (1) *
    FROM dbo.Jobs WITH (UPDLOCK, READPAST, ROWLOCK)
    WHERE Status = 'Queued' AND RunAfter <= SYSUTCDATETIME()
    ORDER BY Priority DESC, Id
)
UPDATE next
SET Status = 'Processing', LockedBy = @WorkerId,
    LockedAt = SYSUTCDATETIME(), Attempts = Attempts + 1
OUTPUT inserted.Id, inserted.JobType, inserted.Payload
```

- `UPDLOCK` takes an update lock on the chosen row, so only one worker can claim it.
- `READPAST` makes other workers skip locked rows instead of waiting.
- `ROWLOCK` keeps the lock to one row, so neighbouring rows stay available.
- An index on `(Status, Priority DESC, Id)` keeps the query from scanning the whole table.

`CompleteAsync` and `FailAsync` only change a job if it's still `Processing` and `LockedBy` matches the calling worker, so a worker can only finish its own jobs. More detail on the hints is in [`docs/queue-design.md`](docs/queue-design.md).

## Projects

| Project | What it is |
|---|---|
| `src/Conveyor.Core` | Class library. Models (`Job`, `QueueItem`, `JobStatus`, `QueueOptions`) and `IJobQueue` / `SqlJobQueue`, which holds all the SQL (via Dapper). |
| `src/Conveyor.Worker` | .NET Worker Service. Polls the queue, processes jobs, and marks them complete or failed. |
| `src/Conveyor.Api` | Minimal API with Swagger UI. Reports job status. |

Both the worker and the API reference Core and register `SqlJobQueue` as `IJobQueue`. Neither one contains SQL.

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server reachable from your machine (a local install or a container works)

### 1. Create the database

Run [`db/001__jobs.sql`](db/001__jobs.sql) against your server. It creates the `Conveyor` database, the `dbo.Jobs` table, and the dequeue index.

The script ends with a few lines that seed three jobs and run a test dequeue inside an open transaction. That leaves one job claimed by `worker-A`. For a clean start, run [`db/dev_reset_and_seed.sql`](db/dev_reset_and_seed.sql) afterwards. It deletes every row and seeds 20 `Echo` jobs, so use it on a dev database only.

### 2. Configure the connection string

The worker and the API each need `Queue:ConnectionString`. Locally, store it with user-secrets so it never lands in the repo. Run these once per project:

```bash
dotnet user-secrets set "Queue:ConnectionString" "Server=localhost,1433;Database=Conveyor;User Id=<user>;Password=<password>;TrustServerCertificate=true" --project src/Conveyor.Worker
dotnet user-secrets set "Queue:ConnectionString" "Server=localhost,1433;Database=Conveyor;User Id=<user>;Password=<password>;TrustServerCertificate=true" --project src/Conveyor.Api
```

User-secrets are only loaded when the environment is `Development` (the launch profiles set this). In a container or on a server, use an environment variable instead. The `:` in the key becomes a double underscore:

```
Queue__ConnectionString=Server=...;Database=Conveyor;...
```

### 3. Run it

```bash
# worker
dotnet run --project src/Conveyor.Worker

# API
dotnet run --project src/Conveyor.Api --launch-profile http
```

You can run several workers at once. Each one claims different jobs, and its id is the machine name plus the process id.

## API

| Method | Route | Returns |
|---|---|---|
| `GET` | `/jobs/{id}` | `200` with `{ id, status, attempts }`, or `404` if no such job |

In Development, Swagger UI is at `http://localhost:5104/swagger`.

## Configuration

Set these under the `Queue` section of `appsettings.json`:

| Key | Default | Used for |
|---|---|---|
| `ConnectionString` | none (set it as a secret) | SQL Server connection |
| `PollInterval` | `00:00:05` | How long a worker waits when the queue is empty |
| `MaxAttempts` | `5` | Not used yet |
| `LockTimeout` | `00:10:00` | Not used yet |

## Status

Working today:
- Dequeue with concurrent workers (verified with two workers and no duplicate claims)
- Complete and fail, with ownership checks
- `GET /jobs/{id}`

Not built yet:
- An enqueue endpoint. For now, add jobs with SQL.
- Retries with backoff, using `Attempts` and `MaxAttempts`
- Reclaiming jobs left `Processing` by a crashed worker, using `LockTimeout`
- Real job handlers chosen by `JobType`. The worker currently only simulates work with a 3-second delay.

Lessons learned along the way are kept in [`DEVLOG.md`](DEVLOG.md).
