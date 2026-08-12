using System.Text.Json;
using System.Text.Json.Serialization;

namespace FastFoodPOS.QAReports.API.Models;

public sealed class DashboardDto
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

public sealed class NameCountDto
{
    public string Name { get; set; } = "";
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Count { get; set; }
}

public sealed class TimelinePointDto
{
    public string Date { get; set; } = "";
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Total { get; set; }
}

public sealed class ReportSummaryDto
{
    public string Id { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Module { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Initial QA Report | Post-Fix Verification Report | Automation Run</summary>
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

public sealed class ReportDetailDto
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
    public JsonElement? Raw { get; set; }
}

public sealed class TestCaseDto
{
    public string Id { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Evidence { get; set; }
    public string? Module { get; set; }
    public string? Notes { get; set; }
    public string? ExecutionTime { get; set; }
}

public sealed class ScenarioDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
}

public sealed class BugDto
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

public sealed class FixHistoryDto
{
    public string IssueFound { get; set; } = "";
    public string? FixApplied { get; set; }
    public List<string> FilesChanged { get; set; } = new();
    public DateTimeOffset? DateFixed { get; set; }
    public string VerificationResult { get; set; } = "";
    public string? FoundInReportId { get; set; }
    public string? FixedInReportId { get; set; }
}

public sealed class StepDto
{
    public int Order { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; set; } = "PASS";
}

public sealed class DbCheckDto
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Notes { get; set; }
}

public sealed class ApiCallDto
{
    public string Method { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public int? Status { get; set; }
    public string Result { get; set; } = "";
    public string? BodyPreview { get; set; }
}

public sealed class TelemetryDto
{
    public List<string> ConsoleErrors { get; set; } = new();
    public List<string> JsErrors { get; set; } = new();
    public List<JsonElement> NetworkErrors { get; set; } = new();
    public List<JsonElement> ApiErrors { get; set; } = new();
}

public sealed class CompareResultDto
{
    public string LeftId { get; set; } = "";
    public string RightId { get; set; } = "";
    public List<BugDto> NewBugs { get; set; } = new();
    public List<BugDto> FixedBugs { get; set; } = new();
    public List<BugDto> RemainingBugs { get; set; } = new();
    public List<BugDto> RegressionBugs { get; set; } = new();
}

public sealed class SearchResultDto
{
    public List<ReportSummaryDto> Reports { get; set; } = new();
    public List<BugDto> Bugs { get; set; } = new();
}

/// <summary>Flexible raw JSON binder for heterogeneous Playwright report shapes.</summary>
public sealed class RawReportDocument
{
    [JsonPropertyName("meta")]
    public JsonElement? Meta { get; set; }

    [JsonPropertyName("summary")]
    public JsonElement? Summary { get; set; }

    [JsonPropertyName("telemetry")]
    public JsonElement? Telemetry { get; set; }

    [JsonPropertyName("passes")]
    public List<RawCase>? Passes { get; set; }

    [JsonPropertyName("issues")]
    public List<RawIssue>? Issues { get; set; }

    [JsonPropertyName("failures")]
    public List<RawIssue>? Failures { get; set; }

    [JsonPropertyName("tests")]
    public List<RawCase>? Tests { get; set; }
}

public sealed class RawCase
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("testCase")]
    public string? TestCase { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("module")]
    public string? Module { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("screenshot")]
    public string? Screenshot { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

public sealed class RawIssue
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("testCase")]
    public string? TestCase { get; set; }

    [JsonPropertyName("module")]
    public string? Module { get; set; }

    [JsonPropertyName("steps")]
    public List<string>? Steps { get; set; }

    [JsonPropertyName("expected")]
    public string? Expected { get; set; }

    [JsonPropertyName("actual")]
    public string? Actual { get; set; }

    [JsonPropertyName("severity")]
    public string? Severity { get; set; }

    [JsonPropertyName("screenshot")]
    public string? Screenshot { get; set; }

    [JsonPropertyName("possibleRootCause")]
    public string? PossibleRootCause { get; set; }

    [JsonPropertyName("rootCause")]
    public string? RootCause { get; set; }

    [JsonPropertyName("filesLikely")]
    public List<string>? FilesLikely { get; set; }

    [JsonPropertyName("proposedFix")]
    public string? ProposedFix { get; set; }
}
