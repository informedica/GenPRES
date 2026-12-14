namespace Informedica.Utils.Lib


/// Lists the files of a directory, reads the lines of a file, writes or appends text to a file and tests whether a file
/// exists and can be read.
[<RequireQualifiedAccess>]
module File =

    open System
    open System.IO


    /// Returns a sequence of all files in the given directory
    let enumerate path = seq { for file in DirectoryInfo(path).EnumerateFiles() -> file }


    /// Reads all lines from the given file
    let readAllLines path = File.ReadAllLines(path)


    /// Reads all lines from the given file asynchronously
    let readAllLinesAsync path = async { return File.ReadAllLines(path) |> Array.toList }


    /// Writes the given text to the given file
    let writeTextToFile path (text: string) = File.WriteAllText(path, text)


    /// Appends the given text to the given file
    let appendTextToFile path (text: string) = File.AppendAllText(path, text)


    /// Returns true if the given file exists
    let exists path = File.Exists(path)


    /// Returns true when the file exists and can be opened for reading. File.Exists alone is true for a file without
    /// read access.
    let canRead path =
        try
            use _ = File.OpenRead path
            true
        with
        | :? IOException
        | :? UnauthorizedAccessException -> false
