/// The PDF of a parenteral overview. The orders are the cases of the GenORDER tests.
module Informedica.GenPRES.Server.Tests.ParenteralOverviewPdfTests

open System.Text
open Expecto
open Expecto.Flip
open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Tables
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib
open PharmacyDocumentTests
open PreparationProtocolPdfTests
open ServerApi


/// Makes the parenteral overview of the orders for a patient of 2,5 kg.
let overviewOf orders =
    match orders |> OverviewCases.create with
    | Ok doc -> { doc with PatientData = doc.PatientData |> SamplePatients.withWeightInKg 2.5m }
    | other -> failtest $"expected a parenteral overview, got %A{other}"


/// The parenteral overview of the example print, with four medications.
let example =
    lazy
        (overviewOf
            [
                OverviewCases.nutrition NutritionCategory.ContinuousFlush OverviewCases.arterial
                OverviewCases.nutrition NutritionCategory.TPN OverviewCases.tpn
                OverviewCases.nutrition NutritionCategory.Lipid OverviewCases.lipid
                for case in ProtocolCases.cases |> List.take 4 do
                    OrderCategory.Medication, ProtocolCases.scenarioOf case
            ])


/// The parenteral overview of a flush without a rate.
let discontinuousFlush =
    lazy
        (overviewOf
            [
                OverviewCases.nutrition NutritionCategory.DiscontinuousFlush OverviewCases.peripheral
            ])


/// Returns the paragraph in a cell; None for an empty cell.
let paragraphOf (cell: Cell) =
    cell.Elements
    |> Seq.cast<obj>
    |> Seq.tryHead
    |> Option.map (fun p -> p :?> Paragraph)


/// Returns the text of a paragraph, with a tab as a tab character.
let textOf (p: Paragraph) =
    p.Elements
    |> Seq.cast<obj>
    |> Seq.map (
        function
        | :? Text as text -> text.Content
        | :? Character as c when c.SymbolName = SymbolName.Tab -> "\t"
        | other -> failtest $"expected a text or a tab, got %A{other}"
    )
    |> String.concat ""


/// Returns the rows of the table with the index.
let rowsOf index document =
    (document |> tablesOf |> List.item index).Rows |> Seq.cast<Row> |> Seq.toList


/// Returns the rows of the header or, with the index 1, of the table with the orders.
let rowsAt index doc = doc |> ParenteralOverviewPdf.toMigraDoc |> rowsOf index


/// Returns the texts of the paragraphs of a page header.
let headerTextsOf (header: HeaderFooter) =
    header.Elements
    |> Seq.cast<obj>
    |> Seq.map (fun p -> p :?> Paragraph |> textOf)
    |> Seq.toList


/// Returns the texts of a row, each with the index of its column.
let textsOf (row: Row) =
    row.Cells
    |> Seq.cast<Cell>
    |> Seq.indexed
    |> Seq.choose (fun (index, cell) -> cell |> paragraphOf |> Option.map (fun p -> index, textOf p))
    |> Seq.toList


/// Returns the texts of the rows of the table with the orders.
let orderTextsOf doc = doc |> rowsAt 1 |> List.map textsOf


/// The rows of a medication block without an order.
let emptyBlock = [ [ 5, "ml" ]; [ 4, "in" ]; [ 5, "Totaal" ] ]


