using Conveyor.Core; 
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
// Web defaults allow numbers as strings, which makes the OpenAPI schema for `id` "integer or string"
// and confuses Swagger UI. Strict keeps it a plain integer.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
builder.Services.Configure<QueueOptions>(builder.Configuration.GetSection("Queue"));
builder.Services.AddSingleton<IJobQueue, SqlJobQueue>(); 
var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Conveyor API v1"));
}

app.UseHttpsRedirection();

app.MapGet("/jobs/{id}", async (IJobQueue queue, long id, CancellationToken ct) =>
{
    var job = await queue.GetJobAsync(id, ct); 
    return job is null ? Results.NotFound() : Results.Ok(job);
});

app.MapPost("/jobs", async (IJobQueue queue, long id, string workerId, CancellationToken ct) => 
{
    var completed = await queue.CompleteAsync(id, workerId, ct);
    return completed ? Results.NoContent() : Results.Conflict(); 
    
});

app.Run();


