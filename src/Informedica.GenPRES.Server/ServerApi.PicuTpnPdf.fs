namespace ServerApi

// The PDF of a PICU TPN letter.

open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Tables
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib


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
