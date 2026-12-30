using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SFMS.Infrastructure;

namespace SFMS.Tests;

public class SchoolFactory : WebApplicationFactory<Program>
{
    public readonly string Connection = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("ConnectionStrings__School")
            ?? throw new Exception("Set the SQL Server test connection.")
    )
    {
        InitialCatalog = "SFMS_Test_" + Guid.NewGuid().ToString("N"),
    }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder
            .UseEnvironment("Development")
            .UseSetting("ConnectionStrings:School", Connection)
            .UseSetting("DemoPassword", "Testing2026!")
            .UseSetting(
                "JwtKey",
                Convert.ToBase64String(
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)
                )
            );
    }

    public override async ValueTask DisposeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        if (
            db.Database.GetConnectionString() == Connection
            && db.Database.GetDbConnection().Database.StartsWith("SFMS_Test_")
        )
            await db.Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }
}

public class Integration : IClassFixture<SchoolFactory>
{
    readonly SchoolFactory factory;

    public Integration(SchoolFactory factory)
    {
        this.factory = factory;
    }

    async Task<HttpClient> As(string username, string password = "Testing2026!")
    {
        var c = factory.CreateClient();
        var r = await Post(c, "auth/login", new { username, password });
        c.DefaultRequestHeaders.Authorization = new("Bearer", r["token"]!.ToString());
        return c;
    }

    static async Task<JsonNode> Read(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonNode.Parse(string.IsNullOrEmpty(body) ? "{}" : body)!;
    }

    static async Task<JsonNode> Post(HttpClient c, string route, object input) =>
        await Read(await c.PostAsJsonAsync("/api/" + route, input));

    static async Task<JsonNode> Get(HttpClient c, string route) =>
        await Read(await c.GetAsync("/api/" + route));

    static async Task Reject(HttpClient c, string route, object input, int status = 400) =>
        Assert.Equal(status, (int)(await c.PostAsJsonAsync("/api/" + route, input)).StatusCode);

    static int Id(JsonNode n, string key = "id") => n[key]!.GetValue<int>();

    static JsonNode Bill(JsonNode data, int id) =>
        data["invoices"]!.AsArray().Single(x => Id(x!, "invoiceId") == id)!;

