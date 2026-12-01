namespace Informedica.GenCore.Lib


/// Maps the valid result of a Validus validator with a function, and holds the date validators.
module Validus =

    open System
    open Validus


    let map f validator = fun s x -> validator s x |> Result.map f


    let mapOpt f validator = fun s x -> validator s x |> Result.map (Option.map f)


    /// Holds a validator for a year, month and day forming a real calendar date, and a validator for a date not after
    /// today.
    module Validators =

        open Microsoft.FSharp.Core

        let dateValidator =
            let msg = sprintf "pleas provide a valid date %s"

            let rule (y: int<year>, m: int<month>, d: int<day>) =
                let y = y |> int
                let m = m |> int
                let d = d |> int

                try
                    DateTime(y, m, d) |> ignore
                    true
                with _ ->
                    false

            Validator.create msg rule


        /// Validates that a date is not after today. Only the dates are compared, not the time of day.
        let notAfterValidator (today: DateTime) =
            let rule (dt: DateTime) = dt.Date <= today.Date

            Validator.create (fun field -> $"%s{field} is after the date it is read on") rule
