namespace SFMS.Application;

public record Issue(int TermId, int? GradeId = null, int? StudentId = null, bool Preview = false);

public record Adjustment(int InvoiceId, string Type, decimal Value, string Reason);

public record Deposit(
    int InvoiceId,
    decimal Amount,
    string Method,
    DateOnly PaymentDate,
    string? BankReference = null,
    string? BankName = null
);

public record Decision(string Action, string? Reason = null);

public class Billing(SchoolDbContext db)
{
    public async Task<object> Issue(Issue r, int by)
    {
        if ((r.GradeId == null) == (r.StudentId == null))
            throw new Fault("Select one student or one grade.");
        await Find<Term>(db, r.TermId);
        var students = await (
            from s in db.Student
            join c in db.Section on s.SectionId equals c.SectionId
            where r.StudentId == s.StudentId || r.GradeId == c.GradeId
            select new
            {
                s.StudentId,
                s.StudentNo,
                s.FullName,
                s.Status,
                c.GradeId,
                exists = db.Invoice.Any(i => i.TermId == r.TermId && i.StudentId == s.StudentId),
            }
        ).ToListAsync();
        if (students.Count == 0)
            throw new Fault("No students found.", 404);
        var items = await (
            from f in db.FeeItem
            join t in db.FeeType on f.FeeTypeId equals t.FeeTypeId
            where f.GradeId == students[0].GradeId && f.TermId == r.TermId
            select new
            {
                f.FeeTypeId,
                t.Name,
                f.Amount,
                f.DueDate,
            }
        ).ToListAsync();
        if (items.Count == 0)
            throw new Fault("Configure fees for the selected grade and term first.");
        var next = await db.Invoice.MaxAsync(x => (int?)x.InvoiceId) ?? 0;
        var skipped = new List<string>();
        var created = new List<Invoice>();
        foreach (var s in students)
        {
            string? why =
                s.Status != "Active" ? "withdrawn"
                : s.exists ? "already invoiced"
                : items.Count == 0 ? "no applicable fees"
                : null;
            if (why != null)
            {
                skipped.Add($"{s.StudentNo} {s.FullName}: {why}");
                continue;
            }
            created.Add(
                new()
                {
                    StudentId = s.StudentId,
                    IssuedBy = by,
                    InvoiceNo = $"INV-{Today.Year}-{++next:D7}",
                    DueDate = items.Min(f => f.DueDate),
                    TermId = r.TermId,
                }
            );
        }
        if (!r.Preview)
        {
            db.Invoice.AddRange(created);
            await db.SaveChangesAsync();
            foreach (var b in created)
            foreach (var f in items)
                db.InvoiceLine.Add(
                    new()
                    {
                        FeeTypeId = f.FeeTypeId,
                        Amount = f.Amount,
                        InvoiceId = b.InvoiceId,
                    }
                );
            await db.SaveChangesAsync();
        }
        return new
        {
            items,
            skipped,
            eligible = created.Count,
            issued = r.Preview ? 0 : created.Count,
            total = items.Sum(f => f.Amount),
        };
    }

    public async Task<(decimal net, decimal paid)> Totals(int id)
    {
        var net =
            await db.InvoiceLine.Where(x => x.InvoiceId == id).SumAsync(x => x.Amount)
            - await db.Discount.Where(x => x.InvoiceId == id).SumAsync(x => x.Amount);
        var paid = await db
            .Payment.Where(x => x.InvoiceId == id && x.Status == "Valid")
            .SumAsync(x => x.Amount);
        return (net, paid);
    }

    public async Task Discount(Adjustment r, int by)
    {
        var b = await Find<Invoice>(db, r.InvoiceId);
        var (net, paid) = await Totals(b.InvoiceId);
        var amount = DiscountAmount(r.Type, r.Value, net - paid);
        db.Discount.Add(
            new()
            {
                InvoiceId = b.InvoiceId,
                Type = r.Type,
                Value = r.Value,
                Amount = amount,
                Reason = Text(r.Reason),
                AppliedBy = by,
            }
        );
        b.Status = Status(net - amount, paid);
        await db.SaveChangesAsync();
    }

