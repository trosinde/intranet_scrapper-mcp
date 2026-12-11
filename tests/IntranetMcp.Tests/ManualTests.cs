using System.Text.RegularExpressions;
using IntranetMcp.Core;
using IntranetMcp.Core.Permissions;

namespace IntranetMcp.Tests;

/// <summary>
/// Manual completeness (packaging spec, requirement Manual): every tool, every error code and every screenshot of the
/// Manager has its place in docs/manual, and every link and image of the manual exists.
/// </summary>
public sealed partial class ManualTests
{
    private static readonly string ManualDirectory = Path.Combine(FindRepositoryRoot(), "docs", "manual");

    /// <summary>The files tools/Screenshots renders; each one belongs in the manual.</summary>
    private static readonly string[] Screenshots =
    [
        "page-overview.png", "page-sites.png", "page-log.png", "page-browser.png", "page-tools.png",
        "page-clients.png", "page-settings.png", "approval.png", "tray.png",
    ];

    public static TheoryData<string> Tools => [.. ToolInfos.All.Select(t => t.Name)];

    public static TheoryData<string> Codes => [.. ErrorCodes.All];

    public static TheoryData<string> Images => [.. Screenshots];

    [Theory]
    [MemberData(nameof(Tools))]
    public void Every_tool_has_a_section(string tool) =>
        Assert.Contains($"\n## {tool}\n", Read("tools.md").ReplaceLineEndings("\n"));

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_error_code_has_a_section(string code) =>
        Assert.Contains($"\n### {code}\n", Read("troubleshooting.md").ReplaceLineEndings("\n"));

    [Theory]
    [MemberData(nameof(Images))]
    public void Every_screenshot_is_committed_and_shown(string image)
    {
        Assert.True(File.Exists(Path.Combine(ManualDirectory, "images", image)), $"docs/manual/images/{image} is missing");
        Assert.Contains(Chapters(), c => Read(c).Contains($"](images/{image})", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_link_and_image_points_to_an_existing_file()
    {
        var missing = Chapters()
            .SelectMany(c => LocalTarget().Matches(Read(c)).Select(m => (Chapter: c, Target: m.Groups["target"].Value)))
            .Where(x => !File.Exists(Path.Combine(ManualDirectory, x.Target)))
            .Select(x => $"{x.Chapter}: {x.Target}")
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_chapter_is_linked_from_the_readme()
    {
        var readme = Read("README.md");
        var unlinked = Directory.EnumerateFiles(ManualDirectory, "*.md")
            .Select(Path.GetFileName)
            .Where(f => f != "README.md" && !readme.Contains($"]({f})", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(unlinked);
    }

    private static IEnumerable<string> Chapters() =>
        Directory.EnumerateFiles(ManualDirectory, "*.md").Select(f => Path.GetFileName(f)!);

    private static string Read(string chapter) => File.ReadAllText(Path.Combine(ManualDirectory, chapter));

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "IntranetMcp.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("IntranetMcp.slnx not found above the test folder.");
    }

    /// <summary>Relative links and images: ](file.md), ](file.md#anchor), ](images/x.png); not http or anchors only.</summary>
    [GeneratedRegex(@"\]\((?!https?:|#)(?<target>[^)#\s]+)(#[^)]*)?\)")]
    private static partial Regex LocalTarget();
}
