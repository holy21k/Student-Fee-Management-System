using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace SFMS.Application;

public record Login(string Username, string Password);

public record Change(string CurrentPassword, string NewPassword);

public record AccountInput(
    string Username,
    string FullName,
    string Role,
    bool IsActive,
    string? Password = null,
    int UserId = 0
);

public record ParentInput(
    string Username,
    string FullName,
    string Phone,
    int[] StudentIds,
    string? Password = null,
    int ParentId = 0
);

public record Session(string Token, string Role, string FullName, int UserId);

public class Accounts(SchoolDbContext db, SymmetricSecurityKey key)
{
    readonly PasswordHasher<Users> hasher = new();

    public static void CheckPassword(string password)
    {
        if (
            string.IsNullOrEmpty(password)
            || password.Length is < 8 or > 128
            || !password.Any(char.IsLetter)
            || !password.Any(char.IsDigit)
        )
            throw new Fault("Use 8–128 characters including letters and digits.");
    }

    public async Task<Session?> Login(Login r)
    {
        var u = await db.Users.SingleOrDefaultAsync(u => u.Username == r.Username.Trim());
        if (u == null || !u.IsActive || u.LockedUntil > DateTime.UtcNow)
            return null;
        if (
            r.Password.Length > 128
            || hasher.VerifyHashedPassword(u, u.PasswordHash, r.Password)
                == PasswordVerificationResult.Failed
        )
        {
            if (++u.FailedLoginCount >= 5)
            {
                u.LockedUntil = DateTime.UtcNow.AddMinutes(15);
                u.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync();
            return null;
        }
        u.FailedLoginCount = 0;
        u.LockedUntil = null;
        await db.SaveChangesAsync();
        var jwt = new JwtSecurityToken(
            "SFMS",
            "SchoolLedger",
            [new Claim("sub", u.UserId.ToString()), new Claim("role", u.Role)],
            expires: DateTime.UtcNow.AddMinutes(60),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), u.Role, u.FullName, u.UserId);
    }

    public async Task ChangePassword(int id, Change r)
    {
        var u = await Find<Users>(db, id);
        if (
            hasher.VerifyHashedPassword(u, u.PasswordHash, r.CurrentPassword)
                == PasswordVerificationResult.Failed
            || r.CurrentPassword == r.NewPassword
        )
            throw new Fault("Verify your current password and choose a different password.");
        CheckPassword(r.NewPassword);
        u.PasswordHash = hasher.HashPassword(u, r.NewPassword);
        await db.SaveChangesAsync();
    }

    public async Task<int> Save(AccountInput r, int actor)
    {
        if (r.Role is not (Admin or Finance or "Parent" or "Student"))
            throw new Fault("Select a valid role.");
        var u = r.UserId == 0 ? new Users() : await Find<Users>(db, r.UserId);
        if (r.UserId != 0 && actor == r.UserId && (!r.IsActive || r.Role != Admin))
            throw new Fault("You cannot remove your own administrator access.");
        if (r.UserId == 0)
        {
            CheckPassword(r.Password ?? "");
            u.PasswordHash = hasher.HashPassword(u, r.Password!);
            db.Users.Add(u);
        }
        else if (
            u.Role != r.Role
            && (
                await db.Parent.AnyAsync(p => p.UserId == u.UserId)
                || await db.Student.AnyAsync(s => s.UserId == u.UserId)
            )
        )
            throw new Fault("A linked account must retain its household role.");
        u.Username = Text(r.Username, 50);
        u.FullName = Text(r.FullName, 120);
        u.Role = r.Role;
        u.IsActive = r.IsActive;
        await db.SaveChangesAsync();
        return u.UserId;
    }

    public async Task<int> Parent(ParentInput r)
    {
        if (r.StudentIds.Length == 0)
            throw new Fault("Select a student.");
        var p = r.ParentId == 0 ? new Parent() : await Find<Parent>(db, r.ParentId);
        var u = await db.Users.SingleOrDefaultAsync(x => x.Username == r.Username.Trim());
        if (r.ParentId == 0)
        {
            if (
                u != null
                && (u.Role != "Parent" || await db.Parent.AnyAsync(x => x.UserId == u.UserId))
            )
                throw new Fault("Username already assigned.", 409);
            p.UserId = u?.UserId
                ?? await Save(new(r.Username, r.FullName, "Parent", true, r.Password), -1);
            db.Parent.Add(p);
        }
        else
        {
            var user = await Find<Users>(db, p.UserId);
            user.Username = Text(r.Username, 50);
            user.FullName = Text(r.FullName, 120);
        }
        p.Phone = Text(r.Phone, 20);
        await db.SaveChangesAsync();
        await db.StudentParent.Where(x => x.ParentId == p.ParentId).ExecuteDeleteAsync();
        foreach (int id in r.StudentIds.Distinct())
            db.StudentParent.Add(new() { ParentId = p.ParentId, StudentId = id });
        await db.SaveChangesAsync();
        return p.ParentId;
    }
}
