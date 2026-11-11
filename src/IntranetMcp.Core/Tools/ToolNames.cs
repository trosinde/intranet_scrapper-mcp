namespace IntranetMcp.Core.Tools;

/// <summary>MCP tool names. They are identical to v1 so existing prompts keep working.</summary>
public static class ToolNames
{
    public const string FetchPage = "intranet_fetch_page";
    public const string ExtractText = "intranet_extract_text";
    public const string ExtractImages = "intranet_extract_images";
    public const string Screenshot = "intranet_screenshot";
    public const string DownloadPdf = "intranet_download_pdf";
    public const string ExtractPdfText = "intranet_extract_pdf_text";
    public const string ExecuteJs = "intranet_execute_js";

    public static IReadOnlyList<string> All { get; } =
    [
        FetchPage, ExtractText, ExtractImages, Screenshot, DownloadPdf, ExtractPdfText, ExecuteJs,
    ];
}
