var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();

var app = builder.Build();

// Unhandled exceptions and empty error responses (404, 405...) are both returned as ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.Run();
