// Builds the rules workbook that the browser tests run on, Share/rules.xlsx, from the demo spreadsheet named by
// GENPRES_URL_ID in .env.example. The fixture keeps only the rules of the generics the tests need, so it stays small
// and changes only when this script runs again.
//
// Run from this folder after a change of the demo spreadsheet or of the list of generics below:
//   dotnet build ../../../src/Informedica.Utils.Lib
//   dotnet fsi RulesFixture.fsx

#r "../../../src/Informedica.Utils.Lib/bin/Debug/net10.0/Informedica.Utils.Lib.dll"

open System
open System.IO
open System.IO.Compression
open System.Security
open System.Text
open Informedica.Utils.Lib

module GoogleSheets = Workbook.GoogleSheets

Environment.CurrentDirectory <- __SOURCE_DIRECTORY__


/// The generics whose rules the fixture keeps, as named in any of the rule sheets. A test that needs another
/// medication adds its generic here and runs the script again.
let generics =
    [
        "paracetamol"
        "morfine"
        "amfotericine b liposomaal"
        "cotrimoxazol"
        "cotrimoxazol (sulfamethoxazol/trimethoprim)"
        "trimethoprim/sulfamethoxazol"
        "trimethoprim/sulfamethoxazole (tmp/smz)"
        "ataluren"
    ]


/// The sheets the server does not read; the fixture leaves them out.
let unusedSheets =
    set [ "AgeWeight"; "ParentMeds"; "EntFeeding"; "Equations"; "Variables"; "Thesaurus"; "Formulary_nutrients" ]


/// The sheets whose rows are kept by generic, with the columns that name a generic.
let byGeneric =
    Map.ofList
        [
            "DoseRules", [ "Generic" ]
            "SolutionRules", [ "Generic" ]
            "RenalRules", [ "Generic" ]
            "LinkRules", [ "Generic"; "MainGeneric" ]
            "Kinderformularium", [ "Generic" ]
            "Validated", [ "Generic" ]
            "Nutrition", [ "Generiek" ]
            "Products", [ "Generic" ]
            "Formulary", [ "Generic" ]
        ]


/// Returns a generic name in one spelling: lower case, a hyphen as a space, single spaces.
let normalize (s: string) =
    s.ToLowerInvariant().Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> String.concat " "


/// Returns the spreadsheet id of GENPRES_URL_ID in .env.example.
let urlId () =
    File.ReadAllLines "../../../.env.example"
    |> Array.pick (fun l -> if l.StartsWith "GENPRES_URL_ID=" then Some(l.Substring 15) else None)


/// Downloads the spreadsheet with the id as an xlsx workbook. Returns an error when the download fails.
let download id =
    id
    |> GoogleSheets.createWorkbookUrl
    |> GoogleSheets.downloadResult
    |> Async.RunSynchronously


/// Returns the cell getter of a column by its header, or None when the sheet has no such column.
let column name (rows: string[][]) =
    rows
    |> Array.tryHead
    |> Option.bind (Array.tryFindIndex ((=) name))
    |> Option.map (fun i -> fun (row: string[]) -> if i < row.Length then row[i] else "")


/// Returns the cell getter of a column the sheet must have; raises an exception that names the column and the
/// sheet when the sheet has no such column.
let requiredColumn name sheet (sheets: Map<string, string[][]>) =
    match column name sheets[sheet] with
    | Some get -> get
    | None -> invalidOp $"the sheet %s{sheet} has no column %s{name}"


/// Keeps the header and the rows for which keep is true.
let filterRows keep (rows: string[][]) =
    match rows with
    | [||] -> rows
    | _ -> Array.append [| rows[0] |] (rows[1..] |> Array.filter keep)


/// Returns the generics a sheet names in its generic columns, for the rows that pass keep.
let namedGenerics sheet keep (rows: string[][]) =
    byGeneric[sheet]
    |> List.choose (fun c -> column c rows)
    |> List.collect (fun get -> rows[1..] |> Array.filter keep |> Array.map (get >> normalize) |> Array.toList)
    |> List.filter ((<>) "")
    |> set


/// Whether a row names one of the kept generics in a generic column of its sheet.
let namesGeneric sheet (kept: Set<string>) (rows: string[][]) =
    let getters = byGeneric[sheet] |> List.choose (fun c -> column c rows)
    fun row -> getters |> List.exists (fun get -> kept.Contains(row |> get |> normalize))


