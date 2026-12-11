using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IntranetMcp.Core;
using IntranetMcp.Core.Content;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;
using A = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace IntranetMcp.Browser;

/// <summary>
/// Text of PDF (PdfPig), Word, Excel and PowerPoint (OpenXml) files, read from memory (intranet-tools spec: read a
/// document). Excel sheets and PowerPoint slides get a heading each; table cells are separated by " | ".
/// </summary>
public sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    /// <summary>A small file can unpack to a huge text; the rest is cut off with a note.</summary>
    public const int MaxChars = 5_000_000;

    public bool CanRead(DocumentKind kind) => Enum.IsDefined(kind);

    public string Extract(DocumentKind kind, ReadOnlyMemory<byte> content)
    {
        var text = new LimitedText(MaxChars);
        try
        {
            switch (kind)
            {
                case DocumentKind.Pdf:
                    Pdf(content, text);
                    break;
                case DocumentKind.Docx:
                    Docx(content, text);
                    break;
                case DocumentKind.Xlsx:
                    Xlsx(content, text);
                    break;
                case DocumentKind.Pptx:
                    Pptx(content, text);
                    break;
                default:
                    throw new IntranetMcpException(ErrorCodes.UnsupportedContent, $"Unsupported file type: {kind}");
            }
        }
        catch (LimitReachedException)
        {
            text.Note($"[Text cut at {MaxChars} characters.]");
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new IntranetMcpException(ErrorCodes.UnsupportedContent, "The PDF is password protected.");
        }
        catch (Exception e) when (e is DocumentFormat.OpenXml.Packaging.OpenXmlPackageException or InvalidDataException or FileFormatException or UglyToad.PdfPig.Core.PdfDocumentFormatException
            or InvalidOperationException or ArgumentException or IOException)
        {
            throw new IntranetMcpException(ErrorCodes.UnsupportedContent, $"The {DocumentTypes.Name(kind)} file is damaged or encrypted.");
        }

        return text.ToString().Trim();
    }

    private static void Pdf(ReadOnlyMemory<byte> content, LimitedText text)
    {
        using var document = PdfDocument.Open(content.ToArray());
        foreach (var page in document.GetPages())
        {
            text.Paragraph(ContentOrderTextExtractor.GetText(page));
        }
    }

    private static void Docx(ReadOnlyMemory<byte> content, LimitedText text)
    {
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        using var document = WordprocessingDocument.Open(stream, false);
        var body = document.MainDocumentPart?.Document?.Body ?? throw new InvalidDataException("No document body.");

        foreach (var element in body.ChildElements)
        {
            switch (element)
            {
                case W.Paragraph paragraph:
                    text.Line(paragraph.InnerText);
                    break;
                case W.Table table:
                    foreach (var row in table.Elements<W.TableRow>())
                    {
                        text.Line(string.Join(" | ", row.Elements<W.TableCell>().Select(c => string.Join(" ", c.Elements<W.Paragraph>().Select(p => p.InnerText)).Trim())));
                    }

                    text.Line(string.Empty);
                    break;
            }
        }
    }

    private static void Xlsx(ReadOnlyMemory<byte> content, LimitedText text)
    {
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        using var document = SpreadsheetDocument.Open(stream, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("No workbook.");
        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>().Select(s => s.InnerText).ToArray() ?? [];
        foreach (var sheet in workbook.Workbook?.Sheets?.Elements<Sheet>() ?? [])
        {
            if (sheet.Id?.Value is not { } id || workbook.GetPartById(id) is not WorksheetPart part)
            {
                continue;
            }

            text.Line($"## {sheet.Name?.Value}");
            foreach (var row in part.Worksheet?.Descendants<Row>() ?? [])
            {
                var cells = row.Elements<Cell>().Select(c => CellText(c, shared)).ToList();
                while (cells.Count > 0 && cells[^1].Length == 0)
                {
                    cells.RemoveAt(cells.Count - 1);
                }

                if (cells.Count > 0)
                {
                    text.Line(string.Join(" | ", cells));
                }
            }

            text.Line(string.Empty);
        }
    }

    private static string CellText(Cell cell, string[] shared)
    {
        var value = cell.CellValue?.Text ?? string.Empty;
        if (cell.DataType?.Value == CellValues.SharedString)
        {
            return int.TryParse(value, out var index) && index >= 0 && index < shared.Length ? shared[index] : string.Empty;
        }

        if (cell.DataType?.Value == CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? string.Empty;
        }

        if (cell.DataType?.Value == CellValues.Boolean)
        {
            return value == "1" ? "TRUE" : "FALSE";
        }

        return value;
    }

    private static void Pptx(ReadOnlyMemory<byte> content, LimitedText text)
    {
        using var stream = new MemoryStream(content.ToArray(), writable: false);
        using var document = PresentationDocument.Open(stream, false);
        var presentation = document.PresentationPart ?? throw new InvalidDataException("No presentation.");
        var number = 0;
        foreach (var slideId in presentation.Presentation?.SlideIdList?.Elements<DocumentFormat.OpenXml.Presentation.SlideId>() ?? [])
        {
            if (slideId.RelationshipId?.Value is not { } id || presentation.GetPartById(id) is not SlidePart slide)
            {
                continue;
            }

            text.Line($"## Slide {++number}");
            foreach (var paragraph in slide.Slide?.Descendants<A.Paragraph>() ?? [])
            {
                var line = string.Concat(paragraph.Descendants<A.Text>().Select(t => t.Text));
                if (line.Length > 0)
                {
                    text.Line(line);
                }
            }

            text.Line(string.Empty);
        }
    }

    private sealed class LimitReachedException : Exception
    {
    }

    /// <summary>StringBuilder that stops at a limit.</summary>
    private sealed class LimitedText(int max)
    {
        private readonly StringBuilder _text = new();

        public void Line(string line)
        {
            if (_text.Length + line.Length + 1 > max)
            {
                _text.Append(line.AsSpan(0, Math.Max(0, max - _text.Length)));
                throw new LimitReachedException();
            }

            _text.Append(line).Append('\n');
        }

        public void Paragraph(string text)
        {
            Line(text.Trim());
            Line(string.Empty);
        }

        public void Note(string note) => _text.Append("\n\n").Append(note);

        public override string ToString() => _text.ToString();
    }
}
