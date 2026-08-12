using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FastFoodPOS.QAReports.API.Models;
using FastFoodPOS.QAReports.API.Options;
using Microsoft.Extensions.Options;

namespace FastFoodPOS.QAReports.API.Services;

public interface IReportCatalogService
{
    DashboardDto GetDashboard();
    IReadOnlyList<ReportSummaryDto> ListReports(string? module = null, string? overall = null, string? severity = null, string? q = null);
    ReportDetailDto? GetDetail(string id);
    CompareResultDto? Compare(string leftId, string rightId);
    SearchResultDto Search(string q);
    string ReportsRoot { get; }
    string QaRoot { get; }
    string? ResolveArtifactPath(string relativeOrAbsolute);
}

public sealed class ReportCatalogService : IReportCatalogService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly ILogger<ReportCatalogService> _logger;
    private readonly string _qaRoot;
    private readonly string _reportsRoot;
    private readonly ConcurrentDictionary<string, (DateTime WriteUtc, ReportDetailDto Detail)> _cache = new();

    public ReportCatalogService(IOptions<QaReportsOptions> options, ILogger<ReportCatalogService> logger, IWebHostEnvironment env)
    {
        _logger = logger;
        var configured = options.Value.RootPath;
        if (string.IsNullOrWhiteSpace(configured))
        {
            // FastFoodPOS/FastFoodPOS.QAReports.API → ../../QA_Automation
            configured = Path.GetFullPath(Path.Combine(env.ContentRootPath, "..", "..", "QA_Automation"));
        }
        else if (!Path.IsPathRooted(configured))
        {
            configured = Path.GetFullPath(Path.Combine(env.ContentRootPath, configured));
        }

        _qaRoot = configured;
        _reportsRoot = Path.Combine(_qaRoot, "reports");
        Directory.CreateDirectory(_reportsRoot);
        _logger.LogInformation("QA Reports root: {Root}", _qaRoot);
    }

    public string ReportsRoot => _reportsRoot;
    public string QaRoot => _qaRoot;

    public DashboardDto GetDashboard()
    {
        var all = ListReports().ToList();
        var passed = all.Count(r => IsPassOverall(r.OverallResult));
        var failed = all.Count - passed;
        var modules = all.Select(r => r.Module).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var latest = all.OrderByDescending(r => r.ExecutedAt ?? DateTimeOffset.MinValue).FirstOrDefault();

        var moduleMap = all
            .GroupBy(r => r.Module, StringComparer.OrdinalIgnoreCase)
            .Select(g => new NameCountDto
            {
                Name = g.Key,
                Passed = g.Count(x => IsPassOverall(x.OverallResult)),
                Failed = g.Count(x => !IsPassOverall(x.OverallResult)),
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToList();

        var timeline = all
            .Where(r => r.ExecutedAt != null)
            .GroupBy(r => r.ExecutedAt!.Value.UtcDateTime.Date)
            .OrderBy(g => g.Key)
            .Select(g => new TimelinePointDto
            {
                Date = g.Key.ToString("yyyy-MM-dd"),
                Passed = g.Count(x => IsPassOverall(x.OverallResult)),
                Failed = g.Count(x => !IsPassOverall(x.OverallResult)),
                Total = g.Count()
            })
            .ToList();

        return new DashboardDto
        {
            TotalReports = all.Count,
            PassedReports = passed,
            FailedReports = failed,
            ModulesTested = modules,
            LastTestDate = latest?.ExecutedAt,
            LatestReport = latest,
            PassFail =
            [
                new NameCountDto { Name = "Passed", Count = passed, Passed = passed },
                new NameCountDto { Name = "Failed", Count = failed, Failed = failed }
            ],
            ModuleResults = moduleMap,
            Timeline = timeline,
            RecentReports = all.OrderByDescending(r => r.ExecutedAt ?? DateTimeOffset.MinValue).Take(8).ToList()
        };
    }

    public IReadOnlyList<ReportSummaryDto> ListReports(string? module = null, string? overall = null, string? severity = null, string? q = null)
    {
        var byId = new Dictionary<string, ReportSummaryDto>(StringComparer.OrdinalIgnoreCase);
        var hiddenCompanionJsonIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Prefer canonical Markdown aliases in the grid (avoid JSON + MD duplicates).
        foreach (var alias in EnumerateMarkdownAliases())
        {
            byId[alias.Id] = alias;
            if (!string.IsNullOrWhiteSpace(alias.CompanionJsonId))
                hiddenCompanionJsonIds.Add(alias.CompanionJsonId);
        }

        foreach (var f in EnumerateReportFiles())
        {
            var id = Path.GetFileNameWithoutExtension(f)!;
            if (hiddenCompanionJsonIds.Contains(id)) continue; // shown via .md alias instead
            var summary = LoadCore(id)?.Summary;
            if (summary != null) byId[summary.Id] = summary;
        }

        var list = byId.Values
            .OrderByDescending(s => s.ExecutedAt ?? DateTimeOffset.MinValue)
            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!string.IsNullOrWhiteSpace(module))
            list = list.Where(r =>
                r.Module.Contains(module, StringComparison.OrdinalIgnoreCase) ||
                (r.Title?.Contains(module, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.ReportType?.Contains(module, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

        if (!string.IsNullOrWhiteSpace(overall))
        {
            list = overall.Equals("PASS", StringComparison.OrdinalIgnoreCase)
                ? list.Where(r => IsPassOverall(r.OverallResult)).ToList()
                : list.Where(r => r.OverallResult.Contains(overall, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(severity))
        {
            list = severity.ToLowerInvariant() switch
            {
                "critical" => list.Where(r => r.Critical > 0).ToList(),
                "high" => list.Where(r => r.High > 0).ToList(),
                "medium" => list.Where(r => r.Medium > 0).ToList(),
                "low" => list.Where(r => r.Low > 0).ToList(),
                "warning" or "warnings" => list.Where(r => r.Warnings > 0).ToList(),
                _ => list
            };
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            list = list.Where(r =>
                r.Module.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.ReportType.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (r.SourceFileName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                r.OverallResult.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return list;
    }

    public ReportDetailDto? GetDetail(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = Path.GetFileNameWithoutExtension(id);

        // Markdown alias → companion JSON detail with overridden display metadata
        if (TryResolveMarkdownAlias(id, out var aliasMeta, out var companionId))
        {
            var companion = LoadCore(companionId!);
            if (companion == null) return null;
            var detail = EnrichBugsWithHistory(CloneDetail(companion));
            ApplyAliasMetadata(detail, aliasMeta!);
            return detail;
        }

        var core = LoadCore(id);
        return core == null ? null : EnrichBugsWithHistory(CloneDetail(core));
    }

    private ReportDetailDto? LoadCore(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = Path.GetFileNameWithoutExtension(id);
        var path = Path.Combine(_reportsRoot, id + ".json");
        if (!File.Exists(path)) return null;

        var writeUtc = File.GetLastWriteTimeUtc(path);
        if (_cache.TryGetValue(id, out var cached) && cached.WriteUtc == writeUtc)
            return cached.Detail;

        try
        {
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var raw = JsonSerializer.Deserialize<RawReportDocument>(json, JsonOpts) ?? new RawReportDocument();
            var detail = MapDetail(id, path, raw, doc.RootElement);
            ApplyFixResults(detail, doc.RootElement);
            _cache[id] = (writeUtc, detail);
            return detail;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse report {Id}", id);
            return null;
        }
    }

    private IEnumerable<ReportSummaryDto> EnumerateMarkdownAliases()
    {
        if (!Directory.Exists(_reportsRoot)) yield break;

        foreach (var md in Directory.EnumerateFiles(_reportsRoot, "*.md", SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(md);
            if (!fileName.Contains("REPORT", StringComparison.OrdinalIgnoreCase)) continue;

            var aliasId = Path.GetFileNameWithoutExtension(md);
            if (!TryResolveMarkdownAlias(aliasId, out var alias, out _)) continue;
            yield return alias!;
        }
    }

    private bool TryResolveMarkdownAlias(string aliasId, out ReportSummaryDto? alias, out string? companionJsonId)
    {
        alias = null;
        companionJsonId = null;
        var mdPath = Path.Combine(_reportsRoot, aliasId + ".md");
        if (!File.Exists(mdPath)) return false;

        string text;
        try { text = File.ReadAllText(mdPath); }
        catch { return false; }

        var stamp = ExtractMdTableValue(text, "Stamp") ?? ExtractMdStamp(text);
        companionJsonId = ResolveCompanionJsonId(aliasId, stamp);
        if (companionJsonId == null) return false;

        var companion = LoadCore(companionJsonId);
        if (companion == null) return false;

        var h1 = ExtractMarkdownH1(text) ?? companion.Summary.Title;
        var reportType = InferReportType(aliasId, companion.Summary.Title, companion.Summary.FileName);
        var displayTitle = FriendlyAliasTitle(aliasId, h1, reportType);

        alias = CloneSummary(companion.Summary);
        alias.Id = aliasId;
        alias.Title = displayTitle;
        alias.Module = NormalizeModuleName(alias.Module, aliasId);
        alias.ReportType = reportType;
        alias.SourceFileName = Path.GetFileName(mdPath);
        alias.CompanionJsonId = companionJsonId;
        alias.FileName = Path.GetFileName(mdPath);
        alias.JsonUrl = $"/api/v1/reports/{Uri.EscapeDataString(companionJsonId)}/download";
        return true;
    }

    private static void ApplyAliasMetadata(ReportDetailDto detail, ReportSummaryDto alias)
    {
        detail.Summary.Id = alias.Id;
        detail.Summary.Title = alias.Title;
        detail.Summary.Module = alias.Module;
        detail.Summary.ReportType = alias.ReportType;
        detail.Summary.SourceFileName = alias.SourceFileName;
        detail.Summary.CompanionJsonId = alias.CompanionJsonId;
        detail.Summary.FileName = alias.FileName;
        detail.Summary.JsonUrl = alias.JsonUrl;
    }

    private string? ResolveCompanionJsonId(string aliasId, string? stamp)
    {
        var lower = aliasId.ToLowerInvariant();

        // Prefer stamp-matched JSON
        if (!string.IsNullOrWhiteSpace(stamp))
        {
            var candidates = Directory.EnumerateFiles(_reportsRoot, "*.json", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => n != null && n.Contains(stamp, StringComparison.OrdinalIgnoreCase))
                .Cast<string>()
                .ToList();

            if (lower.Contains("postfix"))
            {
                var hit = candidates.FirstOrDefault(n => n.Contains("postfix", StringComparison.OrdinalIgnoreCase))
                       ?? candidates.FirstOrDefault();
                if (hit != null) return hit;
            }

            if (lower.Contains("category"))
            {
                var hit = candidates.FirstOrDefault(n =>
                    n.Contains("category-mgmt", StringComparison.OrdinalIgnoreCase) ||
                    n.Contains("category_mgmt", StringComparison.OrdinalIgnoreCase))
                       ?? candidates.FirstOrDefault(n => n.Contains("category", StringComparison.OrdinalIgnoreCase) &&
                                                         !n.Contains("postfix", StringComparison.OrdinalIgnoreCase));
                if (hit != null) return hit;
            }

            if (candidates.Count > 0) return candidates[0];
        }

        // Fallback by naming convention
        if (lower.Contains("postfix") && lower.Contains("category"))
            return Directory.EnumerateFiles(_reportsRoot, "category-postfix-*.json")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .Select(Path.GetFileNameWithoutExtension)
                .FirstOrDefault();

        if (lower.Contains("category") && lower.Contains("qa_report"))
            return Directory.EnumerateFiles(_reportsRoot, "category-mgmt-*.json")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .Select(Path.GetFileNameWithoutExtension)
                .FirstOrDefault();

        return null;
    }

    private static string FriendlyAliasTitle(string aliasId, string h1, string reportType)
    {
        var lower = aliasId.ToLowerInvariant();
        if (lower.Contains("postfix") && lower.Contains("category"))
            return "Category Management Post-Fix Verification Report";
        if (lower.Contains("category") && lower.Contains("qa_report"))
            return "Category Management QA Report";
        if (lower.Contains("product") && lower.Contains("qa_report"))
            return "Product Management QA Report";
        if (reportType == "Post-Fix Verification Report")
            return string.IsNullOrWhiteSpace(h1) ? aliasId : h1.Trim().TrimStart('#', ' ');
        return string.IsNullOrWhiteSpace(h1) ? aliasId : h1.Trim().TrimStart('#', ' ');
    }

    private static string InferReportType(string id, string? title, string? fileName)
    {
        var blob = $"{id} {title} {fileName}".ToLowerInvariant();
        if (blob.Contains("postfix") || blob.Contains("post-fix") || blob.Contains("post_fix") ||
            blob.Contains("re-verification") || blob.Contains("verification_report"))
            return "Post-Fix Verification Report";
        if (blob.Contains("qa_report") || blob.Contains("qa report") || blob.Contains("-qa-") ||
            Regex.IsMatch(blob, @"\bqa\b"))
            return "Initial QA Report";
        return "Automation Run";
    }

    private static string NormalizeModuleName(string? module, string id)
    {
        var m = (module ?? "").Replace('→', '>').Replace('–', '-').Trim();
        var lower = $"{m} {id}".ToLowerInvariant();
        if (lower.Contains("category")) return "Category Management";
        if (lower.Contains("product")) return "Product Management";
        if (lower.Contains("kiosk")) return "Customer Kiosk";
        if (lower.Contains("admin")) return "Admin Panel";
        if (string.IsNullOrWhiteSpace(m)) return InferModuleFromFile(id, id);
        // Strip "Admin Panel → " prefixes
        var idx = m.IndexOf("Category Management", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) return "Category Management";
        return m;
    }

    private static string? ExtractMarkdownH1(string text)
    {
        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.Trim();
            if (line.StartsWith("# "))
                return line[2..].Trim();
        }
        return null;
    }

    private static string? ExtractMdTableValue(string text, string field)
    {
        var rx = new Regex(@"\|\s*\*?\*?[^\|]*" + Regex.Escape(field) + @"[^\|]*\*?\*?\s*\|\s*\*?\*?([^\|]+?)\*?\*?\s*\|",
            RegexOptions.IgnoreCase);
        var m = rx.Match(text);
        return m.Success ? m.Groups[1].Value.Trim().Trim('*', ' ') : null;
    }

    private static string? ExtractMdStamp(string text)
    {
        var m = Regex.Match(text, @"\b(\d{4}-\d{2}-\d{2}T\d{2}-\d{2}-\d{2}-\d+Z)\b");
        return m.Success ? m.Value : null;
    }

    private static ReportSummaryDto CloneSummary(ReportSummaryDto s) => new()
    {
        Id = s.Id,
        FileName = s.FileName,
        Module = s.Module,
        Title = s.Title,
        ReportType = s.ReportType,
        OverallResult = s.OverallResult,
        ExecutedAt = s.ExecutedAt,
        Date = s.Date,
        Time = s.Time,
        Browser = s.Browser,
        BaseUrl = s.BaseUrl,
        ApiUrl = s.ApiUrl,
        TotalTestCases = s.TotalTestCases,
        Passed = s.Passed,
        Failed = s.Failed,
        Warnings = s.Warnings,
        Critical = s.Critical,
        High = s.High,
        Medium = s.Medium,
        Low = s.Low,
        DurationSeconds = s.DurationSeconds,
        TracePath = s.TracePath,
        HasTrace = s.HasTrace,
        HasScreenshots = s.HasScreenshots,
        HasVideo = s.HasVideo,
        JsonUrl = s.JsonUrl,
        SourceFileName = s.SourceFileName,
        CompanionJsonId = s.CompanionJsonId
    };

    private static void ApplyFixResults(ReportDetailDto detail, JsonElement root)
    {
        if (!root.TryGetProperty("fixResults", out var fr) || fr.ValueKind != JsonValueKind.Object)
            return;

        foreach (var prop in fr.EnumerateObject())
        {
            var status = prop.Value.TryGetProperty("status", out var st) ? st.GetString() ?? "VERIFIED" : "VERIFIED";
            var notes = prop.Value.TryGetProperty("notes", out var n) ? n.GetString() : null;
            var evidence = prop.Value.TryGetProperty("evidence", out var e) && e.ValueKind == JsonValueKind.String
                ? e.GetString()
                : null;

            detail.Bugs.Add(new BugDto
            {
                BugId = prop.Name,
                Severity = "High",
                Module = detail.Summary.Module,
                IssueSummary = $"Previously reported issue {prop.Name}",
                ActualResult = notes,
                RootCause = "See original Category Management QA findings",
                ProposedFix = notes,
                Status = status.Equals("VERIFIED", StringComparison.OrdinalIgnoreCase) ? "Fixed" : status,
                WhatChanged = notes,
                WhyFixWorks = status.Equals("VERIFIED", StringComparison.OrdinalIgnoreCase)
                    ? "Post-fix verification confirmed the issue is resolved."
                    : null,
                FilesChanged = GuessFiles(new BugDto { IssueSummary = prop.Name + " category", Module = "Category" })
            });

            if (!string.IsNullOrWhiteSpace(evidence))
            {
                var url = ToEvidenceUrl(evidence);
                if (url != null && !detail.Screenshots.Contains(url))
                    detail.Screenshots.Add(url);
            }

            detail.FixHistory.Add(new FixHistoryDto
            {
                IssueFound = prop.Name,
                FixApplied = notes,
                DateFixed = detail.Summary.ExecutedAt,
                VerificationResult = status,
                FixedInReportId = detail.Summary.Id,
                FilesChanged = GuessFiles(new BugDto { IssueSummary = "category delete", Module = "Category" })
            });
        }
    }

    private static ReportDetailDto CloneDetail(ReportDetailDto src) => new()
    {
        Summary = CloneSummary(src.Summary),
        TestCases = src.TestCases,
        Scenarios = src.Scenarios,
        Bugs = src.Bugs.Select(b => new BugDto
        {
            BugId = b.BugId,
            Severity = b.Severity,
            Module = b.Module,
            IssueSummary = b.IssueSummary,
            ActualResult = b.ActualResult,
            ExpectedResult = b.ExpectedResult,
            RootCause = b.RootCause,
            ProposedFix = b.ProposedFix,
            Status = b.Status,
            WhatChanged = b.WhatChanged,
            FilesChanged = b.FilesChanged.ToList(),
            WhyFixWorks = b.WhyFixWorks,
            FixedInReportId = b.FixedInReportId,
            FixedAt = b.FixedAt
        }).ToList(),
        FixHistory = new List<FixHistoryDto>(),
        Steps = src.Steps,
        DatabaseChecks = src.DatabaseChecks,
        ApiCalls = src.ApiCalls,
        Telemetry = src.Telemetry,
        Screenshots = src.Screenshots,
        Videos = src.Videos,
        TraceDownloadUrl = src.TraceDownloadUrl,
        JsonDownloadUrl = src.JsonDownloadUrl,
        Raw = src.Raw
    };

    public CompareResultDto? Compare(string leftId, string rightId)
    {
        var left = GetDetail(leftId);
        var right = GetDetail(rightId);
        if (left == null || right == null) return null;

        // Chronological: older = left, newer = right for semantic labels
        var older = (left.Summary.ExecutedAt ?? DateTimeOffset.MinValue) <= (right.Summary.ExecutedAt ?? DateTimeOffset.MinValue) ? left : right;
        var newer = older == left ? right : left;

        var olderKeys = older.Bugs.Select(BugKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newerKeys = newer.Bugs.Select(BugKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newBugs = newer.Bugs.Where(b => !olderKeys.Contains(BugKey(b))).ToList();
        var fixedBugs = older.Bugs.Where(b => !newerKeys.Contains(BugKey(b))).Select(b =>
        {
            b.Status = "Fixed";
            b.FixedInReportId = newer.Summary.Id;
            b.FixedAt = newer.Summary.ExecutedAt;
            return b;
        }).ToList();
        var remaining = newer.Bugs.Where(b => olderKeys.Contains(BugKey(b))).ToList();
        var regression = newBugs.Where(b =>
            older.TestCases.Any(t =>
                string.Equals(NormalizeCase(t.Description), NormalizeCase(b.IssueSummary), StringComparison.OrdinalIgnoreCase) &&
                t.Status.Equals("PASS", StringComparison.OrdinalIgnoreCase))).ToList();

        return new CompareResultDto
        {
            LeftId = older.Summary.Id,
            RightId = newer.Summary.Id,
            NewBugs = newBugs,
            FixedBugs = fixedBugs,
            RemainingBugs = remaining,
            RegressionBugs = regression
        };
    }

    public SearchResultDto Search(string q)
    {
        var reports = ListReports(q: q).ToList();
        var bugs = new List<BugDto>();
        foreach (var r in reports.Take(40))
        {
            var d = GetDetail(r.Id);
            if (d == null) continue;
            bugs.AddRange(d.Bugs.Where(b =>
                b.IssueSummary.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                b.BugId.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                b.Module.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (b.Severity?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)));
        }

        return new SearchResultDto { Reports = reports, Bugs = bugs.Take(100).ToList() };
    }

    public string? ResolveArtifactPath(string relativeOrAbsolute)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsolute)) return null;
        var p = relativeOrAbsolute.Trim().Replace('/', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(p) && File.Exists(p)) return p;

        var candidates = new[]
        {
            Path.Combine(_qaRoot, p),
            Path.Combine(_qaRoot, "evidence", Path.GetFileName(p)),
            Path.Combine(_qaRoot, "artifacts", "traces", Path.GetFileName(p)),
            Path.Combine(_qaRoot, "artifacts", "videos", Path.GetFileName(p)),
            Path.Combine(_qaRoot, "artifacts", "screenshots", Path.GetFileName(p)),
            p
        };

        foreach (var c in candidates)
        {
            try
            {
                var full = Path.GetFullPath(c);
                if (File.Exists(full) && full.StartsWith(_qaRoot, StringComparison.OrdinalIgnoreCase))
                    return full;
            }
            catch { /* ignore */ }
        }

        // Allow absolute paths under QA root only
        try
        {
            if (Path.IsPathRooted(p))
            {
                var full = Path.GetFullPath(p);
                if (File.Exists(full) && full.StartsWith(_qaRoot, StringComparison.OrdinalIgnoreCase))
                    return full;
            }
        }
        catch { /* ignore */ }

        return null;
    }

    private IEnumerable<string> EnumerateReportFiles()
    {
        if (!Directory.Exists(_reportsRoot)) yield break;
        foreach (var f in Directory.EnumerateFiles(_reportsRoot, "*.json", SearchOption.TopDirectoryOnly)
                     .OrderByDescending(File.GetLastWriteTimeUtc))
        {
            var name = Path.GetFileName(f);
            if (name.Equals("extra-telemetry.json", StringComparison.OrdinalIgnoreCase)) continue;
            yield return f;
        }
    }

    private ReportDetailDto EnrichBugsWithHistory(ReportDetailDto detail)
    {
        // Clone-ish enrichment: mark bugs fixed if a newer report for same module no longer has them
        var moduleReports = ListReports(module: InferModuleKey(detail.Summary))
            .Where(r => string.Equals(InferModuleKey(r), InferModuleKey(detail.Summary), StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.ExecutedAt ?? DateTimeOffset.MinValue)
            .ToList();

        var newer = moduleReports
            .Where(r => (r.ExecutedAt ?? DateTimeOffset.MinValue) > (detail.Summary.ExecutedAt ?? DateTimeOffset.MinValue))
            .ToList();

        var fixHistory = new List<FixHistoryDto>();
        foreach (var bug in detail.Bugs)
        {
            foreach (var n in newer)
            {
                var nd = LoadCore(n.Id);
                if (nd == null) continue;
                var stillOpen = nd.Bugs.Any(b => BugKey(b) == BugKey(bug));
                if (!stillOpen)
                {
                    bug.Status = "Fixed";
                    bug.FixedInReportId = n.Id;
                    bug.FixedAt = n.ExecutedAt;
                    bug.FilesChanged = bug.FilesChanged.Count > 0 ? bug.FilesChanged : GuessFiles(bug);
                    bug.ProposedFix ??= SuggestFix(bug);
                    bug.WhatChanged = $"No longer failing in report {n.Id} ({n.OverallResult}).";
                    bug.WhyFixWorks = "Later automation run for the same module no longer reports this failure.";
                    fixHistory.Add(new FixHistoryDto
                    {
                        IssueFound = bug.IssueSummary,
                        FixApplied = bug.ProposedFix,
                        FilesChanged = bug.FilesChanged,
                        DateFixed = n.ExecutedAt,
                        VerificationResult = n.OverallResult,
                        FoundInReportId = detail.Summary.Id,
                        FixedInReportId = n.Id
                    });
                    break;
                }
            }

            if (bug.Status != "Fixed")
            {
                bug.ProposedFix ??= SuggestFix(bug);
                if (bug.FilesChanged.Count == 0) bug.FilesChanged = GuessFiles(bug);
            }
        }

        // Also build history from older→this when this report passes cases that failed before
        var older = moduleReports
            .Where(r => (r.ExecutedAt ?? DateTimeOffset.MinValue) < (detail.Summary.ExecutedAt ?? DateTimeOffset.MinValue))
            .LastOrDefault();
        if (older != null)
        {
            var od = LoadCore(older.Id);
            if (od != null)
            {
                foreach (var oldBug in od.Bugs)
                {
                    var resolved = !detail.Bugs.Any(b => BugKey(b) == BugKey(oldBug)) &&
                                   detail.TestCases.Any(t =>
                                       NormalizeCase(t.Description).Contains(NormalizeCase(oldBug.IssueSummary).Split(' ').FirstOrDefault() ?? "___", StringComparison.OrdinalIgnoreCase)
                                       || t.Status == "PASS");
                    // Simpler: if old bug key absent from current issues
                    if (!detail.Bugs.Any(b => BugKey(b) == BugKey(oldBug)))
                    {
                        fixHistory.Add(new FixHistoryDto
                        {
                            IssueFound = oldBug.IssueSummary,
                            FixApplied = SuggestFix(oldBug),
                            FilesChanged = GuessFiles(oldBug),
                            DateFixed = detail.Summary.ExecutedAt,
                            VerificationResult = detail.Summary.OverallResult,
                            FoundInReportId = older.Id,
                            FixedInReportId = detail.Summary.Id
                        });
                    }
                }
            }
        }

        detail.FixHistory = fixHistory
            .GroupBy(f => f.IssueFound + "|" + f.FixedInReportId)
            .Select(g => g.First())
            .ToList();

        return detail;
    }

    private ReportDetailDto MapDetail(string id, string path, RawReportDocument raw, JsonElement root)
    {
        var meta = raw.Meta;
        var summaryEl = raw.Summary;

        var title = Str(meta, "title") ?? id;
        var module = NormalizeModuleName(Str(meta, "module") ?? InferModuleFromFile(id, title), id);
        var reportType = InferReportType(id, title, Path.GetFileName(path));
        // Prefer friendly titles for known category reports
        if (id.Contains("postfix", StringComparison.OrdinalIgnoreCase) &&
            id.Contains("category", StringComparison.OrdinalIgnoreCase))
            title = "Category Management Post-Fix Verification Report";
        else if (Regex.IsMatch(id, @"category-mgmt-", RegexOptions.IgnoreCase))
            title = string.Equals(reportType, "Initial QA Report", StringComparison.OrdinalIgnoreCase)
                ? "Category Management QA Report"
                : title;
        var stamp = Str(meta, "stamp");
        var finished = ParseDate(Str(meta, "finishedAt")) ?? ParseStamp(stamp) ?? File.GetLastWriteTimeUtc(path);
        var browser = Str(meta, "browser");
        var baseUrl = Str(meta, "baseUrl");
        var apiUrl = Str(meta, "apiUrl");
        var tracePath = Str(meta, "tracePath");

        var passes = raw.Passes ?? raw.Tests ?? new List<RawCase>();
        var issues = raw.Issues ?? raw.Failures ?? new List<RawIssue>();

        int passed = Int(summaryEl, "passed") ?? passes.Count(p => !string.Equals(p.Status, "FAIL", StringComparison.OrdinalIgnoreCase));
        int failed = Int(summaryEl, "failed") ?? issues.Count;
        int warnings = Int(summaryEl, "warnings") ?? 0;
        int critical = Int(summaryEl, "critical") ?? issues.Count(i => Eq(i.Severity, "Critical"));
        int high = Int(summaryEl, "high") ?? issues.Count(i => Eq(i.Severity, "High"));
        int medium = Int(summaryEl, "medium") ?? issues.Count(i => Eq(i.Severity, "Medium"));
        int low = Int(summaryEl, "low") ?? issues.Count(i => Eq(i.Severity, "Low"));
        int total = Int(summaryEl, "totalTestCases") ?? (passed + failed);

        var overall = Str(summaryEl, "overall");
        if (string.IsNullOrWhiteSpace(overall))
        {
            overall = failed == 0 ? "PASS" : (critical > 0 ? "FAIL" : "PASS WITH FINDINGS");
        }

        var screenshots = CollectScreenshots(id, passes, issues, stamp);
        var videos = CollectVideos(stamp, id);
        var hasTrace = !string.IsNullOrWhiteSpace(tracePath) && (File.Exists(tracePath!) || ResolveArtifactPath(tracePath!) != null);

        DateTimeOffset? started = ParseStamp(stamp);
        double? duration = null;
        if (started != null)
            duration = Math.Max(0, (finished - started.Value).TotalSeconds);

        var summary = new ReportSummaryDto
        {
            Id = id,
            FileName = Path.GetFileName(path),
            Module = module,
            Title = title,
            ReportType = reportType,
            SourceFileName = Path.GetFileName(path),
            OverallResult = overall.ToUpperInvariant().Contains("FAIL") && !overall.Contains("FINDINGS", StringComparison.OrdinalIgnoreCase) && failed > 0 && critical > 0
                ? overall
                : overall,
            ExecutedAt = finished,
            Date = finished.ToLocalTime().ToString("yyyy-MM-dd"),
            Time = finished.ToLocalTime().ToString("HH:mm:ss"),
            Browser = browser,
            BaseUrl = baseUrl,
            ApiUrl = apiUrl,
            TotalTestCases = total,
            Passed = passed,
            Failed = failed,
            Warnings = warnings,
            Critical = critical,
            High = high,
            Medium = medium,
            Low = low,
            DurationSeconds = duration,
            TracePath = tracePath,
            HasTrace = hasTrace,
            HasScreenshots = screenshots.Count > 0,
            HasVideo = videos.Count > 0,
            JsonUrl = $"/api/v1/reports/{Uri.EscapeDataString(id)}/download"
        };

        // Normalize overall badge
        if (failed == 0) summary.OverallResult = string.IsNullOrWhiteSpace(Str(summaryEl, "overall")) ? "PASS" : (Str(summaryEl, "overall") ?? "PASS");
        else if (critical > 0) summary.OverallResult = "FAIL";
        else summary.OverallResult = "PASS WITH FINDINGS";

        var testCases = new List<TestCaseDto>();
        foreach (var p in passes)
        {
            var desc = p.TestCase ?? p.Name ?? "Unnamed";
            testCases.Add(new TestCaseDto
            {
                Id = ExtractTcId(desc) ?? p.Id ?? $"PASS-{testCases.Count + 1:000}",
                Description = desc,
                Status = string.IsNullOrWhiteSpace(p.Status) ? "PASS" : p.Status.ToUpperInvariant(),
                Evidence = ToEvidenceUrl(p.Screenshot),
                Module = p.Module,
                Notes = p.Notes
            });
        }

        foreach (var issue in issues)
        {
            var desc = issue.TestCase ?? "Failed test";
            testCases.Add(new TestCaseDto
            {
                Id = issue.Id ?? ExtractTcId(desc) ?? $"FAIL-{testCases.Count + 1:000}",
                Description = desc,
                Status = "FAIL",
                Evidence = ToEvidenceUrl(issue.Screenshot),
                Module = issue.Module,
                Notes = issue.Actual
            });
        }

        var bugs = issues.Select((issue, idx) => new BugDto
        {
            BugId = issue.Id ?? $"BUG-{idx + 1:000}",
            Severity = issue.Severity ?? "Medium",
            Module = issue.Module ?? module,
            IssueSummary = issue.TestCase ?? "Failure",
            ActualResult = issue.Actual,
            ExpectedResult = issue.Expected,
            RootCause = issue.PossibleRootCause ?? issue.RootCause,
            ProposedFix = issue.ProposedFix ?? SuggestFix(new BugDto
            {
                IssueSummary = issue.TestCase ?? "",
                ActualResult = issue.Actual,
                RootCause = issue.PossibleRootCause ?? issue.RootCause
            }),
            Status = "Open",
            FilesChanged = issue.FilesLikely?.ToList() ?? new List<string>()
        }).ToList();

        var scenarios = BuildScenarios(testCases);
        var steps = BuildSteps(testCases, issues);
        var dbChecks = testCases
            .Where(t => Regex.IsMatch(t.Description + " " + (t.Module ?? ""), @"persistence|database|\bdb\b|sql", RegexOptions.IgnoreCase))
            .Select(t => new DbCheckDto { Name = t.Description, Status = t.Status, Notes = t.Notes })
            .ToList();

        var apiCalls = ExtractApiCalls(raw.Telemetry, issues);

        var telemetry = new TelemetryDto();
        if (raw.Telemetry is JsonElement tel && tel.ValueKind == JsonValueKind.Object)
        {
            telemetry.ConsoleErrors = ArrStr(tel, "consoleErrors");
            telemetry.JsErrors = ArrStr(tel, "jsErrors");
            telemetry.NetworkErrors = ArrObj(tel, "networkErrors");
            telemetry.ApiErrors = ArrObj(tel, "apiErrors");
        }

        return new ReportDetailDto
        {
            Summary = summary,
            TestCases = testCases,
            Scenarios = scenarios,
            Bugs = bugs,
            Steps = steps,
            DatabaseChecks = dbChecks,
            ApiCalls = apiCalls,
            Telemetry = telemetry,
            Screenshots = screenshots,
            Videos = videos,
            TraceDownloadUrl = hasTrace ? $"/api/v1/artifacts/trace?reportId={Uri.EscapeDataString(id)}" : null,
            JsonDownloadUrl = summary.JsonUrl,
            // Omit huge raw payloads (e.g. postfix apiLog) from API responses
            Raw = jsonLengthHint(root) > 400_000 ? null : root.Clone()
        };
    }

    private static long jsonLengthHint(JsonElement root)
    {
        try { return root.GetRawText().Length; }
        catch { return 0; }
    }

    private List<string> CollectScreenshots(string id, List<RawCase> passes, List<RawIssue> issues, string? stamp)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in passes)
            if (!string.IsNullOrWhiteSpace(p.Screenshot)) set.Add(ToEvidenceUrl(p.Screenshot)!);
        foreach (var i in issues)
            if (!string.IsNullOrWhiteSpace(i.Screenshot)) set.Add(ToEvidenceUrl(i.Screenshot)!);

        var evidenceRoot = Path.Combine(_qaRoot, "evidence");
        if (Directory.Exists(evidenceRoot))
        {
            var moduleFolder = InferEvidenceFolder(id);
            var dirs = new List<string>();
            if (!string.IsNullOrEmpty(moduleFolder))
            {
                var d = Path.Combine(evidenceRoot, moduleFolder);
                if (Directory.Exists(d)) dirs.Add(d);
            }
            dirs.AddRange(Directory.EnumerateDirectories(evidenceRoot));

            foreach (var dir in dirs.Distinct())
            {
                foreach (var file in Directory.EnumerateFiles(dir, "*.png"))
                {
                    var name = Path.GetFileName(file);
                    if (stamp != null && name.Contains(stamp, StringComparison.OrdinalIgnoreCase) ||
                        name.Contains(id, StringComparison.OrdinalIgnoreCase))
                    {
                        var rel = Path.GetRelativePath(_qaRoot, file).Replace('\\', '/');
                        set.Add($"/api/v1/artifacts/file?path={Uri.EscapeDataString(rel)}");
                    }
                }
            }
        }

        return set.OrderBy(x => x).ToList();
    }

    private List<string> CollectVideos(string? stamp, string id)
    {
        var videosDir = Path.Combine(_qaRoot, "artifacts", "videos");
        if (!Directory.Exists(videosDir)) return new List<string>();
        return Directory.EnumerateFiles(videosDir, "*.webm")
            .Concat(Directory.EnumerateFiles(videosDir, "*.mp4"))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Take(6)
            .Select(f =>
            {
                var rel = Path.GetRelativePath(_qaRoot, f).Replace('\\', '/');
                return $"/api/v1/artifacts/file?path={Uri.EscapeDataString(rel)}";
            })
            .ToList();
    }

    private static List<ScenarioDto> BuildScenarios(List<TestCaseDto> cases)
    {
        var groups = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in cases)
        {
            var key = Regex.Replace(c.Description, @"^(TC-[A-Z]+-\d+[a-z]?\s*)", "", RegexOptions.IgnoreCase).Trim();
            if (key.Length > 48) key = key[..48];
            if (!groups.ContainsKey(key)) groups[key] = c.Status.Equals("PASS", StringComparison.OrdinalIgnoreCase);
            else groups[key] = groups[key] && c.Status.Equals("PASS", StringComparison.OrdinalIgnoreCase);
        }

        return groups.Select(kv => new ScenarioDto
        {
            Name = kv.Key,
            Status = kv.Value ? "PASS" : "FAIL"
        }).Take(40).ToList();
    }

    private static List<StepDto> BuildSteps(List<TestCaseDto> cases, List<RawIssue> issues)
    {
        var steps = new List<StepDto>();
        var order = 1;
        foreach (var c in cases)
        {
            steps.Add(new StepDto
            {
                Order = order++,
                Description = c.Description,
                Status = c.Status
            });
        }

        if (steps.Count == 0)
        {
            string[] defaults =
            [
                "Open application", "Navigate to module", "Execute primary flow",
                "Verify API", "Verify database persistence", "Capture evidence"
            ];
            foreach (var d in defaults)
                steps.Add(new StepDto { Order = order++, Description = d, Status = issues.Count == 0 ? "PASS" : "FAIL" });
        }

        return steps;
    }

    private static List<ApiCallDto> ExtractApiCalls(JsonElement? telemetry, List<RawIssue> issues)
    {
        var list = new List<ApiCallDto>();
        if (telemetry is JsonElement tel && tel.ValueKind == JsonValueKind.Object)
        {
            foreach (var el in ArrObj(tel, "apiErrors"))
            {
                list.Add(new ApiCallDto
                {
                    Method = el.TryGetProperty("method", out var m) ? m.GetString() ?? "GET" : "GET",
                    Endpoint = el.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "",
                    Status = el.TryGetProperty("status", out var s) && s.TryGetInt32(out var si) ? si : null,
                    Result = "FAIL",
                    BodyPreview = el.TryGetProperty("body", out var b)
                        ? (b.ValueKind == JsonValueKind.String ? b.GetString() : b.ToString())
                        : null
                });
            }
        }

        foreach (var issue in issues)
        {
            if (issue.Actual != null && issue.Actual.Contains("HTTP", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new ApiCallDto
                {
                    Method = "?",
                    Endpoint = issue.TestCase ?? "unknown",
                    Result = "FAIL",
                    BodyPreview = issue.Actual
                });
            }
        }

        return list;
    }

    private static string SuggestFix(BugDto bug)
    {
        var text = $"{bug.IssueSummary} {bug.ActualResult} {bug.RootCause}".ToLowerInvariant();
        if (text.Contains("500") && text.Contains("delete") && text.Contains("category"))
            return "Before delete, count linked products; return HTTP 409 Conflict with a friendly detail instead of bubbling SqlException as 500.";
        if (text.Contains("availability") || text.Contains("is_available"))
            return "Add an availability/active column to products, expose it in API DTOs, and add an Admin toggle on the product form.";
        if (text.Contains("upload") || text.Contains("file input") || text.Contains("image"))
            return "Wire Blazor InputFile to POST /api/v1/upload/image and persist the returned /uploads/... path.";
        if (text.Contains("email") || text.Contains("smtp"))
            return "Configure SMTP credentials or enable HTTP email fallback; mark email_sent only after successful delivery.";
        if (!string.IsNullOrWhiteSpace(bug.RootCause))
            return "Address root cause: " + bug.RootCause;
        return "Investigate failing assertion, add regression coverage, and re-run the module suite.";
    }

    private static List<string> GuessFiles(BugDto bug)
    {
        if (bug.FilesChanged.Count > 0) return bug.FilesChanged;
        var text = $"{bug.IssueSummary} {bug.Module}".ToLowerInvariant();
        if (text.Contains("category"))
            return ["CategoryService.cs", "CategoryDAL.cs", "CategoriesController.cs", "Dashboard.razor"];
        if (text.Contains("product"))
            return ["ProductService.cs", "ProductDAL.cs", "ProductsController.cs", "Dashboard.razor"];
        if (text.Contains("upload") || text.Contains("image"))
            return ["UploadController.cs", "ApiClient.cs", "Dashboard.razor"];
        return ["(see report filesLikely)"];
    }

    private static string InferModuleFromFile(string id, string title)
    {
        var lower = id.ToLowerInvariant();
        if (lower.StartsWith("product") || lower.Contains("product_management")) return "Product Management";
        if (lower.Contains("category")) return "Category Management";
        if (lower.StartsWith("admin")) return "Admin Panel";
        if (lower.StartsWith("kiosk") || lower.StartsWith("qa-kiosk")) return "Customer Kiosk";
        if (lower.StartsWith("headed")) return "Headed Setup";
        if (lower.StartsWith("qa-report")) return "QA Suite";
        return title.Split('—', '-', '|')[0].Trim();
    }

    private static string InferEvidenceFolder(string id)
    {
        var lower = id.ToLowerInvariant();
        if (lower.StartsWith("product")) return "product-mgmt";
        if (lower.StartsWith("category-postfix")) return "category-mgmt";
        if (lower.StartsWith("category")) return "category-mgmt";
        if (lower.StartsWith("admin")) return "admin-panel";
        if (lower.StartsWith("kiosk")) return "kiosk";
        return "";
    }

    private static string InferModuleKey(ReportSummaryDto s)
    {
        var m = s.Module.ToLowerInvariant();
        if (m.Contains("product")) return "product";
        if (m.Contains("category")) return "category";
        if (m.Contains("kiosk")) return "kiosk";
        if (m.Contains("admin")) return "admin";
        return m;
    }

    private static string BugKey(BugDto b) =>
        NormalizeCase(b.IssueSummary) + "|" + (b.Severity ?? "").ToLowerInvariant();

    private static string NormalizeCase(string? s) =>
        Regex.Replace((s ?? "").ToLowerInvariant(), @"\s+", " ").Trim();

    private static string? ExtractTcId(string desc)
    {
        var m = Regex.Match(desc, @"^(TC-[A-Z]+-\d+[a-z]?)");
        return m.Success ? m.Value : null;
    }

    private static string? ToEvidenceUrl(string? screenshot)
    {
        if (string.IsNullOrWhiteSpace(screenshot)) return null;
        if (screenshot.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return screenshot;
        var rel = screenshot.Replace('\\', '/').TrimStart('/');
        if (!rel.StartsWith("evidence/", StringComparison.OrdinalIgnoreCase) &&
            !rel.StartsWith("artifacts/", StringComparison.OrdinalIgnoreCase))
            rel = "evidence/" + rel.TrimStart('/');
        return $"/api/v1/artifacts/file?path={Uri.EscapeDataString(rel)}";
    }

    private static bool IsPassOverall(string overall) =>
        overall.Contains("PASS", StringComparison.OrdinalIgnoreCase) &&
        !overall.Equals("FAIL", StringComparison.OrdinalIgnoreCase);

    private static bool Eq(string? a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string? Str(JsonElement? el, string name)
    {
        if (el is not JsonElement e || e.ValueKind != JsonValueKind.Object) return null;
        if (!e.TryGetProperty(name, out var p)) return null;
        return p.ValueKind == JsonValueKind.String ? p.GetString() : p.ToString();
    }

    private static int? Int(JsonElement? el, string name)
    {
        if (el is not JsonElement e || e.ValueKind != JsonValueKind.Object) return null;
        if (!e.TryGetProperty(name, out var p)) return null;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var i)) return i;
        if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out i)) return i;
        return null;
    }

    private static List<string> ArrStr(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Array) return new();
        return p.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : x.ToString())
            .Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
    }

    private static List<JsonElement> ArrObj(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Array) return new();
        return p.EnumerateArray().Select(x => x.Clone()).ToList();
    }

    private static DateTimeOffset? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : null;
    }

    private static DateTimeOffset? ParseStamp(string? stamp)
    {
        if (string.IsNullOrWhiteSpace(stamp)) return null;
        // 2026-08-05T06-14-08-209Z
        var m = Regex.Match(stamp, @"^(\d{4}-\d{2}-\d{2})T(\d{2})-(\d{2})-(\d{2})-(\d+)Z?$");
        if (!m.Success) return ParseDate(stamp.Replace('-', ':').Replace("T", "T").TrimEnd('Z') + "Z");
        var iso = $"{m.Groups[1].Value}T{m.Groups[2].Value}:{m.Groups[3].Value}:{m.Groups[4].Value}.{m.Groups[5].Value}Z";
        return ParseDate(iso);
    }
}
