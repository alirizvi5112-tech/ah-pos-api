using System.Net.Http.Json;
using FastFoodPOS.QAReports.Blazor.Models;

namespace FastFoodPOS.QAReports.Blazor.Services;

public class QaApiClient
{
    private readonly HttpClient _http;
    public QaApiClient(HttpClient http) => _http = http;

    public string ApiBase => _http.BaseAddress?.ToString()?.TrimEnd('/') ?? "http://localhost:5251";

    public Task<DashboardDto?> GetDashboardAsync() =>
        _http.GetFromJsonAsync<DashboardDto>("api/v1/reports/dashboard", JsonOpts.Default);

    public Task<List<ReportSummaryDto>?> GetReportsAsync(string? module = null, string? overall = null, string? severity = null, string? q = null)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(module)) qs.Add("module=" + Uri.EscapeDataString(module));
        if (!string.IsNullOrWhiteSpace(overall)) qs.Add("overall=" + Uri.EscapeDataString(overall));
        if (!string.IsNullOrWhiteSpace(severity)) qs.Add("severity=" + Uri.EscapeDataString(severity));
        if (!string.IsNullOrWhiteSpace(q)) qs.Add("q=" + Uri.EscapeDataString(q));
        var url = "api/v1/reports" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        return _http.GetFromJsonAsync<List<ReportSummaryDto>>(url, JsonOpts.Default);
    }

    public Task<ReportDetailDto?> GetReportAsync(string id) =>
        _http.GetFromJsonAsync<ReportDetailDto>($"api/v1/reports/{Uri.EscapeDataString(id)}", JsonOpts.Default);

    public Task<CompareResultDto?> CompareAsync(string left, string right) =>
        _http.GetFromJsonAsync<CompareResultDto>(
            $"api/v1/reports/compare?left={Uri.EscapeDataString(left)}&right={Uri.EscapeDataString(right)}",
            JsonOpts.Default);

    public string Absolute(string? relativeOrAbsolute)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsolute)) return "";
        if (relativeOrAbsolute.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return relativeOrAbsolute;
        return ApiBase + (relativeOrAbsolute.StartsWith('/') ? relativeOrAbsolute : "/" + relativeOrAbsolute);
    }
}
