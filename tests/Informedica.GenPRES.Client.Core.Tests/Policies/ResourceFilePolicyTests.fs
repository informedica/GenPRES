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


let upload =
    {
        SizeBytes = 1L
        UploadedAt = "2026-12-25 10:00"
    }


/// A page that a proxy sends in place of the answer of the server.
let html = "<html><head><title>Error</title></head></html>"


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

            for name, status, text, expected in
                [
                    "a stored file", 204, "", Ok [||]
                    "a stored file with two warnings", 200, "one\ntwo", Ok [| "one"; "two" |]
                    "a refused file", 422, "No dose rules.", Error [| "No dose rules." |]
                    "a refusal without a reason", 429, "", Error [| "HTTP status 429" |]
                    "a broken connection",
                    0,
                    "",
                    Error
                        [|
                            "The connection failed. The server cannot be reached, or the upload was broken off."
                        |]
                    "a file too large for a proxy",
                    413,
                    html,
                    Error
                        [|
                            "The file is too large for a proxy in front of the server (HTTP status 413)."
                        |]
                    "a file too large for the server",
                    413,
                    "Request body too large.",
                    Error [| "Request body too large." |]
                    "an error page of a proxy",
                    502,
                    $"\r\n%s{html}",
                    Error [| "The answer does not come from the server (HTTP status 502)." |]
                    "a login page of a proxy",
                    200,
                    html,
                    Error [| "The answer does not come from the server (HTTP status 200)." |]
                ] do
                test $"uploadResult reads the answer to %s{name}" {
                    text
                    |> ResourceFilePolicy.uploadResult status
                    |> Expect.equal "the warnings or the reason" expected
                }

            for name, uploaded, pending, expected in
                [
                    "the original file", None, None, false
                    "an upload in use", Some upload, None, true
                    "a first upload that waits for the restart", None, Some(PendingFile.Replace upload), true
                    "a second upload that waits for the restart", Some upload, Some(PendingFile.Replace upload), true
                    "an upload that the restart removes", Some upload, Some PendingFile.Restore, false
                ] do
                test $"%s{name} gives canRestore %b{expected}" {
                    {
                        Kind = ResourceFileKind.Products
                        FileName = "product.cache"
                        Uploaded = uploaded
                        Use = ResourceFileUse.InUse
                        Pending = pending
                        Original = ResourceFileOriginal.Available
                    }
                    |> ResourceFilePolicy.canRestore
                    |> Expect.equal "canRestore" expected
                }
        ]
