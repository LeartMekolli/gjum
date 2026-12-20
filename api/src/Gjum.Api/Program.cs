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

const string ExpoWebDev = "ExpoWebDev";
builder.Services.AddCors(options => options.AddPolicy(ExpoWebDev, policy => policy
    .WithOrigins("http://localhost:8081")
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // The Expo web dev server runs on another port, so the browser needs CORS. Deployed builds decide later.
    app.UseCors(ExpoWebDev);
}

app.MapOpenApi();
app.MapHealth();

app.Run();
