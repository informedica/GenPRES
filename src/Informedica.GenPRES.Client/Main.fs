/// Renders the app into the page, in a file apart from App so a hot reload never creates the root a second time.
module Main

open Browser
open Fable.Core.JsInterop
open Fable.React
open Utils


// Imports Roboto, the font of MUI, in the four weights MUI uses. Vite bundles the font files with the app, so
// the browser loads no font from another server.
importSideEffects "@fontsource/roboto/300.css"
importSideEffects "@fontsource/roboto/400.css"
importSideEffects "@fontsource/roboto/500.css"
importSideEffects "@fontsource/roboto/700.css"


let root = ReactDomClient.createRoot (document.getElementById "genpres-app")
root.render (App.View() |> toReact)
