var builder = DistributedApplication.CreateBuilder(args);

// Postgres runs in Docker. The named volume keeps the data when the AppHost restarts.
var db = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("gjum");

// WithReference hands the API the connection string as ConnectionStrings:gjum.
// WaitFor holds the API back until Postgres accepts connections.
builder.AddDotnetProject("api", "../Gjum.Api/Gjum.Api.csproj")
    .WithReference(db)
    .WaitFor(db);

builder.Build().Run();
