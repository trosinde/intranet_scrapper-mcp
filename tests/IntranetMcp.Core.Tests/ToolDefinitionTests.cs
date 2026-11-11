using System.Text.Json;
using IntranetMcp.Core.Mcp;
using IntranetMcp.Core.Tools;
using ModelContextProtocol.Protocol;

namespace IntranetMcp.Core.Tests;

public class ToolDefinitionTests
{
    private static readonly string[] RenderOptions = ["waitStrategy", "settleMs", "autoScroll", "includeFrames", "readabilityMode"];

    private static Dictionary<string, Tool> Tools() =>
        ToolCatalog.All.Select(IntranetMcpServer.ToProtocolTool).ToDictionary(t => t.Name);

    private static JsonElement Props(Tool tool) => tool.InputSchema.GetProperty("properties");

    private static string[] Required(Tool tool) => [.. tool.InputSchema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!)];

    [Fact]
    public void All_seven_v1_tool_names_are_defined()
    {
        Assert.Equal(7, ToolCatalog.All.Count);
        Assert.Equal(ToolNames.All.Order(), Tools().Keys.Order());
        Assert.All(Tools().Values, t => Assert.Equal("object", t.InputSchema.GetProperty("type").GetString()));
    }

    [Theory]
    [InlineData(ToolNames.FetchPage, new[] { "url" }, new[] { "waitForSelector", "timeout" })]
    [InlineData(ToolNames.ExtractText, new[] { "url" }, new[] { "selector", "format" })]
    [InlineData(ToolNames.ExtractImages, new[] { "url" }, new[] { "selector", "downloadImages" })]
    [InlineData(ToolNames.Screenshot, new[] { "url" }, new[] { "fullPage", "format" })]
    [InlineData(ToolNames.ExecuteJs, new[] { "url", "script" }, new[] { "preWaitMs", "timeoutMs" })]
    public void Page_tools_have_v1_parameters_and_render_options(string name, string[] required, string[] optional)
    {
        Tool tool = Tools()[name];
        Assert.Equal(required.Order(), Required(tool).Order());
        Assert.Equal(required.Concat(optional).Concat(RenderOptions).Order(), Props(tool).EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public void Pdf_tools_use_fileName_instead_of_v1_paths()
    {
        Tool download = Tools()[ToolNames.DownloadPdf];
        Assert.Equal(["url"], Required(download));
        Assert.Equal(["fileName", "returnBase64", "url"], Props(download).EnumerateObject().Select(p => p.Name).Order());

        Tool extract = Tools()[ToolNames.ExtractPdfText];
        Assert.Equal(["fileName"], Required(extract));
        Assert.Equal(["fileName"], Props(extract).EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public void Enums_and_defaults_match_v1()
    {
        Dictionary<string, Tool> tools = Tools();
        JsonElement fetch = Props(tools[ToolNames.FetchPage]);
        Assert.Equal(["dom-stable", "networkidle", "load", "domcontentloaded"], Enum(fetch.GetProperty("waitStrategy")));
        Assert.Equal(["plain", "markdown", "html"], Enum(Props(tools[ToolNames.ExtractText]).GetProperty("format")));
        Assert.Equal(["png", "jpeg"], Enum(Props(tools[ToolNames.Screenshot]).GetProperty("format")));

        Assert.Equal(30000, fetch.GetProperty("timeout").GetProperty("default").GetInt32());
        Assert.Equal(1500, fetch.GetProperty("settleMs").GetProperty("default").GetInt32());
        Assert.Equal("number", fetch.GetProperty("settleMs").GetProperty("type").GetString());
        Assert.True(fetch.GetProperty("autoScroll").GetProperty("default").GetBoolean());
        Assert.True(fetch.GetProperty("includeFrames").GetProperty("default").GetBoolean());
        Assert.False(fetch.GetProperty("readabilityMode").GetProperty("default").GetBoolean());
        Assert.Equal("dom-stable", fetch.GetProperty("waitStrategy").GetProperty("default").GetString());

        JsonElement js = Props(tools[ToolNames.ExecuteJs]);
        Assert.Equal(60000, js.GetProperty("timeoutMs").GetProperty("default").GetInt32());
        Assert.Equal(0, js.GetProperty("preWaitMs").GetProperty("default").GetInt32());
    }

    [Fact]
    public void Every_tool_and_parameter_has_a_description()
    {
        foreach (Tool tool in Tools().Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Description), tool.Name);
            foreach (JsonProperty p in Props(tool).EnumerateObject())
            {
                Assert.False(string.IsNullOrWhiteSpace(p.Value.GetProperty("description").GetString()), $"{tool.Name}.{p.Name}");
            }
        }
    }

    [Fact]
    public void Url_flag_and_annotations()
    {
        Assert.Equal([ToolNames.ExtractPdfText], ToolCatalog.All.Where(t => !t.HasUrl).Select(t => t.Name));
        Assert.False(Tools()[ToolNames.ExecuteJs].Annotations!.ReadOnlyHint);
        Assert.True(Tools()[ToolNames.ExecuteJs].Annotations!.DestructiveHint);
        Assert.False(Tools()[ToolNames.DownloadPdf].Annotations!.ReadOnlyHint);
        Assert.True(Tools()[ToolNames.ExtractText].Annotations!.ReadOnlyHint);
    }

    private static string[] Enum(JsonElement schema) => [.. schema.GetProperty("enum").EnumerateArray().Select(e => e.GetString()!)];
}
