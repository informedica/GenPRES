/// The storage of the uploaded resource files, in a temporary directory.
module Informedica.GenPRES.Server.Tests.ResourceUploadTests

open System
open System.IO
open System.Text
open Expecto
open Expecto.Flip
open Informedica.Utils.Lib
open Informedica.ZIndex.Lib
open ResourceUpload


/// A test that runs with the path of a new directory for the uploads, which does not exist yet. The directory is
/// deleted afterwards.
let testInDir name run =
    testTask name {
        let dir = Path.Combine(Path.GetTempPath(), $"genpres-upload-%s{Guid.NewGuid().ToString()}")

        try
            do! run dir
        finally
            if Directory.Exists dir then
                Directory.Delete(dir, true)
    }


/// Accepts every file without a warning.
let accept _ _ : Result<string list, string> = Ok []


/// Uploads the text as a file of this kind.
let store dir check kind (text: string) =
    task {
        use content = new MemoryStream(Encoding.UTF8.GetBytes text)
        return! ResourceUpload.storeIn dir true check kind content
    }


/// Every kind has an original file.
let available _ = OriginalFile.Available


/// Returns the listed file of this kind.
let find dir loadedRules kind =
    ResourceUpload.listIn dir true available loadedRules
    |> Array.find (fun file -> file.Kind = kind)


/// A stream that fails when it is read, like the body of an upload that breaks off.
let brokenStream () =
    let content = new MemoryStream()
    content.Dispose()
    content


