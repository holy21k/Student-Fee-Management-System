namespace SFMS.API.Controllers;

[Route("api/reports"), Authorize(Roles = Staff)]
public class ReportsController(Reports reports) : Endpoint
{
    [HttpGet("collections")]
    public Task<CollectionReport> Collections(DateOnly? from, DateOnly? to) =>
        reports.Collections(from, to);
}
