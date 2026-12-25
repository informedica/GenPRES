namespace Informedica.ZIndex.Lib


/// Returns the paths of the data directory, the G-Standaard files, the cache files and the uploaded files, returns the
/// source of the rules workbook, and tells whether the demo cache files are used.
module FilePath =

    open System
    open System.IO

    open Informedica.Utils.Lib


    /// Find the data directory by searching up from the given starting directory
    /// The data directory must contain a 'zindex' subfolder to be valid
    let findDataDir startDir =
        startDir
        // Only accept data directories that contain the zindex subfolder
        |> Directory.tryFindUpward (fun dir -> System.IO.Directory.Exists(Path.Combine(dir, "data", "zindex")))
        |> Option.map (fun dir -> Path.Combine(dir, "data"))


    /// Find the data directory by searching up from the given starting directory (internal for testing)
    let findDataDirInternal startDir = findDataDir startDir


    /// Get the base data path (internal for testing)
    /// Parameters allow injecting different directory sources for testing.
    /// NOTE: this helper is retained only for the existing FilePath unit tests
    /// (it is no longer used at runtime — runtime paths go through AppPath). Its
    /// relative "./data" fallback is intentionally left unchanged to preserve the
    /// existing test contract and must not be "unified" with AppPath's
    /// CurrentDirectory fallback without updating those tests.
    let getDataPathInternal currentDir assemblyPath =
        match findDataDir currentDir with
        | Some p -> p
        | None ->
            match findDataDir assemblyPath with
            | Some p -> p
            | None -> "./data"


    /// The base data directory, resolved by the unified AppPath resolver.
    ///
    /// A function, not a value: as a value this ran in this file's static constructor
    /// and forced AppPath's lazy root at whatever moment anything in FilePath was
    /// first touched — before an Env.loadDotEnv () could set GENPRES_ROOT, defeating
    /// the deferral documented at AppPath.fs. No cache is needed; AppPath.root is
    /// already lazy, so this is a Path.Combine and a concat.
    let data () = AppPath.dataDir () + "/"


    let GStandPath () = data () + "zindex/"


    /// The name of the cache directory under the data directory or the share.
    [<Literal>]
    let CacheDirName = "cache"


    /// The cache directory under a directory: dir/cache.
    let cacheDirIn dir = Path.Combine(dir, CacheDirName)


    /// The name of the environment variable that holds the directory of the share, from which the cache files and
    /// the rules workbook are read when it is set.
    [<Literal>]
    let GENPRES_SHARE = "GENPRES_SHARE"


    /// Returns the directory of the share from GENPRES_SHARE, trimmed, or None when the setting is absent or blank.
    let share () =
        Env.getItem GENPRES_SHARE
        |> Option.map _.Trim()
        |> Option.filter (String.IsNullOrWhiteSpace >> not)


    /// Returns the cache directory: cache under the share when GENPRES_SHARE is set and not blank, else data/cache.
    let cacheDir () = share () |> Option.defaultWith AppPath.dataDir |> cacheDirIn


    /// The name of the directory of the rules workbook under the share.
    [<Literal>]
    let RulesDirName = "rules"


    /// The name of the rules workbook file.
    [<Literal>]
    let RulesWorkbookFileName = "rules.xlsx"


    /// The rules workbook under the directory of a share: dir/rules/rules.xlsx.
    let rulesWorkbookIn dir = Path.Combine(dir, RulesDirName, RulesWorkbookFileName)


    /// Returns the source of the rules workbook: the workbook on the share when a share is given, else the
    /// spreadsheet of the url id, and None when neither is given.
    let rulesSource share urlId =
        match share, urlId with
        | Some share, _ -> share |> rulesWorkbookIn |> Workbook.Source.Path |> Some
        | None, Some urlId -> urlId |> Workbook.Source.UrlId |> Some
        | None, None -> None


    /// The directory of the uploaded resource files: data/upload.
    let uploadDir () = Path.Combine(AppPath.dataDir (), "upload")


    /// Returns the uploaded file with the name of path when there is one in dir, else path.
    let uploadedIn dir (path: string) =
        let uploaded = Path.Combine(dir, Path.GetFileName path)
        if File.Exists uploaded then uploaded else path


    /// Returns the uploaded file with the name of path when there is one, else path.
    let uploadedOr path = uploadedIn (uploadDir ()) path


    /// Returns the uploaded rules workbook when there is one in dir, else source.
    let uploadedRulesIn dir source =
        let uploaded = Path.Combine(dir, RulesWorkbookFileName)
        if File.Exists uploaded then
            Workbook.Source.Path uploaded
        else
            source


    /// Returns the uploaded rules workbook when there is one, else source.
    let uploadedRulesOr source = uploadedRulesIn (uploadDir ()) source


    /// Get the path to the Substance cache file
    let substanceCache useDemo =
        if not useDemo then
            Path.Combine(cacheDir (), "substance.cache")
        else
            Path.Combine(cacheDir (), "substance.demo")
        |> Path.GetFullPath


    /// Get the path to the Product cache file
    let productCache useDemo =
        if not useDemo then
            Path.Combine(cacheDir (), "product.cache")
        else
            Path.Combine(cacheDir (), "product.demo")
        |> Path.GetFullPath


    /// Get the path to the Rule cache file
    let ruleCache useDemo =
        if not useDemo then
            Path.Combine(cacheDir (), "rule.cache")
        else
            Path.Combine(cacheDir (), "rule.demo")
        |> Path.GetFullPath


    /// Get the path to the Group cache file
    let groupCache useDemo =
        if not useDemo then
            Path.Combine(cacheDir (), "group.cache")
        else
            Path.Combine(cacheDir (), "group.demo")
        |> Path.GetFullPath


    [<Literal>]
    let GENPRES_PROD = "GENPRES_PROD"


    /// Check whether the demo version of
    /// the cache files should be used.
    let useDemo () =
        Env.getItem GENPRES_PROD |> Option.map ((<>) "1") |> Option.defaultValue true
