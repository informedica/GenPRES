namespace Informedica.GenForm.Lib

/// Formats a formulary message as text for the log and holds a logger without any output.
module FormLogging =

    open Informedica.Logging.Lib
    open Informedica.GenForm.Lib.Types


    /// A logger that does nothing
    let noOp = Logging.noOp


    /// Returns the text of a formulary message without its level; an error with an exception gets the message of the
    /// exception on the next line.
    let formatMessage (msg: IMessage) =
        match msg with
        | :? Message as msg ->
            match msg with
            | Info c
            | Warning c
            | ErrorMsg(c, None) -> c |> MessageContent.toText
            | ErrorMsg(c, Some ex) -> $"%s{c |> MessageContent.toText}\nException: %s{ex.Message}"
        | _ -> "Unknown message type"
