using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace SFMS.Application;

public class Queries(SchoolDbContext db, Billing billing)
{
    public async Task<object> Setup(Actor a)
    {
        bool admin = a.Role == Admin;
        var students = a.Scope(db);
        var users = await db
            .Users.Where(u => admin)
            .Select(u => new
            {
                u.UserId,
                u.FullName,
                u.Username,
                u.Role,
                u.IsActive,
            })
            .ToListAsync();
        var parents = await (
            from p in db.Parent
            join u in db.Users on p.UserId equals u.UserId
            where admin
            select new
            {
                p.ParentId,
                p.Phone,
                u.Username,
                u.FullName,
                studentIds = db
                    .StudentParent.Where(l => l.ParentId == p.ParentId)
                    .Select(l => l.StudentId)
                    .ToList(),
            }
        ).ToListAsync();
        return new
        {
            users,
            parents,
            years = await db
                .AcademicYear.Select(y => new
                {
                    y.AcademicYearId,
                    y.Name,
                    y.StartDate,
                    y.EndDate,
                    y.IsCurrent,
                })
                .ToListAsync(),
            terms = await db
                .Term.Select(t => new
                {
                    t.TermId,
                    t.AcademicYearId,
                    t.TermNumber,
                })
                .ToListAsync(),
            grades = await db.Grade.Select(g => new { id = g.GradeId, g.Name }).ToListAsync(),
            sections = await db
                .Section.Select(s => new
                {
                    id = s.SectionId,
                    s.Name,
                    s.GradeId,
                })
                .ToListAsync(),
            students = await (
                from s in students
                join c in db.Section on s.SectionId equals c.SectionId
                select new
                {
                    s.StudentId,
                    s.StudentNo,
                    s.FullName,
                    s.Status,
                    s.Gender,
                    s.DateOfBirth,
                    s.SectionId,
                    c.GradeId,
                    s.UserId,
                }
            ).ToListAsync(),
            types = await db.FeeType.Select(f => new { id = f.FeeTypeId, f.Name }).ToListAsync(),
            fees = await db
                .FeeItem.Where(f => admin || a.Role == Finance)
                .Select(f => new
                {
                    f.FeeItemId,
                    f.FeeTypeId,
                    f.TermId,
                    f.GradeId,
                    f.Amount,
                    f.DueDate,
                })
                .ToListAsync(),
        };
    }

    public IQueryable<Invoice> Scope(Actor a)
    {
        var students = a.Scope(db);
        return db.Invoice.Where(i => students.Any(s => s.StudentId == i.StudentId));
    }

