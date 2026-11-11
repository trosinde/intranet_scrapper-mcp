using System.Text.Json;
using System.Text.Json.Nodes;

namespace IntranetMcp.Core.Tools;

/// <summary>
/// The 7 tools with the v1 schemas (names, parameters, descriptions, defaults). Only
/// <c>savePath</c> (download_pdf) and <c>filePath</c> (extract_pdf_text) are replaced by
/// <c>fileName</c>, which is resolved inside data\downloads\.
/// </summary>
public static class ToolCatalog
{
    private const string RenderProperties = """
        "waitStrategy": { "type": "string", "enum": ["dom-stable", "networkidle", "load", "domcontentloaded"], "default": "dom-stable",
          "description": "How to wait for page readiness. 'dom-stable' (default) uses a MutationObserver. 'networkidle' is legacy and fails on SharePoint Modern. 'load' / 'domcontentloaded' are faster but less reliable for SPAs." },
        "settleMs": { "type": "number", "default": 1500,
          "description": "For waitStrategy 'dom-stable': milliseconds the DOM must stay mutation-free before considered ready. Default 1500." },
        "autoScroll": { "type": "boolean", "default": true,
          "description": "Auto-scroll the page after load to trigger lazy hydration (SharePoint web parts, lazy images, virtualized lists). Default true." },
        "includeFrames": { "type": "boolean", "default": true,
          "description": "Include text from same-origin iframes (SharePoint list views, embed webparts). Default true." },
        "readabilityMode": { "type": "boolean", "default": false,
          "description": "Strip nav/header/footer/aside boilerplate and prefer the main content container. Default false (opt-in)." }
        """;

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        Page(ToolNames.FetchPage,
            "Fetch HTML content from an intranet page using authenticated Edge browser. SPA-aware: waits for DOM stability and triggers lazy-load by default. Supports Windows Authentication (NTLM/Kerberos).",
            """
            "url": { "type": "string", "description": "Intranet URL to fetch (e.g., http://intranet.company.com/page)" },
            "waitForSelector": { "type": "string", "description": "Optional CSS selector to wait for before considering page loaded (e.g., '.content-loaded')" },
            "timeout": { "type": "number", "default": 30000, "description": "Timeout in milliseconds (default: 30000)" },
            """,
            ["url"]),
        Page(ToolNames.ExtractText,
            "Extract text from an intranet page after SPA rendering. By default collects text from all same-origin frames; pass readabilityMode=true to strip boilerplate. Returns plain text, markdown, or HTML.",
            """
            "url": { "type": "string", "description": "Intranet page URL" },
            "selector": { "type": "string", "description": "Optional CSS selector to extract text from a specific element. Overrides includeFrames/readabilityMode." },
            "format": { "type": "string", "enum": ["plain", "markdown", "html"], "default": "plain", "description": "Output format" },
            """,
            ["url"]),
        Page(ToolNames.ExtractImages,
            "Extract images from an intranet page (post-render, so lazy-loaded images are included). Returns URLs, alt text, and dimensions. Optionally downloads as base64.",
            """
            "url": { "type": "string", "description": "Intranet page URL" },
            "selector": { "type": "string", "description": "Optional CSS selector to filter images (e.g., '.gallery img')" },
            "downloadImages": { "type": "boolean", "default": false, "description": "Download images and return as base64-encoded data" },
            """,
            ["url"]),
        Page(ToolNames.Screenshot,
            "Take a screenshot of an intranet page after SPA rendering. Returns base64-encoded PNG/JPEG. Auto-scroll triggers lazy images first.",
            """
            "url": { "type": "string", "description": "Intranet page URL" },
            "fullPage": { "type": "boolean", "default": false, "description": "Capture full scrollable page instead of just viewport" },
            "format": { "type": "string", "enum": ["png", "jpeg"], "default": "png", "description": "Image format" },
            """,
            ["url"]),
        Plain(ToolNames.DownloadPdf,
            "Download a PDF file from an authenticated intranet URL into the IntranetMcp download folder. Returns the file name (for intranet_extract_pdf_text), file size, and optionally base64-encoded content. Supports Windows Authentication.",
            """
            "url": { "type": "string", "description": "PDF URL on intranet" },
            "fileName": { "type": "string", "description": "Optional file name (no folders) inside the IntranetMcp download folder. If not provided, a name is derived from the URL." },
            "returnBase64": { "type": "boolean", "default": false, "description": "Return PDF content as base64-encoded string" }
            """,
            ["url"], readOnly: false, hasUrl: true),
        Plain(ToolNames.ExtractPdfText,
            "Extract text from a PDF in the IntranetMcp download folder. Returns extracted text, page count, and metadata. Use after intranet_download_pdf.",
            """
            "fileName": { "type": "string", "description": "File name returned by intranet_download_pdf (inside the download folder)" }
            """,
            ["fileName"], readOnly: true, hasUrl: false),
        Page(ToolNames.ExecuteJs,
            "Execute JavaScript on a fully-rendered intranet page. Required for content that only appears after user interaction — opening a transcript pane, expanding an accordion, scrolling a virtualized list. The return value is serialized to JSON. Authenticated; uses the same Edge profile as the other tools.",
            """
            "url": { "type": "string", "description": "Intranet page URL to load before running the script" },
            "script": { "type": "string", "description": "JavaScript to execute on the loaded page. Body of an async function — use `return` to send a value back. May call async APIs and use `await`. Common pattern: click a UI element, wait for content to appear, then collect and return text." },
            "preWaitMs": { "type": "number", "default": 0, "description": "Extra wait (ms) between page load and script start. Default 0." },
            "timeoutMs": { "type": "number", "default": 60000, "description": "Hard timeout for the whole operation. Default 60000." },
            """,
            ["url", "script"], readOnly: false),
    ];

    public static ToolDefinition? Find(string name) => All.FirstOrDefault(t => t.Name == name);

    private static ToolDefinition Page(string name, string description, string ownProperties, string[] required, bool readOnly = true) =>
        Build(name, description, ownProperties + RenderProperties, required, readOnly, hasUrl: true);

    private static ToolDefinition Plain(string name, string description, string properties, string[] required, bool readOnly, bool hasUrl) =>
        Build(name, description, properties, required, readOnly, hasUrl);

    private static ToolDefinition Build(string name, string description, string properties, string[] required, bool readOnly, bool hasUrl)
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = JsonNode.Parse("{" + properties + "}"),
            ["required"] = new JsonArray([.. required.Select(r => (JsonNode)r)]),
        };
        return new ToolDefinition(name, description, JsonSerializer.SerializeToElement(schema), readOnly, hasUrl);
    }
}
