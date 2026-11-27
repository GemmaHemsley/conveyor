namespace Conveyor.Core; 

public sealed record JobStatus
{
    public long Id {get; init;}
    public string Status {get; init;}  = string.Empty; 
    public int Attempts {get; init;}
}