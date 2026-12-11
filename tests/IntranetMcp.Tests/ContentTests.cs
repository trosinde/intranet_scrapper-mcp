using IntranetMcp.Core;
using IntranetMcp.Core.Content;
using IntranetMcp.Fake;

namespace IntranetMcp.Tests;

/// <summary>Design D8: Markdown/text with absolute links, links of the main content, paging, document detection.</summary>
public class ContentTests
{
    private static readonly Uri Base = new("https://wiki.example.local/display/LAB/Home");

    private const string Html = """
        <h1>Release plan</h1>
        <p>See the <a href="../LAB/Plan">plan</a> and <a href="https://jira.example.local/browse/LAB-1#c">LAB-1</a>.</p>
        <script>alert(1)</script><style>p{}</style>
        <ul><li>One</li><li>Two <a href="javascript:alert(1)">x</a></li></ul>
        <img src="/img/logo.png" alt="Logo">
        <a href="#top">top</a><a href="mailto:max@example.local">mail</a>
        <a href="../LAB/Plan" title="again"></a><a href="/x" title="Title only"></a>
        <table><tr><th>A</th><th>B</th></tr><tr><td>1</td><td>2</td></tr></table>
        <pre>code
          kept</pre>
        """;

    [Fact]
    public void Markdown_has_absolute_links_and_no_scripts()
    {
        var md = HtmlContent.ToMarkdown(Html, Base);

        Assert.StartsWith("# Release plan", md, StringComparison.Ordinal);
        Assert.Contains("[plan](https://wiki.example.local/display/LAB/Plan)", md, StringComparison.Ordinal);
        Assert.Contains("https://jira.example.local/browse/LAB-1#c", md, StringComparison.Ordinal);
        Assert.Contains("https://wiki.example.local/img/logo.png", md, StringComparison.Ordinal);
        Assert.Contains("| A | B |", md, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", md, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript", md, StringComparison.Ordinal);
        Assert.DoesNotContain("\n\n\n", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_has_one_block_per_line()
    {
        var text = HtmlContent.ToText(Html, Base);

        Assert.StartsWith("Release plan\n\nSee the plan and LAB-1.", text, StringComparison.Ordinal);
        Assert.Contains("One\n\nTwo x", text, StringComparison.Ordinal);
        Assert.Contains("A\tB", text, StringComparison.Ordinal);
        Assert.Contains("code\nkept", text, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Links_are_unique_absolute_http_links_without_fragments()
    {
        var links = HtmlContent.Links(Html, Base);

        Assert.Equal(
            ["https://wiki.example.local/display/LAB/Plan", "https://jira.example.local/browse/LAB-1", "https://wiki.example.local/x"],
            links.Select(l => l.Url.AbsoluteUri));
        Assert.Equal(["plan", "LAB-1", "Title only"], links.Select(l => l.Text));
    }

    [Fact]
    public void Link_without_text_shows_its_url()
    {
        var link = Assert.Single(HtmlContent.Links("<a href='/doc.pdf'><img src='i.png'></a>", Base));

        Assert.Equal("https://wiki.example.local/doc.pdf", link.Text);
    }

    [Fact]
    public void Long_page_is_paged()
    {
        var text = new string('x', 45_000);

        var first = Paging.Slice(text, 0, Paging.DefaultMaxChars);
        var last = Paging.Slice(text, 40_000, Paging.DefaultMaxChars);
        var beyond = Paging.Slice(text, 50_000, 10);
        var capped = Paging.Slice(new string('y', 200_000), 0, 500_000);

        Assert.Equal(20_000, first.Content.Length);
        Assert.True(first.Truncated);
        Assert.Equal(20_000, first.NextOffset);
        Assert.Equal(45_000, first.TotalChars);
        Assert.Equal(5_000, last.Content.Length);
        Assert.False(last.Truncated);
        Assert.Null(last.NextOffset);
        Assert.Equal(string.Empty, beyond.Content);
        Assert.Equal(Paging.MaxChars, capped.Content.Length);
    }

    [Fact]
    public void Paging_does_not_split_surrogate_pairs()
    {
        var page = Paging.Slice("ab😀cd", 0, 3);

        Assert.Equal("ab", page.Content);
        Assert.Equal(2, page.NextOffset);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 0)]
    public void Paging_rejects_bad_arguments(int offset, int max) =>
        Assert.Equal(ErrorCodes.InvalidArgument, Assert.Throws<IntranetMcpException>(() => Paging.Slice("abc", offset, max)).Code);

    [Fact]
    public void Documents_are_recognized_by_their_bytes()
    {
        Assert.Equal(DocumentKind.Pdf, DocumentTypes.Detect(FakeDocuments.Pdf("x")));
        Assert.Equal(DocumentKind.Docx, DocumentTypes.Detect(FakeDocuments.Docx("x")));
        Assert.Equal(DocumentKind.Xlsx, DocumentTypes.Detect(FakeDocuments.Xlsx("x")));
        Assert.Equal(DocumentKind.Pptx, DocumentTypes.Detect(FakeDocuments.Pptx("x")));
        Assert.Null(DocumentTypes.Detect(FakeDocuments.Zip("readme.txt", "x")));
        Assert.Null(DocumentTypes.Detect("PK\u0003\u0004broken"u8));
        Assert.Null(DocumentTypes.Detect("<html>"u8));
        Assert.Equal("docx", DocumentTypes.Name(DocumentKind.Docx));
    }

    [Theory]
    [InlineData(404, null, "Not Found")]
    [InlineData(500, "", "Internal Server Error")]
    [InlineData(403, " Nope ", "Nope")]
    [InlineData(451, null, "UnavailableForLegalReasons")]
    [InlineData(599, null, "Error")]
    public void Status_text(int status, string? reported, string expected) =>
        Assert.Equal(expected, HttpStatusText.For(status, reported));

    [Fact]
    public void Exceptions_carry_codes()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, new IntranetMcpException().Code);
        Assert.Equal(ErrorCodes.InvalidArgument, new IntranetMcpException("m").Code);
        Assert.Equal("m", new IntranetMcpException("m", new InvalidOperationException()).Message);
        Assert.Equal(10, ErrorCodes.All.Count);
    }
}
