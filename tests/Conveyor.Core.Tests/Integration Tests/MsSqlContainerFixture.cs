using System; 
using System.Threading.Tasks; 
using Testcontainers.MsSql; 
using Microsoft.Data.SqlClient; 
using Xunit; 

public class MsSqlContainerFixture : IAsyncLifetime 
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build(); 
    public string ConnectionString => new SqlConnectionStringBuilder(_container.GetConnectionString()) {InitialCatalog = "Conveyor"}.ConnectionString; 

    public async Task InitializeAsync()
    { 
        await _container.StartAsync();
        var path = Path.Combine(AppContext.BaseDirectory, "db", "001__jobs.sql");
        var script = await File.ReadAllTextAsync(path); 
        var result = await _container.ExecScriptAsync(script); 

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"Schema script failed: {result.Stderr} {result.Stdout}"); 
        }        
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();     

}