/// The PDF of a preparation protocol and the fonts it is written with. The orders are the cases of the GenORDER tests.
module Informedica.GenPRES.Server.Tests.PreparationProtocolPdfTests

open System
open System.IO
open System.Text
open Expecto
open Expecto.Flip
open MigraDoc.DocumentObjectModel
open MigraDoc.DocumentObjectModel.IO
open MigraDoc.DocumentObjectModel.Shapes
open MigraDoc.DocumentObjectModel.Tables
open PdfSharp.Drawing
open PdfSharp.Fonts
open PdfSharp.Pdf.IO
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenCore.Lib.Patients
open Informedica.GenOrder.Lib
open PharmacyDocumentTests
open ServerApi


/// Makes the preparation protocol of a case for a patient of 2,5 kg.
let documentOf case =
    match [ ProtocolCases.scenarioOf case ] |> ProtocolCases.create with
    | Ok [| doc |] -> { doc with PatientData = doc.PatientData |> SamplePatients.withWeightInKg 2.5m }
    | other -> failtest $"expected one protocol, got %A{other}"


/// Returns the lines of the MigraDoc text of a document. A text in a cell is a line of its own.
let documentLines (document: Document) =
    (document |> DdlWriter.WriteToString).Split '\n'
    |> Array.map _.Trim()
    |> Array.toList


/// Returns the lines of the MigraDoc text of a preparation protocol.
let linesOf doc = doc |> PreparationProtocolPdf.toMigraDoc |> documentLines


/// Returns the lines that are one of the texts, in the order they are printed.
let onlyTexts texts lines = lines |> List.filter (fun line -> texts |> List.contains line)


/// Returns the volumes of the composition block: the whole mL and the hundredths before each unit ml.
let volumesOf doc =
    doc
    |> linesOf
    |> List.filter (fun line -> line = "ml" || (line <> "" && line |> Seq.forall Char.IsDigit))
    |> List.windowed 3
    |> List.choose (
        function
        | [ whole; hundredths; "ml" ] -> Some(whole, hundredths)
        | _ -> None
    )


/// The alprostadil protocol for a patient of 2,5 kg.
let alprostadil = lazy (documentOf ProtocolCases.cases.Head)


/// Returns the table of the syringe labels on the first page.
let labelTableOf (document: Document) =
    document.LastSection.Elements
    |> Seq.cast<obj>
    |> Seq.pick (
        function
        | :? TextFrame as frame -> Some(frame.Elements[0] :?> Table)
        | _ -> None
    )


/// Returns the paragraph with the name and the number on the label that starts at the column with the index.
let nameOf start (labels: Table) = labels.Rows[1].Cells[start].Elements[0] :?> Paragraph


/// Returns the font size in points of the name on the label that starts at the column with the index.
let nameSizeOf start labels = (labels |> nameOf start).Format.Font.Size.Point


/// Reads the title and the content of each page of a PDF. Fails when the bytes are not a PDF.
let readPdf (content: byte[]) =
    use stream = new MemoryStream(content)
    use document = PdfReader.Open(stream, PdfDocumentOpenMode.Import)

    document.Info.Title,
    [
        for i in 0 .. document.PageCount - 1 do
            document.Pages[i].Contents.CreateSingleContent().Stream.UnfilteredValue
    ]


