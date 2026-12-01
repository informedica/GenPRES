/// Renders the app into the page, in a file apart from App so a hot reload never creates the root a second time.
module Main

open Browser
open Fable.React
open Utils


let root = ReactDomClient.createRoot (document.getElementById "genpres-app")
root.render (App.View() |> toReact)
