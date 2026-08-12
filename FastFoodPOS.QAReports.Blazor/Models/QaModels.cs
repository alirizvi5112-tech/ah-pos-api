using System.Text.Json;
using System.Text.Json.Serialization;

namespace FastFoodPOS.QAReports.Blazor.Models;

public static class JsonOpts
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };
}

public class DashboardDto
{
    public int TotalReports { get; set; }
    public int PassedReports { get; set; }
    public int FailedReports { get; set; }
    public int ModulesTested { get; set; }
    public DateTimeOffset? LastTestDate { get; set; }
    public ReportSummaryDto? LatestReport { get; set; }
    public List<NameCountDto> PassFail { get; set; } = new();
    public List<NameCountDto> ModuleResults { get; set; } = new();
    public List<TimelinePointDto> Timeline { get; set; } = new();
    public List<ReportSummaryDto> RecentReports { get; set; } = new();
}

public class NameCountDto
{
    public string Name { get; set; } = "";
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Count { get; set; }
}

public class TimelinePointDto
{
    public string Date { get; set; } = "";
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Total { get; set; }
}

public class ReportSummaryDto
{
    public string Id { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Module { get; set; } = "";
    public string Title { get; set; } = "";
    public string ReportType { get; set; } = "Automation Run";
    public string OverallResult { get; set; } = "";
    public DateTimeOffset? ExecutedAt { get; set; }
    public string? Date { get; set; }
    public string? Time { get; set; }
    public string? Browser { get; set; }
    public string? BaseUrl { get; set; }
    public string? ApiUrl { get; set; }
    public int TotalTestCases { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Warnings { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public double? DurationSeconds { get; set; }
    public string? TracePath { get; set; }
    public bool HasTrace { get; set; }
    public bool HasScreenshots { get; set; }
    public bool HasVideo { get; set; }
    public string? JsonUrl { get; set; }
    public string? SourceFileName { get; set; }
    public string? CompanionJsonId { get; set; }
}

public class ReportDetailDto
{
    public ReportSummaryDto Summary { get; set; } = new();
    public List<TestCaseDto> TestCases { get; set; } = new();
    public List<ScenarioDto> Scenarios { get; set; } = new();
    public List<BugDto> Bugs { get; set; } = new();
    public List<FixHistoryDto> FixHistory { get; set; } = new();
    public List<StepDto> Steps { get; set; } = new();
    public List<DbCheckDto> DatabaseChecks { get; set; } = new();
    public List<ApiCallDto> ApiCalls { get; set; } = new();
    public TelemetryDto Telemetry { get; set; } = new();
    public List<string> Screenshots { get; set; } = new();
    public List<string> Videos { get; set; } = new();
    public string? TraceDownloadUrl { get; set; }
    public string? JsonDownloadUrl { get; set; }
}

public class TestCaseDto
{
    public string Id { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Evidence { get; set; }
    public string? Module { get; set; }
    public string? Notes { get; set; }
    public string? ExecutionTime { get; set; }
}

public class ScenarioDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
}

public class BugDto
{
    public string BugId { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Module { get; set; } = "";
    public string IssueSummary { get; set; } = "";
    public string? ActualResult { get; set; }
    public string? ExpectedResult { get; set; }
    public string? RootCause { get; set; }
    public string? ProposedFix { get; set; }
    public string Status { get; set; } = "Open";
    public string? WhatChanged { get; set; }
    public List<string> FilesChanged { get; set; } = new();
    public string? WhyFixWorks { get; set; }
    public string? FixedInReportId { get; set; }
    public DateTimeOffset? FixedAt { get; set; }
}

public class FixHistoryDto
{
    public string IssueFound { get; set; } = "";
    public string? FixApplied { get; set; }
    public List<string> FilesChanged { get; set; } = new();
    public DateTimeOffset? DateFixed { get; set; }
    public string VerificationResult { get; set; } = "";
    public string? FoundInReportId { get; set; }
    public string? FixedInReportId { get; set; }
}

public class StepDto
{
    public int Order { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; set; } = "PASS";
}

public class DbCheckDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Notes { get; set; }
}

public class ApiCallDto
{
    public string Method { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public int? Status { get; set; }
    public string Result { get; set; } = "";
    public string? BodyPreview { get; set; }
}

public class TelemetryDto
{
    public List<string> ConsoleErrors { get; set; } = new();
    public List<string> JsErrors { get; set; } = new();
    public List<JsonElement> NetworkErrors { get; set; } = new();
    public List<JsonElement> ApiErrors { get; set; } = new();
}

public class CompareResultDto
{
    public string LeftId { get; set; } = "";
    public string RightId { get; set; } = "";
    public List<BugDto> NewBugs { get; set; } = new();
    public List<BugDto> FixedBugs { get; set; } = new();
    public List<BugDto> RemainingBugs { get; set; } = new();
    public List<BugDto> RegressionBugs { get; set; } = new();
}
