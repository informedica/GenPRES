namespace ServerApi

// The PDF of a preparation protocol.

open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Shapes
open MigraDoc.DocumentObjectModel.Tables
open PdfSharp.Drawing
open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib


/// Renders a preparation protocol as a PDF, in the layout of the NICU print of the AfsprakenProgramma. That print is a
/// sheet with the columns A to Q, printed at 77%.
[<RequireQualifiedAccess>]
module PreparationProtocolPdf =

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


    /// Returns the length of a number of mm.
    let mm (length: float) = Unit.FromMillimeter length


    /// Returns the index of a column letter in a table that starts at column B.
    let indexOf (column: char) = int column - int 'B'


    /// Adds a column to the table for each of the widths in mm.
    let addColumns widths (table: Table) =
        widths |> Array.iter (mm >> table.AddColumn >> ignore)
        table.LeftPadding <- mm 0.5
        table.RightPadding <- mm 0.5


    /// Adds a table with the columns B to P to the page.
    let addTable (section: Section) =
        let table = section.AddTable()
        table |> addColumns columns[1..15]
        table.Rows.LeftIndent <- mm columns[0]
        table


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


    /// Writes a text at a column letter in a row of a table that starts at column B.
    let write column = writeAt (indexOf column)


    /// Leaves a paragraph in the format of the document.
    let plain (_: Paragraph) = ()


    /// Makes a paragraph bold.
    let bold (p: Paragraph) = p.Format.Font.Bold <- true


    /// Aligns a paragraph to the right.
    let right (p: Paragraph) = p.Format.Alignment <- ParagraphAlignment.Right


    /// Sets the font size of a paragraph in points.
    let size points (p: Paragraph) = p.Format.Font.Size <- Unit.FromPoint points


    /// Writes a number in full with a decimal comma. The numbers of the document are already rounded.
    let number = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision -1


    /// Splits a volume with at most 2 decimals into the whole mL and the hundredths of a mL in two digits: 0,2 mL
    /// gives "0" and "20".
    let splitVolume (volume: decimal) =
        let whole = truncate volume
        $"%M{whole}", $"%02i{int ((volume - whole) * 100m)}"


    /// Returns the weight the orders are calculated with, in whole gram; an empty string without a weight.
    let weightText (data: PatientData) =
        data.Weight.Calculation
        |> Option.map (Source.value >> _.Weight >> WeightValue.toStringGram)
        |> Option.defaultValue ""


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
        row3 |> write 'J' 1 bold (doc.PatientData |> weightText)
        row3 |> write 'M' 1 plain "pieper:"


    /// Writes a volume at the end of a row of the composition block, the whole mL and the hundredths in a cell each.
    let writeVolume volume row =
        let whole, hundredths = volume |> splitVolume

        let format p =
            bold p
            right p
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
            p.Format.Font.Italic <- true
            p.Format.Font.Color <- Colors.Gray

        let total = addRow ()
        total |> write 'D' 1 plain "advies:"
        total |> write 'F' 2 advice doc.Advice
        total
        |> write
            'K'
            0
            (fun p ->
                bold p
                right p
            )
            "Totaal"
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


    /// Adds the number of syringes, the preparation text in the font size textSize, and the signature.
    let addPreparation textSize (doc: PreparationProtocol.ProtocolDocument) section =
        // The second line of a step starts below the text of the first line, not below the bullet.
        let step (p: Paragraph) =
            size textSize p
            p.Format.LeftIndent <- mm (columns[0] + 4.0)
            p.Format.FirstLineIndent <- mm -4.0
            p.Format.TabStops.AddTabStop p.Format.LeftIndent |> ignore

        section |> addLine bold 3.0 $"Aantal spuiten: %i{doc.Syringes}"
        section |> addLine bold 1.5 "Bereidingstekst"

        for part in doc.PreparationText |> PreparationProtocol.preparationParts do
            match part with
            | PreparationProtocol.PreparationPart.Line text -> section |> addLine (size textSize) 0.0 text
            | PreparationProtocol.PreparationPart.Step text -> section |> addLine step 0.0 $"•\t%s{text}"

        let signedAt = doc.SignedAt.ToString("dd-MM-yyyy HH:mm", PharmacyDocument.dutch)

        section
        |> addLine (size 6.0) 3.0 $"Versie %i{doc.VersionNo}, getekend door %s{doc.Prescriber} op %s{signedAt}"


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
        table |> addColumns columns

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
        let document = Document()
        document.Info.Title <- $"VTGM %s{doc.Generic} %s{doc.Identity.Id}"

        let normal = document.Styles[StyleNames.Normal]
        normal.Font.Name <- "Liberation Sans"
        normal.Font.Size <- Unit.FromPoint normalSize

        let section = document.AddSection()
        section.PageSetup.PageFormat <- PageFormat.A4
        section.PageSetup.LeftMargin <- mm 10.0
        section.PageSetup.RightMargin <- mm 10.0
        section.PageSetup.TopMargin <- mm 20.0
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
