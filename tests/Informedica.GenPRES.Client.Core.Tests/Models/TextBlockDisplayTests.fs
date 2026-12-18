/// The text of text blocks without their emphasis.
module Informedica.GenPRES.Client.Core.Tests.Models.TextBlockDisplayTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Client.Core.Models


[<Tests>]
let tests =
    testList
        "TextBlockDisplay itemText and blockText"
        [
            test "an item is its text, whatever its emphasis" {
                [ Normal "a"; Bold "b"; Italic "c" ]
                |> List.map TextBlockDisplay.itemText
                |> Expect.equal "the texts" [ "a"; "b"; "c" ]
            }

            test "a block is its items joined, whatever its severity" {
                [
                    Valid [| Normal "dose "; Bold "10"; Italic " mg" |]
                    Alert [| Normal "dose "; Bold "10"; Italic " mg" |]
                ]
                |> List.map TextBlockDisplay.blockText
                |> Expect.equal "the joined text twice" [ "dose 10 mg"; "dose 10 mg" ]
            }

            test "an empty block is an empty text" {
                Warning [||] |> TextBlockDisplay.blockText |> Expect.equal "empty" ""
            }
        ]
