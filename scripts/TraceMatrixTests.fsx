// Tests of the requirement lines in scripts/TraceMatrix.fsx: an ID inside a fenced code block traces no issue
// to a requirement, and an ID on a Requirement line outside a code block does.
//
// Run: dotnet fsi scripts/TraceMatrixTests.fsx

#I __SOURCE_DIRECTORY__
#r "nuget: Expecto, 10.2.3"

#load "TraceMatrix.fsx"

open TraceMatrix
open Expecto
open Expecto.Flip


/// Returns the IDs on the Requirement lines of a text, with the code blocks left out.
let ids text =
    let text = withoutCodeBlocks text

    [ for m in linePattern.Matches text do
          for id in idPattern.Matches m.Groups[1].Value -> id.Value ]


let tests =
    testList "withoutCodeBlocks" [
        test "an ID in a backtick block traces nothing" {
            "Text\n```\nRequirement: SSRS_A_001\n```\nMore" |> ids |> Expect.isEmpty "no IDs"
        }

        test "an ID in a tilde block traces nothing" {
            "~~~text\nRequirement: SSRS_A_001\n~~~\n" |> ids |> Expect.isEmpty "no IDs"
        }

        test "an unclosed block runs to the end of the text" {
            "```\nRequirement: SSRS_A_001\n" |> ids |> Expect.isEmpty "no IDs"
        }

        test "a Requirement line outside a block still traces" {
            "```\nRequirement: SSRS_A_001\n```\n\nRequirement: SSRS_B_002"
            |> ids
            |> Expect.equal "only the line outside the block" [ "SSRS_B_002" ]
        }

        test "a Requirement line between two blocks still traces" {
            "```\nx\n```\nRequirement: SSRS_B_002\n```\nRequirement: SSRS_C_003\n```"
            |> ids
            |> Expect.equal "only the line between the blocks" [ "SSRS_B_002" ]
        }

        test "an ID in inline code on a Requirement line still traces" {
            "Requirement: `SSRS_B_002`" |> ids |> Expect.equal "the inline ID" [ "SSRS_B_002" ]
        }

        test "an indented fence opens and closes a block" {
            "  ```\nRequirement: SSRS_A_001\n  ```\nRequirement: SSRS_B_002"
            |> ids
            |> Expect.equal "only the line outside the block" [ "SSRS_B_002" ]
        }

        test "a block with Windows line ends traces nothing" {
            "```\r\nRequirement: SSRS_A_001\r\n```\r\nRequirement: SSRS_B_002\r\n"
            |> ids
            |> Expect.equal "only the line outside the block" [ "SSRS_B_002" ]
        }
    ]


runTestsWithCLIArgs [] [||] tests |> exit
