using System.Reflection;
using Gjum.Api.Features.Health;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// The build writes the OpenAPI document by starting the app through the GetDocument.Insider tool,
// without Aspire and so without a connection string. Skip the database there; nothing calls it.
if (Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
{
    // Registers NpgsqlDataSource from ConnectionStrings:gjum, plus a health check for it.
    builder.AddNpgsqlDataSource("gjum");
}

// The web app is served from another origin than the API, so the browser needs CORS. Deployed origins
// (the GitHub Pages site) come from configuration; the Expo web dev server is added in Development only.
string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (builder.Environment.IsDevelopment())
{
    allowedOrigins = [.. allowedOrigins, "http://localhost:8081"];
}

builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseCors();

app.MapOpenApi();
app.MapHealth();

app.Run();
