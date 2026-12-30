namespace SFMS.Application;

public record YearInput(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    int AcademicYearId = 0
);

public record Named(string Name, int Id = 0, int GradeId = 0);

public record Enrollment(
    string FullName,
    string Gender,
    DateOnly DateOfBirth,
    int SectionId,
    string Status,
    int? UserId = null,
    int StudentId = 0
);

public record Price(
    int GradeId,
    int TermId,
    int FeeTypeId,
    decimal Amount,
    DateOnly DueDate,
    int FeeItemId = 0
);

public class Setup(SchoolDbContext db)
{
    public async Task<int> Year(YearInput r)
    {
        if (r.StartDate == default || r.EndDate <= r.StartDate)
            throw new Fault("Check academic year dates.");
        var y =
            r.AcademicYearId == 0
                ? new AcademicYear()
                : await Find<AcademicYear>(db, r.AcademicYearId);
        if (r.IsCurrent && !y.IsCurrent)
            await db
                .AcademicYear.Where(x => x.IsCurrent)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsCurrent, false));
        y.Name = Text(r.Name, 50);
        y.StartDate = r.StartDate;
        y.EndDate = r.EndDate;
        y.IsCurrent = y.IsCurrent || r.IsCurrent || !await db.AcademicYear.AnyAsync();
        if (r.AcademicYearId == 0)
        {
            db.Add(y);
            await db.SaveChangesAsync();
            foreach (byte n in new byte[] { 1, 2 })
                db.Term.Add(new() { AcademicYearId = y.AcademicYearId, TermNumber = n });
        }
        await db.SaveChangesAsync();
        return y.AcademicYearId;
    }

    public async Task<int> Catalog(string kind, Named r)
    {
        var name = Text(
            r.Name,
            kind == "sections" ? 30
                : kind == "grades" ? 50
                : 80
        );
        switch (kind)
        {
            case "grades":
                var g = r.Id == 0 ? db.Grade.Add(new()).Entity : await Find<Grade>(db, r.Id);
                g.Name = name;
                await db.SaveChangesAsync();
                return g.GradeId;
            case "sections":
                var s = r.Id == 0 ? db.Section.Add(new()).Entity : await Find<Section>(db, r.Id);
                s.Name = name;
                s.GradeId = r.GradeId;
                await db.SaveChangesAsync();
                return s.SectionId;
            case "fee-types":
                var t = r.Id == 0 ? db.FeeType.Add(new()).Entity : await Find<FeeType>(db, r.Id);
                t.Name = name;
                await db.SaveChangesAsync();
                return t.FeeTypeId;
            default:
                throw new Fault("Unknown catalog.", 404);
        }
    }

    public async Task RemoveGrade(int id)
    {
        if (
            await db.Section.AnyAsync(s => s.GradeId == id)
            || await db.FeeItem.AnyAsync(f => f.GradeId == id)
        )
            throw new Fault("This grade has sections or fees.", 409);
        db.Remove(await Find<Grade>(db, id));
        await db.SaveChangesAsync();
    }

    public async Task<int> Enroll(Enrollment r)
    {
        if (
            r.DateOfBirth == default
            || r.DateOfBirth >= Today
            || r.Gender is not ("Male" or "Female")
            || r.Status is not ("Active" or "Withdrawn")
        )
            throw new Fault("Check birth date, gender and status.");
        if (r.UserId != null && (await Find<Users>(db, r.UserId.Value)).Role != "Student")
            throw new Fault("Choose a student login.");
        var s = r.StudentId == 0 ? new Student() : await Find<Student>(db, r.StudentId);
        if (r.StudentId == 0)
        {
            s.StudentNo =
                $"ST-{Today.Year}-{((await db.Student.MaxAsync(x => (int?)x.StudentId)) ?? 0) + 1:D5}";
            db.Add(s);
        }
        s.FullName = Text(r.FullName, 120);
        s.Gender = r.Gender;
        s.SectionId = r.SectionId;
        s.DateOfBirth = r.DateOfBirth;
        s.Status = r.Status;
        s.UserId = r.UserId;
        await db.SaveChangesAsync();
        return s.StudentId;
    }

    public async Task<int> Price(Price r)
    {
        if (r.DueDate == default)
            throw new Fault("Due date required.");
        var f =
            r.FeeItemId == 0 ? db.FeeItem.Add(new()).Entity : await Find<FeeItem>(db, r.FeeItemId);
        f.Amount = Money(r.Amount);
        f.TermId = r.TermId;
        f.GradeId = r.GradeId;
        f.FeeTypeId = r.FeeTypeId;
        f.DueDate = r.DueDate;
        await db.SaveChangesAsync();
        return f.FeeItemId;
    }
}