    [Fact]
    public async Task Authentication()
    {
        var c = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/dashboard")).StatusCode);
        var admin = await As("admin");
        var info = new AccountInput("testLogin", "Test User", "Student", true, "Valid123");
        int uid = Id(await Post(admin, "users", info));
        var listed = (await Get(admin, "setup"))["users"]!
            .AsArray()
            .Single(x => Id(x!, "userId") == uid)!;
        Assert.Equal("testLogin", listed["username"]!.ToString());
        Assert.Null(listed["passwordHash"]);
        await Reject(admin, "users", info, 409);
        using var student = await As("testLogin", "Valid123");
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(
            student.DefaultRequestHeaders.Authorization!.Parameter
        );
        Assert.InRange((jwt.ValidTo - DateTime.UtcNow).TotalSeconds, 3590, 3600);
        Assert.Equal("Student", jwt.Claims.Single(c => c.Type == "role").Value);
        Assert.Equal(uid.ToString(), jwt.Subject);
        await Reject(student, "auth/password", new Change("wrong", "Changed123"));
        await Reject(student, "auth/password", new Change("Valid123", "weak"));
        await Post(student, "auth/password", new Change("Valid123", "Changed123"));
        await Reject(c, "auth/login", new Login("testLogin", "Valid123"), 401);
        await As("testLogin", "Changed123");
        await Post(admin, "users", info with { UserId = uid, IsActive = false });
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await student.GetAsync("/api/setup")).StatusCode
        );
        await Reject(c, "auth/login", new Login("testLogin", "Changed123"), 401);
        await Post(admin, "users", info with { UserId = uid });
        for (int i = 0; i < 5; i++)
            await Reject(c, "auth/login", new Login("testLogin", "incorrect"), 401);
        await Reject(c, "auth/login", new Login("testLogin", "Changed123"), 401);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var u = await db.Users.SingleAsync(x => x.UserId == uid);
        Assert.NotEqual("Changed123", u.PasswordHash);
        Assert.True(u.LockedUntil > DateTime.UtcNow.AddMinutes(14));
    }

    [Fact]
    public async Task Ownership()
    {
        var admin = await As("admin");
        var finance = await As("finance");
        var parent = await As("parent");
        var student = await As("student");
        var foreign = await Get(await As("guardian"), "dashboard");
        int iid = Id(foreign["invoices"]![0]!, "invoiceId"),
            sid = Id(foreign["invoices"]![0]!, "studentId"),
            rid = Id(foreign["payments"]![0]!, "receiptId");
        foreach (var c in new[] { parent, student })
        {
            foreach (
                var route in new[] { "invoices/" + iid, "receipts/" + rid, "statements/" + sid }
            )
                Assert.Equal(
                    HttpStatusCode.NotFound,
                    (await c.GetAsync("/api/" + route)).StatusCode
                );
            await Reject(
                c,
                "payment-notifications",
                new Deposit(iid, 10, "Bank Deposit", Today, "NO", "Bank"),
                404
            );
            await Reject(c, "grades", new Named("Invalid"), 403);
            await Reject(c, "payments", new Deposit(iid, 1, "Cash", Today), 403);
        }
        await Reject(admin, "payments", new Deposit(iid, 1, "Cash", Today), 403);
        await Reject(admin, "payments/1/void", new Decision("Void", "reason"), 403);
        await Reject(finance, "grades", new Named("Invalid"), 403);
        Assert.Equal(2, (await Get(parent, "setup"))["students"]!.AsArray().Count);
        Assert.Single((await Get(student, "setup"))["students"]!.AsArray());
    }

    [Fact]
    public async Task AdministrationAndBilling()
    {
        var admin = await As("admin");
        var finance = await As("finance");
        int year = Id(
            await Post(
                admin,
                "academic-years",
                new YearInput("Test year", Today, Today.AddYears(1), false)
            )
        );
        var data = await Get(admin, "setup");
        var terms = data["terms"]!.AsArray().Where(x => Id(x!, "academicYearId") == year).ToArray();
        Assert.Equal(2, terms.Length);
        int term = Id(terms[0]!, "termId");
        int g = Id(await Post(admin, "grades", new Named("Test grade")));
        int section = Id(await Post(admin, "sections", new Named("A", 0, g)));
        var input = new Enrollment("Test Student", "Male", Today.AddYears(-10), section, "Active");
        int s = Id(await Post(admin, "students", input));
        await Reject(admin, "students", input with { FullName = " " });
        await Reject(admin, "students", input with { SectionId = -10 });
        int w = Id(await Post(admin, "students", input with { FullName = "Withdrawn" }));
        await Post(admin, "students", input with { StudentId = w, Status = "Withdrawn" });
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await admin.DeleteAsync("/api/grades/" + g)).StatusCode
        );
        var req = new Issue(term, g);
        await Reject(finance, "invoices", req);
        int t = Id(await Post(admin, "fee-types", new Named("Test fee")));
        var price = new Price(g, term, t, 1500, Today.AddDays(-1));
        await Reject(admin, "fee-items", price with { Amount = 0 });
        var fee = Id(await Post(admin, "fee-items", price));
        Assert.Equal(
            1,
            Id(await Post(finance, "invoices", req with { Preview = true }), "eligible")
        );
        var results = await Task.WhenAll(
            Post(finance, "invoices", req),
            Post(finance, "invoices", req)
        );
        Assert.Equal(1, results.Sum(r => Id(r, "issued")));
        await Post(admin, "fee-items", price with { FeeItemId = fee, Amount = 800 });
        var bill = (await Get(finance, "statements/" + s))["invoices"]![0]!;
        Assert.Equal(1500m, bill["balance"]!.GetValue<decimal>());
        Assert.Equal("Overdue", bill["display"]!.ToString());
        Assert.Empty((await Get(finance, "statements/" + w))["invoices"]!.AsArray());
        var other = Id(await Post(admin, "students", input with { FullName = "New charge" }));
        await Post(finance, "invoices", new Issue(term, StudentId: other));
        var newBill = (await Get(finance, "statements/" + other))["invoices"]![0]!;
        Assert.Equal(800m, newBill["total"]!.GetValue<decimal>());
        Assert.NotEqual(newBill["studentNo"]!.ToString(), bill["studentNo"]!.ToString());
        await Post(admin, "students", input with { StudentId = other, Status = "Withdrawn" });
        var existing = (await Get(finance, "statements/" + other))["invoices"]![0]!;
        Assert.Equal(newBill["invoiceNo"]!.ToString(), existing["invoiceNo"]!.ToString());
        Assert.Equal(800m, existing["balance"]!.GetValue<decimal>());
        Assert.Equal("Unpaid", existing["status"]!.ToString());
        Assert.Single(
            (await Get(finance, "invoices/" + Id(newBill, "invoiceId")))["lines"]!.AsArray()
        );
        var repeat = await Post(finance, "invoices", req);
        Assert.Equal(0, Id(repeat, "issued"));
        Assert.Contains("already invoiced", repeat["skipped"]!.ToString());
        Assert.Contains("withdrawn", repeat["skipped"]!.ToString());
        int id = Id(bill, "invoiceId");
        await Reject(finance, "discounts", new Adjustment(id, "Fixed", 1501, "reason"));
        await Reject(finance, "discounts", new Adjustment(id, "Fixed", 1, " "));
        var payment = new Deposit(id, 1000, "Cash", Today);
        await Reject(finance, "payments", payment with { Method = "Bank Deposit" });
        var attempts = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => finance.PostAsJsonAsync("/api/payments", payment))
        );
        Assert.Single(attempts, r => r.IsSuccessStatusCode);
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.BadRequest);
        var after = await Get(finance, "invoices/" + id);
        Assert.Equal(500m, Bill(after, id)["balance"]!.GetValue<decimal>());
        Assert.Equal("Partially Paid", Bill(after, id)["status"]!.ToString());
        await Post(finance, "payments", payment with { Amount = 500 });
        Assert.Equal("Paid", Bill(await Get(finance, "invoices/" + id), id)["status"]!.ToString());
        int pid = Id(after["payments"]![0]!, "paymentId");
        await Reject(finance, $"payments/{pid}/void", new Decision("Void", ""));
        await Post(finance, $"payments/{pid}/void", new Decision("Void", "correction"));
        var final = await Get(finance, "invoices/" + id);
        var voided = final["payments"]!
            .AsArray()
            .Single(p => p!["status"]!.ToString() == "Voided")!;
        Assert.Equal("correction", voided["voidReason"]!.ToString());
        Assert.Equal("Dawit Alemu", voided["voidOfficer"]!.ToString());
        Assert.NotNull(voided["voidedOn"]);
        Assert.Equal(
            HttpStatusCode.MethodNotAllowed,
            (await finance.DeleteAsync($"/api/payments/{pid}/void")).StatusCode
        );
        Assert.Equal(1000m, Bill(final, id)["balance"]!.GetValue<decimal>());
        Assert.Equal(2, final["payments"]!.AsArray().Count);
        await Post(finance, "discounts", new Adjustment(id, "Percentage", 10, "Merit"));
        var adjustment = (await Get(finance, "invoices/" + id))["discounts"]![0]!;
        Assert.Equal("Dawit Alemu", adjustment["officer"]!.ToString());
        Assert.NotNull(adjustment["appliedOn"]);
        Assert.Equal(
            900m,
            Bill(await Get(finance, "invoices/" + id), id)["balance"]!.GetValue<decimal>()
        );
    }

    [Fact]
    public async Task Notification()
    {
        var p = await As("parent");
        var f = await As("finance");
        var before = await Get(p, "dashboard");
        int id = Id(before["invoices"]![0]!, "invoiceId");
        var deposit = new Deposit(id, 20, "Bank Deposit", Today, " ref-44 ", "Demo");
        await Reject(p, "payment-notifications", deposit with { Amount = 999999 });
        await Reject(p, "payment-notifications", deposit with { BankName = "" });
        await Post(p, "payment-notifications", deposit);
        await Reject(p, "payment-notifications", deposit with { BankReference = "REF-44" }, 409);
        await Reject(f, "payments", deposit, 409);
        var route =
            "payment-notifications/"
            + Id((await Get(p, "dashboard"))["notifications"]![0]!, "notificationId")
            + "/review";
        var approval = new Decision("Approve");
        await Post(f, route, approval);
        await Reject(f, route, approval, 409);
        var after = await Get(p, "dashboard");
        var decision = after["notifications"]![0]!;
        Assert.Equal("Approved", decision["status"]!.ToString());
        Assert.NotNull(decision["processedBy"]);
        Assert.NotNull(decision["processedOn"]);
        Assert.Equal(
            Bill(before, id)["balance"]!.GetValue<decimal>() - 20,
            Bill(after, id)["balance"]!.GetValue<decimal>()
        );
        var r = after["payments"]![0]!;
        var pdf = await p.GetByteArrayAsync("/api/receipts/" + Id(r, "receiptId"));
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 5));
        await Post(p, "payment-notifications", deposit with { BankReference = "REJECT-44" });
        route =
            "payment-notifications/"
            + Id((await Get(p, "dashboard"))["notifications"]![0]!, "notificationId")
            + "/review";
        await Reject(f, route, new Decision("Reject"));
        await Post(f, route, new Decision("Reject", "Not received"));
        Assert.Equal(
            "Not received",
            (await Get(p, "dashboard"))["notifications"]![0]!["rejectReason"]!.ToString()
        );
        await Reject(f, route, approval, 409);
    }
}
