// Builds a trace matrix from the SSRS requirement IDs in the issues of informedica/GenPRES: the IDs on a
// Requirement line, or, without such a line, the IDs anywhere in the text. Text in a fenced code block is left out.
// Each row is an SSRS requirement with the issues that name it and the pull requests that close those issues.
// Usage: dotnet fsi TraceMatrix.fsx [output.md]; the default output is trace-matrix.md next to the script.

open System.Diagnostics
open System.IO
open System.Text.Json
open System.Text.RegularExpressions


let query =
    """
query($endCursor: String) {
  search(query: "repo:informedica/GenPRES is:issue SSRS in:body", type: ISSUE, first: 100, after: $endCursor) {
    pageInfo { hasNextPage endCursor }
    nodes {
      ... on Issue {
        number title state body
        closedByPullRequestsReferences(first: 20, includeClosedPrs: true) { nodes { number state } }
      }
    }
  }
}"""


/// An issue with the requirement IDs it names and the pull requests that close it.
type TracedIssue =
    {
        Number: int
        Title: string
        State: string
        Requirements: string list
        /// True when an ID is named only in a sentence, not on a Requirement line.
        OnlyInProse: bool
        PullRequests: (int * string) list
    }


/// Runs the gh CLI with the arguments and returns its standard output; raises when gh fails.
let gh args =
    let psi = ProcessStartInfo("gh", RedirectStandardOutput = true, RedirectStandardError = true)
    args |> List.iter psi.ArgumentList.Add
    use p = Process.Start psi
    let out = p.StandardOutput.ReadToEnd()
    let err = p.StandardError.ReadToEnd()
    p.WaitForExit()

    if p.ExitCode <> 0 then
        invalidOp $"gh failed: %s{err}"

    out


/// Matches an SSRS requirement ID.
let idPattern = Regex @"SSRS_[A-Z0-9_]*[A-Z0-9]"
/// Matches a Requirement or Requirements line and captures the text after the colon.
let linePattern = Regex(@"^\s*Requirements?:\s*(.+)$", RegexOptions.Multiline)


/// Matches a fenced code block, opened with three or more backticks or tildes; an unclosed block runs to the end.
let codeBlockPattern =
    Regex(@"^[ \t]*(`{3,}|~{3,}).*?(^[ \t]*\1|\z)", RegexOptions.Multiline ||| RegexOptions.Singleline)


/// Removes the fenced code blocks from a text, so that a quoted example traces no issue to a requirement.
let withoutCodeBlocks text = codeBlockPattern.Replace(text, "")


/// Reads every issue that mentions SSRS, following the pages of the search.
let fetchIssues () =
    // --paginate --slurp returns a JSON array with one element per page.
    use doc = gh [ "api"; "graphql"; "--paginate"; "--slurp"; "-f"; $"query=%s{query}" ] |> JsonDocument.Parse

    let prop (name: string) (e: JsonElement) = e.GetProperty name

    let items (e: JsonElement) = e.EnumerateArray() |> Seq.toList

    doc.RootElement
    |> items
    |> List.collect (prop "data" >> prop "search" >> prop "nodes" >> items)
    // A search node that is not an issue comes back as an empty object.
    |> List.filter (fun n -> fst (n.TryGetProperty "number"))
    |> List.map (fun n ->
        let body = (prop "body" n).GetString() |> withoutCodeBlocks

        let onLine =
            [ for m in linePattern.Matches body do
                  for id in idPattern.Matches m.Groups[1].Value -> id.Value ]

        let anywhere = [ for id in idPattern.Matches body -> id.Value ]

        {
            Number = (prop "number" n).GetInt32()
            Title = (prop "title" n).GetString()
            State = (prop "state" n).GetString()
            Requirements = (if onLine.IsEmpty then anywhere else onLine) |> List.distinct
            OnlyInProse = onLine.IsEmpty && not anywhere.IsEmpty
            PullRequests =
                [ for pr in n |> prop "closedByPullRequestsReferences" |> prop "nodes" |> items ->
                      (prop "number" pr).GetInt32(), (prop "state" pr).GetString() ]
        })


/// Writes the matrix as markdown: one row per requirement, then the issues that need a Requirement line.
let toMarkdown issues =
    let issueRef i =
        let mark = if i.State = "CLOSED" then "✓" else "○"
        $"#%i{i.Number} %s{mark}"

    let prRef (n, state) =
        let mark =
            match state with
            | "MERGED" -> "✓"
            | "OPEN" -> "○"
            | _ -> "✗"

        $"#%i{n} %s{mark}"

    let traced = issues |> List.filter (fun i -> not i.Requirements.IsEmpty)

    let rows =
        issues
        |> List.collect (fun i -> i.Requirements |> List.map (fun r -> r, i))
        |> List.groupBy fst
        |> List.sortBy fst
        |> List.map (fun (req, pairs) ->
            let iss = pairs |> List.map snd |> List.sortBy _.Number
            let prs = iss |> List.collect _.PullRequests |> List.distinct |> List.sortBy fst
            let allClosed = iss |> List.forall (fun i -> i.State = "CLOSED")
            let status = if allClosed then "done" else "open"

            let issueText = iss |> List.map issueRef |> String.concat ", "
            let prText = prs |> List.map prRef |> String.concat ", "
            $"| %s{req} | %s{status} | %s{issueText} | %s{prText} |")

    let prose =
        issues
        |> List.filter _.OnlyInProse
        |> List.map (fun i -> $"- #%i{i.Number} %s{i.Title}")

    [
        "# Trace matrix: SSRS requirements to issues and pull requests"
        ""
        $"Issues: %i{traced.Length}. Requirements: %i{rows.Length}. ✓ closed or merged, ○ open, ✗ closed unmerged."
        ""
        "| Requirement | Status | Issues | Pull requests |"
        "|---|---|---|---|"
        yield! rows
        if not prose.IsEmpty then
            ""
            "## Issues that name a requirement only in a sentence"
            ""
            yield! prose
    ]
    |> String.concat "\n"


/// True when the script is run itself, false when TraceMatrixTests.fsx loads it; only a run writes the trace matrix.
let isEntry =
    fsi.CommandLineArgs
    |> Array.tryHead
    |> Option.map (fun a -> Path.GetFileName a = Path.GetFileName __SOURCE_FILE__)
    |> Option.defaultValue false

if isEntry then
    let output =
        fsi.CommandLineArgs
        |> Array.tryItem 1
        |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "trace-matrix.md"))

    let markdown = fetchIssues () |> toMarkdown
    File.WriteAllText(output, markdown)
    printfn $"Wrote %s{output}"