/// Selects the rows of the fixture: the dose rules of the generics and of the indications the rule sets name, the
/// generics those dose rules and the link rules bring in, and every row of the other rule sheets that names a kept
/// generic or a kept GPK. Returns the selected sheets and the kept generics.
let select (sheets: Map<string, string[][]>) =
    let doseRules = sheets["DoseRules"]
    let indicationOf = sheets |> requiredColumn "Indication" "DoseRules"

    let ruleSetIndications =
        let get = sheets |> requiredColumn "Indication" "RuleSets"
        sheets["RuleSets"][1..] |> Array.map (get >> normalize) |> set

    let seed = generics |> List.map normalize |> set

    let isSelectedDoseRule kept row =
        namesGeneric "DoseRules" kept doseRules row
        || ruleSetIndications.Contains(row |> indicationOf |> normalize)

    // The dose rules of the rule sets and the link rules bring in more generics; repeat until none is added.
    let rec close kept =
        let fromDoseRules = namedGenerics "DoseRules" (isSelectedDoseRule kept) doseRules
        let links = sheets["LinkRules"]
        let fromLinks = namedGenerics "LinkRules" (namesGeneric "LinkRules" kept links) links
        let next = kept + fromDoseRules + fromLinks
        if next = kept then kept else close next

    let kept = close seed

    let products = sheets["Products"]
    let gpkOf = sheets |> requiredColumn "GPK" "Products"
    let keptProducts = products |> filterRows (namesGeneric "Products" kept products)
    let gpks = keptProducts[1..] |> Array.map gpkOf |> set
    let formularyGpk = sheets |> requiredColumn "GPKODE" "Formulary"

    sheets
    |> Map.filter (fun name _ -> not (unusedSheets.Contains name))
    |> Map.map (fun name rows ->
        match name with
        | "DoseRules" -> rows |> filterRows (isSelectedDoseRule kept)
        | "Products" -> keptProducts
        | "Formulary" -> rows |> filterRows (fun r -> gpks.Contains(formularyGpk r) || namesGeneric name kept rows r)
        | _ when byGeneric.ContainsKey name -> rows |> filterRows (namesGeneric name kept rows)
        | _ -> rows
    ),
    kept


/// Returns the column letters of a zero-based column index: 0 gives A, 27 gives AB.
let rec columnName i =
    if i < 26 then string (char (65 + i)) else columnName (i / 26 - 1) + columnName (i % 26)


/// Returns the worksheet xml of the rows, every non-empty cell as an inline text cell.
let sheetXml (rows: string[][]) =
    let sb = StringBuilder()

    sb.Append(
        """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>"""
    )
    |> ignore

    rows
    |> Array.iteri (fun r row ->
        sb.Append($"""<row r="%i{r + 1}">""") |> ignore

        row
        |> Array.iteri (fun c cell ->
            if cell <> "" then
                sb.Append(
                    $"""<c r="%s{columnName c}%i{r + 1}" t="inlineStr"><is><t xml:space="preserve">%s{SecurityElement.Escape cell}</t></is></c>"""
                )
                |> ignore
        )

        sb.Append "</row>" |> ignore
    )

    sb.Append("</sheetData></worksheet>").ToString()


/// Writes the sheets as an xlsx workbook of text cells only.
let write (path: string) (sheets: (string * string[][]) list) =
    use file = File.Create path
    use zip = new ZipArchive(file, ZipArchiveMode.Create)

    let add (name: string) (text: string) =
        let entry = zip.CreateEntry(name, CompressionLevel.SmallestSize)
        use w = new StreamWriter(entry.Open(), UTF8Encoding false)
        w.Write text

    let indexed = sheets |> List.mapi (fun i s -> i + 1, s)

    add
        "[Content_Types].xml"
        ("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>"""
         + (indexed
            |> List.map (fun (i, _) ->
                $"""<Override PartName="/xl/worksheets/sheet%i{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>"""
            )
            |> String.concat "")
         + "</Types>")

    add
        "_rels/.rels"
        """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>"""

    add
        "xl/workbook.xml"
        ("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>"""
         + (indexed
            |> List.map (fun (i, (name, _)) ->
                $"""<sheet name="%s{SecurityElement.Escape name}" sheetId="%i{i}" r:id="rId%i{i}"/>"""
            )
            |> String.concat "")
         + "</sheets></workbook>")

    add
        "xl/_rels/workbook.xml.rels"
        ("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">"""
         + (indexed
            |> List.map (fun (i, _) ->
                $"""<Relationship Id="rId%i{i}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet%i{i}.xml"/>"""
            )
            |> String.concat "")
         + "</Relationships>")

    for i, (_, rows) in indexed do
        add $"xl/worksheets/sheet%i{i}.xml" (sheetXml rows)


/// Downloads the demo spreadsheet, selects the rows of the fixture and writes Share/rules.xlsx, with a count of the
/// rows kept per sheet.
let run () =
    let sheets =
        match urlId () |> download |> Result.bind Xlsx.read with
        | Ok sheets -> sheets |> Map.map (fun _ s -> s.Rows)
        | Error e -> invalidOp e

    let selected, kept = select sheets
    let path = Path.GetFullPath "../Share/rules.xlsx"
    selected |> Map.toList |> write path

    printfn $"""generics kept: %s{kept |> String.concat "; "}"""

    for name, rows in selected |> Map.toList do
        printfn $"%-20s{name} %6i{rows.Length - 1} of %6i{sheets[name].Length - 1} rows"

    printfn $"wrote %s{path}, %i{FileInfo(path).Length / 1024L} KB"


run ()
