namespace Informedica.GenOrder.Lib


/// Holds the text format of a minimum and maximum.
module Utils =


    /// Formats a minimum and maximum as text, with the given labels for an inclusive or exclusive minimum and maximum.
    module MinMax =

        /// Formats a MinMax as text, with the given labels for an inclusive or exclusive minimum and maximum.
        let toString = Informedica.GenForm.Lib.Utils.MinMax.toString


/// Holds the functions for an Id and for the Name of a solver variable.
[<AutoOpen>]
module WrappedString =

    open Informedica.Utils.Lib.BCL


    /// Creates an Id from a string and returns the string of an Id.
    module Id =

        /// Creates an Id from a string.
        let create s = s |> Id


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
