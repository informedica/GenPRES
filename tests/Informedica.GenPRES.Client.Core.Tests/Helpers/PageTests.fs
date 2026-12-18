module Informedica.GenPRES.Client.Core.Tests.Helpers.PageTests

open Informedica.GenPRES.Client.Core.Helpers
open Expecto
open Expecto.Flip
open Microsoft.FSharp.Reflection


[<Tests>]
let tests =
    testList
        "Page"
        [
            test "all holds every page exactly once" {
                let cases =
                    FSharpType.GetUnionCases typeof<Page.Page>
                    |> Array.map (fun c -> FSharpValue.MakeUnion(c, [||]) :?> Page.Page)
                    |> Array.sort
                    |> Array.toList

                Page.all |> List.sort |> Expect.equal "every page once" cases
            }
        ]
