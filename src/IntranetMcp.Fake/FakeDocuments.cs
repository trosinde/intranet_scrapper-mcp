using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using IntranetMcp.Core.Content;

namespace IntranetMcp.Fake;

/// <summary>
/// Builds tiny documents for tests and reads them back: a "PDF" is the header plus UTF-8 text, Office files are
/// ZIPs with one XML part. Real extraction (PdfPig, OpenXml) lives in IntranetMcp.Browser.
/// </summary>
public sealed partial class FakeDocuments : IDocumentTextExtractor
{
    public static byte[] Pdf(string text) => Encoding.UTF8.GetBytes("%PDF-1.7\n" + text);

    public static byte[] Docx(string text) => Zip("word/document.xml", $"<w:document><w:body><w:p><w:t>{text}</w:t></w:p></w:body></w:document>");

    public static byte[] Xlsx(string text) => Zip("xl/workbook.xml", $"<workbook><t>{text}</t></workbook>");

    public static byte[] Pptx(string text) => Zip("ppt/presentation.xml", $"<p:presentation><a:t>{text}</a:t></p:presentation>");

    public static byte[] Zip(string entry, string content)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry).Open(), Encoding.UTF8);
            writer.Write(content);
        }

        return stream.ToArray();
    }

    public bool CanRead(DocumentKind kind) => true;

    public string Extract(DocumentKind kind, ReadOnlyMemory<byte> content)
    {
        if (kind == DocumentKind.Pdf)
        {
            var text = Encoding.UTF8.GetString(content.Span);
            return text[(text.IndexOf('\n', StringComparison.Ordinal) + 1)..];
        }

        using var zip = new ZipArchive(new MemoryStream(content.ToArray()), ZipArchiveMode.Read);
        var entry = zip.Entries.First(e => e.FullName.EndsWith(".xml", StringComparison.Ordinal));
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return Tags().Replace(reader.ReadToEnd(), string.Empty);
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();
}
