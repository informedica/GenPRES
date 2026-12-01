namespace Informedica.Utils.Lib


/// Resolves the application root directory once and returns the root path and the paths of the data, cache, zindex,
/// logs and interactions directories.
///
/// The root is the directory that holds the data directory, so the development server, a published binary, the Docker
/// container and the test projects all use the same paths. The root is the first of: the directory named by the
/// GENPRES_ROOT environment variable, when that directory exists; the directory of a .env file, searched upward from
/// the current directory and then from the assembly location; the parent of a data/zindex directory, searched upward
/// from the assembly location and then from the current directory; else the current directory, with a warning.
///
/// The searches for the .env file and the data/zindex directory read the file system directly and do not need
/// Env.loadDotEnv to have run, so test projects and F# scripts find the same root without setup.
[<RequireQualifiedAccess>]
module AppPath =

    open System
    open System.IO

    open Informedica.Utils.Lib.BCL


    /// <summary>
    /// Name of the environment variable that, when set, forces the application
    /// root explicitly. It must point at the directory containing <c>data/</c>
    /// (for example <c>/app</c> in the Docker container).
    /// </summary>
    [<Literal>]
    let GENPRES_ROOT = "GENPRES_ROOT"


    /// <summary>True when <paramref name="dir"/> directly contains a <c>.env</c> file.</summary>
    /// <param name="dir">The directory to test.</param>
    /// <returns><c>true</c> if <c>dir/.env</c> exists.</returns>
    let hasEnv dir = File.Exists(Path.Combine(dir, ".env"))

    /// <summary>True when <paramref name="dir"/> contains a <c>data/zindex</c> sub-directory.</summary>
    /// <param name="dir">The directory to test.</param>
    /// <returns><c>true</c> if <c>dir/data/zindex</c> exists.</returns>
    let hasZindex dir = System.IO.Directory.Exists(Path.Combine(dir, "data", "zindex"))


    /// <summary>
    /// Resolve the application root from the three sources given explicitly.
    /// Pure: takes the <c>GENPRES_ROOT</c> value, the current directory, and the
    /// assembly base directory, so it can be exercised deterministically in
    /// tests. Returns <c>None</c> when every strategy fails; the caller decides
    /// the final fallback.
    /// </summary>
    /// <param name="genpresRoot">The <c>GENPRES_ROOT</c> override value, if any.</param>
    /// <param name="currentDir">The current working directory to search from.</param>
    /// <param name="assemblyBaseDir">The assembly base directory to search from.</param>
    /// <returns>The resolved root directory, or <c>None</c> if no strategy succeeds.</returns>
    let tryGetRootInternal genpresRoot currentDir assemblyBaseDir =
        let fromEnv =
            match genpresRoot with
            | Some v when v |> String.notEmpty && Directory.Exists v -> Some v
            | _ -> None

        fromEnv
        |> Option.orElseWith (fun () -> currentDir |> Directory.tryFindUpward hasEnv)
        |> Option.orElseWith (fun () -> assemblyBaseDir |> Directory.tryFindUpward hasEnv)
        |> Option.orElseWith (fun () -> assemblyBaseDir |> Directory.tryFindUpward hasZindex)
        |> Option.orElseWith (fun () -> currentDir |> Directory.tryFindUpward hasZindex)
        |> Option.map Path.GetFullPath


    /// <summary>
    /// Resolve the application root from the live environment, current
    /// directory, and assembly location. Falls back to the current directory
    /// (emitting a warning) when no strategy succeeds.
    /// </summary>
    let resolveRoot () =
        let genpresRoot =
            match Environment.GetEnvironmentVariable GENPRES_ROOT with
            | null
            | "" -> None
            | v -> Some v

        match tryGetRootInternal genpresRoot Environment.CurrentDirectory AppContext.BaseDirectory with
        | Some root -> root
        | None ->
            eprintfn "[AppPath] Warning: could not resolve application root; using CurrentDirectory"
            Environment.CurrentDirectory |> Path.GetFullPath


    /// <summary>
    /// Lazily resolved, memoized application root. Resolution is deferred so
    /// that any <c>Env.loadDotEnv()</c> setting <c>GENPRES_ROOT</c> runs first.
    /// </summary>
    let root = lazy (resolveRoot ())

    /// <summary>
    /// The resolved application root directory (the directory containing <c>data/</c>).
    /// </summary>
    let rootPath () = root.Value

    /// <summary>
    /// The <c>data/</c> directory under the application root.
    /// </summary>
    let dataDir () = Path.Combine(rootPath (), "data")

    /// <summary>
    /// The <c>data/cache/</c> directory.
    /// </summary>
    let cacheDir () = Path.Combine(dataDir (), "cache")

    /// <summary>
    /// The <c>data/zindex/</c> directory.
    /// </summary>
    let zindexDir () = Path.Combine(dataDir (), "zindex")

    /// <summary>
    /// The <c>data/logs/</c> directory.
    /// </summary>
    let logsDir () = Path.Combine(dataDir (), "logs")

    /// <summary>
    /// The <c>data/cache/interactions/</c> directory.
    /// </summary>
    let interactionsDir () = Path.Combine(cacheDir (), "interactions")
