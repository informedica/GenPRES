namespace Informedica.GenPRES.Client.Core.Helpers

/// Checks that a text holds only digits within a length range, formats a moment as the local time of day or the local
/// date and time, and puts break points in a unit.
module TextFormat =


    /// Whether the text is only digits, between the given lengths.
    let digits (min: int) (max: int) (s: string) =
        not (isNull s)
        && s.Length >= min
        && s.Length <= max
        && s |> Seq.forall (fun c -> c >= '0' && c <= '9')


    /// Formats a moment as the local time of day, such as 14:05.
    let time (at: System.DateTime) = at.ToLocalTime().ToString "HH:mm"


    /// Formats a moment as the local date and time, such as 22-12-2026 14:05.
    let dateTime (at: System.DateTime) = at.ToLocalTime().ToString "dd-MM-yyyy HH:mm"


    /// Puts a zero-width space after each slash, so that a narrow column can wrap a unit such as microg/kg/min, or the
    /// values of several items such as 76/380 mg, there.
    let breakAfterSlash (s: string) = s.Replace("/", "/\u200B")
