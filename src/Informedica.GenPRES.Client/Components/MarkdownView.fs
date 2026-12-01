namespace Components


/// Shows a Markdown text in which every link opens in a new tab, so the user keeps the view in GenPRES.
module MarkdownView =

    open Feliz
    open Feliz.Markdown


    /// A link of the Markdown text that opens in a new tab, without access to the GenPRES tab.
    let link (props: ILinkProperties) =
        Html.a
            [
                prop.href props.href
                prop.target "_blank"
                prop.rel "noopener noreferrer"
                prop.children props.children
            ]


    /// Renders the Markdown text, with its links opening in a new tab.
    let view text =
        Markdown.markdown [ markdown.children text; markdown.components [ markdown.components.a link ] ]