[<Tests>]
let protocolPdfTests =
    testList
        "PreparationProtocolPdf"
        [
            for case in ProtocolCases.cases do
                test $"%s{case.Generic} with %s{case.DoseText} renders to a PDF" {
                    let pdf = case |> documentOf |> PreparationProtocolPdf.render
                    pdf[..3] |> Encoding.ASCII.GetString |> Expect.equal "a PDF" "%PDF"
                }

                test $"%s{case.Generic} with %s{case.DoseText} prints the product, diluent and total volume" {
                    case
                    |> documentOf
                    |> volumesOf
                    |> Expect.equal
                        "product, diluent, total"
                        ([ case.ProductVolume; case.DiluentVolume; decimal case.Volume ]
                         |> List.map PharmacyLayout.splitVolume)
                }

            test "alprostadil prints the rate, the dose, the diluent, the advice and the preparation" {
                let texts =
                    [
                        "0,5 ml/uur"
                        "13,9 nanog/kg/min"
                        "glucose 10%"
                        "12,5 - 15,3 nanog/kg/min"
                        "Aantal spuiten: 1"
                        "WERK ASEPTISCH IN EEN VAN DE LAF-KASTEN met achtergrond klasse D"
                        "LINE CLEARANCE UITGEVOERD? JA/NEE"
                        @"•\tab Trek de benodigde hoeveelheid alprostadil 0,5 mg/ml op in een passende injectiespuit."
                        @"•\tab Vul aan met glucose 10% tot de aangevraagde hoeveelheid in een injectiespuit van 50 ml."
                        @"•\tab Etiketteer de injectiespuit(en)."
                    ]

                alprostadil.Value
                |> linesOf
                |> onlyTexts texts
                |> Expect.equal "each text once, in the order of the page" texts
            }

            test "alprostadil prints the header and the products" {
                let texts =
                    [
                        "datum:"
                        "17-sep-2026"
                        "bed:"
                        "NEO 12"
                        "patient:"
                        "Test, Baby"
                        "naam arts:"
                        "Dr. Test"
                        "tijd:"
                        "17:50:44"
                        "nummer:"
                        "1234567"
                        "Product: ALPROSTADIL 0,5MG/ML INFOPL CONC"
                        "Oplosmiddel: GLUCOSE 10% INFVLST"
                    ]

                alprostadil.Value
                |> linesOf
                // The header and the products are above the number of syringes.
                |> List.takeWhile (fun line -> line.StartsWith "Aantal spuiten" |> not)
                |> onlyTexts texts
                |> Expect.equal "each value after its caption" texts
            }

            test "alprostadil prints three labels next to each other" {
                // Each row of a label, with its texts from left to right.
                let rows =
                    [
                        [ "17-9-2026"; "NEO 12" ]
                        [ "Test, Baby 1234567" ]
                        [ "alprostadil 0,1 mg" ]
                        [ "in 24 ml glucose 10%" ]
                        [ "0,5 ml/uur = 13,9 nanog/kg/min" ]
                        [ "Exp: 18-09-26 17:50" ]
                    ]

                alprostadil.Value
                |> linesOf
                // The substance is also printed in the composition block, above the labels.
                |> List.skipWhile ((<>) "17-9-2026")
                |> onlyTexts (rows |> List.concat)
                |> Expect.equal "each row three times" (rows |> List.collect (List.replicate 3 >> List.concat))

                let labels = alprostadil.Value |> PreparationProtocolPdf.toMigraDoc |> labelTableOf

                [ 0; 6; 12 ]
                |> List.map (fun start -> ((labels |> nameOf start).Elements[0] :?> Text).Content)
                |> Expect.equal "the name at the start of each label" (List.replicate 3 "Test, Baby 1234567")
            }

            // A page has room for 6 labels, and 2 labels are spare.
            for syringes, pages in [ (1, 1); (4, 1); (5, 2); (10, 2); (11, 3) ] do
                test $"%i{syringes} syringes give %i{syringes + 2} labels on %i{pages} pages" {
                    let doc = { alprostadil.Value with Syringes = syringes }

                    doc
                    |> linesOf
                    |> List.filter _.StartsWith("Exp:")
                    |> List.length
                    |> Expect.equal "the labels" (syringes + 2)

                    doc
                    |> PreparationProtocolPdf.render
                    |> readPdf
                    |> snd
                    |> Expect.hasLength "the pages" pages
                }

            test "protocols rendered at the same time have the same pages" {
                let pages = async { return alprostadil.Value |> PreparationProtocolPdf.render |> readPdf |> snd }

                pages
                |> List.replicate 50
                |> Async.Parallel
                |> Async.RunSynchronously
                |> Array.distinct
                |> Expect.hasLength "the different results" 1
            }

            test "the product strength is printed per 1 ml in the unit of the product" {
                let strength = [ "500"; "microg = 1 ml" ]

                { ProtocolCases.cases.Head with
                    Strength =
                        500N
                        |> ValueUnit.singleWithUnit (Units.Mass.microGram |> ValueUnit.per ProtocolCases.mL)
                }
                |> documentOf
                |> linesOf
                |> onlyTexts strength
                |> Expect.equal "500 microg = 1 ml, with a quantity in mg" strength
            }

            test "the weight is printed in whole gram" {
                alprostadil.Value |> linesOf |> Expect.contains "the weight" "2500 gram"
            }

            test "the weight is written with the given function, and is empty without a weight" {
                let data = PatientData.unknown |> SamplePatients.withWeightInKg 2.5m

                data
                |> PharmacyLayout.weightText WeightValue.toStringGram
                |> Expect.equal "gram" "2500 gram"
                data
                |> PharmacyLayout.weightText WeightValue.toStringKg
                |> Expect.equal "kg" "2,5 kg"

                PatientData.unknown
                |> PharmacyLayout.weightText WeightValue.toStringKg
                |> Expect.equal "no weight" ""
            }

            for volume, expected in
                [
                    (0.2m, ("0", "20"))
                    (1.05m, ("1", "05"))
                    (23.8m, ("23", "80"))
                    (24m, ("24", "00"))
                ] do
                test $"a volume of %M{volume} mL is split in whole mL and hundredths" {
                    volume |> PharmacyLayout.splitVolume |> Expect.equal "the two parts" expected
                }
        ]


