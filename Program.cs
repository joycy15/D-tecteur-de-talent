using DetecteurTalent.Components;
using DetecteurTalent.Services;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = 210L * 1024 * 1024);
builder.Services.AddSingleton<MediaLibraryService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseStaticFiles();
app.MapStaticAssets();
app.MapPost("/api/media/capture", async (HttpRequest request, MediaLibraryService mediaLibrary) =>
{
    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");
    if (file is null)
    {
        return Results.BadRequest(new { error = "Aucun média n'a été reçu." });
    }

    try
    {
        await using var stream = file.OpenReadStream();
        await mediaLibrary.AddCapturedUploadAsync(
            form["playerName"].ToString(),
            form["title"].ToString(),
            file.FileName,
            file.Length,
            stream);
        return Results.Ok();
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
})
.WithMetadata(new RequestSizeLimitAttribute(210L * 1024 * 1024));

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.Services.GetRequiredService<MediaLibraryService>().InitializeAsync();

app.Run();
