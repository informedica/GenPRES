namespace Informedica.GenPRES.Client.Core.Helpers

/// Checks that a text holds only digits within a length range and formats a moment as the local time of day.
module TextFormat =


    /// Whether the text is only digits, between the given lengths.
    let digits (min: int) (max: int) (s: string) =
        not (isNull s)
        && s.Length >= min
        && s.Length <= max
        && s |> Seq.forall (fun c -> c >= '0' && c <= '9')


    /// Formats a moment as the local time of day, such as 14:05.
    let time (at: System.DateTime) = at.ToLocalTime().ToString "HH:mm"
