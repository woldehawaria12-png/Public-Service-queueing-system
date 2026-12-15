var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    var isSpaRoute = !Path.HasExtension(path);
    if (isSpaRoute
        || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/_framework/", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith("blazor.boot.json", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith("manifest.webmanifest", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-cache, must-revalidate";
        context.Response.Headers.Pragma = "no-cache";
    }
    await next();
});

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();
