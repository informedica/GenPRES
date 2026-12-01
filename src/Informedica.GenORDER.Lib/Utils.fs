namespace Informedica.GenOrder.Lib


/// Holds the name of the spreadsheet environment variable, the reader of a spreadsheet sheet and the text format of a
/// minimum and maximum.
module Utils =


    open Informedica.Utils.Lib.Web


    /// Holds the name of the environment variable GENPRES_URL_ID, which selects the Google spreadsheet.
    module Constants =

        [<Literal>]
        let GENPRES_URL_ID = "GENPRES_URL_ID"


    /// Reads the rows of a sheet of the Google spreadsheet that the environment variable GENPRES_URL_ID names. Returns
    /// an empty array when the download fails and raises an InvalidOperationException when GENPRES_URL_ID is not set.
    module Web =

        open Informedica.Utils.Lib


        /// <summary>Reads a sheet of the Google spreadsheet that GENPRES_URL_ID names.</summary>
        /// <returns>The rows as string arrays, or an empty array when the download fails.</returns>
        /// <exception cref="System.InvalidOperationException">When GENPRES_URL_ID is not set.</exception>
        let getDataFromGenPres sheet =
            Env.loadDotEnv () |> ignore

            Env.getItem Constants.GENPRES_URL_ID
            |> Option.defaultWith (fun () -> invalidOp $"{Constants.GENPRES_URL_ID} not set")
            |> fun urlId -> GoogleSheets.getRowsFromSheetSync urlId sheet
            |> Result.defaultValue [||]


    /// Formats a minimum and maximum as text, with the given labels for an inclusive or exclusive minimum and maximum.
    module MinMax =

        /// Formats a MinMax as text, with the given labels for an inclusive or exclusive minimum and maximum.
        let toString = Informedica.GenForm.Lib.Utils.MinMax.toString


/// Holds the functions for an Id and for the Name of a solver variable.
[<AutoOpen>]
module WrappedString =

    open Informedica.Utils.Lib.BCL


    /// Creates an Id from a string, applies a function to the string of an Id and returns the string of an Id.
    module Id =

        /// Creates an Id from a string.
        let create s = s |> Id


        /// Applies a function to the string of an Id and returns the result as an Id.
        let lift f = fun (Id s) -> s |> f |> create


        /// Returns the string of an Id.
        let toString (Id s) = s


    /// Creates the Name of a solver variable from strings joined with dots, adds a string to a Name and splits a Name
    /// into its parts.
    module Name =

        open Informedica.GenSolver.Lib

        module Name = Variable.Name


        [<Literal>]
        let concatWith = "."

        [<Literal>]
        let addWith = "_"


        /// Creates a Name from a list of strings, joined with a dot between square brackets.
        /// Raises a NameException when the name is not valid.
        let create ns =
            try
                $"[{ns |> String.concat concatWith}]" |> Name.createExc
            with e ->
                raise e

        /// Returns the string of a Name.
        let toString = Name.toString


        /// Creates a Name from a string. Raises a NameException when the name is not valid.
        let fromString = Name.createExc


        /// Splits a Name into its parts: the square brackets removed, split at every dot and underscore.
        let toStringList =
            Name.toString
            >> (String.replace "[" "")
            >> (String.replace "]" "")
            >> (String.replace addWith concatWith)
            >> (String.split concatWith)


        /// Adds a string to a Name after an underscore. Raises a NameException when the name is not valid.
        let add s n =
            try
                $"{n |> toString}{addWith}%s{s}" |> Name.createExc
            with e ->
                raise e
