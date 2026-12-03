using Radzen;
using Repro.Components;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRadzenComponents();
builder.Services.AddHttpContextAccessor();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
var culture = app.Configuration["culture"] ?? "en-US";
app.UseRequestLocalization(o => o.SetDefaultCulture(culture).AddSupportedCultures(culture).AddSupportedUICultures(culture));
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
