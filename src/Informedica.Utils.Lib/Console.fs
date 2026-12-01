namespace Informedica.Utils.Lib


/// Writes plain, info, warning, error, debug and question messages to the console in colors. Each message is written
/// under one lock, so messages from concurrent threads do not mix. A debug message is written only when the setting
/// GENPRES_DEBUG is 1.
[<RequireQualifiedAccess>]
module ConsoleWriter =

    open System

    /// A piece of text with the colours it is written in.
    type Segment =
        {
            /// The text that is written.
            Text: string
            /// The colour of the text.
            FrontColor: ConsoleColor
            /// The colour of the background of the text.
            BackColor: ConsoleColor
        }


    type Colors =
        {
            StandardFrontColor: ConsoleColor
            StandardBackColor: ConsoleColor
            QuestionFrontColor: ConsoleColor
            QuestionBackColor: ConsoleColor
            InfoFrontColor: ConsoleColor
            InfoBackColor: ConsoleColor
            InfoMessageFrontColor: ConsoleColor
            InfoMessageBackColor: ConsoleColor
            ErrorFrontColor: ConsoleColor
            ErrorBackColor: ConsoleColor
            ErrorMessageFrontColor: ConsoleColor
            ErrorMessageBackColor: ConsoleColor
            WarningFrontColor: ConsoleColor
            WarningBackColor: ConsoleColor
            WarningMessageFrontColor: ConsoleColor
            WarningMessageBackColor: ConsoleColor
        }


    let colors =
        {
            StandardFrontColor = ConsoleColor.White
            StandardBackColor = ConsoleColor.Black
            QuestionFrontColor = ConsoleColor.Black
            QuestionBackColor = ConsoleColor.White
            InfoFrontColor = ConsoleColor.Black
            InfoBackColor = ConsoleColor.Green
            InfoMessageFrontColor = ConsoleColor.Green
            InfoMessageBackColor = ConsoleColor.Black
            ErrorFrontColor = ConsoleColor.Black
            ErrorBackColor = ConsoleColor.Red
            ErrorMessageFrontColor = ConsoleColor.Red
            ErrorMessageBackColor = ConsoleColor.Black
            WarningFrontColor = ConsoleColor.Black
            WarningBackColor = ConsoleColor.Yellow
            WarningMessageFrontColor = ConsoleColor.Yellow
            WarningMessageBackColor = ConsoleColor.Black
        }


    let private lockObj = obj ()

    let private applyLock f = lock lockObj f


    /// Set the colors for the console
    let setColors (frontColor: ConsoleColor) (backgroundColor: ConsoleColor) =
        Console.ForegroundColor <- frontColor
        Console.BackgroundColor <- backgroundColor


    /// Returns the segment of a text in the given colours.
    let segment frontColor backColor text =
        {
            Text = text
            FrontColor = frontColor
            BackColor = backColor
        }


    /// Returns the segment of a text in the standard colours.
    let standardSegment = segment colors.StandardFrontColor colors.StandardBackColor


    /// Returns the segments that start a text: the time, when there is one, then the symbol, when
    /// there is one. Both are in the standard colours.
    let startSegments (time: DateTime option) symbol =
        [
            match time with
            | Some time -> standardSegment $"🕰  {time} : "
            | None -> ()

            match symbol with
            | Some symbol -> standardSegment $"%s{symbol} "
            | None -> ()
        ]


    /// Returns the segments of a message: the time, when there is one, the symbol, the label, a space
    /// and the text.
    let messageSegments time symbol label text =
        startSegments time (Some symbol) @ [ label; standardSegment " "; text ]


    /// Returns the current time when writeTime is true.
    let timeToWrite writeTime = if writeTime then Some DateTime.Now else None


    /// Writes the segments to the console one after the other, each in its colours, and ends the line
    /// when writeLine is true. The segments are written under one lock, so text that another thread
    /// writes with this module never lands between them.
    let writeSegments writeLine segments =
        fun () ->
            for s in segments do
                Console.ForegroundColor <- s.FrontColor
                Console.BackgroundColor <- s.BackColor
                Console.Out.Write s.Text

            if writeLine then
                Console.Out.WriteLine()

            Console.ResetColor()
            Console.Out.Flush()
        |> applyLock


    let writeColoredText
        symbol
        (text: string)
        (frontColor: ConsoleColor)
        (backgroundColor: ConsoleColor)
        (writeLine: bool)
        (writeCurrentTime: bool)
        =
        startSegments (timeToWrite writeCurrentTime) symbol
        @ [ segment frontColor backgroundColor text ]
        |> writeSegments writeLine


    let writeText (text: string) (writeLine: bool) (writeTime: bool) =
        writeColoredText None text colors.StandardFrontColor colors.StandardBackColor writeLine writeTime


    let writeQuestionMessage (text: string) (writeLine: bool) (writeTime: bool) =
        let question = Some "⁉"
        writeColoredText question text colors.QuestionFrontColor colors.QuestionBackColor writeLine writeTime


    let writeInfoMessage (text: string) (writeLine: bool) (writeTime: bool) =
        messageSegments
            (timeToWrite writeTime)
            "ℹ"
            (segment colors.InfoFrontColor colors.InfoBackColor "INFO:")
            (segment colors.InfoMessageFrontColor colors.InfoMessageBackColor text)
        |> writeSegments writeLine


    let writeErrorMessage (text: string) (writeLine: bool) (writeTime: bool) =
        messageSegments
            (timeToWrite writeTime)
            "❌"
            (segment colors.ErrorFrontColor colors.ErrorBackColor "ERROR:")
            (segment colors.ErrorMessageFrontColor colors.ErrorMessageBackColor text)
        |> writeSegments writeLine


    let writeWarningMessage (text: string) (_: bool) (writeTime: bool) =
        messageSegments
            (timeToWrite writeTime)
            "⚠"
            (segment colors.WarningFrontColor colors.WarningBackColor "WARNING:")
            (segment colors.WarningMessageFrontColor colors.WarningMessageBackColor text)
        |> writeSegments true


    let writeDebugMessage (text: string) (_: bool) (writeTime: bool) =
        // TODO: make this parameterized on env variable or boolean
        if Env.getItem "GENPRES_DEBUG" |> Option.defaultValue "" <> "1" then
            ()
        else
            messageSegments (timeToWrite writeTime) "🔧" (standardSegment "DEBUG:") (standardSegment text)
            |> writeSegments true


    let writeColoredTextWithStandardBackColor
        (text: string)
        (frontColor: ConsoleColor)
        (writeLine: bool)
        (writeCurrentTime: bool)
        =
        writeColoredText None text frontColor colors.StandardBackColor writeLine writeCurrentTime


    /// Holds the console message functions with the message text as the last argument.
    module Flip =

        let writeErrorMessage writeLine writeTime text = writeErrorMessage text writeLine writeTime

        let writeWarningMessage writeLine writeTime text = writeWarningMessage text writeLine writeTime

        let writeDebugMessage writeLine writeTime text = writeDebugMessage text writeLine writeTime

        let writeInfoMessage writeLine writeTime text = writeInfoMessage text writeLine writeTime


    /// Holds the console message functions writing a message as a line with the current time in front.
    module NewLineTime =

        let writeErrorMessage = Flip.writeErrorMessage true true

        let writeWarningMessage = Flip.writeWarningMessage true true

        let writeDebugMessage = Flip.writeDebugMessage true true

        let writeInfoMessage = Flip.writeInfoMessage true true


    /// Holds the console message functions writing a message as a line without the current time.
    module NewLineNoTime =

        let writeErrorMessage = Flip.writeErrorMessage true false

        let writeWarningMessage = Flip.writeWarningMessage true false

        let writeDebugMessage = Flip.writeDebugMessage true false

        let writeInfoMessage = Flip.writeInfoMessage true false
