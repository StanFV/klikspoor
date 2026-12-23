using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Klikspoor.Core.Storage;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace Klikspoor.Export;

/// <summary>
/// A normal Word document with real styles, editable text and step numbers that adjust themselves.
/// All steps are in one table: the border between the two narrow columns is the line.
/// </summary>
public static class WordExporter
{
    private const int Twip = 15; // One pixel of the style guide.
    private const long Emu = 9525;
    private const int Side = 60 * Twip;
    private const int HalfStop = 17 * Twip;
    private const int StopHeight = 34 * Twip;
    private const int Gap = 24 * Twip;
    private const int TextWidth = 616 * Twip;
    private const double ImageWidth = 616;
    private const double StopPixels = 34;
    private const double LinePixels = 6;
    private const double TitlePixels = 16 * 96 / 72.0;
    private const double TitleLinePixels = 26;
    private const double MaximumImageHeight = 760;
    private const double MaximumEnlargement = 1.5;

    public static void Save(ExportDocument document, string path) => SafeFile.Write(path, stream =>
    {
        using var memory = new MemoryStream();
        Write(document, memory);
        memory.Position = 0;
        memory.CopyTo(stream);
    });

    private static void Write(ExportDocument source, Stream stream)
    {
        using var word = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document);
        word.PackageProperties.Title = source.Title;
        word.PackageProperties.Language = "nl-NL";
        var main = word.AddMainDocumentPart();
        main.AddNewPart<StyleDefinitionsPart>().Styles = CreateStyles(source.Style);
        main.AddNewPart<NumberingDefinitionsPart>().Numbering = CreateNumbering();
        main.AddNewPart<FontTablePart>().Fonts = new Fonts(new Font(
            new AltName { Val = "Segoe UI" }, new FontFamily { Val = FontFamilyValues.Swiss }, new Pitch { Val = FontPitchValues.Variable }) { Name = source.Style.Font.Name });

        var body = new Body();
        var cover = source.Style.ShowsCover ? new Cover(source) : null;
        if (cover is not null)
        {
            AddCover(body, main, source, cover);
        }
        else
        {
            if (source.Style.Logo is { } logo)
            {
                body.Append(CreateLogo(logo, AddImage(main, logo.Png, main.GetIdOfPart), 240, 48, JustificationValues.Left, after: 24));
            }

            body.Append(CreateParagraph("Title", source.Title));
        }

        if (cover is not { HoldsIntroduction: true })
        {
            AddIntroduction(body, source, "Normal");
            body.Append(CreateSpace(300));
        }

        var stopImage = AddImage(main, Mark.CreateStop(source.Style), main.GetIdOfPart);
        body.Append(CreateSteps(source, main, stopImage, AddImage(main, Mark.CreateLine(source.Style), main.GetIdOfPart)));

        var header = main.AddNewPart<HeaderPart>();
        header.Header = new Header(CreateHeader(header, source));
        body.Append(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0", Line = "20", LineRule = LineSpacingRuleValues.Exact })));
        var section = new SectionProperties(
            new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(header) },
            new FooterReference { Type = HeaderFooterValues.Default, Id = AddFooter(main, source.Style) },
            new FooterReference { Type = HeaderFooterValues.First, Id = AddFooter(main, source.Style) },
            CreatePageSize(),
            CreatePageMargin());
        if (cover is null)
        {
            // The first page has the large title instead of the header.
            section.Append(new TitlePage());
        }