    public async Task<object> Ledger(Actor a, int? studentId = null, int? invoiceId = null)
    {
        var scope = Scope(a)
            .Where(b =>
                (studentId == null || b.StudentId == studentId)
                && (invoiceId == null || b.InvoiceId == invoiceId)
            );
        if (
            invoiceId != null && !await scope.AnyAsync()
            || studentId != null && !await a.Scope(db).AnyAsync(s => s.StudentId == studentId)
        )
            throw new Fault("Record unavailable.", 404);
        var bills = await (
            from i in scope
            join s in db.Student on i.StudentId equals s.StudentId
            join sec in db.Section on s.SectionId equals sec.SectionId
            select new
            {
                i.InvoiceId,
                i.InvoiceNo,
                i.StudentId,
                s.StudentNo,
                s.FullName,
                sec.GradeId,
                i.TermId,
                i.DueDate,
                i.IssuedOn,
                i.IssuedBy,
                i.Status,
                total = db.InvoiceLine.Where(l => l.InvoiceId == i.InvoiceId).Sum(l => l.Amount),
                discount = db.Discount.Where(d => d.InvoiceId == i.InvoiceId).Sum(d => d.Amount),
                paid = db
                    .Payment.Where(p => p.InvoiceId == i.InvoiceId && p.Status == "Valid")
                    .Sum(p => p.Amount),
            }
        ).ToListAsync();
        var lines = await (
            from l in db.InvoiceLine
            join i in scope on l.InvoiceId equals i.InvoiceId
            join t in db.FeeType on l.FeeTypeId equals t.FeeTypeId
            select new
            {
                l.InvoiceId,
                l.Amount,
                t.Name,
            }
        ).ToListAsync();
        var discounts = await (
            from d in db.Discount
            join i in scope on d.InvoiceId equals i.InvoiceId
            join u in db.Users on d.AppliedBy equals u.UserId
            select new
            {
                d.InvoiceId,
                d.Type,
                d.Value,
                d.Amount,
                d.AppliedOn,
                d.Reason,
                officer = u.FullName,
            }
        ).ToListAsync();
        var payments = await (
            from p in db.Payment
            join i in scope on p.InvoiceId equals i.InvoiceId
            join r in db.Receipt on p.PaymentId equals r.PaymentId
            join u in db.Users on p.RecordedBy equals u.UserId
            orderby r.ReceiptId descending
            select new
            {
                p.InvoiceId,
                p.PaymentId,
                p.Amount,
                p.Method,
                p.PaidOn,
                p.Status,
                p.VoidReason,
                p.VoidedBy,
                p.VoidedOn,
                voidOfficer = db
                    .Users.Where(v => v.UserId == p.VoidedBy)
                    .Select(v => v.FullName)
                    .FirstOrDefault(),
                p.BankReference,
                r.ReceiptId,
                r.ReceiptNo,
                r.IssuedOn,
                officer = u.FullName,
            }
        ).ToListAsync();
        var notifications = await (
            from n in db.PaymentNotification
            join i in scope on n.InvoiceId equals i.InvoiceId
            where a.Role == Finance || n.SubmittedBy == a.Id
            orderby n.NotificationId descending
            select new
            {
                n.NotificationId,
                n.InvoiceId,
                n.Amount,
                n.BankName,
                n.BankReference,
                n.PaymentDate,
                n.Status,
                n.RejectReason,
                n.ProcessedBy,
                n.ProcessedOn,
                n.SubmittedBy,
                n.SubmittedOn,
            }
        ).ToListAsync();
        var phones = await (
            from l in db.StudentParent
            join p in db.Parent on l.ParentId equals p.ParentId
            where a.Role == Finance || a.Role == Admin
            select new { l.StudentId, p.Phone }
        ).ToListAsync();
        var current = await db
            .Term.Where(t =>
                db.AcademicYear.Any(y => y.AcademicYearId == t.AcademicYearId && y.IsCurrent)
            )
            .Select(t => t.TermId)
            .ToListAsync();
        var year = bills.Where(i => current.Contains(i.TermId)).ToList();
        var billed = year.Sum(i => i.total);
        var collected = year.Sum(i => i.paid);
        var net = billed - year.Sum(i => i.discount);
        return new
        {
            lines,
            discounts,
            payments,
            notifications,
            phones,
            invoices = bills.Select(i => new
            {
                i.InvoiceId,
                i.InvoiceNo,
                i.StudentId,
                i.StudentNo,
                i.FullName,
                i.GradeId,
                i.TermId,
                i.DueDate,
                i.IssuedOn,
                i.IssuedBy,
                i.Status,
                i.total,
                i.discount,
                i.paid,
                balance = i.total - i.discount - i.paid,
                display = Display(i.Status, i.DueDate),
                days = i.Status == "Paid" ? 0 : Math.Max(0, Today.DayNumber - i.DueDate.DayNumber),
            }),
            dashboard = new
            {
                billed,
                net,
                collected,
                outstanding = net - collected,
                percentage = net == 0 ? 0 : decimal.Round(100 * collected / net, 1),
                grades = year.GroupBy(x => x.GradeId)
                    .Select(g => new
                    {
                        gradeId = g.Key,
                        amount = g.Sum(i => i.total - i.discount - i.paid),
                    }),
            },
        };
    }

    public async Task<byte[]> Pdf(Actor a, int id)
    {
        var row = await (
            from i in Scope(a)
            join p in db.Payment on i.InvoiceId equals p.InvoiceId
            join r in db.Receipt on p.PaymentId equals r.PaymentId
            join s in db.Student on i.StudentId equals s.StudentId
            join u in db.Users on p.RecordedBy equals u.UserId
            where r.ReceiptId == id && p.Status == "Valid"
            select new
            {
                r.ReceiptNo,
                s.FullName,
                s.StudentNo,
                i.InvoiceId,
                i.InvoiceNo,
                p.PaidOn,
                p.Method,
                p.Amount,
                officer = u.FullName,
            }
        ).SingleOrDefaultAsync() ?? throw new Fault("Valid receipt unavailable.", 404);
        var (net, paid) = await billing.Totals(row.InvoiceId);
        return Document
            .Create(doc =>
                doc.Page(page =>
                {
                    page.Size(PageSizes.A5);
                    page.Margin(32);
                    page.Content()
                        .Column(col =>
                        {
                            col.Spacing(14);
                            col.Item()
                                .Text("School Ledger")
                                .FontSize(22)
                                .Bold()
                                .FontColor("#202a7b");
                            col.Item().Text("Kidist School | School Fee Management System");
                            col.Item().Text($"Receipt {row.ReceiptNo}").Bold();
                            col.Item().Text($"{row.FullName}   •   {row.StudentNo}");
                            col.Item().Text($"Invoice {row.InvoiceNo}");
                            col.Item().Text($"{row.PaidOn:dd MMM yyyy}   •   {row.Method}");
                            col.Item().Text($"Paid ETB {row.Amount:N2}").Bold();
                            col.Item().Text($"Current balance ETB {net - paid:N2}");
                            col.Item().Text($"Recorded by {row.officer}");
                        });
                })
            )
            .GeneratePdf();
    }
}
