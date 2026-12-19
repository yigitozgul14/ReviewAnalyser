using System.Text.Json.Serialization;
using ReviewAnalysis.Api.Endpoints;
using ReviewAnalysis.Application;
using ReviewAnalysis.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddValidation();
// Development would otherwise answer unreadable parameters with 500 instead of 400.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Unhandled exceptions and empty error responses (404, 405...) are both returned as ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapImportEndpoints();
app.MapAppEndpoints();
app.MapStatusEndpoints();

await app.Services.InitializeInfrastructureAsync();

app.Run();