/// Returns the alprostadil protocol with a preparation text of the number of steps, each two lines long in the normal
/// font size.
let withSteps count =
    let step i =
        $"• Stap %i{i}: trek de benodigde hoeveelheid alprostadil 0,5 mg/ml op in een passende injectiespuit "
        + "en meng dit goed door de spuit te zwenken."

    { alprostadil.Value with PreparationText = List.init count step |> String.concat "\n" }


/// Returns the tables of the last section of a document, in the order they are printed.
let tablesOf (document: Document) =
    document.LastSection.Elements
    |> Seq.cast<obj>
    |> Seq.choose (
        function
        | :? Table as table -> Some table
        | _ -> None
    )
    |> Seq.toList


/// Returns the different height rules of the rows of a table.
let rulesOf (table: Table) =
    table.Rows
    |> Seq.cast<Row>
    |> Seq.map _.HeightRule
    |> Seq.distinct
    |> Seq.toList


[<Tests>]
let longTextTests =
    testList
        "PreparationProtocolPdf long texts"
        [
            test "the rows of the page grow with a long text, the rows of the labels do not" {
                let document = alprostadil.Value |> PreparationProtocolPdf.toMigraDoc

                document
                |> tablesOf
                |> List.map rulesOf
                |> Expect.equal "header, composition and products" (List.replicate 3 [ RowHeightRule.AtLeast ])

                document
                |> labelTableOf
                |> rulesOf
                |> Expect.equal "the label rows" [ RowHeightRule.Exactly ]
            }

            for name in
                [
                    "Test, Baby"
                    "van den Berg-Hendriks van der Meulen, Anna Sophie Maria Elisabeth"
                ] do
                test $"the name %s{name} fits with the number on a single line of each label" {
                    let labels =
                        { alprostadil.Value with Identity.Name = name }
                        |> PreparationProtocolPdf.toMigraDoc
                        |> labelTableOf

                    for start in [ 0; 6; 12 ] do
                        let columns =
                            PreparationProtocolPdf.columns
                            |> Array.skip start
                            |> Array.truncate 6
                            |> Array.sum
                        // The cells lose 0,5 mm on both sides.
                        let width = (PharmacyLayout.mm (columns - 1.0)).Point

                        let nameWidth =
                            $"%s{name} 1234567"
                            |> PharmacyPdf.textWidth XFontStyleEx.Bold (labels |> nameSizeOf start)

                        Expect.isLessThan $"the label at column %i{start}" (nameWidth, width)
                }

            test "a short name keeps the normal font size on the labels" {
                let labels = alprostadil.Value |> PreparationProtocolPdf.toMigraDoc |> labelTableOf

                [ 0; 6; 12 ]
                |> List.map (fun start -> Math.Round(labels |> nameSizeOf start, 2))
                |> Expect.equal "7,7 points" [ 7.7; 7.7; 7.7 ]
            }

            test "the preparation text of the print keeps its font size" {
                alprostadil.Value
                |> PreparationProtocolPdf.textSizeOf
                |> Expect.equal "9,3 points" 9.3
            }

            for count, textSize in [ (16, 9.3); (20, 7.2); (25, 7.2) ] do
                test $"a preparation text of %i{count} long steps ends above the labels on a single page" {
                    let doc = withSteps count
                    doc
                    |> PreparationProtocolPdf.textSizeOf
                    |> Expect.equal "the font size" textSize

                    // The labels start at 222 mm on a page of 297 mm.
                    let margin =
                        (doc |> PreparationProtocolPdf.toMigraDoc).LastSection.PageSetup.BottomMargin.Millimeter
                    Expect.isGreaterThanOrEqual "the space for the labels" (margin, 75.0)

                    doc
                    |> PreparationProtocolPdf.textSizeOf
                    |> PreparationProtocolPdf.withoutLabels doc
                    |> PharmacyPdf.pageCount
                    |> Expect.equal "the text" 1

                    doc
                    |> PreparationProtocolPdf.toMigraDoc
                    |> PharmacyPdf.pageCount
                    |> Expect.equal "the text and the labels" 1
                }

            test "a text that is too long in the smallest font size continues on a next page" {
                let doc = withSteps 80
                doc |> PreparationProtocolPdf.textSizeOf |> Expect.equal "the smallest size" 5.0

                doc
                |> PreparationProtocolPdf.toMigraDoc
                |> PharmacyPdf.pageCount
                |> Expect.equal "the pages" 2
            }
        ]


