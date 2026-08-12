using System.Text.Json;
using FastFoodPOS.API.DataAccess;
using FastFoodPOS.API.Services;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Optional local overrides (copy from appsettings.Local.json.example). Not committed with secrets.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddScoped<CategoryDAL>();
builder.Services.AddScoped<ProductDAL>();
builder.Services.AddScoped<OrderDAL>();
builder.Services.AddScoped<AdminDAL>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddHttpClient("NenzMail", client =>
{
    client.BaseAddress = new Uri("https://api.nenzmail.com");
    client.Timeout = TimeSpan.FromSeconds(45);
});
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<AIService>();
builder.Services.AddScoped<ForecastService>();
builder.Services.AddScoped<ReportService>();

var origins = builder.Configuration["Cors:Origins"]?
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorCors", policy =>
    {
        if (origins.Any(o => o == "*"))
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        else
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("BlazorCors");

var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "Uploads");
Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

// Serve Blazor WASM (wwwroot) when published as combined host.
var wwwroot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (Directory.Exists(wwwroot))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.MapControllers();
app.MapGet("/health", (EmailService email) => Results.Ok(new
{
    status = "ok",
    app = "FastFood POS System (.NET)",
    environment = app.Environment.EnvironmentName,
    smtp_configured = email.IsSmtpConfigured(),
    email_delivery_available = email.IsDeliveryAvailable(),
    database = "sqlite"
}));

await SqliteInitializer.InitializeAsync(app.Services);

if (Directory.Exists(wwwroot))
    app.MapFallbackToFile("index.html");

app.Run();
