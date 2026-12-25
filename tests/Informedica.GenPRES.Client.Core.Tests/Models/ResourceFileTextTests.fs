module Informedica.GenPRES.Client.Core.Tests.Models.ResourceFileTextTests

open Informedica.GenPRES.Client.Core.Models
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Api


let kinds =
    [
        ResourceFileKind.Rules
        ResourceFileKind.Localization
        ResourceFileKind.Help
        ResourceFileKind.Products
        ResourceFileKind.Substances
        ResourceFileKind.DoseRules
        ResourceFileKind.Groups
    ]


[<Tests>]
let tests =
    testList
        "ResourceFileText"
        [
            test "every resource file has its own English name" {
                kinds
                |> List.map (ResourceFileText.term >> ResourceFileText.english)
                |> Expect.equal
                    "the names"
                    [
                        "Rules"
                        "Localization"
                        "Help settings"
                        "G-Standaard products"
                        "G-Standaard substances"
                        "G-Standaard dose rules"
                        "G-Standaard ATC groups"
                    ]
            }
        ]
