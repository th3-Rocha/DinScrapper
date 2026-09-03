using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.API.Endpoints;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this WebApplication app)
    {
        app.MapGet("/api/jobs", async (AppDbContext db) =>
        {
            var jobs = await db.Jobs
                .OrderByDescending(j => j.DateScraped)
                .ToListAsync();

            return Results.Ok(jobs);
        });

        app.MapDelete("/api/jobs", async (AppDbContext db) =>
        {
            var deletedCount = await db.Jobs.ExecuteDeleteAsync();
            return Results.Ok(new { message = "All jobs deleted successfully.", count = deletedCount });
        });
    }
}
