namespace Informedica.GenUnits.Lib

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib.Types

/// Converts an Operator to its symbol and holds the Count unit with the value 1.
module Core =

    /// Transforms an operator to a string
    let opToStr op =
        match op with
        | OpPer -> "/"
        | OpTimes -> "*"
        | OpPlus -> "+"
        | OpMinus -> "-"


    /// A 'count' unit with n = 1
    let count = 1N |> Times |> Count
