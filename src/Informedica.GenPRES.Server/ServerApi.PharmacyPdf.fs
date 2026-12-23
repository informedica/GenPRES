namespace ServerApi

// The PDFs for the pharmacy: the embedded fonts, the rendering of a MigraDoc document to bytes, the parts of the layout
// that the PDFs share, and a module for each PDF.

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


    // PDFsharp and MigraDoc share state between documents: used at the same time, they change font sizes and positions.
    let private gate = obj ()


    /// Runs a function that uses PDFsharp or MigraDoc, one at a time.
    let private locked f =
        lock
            gate
            (fun () ->
                fontResolver.Force()
                f ()
            )


    /// Returns the width in points of a text on a single line in Liberation Sans, in the font style and size.
    let textWidth style size (text: string) =
        locked (fun () ->
            use graphics = XGraphics.CreateMeasureContext(XSize(), XGraphicsUnit.Point, XPageDirection.Downwards)

            graphics.MeasureString(text, XFont("Liberation Sans", size, style)).Width
        )


    /// Returns the number of pages a MigraDoc document takes.
    let pageCount (document: Document) =
        locked (fun () ->
            let renderer = DocumentRenderer document
            renderer.PrepareDocument()
            renderer.FormattedDocument.PageCount
        )


    /// Renders a MigraDoc document to the bytes of a PDF.
    let render (document: Document) =
        locked (fun () ->
            let renderer = PdfDocumentRenderer(Document = document)
            renderer.RenderDocument()

            use stream = new MemoryStream()
            renderer.PdfDocument.Save(stream, false)
            stream.ToArray()
        )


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


