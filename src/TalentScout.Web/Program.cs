using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using TalentScout.Ai.Services;
using TalentScout.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TalentScout.Web.Components;
using TalentScout.Web.Components.Account;
using TalentScout.Web.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

// À chaque requête : un compte désactivé (ou supprimé) par un administrateur est immédiatement déconnecté.
builder.Services.ConfigureApplicationCookie(options =>
{
    var securityStamp = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = async context =>
    {
        if (securityStamp is not null) await securityStamp(context);
        if (context.Principal is null) return;
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.GetUserAsync(context.Principal);
        if (user is null || !user.Actif)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
// Une fabrique de contextes pour nos services (Blazor Server vit longtemps), et un contexte classique pour Identity.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
    })
    .AddErrorDescriber<FrenchIdentityErrors>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<BoiteDemo>();
builder.Services.AddSingleton<IEmailSender<ApplicationUser>, EnvoiEmail>();

// Services de l'application
builder.Services.AddScoped<JoueurService>();
builder.Services.AddScoped<MediaService>();
builder.Services.AddScoped<JoueurAiService>();
builder.Services.AddScoped<SuiviService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<EditionService>();
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 210L * 1024 * 1024);

// IA : Gemini si une clé est configurée (Gemini:ApiKey), sinon repli automatique sur la tendance.
builder.Services.AddSingleton(new GeminiAiOptions { ApiKey = builder.Configuration["Gemini:ApiKey"] ?? "" });
builder.Services.AddHttpClient<ITalentAiService, GeminiTalentAiService>();

var app = builder.Build();

// Au démarrage : applique les migrations et remplit la base de démonstration.
using (var scope = app.Services.CreateScope())
{
    await DonneesDemo.InitialiserAsync(scope.ServiceProvider);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

// Envoi d'un média capturé depuis la caméra du navigateur (voir wwwroot/camera.js).
app.MapPost("/api/media/capture", async (HttpRequest request, MediaService media) =>
{
    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");
    if (file is null) return Results.BadRequest(new { error = "Aucun média n'a été reçu." });

    try
    {
        await using var stream = file.OpenReadStream();
        await media.AddUploadAsync(form["playerName"].ToString(), form["title"].ToString(), file.FileName, file.Length, stream, request.HttpContext.User);
        return Results.Ok();
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.RequireAuthorization()
.WithMetadata(new RequestSizeLimitAttribute(210L * 1024 * 1024));

app.Run();
