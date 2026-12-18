namespace Components


/// Shows the route of a table row in a smaller font than the other cells, the same in every table with a route
/// column.
module RouteCell =

    open Fable.Core
    open Fable.Core.JsInterop


    /// The style of a route: a font smaller than the font of the other cells.
    let routeSx = {| fontSize = "0.85em" |}


    /// Shows a route in the smaller font of the route column.
    let view (value: string) =
        JSX.jsx
            $"""
            import Box from '@mui/material/Box';

            <Box sx={routeSx}>{value}</Box>
            """


    /// Renders the route cell of a table from the parameters the grid and the cards pass, which hold the value. It is
    /// defined once, so the columns of a table stay equal from one render to the next.
    let render (pars: obj) = view (pars?value: string)