/// Renders a preparation protocol as a PDF, in the layout of the NICU print of the AfsprakenProgramma. That print is a
/// sheet with the columns A to Q, printed at 77%.
[<RequireQualifiedAccess>]
module PreparationProtocolPdf =

    open MigraDoc.DocumentObjectModel.Shapes
    open PharmacyLayout


    /// The widths in mm of the columns A to Q.
    let columns =
        [|
            8.9
            9.2
            10.5
            8.7
            12.0
            19.5
            8.6
            9.5
            10.3
            8.7
            12.0
            19.4
            8.9
            9.2
            10.5
            8.7
            12.1
        |]


    /// The height in mm of a row of text.
    let rowHeight = 3.4


    /// The font size in points of a text without a size of its own.
    let normalSize = 7.7


    /// The green of the composition block.
    let green = Color(0xCCuy, 0xFFuy, 0xCCuy)


    /// Returns the index of a column letter in a table that starts at column B.
    let indexOf (column: char) = int column - int 'B'


    /// Adds a table with the columns B to P to the page.
    let addTable (section: Section) =
        let table = section.AddTable()
        table |> addColumns 0.5 columns[1..15]
        table.Rows.LeftIndent <- mm columns[0]
        table


    /// Writes a text at a column letter in a row of a table that starts at column B.
    let write column = writeAt (indexOf column)


    /// Adds the header: the patient, the date and time of the print, the prescriber and the weight. The bed and the
    /// pager stay empty when they are not known.
    let addHeader (doc: PreparationProtocol.ProtocolDocument) section =
        let table = section |> addTable

        let row1 = table |> addRow rowHeight
        row1 |> write 'B' 3 bold "NICU VTGM protocol"
        row1 |> write 'H' 1 plain "datum:"
        row1 |> write 'J' 1 bold (doc.PrintedAt |> PharmacyDocument.headerDate)
        row1 |> write 'M' 1 plain "bed:"
        row1 |> write 'O' 1 plain doc.Bed

        let row2 = table |> addRow rowHeight
        row2 |> write 'B' 1 plain "patient:"
        row2 |> write 'D' 3 bold doc.Identity.Name
        row2 |> write 'H' 1 plain "naam arts:"
        row2 |> write 'J' 2 plain doc.Prescriber
        row2 |> write 'M' 1 plain "tijd:"
        row2
        |> write 'O' 1 plain (doc.PrintedAt.ToString("HH:mm:ss", PharmacyDocument.dutch))

        let row3 = table |> addRow rowHeight
        row3 |> write 'B' 1 plain "nummer:"
        row3 |> write 'D' 3 bold doc.Identity.Id
        row3 |> write 'H' 1 plain "gewicht:"
        row3
        |> write 'J' 1 bold (doc.PatientData |> weightText WeightValue.toStringGram)
        row3 |> write 'M' 1 plain "pieper:"


    /// Writes a volume at the end of a row of the composition block, the whole mL and the hundredths in a cell each.
    let writeVolume volume row =
        let whole, hundredths = volume |> splitVolume

        let format p =
            boldRight p
            size 9.3 p

        row |> write 'N' 0 format whole
        row |> write 'O' 0 format hundredths
        row |> write 'P' 0 right "ml"


    /// Adds the composition block on green: the substance with the product strength, the diluent and the total, each
    /// with its volume.
    let addComposition (doc: PreparationProtocol.ProtocolDocument) section =
        let table = section |> addTable
        table.Shading.Color <- green

        let addRow () =
            let row = table |> addRow 4.1

            // The print has two empty boxes with a white border at the start of each row.
            for index in 0..1 do
                row.Cells[index].Borders.Color <- Colors.White
                row.Cells[index].Borders.Width <- 0.75

            row

        let substance = addRow ()
        substance |> write 'D' 4 bold (doc |> PreparationProtocol.labelOf).Substance
        // The strength is a quantity per 1 mL of the product, in the unit of the product.
        substance |> write 'I' 0 right (number doc.ProductAmount)
        substance |> write 'J' 2 plain $"%s{doc.ProductUnit} = 1 ml"
        substance |> writeVolume doc.ProductVolume

        let diluent = addRow ()
        diluent |> write 'D' 1 plain $"%s{number doc.Rate} ml/uur"
        diluent |> write 'F' 2 plain doc.Dose
        diluent |> write 'I' 0 plain "in"
        diluent |> write 'J' 2 bold doc.Diluent
        diluent |> writeVolume (doc |> PreparationProtocol.preparedDiluentVolume)

        let advice (p: Paragraph) =
            italic p
            p.Format.Font.Color <- Colors.Gray

        let total = addRow ()
        total |> write 'D' 1 plain "advies:"
        total |> write 'F' 2 advice doc.Advice
        total |> write 'K' 0 boldRight "Totaal"
        total |> writeVolume doc.TotalVolume


    /// Adds the table of the product and the diluent, with empty cells to write the batch number and the initials in.
    let addProducts (doc: PreparationProtocol.ProtocolDocument) section =
        let table = section |> addTable
        table.Borders.Width <- 0.5

        let addRow height format product batch initials check =
            let row = table |> addRow height
            row |> write 'B' 7 format product
            row |> write 'J' 2 (size 5.5) batch
            row |> write 'M' 1 (size 5.5) initials
            row |> write 'O' 1 (size 5.5) check
            row

        addRow 4.0 bold "Producten (geneesmiddel + evt. oplosmiddel)" "Chargenummer" "Paraaf" "Controle Paraaf"
        |> ignore

        for height, text in
            [
                (10.8, $"Product: %s{doc.Product}")
                (12.4, $"Oplosmiddel: %s{doc.DiluentProduct}")
            ] do
            let row = addRow height plain text "" "" ""
            row.VerticalAlignment <- VerticalAlignment.Top

        table.SetEdge(0, 0, table.Columns.Count, table.Rows.Count, Edge.Box, BorderStyle.Single, Unit.FromPoint 1.0)


    /// Adds a line of text at column B with the format and the space in mm above the line.
    let addLine format space (text: string) (section: Section) =
        let p = section.AddParagraph text
        p.Format.LeftIndent <- mm columns[0]
        p.Format.RightIndent <- mm columns[16]
        p.Format.SpaceBefore <- mm space
        format p


    /// Returns the text of a warning on the preparation protocol.
    let warningText warning =
        match warning with
        | PreparationProtocol.ProtocolWarning.DoseTooHigh -> "N.B. Te hoge dosering!"
        | PreparationProtocol.ProtocolWarning.DoseTooLow -> "N.B. Afwijkende dosering!"
        | PreparationProtocol.ProtocolWarning.ConcentrationOutsideLimits -> "N.B. Onjuiste concentratie!"
        | PreparationProtocol.ProtocolWarning.NotRecalculated -> "N.B. Niet berekend op de huidige patiëntgegevens!"
        | PreparationProtocol.ProtocolWarning.RulesNoLongerApply -> "N.B. De regels gelden niet meer voor deze order!"
        | PreparationProtocol.ProtocolWarning.NotPreparable ->
            "N.B. Niet te bereiden met de deelbaarheid van het product!"


    /// Adds the number of syringes with the warnings in red next to it, each warning on a line of its own.
    let addSyringes (doc: PreparationProtocol.ProtocolDocument) section =
        // The warnings start at column F, as on the print of the AfsprakenProgramma.
        let indent = columns |> Array.take 5 |> Array.sum |> mm

        let format (p: Paragraph) =
            bold p
            p.Format.LeftIndent <- indent
            p.Format.FirstLineIndent <- mm columns[0] - indent
            p.Format.TabStops.AddTabStop indent |> ignore

            doc.Warnings
            |> List.iteri (fun i warning ->
                if i = 0 then p.AddTab() else p.AddLineBreak()

                p.AddFormattedText(warning |> warningText).Font.Color <- Colors.Red
            )

        section |> addLine format 3.0 $"Aantal spuiten: %i{doc.Syringes}"


    /// Adds the number of syringes with the warnings, the preparation text in the font size textSize, and the signature.
    let addPreparation textSize (doc: PreparationProtocol.ProtocolDocument) section =
        // The second line of a step starts below the text of the first line, not below the bullet.
        let step (p: Paragraph) =
            size textSize p
            p.Format.LeftIndent <- mm (columns[0] + 4.0)
            p.Format.FirstLineIndent <- mm -4.0
            p.Format.TabStops.AddTabStop p.Format.LeftIndent |> ignore

        section |> addSyringes doc
        section |> addLine bold 1.5 "Bereidingstekst"

        for part in doc.PreparationText |> PreparationProtocol.preparationParts do
            match part with
            | PreparationProtocol.PreparationPart.Line text -> section |> addLine (size textSize) 0.0 text
            | PreparationProtocol.PreparationPart.Step text -> section |> addLine step 0.0 $"•\t%s{text}"

        section
        |> addLine (size 6.0) 3.0 (signatureText doc.VersionNo doc.Prescriber doc.SignedAt)


    /// The distance in mm from the top of the page to the syringe labels.
    let labelsTop = 222.0


    /// Adds a row of a syringe label with exactly the height in mm: a label is printed at a fixed place on a sticker.
    let addLabelRow height table =
        let row = table |> addRow height
        row.HeightRule <- RowHeightRule.Exactly
        row


    /// Writes a text of a syringe label on a single line, in the font style, in the cells from start to the next extra
    /// cells. A text that is too wide for the cells is written in a smaller font.
    let writeLabel style start extra text row =
        // The cells lose 0,5 mm on both sides; 1% is left for rounding.
        let width = (columns |> Array.skip start |> Array.truncate (extra + 1) |> Array.sum) - 1.0
        let fitted =
            0.99 * normalSize * (mm width).Point
            / PharmacyPdf.textWidth style normalSize text

        let format p =
            if style = XFontStyleEx.Bold then
                bold p

            size (min normalSize fitted) p

        row |> writeAt start extra format text


    /// Adds at most 6 syringe labels at the bottom of the page, three in a row. There is no room for a third row.
    let addLabels (labels: PreparationProtocol.SyringeLabel list) (section: Section) =
        let frame = section.AddTextFrame()
        frame.RelativeVertical <- RelativeVertical.Page
        frame.RelativeHorizontal <- RelativeHorizontal.Margin
        frame.Top <- TopPosition.op_Implicit (mm labelsTop)
        frame.Width <- columns |> Array.sum |> mm
        frame.Height <- mm 70.0

        let table = frame.AddTable()
        table |> addColumns 0.5 columns

        for labels in labels |> List.chunkBySize 3 do
            let rows = Array.init 6 (fun _ -> table |> addLabelRow rowHeight)

            labels
            |> List.iteri (fun i label ->
                // A label starts every 6 columns. The third label has only the last 5 columns.
                let start = i * 6

                rows[0] |> writeLabel XFontStyleEx.Regular start 1 label.Date
                rows[0] |> writeLabel XFontStyleEx.Regular (start + 2) 3 label.Bed
                rows[1] |> writeLabel XFontStyleEx.Bold start 5 label.Patient
                rows[2] |> writeLabel XFontStyleEx.Regular start 5 label.Substance
                rows[3] |> writeLabel XFontStyleEx.Regular start 5 label.Volume
                rows[4] |> writeLabel XFontStyleEx.Regular start 5 label.Rate
                rows[5] |> writeLabel XFontStyleEx.Regular (start + 2) 3 label.Expiry
            )

            // The space between two rows of labels.
            table |> addLabelRow 26.0 |> ignore


    /// Adds the syringe labels: the first 6 on the page of the protocol, and each next 6 on a page of their own, at
    /// the same place.
    let addLabelPages labels (section: Section) =
        labels
        |> List.chunkBySize 6
        |> List.iteri (fun i labels ->
            if i > 0 then
                section.AddPageBreak()

            section |> addLabels labels
        )


    /// Makes the MigraDoc document of a preparation protocol without the syringe labels, with the preparation text in
    /// the font size textSize. The text ends above the place of the labels.
    let withoutLabels (doc: PreparationProtocol.ProtocolDocument) textSize =
        let document = newDocument $"VTGM %s{doc.Generic} %s{doc.Identity.Id}" normalSize 10.0

        let section = document.LastSection
        section.PageSetup.HeaderDistance <- mm 5.0
        // An A4 page is 297 mm high; 2 mm stay free above the labels.
        section.PageSetup.BottomMargin <- mm (297.0 - labelsTop + 2.0)

        let header = section.Headers.Primary.AddParagraph "GenPRES"
        header.Format.LeftIndent <- mm columns[0]

        let addSpace space = section.AddParagraph().Format.SpaceAfter <- mm space

        section |> addHeader doc
        addSpace 1.0
        section |> addComposition doc
        addSpace 2.0
        section |> addProducts doc
        section |> addPreparation textSize doc
        document


    /// The font sizes in points for the preparation text, from the size of the print to the smallest size.
    let textSizes = [ 9.3; 8.6; 7.9; 7.2; 6.5; 5.8; 5.0 ]


    /// Returns the largest font size with which the preparation text fits on the page above the syringe labels; the
    /// smallest size for a text that never fits.
    let textSizeOf doc =
        textSizes
        |> List.tryFind (fun textSize -> textSize |> withoutLabels doc |> PharmacyPdf.pageCount = 1)
        |> Option.defaultValue (textSizes |> List.last)


    /// Makes the MigraDoc document of a preparation protocol. A preparation text that does not fit in the smallest
    /// font size continues on a next page, and the labels are on the last page of the text.
    let toMigraDoc doc =
        let document = doc |> textSizeOf |> withoutLabels doc
        document.LastSection |> addLabelPages (doc |> PreparationProtocol.labelsOf)
        document


    /// Renders a preparation protocol to the bytes of a PDF.
    let render doc = doc |> toMigraDoc |> PharmacyPdf.render


