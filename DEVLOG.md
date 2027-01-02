### 11-4-2026
Lessons learned
* ROWLOCK - locks rows at row level rather than page level 
* READPAST - allows locked rows to be skipped 
* UPDLOCK - gives rows an update lock so other processes cannot update them 
* Mismatching index priority and ORDER BY priority can result in too many rows being read and given an update lock. 

### 11-5-2026 
Lessons learned 
* Generic host is an app's runtime shell that includes DI container, logging, config, and hosted services. 
* BackgroundService is an abstract class that implements IHostedService 
* .NET Worker template - adds a worker as a hosted service. 
* IOptions can bind to any c# object 

### 11-9-2026
Lessons Learned
* Atomic SQL operations do not need a transaction and the exception should bubble up to the worker
* `dotnet user-secrets set` - sets a user secret that is automatically merged with your appsettings configuration
* IOptions can either be used or first tied to a model class (.Value syntax vs using model class directly)

### 11-10-2026
* In real world scenarios, multiple workers run at once to process jobs. 
* This was simulated by running two instances of the worker on 20 seeded jobs, which correctly resulted in two processes claiming jobs simultaneously. 

### 11-12-2026
* You need to use command definition with dapper to pass in a cancellation token
* Job type and payload will determine what gets done with that job in the future 
* There will be a job handler in the future to handle those jobs
* Complete Async checks LockedBy and status so that a worker can only finish its own job 

### 11-16-2026
* Preserve state by declaring item to be worked above the try catch block 
* Prevent it from being stale by declaring it inside the while loop 

### 11-27-2026
* It is good to separate a repo into various projects within solution. Using a class library for the queue logic is better than having it in the same project as the worker. 
* when building out a worker queue, with Core, Worker, and API, the API and Worker do not know about each other. The Worker processes jobs while the API can be used to see the status of those jobs and to enqueue something. 
* User secrets are a development convenience. They don't exist outside my machine. 
* Environment variables are used elsewhere, and configuring them depends on where the app lives. 
    * docker: use -e or --env flag
    * Kubernetes: stored in Secret and expose as env var (valueFrom...)
    * Azure App Service...etc: config or app-settings page, key vault, or secrets manager
    * linux server: Environment= lines or EnvironmentFile=

### 12-02-2026
* use results.Conflict for a return code when complete has no result, since the id or worker might not exist. 

### 12-03-2026
* testcontainers is an open source library that can spin up temporary Docker containers to test real dependencies that cannot be mocked. 
* IAsyncLifetime is an xUnit interface - it allows you to run async setup and cleanup around tests or fixtures. 
* a 'fixture' is a reusable setup or environment shared acrossed tests. 

### 12-09-2026
* .NET has a SqlConnectionStringBuilder class so that you can create and manage connection strings. 
* Test containers provides the ExecScriptAsync method to execute test scripts. 
* IClassFixture<TFixture> (Testcontainers) lets you spin up a Docker container and share it across al tests within a single test class. 

### 12-26-2026
* you don't need the DI container to get IOptions. Use the static helper Options.Create
* make sure to clean up the table during initialization to avoid leftover data from past tests. Do this using InitializeAsync. 

### 01-01-2027
* when a job fails, it needs to be retried. That is, put it back in Queued status.
* use exponential backoff, meaning wait after each failure to give struggling dependencies time to recover. 
* use jitter, meaning randomize the wait so jobs that fail together don't all retry together. 
* use a max amount of retries and when reached, mark the job as dead. 
* Store TimeSpans in config as "00:00:00" - hh:mm:ss