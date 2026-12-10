using System.IO.Compression;

namespace IntranetMcp.Core.Content;

/// <summary>Document types <c>intranet_read_document</c> reads (intranet-tools spec).</summary>
public enum DocumentKind
{
    Pdf,
    Docx,
    Xlsx,
    Pptx,
}

/// <summary>Extracts the text of one document kind; implemented with PdfPig and OpenXml in IntranetMcp.Browser.</summary>
public interface IDocumentTextExtractor
{
    bool CanRead(DocumentKind kind);

    /// <exception cref="IntranetMcpException">UNSUPPORTED_CONTENT if the file is damaged or encrypted.</exception>
    string Extract(DocumentKind kind, ReadOnlyMemory<byte> content);
}

/// <summary>Recognizes a document by its bytes; servers often send application/octet-stream as media type.</summary>
public static class DocumentTypes
{
    /// <summary>The kind, or null if the bytes are none of the supported formats.</summary>
    public static DocumentKind? Detect(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith("%PDF-"u8))
        {
            return DocumentKind.Pdf;
        }

        if (content.StartsWith("PK\u0003\u0004"u8))
        {
            return DetectOpenXml(content.ToArray());
        }

        return null;
    }

    public static string Name(DocumentKind kind) => kind.ToString().ToLowerInvariant();

    private static DocumentKind? DetectOpenXml(byte[] content)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            bool Has(string name) => zip.Entries.Any(e => string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase));
            if (Has("word/document.xml"))
            {
                return DocumentKind.Docx;
            }

            if (Has("xl/workbook.xml"))
            {
                return DocumentKind.Xlsx;
            }

            return Has("ppt/presentation.xml") ? DocumentKind.Pptx : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