        body.Append(section);
        main.Document = new Document(body);
    }

    private static PageSize CreatePageSize() => new() { Width = 11906, Height = 16838 };

    private static PageMargin CreatePageMargin() =>
        new() { Top = 100 * Twip, Bottom = 82 * Twip, Left = Side, Right = Side, Header = 50 * Twip, Footer = 40 * Twip, Gutter = 0 };

    private static Paragraph CreateSpace(int height) =>
        new(new ParagraphProperties(new SpacingBetweenLines { After = "0", Line = height.ToString(), LineRule = LineSpacingRuleValues.Exact }));

    private static void AddIntroduction(Body body, ExportDocument source, string style)
    {
        foreach (var line in ExportDocument.SplitLines(source.Introduction))
        {
            body.Append(CreateParagraph(style, line));
        }
    }

    /// <summary>
    /// A section of its own, so the cover has no header and footer. The dark area is a picture behind the text
    /// that reaches the edges of the page. A cell of a fixed height puts the title at the bottom of it.
    /// </summary>
    private static void AddCover(Body body, MainDocumentPart main, ExportDocument source, Cover cover)
    {
        const double pageWidth = 794;
        const double firstLine = 2;
        var area = CreateBehindText(AddImage(main, Mark.CreateLine(source.Style), main.GetIdOfPart), 8000, 0, cover.Top, pageWidth, Cover.Bottom - cover.Top, isOnPage: true);
        var anchor = CreateSpace((int)(firstLine * Twip));
        anchor.Append(new Run(area));
        body.Append(anchor);

        var height = Cover.Bottom - Cover.Padding - Cover.LogoTop - firstLine;
        if (source.Style.Logo is { } logo)
        {
            var paragraph = CreateLogo(logo, AddImage(main, logo.Png, main.GetIdOfPart), Cover.LogoWidth, Cover.LogoHeight, JustificationValues.Left, after: 0);
            paragraph.ParagraphProperties!.SpacingBetweenLines = new SpacingBetweenLines
            {
                After = "0", Line = ((int)(Cover.LogoHeight * Twip)).ToString(), LineRule = LineSpacingRuleValues.AtLeast,
            };
            body.Append(paragraph);
            height -= Cover.LogoHeight;
        }

        var title = CreateParagraph("Title", source.Title);
        title.ParagraphProperties!.SpacingBetweenLines = new SpacingBetweenLines { After = "0" };
        title.GetFirstChild<Run>()!.RunProperties = new RunProperties(
            new Color { Val = Hex(source.Style.Palette.White) }, new FontSize { Val = ((int)Math.Round(cover.TitleSize * 1.5)).ToString() });
        var cell = CreateCell((int)Cover.TextWidth * Twip, null, title);
        cell.TableCellProperties!.Append(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Bottom });
        body.Append(new Table(
            new TableProperties(
                new TableWidth { Width = ((int)Cover.TextWidth * Twip).ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                new TableCellMarginDefault(
                    new TableCellLeftMargin { Width = 0, Type = TableWidthValues.Dxa }, new TableCellRightMargin { Width = 0, Type = TableWidthValues.Dxa })),
            new TableGrid(new GridColumn { Width = ((int)Cover.TextWidth * Twip).ToString() }),
            new TableRow(new TableRowProperties(new TableRowHeight { Val = (uint)(height * Twip), HeightType = HeightRuleValues.AtLeast }), cell)));
        body.Append(CreateSpace((int)(2 * Cover.Padding * Twip)));
        if (cover.HoldsIntroduction)
        {
            AddIntroduction(body, source, "Inleiding");
        }

        var steps = CreateParagraph("Normal", cover.StepsText);
        steps.ParagraphProperties!.SpacingBetweenLines = new SpacingBetweenLines { Before = "240", After = "0" };
        steps.GetFirstChild<Run>()!.RunProperties = new RunProperties(new Bold());
        body.Append(steps, CreateParagraph("Footer", cover.DateText));
        body.Append(new Paragraph(new ParagraphProperties(
            new SpacingBetweenLines { After = "0", Line = "20", LineRule = LineSpacingRuleValues.Exact },
            new SectionProperties(
                new SectionType { Val = SectionMarkValues.NextPage },
                CreatePageSize(),
                new PageMargin { Top = (int)(Cover.LogoTop * Twip), Bottom = 48 * Twip, Left = Side, Right = Side, Header = 40 * Twip, Footer = 40 * Twip, Gutter = 0 }))));
    }

    private static Paragraph CreateHeader(HeaderPart part, ExportDocument source)
    {
        if (source.Style.Logo is not { } logo)
        {
            return CreateParagraph("Header", source.Title);
        }

        // The title stays on one line, so it never runs into the logo.
        var room = 674 - logo.Fit(160, 32).Width - 24;
        var title = source.Title;
        while (title.Length > 1 && Mark.CountLines(title, source.Style.Palette.Font, 18, room, isBold: true) > 1)
        {
            title = title.TrimEnd('.')[..^1].TrimEnd() + "...";
            if (title.Length <= 4)
            {
                break;
            }
        }

        var paragraph = CreateParagraph("Header", title);
        paragraph.ParagraphProperties!.Tabs = new Tabs(new TabStop { Val = TabStopValues.Right, Position = 674 * Twip });
        paragraph.ParagraphProperties.TextAlignment = new TextAlignment { Val = VerticalTextAlignmentValues.Center };
        var (width, height) = logo.Fit(160, 32);
        paragraph.Append(new Run(new TabChar()), new Run(CreateInline(AddImage(part, logo.Png, part.GetIdOfPart), 9100, "Logo", "Logo", width, height, null)));
        return paragraph;
    }

    private static Paragraph CreateLogo(ExportLogo logo, string relationId, double maximumWidth, double maximumHeight, JustificationValues side, int after)
    {
        var (width, height) = logo.Fit(maximumWidth, maximumHeight);
        return new Paragraph(
            new ParagraphProperties(
                new SpacingBetweenLines { After = (after * Twip).ToString(), Line = "240", LineRule = LineSpacingRuleValues.Auto }, new Justification { Val = side }),
            new Run(CreateInline(relationId, 9200, "Logo", "Logo", width, height, null)));
    }

    private static Table CreateSteps(ExportDocument source, MainDocumentPart main, string stopImage, string lineImage)
    {
        var night = Hex(source.Style.Palette.Night);
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = (2 * HalfStop + Gap + TextWidth).ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                new TableCellMarginDefault(
                    new TableCellLeftMargin { Width = 0, Type = TableWidthValues.Dxa }, new TableCellRightMargin { Width = 0, Type = TableWidthValues.Dxa })),
            new TableGrid(
                new GridColumn { Width = HalfStop.ToString() }, new GridColumn { Width = (HalfStop + Gap).ToString() }, new GridColumn { Width = TextWidth.ToString() }));
        foreach (var step in source.Steps)
        {
            var isLast = step == source.Steps[^1];
            var number = new Paragraph(
                new ParagraphProperties(
                    new ParagraphStyleId { Val = "Stap" }, new KeepNext(),
                    new NumberingProperties(new NumberingLevelReference { Val = 0 }, new NumberingId { Val = 1 })),
                new Run(CreateBehindText(stopImage, (uint)(1000 + step.Number), 0, 0, StopPixels, StopPixels)));
            var extraLines = isLast ? 0 : Mark.CountLines(step.Title, source.Style.Palette.Font, TitlePixels, ImageWidth, isBold: true) - 1;
            if (extraLines > 0)
            {
                // A title of more lines makes the row higher than the stop. This piece closes the line below it.
                number.Append(new Run(CreateBehindText(
                    lineImage, (uint)(5000 + step.Number), (StopPixels - LinePixels) / 2, StopPixels - 1, LinePixels, extraLines * TitleLinePixels + 1)));
            }

            var title = CreateParagraph("Heading1", step.Title);
            table.Append(new TableRow(
                new TableRowProperties(new CantSplit(), new TableRowHeight { Val = StopHeight, HeightType = HeightRuleValues.AtLeast }),
                CreateCell(2 * HalfStop + Gap, null, number, span: 2),
                CreateCell(TextWidth, null, title, isCentred: true)));

            var picture = AddImage(main, step.Png, main.GetIdOfPart);
            var content = ExportDocument.SplitLines(step.Description).Select(l =>
            {
                var paragraph = CreateParagraph("Normal", l);
                paragraph.ParagraphProperties!.KeepNext = new KeepNext();
                return (OpenXmlElement)paragraph;
            }).Append(CreateImage(step, picture, source.Style)).ToArray();
            var line = isLast ? null : night;
            table.Append(new TableRow(
                new TableRowProperties(new CantSplit()),
                CreateCell(HalfStop, line, new Paragraph()),
                CreateCell(HalfStop + Gap, null, new Paragraph()),
                CreateCell(TextWidth, null, content)));
        }

        return table;
    }

    private static TableCell CreateCell(int width, string? line, OpenXmlElement content, int span = 1, bool isCentred = false) =>
        CreateCell(width, line, [content], span, isCentred);

    private static TableCell CreateCell(int width, string? line, OpenXmlElement[] content, int span = 1, bool isCentred = false)
    {
        var properties = new TableCellProperties(new TableCellWidth { Width = width.ToString(), Type = TableWidthUnitValues.Dxa });
        if (span > 1)
        {
            properties.Append(new GridSpan { Val = span });
        }

        if (line is not null)
        {
            // 6 pixels, in eighths of a point.
            properties.Append(new TableCellBorders(new RightBorder { Val = BorderValues.Single, Color = line, Size = 36, Space = 0 }));
        }

        if (isCentred)
        {
            properties.Append(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
        }

        var cell = new TableCell(properties);
        cell.Append(content);
        return cell;
    }

    private static Paragraph CreateParagraph(string style, string text) => new(
        new ParagraphProperties(new ParagraphStyleId { Val = style }),
        new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve }));

    private static string AddFooter(MainDocumentPart main, ExportStyle style)
    {
        var part = main.AddNewPart<FooterPart>();
        var paragraph = new Paragraph(new ParagraphProperties(
            new ParagraphStyleId { Val = "Footer" }, new Tabs(new TabStop { Val = TabStopValues.Right, Position = 674 * Twip })));
        if (style.ShowsCredit)
        {
            var mark = AddImage(part, Mark.CreatePng(style, 160), part.GetIdOfPart);
            paragraph.Append(
                new Run(CreateInline(mark, 9000, "Beeldmerk", "Beeldmerk van Klikspoor", 20, 20, null)),
                CreateTextRun("  " + ExportStyle.Credit));
        }

        paragraph.Append(
            new Run(new TabChar()), CreateTextRun("Pagina "), new SimpleField(new Run(new Text("1"))) { Instruction = " PAGE " },
            CreateTextRun(" van "), new SimpleField(new Run(new Text("1"))) { Instruction = " NUMPAGES " });
        part.Footer = new Footer(paragraph);
        return main.GetIdOfPart(part);
    }

    private static Run CreateTextRun(string text) => new(new Text(text) { Space = SpaceProcessingModeValues.Preserve });

    private static string AddImage(OpenXmlPart owner, byte[] png, Func<OpenXmlPart, string> getId)
    {
        var part = owner switch
        {
            MainDocumentPart main => main.AddImagePart(ImagePartType.Png),
            HeaderPart header => header.AddImagePart(ImagePartType.Png),
            _ => ((FooterPart)owner).AddImagePart(ImagePartType.Png),
        };
        using var image = new MemoryStream(png);
        part.FeedData(image);
        return getId(part);
    }

    private static Paragraph CreateImage(ExportStep step, string relationId, ExportStyle style)
    {
        var width = Math.Min(ImageWidth, step.Width * MaximumEnlargement);
        var height = width * step.Height / step.Width;
        if (height > MaximumImageHeight)
        {
            (width, height) = (width * MaximumImageHeight / height, MaximumImageHeight);
        }

        var outline = new A.Outline(new A.SolidFill(new A.RgbColorModelHex { Val = Hex(style.ImageBorder) })) { Width = (int)Emu };
        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { Before = "90", After = (28 * Twip).ToString(), Line = "240", LineRule = LineSpacingRuleValues.Auto }),
            new Run(CreateInline(relationId, (uint)step.Number, $"Stap {step.Number}", step.ImageText, width, height, outline)));
    }

    private static Drawing CreateInline(string relationId, uint id, string name, string description, double width, double height, A.Outline? outline)
    {
        long cx = (long)(width * Emu), cy = (long)(height * Emu);
        return new Drawing(new DW.Inline(
            new DW.Extent { Cx = cx, Cy = cy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = id, Name = name, Description = description },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            CreateGraphic(relationId, id, name, cx, cy, outline))
        { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 });
    }

    /// <summary>The stop lies behind its number, so the number itself stays ordinary text.</summary>
    private static Drawing CreateBehindText(string relationId, uint id, double left, double top, double width, double height, bool isOnPage = false)
    {
        long cx = (long)(width * Emu), cy = (long)(height * Emu);
        return new Drawing(new DW.Anchor(
            new DW.SimplePosition { X = 0, Y = 0 },
            new DW.HorizontalPosition(new DW.PositionOffset(((long)(left * Emu)).ToString())) { RelativeFrom = isOnPage ? DW.HorizontalRelativePositionValues.Page : DW.HorizontalRelativePositionValues.Column },
            new DW.VerticalPosition(new DW.PositionOffset(((long)(top * Emu)).ToString())) { RelativeFrom = isOnPage ? DW.VerticalRelativePositionValues.Page : DW.VerticalRelativePositionValues.Paragraph },
            new DW.Extent { Cx = cx, Cy = cy },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.WrapNone(),
            new DW.DocProperties { Id = id, Name = $"Lijn {id}", Description = "" },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            CreateGraphic(relationId, id, "Lijn", cx, cy, null))
        {
            DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0,
            SimplePos = false, RelativeHeight = 0, BehindDoc = true, Locked = false, LayoutInCell = !isOnPage, AllowOverlap = true,
        });
    }

    private static A.Graphic CreateGraphic(string relationId, uint id, string name, long cx, long cy, A.Outline? outline)
    {
        var shape = new PIC.ShapeProperties(
            new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = cx, Cy = cy }),
            new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle });
        if (outline is not null)
        {
            shape.Append(outline);
        }

        return new A.Graphic(new A.GraphicData(new PIC.Picture(
            new PIC.NonVisualPictureProperties(
                new PIC.NonVisualDrawingProperties { Id = id, Name = name + ".png" }, new PIC.NonVisualPictureDrawingProperties()),
            new PIC.BlipFill(new A.Blip { Embed = relationId }, new A.Stretch(new A.FillRectangle())),
            shape))
        { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" });
    }

    private static Styles CreateStyles(ExportStyle style) => new(
        new DocDefaults(
            new RunPropertiesDefault(new RunPropertiesBaseStyle(
                new RunFonts { Ascii = style.Font.Name, HighAnsi = style.Font.Name, EastAsia = style.Font.Name, ComplexScript = style.Font.Name },
                new Color { Val = Hex(style.Palette.Night) }, new FontSize { Val = "24" }, new Languages { Val = "nl-NL" })),
            new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(
                new SpacingBetweenLines { After = "120", Line = "300", LineRule = LineSpacingRuleValues.Auto }))),
        new Style(new StyleName { Val = "Normal" }, new PrimaryStyle()) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true },
        CreateStyle("Title", "Title", new SpacingBetweenLines { After = "200", Line = "240", LineRule = LineSpacingRuleValues.Auto }, null, "54"),
        new Style(
            new StyleName { Val = "Inleiding" }, new BasedOn { Val = "Normal" }, new PrimaryStyle(), new StyleRunProperties(new FontSize { Val = "27" }))
        { Type = StyleValues.Paragraph, StyleId = "Inleiding", CustomStyle = true },
        CreateStyle("Heading1", "heading 1", new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto }, new OutlineLevel { Val = 0 }, "32"),
        CreateStyle("Header", "header", new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto }, null, "27"),
        CreateStyle("Stap", "Stapnummer", new SpacingBetweenLines { Before = "105", After = "0", Line = "300", LineRule = LineSpacingRuleValues.Exact }, null, "24"),
        new Style(
            new StyleName { Val = "footer" }, new BasedOn { Val = "Normal" },
            new StyleParagraphProperties(new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto }),
            new StyleRunProperties(new Color { Val = Hex(style.Caption) }, new FontSize { Val = "21" }))
        { Type = StyleValues.Paragraph, StyleId = "Footer" });

    private static Style CreateStyle(string id, string name, SpacingBetweenLines spacing, OutlineLevel? level, string size)
    {
        var paragraph = new StyleParagraphProperties();
        if (level is not null)
        {
            paragraph.Append(new KeepNext(), new KeepLines());
        }

        paragraph.Append(spacing);
        if (level is not null)
        {
            paragraph.Append(level);
        }

        return new Style(
            new StyleName { Val = name }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new PrimaryStyle(),
            paragraph, new StyleRunProperties(new Bold(), new FontSize { Val = size }))
        { Type = StyleValues.Paragraph, StyleId = id };
    }

    private static Numbering CreateNumbering() => new(
        new AbstractNum(
            new MultiLevelType { Val = MultiLevelValues.SingleLevel },
            new Level(
                new StartNumberingValue { Val = 1 },
                new NumberingFormat { Val = NumberFormatValues.Decimal },
                new LevelSuffix { Val = LevelSuffixValues.Nothing },
                new LevelText { Val = "%1" },
                // Centres the number on the middle of the stop.
                new LevelJustification { Val = LevelJustificationValues.Center },
                new PreviousParagraphProperties(new Indentation { Left = HalfStop.ToString(), FirstLine = "0" }))
            { LevelIndex = 0 })
        { AbstractNumberId = 0 },
        new NumberingInstance(new AbstractNumId { Val = 0 }) { NumberID = 1 });

    private static string Hex(System.Windows.Media.Color color) => HtmlExporter.Hex(color)[1..];
}
