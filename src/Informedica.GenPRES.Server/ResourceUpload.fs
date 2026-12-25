/// Stores the resource files that an admin uploads, lists them and removes them. An uploaded file goes before the
/// original file, and the original file is never changed.
module ResourceUpload

open System
open System.IO
open System.Security.Cryptography
open Informedica.Utils.Lib
open Informedica.Utils.Lib.BCL
open Informedica.ZIndex.Lib


/// The resource files an admin can upload.
[<RequireQualifiedAccess>]
type FileKind =
    /// The rules workbook, an xlsx export of the spreadsheet.
    | Rules
    /// The localization, a tsv export of the Localization sheet.
    | Localization
    /// The help settings per location.
    | Help
    /// The G-Standaard cache file of the products.
    | Products
    /// The G-Standaard cache file of the substances.
    | Substances
    /// The G-Standaard cache file of the dose rules.
    | DoseRules
    /// The G-Standaard cache file of the ATC groups.
    | Groups


/// The size and the time of an uploaded file.
type StoredFile =
    {
        SizeBytes: int64
        /// The time of the upload in UTC.
        StoredAt: DateTime
    }


/// A change of a cache file that the server applies at its next start.
[<RequireQualifiedAccess>]
type PendingChange =
    /// The uploaded file replaces the file in use.
    | Replace of StoredFile
    /// The uploaded file in use is removed, so the original file is used again.
    | Restore


/// Whether the server has loaded the file that it uses for a resource.
[<RequireQualifiedAccess>]
type FileUse =
    /// The file is in use.
    | InUse
    /// The file is used after a reload of the resources. Until then the server uses the file it loaded before.
    | AfterReload
    /// The file is used after a restart, because a reload is refused while an uploaded cache file waits for the
    /// restart.
    | AfterRestart


/// Whether the server has an original file for a resource.
[<RequireQualifiedAccess>]
type OriginalFile =
    /// The original file exists, or the resource is not a cache file.
    | Available
    /// The cache file does not exist.
    | Missing


/// A resource file with its uploads.
type FileStatus =
    {
        Kind: FileKind
        /// The name under which the server stores the file.
        FileName: string
        /// The active upload; None when the server reads the original file.
        Uploaded: StoredFile option
        /// Whether the active upload, or the original file without an upload, is loaded.
        Use: FileUse
        /// The change that waits for the next start of the server.
        Pending: PendingChange option
        /// Whether there is an original file to use without an upload.
        Original: OriginalFile
    }


/// Lists the kinds of resource files and gives their keys and file names.
module FileKind =

    /// All kinds, in the order in which they are listed.
    let all =
        [
            FileKind.Rules
            FileKind.Localization
            FileKind.Help
            FileKind.Products
            FileKind.Substances
            FileKind.DoseRules
            FileKind.Groups
        ]


    /// Whether the kind is a G-Standaard cache file. The server reads a cache file once, so an upload is used from the
    /// next start.
    let isCache kind =
        match kind with
        | FileKind.Rules
        | FileKind.Localization
        | FileKind.Help -> false
        | FileKind.Products
        | FileKind.Substances
        | FileKind.DoseRules
        | FileKind.Groups -> true


    /// The key of the kind in the url of an upload, which is also the start of its file name.
    let key kind =
        match kind with
        | FileKind.Rules -> "rules"
        | FileKind.Localization -> "localization"
        | FileKind.Help -> "help"
        | FileKind.Products -> "product"
        | FileKind.Substances -> "substance"
        | FileKind.DoseRules -> "rule"
        | FileKind.Groups -> "group"


    /// Returns the kind with the key, or None for an unknown key.
    let ofKey k = all |> List.tryFind (key >> (=) k)


    /// The name under which the server stores the file, in demo mode or in production.
    let fileName isDemo kind =
        let extension =
            match kind with
            | FileKind.Rules -> "xlsx"
            | FileKind.Localization -> "tsv"
            | FileKind.Help -> "json"
            | _ when isDemo -> "demo"
            | _ -> "cache"

        $"%s{key kind}.%s{extension}"


/// The extension of the marker file that says that the uploaded file is removed at the next start.
let restoreExtension = ".restore"


/// The extension of the file that holds an upload until the upload is checked.
let tempExtension = ".tmp"


/// The directory of the changes that wait for the next start, under the directory of the uploads.
let pendingDirIn dir = Path.Combine(dir, "pending")


/// Returns the size and the time of the file at path, or None when there is no file.
let tryStoredFile path =
    let info = FileInfo path

    if info.Exists then
        Some
            {
                SizeBytes = info.Length
                StoredAt = info.LastWriteTimeUtc
            }
    else
        None


/// Returns the path of the uploaded file of this kind under dir, or None without an upload. Returns None for a
/// cache file.
let tryFindIn dir kind =
    let path = Path.Combine(dir, kind |> FileKind.fileName false)

    if not (FileKind.isCache kind) && File.Exists path then
        Some path
    else
        None


/// Returns the names of the uploaded files under dir that the server uses.
let activeIn dir isDemo =
    FileKind.all
    |> List.map (FileKind.fileName isDemo)
    |> List.filter (fun name -> Path.Combine(dir, name) |> File.Exists)


/// Returns the SHA-256 hash of the content of the file at path, as hexadecimal text.
let sha256 path =
    use content = File.OpenRead path
    content |> SHA256.HashData |> Convert.ToHexStringLower


