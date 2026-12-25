/// The calls that list and restore the resource files, with the uploads in a temporary directory.
module Informedica.GenPRES.Server.Tests.ResourceFileCommandTests

open System.IO
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Api
open ResourceUpload
open ServerApi
open Informedica.GenPRES.Server.Tests.ResourceUploadTests


/// The calls over the uploads in dir, for a caller whose token isAdmin accepts. The original rules are loaded.
let apiIn dir isAdmin logRestored =
    ResourceFileCommand.api dir true isAdmin id (fun () -> None) logRestored


[<Tests>]
let tests =
    testList
        "ResourceFileCommand"
        [
            testInDir
                "a refused token lists and restores nothing"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Rules "workbook"
                        let logged = ResizeArray()
                        let api = apiIn dir (fun _ -> false) logged.Add
                        let! listed = api.listResourceFiles "token"
                        let! restored = api.restoreResourceFile ("token", ResourceFileKind.Rules)

                        listed |> Expect.equal "the listing" (Error [| "Invalid token" |])
                        restored |> Expect.equal "the restore" (Error [| "Invalid token" |])
                        logged |> Expect.isEmpty "nothing is logged"

                        Path.Combine(dir, "rules.xlsx")
                        |> File.Exists
                        |> Expect.isTrue "the upload is still there"
                    }
                )

            testInDir
                "an accepted token lists and restores an upload"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Rules "workbook"
                        let logged = ResizeArray()
                        let api = apiIn dir ((=) "token") logged.Add

                        match! api.listResourceFiles "token" with
                        | Error msgs -> failtest $"expected the files, got %A{msgs}"
                        | Ok files ->
                            let rules = files |> Array.find (fun file -> file.Kind = ResourceFileKind.Rules)

                            rules.Uploaded
                            |> Option.map _.SizeBytes
                            |> Expect.equal "the size of the upload" (Some 8L)

                            rules.Use |> Expect.equal "waits for a reload" ResourceFileUse.AfterReload

                        let! restored = api.restoreResourceFile ("token", ResourceFileKind.Rules)
                        restored |> Expect.equal "restored" (Ok())
                        logged |> Seq.toList |> Expect.equal "the restore is logged" [ FileKind.Rules ]

                        Path.Combine(dir, "rules.xlsx")
                        |> File.Exists
                        |> Expect.isFalse "the upload is removed"
                    }
                )

            testInDir
                "a restore that cannot be written returns an error"
                (fun dir ->
                    task {
                        Directory.CreateDirectory dir |> ignore
                        File.WriteAllText(Path.Combine(dir, "product.demo"), "[]")
                        // A file with the name of the pending directory, so the directory cannot be created.
                        File.WriteAllText(Path.Combine(dir, "pending"), "")

                        let logged = ResizeArray()
                        let api = apiIn dir (fun _ -> true) logged.Add
                        let! restored = api.restoreResourceFile ("token", ResourceFileKind.Products)

                        restored |> Expect.isError "the reason"
                        logged |> Expect.isEmpty "nothing is logged"
                    }
                )
        ]
