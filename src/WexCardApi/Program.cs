using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using WexCardApi.Data;
using WexCardApi.Middleware;
using WexCardApi.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Database ───────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=wexcardapi.db"));

// ── HTTP Clients ───────────────────────────────────────────────────────────
builder.Services.AddHttpClient<IExchangeRateService, TreasuryExchangeRateService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});

// ── Application Services ───────────────────────────────────────────────────
builder.Services.AddScoped<ICardService, CardService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();

// ── Controllers & Swagger ──────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Wex Card API", Version = "v1" }));

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Wex Card API v1");
    c.RoutePrefix = "swagger";
});
app.MapControllers();

// ── Ensure DB is created (migrations would replace this in a full prod setup)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
