global using Microsoft.AspNetCore.Authorization;
global using Microsoft.AspNetCore.Mvc;
global using SFMS.Application;
global using static SFMS.Application.Rules;

namespace SFMS.API.Controllers;

[ApiController, Authorize]
public abstract class Endpoint : ControllerBase
{
    protected Actor Me =>
        new(int.Parse(User.FindFirst("sub")!.Value), User.FindFirst("role")!.Value);
}

[Route("api/auth")]
public class AuthController(Accounts accounts) : Endpoint
{
    [HttpPost("login"), AllowAnonymous]
    public async Task<IActionResult> Login(Login r)
    {
        var s = await accounts.Login(r);
        return s == null
            ? Problem("Invalid credentials or temporarily locked account.", statusCode: 401)
            : Ok(s);
    }

    [HttpPost("password")]
    public async Task<IActionResult> Password(Change r)
    {
        await accounts.ChangePassword(Me.Id, r);
        return NoContent();
    }
}

[Route("api"), Authorize(Roles = Admin)]
public class AdministrationController(Setup setup, Accounts accounts) : Endpoint
{
    [HttpPost("users")]
    public async Task<object> UserAccount(AccountInput r) =>
        new { id = await accounts.Save(r, Me.Id) };

    [HttpPost("parents")]
    public async Task<object> Guardian(ParentInput r) => new { id = await accounts.Parent(r) };

    [HttpPost("academic-years")]
    public async Task<object> Year(YearInput r) => new { id = await setup.Year(r) };

    [HttpPost("grades")]
    public async Task<object> Grade(Named r) => new { id = await setup.Catalog("grades", r) };

    [HttpPost("sections")]
    public async Task<object> Section(Named r) => new { id = await setup.Catalog("sections", r) };

    [HttpPost("fee-types")]
    public async Task<object> TypeName(Named r) => new { id = await setup.Catalog("fee-types", r) };

    [HttpDelete("grades/{id:int}")]
    public async Task<IActionResult> Remove(int id)
    {
        await setup.RemoveGrade(id);
        return NoContent();
    }

    [HttpPost("students")]
    public async Task<object> Student(Enrollment r) => new { id = await setup.Enroll(r) };

    [HttpPost("fee-items")]
    public async Task<object> Price(Price r) => new { id = await setup.Price(r) };
}

[Route("api")]
public class LedgerController(Queries queries, Billing billing) : Endpoint
{
    [HttpGet("setup")]
    public Task<object> Setup() => queries.Setup(Me);

    [HttpGet("dashboard")]
    public Task<object> Dashboard() => queries.Ledger(Me);

    [HttpGet("invoices/{id:int}")]
    public Task<object> Invoice(int id) => queries.Ledger(Me, invoiceId: id);

    [HttpGet("statements/{id:int}")]
    public Task<object> Statement(int id) => queries.Ledger(Me, id);

    [HttpGet("receipts/{id:int}")]
    public async Task<IActionResult> Receipt(int id) =>
        File(await queries.Pdf(Me, id), "application/pdf", $"receipt-{id}.pdf");

    [HttpPost("payment-notifications"), Authorize(Roles = Family)]
    public async Task<IActionResult> Submit(Deposit r)
    {
        await billing.Notify(r, Me);
        return NoContent();
    }
}

[Route("api"), Authorize(Roles = Finance)]
public class FinanceController(Billing billing) : Endpoint
{
    [HttpPost("invoices")]
    public Task<object> Generate(Issue r) => billing.Issue(r, Me.Id);

    [HttpPost("discounts")]
    public async Task<IActionResult> Apply(Adjustment r)
    {
        await billing.Discount(r, Me.Id);
        return NoContent();
    }

    [HttpPost("payments")]
    public async Task<object> Pay(Deposit r) => new { receiptNo = await billing.Pay(r, Me.Id) };

    [HttpPost("payments/{id:int}/void")]
    public async Task<IActionResult> Void(int id, Decision r)
    {
        await billing.Void(id, r, Me.Id);
        return NoContent();
    }

    [HttpPost("payment-notifications/{id:int}/review")]
    public async Task<IActionResult> Review(int id, Decision r)
    {
        await billing.Review(id, r, Me.Id);
        return NoContent();
    }
}
