using Dapper; 
using Microsoft.Data.SqlClient; 

public class SchemaSmokeTests(MsSqlContainerFixture fixture) : IClassFixture<MsSqlContainerFixture>
{
    [Fact]
    public async Task Jobs_table_starts_empty()
    {
        // arrange
        await using var connection = new SqlConnection(fixture.ConnectionString); 
        // act
        var count = await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Jobs"); 
        // assert
        Assert.Equal(0, count); 
    }    
}