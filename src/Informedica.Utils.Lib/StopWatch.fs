namespace Informedica.Utils.Lib


/// Measures the time a function or an async computation takes and writes it in milliseconds with a message to the
/// console, and gives a clock for timing several steps.
module StopWatch =

    open System
    open System.Globalization
    open System.Diagnostics


    /// Returns the console line for a measured time: the elapsed time in milliseconds, then the message.
    let text msg (elapsed: TimeSpan) =
        let ms = elapsed.TotalMilliseconds.ToString("G", CultureInfo.InvariantCulture)
        $"⏱  - %s{ms} ms: %s{msg}"


    /// Writes the elapsed time with the message to the console.
    let write msg elapsed = ConsoleWriter.writeInfoMessage (text msg elapsed) true false


    /// Starts a clock and returns a function that gives the time elapsed since the start.
    let startClock () =
        let stopwatch = Stopwatch.StartNew()
        fun () -> stopwatch.Elapsed


    /// Runs the function, writes the time it took with the message to the console and returns its result.
    let clockFunc msg f =
        let elapsed = startClock ()
        let result = f ()
        write msg (elapsed ())
        result


    /// Runs the async computation, writes the time it took with the message to the console and returns its result.
    let clockAsync msg computation =
        async {
            let elapsed = startClock ()
            let! result = computation
            write msg (elapsed ())
            return result
        }
