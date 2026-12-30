namespace SFMS.Application;

public class Seed(SchoolDbContext db, Accounts accounts, Setup setup, Billing billing)
{
    public async Task Run(string password)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Serialize();
        if (await db.Users.AnyAsync())
            return;
        await accounts.Save(new("admin", "Selam Tesfaye", Admin, true, password), -1);
        int officer = await accounts.Save(
            new("finance", "Dawit Alemu", Finance, true, password),
            -1
        );
        int user = await accounts.Save(
            new("student", "Hana Bekele", "Student", true, password),
            -1
        );
        var year = await setup.Year(new("2026/27", new(2026, 9, 1), new(2027, 7, 1), true));
        var terms = await db
            .Term.Where(t => t.AcademicYearId == year)
            .OrderBy(t => t.TermNumber)
            .ToListAsync();
        int tuition = await setup.Catalog("fee-types", new("Tuition")),
            books = await setup.Catalog("fee-types", new("Books"));
        List<int> children = [];
        var names = new[]
        {
            "Hana Bekele",
            "Abel Bekele",
            "Sara Girma",
            "Noah Tesfaye",
            "Meron Alemu",
            "Samuel Taye",
            "Liya Hailu",
            "Kaleb Yosef",
        };
        for (int g = 0; g < 4; g++)
        {
            int grade = await setup.Catalog("grades", new($"Grade {5 + g}"));
            for (int j = 0; j < 2; j++)
            {
                var section = await setup.Catalog("sections", new(j == 0 ? "A" : "B", 0, grade));
                children.Add(
                    await setup.Enroll(
                        new(
                            names[g * 2 + j],
                            j == 0 ? "Female" : "Male",
                            new(2015 - g, 5, 5),
                            section,
                            "Active",
                            children.Count == 0 ? user : null
                        )
                    )
                );
            }
            foreach (var t in terms)
            {
                await setup.Price(
                    new(
                        grade,
                        t.TermId,
                        tuition,
                        10000 + g * 1000,
                        Today.AddDays(g % 2 == 0 ? -8 : 14)
                    )
                );
                await setup.Price(new(grade, t.TermId, books, 500, Today.AddDays(21)));
            }
            await billing.Issue(new(terms[0].TermId, grade), officer);
        }
        await accounts.Parent(
            new("parent", "Bekele Taye", "0900000001", children.Take(2).ToArray(), password)
        );
        await accounts.Parent(
            new("guardian", "Selam Girma", "0900000002", [children[2]], password)
        );
        var parent = await db.Users.SingleAsync(u => u.Username == "parent");
        var invoices = await db.Invoice.OrderBy(i => i.StudentId).ToListAsync();
        await billing.Discount(new(invoices[0].InvoiceId, "Fixed", 500, "Scholarship"), officer);
        for (int i = 0; i < 6; i++)
            await billing.Pay(
                new(
                    invoices[i].InvoiceId,
                    2000 + i * 500,
                    i % 2 == 0 ? "Cash" : "Bank Deposit",
                    Today.AddMonths(-i),
                    i % 2 == 0 ? null : "DEMO-" + i
                ),
                officer
            );
        await billing.Notify(
            new(invoices[0].InvoiceId, 1000, "Bank Deposit", Today, "DEMO-100", "Sample Bank"),
            new(parent.UserId, "Parent")
        );
        await tx.CommitAsync();
    }
}
