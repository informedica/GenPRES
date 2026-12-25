namespace ServerApi


/// Maps the resource files and their uploads to the contract.
module ResourceFileMapper =

    open System
    open System.Globalization
    open Informedica.GenPRES.Shared.Api
    open ResourceUpload


    /// Maps the kind to the contract.
    let toSharedKind kind =
        match kind with
        | FileKind.Rules -> ResourceFileKind.Rules
        | FileKind.Localization -> ResourceFileKind.Localization
        | FileKind.Help -> ResourceFileKind.Help
        | FileKind.Products -> ResourceFileKind.Products
        | FileKind.Substances -> ResourceFileKind.Substances
        | FileKind.DoseRules -> ResourceFileKind.DoseRules
        | FileKind.Groups -> ResourceFileKind.Groups


    /// Maps the kind of the contract back.
    let fromSharedKind kind =
        match kind with
        | ResourceFileKind.Rules -> FileKind.Rules
        | ResourceFileKind.Localization -> FileKind.Localization
        | ResourceFileKind.Help -> FileKind.Help
        | ResourceFileKind.Products -> FileKind.Products
        | ResourceFileKind.Substances -> FileKind.Substances
        | ResourceFileKind.DoseRules -> FileKind.DoseRules
        | ResourceFileKind.Groups -> FileKind.Groups


    /// Maps an uploaded file to the contract. The function localTime converts the time from UTC to the time zone of
    /// the hospital.
    let toSharedUpload localTime (file: StoredFile) : UploadedFile =
        let uploadedAt: DateTime = file.StoredAt |> localTime

        {
            SizeBytes = file.SizeBytes
            UploadedAt = uploadedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
        }


    /// Maps a resource file with its uploads to the contract, with the times converted by localTime.
    let toShared localTime (file: FileStatus) : ResourceFile =
        {
            Kind = file.Kind |> toSharedKind
            FileName = file.FileName
            Uploaded = file.Uploaded |> Option.map (toSharedUpload localTime)
            Use =
                match file.Use with
                | FileUse.InUse -> ResourceFileUse.InUse
                | FileUse.AfterReload -> ResourceFileUse.AfterReload
                | FileUse.AfterRestart -> ResourceFileUse.AfterRestart
            Pending =
                file.Pending
                |> Option.map (
                    function
                    | PendingChange.Replace upload -> upload |> toSharedUpload localTime |> PendingFile.Replace
                    | PendingChange.Restore -> PendingFile.Restore
                )
            Original =
                match file.Original with
                | OriginalFile.Available -> ResourceFileOriginal.Available
                | OriginalFile.Missing -> ResourceFileOriginal.Missing
        }