[<Tests>]
let overviewPdfTests =
    testList
        "ParenteralOverviewPdf"
        [
            for name, doc in [ "the example", example; "a flush without a rate", discontinuousFlush ] do
                test $"%s{name} renders to a PDF of a single page" {
                    let pdf = doc.Value |> ParenteralOverviewPdf.render
                    pdf[..3] |> Encoding.ASCII.GetString |> Expect.equal "a PDF" "%PDF"

                    doc.Value
                    |> ParenteralOverviewPdf.toMigraDoc
                    |> PharmacyPdf.pageCount
                    |> Expect.equal "the pages" 1
                }

            test "the header has the patient, the weight, the prescriber and the time of the print" {
                example.Value
                |> rowsAt 0
                |> List.map textsOf
                |> Expect.equal
                    "the texts of the header"
                    [
                        [ 0, "WERKBRIEF INFUUSSAMENSTELLING NEONATOLOGIE"; 4, "Bed:"; 5, "NEO 12" ]
                        [
                            0, "Patient:"
                            1, "Test, Baby"
                            2, "Datum:"
                            3, "17-sep-26"
                            4, "Tijd:"
                            5, "17:50:44"
                        ]
                        [ 0, "Nummer:"; 1, "1234567" ]
                        [ 0, "Gewicht:"; 1, "2500 gram"; 2, "Naam arts:"; 3, "Dr. Test"; 4, "Paraaf:" ]
                    ]
            }

            test "an overview with a solution of 10 components fits on a single page" {
                let solution = example.Value.Solutions.Head

                { example.Value with
                    Solutions = [ { solution with Components = solution.Components @ solution.Components } ]
                }
                |> ParenteralOverviewPdf.toMigraDoc
                |> PharmacyPdf.pageCount
                |> Expect.equal "the pages" 1
            }

            test "every page after the first has the patient and the captions of the columns at the top" {
                // Twelve medications do not fit on a single page.
                let document =
                    { example.Value with Medication = List.replicate 12 example.Value.Medication.Head }
                    |> ParenteralOverviewPdf.toMigraDoc

                document |> PharmacyPdf.pageCount |> Expect.equal "the pages" 2

                let section = document.LastSection

                section.PageSetup.DifferentFirstPageHeaderFooter
                |> Expect.isTrue "the first page has a header of its own"

                section.Headers.FirstPage
                |> headerTextsOf
                |> Expect.equal "the first page" [ "GenPRES" ]

                section.Headers.Primary
                |> headerTextsOf
                |> Expect.equal "the next pages" [ "GenPRES - Patient: Test, Baby - Nummer: 1234567" ]

                (document |> tablesOf |> List.last).Rows
                |> Seq.cast<Row>
                |> Seq.filter _.HeadingFormat
                |> Seq.map textsOf
                |> Seq.toList
                |> Expect.equal "only the captions are repeated" [ example.Value |> orderTextsOf |> List.head ]
            }

            test "the title and the signature name the werkbrief, the patient and the version" {
                let document = example.Value |> ParenteralOverviewPdf.toMigraDoc
                document.Info.Title |> Expect.equal "the title" "Werkbrief 1234567"

                document
                |> documentLines
                |> Expect.contains "the signature" "Versie 1, getekend door Dr. Test op 17-09-2026 10:30"
            }

            test "the flush, the solution and the lipids have their rates and volumes" {
                example.Value
                |> orderTextsOf
                |> List.take 12
                |> Expect.equal
                    "the rows above the medication"
                    [
                        [
                            0, "ml/uur"
                            2, "Totale vochtintake per 24 uur:"
                            4, "375"
                            5, "ml"
                            6, "hoeveelheid in ml"
                            8, "controle apotheek"
                        ]
                        [ 0, "0,5"; 2, "NaCl 0,45% met heparine"; 6, "12"; 7, "00" ]
                        []
                        [ 0, "12,3"; 3, "NaCl 3%"; 6, "4"; 7, "00" ]
                        [ 3, "Kacetaat"; 6, "2"; 7, "00" ]
                        [ 3, "Primene"; 6, "5"; 7, "00" ]
                        [ 3, "Samenstelling B"; 6, "50"; 7, "00" ]
                        [ 3, "glucose 10%"; 6, "234"; 7, "00" ]
                        [ 3, "Totaal"; 6, "295"; 7, "00" ]
                        []
                        [ 0, "1,4"; 2, "SMOF 20% (incl vitintra)"; 6, "32"; 7, "00" ]
                        []
                    ]
            }

            test "a flush without a rate leaves the rate empty" {
                discontinuousFlush.Value
                |> orderTextsOf
                |> List.item 1
                |> Expect.equal "the row of the flush" [ 2, "NaCl 0,9% + heparine"; 6, "6"; 7, "00" ]
            }

            test "the name of a flush is written over four columns" {
                let row = example.Value |> rowsAt 1 |> List.item 1

                row.Cells[2].MergeRight |> Expect.equal "the next columns" 3
            }

            test "lipids with two components are a single row with both names" {
                let lipid =
                    lazy
                        ([ "Vitintra Infant", 4N; "Intralipid 20%", 28N ]
                         |> OverviewCases.solution "Intralipid 20%" (14N / 10N)
                         |> OverviewCases.scenarioOf)

                [ OverviewCases.nutrition NutritionCategory.Lipid lipid ]
                |> overviewOf
                |> orderTextsOf
                |> List.item 3
                |> Expect.equal
                    "the row of the lipids"
                    [ 0, "1,4"; 2, "Vitintra Infant + Intralipid 20%"; 6, "32"; 7, "00" ]
            }

            test "a medication block has the substance, the diluent and the total" {
                example.Value
                |> orderTextsOf
                |> List.skip 12
                |> List.take 3
                |> Expect.equal
                    "the rows of alprostadil"
                    [
                        [
                            0, "0,5"
                            2, "alprostadil"
                            3, "0,1 mg"
                            4, "0,5 mg ="
                            5, "1 ml"
                            6, "0"
                            7, "20"
                        ]
                        [
                            2, "0,5 ml/uur\t= 13,9 nanog/kg/min"
                            4, "in"
                            5, "glucose 10%"
                            6, "23"
                            7, "80"
                        ]
                        [ 2, "advies: 12,5 - 15,3 nanog/kg/min"; 5, "Totaal"; 6, "24"; 7, "00" ]
                    ]
            }

            test "the product strength is printed per 1 ml in the unit of the product" {
                let case =
                    { ProtocolCases.cases.Head with
                        Strength =
                            500N
                            |> ValueUnit.singleWithUnit (Units.Mass.microGram |> ValueUnit.per ProtocolCases.mL)
                    }

                [ OrderCategory.Medication, ProtocolCases.scenarioOf case ]
                |> overviewOf
                |> orderTextsOf
                |> List.item 4
                |> List.filter (fun (index, _) -> index >= 3 && index <= 5)
                |> Expect.equal "500 microg, with a quantity in mg" [ 3, "0,1 mg"; 4, "500 microg ="; 5, "1 ml" ]
            }

            // The number of blocks without an order, after the blocks with an order.
            for count, empty in [ (0, 10); (4, 6); (10, 0); (11, 0) ] do
                test $"%i{count} medications are followed by %i{empty} empty blocks" {
                    let doc = { example.Value with Medication = List.replicate count example.Value.Medication.Head }

                    let blocks =
                        doc
                        |> orderTextsOf
                        |> List.skip 12
                        |> List.chunkBySize 3
                        // The two empty rows at the end.
                        |> List.filter (fun rows -> rows.Length = 3)

                    blocks |> List.length |> Expect.equal "all blocks" (count + empty)

                    blocks
                    |> List.skip count
                    |> Expect.equal "the empty blocks" (List.replicate empty emptyBlock)
                }

            test "the three rows of each medication block stay on the same page" {
                example.Value
                |> rowsAt 1
                |> List.skip 12
                |> List.map _.KeepWith
                |> Expect.equal
                    "the first row of each block keeps the next two rows"
                    ((List.replicate 10 [ 2; 0; 0 ] |> List.concat) @ [ 0; 0 ])
            }

            test "the volumes are printed in bold Liberation Mono" {
                let row = example.Value |> rowsAt 1 |> List.item 1

                for index in [ 6; 7 ] do
                    let font = (row.Cells[index] |> paragraphOf |> Option.get).Format.Font
                    (font.Name, font.Bold)
                    |> Expect.equal $"column %i{index}" ("Liberation Mono", true)
            }

            for volume, expected in [ (374.4m, "374"); (374.5m, "375") ] do
                test $"a total fluid intake of %M{volume} mL is printed as %s{expected}" {
                    { example.Value with TotalVolume = volume }
                    |> orderTextsOf
                    |> List.head
                    |> Expect.contains "whole mL" (4, expected)
                }

            test "the rows grow with a long text" {
                example.Value
                |> ParenteralOverviewPdf.toMigraDoc
                |> tablesOf
                |> List.last
                |> rulesOf
                |> Expect.equal "the rows of the orders" [ RowHeightRule.AtLeast ]
            }
        ]
