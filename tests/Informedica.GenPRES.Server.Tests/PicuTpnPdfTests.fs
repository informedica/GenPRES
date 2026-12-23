/// The PDF of a PICU TPN letter. The orders are the cases of the GenORDER tests.
module Informedica.GenPRES.Server.Tests.PicuTpnPdfTests

open System.Text
open Expecto
open Expecto.Flip
open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.Tables
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib
open PharmacyDocumentTests
open PreparationProtocolPdfTests
open ParenteralOverviewPdfTests
open ServerApi


/// The letter of a patient of 10 kg on the PICU, with a TPN, lipids and an electrolyte and glucose solution.
let example =
    lazy
        (let doc =
            [
                LetterCases.tpn.Value
                LetterCases.lipids.Value
                LetterCases.electrolytes.Value
            ]
            |> LetterCases.create

         { doc with PatientData = { doc.PatientData with Department = Department.pediatricICU "PICU" } })


/// The letter with only lipids, on the form for the weight in kg.
let lipidsFor kg =
    match [ LetterCases.lipids.Value ] |> LetterCases.createFor (LetterCases.ofWeight kg) with
    | Ok doc -> doc
    | Error e -> failtest $"no letter: %A{e}"


/// Returns the texts of the rows of the table with the index, without the empty texts.
let printedTexts index doc =
    doc
    |> PicuTpnPdf.toMigraDoc
    |> rowsOf index
    |> List.map (textsOf >> List.filter (snd >> (<>) ""))


