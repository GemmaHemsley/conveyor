using Conveyor.Core; 
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.Configure<QueueOptions>(builder.Configuration.GetSection("Queue"));
builder.Services.AddSingleton<IJobQueue, SqlJobQueue>(); 

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/jobs/{id}", async (IJobQueue queue, long id, CancellationToken ct) =>
{
    var job = await queue.GetJobAsync(id, ct); 
    return job is null ? Results.NotFound() : Results.Ok(job);
});

app.Run();