/// Renders a parenteral overview as a PDF, in the layout of the werkbrief print of the AfsprakenProgramma.
[<RequireQualifiedAccess>]
module ParenteralOverviewPdf =

    open PharmacyLayout


    /// The widths in mm of the columns: the rate, a narrow column, four columns for the content, the whole mL, the
    /// hundredths of a mL and the check by the pharmacy.
    let columns = [| 13.0; 7.0; 40.0; 23.0; 18.0; 25.0; 14.0; 14.0; 16.0 |]


    /// The least height in mm of a row.
    let rowHeight = 4.6


    /// The number of medication blocks the print has at least. A block without an order stays empty.
    let medicationSlots = 10


    /// Adds the header: the patient, the weight, the date and time of the print, the prescriber and an empty place for
    /// the initials. The bed stays empty when it is not known.
    let addHeader (doc: ParenteralOverview.OverviewDocument) (section: Section) =
        let table = section.AddTable()
        table |> addColumns 1.2 [| 20.0; 70.0; 20.0; 40.0; 12.0; 28.0 |]

        let row1 = table.AddRow()
        row1 |> writeAt 0 3 plain "WERKBRIEF INFUUSSAMENSTELLING NEONATOLOGIE"
        row1 |> writeAt 4 0 plain "Bed:"
        row1 |> writeAt 5 0 plain doc.Bed

        let row2 = table.AddRow()
        row2 |> writeAt 0 0 plain "Patient:"
        row2 |> writeAt 1 0 bold doc.Identity.Name
        row2 |> writeAt 2 0 plain "Datum:"
        row2 |> writeAt 3 0 bold (doc.PrintedAt |> PharmacyDocument.shortDate)
        row2 |> writeAt 4 0 plain "Tijd:"
        row2
        |> writeAt 5 0 plain (doc.PrintedAt.ToString("HH:mm:ss", PharmacyDocument.dutch))

        let row3 = table.AddRow()
        row3 |> writeAt 0 0 plain "Nummer:"
        row3 |> writeAt 1 0 bold doc.Identity.Id

        let row4 = table.AddRow()
        row4 |> writeAt 0 0 plain "Gewicht:"
        row4
        |> writeAt 1 0 plain (doc.PatientData |> weightText WeightValue.toStringGram)
        row4 |> writeAt 2 0 plain "Naam arts:"
        row4 |> writeAt 3 0 plain doc.Prescriber
        row4 |> writeAt 4 0 plain "Paraaf:"


    /// Adds a row with grey lines around the rate, the narrow column and the volume, and above the content.
    let addLinedRow table =
        let row = table |> addRow rowHeight

        for index in [ 0; 1; 6; 7 ] do
            row.Cells[index].Borders.Color <- Colors.Gray
            row.Cells[index].Borders.Width <- 0.5

        row.Cells[2].Borders.Top.Color <- Colors.Gray
        row.Cells[2].Borders.Top.Width <- 0.5
        row


    /// Writes a rate in mL per hour at the start of a row.
    let writeRate rate = writeAt 0 0 boldRight (number rate)


    /// Writes a volume at the end of a row, the whole mL and the hundredths in a cell each.
    let writeVolume volume row =
        let whole, hundredths = volume |> splitVolume

        let format p =
            boldRight p
            size 11.0 p
            p.Format.Font.Name <- "Liberation Mono"

        row |> writeAt 6 0 format whole
        row |> writeAt 7 0 format hundredths


    /// Adds the row with the captions of the columns and the total fluid intake in whole mL. Every page
    /// starts with this row.
    let addCaptions (doc: ParenteralOverview.OverviewDocument) table =
        let row = table |> addLinedRow
        row.Height <- mm 8.0
        row.HeadingFormat <- true
        row |> writeAt 0 0 plain "ml/uur"
        row |> writeAt 2 1 plain "Totale vochtintake per 24 uur:"
        row |> writeAt 4 0 boldRight (wholeNumber doc.TotalVolume)
        row |> writeAt 5 0 plain "ml"
        row |> writeAt 6 1 plain "hoeveelheid in ml"
        row |> writeAt 8 0 plain "controle apotheek"


    /// Adds the row of a flush, without a rate for a discontinuous flush.
    let addFlush table (flush: ParenteralOverview.OverviewFlush) =
        let row = table |> addLinedRow
        flush.Rate |> Option.iter (fun rate -> row |> writeRate rate)
        row |> writeAt 2 3 plain flush.Name
        row |> writeVolume flush.Volume


    /// Adds the rows of a solution: a row for each component, with the rate in the first row, and the total.
    let addSolution table (solution: PharmacyDocument.ParenteralSolution) =
        solution.Components
        |> List.iteri (fun i cmp ->
            let row = table |> addLinedRow

            if i = 0 then
                row |> writeRate solution.Rate

            row |> writeAt 3 2 plain cmp.Name
            row |> writeVolume cmp.Volume
        )

        let total = table |> addLinedRow
        total |> writeAt 3 2 bold "Totaal"
        total |> writeVolume solution.Total


    /// Adds the row of lipids: the rate, the names of the components and the volume.
    let addLipid table (lipid: PharmacyDocument.ParenteralSolution) =
        let row = table |> addLinedRow
        row |> writeRate lipid.Rate
        row
        |> writeAt 2 3 plain (lipid.Components |> List.map _.Name |> String.concat " + ")
        row |> writeVolume lipid.Total


    /// Adds the three rows of a medication block: the substance with the product strength, the rate and the dose with
    /// the diluent, and the advice with the total. The block stays empty for None. The three rows are always on the
    /// same page.
    let addMedication table (medication: PreparationProtocol.ProtocolDocument option) =
        let substance = table |> addLinedRow
        let diluent = table |> addLinedRow
        let total = table |> addLinedRow

        // The number of rows below this row that stay on the same page.
        substance.KeepWith <- 2

        diluent |> writeAt 4 0 right "in"
        total |> writeAt 5 0 bold "Totaal"

        match medication with
        | None -> substance |> writeAt 5 0 right "ml"
        | Some doc ->
            let advice p =
                bold p
                p.Format.Font.Color <- Colors.Gray

            // The doses of the blocks start below each other.
            let withTab (p: Paragraph) = p.Format.TabStops.AddTabStop(mm 18.0) |> ignore

            substance |> writeRate doc.Rate
            substance |> writeAt 2 0 plain doc.Substance
            substance |> writeAt 3 0 right $"%s{number doc.Quantity} %s{doc.QuantityUnit}"
            // The strength is a quantity per 1 mL of the product, in the unit of the product.
            substance
            |> writeAt 4 0 right $"%s{number doc.ProductAmount} %s{doc.ProductUnit} ="
            substance |> writeAt 5 0 right "1 ml"
            substance |> writeVolume doc.ProductVolume

            diluent |> writeAt 2 1 withTab $"%s{number doc.Rate} ml/uur\t= %s{doc.Dose}"
            diluent |> writeAt 5 0 plain doc.Diluent
            diluent |> writeVolume (doc |> PreparationProtocol.preparedDiluentVolume)

            total |> writeAt 2 2 advice $"advies: %s{doc.Advice}"
            total |> writeVolume doc.TotalVolume


    /// Makes the MigraDoc document of a parenteral overview. An empty row separates the flushes, the solutions, the
    /// lipids and the medication, and two empty rows at the end leave room to write.
    let toMigraDoc (doc: ParenteralOverview.OverviewDocument) =
        let document = newDocument $"Werkbrief %s{doc.Identity.Id}" 9.0 15.0
        let section = document.LastSection
        section.PageSetup.BottomMargin <- mm 10.0

        section |> addPageHeaders doc.Identity
        section |> addHeader doc
        section.AddParagraph().Format.SpaceAfter <- mm 1.0

        let table = section.AddTable()
        table |> addColumns 0.8 columns
        let addEmptyRow () = table |> addLinedRow |> ignore

        table |> addCaptions doc
        doc.Flushes |> List.iter (addFlush table)
        addEmptyRow ()
        doc.Solutions |> List.iter (addSolution table)
        addEmptyRow ()
        doc.Lipids |> List.iter (addLipid table)
        addEmptyRow ()

        doc.Medication |> List.iter (Some >> addMedication table)

        for _ in doc.Medication.Length + 1 .. medicationSlots do
            addMedication table None

        addEmptyRow ()
        addEmptyRow ()

        let signature = section.AddParagraph(signatureText doc.VersionNo doc.Prescriber doc.SignedAt)

        signature.Format.SpaceBefore <- mm 3.0
        size 6.0 signature
        document


    /// Renders a parenteral overview to the bytes of a PDF.
    let render doc = doc |> toMigraDoc |> PharmacyPdf.render


