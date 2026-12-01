namespace Informedica.GenSolver.Lib


/// Holds the solver exception, raises the exception with a new error message added to a list of error messages, and
/// writes an exception as text. Only the new error message is logged, and only when a logger is given.
module Exceptions =

    /// Solver exception
    exception SolverException of Exceptions.Message list


    /// Raise an EquationException with Message m and adds it to
    /// the list of errs.
    let raiseExc log errs m =

        match log with
        | Some log -> m |> Logger.logError log
        | None -> ()

        m :: errs |> SolverException |> raise


    /// Convert an exception to a string.
    let toString (exn: exn) =
        match exn with
        | :? SolverException as m -> m.Data0 |> List.map _.ToString() |> String.concat "\n"
        | _ -> exn.ToString()
