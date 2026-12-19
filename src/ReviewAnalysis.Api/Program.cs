using ReviewAnalysis.Api.Endpoints;
using ReviewAnalysis.Application;
using ReviewAnalysis.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Unhandled exceptions and empty error responses (404, 405...) are both returned as ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapImportEndpoints();

await app.Services.InitializeInfrastructureAsync();

app.Run();
