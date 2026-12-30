using Microsoft.EntityFrameworkCore;
using ObdScanner.Api;
using ObdScanner.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ObdDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Database")));

builder.Services.AddValidation();     // checks the attributes in Contracts.cs before an endpoint runs
builder.Services.AddProblemDetails(); // gives errors the standard ProblemDetails format

// Broken JSON gives a plain 400, also in development where the default is an exception.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

app.UseExceptionHandler();  // unexpected errors become a 500 with ProblemDetails
app.UseStatusCodePages();   // and so do empty error responses, such as 404 for an unknown URL
app.UseApiKeyForPost();

app.MapVehicleEndpoints();
app.MapSessionEndpoints();

app.Run();
