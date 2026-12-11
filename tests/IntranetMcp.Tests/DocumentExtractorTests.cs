using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using IntranetMcp.Core.Content;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace IntranetMcp.Tests;

/// <summary>Real PDF and Office files, built in memory, read back by <see cref="DocumentTextExtractor"/>.</summary>
public sealed class DocumentExtractorTests
{
    private readonly DocumentTextExtractor _extractor = new();

    [Fact]
    public void Pdf_text_of_every_page()
    {
        var pdf = RealDocuments.Pdf("Quarterly report", "Second page");

        Assert.Equal(DocumentKind.Pdf, DocumentTypes.Detect(pdf));
        var text = _extractor.Extract(DocumentKind.Pdf, pdf);

        Assert.Contains("Quarterly report", text, StringComparison.Ordinal);
        Assert.Contains("Second page", text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("Quarterly", StringComparison.Ordinal) < text.IndexOf("Second", StringComparison.Ordinal));
    }

    [Fact]
    public void Docx_paragraphs_and_tables()
    {
        var docx = RealDocuments.Docx(["Lab handbook", "Ask Max Muster."], [["Room", "Phone"], ["A1", "123"]]);

        Assert.Equal(DocumentKind.Docx, DocumentTypes.Detect(docx));
        var text = _extractor.Extract(DocumentKind.Docx, docx);

        Assert.Contains("Lab handbook\nAsk Max Muster.", text, StringComparison.Ordinal);
        Assert.Contains("Room | Phone\nA1 | 123", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Xlsx_sheets_with_shared_inline_and_number_cells()
    {
        var xlsx = RealDocuments.Xlsx("Budget", [["Item", "Cost"], ["Laptop", "1200"]]);

        Assert.Equal(DocumentKind.Xlsx, DocumentTypes.Detect(xlsx));
        var text = _extractor.Extract(DocumentKind.Xlsx, xlsx);

        Assert.Equal("## Budget\nItem | Cost\nLaptop | 1200", text);
    }

    [Fact]
    public void Pptx_slides_in_order()
    {
        var pptx = RealDocuments.Pptx(["Kick-off", "Next steps"]);

        Assert.Equal(DocumentKind.Pptx, DocumentTypes.Detect(pptx));
        var text = _extractor.Extract(DocumentKind.Pptx, pptx);

        Assert.Equal("## Slide 1\nKick-off\n\n## Slide 2\nNext steps", text);
    }

    [Theory]
    [InlineData(DocumentKind.Pdf)]
    [InlineData(DocumentKind.Docx)]
    [InlineData(DocumentKind.Xlsx)]
    [InlineData(DocumentKind.Pptx)]
    public void Damaged_files_are_unsupported_content(DocumentKind kind)
    {
        var bytes = kind == DocumentKind.Pdf ? "%PDF-1.7\nnot really"u8.ToArray() : Fake.FakeDocuments.Zip("other.xml", "<x/>");

        var error = Assert.Throws<IntranetMcpException>(() => _extractor.Extract(kind, bytes));

        Assert.Equal(ErrorCodes.UnsupportedContent, error.Code);
    }

    [Fact]
    public void Very_long_text_is_cut_with_a_note()
    {
        var line = new string('x', 1000);
        var docx = RealDocuments.Docx([.. Enumerable.Repeat(line, (DocumentTextExtractor.MaxChars / 1000) + 10)], []);

        var text = _extractor.Extract(DocumentKind.Docx, docx);

        Assert.EndsWith($"[Text cut at {DocumentTextExtractor.MaxChars} characters.]", text, StringComparison.Ordinal);
        Assert.InRange(text.Length, DocumentTextExtractor.MaxChars, DocumentTextExtractor.MaxChars + 100);
    }

    [Fact]
    public void Reads_every_kind() =>
        Assert.All(Enum.GetValues<DocumentKind>(), k => Assert.True(_extractor.CanRead(k)));
}

/// <summary>Builds small but real documents for the extractor and the browser tests.</summary>
public static class RealDocuments
{
    public static byte[] Pdf(params string[] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var text in pages)
        {
            var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
            page.AddText(text, 12, new UglyToad.PdfPig.Core.PdfPoint(50, 700), font);
        }

        return builder.Build();
    }

    public static byte[] Docx(string[] paragraphs, string[][] table)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var body = new W.Body();
            foreach (var p in paragraphs)
            {
                body.Append(new W.Paragraph(new W.Run(new W.Text(p))));
            }

            if (table.Length > 0)
            {
                body.Append(new W.Table(table.Select(r => new W.TableRow(r.Select(c => new W.TableCell(new W.Paragraph(new W.Run(new W.Text(c)))))))));
            }

            document.AddMainDocumentPart().Document = new W.Document(body);
        }

        return stream.ToArray();
    }

    /// <summary>First column as shared strings, others as numbers when numeric, else inline strings.</summary>
    public static byte[] Xlsx(string sheetName, string[][] rows)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new S.Workbook();
            var strings = workbook.AddNewPart<SharedStringTablePart>();
            strings.SharedStringTable = new S.SharedStringTable();
            var sheet = workbook.AddNewPart<WorksheetPart>();
            var data = new S.SheetData();
            foreach (var row in rows)
            {
                var r = new S.Row();
                for (var i = 0; i < row.Length; i++)
                {
                    if (i == 0)
                    {
                        strings.SharedStringTable.Append(new S.SharedStringItem(new S.Text(row[i])));
                        r.Append(new S.Cell { DataType = S.CellValues.SharedString, CellValue = new S.CellValue((strings.SharedStringTable.Count() - 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) });
                    }
                    else if (double.TryParse(row[i], System.Globalization.CultureInfo.InvariantCulture, out _))
                    {
                        r.Append(new S.Cell { CellValue = new S.CellValue(row[i]) });
                    }
                    else
                    {
                        r.Append(new S.Cell { DataType = S.CellValues.InlineString, InlineString = new S.InlineString(new S.Text(row[i])) });
                    }
                }

                data.Append(r);
            }

            sheet.Worksheet = new S.Worksheet(data);
            workbook.Workbook.Append(new S.Sheets(new S.Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = sheetName }));
        }

        return stream.ToArray();
    }

    public static byte[] Pptx(string[] slides)
    {
        using var stream = new MemoryStream();
        using (var document = PresentationDocument.Create(stream, PresentationDocumentType.Presentation))
        {
            var presentation = document.AddPresentationPart();
            presentation.Presentation = new P.Presentation();
            var ids = new P.SlideIdList();
            uint id = 256;
            foreach (var text in slides)
            {
                var slide = presentation.AddNewPart<SlidePart>();
                slide.Slide = new P.Slide(new P.CommonSlideData(new P.ShapeTree(
                    new P.Shape(new P.TextBody(new A.BodyProperties(), new A.Paragraph(new A.Run(new A.Text(text))))))));
                ids.Append(new P.SlideId { Id = id++, RelationshipId = presentation.GetIdOfPart(slide) });
            }

            presentation.Presentation.Append(ids);
        }

        return stream.ToArray();
    }
}
