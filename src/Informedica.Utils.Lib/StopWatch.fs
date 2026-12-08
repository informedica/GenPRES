namespace Informedica.Utils.Lib


/// Measures the time a function or an async computation takes and writes it in seconds with a message to the
/// console, and gives a clock for timing several steps.
module StopWatch =

    open System
    open System.Globalization
    open System.Diagnostics


    /// Returns the console line for a measured time: the elapsed time in seconds with three decimals, right aligned so
    /// the times of several lines form a column, then the message.
    let text msg (elapsed: TimeSpan) =
        let seconds = elapsed.TotalSeconds.ToString("0.000", CultureInfo.InvariantCulture)
        $"⏱ %8s{seconds} s  %s{msg}"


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
