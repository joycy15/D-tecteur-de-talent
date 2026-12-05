using System.Security.Claims;
using FootTalent.Components;
using FootTalent.Data;
using FootTalent.Models;
using FootTalent.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// ---- Authentification par cookie (version minimale : le membre 1 fournira la vraie connexion) ----
builder.Services.AddCascadingAuthenticationState();
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/";
        o.AccessDeniedPath = "/";
    });
builder.Services.AddAuthorization();

// ---- Base de données SQLite (un simple fichier) ----
builder.Services.AddDbContextFactory<AppDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=foottalent.db"));

// ---- Services du membre 2 ----
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<PlayerService>();
builder.Services.AddScoped<FavoriteService>();
builder.Services.AddScoped<NoteService>();
builder.Services.AddScoped<ContactService>();
// Le membre 5 remplacera TrendAdviceProvider par son fournisseur IA :
builder.Services.AddScoped<IPlayerAdviceProvider, TrendAdviceProvider>();

var app = builder.Build();

// Création de la base + données de test (EnsureCreated = simple ; le membre 1 choisira migrations ou non)
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    using var db = factory.CreateDbContext();
    db.Database.EnsureCreated();
    DbSeeder.Seed(db);
}

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// ---- Connexion DE TEST (uniquement en développement). À supprimer quand le membre 1 livre le vrai login. ----
if (app.Environment.IsDevelopment())
{
    app.MapGet("/dev-login/{id:int}", async (int id, HttpContext ctx, IDbContextFactory<AppDbContext> factory) =>
    {
        await using var db = await factory.CreateDbContextAsync();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return Results.NotFound();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        return Results.Redirect("/");
    });

    app.MapGet("/dev-logout", async (HttpContext ctx) =>
    {
        await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Redirect("/");
    });
}

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