    async Task<string> Reference(string? value, int? approval = null)
    {
        var key = Text(value, 100).ToUpperInvariant();
        if (
            await db.Payment.AnyAsync(p => p.BankReference == key)
            || await db.PaymentNotification.AnyAsync(n =>
                n.BankReference == key && n.NotificationId != approval
            )
        )
            throw new Fault("Bank reference already used.", 409);
        return key;
    }

    static void CheckDate(DateOnly day)
    {
        if (day == default || day > Today)
            throw new Fault("Choose a payment date no later than today.");
    }

    public async Task<string> Pay(Deposit r, int by, int? approval = null)
    {
        var b = await Find<Invoice>(db, r.InvoiceId);
        var (net, paid) = await Totals(b.InvoiceId);
        Money(r.Amount, net - paid);
        CheckDate(r.PaymentDate);
        if (
            r.Method is not ("Cash" or "Bank Deposit")
            || r.Method == "Cash" && !string.IsNullOrWhiteSpace(r.BankReference)
        )
            throw new Fault("Check method and bank reference.");
        var payment = new Payment
        {
            InvoiceId = b.InvoiceId,
            Amount = r.Amount,
            Method = r.Method,
            BankReference = r.Method == "Cash" ? null : await Reference(r.BankReference, approval),
            PaidOn = r.PaymentDate.ToDateTime(TimeOnly.MinValue),
            RecordedBy = by,
        };
        db.Add(payment);
        b.Status = Status(net, paid + r.Amount);
        await db.SaveChangesAsync();
        var last = await db
            .Receipt.OrderByDescending(x => x.ReceiptId)
            .Select(x => x.ReceiptNo)
            .FirstOrDefaultAsync();
        var number = $"RCT-{(last == null ? 1 : long.Parse(last[4..]) + 1):D8}";
        db.Receipt.Add(new() { ReceiptNo = number, PaymentId = payment.PaymentId });
        await db.SaveChangesAsync();
        return number;
    }

    public async Task Void(int id, Decision r, int by)
    {
        var p = await Find<Payment>(db, id);
        if (r.Action != "Void" || p.Status != "Valid")
            throw new Fault("Only valid payments can be voided.", 409);
        var b = await Find<Invoice>(db, p.InvoiceId);
        var (net, paid) = await Totals(b.InvoiceId);
        p.VoidReason = Text(r.Reason);
        p.VoidedBy = by;
        p.VoidedOn = DateTime.UtcNow;
        p.Status = "Voided";
        b.Status = Status(net, paid - p.Amount);
        await db.SaveChangesAsync();
    }

    public async Task Notify(Deposit r, Actor actor)
    {
        var allowed = actor.Scope(db);
        if (
            !await db.Invoice.AnyAsync(i =>
                i.InvoiceId == r.InvoiceId && allowed.Any(s => s.StudentId == i.StudentId)
            )
        )
            throw new Fault("Invoice unavailable.", 404);
        var (net, paid) = await Totals(r.InvoiceId);
        Money(r.Amount, net - paid);
        CheckDate(r.PaymentDate);
        if (r.Method != "Bank Deposit")
            throw new Fault("Bank deposits only.");
        db.PaymentNotification.Add(
            new()
            {
                InvoiceId = r.InvoiceId,
                Amount = r.Amount,
                PaymentDate = r.PaymentDate,
                BankName = Text(r.BankName, 100),
                BankReference = await Reference(r.BankReference),
                SubmittedBy = actor.Id,
            }
        );
        await db.SaveChangesAsync();
    }

    public async Task Review(int id, Decision r, int by)
    {
        var n = await Find<PaymentNotification>(db, id);
        if (n.Status != "Pending")
            throw new Fault("Already processed.", 409);
        if (r.Action == "Reject")
        {
            n.RejectReason = Text(r.Reason);
            n.Status = "Rejected";
        }
        else if (r.Action == "Approve")
        {
            await Pay(
                new(n.InvoiceId, n.Amount, "Bank Deposit", n.PaymentDate, n.BankReference),
                by,
                id
            );
            n.Status = "Approved";
        }
        else
            throw new Fault("Select Approve or Reject.");
        n.ProcessedBy = by;
        n.ProcessedOn = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }
}