[<Tests>]
let fontResolverTests =
    let resolver = EmbeddedFontResolver() :> IFontResolver

    testList
        "EmbeddedFontResolver"
        [
            for family, isBold, isItalic, face in
                [
                    ("Liberation Sans", false, false, "LiberationSans-Regular")
                    ("Liberation Sans", true, false, "LiberationSans-Bold")
                    ("Liberation Sans", false, true, "LiberationSans-Italic")
                    ("Liberation Sans", true, true, "LiberationSans-BoldItalic")
                    ("Arial", false, false, "LiberationSans-Regular")
                    ("Liberation Mono", false, false, "LiberationMono-Regular")
                    ("Liberation Mono", true, false, "LiberationMono-Bold")
                    ("Liberation Mono", false, true, "LiberationMono-Regular")
                    ("Liberation Mono", true, true, "LiberationMono-Bold")
                    ("Courier New", false, false, "LiberationMono-Regular")
                    ("Courier New", true, false, "LiberationMono-Bold")
                ] do
                test $"%s{family}, bold %b{isBold}, italic %b{isItalic} gets the embedded font %s{face}" {
                    resolver.ResolveTypeface(family, isBold, isItalic).FaceName
                    |> Expect.equal "the face" face

                    // A TrueType file starts with the version 1.0.
                    (resolver.GetFont face)[..3]
                    |> Expect.equal "a TrueType font" [| 0uy; 1uy; 0uy; 0uy |]
                }
        ]


/// Every warning that can be on one protocol, in the order they are printed.
let allWarnings =
    [
        ProtocolWarning.DoseTooHigh
        ProtocolWarning.ConcentrationOutsideLimits
        ProtocolWarning.NotRecalculated
        ProtocolWarning.RulesNoLongerApply
        ProtocolWarning.NotPreparable
    ]


/// Returns the paragraph with the number of syringes.
let syringesParagraph (document: Document) =
    document.LastSection.Elements
    |> Seq.cast<obj>
    |> Seq.pick (
        function
        | :? Paragraph as p when
            p.Elements
            |> Seq.cast<obj>
            |> Seq.exists (
                function
                | :? Text as text -> text.Content.StartsWith "Aantal spuiten"
                | _ -> false
            )
            ->
            Some p
        | _ -> None
    )


/// Returns the texts of a paragraph that are printed in red.
let redTextsOf (p: Paragraph) =
    p.Elements
    |> Seq.cast<obj>
    |> Seq.choose (
        function
        | :? FormattedText as text when text.Font.Color = Colors.Red ->
            text.Elements
            |> Seq.cast<obj>
            |> Seq.map (
                function
                | :? Text as t -> t.Content
                | :? Character -> " "
                | other -> failtest $"unexpected %A{other}"
            )
            |> String.concat ""
            |> Some
        | _ -> None
    )
    |> Seq.toList


[<Tests>]
let warningPdfTests =
    testList
        "PreparationProtocolPdf warnings"
        [
            test "the warnings are printed in red bold next to the number of syringes" {
                let p =
                    { alprostadil.Value with Warnings = allWarnings }
                    |> PreparationProtocolPdf.toMigraDoc
                    |> syringesParagraph

                p.Format.Font.Bold |> Expect.isTrue "bold"

                p
                |> redTextsOf
                |> Expect.equal
                    "the texts"
                    [
                        "N.B. Te hoge dosering!"
                        "N.B. Onjuiste concentratie!"
                        "N.B. Niet berekend op de huidige patiëntgegevens!"
                        "N.B. De regels gelden niet meer voor deze order!"
                        "N.B. Niet te bereiden met de deelbaarheid van het product!"
                    ]
            }

            for warning, text in
                [
                    ProtocolWarning.DoseTooHigh, "N.B. Te hoge dosering!"
                    ProtocolWarning.DoseTooLow, "N.B. Afwijkende dosering!"
                    ProtocolWarning.ConcentrationOutsideLimits, "N.B. Onjuiste concentratie!"
                    ProtocolWarning.NotRecalculated, "N.B. Niet berekend op de huidige patiëntgegevens!"
                    ProtocolWarning.RulesNoLongerApply, "N.B. De regels gelden niet meer voor deze order!"
                    ProtocolWarning.NotPreparable, "N.B. Niet te bereiden met de deelbaarheid van het product!"
                ] do
                test $"the text of %A{warning}" {
                    warning |> PreparationProtocolPdf.warningText |> Expect.equal "the text" text
                }

            test "a protocol without warnings prints nothing in red" {
                alprostadil.Value
                |> PreparationProtocolPdf.toMigraDoc
                |> syringesParagraph
                |> redTextsOf
                |> Expect.equal "nothing" []
            }

            test "a protocol with a long preparation text and every warning stays on a single page" {
                { withSteps 16 with Warnings = allWarnings }
                |> PreparationProtocolPdf.render
                |> readPdf
                |> snd
                |> List.length
                |> Expect.equal "pages" 1
            }
        ]
