// Backend del sitio de MiVisualizador.
// - Sirve el sitio estático de wwwroot.
// - GET  /api/info      datos en vivo del repositorio de GitHub (con caché de 10 min).
// - POST /api/feedback  guarda ideas y errores que mandan los visitantes (App_Data/feedback.jsonl).
// - GET  /api/feedback  lista lo recibido; solo con la cabecera X-Admin-Token = variable ADMIN_TOKEN.
// - GET  /api/health    para el hosting.
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);

const string Repo = "matiblast/MiVisualizador";

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("github", c =>
{
    c.BaseAddress = new Uri("https://api.github.com/");
    c.Timeout = TimeSpan.FromSeconds(8);
    c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MiVisualizador-Web", "1.0"));
    c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
    if (!string.IsNullOrWhiteSpace(token))
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Máximo 5 mensajes cada 10 minutos por dirección.
    o.AddPolicy("feedback", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10) }));
    o.AddPolicy("api", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});

builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 16 * 1024);

var app = builder.Build();

var dataDir = Path.Combine(app.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);
var feedbackFile = Path.Combine(dataDir, "feedback.jsonl");
var fileLock = new SemaphoreSlim(1, 1);
var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web);

// Cabeceras de seguridad para todo el sitio.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["X-Frame-Options"] = "DENY";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' data:; font-src 'self'; style-src 'self'; script-src 'self'; " +
        "connect-src 'self' https://api.github.com; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

// El sitio se sirve en "/" y también en "/MiVisualizador/", la misma ruta que tiene en GitHub Pages
// (la página 404 usa rutas absolutas con ese prefijo).
foreach (var prefix in new[] { "", "/MiVisualizador" })
{
    app.UseDefaultFiles(new DefaultFilesOptions { RequestPath = prefix });
    app.UseStaticFiles(new StaticFileOptions
    {
        RequestPath = prefix,
        OnPrepareResponse = ctx =>
        {
            // HTML, CSS y JS se revalidan siempre (cambian con cada versión); imágenes y fuentes, 7 días.
            var ext = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
            ctx.Context.Response.Headers.CacheControl = ext is ".html" or ".css" or ".js" or ".xml" or ".txt"
                ? "no-cache"
                : "public, max-age=604800";
        }
    });
}

// El enrutado va después de los archivos estáticos: así "/" sirve index.html y no la página 404.
app.UseRouting();
app.UseRateLimiter();

var api = app.MapGroup("/api").RequireRateLimiting("api");

api.MapGet("/health", () => Results.Ok(new { ok = true }));

api.MapGet("/info", async (IHttpClientFactory http, IMemoryCache cache, ILogger<Program> log) =>
{
    if (cache.TryGetValue("info", out JsonObject? cached) && cached is not null)
        return Results.Json(cached);

    var client = http.CreateClient("github");
    try
    {
        var repoTask = client.GetStringAsync($"repos/{Repo}");
        var commitsTask = client.GetStringAsync($"repos/{Repo}/commits?per_page=1");
        var releaseTask = client.GetAsync($"repos/{Repo}/releases/latest");
        await Task.WhenAll(repoTask, commitsTask, releaseTask);

        var repo = JsonNode.Parse(repoTask.Result)!;
        var commit = JsonNode.Parse(commitsTask.Result)!.AsArray().FirstOrDefault();

        JsonObject? release = null;
        using (var rel = releaseTask.Result)
        {
            if (rel.IsSuccessStatusCode)
            {
                var r = JsonNode.Parse(await rel.Content.ReadAsStringAsync())!;
                var asset = r["assets"]?.AsArray().FirstOrDefault();
                release = new JsonObject
                {
                    ["version"] = r["tag_name"]?.GetValue<string>(),
                    ["date"] = r["published_at"]?.GetValue<string>(),
                    ["url"] = r["html_url"]?.GetValue<string>(),
                    ["download"] = asset?["browser_download_url"]?.GetValue<string>(),
                    ["size"] = asset?["size"]?.GetValue<long>(),
                };
            }
        }

        var message = commit?["commit"]?["message"]?.GetValue<string>() ?? "";
        var info = new JsonObject
        {
            ["stars"] = repo["stargazers_count"]?.GetValue<int>(),
            ["forks"] = repo["forks_count"]?.GetValue<int>(),
            ["updated"] = repo["pushed_at"]?.GetValue<string>(),
            ["lastCommit"] = commit is null ? null : new JsonObject
            {
                ["sha"] = commit["sha"]?.GetValue<string>()?[..7],
                ["message"] = message.Split('\n')[0],
                ["date"] = commit["commit"]?["committer"]?["date"]?.GetValue<string>(),
                ["url"] = commit["html_url"]?.GetValue<string>(),
            },
            ["release"] = release,
        };
        cache.Set("info", info, TimeSpan.FromMinutes(10));
        return Results.Json(info);
    }
    catch (Exception ex)
    {
        log.LogWarning(ex, "No se pudo leer GitHub");
        return Results.Problem("No se pudo consultar GitHub ahora.", statusCode: 503);
    }
});

