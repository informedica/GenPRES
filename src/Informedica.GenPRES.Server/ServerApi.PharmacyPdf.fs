namespace ServerApi

// What every pharmacy PDF shares: the embedded fonts and the rendering of a MigraDoc document to bytes.

open System
open System.IO
open System.Reflection
open MigraDoc.DocumentObjectModel
open MigraDoc.Rendering
open PdfSharp.Drawing
open PdfSharp.Fonts


/// Gives PDFsharp the embedded Liberation fonts, so that a PDF looks the same on every operating system, also on one
/// without fonts. A Courier or Liberation Mono family gets Liberation Mono, every other family gets Liberation Sans.
/// Liberation Mono has no italic here: italic text is written upright.
type EmbeddedFontResolver() =

    interface IFontResolver with

        member _.ResolveTypeface(familyName, isBold, isItalic) =
            let isMono =
                [ "Courier"; "Liberation Mono" ]
                |> List.exists (fun s -> familyName.StartsWith(s, StringComparison.Ordinal))

            let sansStyle =
                match isBold, isItalic with
                | true, true -> "BoldItalic"
                | true, false -> "Bold"
                | false, true -> "Italic"
                | false, false -> "Regular"

            let face =
                if isMono then
                    if isBold then
                        "LiberationMono-Bold"
                    else
                        "LiberationMono-Regular"
                else
                    $"LiberationSans-%s{sansStyle}"

            FontResolverInfo face

        member _.GetFont faceName =
            use stream = Assembly.GetExecutingAssembly().GetManifestResourceStream $"fonts/%s{faceName}.ttf"

            use memory = new MemoryStream()
            stream.CopyTo memory
            memory.ToArray()


/// Renders the MigraDoc document of a pharmacy letter as a PDF.
[<RequireQualifiedAccess>]
module PharmacyPdf =

    // PDFsharp holds the font resolver in a setting of the whole process and refuses another one after its first use.
    let private fontResolver = lazy (GlobalFontSettings.FontResolver <- EmbeddedFontResolver())


    /// Returns the width in points of a text on a single line in Liberation Sans, in the font style and size.
    let textWidth style size (text: string) =
        fontResolver.Force()

        use graphics = XGraphics.CreateMeasureContext(XSize(), XGraphicsUnit.Point, XPageDirection.Downwards)

        graphics.MeasureString(text, XFont("Liberation Sans", size, style)).Width


    /// Returns the number of pages a MigraDoc document takes.
    let pageCount (document: Document) =
        fontResolver.Force()
        let renderer = DocumentRenderer document
        renderer.PrepareDocument()
        renderer.FormattedDocument.PageCount


    /// Renders a MigraDoc document to the bytes of a PDF.
    let render (document: Document) =
        fontResolver.Force()

        let renderer = PdfDocumentRenderer(Document = document)
        renderer.RenderDocument()

        use stream = new MemoryStream()
        renderer.PdfDocument.Save(stream, false)
        stream.ToArray()
