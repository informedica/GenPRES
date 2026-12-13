namespace Informedica.GenForm.Lib


/// Logs a formulary message through a logger.
module Logging =

    open Informedica.Logging.Lib


    /// Logs a message at the given level.
    let logMessage level (logger: Logger) (msg: Message) = msg |> Logging.logWith level logger


    /// Logs a message as a warning.
    let logWarning logger msg = logMessage Level.Warning logger msg


    /// A logger that does nothing.
    let noOp = Logging.noOp