/// Returns whether the server has an original file of this kind. Only a cache file is looked up, with the function
/// exists, which returns whether there is a file at a path.
let originalOf exists isDemo kind =
    let ofCache path =
        if exists path then
            OriginalFile.Available
        else
            OriginalFile.Missing

    match kind with
    | FileKind.Rules
    | FileKind.Localization
    | FileKind.Help -> OriginalFile.Available
    | FileKind.Products -> FilePath.productCache isDemo |> ofCache
    | FileKind.Substances -> FilePath.substanceCache isDemo |> ofCache
    | FileKind.DoseRules -> FilePath.ruleCache isDemo |> ofCache
    | FileKind.Groups -> FilePath.groupCache isDemo |> ofCache


/// Whether an uploaded cache file under dir waits for the next start.
let waitsForRestartIn dir isDemo =
    FileKind.all
    |> List.filter FileKind.isCache
    |> List.exists (fun kind -> Path.Combine(pendingDirIn dir, kind |> FileKind.fileName isDemo) |> File.Exists)


/// Runs the reload of the resources. Returns an error without a reload while an uploaded cache file waits for the next
/// start, so the loaded resources stay in use.
let reloadUnlessWaiting isWaiting reload () =
    async {
        if isWaiting () then
            return
                Error
                    [|
                        "Restart the server first: the uploaded G-Standaard files are not in use yet."
                    |]
        else
            return! reload ()
    }


/// Lists the resource files with the uploads under dir. The function original returns whether a kind has an original
/// file. The value loadedRules is the uploaded workbook at the last load of the resources, or None when the original
/// was loaded. The rules wait for a reload or a restart when their upload differs from loadedRules.
let listIn dir isDemo original loadedRules =
    let afterLoad =
        if waitsForRestartIn dir isDemo then
            FileUse.AfterRestart
        else
            FileUse.AfterReload

    FileKind.all
    |> List.map (fun kind ->
        let name = kind |> FileKind.fileName isDemo
        let pending = Path.Combine(pendingDirIn dir, name)
        let uploaded = Path.Combine(dir, name) |> tryStoredFile

        {
            Kind = kind
            FileName = name
            Uploaded = uploaded
            Use =
                match kind with
                | FileKind.Rules when uploaded <> loadedRules -> afterLoad
                | _ -> FileUse.InUse
            Pending =
                match tryStoredFile pending with
                | Some file -> Some(PendingChange.Replace file)
                | None when File.Exists(pending + restoreExtension) -> Some PendingChange.Restore
                | None -> None
            Original = original kind
        }
    )
    |> List.toArray


/// Puts the checked file at path in place of the upload of this kind. A cache file waits in the pending directory for
/// the next start, because a running server has already read part of the cache files.
let activateIn dir isDemo kind path =
    let name = kind |> FileKind.fileName isDemo

    if FileKind.isCache kind then
        let pending = Path.Combine(pendingDirIn dir, name)
        Directory.CreateDirectory(pendingDirIn dir) |> ignore
        // The marker goes first. A marker next to a new upload could remove that upload at the next start.
        File.Delete(pending + restoreExtension)
        File.Move(path, pending, true)
    else
        File.Move(path, Path.Combine(dir, name), true)


/// Removes the upload of this kind. A cache file that waits for the next start is removed at once. A cache file in use
/// is removed at the next start.
let restoreIn dir isDemo kind =
    let name = kind |> FileKind.fileName isDemo
    let active = Path.Combine(dir, name)
    let pending = Path.Combine(pendingDirIn dir, name)

    if File.Exists pending then
        File.Delete pending
    elif File.Exists active then
        if FileKind.isCache kind then
            Directory.CreateDirectory(pendingDirIn dir) |> ignore
            File.WriteAllText(pending + restoreExtension, "")
        else
            File.Delete active


/// Applies the changes that wait under dir: replaces and removes the uploaded cache files. Deletes the temporary files
/// that stay behind when the server stops during an upload. Call it at the start, before a cache file is read.
let applyPendingIn dir =
    if Directory.Exists dir then
        Directory.GetFiles(dir, $"*%s{tempExtension}") |> Array.iter File.Delete

    if Directory.Exists(pendingDirIn dir) then
        for path in Directory.GetFiles(pendingDirIn dir) do
            if Path.GetExtension path = restoreExtension then
                File.Delete(Path.Combine(dir, Path.GetFileNameWithoutExtension path))
                File.Delete path
            else
                File.Move(path, Path.Combine(dir, Path.GetFileName path), true)


/// Replaces the path of an uploaded file in the reason why the file is refused. The path is that of a temporary file on
/// the server, which the admin does not know.
let withoutPath path reason =
    reason
    |> String.replace $"the %s{Workbook.Source.Path path |> Workbook.sourceText}" "the uploaded file"
    |> String.replace path "the uploaded file"


/// Writes content to a new temporary file under dir, checks the file and activates it. Returns the result of the check.
/// A file that is refused or an upload that breaks off changes nothing, and the temporary file is removed.
let storeIn dir isDemo check kind (content: Stream) =
    task {
        Directory.CreateDirectory dir |> ignore
        // A new name for each upload, because the workbook cache remembers a workbook by its path.
        let temp = Path.Combine(dir, $"%s{Guid.NewGuid().ToString()}%s{tempExtension}")

        try
            do!
                task {
                    use file = File.Create temp
                    do! content.CopyToAsync file
                }

            return
                temp
                |> check kind
                |> Result.map (fun warnings ->
                    temp |> activateIn dir isDemo kind
                    warnings
                )
        finally
            File.Delete temp
    }
