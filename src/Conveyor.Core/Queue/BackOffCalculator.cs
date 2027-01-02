using Microsoft.Extensions.Options; 
namespace Conveyor.Core;

public interface IBackOffCalculator
{
    TimeSpan GetDelay(int attempts);
}

public sealed class BackOffCalculator(IOptions<QueueOptions> configuration) : IBackOffCalculator 
{
    public TimeSpan GetDelay(int attempts)
    {
        var ceiling = Math.Min(configuration.Value.MaxDelay.TotalSeconds, configuration.Value.BaseDelay.TotalSeconds * Math.Pow(2, (attempts -1))); 
        var delay = Random.Shared.NextDouble() * ceiling; 
        return TimeSpan.FromSeconds(delay); 
    }
}