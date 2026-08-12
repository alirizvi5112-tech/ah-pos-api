using System.Text.Json;
using FastFoodPOS.QAReports.API.Options;
using FastFoodPOS.QAReports.API.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<QaReportsOptions>(builder.Configuration.GetSection(QaReportsOptions.SectionName));
builder.Services.AddSingleton<IReportCatalogService, ReportCatalogService>();
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    o.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
});
builder.Services.AddCors(o =>
{
    o.AddPolicy("QaReportsCors", p =>
        p.WithOrigins(
                "http://localhost:5250",
                "https://localhost:7250",
                "http://127.0.0.1:5250")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors("QaReportsCors");
app.MapControllers();
app.MapGet("/health", (IReportCatalogService catalog) => Results.Ok(new
{
    status = "ok",
    app = "FastFood POS QA Reports API",
    reports_root = catalog.ReportsRoot,
    qa_root = catalog.QaRoot
}));

app.Run();