/// Renders a PICU TPN letter as a PDF, in the layout of the PICU forms of the AfsprakenProgramma.
[<RequireQualifiedAccess>]
module PicuTpnPdf =

    open PharmacyLayout


    /// The widths in mm of the columns: the rate, the component, the advice for day 1, 2 and 3, the volume and the
    /// notes of the pharmacy.
    let columns = [| 18.0; 48.0; 23.0; 23.0; 23.0; 21.0; 24.0 |]


    /// The least height in mm of a row.
    let rowHeight = 6.0


    /// Writes a volume in mL; an empty string for the volume 0.
    let volumeText volume = if volume = 0m then "" else $"%s{number volume} ml"


    /// Adds the header: the date, the department, the bed and the prescriber on the left, and on the right the title
    /// of the form and a box with the patient and the weight. The pager is always empty.
    let addHeader (doc: PicuTpn.PicuTpnDocument) (section: Section) =
        let table = section.AddTable()
        table |> addColumns 1.2 [| 22.0; 78.0; 10.0; 70.0 |]

        let title = table.AddRow()
        title |> writeAt 0 2 plain "INFUUS AFSPRAKEN CENTRAAL VENEUZE CATHETERS"
        title |> writeAt 3 0 bold (doc.Form |> PicuTpn.title)
        title.BottomPadding <- mm 4.0

        let addLine label value patient =
            let row = table.AddRow()
            row |> writeAt 0 0 plain label
            row |> writeAt 1 1 plain value
            row |> writeAt 3 0 plain patient

        let department = doc.PatientData.Department |> Department.name |> Option.defaultValue ""
        let birthDate =
            (doc.Identity.BirthDate |> BirthDate.toDate).ToString("dd-MM-yyyy", PharmacyDocument.dutch)
        let weight = doc.PatientData |> weightText WeightValue.toStringKg

        addLine "D.D." (doc.PrintedAt.ToString("d MMMM yyyy", PharmacyDocument.dutch)) doc.Identity.Id
        addLine "Afdeling" department doc.Identity.Name
        addLine "Bed" doc.Bed birthDate
        addLine "Arts" doc.Prescriber $"Gewicht: %s{weight}"
        addLine "Zoemer" "" ""

        // The box is around the patient column of the four rows below the title.
        table.SetEdge(3, 1, 1, 4, Edge.Box, BorderStyle.Single, Unit.FromPoint 0.75)


    /// Adds the total fluid intake in 24 hours, per kg and in total, both in whole mL. A dash replaces the intake per
    /// kg without a weight.
    let addIntake (doc: PicuTpn.PicuTpnDocument) (section: Section) =
        let perKg = doc |> PicuTpn.volumePerKg |> Option.map number |> Option.defaultValue "-"

        let intake =
            section.AddParagraph
                $"Tot. hoev. vocht: %s{perKg} ml/kg/24 uur =\t%s{wholeNumber doc.TotalVolume} ml/24 uur"

        intake.Format.SpaceBefore <- mm 5.0
        intake.Format.SpaceAfter <- mm 1.0
        intake.Format.AddTabStop(mm 85.0) |> ignore


    /// Adds the row with the captions of the columns. Every page starts with this row.
    let addCaptions table =
        let row = table |> addRow 11.0
        row.HeadingFormat <- true
        row |> writeAt 0 0 plain "Pomp-snelh. ml/uur"
        row |> writeAt 1 0 plain "advies"
        row |> writeAt 2 0 bold "Dag 1"
        row |> writeAt 3 0 bold "Dag 2"
        row |> writeAt 4 0 bold "Dag 3 e.v."
        row |> writeAt 5 0 centre "hoeveelheid in ml"
        row |> writeAt 6 0 plain "Aantekeningen Apotheek"


    /// Adds the row with the title of a block. The row is on the same page as the next row.
    let addTitle text table =
        let row = table |> addRow 5.0
        row.KeepWith <- 1
        row |> writeAt 1 4 centre text


    /// Adds the rows of a part: a row for each component, with the rate in the first row, and the total. The rows are
    /// always on the same page.
    let addPart table (part: PicuTpn.PicuPart) =
        part.Rows
        |> List.iteri (fun i content ->
            let row = table |> addRow rowHeight

            if i = 0 then
                // The number of rows below this row that stay on the same page.
                row.KeepWith <- part.Rows.Length

                part.Rate
                |> Option.iter (fun rate -> row |> writeAt 0 0 plain $"%s{number rate} ml/uur")

            row |> writeAt 1 0 plain content.Label
            row |> writeAt 2 0 plain content.Advice.Day1
            row |> writeAt 3 0 plain content.Advice.Day2
            row |> writeAt 4 0 plain content.Advice.Day3
            row |> writeAt 5 0 centre (volumeText content.Volume)
        )

        let total = table |> addRow 7.0
        total |> writeAt 1 3 right "Totaal:"
        total |> writeAt 5 0 centre (volumeText part.Total)


    /// Adds the questions that the prescriber answers by hand on the print. The rows are always on the same page.
    let addQuestions table =
        let addQuestion rowsBelow question answers =
            let row = table |> addRow rowHeight
            row.KeepWith <- rowsBelow
            row |> writeAt 1 3 italic question
            row |> writeAt 5 1 plain answers

        addQuestion 2 "Heparinelijn ** 5 E / ml in 24 ml fysiologisch zout" "JA/NEE"
        addQuestion 1 "Fysiologisch zout opl. (med. lijn)" "24 ml/48 ml"
        addQuestion 0 "Extra voor toedieningssysteem" "JA/NEE"


    /// Adds the text below the table: the time the letter has to be at the pharmacy, the place for the initials and the
    /// signature.
    let addFooter (doc: PicuTpn.PicuTpnDocument) (section: Section) =
        let addText format space text =
            let p = section.AddParagraph text
            p.Format.SpaceBefore <- mm space
            format p

        addText plain 3.0 "Origineel voor 11.00 uur bij apotheek inleveren"
        addText plain 8.0 "Paraaf arts:"
        signatureText doc.VersionNo doc.Prescriber doc.SignedAt
        |> addText (size 6.0) 6.0


    /// Makes the MigraDoc document of a PICU TPN letter.
    let toMigraDoc (doc: PicuTpn.PicuTpnDocument) =
        let document = newDocument $"TPN-brief %s{doc.Identity.Id}" 9.0 15.0
        let section = document.LastSection
        section.PageSetup.BottomMargin <- mm 10.0

        section |> addPageHeaders doc.Identity
        section |> addHeader doc
        section |> addIntake doc

        let table = section.AddTable()
        table |> addColumns 1.2 columns
        table.Borders.Width <- 0.5

        table |> addCaptions
        table |> addTitle "INTRAVENEUZE VOEDING"
        doc.Nutrition @ doc.Lipids |> List.iter (addPart table)
        table |> addTitle "ELECTROLYT/GLUCOSE MENGSEL"
        doc.Electrolytes |> List.iter (addPart table)
        table |> addQuestions
        table.SetEdge(0, 0, columns.Length, table.Rows.Count, Edge.Box, BorderStyle.Single, Unit.FromPoint 1.5)

        section |> addFooter doc
        document


    /// Renders a PICU TPN letter to the bytes of a PDF.
    let render doc = doc |> toMigraDoc |> PharmacyPdf.render
