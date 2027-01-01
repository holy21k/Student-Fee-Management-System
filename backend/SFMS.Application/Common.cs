global using Microsoft.EntityFrameworkCore;
global using static SFMS.Application.Rules;
global using SFMS.Domain;
global using SFMS.Infrastructure;

namespace SFMS.Application;

public sealed class Fault(string message, int status = 400) : Exception(message)
{
    public int Status => status;
}

public static class Rules
{
    public const string Admin = "Administrator",
        Finance = "FinanceOfficer",
        Family = "Parent,Student",
        Staff = Admin + "," + Finance;
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    public static string Text(string? s, int length = 255)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Trim().Length > length)
            throw new Fault($"Required text must be 1–{length} characters.");
        return s.Trim();
    }

    public static decimal Money(decimal amount, decimal limit = 99999999.99m)
    {
        if (
            amount <= 0
            || amount > Math.Min(limit, 99999999.99m)
            || decimal.Round(amount, 2) != amount
        )
            throw new Fault(
                "Enter a positive ETB amount within the balance, with up to two decimals."
            );
        return amount;
    }

    public static string Status(decimal net, decimal paid) =>
        net == paid ? "Paid"
        : paid > 0 ? "Partially Paid"
        : "Unpaid";

    public static string Display(string status, DateOnly due) =>
        status != "Paid" && due < Today ? "Overdue" : status;

    public static decimal DiscountAmount(string type, decimal value, decimal balance)
    {
        Money(value);
        return Money(
            type switch
            {
                "Percentage" when value <= 100 => decimal.Round(
                    balance * value / 100,
                    2,
                    MidpointRounding.AwayFromZero
                ),
                "Fixed" => value,
                _ => throw new Fault("Choose Fixed or a percentage up to 100."),
            },
            balance
        );
    }

    public static async Task<T> Find<T>(SchoolDbContext db, int id)
        where T : class =>
        await db.Set<T>().FindAsync(id) ?? throw new Fault("Record not found.", 404);
}

public record Actor(int Id, string Role)
{
    public IQueryable<Student> Scope(SchoolDbContext db) =>
        Role switch
        {
            Admin or Finance => db.Student,
            "Student" => db.Student.Where(s => s.UserId == Id),
            "Parent" => db.Student.Where(s =>
                db.StudentParent.Any(l =>
                    l.StudentId == s.StudentId
                    && db.Parent.Any(p => p.ParentId == l.ParentId && p.UserId == Id)
                )
            ),
            _ => db.Student.Where(s => false),
        };
}