[<Tests>]
let picuTpnPdfTests =
    testList
        "PicuTpnPdf"
        [
            for kg in [ 5m; 10m; 20m; 40m; 60m ] do
                test $"the form for %M{kg} kg renders to a PDF of a single page with its title" {
                    let doc = lipidsFor kg
                    let pdf = doc |> PicuTpnPdf.render
                    pdf[..3] |> Encoding.ASCII.GetString |> Expect.equal "a PDF" "%PDF"

                    doc
                    |> PicuTpnPdf.toMigraDoc
                    |> PharmacyPdf.pageCount
                    |> Expect.equal "the pages" 1

                    doc
                    |> printedTexts 0
                    |> List.head
                    |> Expect.contains "the title" (3, PicuTpn.title doc.Form)
                }

            test "the header has the patient, the weight in kg, the department and the prescriber" {
                example.Value
                |> printedTexts 0
                |> Expect.equal
                    "the texts of the header"
                    [
                        [
                            0, "INFUUS AFSPRAKEN CENTRAAL VENEUZE CATHETERS"
                            3, "Patienten 7-15 kg: BAXA 2"
                        ]
                        [ 0, "D.D."; 1, "17 september 2026"; 3, "1234567" ]
                        [ 0, "Afdeling"; 1, "PICU"; 3, "Test, Baby" ]
                        [ 0, "Bed"; 1, "NEO 12"; 3, "10-09-2026" ]
                        [ 0, "Arts"; 1, "Dr. Test"; 3, "Gewicht: 10 kg" ]
                        [ (0, "Zoemer") ]
                    ]
            }

            test "the table has the captions, the two blocks with their advice and volumes, and the questions" {
                example.Value
                |> printedTexts 1
                |> Expect.equal
                    "the texts of the table"
                    [
                        [
                            0, "Pomp-snelh. ml/uur"
                            1, "advies"
                            2, "Dag 1"
                            3, "Dag 2"
                            4, "Dag 3 e.v."
                            5, "hoeveelheid in ml"
                            6, "Aantekeningen Apotheek"
                        ]
                        [ (1, "INTRAVENEUZE VOEDING") ]
                        [
                            0, "50 ml/uur"
                            1, "NaCl 3% (0,5 mmol/ml)"
                            2, "5 - 7 ml/kg"
                            3, "6 ml/kg"
                            4, "6 ml/kg"
                            5, "60 ml"
                        ]
                        [
                            1, "KCl 7,4 % (1 mmol/ml)"
                            2, "1 - 3 ml/kg"
                            3, "1,5 ml/kg"
                            4, "1,5 ml/kg"
                            5, "20 ml"
                        ]
                        [
                            1, "Samenstelling C"
                            2, "10 ml/kg"
                            3, "20 ml/kg"
                            4, "25 ml/kg"
                            5, "100 ml"
                        ]
                        [ 1, "glucose 10%"; 2, "65 - 80 ml/kg"; 5, "1\u202F020 ml" ]
                        [ 1, "glucose 20%"; 3, "50 - 65 ml/kg" ]
                        [ 1, "glucose 30%"; 4, "40 ml/kg" ]
                        []
                        []
                        [ 1, "Totaal:"; 5, "1\u202F200 ml" ]
                        [ 0, "3 ml/uur"; 1, "Intralipid 20%"; 5, "50 ml" ]
                        [ 1, "Vitintra Infant"; 5, "10 ml" ]
                        [ 1, "Soluvit N"; 5, "10 ml" ]
                        [ 1, "Totaal:"; 5, "70 ml" ]
                        [ (1, "ELECTROLYT/GLUCOSE MENGSEL") ]
                        [ 0, "2,5 ml/uur"; 1, "NaCl 3% (0,5 mmol/ml)" ]
                        [ (1, "KCl  (7,4%) (1 mmol/ml)") ]
                        [ 1, "CaCl2 3,3% (0,225 mmol/ml)"; 5, "5 ml" ]
                        [ 1, "MgCl2 10% (0,5 mmol/ml)"; 5, "5 ml" ]
                        [ 1, "glucose 10%"; 5, "50 ml" ]
                        []
                        [ 1, "Totaal:"; 5, "60 ml" ]
                        [ 1, "Heparinelijn ** 5 E / ml in 24 ml fysiologisch zout"; 5, "JA/NEE" ]
                        [ 1, "Fysiologisch zout opl. (med. lijn)"; 5, "24 ml/48 ml" ]
                        [ 1, "Extra voor toedieningssysteem"; 5, "JA/NEE" ]
                    ]
            }

            test "a block without an order has no rate and no volumes" {
                lipidsFor 10m
                |> printedTexts 1
                |> List.skip 2
                |> List.takeWhile (List.contains (0, "3 ml/uur") >> not)
                |> List.concat
                |> List.filter (fun (index, _) -> index = 0 || index = 5)
                |> Expect.isEmpty "the TPN is not ordered"
            }

            test "the total fluid intake is in whole mL, and has a dash per kg without a weight" {
                let intakeOf doc =
                    (doc |> PicuTpnPdf.toMigraDoc).LastSection.Elements
                    |> Seq.cast<obj>
                    |> Seq.pick (
                        function
                        | :? Paragraph as p -> Some(textOf p)
                        | _ -> None
                    )

                { example.Value with TotalVolume = 1330.5m }
                |> intakeOf
                |> Expect.equal "10 kg" "Tot. hoev. vocht: 133 ml/kg/24 uur =\t1\u202F331 ml/24 uur"

                { example.Value with PatientData = PatientData.unknown }
                |> intakeOf
                |> Expect.equal "no weight" "Tot. hoev. vocht: - ml/kg/24 uur =\t1\u202F330 ml/24 uur"
            }

            test "the title and the signature name the letter, the patient and the version" {
                let document = example.Value |> PicuTpnPdf.toMigraDoc
                document.Info.Title |> Expect.equal "the title" "TPN-brief 1234567"

                document
                |> documentLines
                |> Expect.contains "the signature" "Versie 1, getekend door Dr. Test op 17-09-2026 10:30"
            }

            test "a letter with a long advice for the lipids and an extra TPN row fits on a single page" {
                let part = example.Value.Nutrition.Head
                let long = PicuTpn.adviceOfDays (fun _ -> "max 1 ml/kg; max 15 ml")

                let withLongAdvice (part: PicuTpn.PicuPart) =
                    { part with Rows = part.Rows |> List.map (fun row -> { row with Advice = long }) }

                // The form BAXA 3 has a row more than BAXA 2.
                { example.Value with
                    Nutrition = [ { part with Rows = part.Rows @ [ part.Rows.Head ] } ]
                    Lipids = example.Value.Lipids |> List.map withLongAdvice
                }
                |> PicuTpnPdf.toMigraDoc
                |> PharmacyPdf.pageCount
                |> Expect.equal "the pages" 1
            }

            test "every page after the first has the patient and the captions of the columns at the top" {
                let document =
                    { example.Value with Electrolytes = List.replicate 3 example.Value.Electrolytes.Head }
                    |> PicuTpnPdf.toMigraDoc

                document |> PharmacyPdf.pageCount |> Expect.equal "the pages" 2

                document.LastSection.Headers.Primary
                |> headerTextsOf
                |> Expect.equal "the next pages" [ "GenPRES - Patient: Test, Baby - Nummer: 1234567" ]

                document
                |> rowsOf 1
                |> List.map _.HeadingFormat
                |> List.indexed
                |> List.filter snd
                |> Expect.equal "only the captions are repeated" [ (0, true) ]
            }

            test "the rows of a part, a title with its block, and the questions stay on the same page" {
                example.Value
                |> PicuTpnPdf.toMigraDoc
                |> rowsOf 1
                |> List.map _.KeepWith
                |> List.indexed
                |> List.filter (fun (_, below) -> below > 0)
                |> Expect.equal
                    "the index of the row and the number of rows it keeps"
                    [ 1, 1; 2, 8; 11, 3; 15, 1; 16, 6; 23, 2; 24, 1 ]
            }

            test "the rows grow with a long text" {
                example.Value
                |> PicuTpnPdf.toMigraDoc
                |> tablesOf
                |> List.last
                |> rulesOf
                |> Expect.equal "the rows of the letter" [ RowHeightRule.AtLeast ]
            }
        ]
