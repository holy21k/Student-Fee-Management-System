using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SFMS.Infrastructure;

public class Pipeline(RequestDelegate next)
{
    public async Task Invoke(HttpContext c, SchoolDbContext db)
    {
        try
        {
            if (!c.Request.Path.StartsWithSegments("/api") || HttpMethods.IsGet(c.Request.Method))
            {
                await next(c);
                return;
            }
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Serialize();
            var original = c.Response.Body;
            await using var buffer = new MemoryStream();
            c.Response.Body = buffer;
            try
            {
                await next(c);
                if (c.Response.StatusCode < 400 || c.Request.Path == "/api/auth/login")
                    await tx.CommitAsync();
            }
            finally
            {
                c.Response.Body = original;
            }
            buffer.Position = 0;
            await buffer.CopyToAsync(original);
        }
        catch (Exception ex) when (!c.Response.HasStarted)
        {
            c.Response.Clear();
            var (code, message) = ex switch
            {
                Fault f => (f.Status, f.Message),
                _ when ex.GetBaseException() is SqlException { Number: 2601 or 2627 } => (
                    409,
                    "Duplicate record. Check the name, login or existing assignment."
                ),
                _ when ex.GetBaseException() is SqlException { Number: 547 or 2628 } => (
                    400,
                    "Invalid value or missing related record."
                ),
                _ => (500, "Operation failed. Check the server log."),
            };
            if (code == 500)
                c.RequestServices.GetRequiredService<ILogger<Pipeline>>()
                    .LogError(ex, "Operation failed");
            await Results.Problem(statusCode: code, detail: message).ExecuteAsync(c);
        }
    }
}
