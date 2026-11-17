using Microsoft.Extensions.Options;

namespace conveyor;

public class Worker(ILogger<Worker> logger, IJobQueue jobQueue, IOptions<QueueOptions> configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerId = $"{Environment.MachineName}{Environment.ProcessId}";          
        while (!stoppingToken.IsCancellationRequested)
        {
            QueueItem? item = null;
            try
            {
                item = await jobQueue.TryDequeueAsync(workerId, stoppingToken);

                if (item is  null)
                {
                    await Task.Delay(configuration.Value.PollInterval, stoppingToken); 
                    continue;
                }
                else
                {
                    logger.LogInformation("Dequeued Job {JobId}, Type: {JobType}", item.Id, item.JobType);
                    await Task.Delay(3000, stoppingToken); 
                    var isComplete = await jobQueue.CompleteAsync(item.Id, workerId, stoppingToken); 
                    if(!isComplete){
                        logger.LogWarning("Job {JobId} failed to complete", item.Id); 
                    }
                }
            }
            catch(OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; 
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Worker loop error"); 
                if (item is not null)
                {
                    try
                    {
                        await jobQueue.FailAsync(item.Id, workerId, ex.ToString(), stoppingToken);  
                    }
                    catch(Exception failEx)
                    {
                        logger.LogError(failEx, "Could not mark job {JobId} as failed", item.Id); 
                    }
                }
               
            }
        }
    }
}
