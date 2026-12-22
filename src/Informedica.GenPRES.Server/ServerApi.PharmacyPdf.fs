namespace ServerApi

// What every pharmacy PDF shares: the embedded fonts, the rendering of a MigraDoc document to bytes and the parts of
// the layout.

open System
open System.IO
open System.Reflection
open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Tables
open MigraDoc.Rendering
open PdfSharp.Drawing
open PdfSharp.Fonts
open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib


/// Gives PDFsharp the embedded Liberation fonts, so that a PDF looks the same on every operating system, also on one
/// without fonts. A Courier or Liberation Mono family gets Liberation Mono, every other family gets Liberation Sans.
/// Liberation Mono has no italic here: italic text is written upright.
type EmbeddedFontResolver() =

    interface IFontResolver with

        member _.ResolveTypeface(familyName, isBold, isItalic) =
            let isMono =
                [ "Courier"; "Liberation Mono" ]
                |> List.exists (fun s -> familyName.StartsWith(s, StringComparison.Ordinal))

            let sansStyle =
                match isBold, isItalic with
                | true, true -> "BoldItalic"
                | true, false -> "Bold"
                | false, true -> "Italic"
                | false, false -> "Regular"

            let face =
                if isMono then
                    if isBold then
                        "LiberationMono-Bold"
                    else
                        "LiberationMono-Regular"
                else
                    $"LiberationSans-%s{sansStyle}"

            FontResolverInfo face

        member _.GetFont faceName =
            use stream = Assembly.GetExecutingAssembly().GetManifestResourceStream $"fonts/%s{faceName}.ttf"

            use memory = new MemoryStream()
            stream.CopyTo memory
            memory.ToArray()


/// Renders the MigraDoc document of a pharmacy letter as a PDF.
[<RequireQualifiedAccess>]
module PharmacyPdf =

    // PDFsharp holds the font resolver in a setting of the whole process and refuses another one after its first use.
    let private fontResolver = lazy (GlobalFontSettings.FontResolver <- EmbeddedFontResolver())


    /// Returns the width in points of a text on a single line in Liberation Sans, in the font style and size.
    let textWidth style size (text: string) =
        fontResolver.Force()

        use graphics = XGraphics.CreateMeasureContext(XSize(), XGraphicsUnit.Point, XPageDirection.Downwards)

        graphics.MeasureString(text, XFont("Liberation Sans", size, style)).Width


    /// Returns the number of pages a MigraDoc document takes.
    let pageCount (document: Document) =
        fontResolver.Force()
        let renderer = DocumentRenderer document
        renderer.PrepareDocument()
        renderer.FormattedDocument.PageCount


    /// Renders a MigraDoc document to the bytes of a PDF.
    let render (document: Document) =
        fontResolver.Force()

        let renderer = PdfDocumentRenderer(Document = document)
        renderer.RenderDocument()

        use stream = new MemoryStream()
        renderer.PdfDocument.Save(stream, false)
        stream.ToArray()


/// The parts of the layout that the pharmacy PDFs share: the page, the table rows, the paragraph formats and the texts.
module PharmacyLayout =

    /// Returns the length of a number of mm.
    let mm (length: float) = Unit.FromMillimeter length


    /// Adds a column to the table for each of the widths in mm, with the space padding in mm on both sides of a cell.
    let addColumns padding widths (table: Table) =
        widths |> Array.iter (mm >> table.AddColumn >> ignore)
        table.LeftPadding <- mm padding
        table.RightPadding <- mm padding


    /// Adds a row to the table with at least the height in mm. A text that takes more lines makes the row higher.
    let addRow height (table: Table) =
        let row = table.AddRow()
        row.Height <- mm height
        row.HeightRule <- RowHeightRule.AtLeast
        row.VerticalAlignment <- VerticalAlignment.Center
        row


    /// Writes a text with the format in the cell with the index. The cell also takes the next cells, as many as extra
    /// says, up to the end of the row.
    let writeAt index extra format (text: string) (row: Row) =
        let cell = row.Cells[index]
        cell.MergeRight <- min extra (row.Table.Columns.Count - 1 - index)
        let p = cell.AddParagraph()
        format p
        p.AddText text |> ignore


    /// Leaves a paragraph in the format of the document.
    let plain (_: Paragraph) = ()


    /// Makes a paragraph bold.
    let bold (p: Paragraph) = p.Format.Font.Bold <- true


    /// Makes a paragraph italic.
    let italic (p: Paragraph) = p.Format.Font.Italic <- true


    /// Centres a paragraph.
    let centre (p: Paragraph) = p.Format.Alignment <- ParagraphAlignment.Center


    /// Aligns a paragraph to the right.
    let right (p: Paragraph) = p.Format.Alignment <- ParagraphAlignment.Right


    /// Makes a paragraph bold and aligns it to the right.
    let boldRight p =
        bold p
        right p


    /// Sets the font size of a paragraph in points.
    let size points (p: Paragraph) = p.Format.Font.Size <- Unit.FromPoint points


    /// Writes a number in full with a decimal comma. The numbers of the document are already rounded.
    let number = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision -1


    /// Writes a number rounded to a whole number, a half away from zero.
    let wholeNumber (value: decimal) = Math.Round(value, 0, MidpointRounding.AwayFromZero) |> number


    /// Splits a volume with at most 2 decimals into the whole mL and the hundredths of a mL in two digits: 0,2 mL
    /// gives "0" and "20".
    let splitVolume (volume: decimal) =
        let whole = truncate volume
        $"%M{whole}", $"%02i{int ((volume - whole) * 100m)}"


    /// Returns the weight the orders are calculated with, as text made by toText; an empty string without a weight.
    let weightText toText (data: PatientData) =
        data.Weight.Calculation
        |> Option.map (Source.value >> _.Weight >> toText)
        |> Option.defaultValue ""


    /// Returns the text with the version of the order plan, the prescriber who signed it and the time of signing.
    let signatureText versionNo prescriber (signedAt: DateTime) =
        let time = signedAt.ToString("dd-MM-yyyy HH:mm", PharmacyDocument.dutch)
        $"Versie %i{versionNo}, getekend door %s{prescriber} op %s{time}"


    /// Makes a document with the title and a single empty section of A4 pages, with the font size in points and the
    /// left and right margin in mm.
    let newDocument title fontSize margin =
        let document = Document()
        document.Info.Title <- title

        let normal = document.Styles[StyleNames.Normal]
        normal.Font.Name <- "Liberation Sans"
        normal.Font.Size <- Unit.FromPoint fontSize

        let section = document.AddSection()
        section.PageSetup.PageFormat <- PageFormat.A4
        section.PageSetup.LeftMargin <- mm margin
        section.PageSetup.RightMargin <- mm margin
        section.PageSetup.TopMargin <- mm 20.0
        document


    /// Adds the text at the top of the pages. The first page has the patient in its own header; every next page has the
    /// name and the number of the patient at the top.
    let addPageHeaders (identity: PharmacyDocument.PatientIdentity) (section: Section) =
        section.PageSetup.HeaderDistance <- mm 8.0
        section.PageSetup.DifferentFirstPageHeaderFooter <- true
        section.Headers.FirstPage.AddParagraph "GenPRES" |> ignore

        section.Headers.Primary.AddParagraph $"GenPRES - Patient: %s{identity.Name} - Nummer: %s{identity.Id}"
        |> ignore
