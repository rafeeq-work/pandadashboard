using Microsoft.Data.SqlClient;
using System.Data;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// Endpoint
app.MapGet("/api/competition", async (string name) =>
{
    using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();

    var result = new { FreeParticipations = 0, TotalScanning = 0 };

    // SQL command for free participations
    var sqlFree = @"
        DECLARE @CompetitionName NVARCHAR(250) = @name;
        ;WITH CouponCTE AS (
            SELECT EC.ECouponID
            FROM coc_ECoupons EC
            INNER JOIN coc_EServiceLanguages EL 
                ON EC.EServiceID = EL.EServiceID
            WHERE EL.EService = @CompetitionName
        )
        SELECT COUNT(*) 
        FROM coc_ECouponParticipations P
        WHERE P.KioskID IS NULL
        AND P.ECouponID = (SELECT ECouponID FROM CouponCTE);";

    using (var cmd = new SqlCommand(sqlFree, connection))
    {
        cmd.Parameters.AddWithValue("@name", name);
        result = result with { FreeParticipations = (int)await cmd.ExecuteScalarAsync() };
    }

    // SQL command for total scanning
    var sqlScan = @"
        SELECT COUNT(*) 
        FROM [eCoponPartner].[dbo].[OutboxItems] O
        CROSS APPLY OPENJSON(O.EventData)
            WITH (CompetitionData NVARCHAR(MAX) '$.CompetitionData') AS Ed
        CROSS APPLY OPENJSON(Ed.CompetitionData)
            WITH (CompetitionName NVARCHAR(255) '$.CompetitionName') AS Cd
        WHERE Cd.CompetitionName = @CompetitionName;";

    using (var cmd = new SqlCommand(sqlScan, connection))
    {
        cmd.Parameters.AddWithValue("@CompetitionName", name);
        result = result with { TotalScanning = (int)await cmd.ExecuteScalarAsync() };
    }

    return Results.Ok(result);
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.Run();
