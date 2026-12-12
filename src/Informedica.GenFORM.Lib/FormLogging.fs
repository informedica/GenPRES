namespace Informedica.GenForm.Lib

/// Formats formulary messages as text for the log, one message per line or the messages of a resource load grouped,
/// and holds a logger without any output.
module FormLogging =

    open Informedica.Utils.Lib.BCL
    open Informedica.Logging.Lib
    open Informedica.GenForm.Lib.Types


    /// The messages of one level of a resource load, logged as one event so that the console can write them grouped.
    type LoadMessages =
        | LoadMessages of Message list

        interface IMessage


    /// The messages of one level and one kind with the exact repeats merged, for the grouped text.
    type MessageGroup =
        {
            /// The level of the messages.
            Level: Level
            /// The kind of the messages.
            Kind: MessageKind
            /// The number of messages, repeats included.
            Count: int
            /// The fields of a row, the subject fields then the detail, with the number of times the row occurs.
            Rows: (string list * int) list
        }


    /// A logger that does nothing
    let noOp = Logging.noOp


    /// Returns the level and the content of a message.
    let levelContent msg =
        match msg with
        | Info c -> Level.Informative, c
        | Warning c -> Level.Warning, c
        | ErrorMsg(c, _) -> Level.Error, c


    /// Groups messages by level and kind and writes them aligned, for the console.
    module MessageGroup =

        /// The space between two columns of a row.
        let columnGap = "   "


        /// The indentation of a row under the header of its group.
        let rowIndent = "    "


        /// The most characters a subject field takes in the console; a longer field is cut in the middle, where an
        /// ellipsis replaces the characters left out. The log file keeps every field in full.
        let maxFieldWidth = 40


        /// The most characters of a row with its detail. When a detail in a group longer than the short detail width
        /// would make its row longer, every detail of the group goes on the line under its row.
        let maxRowWidth = 120


        /// The most characters of a detail that stays on its row, however long the row gets.
        let shortDetailWidth = 30


        /// Shortens a subject field longer than the maximum field width to its start and its end with an ellipsis
        /// between them, so that fields that differ only at the end stay apart.
        let fitField (field: string) =
            if field.Length <= maxFieldWidth then
                field
            else
                let tail = (maxFieldWidth - 1) / 2
                let head = maxFieldWidth - 1 - tail

                field[.. head - 1].TrimEnd() + "…" + field[field.Length - tail ..].TrimStart()


        /// Compares two rows by their fields, first without and then with regard to case.
        let compareFields a b =
            let lower = List.map (fun (f: string) -> f.ToLowerInvariant())

            match compare (lower a) (lower b) with
            | 0 -> compare a b
            | c -> c


        /// Returns the symbol that starts the header of a group of a level.
        let symbol level =
            match level with
            | Level.Debug
            | Level.Informative -> "ℹ"
            | Level.Warning -> "⚠"
            | Level.Error -> "✖"


        /// Returns the level and the content of a message for a row; an error with an exception and a blank detail gets
        /// the message of the exception as its detail, so that the row shows why the error happened.
        let levelRow msg =
            match msg with
            | ErrorMsg(c, Some ex) when c.Detail |> String.isNullOrWhiteSpace ->
                Level.Error, { c with Detail = ex.Message }
            | _ -> msg |> levelContent


        /// Groups messages by level and kind, in the order the groups first occur. The rows of a group are sorted,
        /// and an exact repeat of a subject and detail is one row with its count. Every subject in a group gets as many
        /// fields as the longest, so that the details form one column. An error with an exception and a blank detail
        /// shows the message of the exception as its detail.
        let ofMessages msgs =
            msgs
            |> List.map levelRow
            |> List.groupBy (fun (level, c) -> level, c.Kind)
            |> List.map (fun ((level, kind), lcs) ->
                let cs = lcs |> List.map snd
                let width = cs |> List.map (_.Subject >> List.length) |> List.max

                let fields c =
                    (c.Subject @ List.replicate (width - c.Subject.Length) "") @ [ c.Detail ]

                {
                    Level = level
                    Kind = kind
                    Count = cs.Length
                    Rows =
                        cs
                        |> List.countBy fields
                        |> List.sortWith (fun (a, _) (b, _) -> compareFields a b)
                }
            )


        /// Returns the text of a group: a header with the symbol of the level and the count, then one row per line.
        /// A row has the subject fields in aligned columns, shortened to the maximum field width, then the count of a
        /// row that occurs more than once, then the detail. When a detail longer than the short detail width would make
        /// its row longer than the maximum row width, every detail of the group goes on the line under its row,
        /// indented further. A column that is empty in every row is left out. Rows that differ but would look the
        /// same after shortening keep their subject fields in full.
        let toText group =
            let subjectOf (fields: string list) = fields |> List.take (fields.Length - 1)

            // Subjects that shortening would make equal to another, different subject.
            let clashing =
                group.Rows
                |> List.map (fst >> subjectOf)
                |> List.distinct
                |> List.groupBy (List.map fitField)
                |> List.filter (fun (_, subjects) -> subjects.Length > 1)
                |> List.collect snd
                |> Set.ofList

            let rows =
                group.Rows
                |> List.map (fun (fields, count) ->
                    let full = fields |> subjectOf

                    let subject =
                        if clashing |> Set.contains full then
                            full
                        else
                            full |> List.map fitField

                    let counted = if count > 1 then $"×%i{count}" else ""
                    subject @ [ counted ], fields |> List.last
                )

            let widths =
                rows
                |> List.map fst
                |> List.transpose
                |> List.map (List.map String.length >> List.max)

            let shownWidths = widths |> List.filter (fun w -> w > 0)

            let lineWidth =
                rowIndent.Length
                + List.sum shownWidths
                + columnGap.Length * (shownWidths.Length - 1)

            let detailsBelow =
                rows
                |> List.exists (fun (_, detail) ->
                    detail.Length > shortDetailWidth
                    && lineWidth + columnGap.Length + detail.Length > maxRowWidth
                )

            let row (columns, detail: string) =
                let shown =
                    List.zip columns widths
                    |> List.filter (fun (_, w) -> w > 0)
                    |> List.map (fun (f: string, w) -> f.PadRight w)

                let line = rowIndent + (shown |> String.concat columnGap)

                match shown, detail with
                | _, "" -> line.TrimEnd()
                | [], _ -> rowIndent + detail
                | _ when detailsBelow -> line.TrimEnd() + "\n" + rowIndent + rowIndent + detail
                | _ -> line + columnGap + detail

            [
                $"%s{group.Level |> symbol} %s{group.Kind |> MessageContent.header} (%i{group.Count})"
                yield! rows |> List.map row
            ]
            |> String.concat "\n"


        /// Returns the grouped text of messages, the groups separated by a blank line; an empty text for no messages.
        let messagesText msgs = msgs |> ofMessages |> List.map toText |> String.concat "\n\n"


    /// Returns the text of a formulary message without its level; an error with an exception gets the message of the
    /// exception on the next line. The messages of a resource load are written grouped and aligned.
    let formatMessage (msg: IMessage) =
        match msg with
        | :? Message as msg ->
            match msg with
            | Info c
            | Warning c
            | ErrorMsg(c, None) -> c |> MessageContent.toText
            | ErrorMsg(c, Some ex) -> $"%s{c |> MessageContent.toText}\nException: %s{ex.Message}"
        | :? LoadMessages as LoadMessages ms -> ms |> MessageGroup.messagesText
        | _ -> "Unknown message type"
