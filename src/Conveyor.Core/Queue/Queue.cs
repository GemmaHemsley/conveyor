using Dapper; 
using Microsoft.Data.SqlClient; 
using Microsoft.Extensions.Options; 

namespace Conveyor.Core;

public interface IJobQueue
{
    Task<QueueItem?> TryDequeueAsync(string workerId, CancellationToken ct); 
    Task<bool> CompleteAsync(long jobId, string workerId, CancellationToken ct);
    Task FailAsync(long jobId, string workerId, string error, CancellationToken ct); 
    Task<JobStatus?> GetJobAsync(long id, CancellationToken ct); 
}

public sealed class SqlJobQueue : IJobQueue
{
    private readonly QueueOptions _options; 
 
    public SqlJobQueue(IOptions<QueueOptions> options) => _options = options.Value; 

    private SqlConnection Open () => new SqlConnection(_options.ConnectionString); 

    private const string _completeSql = """
                UPDATE dbo.Jobs 
                SET Status = 'Complete', 
                CompletedAt = SYSUTCDATETIME()
                WHERE Id = @JobId 
                AND Status = 'Processing'
                AND LockedBy = @WorkerId
    """;

    private const string  _dequeueSql = """                
                WITH next AS (
                    SELECT TOP (1) *
                    FROM dbo.Jobs WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE Status = 'Queued' AND RunAfter <= SYSUTCDATETIME()
                    ORDER BY Priority DESC, Id
                )
                UPDATE next
                SET Status = 'Processing', 
                    LockedBy = @WorkerId,
                    LockedAt = SYSUTCDATETIME(), 
                    Attempts = Attempts + 1
                OUTPUT inserted.Id, inserted.JobType, inserted.Payload
               
                """; 
    
    private const string _failSql = """
                UPDATE dbo.Jobs
                SET Status = 'Failed', LastError = @Error
                WHERE Id = @JobId
                AND Status = 'Processing'
                AND LockedBy = @WorkerId
            """;

    private const string _getJobSql = """
            SELECT Id, Status, Attempts 
            FROM dbo.Jobs
            WHERE Id = @JobId

    """;
    public async Task<QueueItem?> TryDequeueAsync(string workerId, CancellationToken ct)
    {
        using (var connection = Open())
        {
            await connection.OpenAsync(ct);            
                
            return await connection.QuerySingleOrDefaultAsync<QueueItem>(new CommandDefinition(
                                                                _dequeueSql, 
                                                                new {WorkerId = workerId}, 
                                                                cancellationToken: ct));               
        }
    }

    public async Task<bool> CompleteAsync(long jobId, string workerId, CancellationToken ct)
    {
        using (var connection = Open())
        {
            await connection.OpenAsync(ct);

            var rowsAffected = await connection.ExecuteAsync(
                    new CommandDefinition(
                        _completeSql,
                            new {JobId = jobId, WorkerId = workerId},
                            cancellationToken: ct
                    ));

            return rowsAffected > 0;
        }
    }

    public async Task FailAsync(long jobId, string workerId, string error, CancellationToken ct)
    {
        using (var connection = Open())
        {
            await connection.OpenAsync(ct);

            var rowsAffected = await connection.ExecuteAsync(
                    new CommandDefinition(
                        _failSql,
                            new {JobId = jobId, WorkerId = @workerId, Error = error},
                            cancellationToken: ct
                    ));            
        }
    }

    public async Task<JobStatus?> GetJobAsync(long jobId, CancellationToken ct)
    {
        using (var connection = Open())
        {
            await connection.OpenAsync(ct); 
            return await connection.QuerySingleOrDefaultAsync<JobStatus>(new CommandDefinition( 
                                                                        _getJobSql, 
                                                                        new {JobId = jobId},
                                                                        cancellationToken: ct));
        }
    }

}