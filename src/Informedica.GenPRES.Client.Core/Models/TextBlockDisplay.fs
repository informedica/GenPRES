namespace Informedica.GenPRES.Client.Core.Models

/// Joins rows of text blocks into one text block with the highest severity of the rows, for a compact display.
module TextBlockDisplay =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types


    /// Returns the function that wraps text items in a text block of the highest severity in the rows.
    let maxTb (xs: TextBlock[][]) = xs |> Severity.ofTextBlockRows |> Severity.withItems


    /// Joins all text blocks into one text block with the highest severity, with a plus sign between the
    /// rows, for a compact display. Returns an empty array unchanged.
    let flatten (blocks: TextBlock[][]) : TextBlock[][] =
        if blocks |> Array.isEmpty then
            blocks
        else
            let getItems tb = tb |> Severity.items |> Array.append [| " " |> Normal |]

            let add xs =
                let plus = [| [| " + " |> Normal |] |]

                xs
                |> Array.fold
                    (fun acc x ->
                        if acc |> Array.isEmpty then
                            x
                        else
                            x |> Array.append plus |> Array.append acc
                    )
                    [||]
                |> Array.collect id

            blocks
            |> Array.map (Array.map getItems)
            |> add
            |> (blocks |> maxTb)
            |> Array.singleton
            |> Array.singleton


    /// Returns the text of an item without the emphasis it is drawn with.
    let itemText item =
        match item with
        | Normal s
        | Bold s
        | Italic s -> s


    /// Returns the text of a block, its items joined, without their emphasis or the severity of the block.
    let blockText block =
        block |> Severity.items |> Array.map itemText |> String.concat ""
