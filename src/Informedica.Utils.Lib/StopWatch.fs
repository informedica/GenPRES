namespace Informedica.Utils.Lib


/// Runs a function, writes the elapsed time in milliseconds with a message to the console and returns the result of the
/// function.
module StopWatch =

    open System.Globalization
    open System.Diagnostics


    /// Measures the time it takes to execute a function
    /// Prints the result to the console with the given message and the time in milliseconds
    let clockFunc msg f =
        let stopwatch = Stopwatch.StartNew()
        let result = f ()
        stopwatch.Stop()

        let ms = stopwatch.Elapsed.TotalMilliseconds.ToString("G", CultureInfo.InvariantCulture)

        ConsoleWriter.writeInfoMessage $"⏱  - %s{ms} ms: %s{msg}" true false

        result