[<Tests>]
let tests =
    testList
        "ResourceUpload"
        [
            test "every kind is found by its key" {
                FileKind.all
                |> List.map (FileKind.key >> FileKind.ofKey)
                |> Expect.equal "round trip" (FileKind.all |> List.map Some)
            }

            test "an unknown key gives no kind" { "other" |> FileKind.ofKey |> Expect.isNone "no kind" }

            for isDemo in [ true; false ] do
                for kind in FileKind.all |> List.filter FileKind.isCache do
                    test
                        $"only the original %s{kind |> FileKind.fileName isDemo} is found when no other cache file exists" {
                        let exists (path: string) = Path.GetFileName path = (kind |> FileKind.fileName isDemo)

                        FileKind.all
                        |> List.filter FileKind.isCache
                        |> List.filter (ResourceUpload.originalOf exists isDemo >> (=) OriginalFile.Available)
                        |> Expect.equal "one original" [ kind ]
                    }

            test "a file that is not a cache file always has an original" {
                FileKind.all
                |> List.filter (ResourceUpload.originalOf (fun _ -> false) false >> (=) OriginalFile.Available)
                |> Expect.equal "the other files" [ FileKind.Rules; FileKind.Localization; FileKind.Help ]
            }

            testInDir
                "without uploads every resource file is the original file"
                (fun dir ->
                    task {
                        let files = ResourceUpload.listIn dir true available None

                        files
                        |> Array.map _.Kind
                        |> Array.toList
                        |> Expect.equal "all kinds" FileKind.all

                        files
                        |> Array.forall (fun file ->
                            file.Uploaded.IsNone && file.Pending.IsNone && file.Use = FileUse.InUse
                        )
                        |> Expect.isTrue "no upload"
                    }
                )

            testInDir
                "the list says which files have no original"
                (fun dir ->
                    task {
                        let original kind =
                            if FileKind.isCache kind then
                                OriginalFile.Missing
                            else
                                OriginalFile.Available

                        ResourceUpload.listIn dir false original None
                        |> Array.filter (fun file -> file.Original = OriginalFile.Missing)
                        |> Array.map _.FileName
                        |> Expect.equal
                            "the four cache files"
                            [| "product.cache"; "substance.cache"; "rule.cache"; "group.cache" |]
                    }
                )

            testInDir
                "an uploaded localization is in use at once and a restore removes it"
                (fun dir ->
                    task {
                        let! result = store dir accept FileKind.Localization "Term"
                        result |> Expect.isOk "stored"

                        let file = FileKind.Localization |> find dir None
                        file.Uploaded |> Option.map _.SizeBytes |> Expect.equal "in use" (Some 4L)

                        file.Uploaded
                        |> Option.map _.StoredAt.Kind
                        |> Expect.equal "the time is in UTC" (Some DateTimeKind.Utc)

                        file.Pending |> Expect.isNone "nothing waits"

                        FileKind.Localization |> ResourceUpload.restoreIn dir true
                        (FileKind.Localization |> find dir None).Uploaded |> Expect.isNone "removed"
                    }
                )

            testInDir
                "a restore without uploads changes nothing"
                (fun dir ->
                    task {
                        for kind in FileKind.all do
                            kind |> ResourceUpload.restoreIn dir true

                        Directory.Exists dir |> Expect.isFalse "no directory"
                    }
                )

            testInDir
                "the rules wait for a reload after an upload and after a restore"
                (fun dir ->
                    task {
                        let ruleUse loaded = (FileKind.Rules |> find dir loaded).Use

                        ruleUse None |> Expect.equal "the original is loaded" FileUse.InUse

                        let! result = store dir (fun _ _ -> Ok [ "hidden" ]) FileKind.Rules "workbook"
                        let expected: Result<string list, string> = Ok [ "hidden" ]
                        result |> Expect.equal "the warnings" expected
                        ruleUse None |> Expect.equal "the upload waits" FileUse.AfterReload

                        let loaded = (FileKind.Rules |> find dir None).Uploaded
                        ruleUse loaded |> Expect.equal "the upload is loaded" FileUse.InUse

                        FileKind.Rules |> ResourceUpload.restoreIn dir true
                        ruleUse loaded |> Expect.equal "the original waits" FileUse.AfterReload
                    }
                )

            testInDir
                "an uploaded cache file that waits makes the rules wait for the restart"
                (fun dir ->
                    task {
                        let waits () = ResourceUpload.waitsForRestartIn dir true
                        waits () |> Expect.isFalse "nothing waits"

                        let! _ = store dir accept FileKind.Rules "workbook"
                        let! _ = store dir accept FileKind.Groups "[]"
                        waits () |> Expect.isTrue "the groups wait"

                        (FileKind.Rules |> find dir None).Use
                        |> Expect.equal "the rules wait" FileUse.AfterRestart

                        ResourceUpload.applyPendingIn dir
                        waits () |> Expect.isFalse "after the start"

                        FileKind.Groups |> ResourceUpload.restoreIn dir true
                        waits () |> Expect.isFalse "a restore that waits does not refuse a reload"
                    }
                )

            testTask "a reload is refused and does not run while a file waits" {
                let mutable reloads = 0

                let reload () =
                    reloads <- reloads + 1
                    async { return Ok() }

                let! refused = ResourceUpload.reloadUnlessWaiting (fun () -> true) reload ()
                refused |> Expect.isError "refused"
                reloads |> Expect.equal "not run" 0

                let! reloaded = ResourceUpload.reloadUnlessWaiting (fun () -> false) reload ()
                reloaded |> Expect.isOk "reloaded"
                reloads |> Expect.equal "run" 1
            }

            testInDir
                "a refused file leaves the upload in use and no temporary file"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Help "first"
                        let! result = store dir (fun _ _ -> Error "wrong") FileKind.Help "second"
                        let expected: Result<string list, string> = Error "wrong"
                        result |> Expect.equal "the reason" expected

                        Path.Combine(dir, "help.json")
                        |> File.ReadAllText
                        |> Expect.equal "the first upload" "first"

                        Directory.GetFiles dir |> Array.length |> Expect.equal "one file" 1
                    }
                )

            testInDir
                "an upload that breaks off leaves the upload in use and no temporary file"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Help "first"

                        let! failed =
                            task {
                                try
                                    let! _ = ResourceUpload.storeIn dir true accept FileKind.Help (brokenStream ())
                                    return false
                                with :? ObjectDisposedException ->
                                    return true
                            }

                        failed |> Expect.isTrue "the error reaches the caller"

                        Path.Combine(dir, "help.json")
                        |> File.ReadAllText
                        |> Expect.equal "the first upload" "first"

                        Directory.GetFiles dir |> Array.length |> Expect.equal "one file" 1
                    }
                )

            testInDir
                "a cache file is replaced and removed only at the start"
                (fun dir ->
                    task {
                        let products () = FileKind.Products |> find dir None

                        let! _ = store dir accept FileKind.Products "[]"
                        let waiting = products ()
                        waiting.Uploaded |> Expect.isNone "not in use yet"

                        match waiting.Pending with
                        | Some(PendingChange.Replace file) -> file.SizeBytes |> Expect.equal "the size" 2L
                        | pending -> failtest $"expected a waiting file, got %A{pending}"

                        ResourceUpload.applyPendingIn dir
                        let active = products ()
                        active.Uploaded |> Expect.isSome "in use"
                        active.Pending |> Expect.isNone "nothing waits"

                        FileKind.Products |> ResourceUpload.restoreIn dir true
                        let restoring = products ()
                        restoring.Uploaded |> Expect.isSome "still in use"
                        restoring.Pending
                        |> Expect.equal "the restore waits" (Some PendingChange.Restore)

                        ResourceUpload.applyPendingIn dir
                        let restored = products ()
                        restored.Uploaded |> Expect.isNone "removed"
                        restored.Pending |> Expect.isNone "applied"
                    }
                )

            testInDir
                "the start deletes the temporary files, with and without a pending directory"
                (fun dir ->
                    task {
                        Directory.CreateDirectory dir |> ignore
                        let temp = Path.Combine(dir, "upload.tmp")

                        File.WriteAllText(temp, "")
                        ResourceUpload.applyPendingIn dir
                        File.Exists temp |> Expect.isFalse "deleted without a pending directory"

                        let! _ = store dir accept FileKind.Groups "[]"
                        File.WriteAllText(temp, "")
                        ResourceUpload.applyPendingIn dir
                        File.Exists temp |> Expect.isFalse "deleted with a pending directory"

                        ResourceUpload.activeIn dir true
                        |> Expect.equal "the cache file is in use" [ "group.demo" ]
                    }
                )

            testInDir
                "an upload is found by its kind, except a cache file"
                (fun dir ->
                    task {
                        FileKind.all
                        |> List.choose (ResourceUpload.tryFindIn dir)
                        |> Expect.isEmpty "no uploads"

                        Directory.CreateDirectory dir |> ignore

                        for kind in FileKind.all do
                            File.WriteAllText(Path.Combine(dir, kind |> FileKind.fileName false), "")

                        FileKind.all
                        |> List.choose (ResourceUpload.tryFindIn dir)
                        |> List.map Path.GetFileName
                        |> Expect.equal "the uploads" [ "rules.xlsx"; "localization.tsv"; "help.json" ]
                    }
                )

            testInDir
                "a restore removes a cache file that waits and leaves the cache file in use"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Groups "[1]"
                        ResourceUpload.applyPendingIn dir
                        let! _ = store dir accept FileKind.Groups "[2]"
                        FileKind.Groups |> ResourceUpload.restoreIn dir true

                        let file = FileKind.Groups |> find dir None
                        file.Pending |> Expect.isNone "removed"

                        Path.Combine(dir, "group.demo")
                        |> File.ReadAllText
                        |> Expect.equal "the first file is in use" "[1]"
                    }
                )

            testInDir
                "a new cache file replaces a restore that waits"
                (fun dir ->
                    task {
                        let! _ = store dir accept FileKind.Groups "[1]"
                        ResourceUpload.applyPendingIn dir
                        FileKind.Groups |> ResourceUpload.restoreIn dir true
                        let! _ = store dir accept FileKind.Groups "[2]"

                        ResourceUpload.pendingDirIn dir
                        |> Directory.GetFiles
                        |> Array.map Path.GetFileName
                        |> Expect.equal "only the new file waits" [| "group.demo" |]

                        ResourceUpload.applyPendingIn dir

                        Path.Combine(dir, "group.demo")
                        |> File.ReadAllText
                        |> Expect.equal "the new file is in use" "[2]"
                    }
                )

            testInDir
                "the readers find the stored rules and cache files"
                (fun dir ->
                    task {
                        for kind in FileKind.all do
                            let! _ = store dir accept kind "[]"
                            ()

                        ResourceUpload.applyPendingIn dir

                        Workbook.Source.UrlId "sheet-id"
                        |> FilePath.uploadedRulesIn dir
                        |> Expect.equal "the rules" (Workbook.Source.Path(Path.Combine(dir, "rules.xlsx")))

                        for cache, name in
                            [
                                FilePath.productCache, "product.demo"
                                FilePath.substanceCache, "substance.demo"
                                FilePath.ruleCache, "rule.demo"
                                FilePath.groupCache, "group.demo"
                            ] do
                            cache true
                            |> FilePath.uploadedIn dir
                            |> Expect.equal name (Path.Combine(dir, name))
                    }
                )

            for name, reason, expected in
                [
                    "a missing sheet",
                    "Failed to load sheet 'Routes' from the file '/data/upload/1.tmp'.\nNo sheet.",
                    "Failed to load sheet 'Routes' from the uploaded file.\nNo sheet."

                    "a file that is not a workbook",
                    "Not a workbook\nFile: /data/upload/1.tmp",
                    "Not a workbook\nFile: the uploaded file"

                    "a reason without a path", "The file has no records.", "The file has no records."
                ] do
                test $"withoutPath replaces only the path: %s{name}" {
                    reason
                    |> ResourceUpload.withoutPath "/data/upload/1.tmp"
                    |> Expect.equal "the reason" expected
                }
        ]
