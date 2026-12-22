namespace ServerApi

// The PDF of a parenteral overview.

open System
open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Tables
open Informedica.GenOrder.Lib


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
        row4 |> writeAt 1 0 plain (doc.PatientData |> weightText)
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
        let total = Math.Round(doc.TotalVolume, 0, MidpointRounding.AwayFromZero)
        let row = table |> addLinedRow
        row.Height <- mm 8.0
        row.HeadingFormat <- true
        row |> writeAt 0 0 plain "ml/uur"
        row |> writeAt 2 1 plain "Totale vochtintake per 24 uur:"
        row |> writeAt 4 0 boldRight (number total)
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
    let addSolution table (solution: ParenteralOverview.OverviewSolution) =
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
    let addLipid table (lipid: ParenteralOverview.OverviewSolution) =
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


    /// Adds the text at the top of the pages. The first page has the patient in its own header; every next page has the
    /// name and the number of the patient at the top.
    let addPageHeaders (doc: ParenteralOverview.OverviewDocument) (section: Section) =
        section.PageSetup.HeaderDistance <- mm 8.0
        section.PageSetup.DifferentFirstPageHeaderFooter <- true
        section.Headers.FirstPage.AddParagraph "GenPRES" |> ignore

        section.Headers.Primary.AddParagraph $"GenPRES - Patient: %s{doc.Identity.Name} - Nummer: %s{doc.Identity.Id}"
        |> ignore


    /// Makes the MigraDoc document of a parenteral overview. An empty row separates the flushes, the solutions, the
    /// lipids and the medication, and two empty rows at the end leave room to write.
    let toMigraDoc (doc: ParenteralOverview.OverviewDocument) =
        let document = newDocument $"Werkbrief %s{doc.Identity.Id}" 9.0 15.0
        let section = document.LastSection
        section.PageSetup.BottomMargin <- mm 10.0

        section |> addPageHeaders doc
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
