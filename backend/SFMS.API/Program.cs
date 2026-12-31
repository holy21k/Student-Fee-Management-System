using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SFMS.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<SchoolDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("School"))
);
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
var services = builder.Services;
services
    .AddScoped<Accounts>()
    .AddScoped<Setup>()
    .AddScoped<Billing>()
    .AddScoped<Queries>()
    .AddScoped<Seed>()
    .AddScoped<Reports>();
services.AddControllers();
services.AddProblemDetails();
services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition(
        "Bearer",
        new()
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        }
    );
    o.AddSecurityRequirement(
        new()
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new() { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
                },
                Array.Empty<string>()
            },
        }
    );
});
services.AddSingleton(sp =>
{
    var secret = sp.GetRequiredService<IConfiguration>()["JwtKey"];
    if (secret == null || secret.Length < 32)
        throw new InvalidOperationException("Configure JwtKey with 32 or more random bytes.");
    return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
});
services.AddAuthentication("Bearer").AddJwtBearer();
services
    .AddOptions<JwtBearerOptions>("Bearer")
    .Configure<SymmetricSecurityKey>(
        (o, key) =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new()
            {
                ValidIssuer = "SFMS",
                ValidAudience = "SchoolLedger",
                IssuerSigningKey = key,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                RoleClaimType = "role",
                NameClaimType = "sub",
            };
            o.Events = new()
            {
                OnTokenValidated = async c =>
                {
                    var user = c.Principal!;
                    int id = int.Parse(user.Identity!.Name!);
                    var role = user.FindFirst("role")!.Value;
                    var db = c.HttpContext.RequestServices.GetRequiredService<SchoolDbContext>();
                    if (
                        !await db.Users.AnyAsync(u =>
                            u.UserId == id && u.IsActive && u.Role == role
                        )
                    )
                        c.Fail("Account changed.");
                },
            };
        }
    );
services.AddAuthorization();
var app = builder.Build();
if (!Microsoft.EntityFrameworkCore.EF.IsDesignTime)
{
    _ = app.Services.GetRequiredService<SymmetricSecurityKey>();
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SchoolDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment() && app.Configuration["DemoPassword"] is string password)
        await scope.ServiceProvider.GetRequiredService<Seed>().Run(password);
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
    app.UseHttpsRedirection();
app.UseStatusCodePages();
app.UseMiddleware<Pipeline>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