api.MapPost("/feedback", async (FeedbackIn? input) =>
{
    if (input is null) return Results.BadRequest(new { error = "Faltan datos." });

    // Campo trampa: las personas no lo ven; los bots lo llenan. Se responde "ok" sin guardar.
    if (!string.IsNullOrEmpty(input.Website)) return Results.Ok(new { ok = true });

    var tipo = (input.Tipo ?? "").Trim().ToLowerInvariant();
    var mensaje = (input.Mensaje ?? "").Trim();
    var contacto = (input.Contacto ?? "").Trim();

    if (tipo is not ("idea" or "error" or "otro"))
        return Results.BadRequest(new { error = "Elige un tipo de mensaje." });
    if (mensaje.Length < 5)
        return Results.BadRequest(new { error = "Escribe un poco más (mínimo 5 letras)." });
    if (mensaje.Length > 2000)
        return Results.BadRequest(new { error = "El mensaje es demasiado largo (máximo 2000)." });
    if (contacto.Length > 200)
        return Results.BadRequest(new { error = "El contacto es demasiado largo." });

    var entry = new
    {
        id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant(),
        fecha = DateTimeOffset.UtcNow,
        tipo,
        mensaje,
        contacto = contacto.Length == 0 ? null : contacto,
    };

    await fileLock.WaitAsync();
    try
    {
        await File.AppendAllTextAsync(feedbackFile, JsonSerializer.Serialize(entry, jsonOpts) + "\n", Encoding.UTF8);
    }
    finally { fileLock.Release(); }

    return Results.Ok(new { ok = true });
}).RequireRateLimiting("feedback");

api.MapGet("/feedback", async (HttpRequest req) =>
{
    var expected = Environment.GetEnvironmentVariable("ADMIN_TOKEN");
    if (string.IsNullOrWhiteSpace(expected)) return Results.NotFound();

    var given = req.Headers["X-Admin-Token"].ToString();
    if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected)))
        return Results.Unauthorized();

    if (!File.Exists(feedbackFile)) return Results.Json(Array.Empty<object>());
    await fileLock.WaitAsync();
    try
    {
        var lines = await File.ReadAllLinesAsync(feedbackFile);
        var items = lines.Where(l => l.Length > 0).Select(l => JsonNode.Parse(l)).Reverse().ToArray();
        return Results.Json(items);
    }
    finally { fileLock.Release(); }
});

app.MapFallback(async ctx =>
{
    ctx.Response.StatusCode = 404;
    ctx.Response.ContentType = "text/html; charset=utf-8";
    await ctx.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "404.html"));
});

app.Run();

record FeedbackIn(string? Tipo, string? Mensaje, string? Contacto, string? Website);
