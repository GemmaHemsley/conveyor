using Conveyor.Core; 
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options; 
using Dapper; 

public class QueueTests(MsSqlContainerFixture fixture) : IClassFixture<MsSqlContainerFixture>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var deleteSql = "DELETE FROM dbo.Jobs"; 
        await connection.ExecuteAsync(deleteSql); 
    }
    public async Task DisposeAsync() {}
    private readonly IJobQueue _sut = new SqlJobQueue(Options.Create(new QueueOptions {ConnectionString = fixture.ConnectionString})); 
    
    [Fact]
    public async Task Dequeue_returns_null_on_empty_queue()
    {
        // arrange 
        // act 
        var result = await _sut.TryDequeueAsync("worker-1", default);

        // assert
        Assert.Null(result); 
    }


    [Fact]
    public async Task Dequeue_honors_priority ()
    {
        // arrange 
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority)
                    VALUES ('TestJob', 'n:1', 1), 
                            ('TestJob', 'n:5', 5)"; 

        await connection.ExecuteAsync(sql); 

        // act
        var result = await _sut.TryDequeueAsync("worker-1", default); 

        // assert
        Assert.NotNull(result); 
        Assert.Equal("n:5", result.Payload); 
    }

    [Fact]
    public async Task Dequeue_honors_priority_uses_id_as_tiebreaker ()
    {
        // arrange 
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority)
                    VALUES ('TestJob', 'n:1', 1), 
                            ('TestJob', 'n:2', 1)"; 

        await connection.ExecuteAsync(sql); 

        // act
        var result = await _sut.TryDequeueAsync("worker-1", default); 

        // assert
        Assert.NotNull(result); 
        Assert.Equal("n:1", result.Payload); 
    }

    [Fact]
    public async Task Dequeue_skips_jobs_with_future_run_after()
    {
        // arrange 
         await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority, RunAfter)
                    VALUES ('TestJob', 'n:1', 1, '3000-01-01'), 
                            ('TestJob', 'n:2', 1, '2000-01-01')"; 
        
        await connection.ExecuteAsync(sql); 

        // act 
        var result = await _sut.TryDequeueAsync("worker-1", default); 

        // assert 
        Assert.NotNull(result); 
        Assert.Equal("n:2", result.Payload); 
    }

    [Fact]
    public async Task Dequeue_sets_processing_lockedby_increments_attempts()
    {
        // arrange 
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority)
                    VALUES ('TestJob', 'n:1', 1)";
        await connection.ExecuteAsync(sql); 
                           
        // act 
        var result = await _sut.TryDequeueAsync("worker-1", default); 

        // assert
        Assert.NotNull(result); 

        // the dequeue changed the row, so read the row back by the id we were given
        var job = await connection.QuerySingleAsync<Job>(new CommandDefinition(
            "SELECT Id, Status, Attempts, LockedBy FROM dbo.Jobs WHERE Id = @Id",
            new { Id = result.Id },
            cancellationToken: default));

        Assert.Equal("worker-1", job.LockedBy);
        Assert.Equal("Processing", job.Status);
        Assert.Equal(1, job.Attempts);
    }

    [Fact] public async Task Complete_sets_status_and_returns_true()
    {
        // arrange 
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority)
                    VALUES ('TestJob', 'n:1', 1)";
        await connection.ExecuteAsync(sql); 

        // act
        var job = await _sut.TryDequeueAsync("worker-1", default); 

        var isCompleted = await _sut.CompleteAsync(job.Id, "worker-1", default); 

        var jobRow = await connection.QuerySingleAsync<Job>(new CommandDefinition(
            "SELECT Status FROM dbo.Jobs WHERE Id = @Id",
            new { Id = job.Id },
            cancellationToken: default));

        // assert
        Assert.True(isCompleted); 
        Assert.Equal("Complete", jobRow.Status);         

    }

    [Fact]
    public async Task Fail_sets_status_and_error()
    {
         // arrange 
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        var sql = @$"INSERT INTO dbo.Jobs (JobType, Payload, Priority)
                    VALUES ('TestJob', 'n:1', 1)";
        await connection.ExecuteAsync(sql); 

        // act
        var job = await _sut.TryDequeueAsync("worker-1", default); 
        await _sut.FailAsync(job.Id, "worker-1", "Test Exception", default); 
        var jobRow = await connection.QuerySingleAsync<Job>(new CommandDefinition(
            "SELECT Status, LastError FROM dbo.Jobs WHERE Id = @Id",
            new { Id = job.Id },
            cancellationToken: default));

        // assert
        Assert.Equal("Test Exception", jobRow.LastError); 
        Assert.Equal("Failed", jobRow.Status); 
    }
}