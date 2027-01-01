using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SFMS.Domain;
using SFMS.Infrastructure;

namespace SFMS.Tests;

public class FinancialScenarios(SchoolFactory factory) : IClassFixture<SchoolFactory>
{
    async Task<HttpClient> Login(string name)
    {
        var c = factory.CreateClient();
        var response = await c.PostAsJsonAsync("/api/auth/login", new Login(name, "Testing2026!"));
        response.EnsureSuccessStatusCode();
        c.DefaultRequestHeaders.Authorization = new(
            "Bearer",
            (await response.Content.ReadFromJsonAsync<Session>())!.Token
        );
        return c;
    }

    [Fact]
    public async Task RollbackAfterCreatingUser()
    {
        using var admin = await Login("admin");
        var result = await admin.PostAsJsonAsync(
            "/api/parents",
            new ParentInput("rollback", "Rollback", "0900000000", [-5], "Testing2026!")
        );
        Assert.Equal(400, (int)result.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Username == "rollback"));
    }

    [Fact]
    public async Task CurrentYearAndHouseholds()
    {
        using var admin = await Login("admin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var old = await db.AcademicYear.AsNoTracking().SingleAsync(y => y.IsCurrent);
        var response = await admin.PostAsJsonAsync(
            "/api/academic-years",
            new YearInput("New selection", Today, Today.AddMonths(9), true)
        );
        response.EnsureSuccessStatusCode();
        Assert.Equal(
            "New selection",
            (await db.AcademicYear.AsNoTracking().SingleAsync(y => y.IsCurrent)).Name
        );
        (
            await admin.PostAsJsonAsync(
                "/api/academic-years",
                new YearInput(old.Name, old.StartDate, old.EndDate, true, old.AcademicYearId)
            )
        ).EnsureSuccessStatusCode();
        var id = await db
            .Student.Where(s => s.UserId != null)
            .Select(s => s.StudentId)
            .SingleAsync();
        (
            await admin.PostAsJsonAsync(
                "/api/parents",
                new ParentInput("second", "Second Parent", "0900000000", [id], "Testing2026!")
            )
        ).EnsureSuccessStatusCode();
        Assert.Equal(2, await db.StudentParent.CountAsync(l => l.StudentId == id));
        using var second = await Login("second");
        var data = await second.GetFromJsonAsync<JsonNode>("/api/dashboard");
        Assert.Single(data!["invoices"]!.AsArray());
        Assert.Empty(data["notifications"]!.AsArray());
    }

    [Fact]
    public async Task AtomicBalanceAndReports()
    {
        using var f = await Login("finance");
        using var admin = await Login("admin");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
        var n = await db.PaymentNotification.AsNoTracking().SingleAsync();
        var invoice = await db.Invoice.AsNoTracking().SingleAsync(i => i.InvoiceId == n.InvoiceId);
        var current = await admin.GetFromJsonAsync<JsonNode>("/api/dashboard");
        var initial = current!["dashboard"]!;
        var yearTotal = await db.InvoiceLine.SumAsync(l => l.Amount);
        Assert.Equal(yearTotal, initial["billed"]!.GetValue<decimal>());
        Assert.Equal(
            yearTotal
                - await db.Discount.SumAsync(d => d.Amount)
                - await db.Payment.SumAsync(p => p.Amount),
            initial["outstanding"]!.GetValue<decimal>()
        );
        Assert.Equal(
            initial["outstanding"]!.GetValue<decimal>(),
            initial["grades"]!.AsArray().Sum(x => x!["amount"]!.GetValue<decimal>())
        );
        var balance = (
            await scope.ServiceProvider.GetRequiredService<Billing>().Totals(invoice.InvoiceId)
        );
        var full = balance.net - balance.paid;
        string url =
            "/api/reports/collections?from="
            + Today.ToString("yyyy-MM-dd")
            + "&to="
            + Today.ToString("yyyy-MM-dd");
        var before = (await f.GetFromJsonAsync<CollectionReport>(url))!;
        (
            await f.PostAsJsonAsync(
                "/api/payments",
                new Deposit(invoice.InvoiceId, full, "Bank Deposit", Today, "PAY-TEST")
            )
        ).EnsureSuccessStatusCode();
        var after = (await f.GetFromJsonAsync<CollectionReport>(url))!;
        Assert.Equal(before.Total + full, after.Total);
        Assert.Equal(before.Cash, after.Cash);
        Assert.Equal(before.Bank + full, after.Bank);
        Assert.All(after.Rows, r => Assert.Equal(Today, DateOnly.FromDateTime(r.PaidOn)));
        var dashboard = (await admin.GetFromJsonAsync<JsonNode>("/api/dashboard"))!["dashboard"]!;
        Assert.Equal(
            initial["collected"]!.GetValue<decimal>() + full,
            dashboard["collected"]!.GetValue<decimal>()
        );
        Assert.Equal(
            initial["outstanding"]!.GetValue<decimal>() - full,
            dashboard["outstanding"]!.GetValue<decimal>()
        );
        var path = $"/api/payment-notifications/{n.NotificationId}/review";
        Assert.Equal(400, (int)(await f.PostAsJsonAsync(path, new Decision("Approve"))).StatusCode);
        Assert.Equal("Pending", (await db.PaymentNotification.AsNoTracking().SingleAsync()).Status);
        Assert.False(await db.Payment.AnyAsync(p => p.BankReference == n.BankReference));
        int pid = await db
            .Payment.Where(p => p.BankReference == "PAY-TEST")
            .Select(p => p.PaymentId)
            .SingleAsync();
        (
            await f.PostAsJsonAsync(
                $"/api/payments/{pid}/void",
                new Decision("Void", "Test cancellation")
            )
        ).EnsureSuccessStatusCode();
        Assert.Equal(before.Total, (await f.GetFromJsonAsync<CollectionReport>(url))!.Total);
        Assert.Equal(
            404,
            (int)
                (
                    await f.GetAsync(
                        "/api/receipts/"
                            + (await db.Receipt.SingleAsync(r => r.PaymentId == pid)).ReceiptId
                    )
                ).StatusCode
        );
        var decisions = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => f.PostAsJsonAsync(path, new Decision("Approve")))
        );
        Assert.Single(decisions, x => x.IsSuccessStatusCode);
        Assert.Single(decisions, x => (int)x.StatusCode == 409);
        var numbers = await db
            .Receipt.OrderBy(r => r.ReceiptId)
            .Select(r => r.ReceiptNo)
            .ToListAsync();
        Assert.Equal(Enumerable.Range(1, numbers.Count).Select(i => $"RCT-{i:D8}"), numbers);
        Assert.Equal(await db.Payment.CountAsync(), numbers.Count);
        Assert.Equal(
            0m,
            (
                await f.GetFromJsonAsync<CollectionReport>("/api/reports/collections?to=2000-01-01")
            )!.Total
        );
    }
}
