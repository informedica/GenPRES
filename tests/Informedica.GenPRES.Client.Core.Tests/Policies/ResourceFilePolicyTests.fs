module Informedica.GenPRES.Client.Core.Tests.Policies.ResourceFilePolicyTests

open Informedica.GenPRES.Client.Core.Policies
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Api


/// Resource files of a production server without uploads.
let production =
    [|
        ResourceFileKind.Rules, "rules.xlsx"
        ResourceFileKind.Products, "product.cache"
        ResourceFileKind.DoseRules, "rule.cache"
    |]
    |> Array.map (fun (kind, name) ->
        {
            Kind = kind
            FileName = name
            Uploaded = None
            Use = ResourceFileUse.InUse
            Pending = None
            Original = ResourceFileOriginal.Available
        }
    )


[<Tests>]
let tests =
    testList
        "ResourceFilePolicy"
        [
            for name, expected in
                [
                    "GenPRES export.XLSX", Some ResourceFileKind.Rules
                    "product (1).cache", Some ResourceFileKind.Products
                    "Rule.cache", Some ResourceFileKind.DoseRules
                    "product.demo", None
                    "other.cache", None
                    "rules", None
                ] do
                test $"in production %s{name} matches %A{expected}" {
                    production
                    |> ResourceFilePolicy.tryMatch name
                    |> Option.map _.Kind
                    |> Expect.equal "the kind" expected
                }
        ]
