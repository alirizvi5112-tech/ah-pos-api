namespace FastFoodPOS.QAReports.API.Options;

public class QaReportsOptions
{
    public const string SectionName = "QaReports";

    /// <summary>Absolute or relative path to QA_Automation root (contains reports/, evidence/, artifacts/).</summary>
    public string RootPath { get; set; } = "";
}
