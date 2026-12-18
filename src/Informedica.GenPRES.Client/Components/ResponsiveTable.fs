namespace Components


/// Shows rows as a data grid on a wide screen and as cards on a mobile screen, with a filter, a search and row
/// selection.
module ResponsiveTable =

    open System
    open Informedica.GenPRES.Shared
    open Fable.Core
    open Feliz
    open Fable.Core.JsInterop


    /// Shows the rows of a table as cards for a mobile screen, each card with its cells, an optional checkbox and its
    /// actions.
    module private Cards =


        [<JSX.Component>]
        let CardTable
            (props:
                {|
                    columns:
                        {|
                            field: string
                            headerName: string
                            width: int
                            filterable: bool
                            sortable: bool
                        |}[]
                    rows:
                        {|
                            cells:
                                {|
                                    field: string
                                    value: string
                                |}[]
                            actions: ReactElement option
                        |}[]
                    filter: ReactElement option
                    onRowClick: string -> unit
                    // the row shown as marked; none when no row is marked
                    markedRow: string option
                    // each card has a checkbox before its title when true
                    checkboxSelection: bool
                    // the field whose value names the checkbox of a card; the title of the card when none
                    checkboxNameField: string option
                    selectedRows: string[]
                    // the ids of the rows whose checkbox is disabled
                    uncheckableRows: string[]
                    onSelectChange: string[] -> unit
                |})
            =

            // A column may carry a renderCard function for the cards. It is called like renderCell
            // of the grid, with the row id and the value, and the card cell shows its result.
            let renderCardOf (field: string) : (obj -> obj) option =
                props.columns
                |> Array.tryFind (fun c -> c.field = field)
                |> Option.bind (fun c ->
                    let render: obj = c?renderCard
                    if isNull render then None else Some(unbox render)
                )

            let cards =
                props.rows
                |> Array.map (fun row ->
                    let rowId =
                        row.cells
                        |> Array.tryFind (fun c -> c.field = "id")
                        |> Option.map _.value
                        |> Option.defaultValue ""

                    let handleClick = fun _ -> props.onRowClick rowId

                    let checkbox =
                        if props.checkboxSelection then
                            let isChecked = props.selectedRows |> Array.contains rowId
                            let isDisabled = props.uncheckableRows |> Array.contains rowId

                            // a tap on the checkbox checks or unchecks the card and does not open it
                            let handleCheckClick (e: Browser.Types.Event) = e.stopPropagation ()

                            let handleCheckChange _ =
                                if isChecked then
                                    props.selectedRows |> Array.filter ((<>) rowId)
                                else
                                    Array.append props.selectedRows [| rowId |]
                                |> props.onSelectChange

                            let checkboxSx =
                                {|
                                    padding = 0
                                    marginRight = 1
                                |}

                            // a screen reader reads the value of a single field as the name of the checkbox
                            let checkboxSlotProps =
                                let label =
                                    row.cells
                                    |> Array.tryFind (fun c ->
                                        match props.checkboxNameField with
                                        | Some field -> c.field = field
                                        | None -> c.field <> "id" && c.value |> String.isNullOrWhiteSpace |> not
                                    )
                                    |> Option.map _.value.Replace("*", "")
                                    |> Option.defaultValue ""

                                {| input = {| ``aria-label`` = label |} |}

                            JSX.jsx
                                $"""
                            import Checkbox from '@mui/material/Checkbox';

                            <Checkbox size="small" checked={isChecked} disabled={isDisabled} onClick={handleCheckClick} onChange={handleCheckChange} sx={checkboxSx} slotProps={checkboxSlotProps} />
                            """
                            |> toReact
                        else
                            null

                    // the marked card shows the light blue and the bar of a marked row in the grid
                    let cardSx =
                        if props.markedRow = Some rowId then
                            {|
                                cursor = "pointer"
                                backgroundColor = Mui.Colors.Blue.``50``
                                borderLeft = $"4px solid {Mui.Colors.Blue.``700``}"
                            |}
                            |> box
                        else
                            {| cursor = "pointer" |} |> box

                    let content =
                        row.cells
                        |> Array.choose (fun cell ->
                            if cell.field = "id" || cell.value |> String.isNullOrWhiteSpace then
                                None
                            else
                                Some cell
                        )
                        |> Array.mapi (fun i cell ->
                            let b, s =
                                match cell.value with
                                | _ when cell.value.Contains("**") ->
                                    Mui.Colors.Blue.``900``, cell.value.Replace("**", "")
                                | _ when cell.value.Contains("*") ->
                                    Mui.Colors.Blue.``900``, cell.value.Replace("*", "")
                                | _ -> Mui.Colors.Grey.``700``, cell.value

                            let shown =
                                match renderCardOf cell.field with
                                | Some render -> render (createObj [ "id" ==> rowId; "value" ==> s ])
                                | None -> box s

                            if i = 0 then
                                let headerBoxSx =
                                    {|
                                        paddingY = 0.5
                                        backgroundColor = Mui.Styles.headerBgColor
                                        marginX = -1.5
                                        paddingX = 1.5
                                    |}

                                let headerTypoSx =
                                    {|
                                        fontWeight = 600
                                        lineHeight = 1.4
                                        color = b
                                    |}

                                JSX.jsx
                                    $"""
                                import Typography from '@mui/material/Typography';
                                import Box from '@mui/material/Box';
                                import Stack from '@mui/material/Stack';

                                <Box sx={headerBoxSx} >
                                    <Stack direction="row" alignItems="center" >
                                        {checkbox}
                                        <Typography variant="subtitle2" component="div" sx={headerTypoSx} >
                                            {shown}
                                        </Typography>
                                    </Stack>
                                </Box>
                                """
                                |> toReact
                            else
                                let h =
                                    props.columns
                                    |> Array.tryFind (fun c -> c.field = cell.field)
                                    |> function
                                        | Some h -> $"{h.headerName.ToLower()}: "
                                        | None -> $"{cell.field}: "

                                let stackSx = {| paddingY = 0.5 |}

                                let labelSx =
                                    {|
                                        minWidth = 80
                                        lineHeight = 1.4
                                        color = Mui.Colors.Grey.``900``
                                    |}

                                let valueSx =
                                    {|
                                        lineHeight = 1.4
                                        color = b
                                    |}

                                JSX.jsx
                                    $"""
                                import Stack from '@mui/material/Stack';
                                import Typography from '@mui/material/Typography';

                                <Stack direction="row" spacing={1} sx={stackSx} >
                                    <Typography variant="body2" sx={labelSx} >
                                        {h}
                                    </Typography>
                                    <Typography variant="body2" component="div" sx={valueSx} >
                                        {shown}
                                    </Typography>
                                </Stack>
                                """
                                |> toReact
                        )

                    let hasActions = row.actions |> Option.isSome

                    let actions =
                        match row.actions with
                        | Some act ->
                            let actionsSx =
                                {|
                                    paddingTop = 0
                                    paddingBottom = 0.5
                                    paddingX = 1
                                |}

                            JSX.jsx
                                $"""
                            import CardActions from '@mui/material/CardActions';
                            <CardActions sx={actionsSx} >
                                {act}
                            </CardActions>
                            """
                            |> toReact
                        | None -> null

                    let divider =
                        let dividerSx = {| borderColor = Mui.Colors.Grey.``300`` |}

                        JSX.jsx
                            $"""
                        import Divider from '@mui/material/Divider';

                        <Divider sx={dividerSx} />
                        """
                        |> toReact

                    let bottomPad = if hasActions then 0.5 else 1

                    let contentSx =
                        {|
                            paddingTop = 1
                            paddingBottom = bottomPad
                            paddingX = 1.5
                            ``&:last-child`` = {| paddingBottom = bottomPad |}
                        |}

                    let gridItemSx =
                        {|
                            width = "100%"
                            mb = 0.5
                        |}

                    JSX.jsx
                        $"""
                    import Card from '@mui/material/Card';
                    import CardContent from '@mui/material/CardContent';
                    import Stack from '@mui/material/Stack';

                    <Grid item sx={gridItemSx} >
                        <Card raised={true} onClick={handleClick} sx={cardSx} >
                            <CardContent sx={contentSx} >
                                <Stack spacing={0} divider={divider} >
                                    {content}
                                </Stack>
                            </CardContent>
                            {actions}
                        </Card>
                    </Grid>
                    """
                )

            let columnSpacing =
                {|
                    xs = 1
                    sm = 2
                    md = 3
                |}

            JSX.jsx
                $"""
            import Grid from '@mui/material/Grid';
            import Stack from '@mui/material/Stack';

            <Stack id="responsive-card-table" >
                {props.filter |> Option.defaultValue null}
                <Grid container rowSpacing={1} columnSpacing={columnSpacing} >
                    {React.Fragment(cards |> unbox<seq<ReactElement>>)}
                </Grid>
            </Stack>
            """


    open Cards


    /// The toolbar of the grid: an arrow that shows and hides the columns, density, export and print
    /// buttons. The buttons start hidden. The print button shows only when a print handler is given.
    /// The toolbar is a component of its own, so that the grid keeps it, and the focus on the arrow,
    /// when the buttons are shown or hidden.
    [<JSX.Component>]
    let Toolbar (props: {| onPrint: (unit -> unit) option |}) =
        let toolsOpen, setToolsOpen = React.useState false

        let toggleTools = fun _ -> setToolsOpen (not toolsOpen)

        // the arrow points right while the tools are hidden, and left to hide them again
        let toggleIcon =
            if toolsOpen then
                Mui.Icons.ChevronLeft
            else
                Mui.Icons.ChevronRight

        let toggleLabel =
            if toolsOpen then
                "Hide the table tools"
            else
                "Show the table tools"

        let printButton =
            match props.onPrint with
            | Some handlePrint ->
                JSX.jsx
                    $"""
                import Button from '@mui/material/Button';
                import PrintIcon from '@mui/icons-material/Print';

                <Button color="primary" size="small" startIcon={{<PrintIcon />}} onClick={fun _ -> handlePrint ()}>
                    Print
                </Button>
                """
            | None -> null

        let toolbarSx = {| justifyContent = "flex-start" |}

        let printOptionsSx =
            {|
                hideFooter = true
                hideToolbar = true
            |}

        // no filter button and no filter in the column menus: the filter above the
        // grid is the one filter on the list, so that a row is never hidden by a
        // filter the user cannot see
        let tools =
            if toolsOpen then
                JSX.jsx
                    $"""
                import React from 'react';
                import {{ GridToolbarColumnsButton, GridToolbarDensitySelector, GridToolbarExport }} from '@mui/x-data-grid';

                <React.Fragment>
                    <GridToolbarColumnsButton />
                    <GridToolbarDensitySelector />
                    <GridToolbarExport printOptions={printOptionsSx} />
                    {printButton}
                </React.Fragment>
                """
            else
                null

        JSX.jsx
            $"""
        import {{ GridToolbarContainer }} from '@mui/x-data-grid';
        import IconButton from '@mui/material/IconButton';

        <GridToolbarContainer sx={toolbarSx}>
            <IconButton size="small" onClick={toggleTools} aria-label={toggleLabel} aria-expanded={toolsOpen} title={toggleLabel}>
                {toggleIcon}
            </IconButton>
            {tools}
        </GridToolbarContainer>
        """


    /// The slots of the grid with the toolbar. The object is made once, so that the grid gets the same
    /// toolbar component on every render and does not mount it anew.
    let toolbarSlots = createObj [ "toolbar" ==> Toolbar ]


    // The height of a row that grows with its cells. It is one function for every render, because the grid
    // calculates all row heights again when it gets another function.
    let private autoRowHeight (_: obj) = "auto"


    /// The initial state of the grid, which hides the id column. It is one object for every render, so the grid gets
    /// equal props while nothing changed.
    let initialState = {| columns = {| columnVisibilityModel = {| id = false |} |} |}


    /// The blue bar on the left of the row under the pointer and of the marked row. It is drawn as an inset shadow,
    /// because a border takes room and shifts the cells.
    let rowBar = $"inset 4px 0 0 {Mui.Colors.Blue.``700``}"


    /// The style of every grid. Even rows get a grey background, and the row under the pointer and the marked row
    /// show the row bar. A click acts on the whole row, so the focus outline of the clicked cell is hidden; focus
    /// from the keyboard keeps an outline. It is one object for every render, so the grid gets equal props.
    let stripedSx =
        createObj
            [
                "& .MuiDataGrid-row.even"
                ==> createObj [ "backgroundColor" ==> Mui.Colors.Grey.``100`` ]

                "& .MuiDataGrid-row"
                ==> createObj [ "cursor" ==> "pointer"; "transition" ==> "box-shadow 0.1s ease" ]

                "& .MuiDataGrid-row.even:hover"
                ==> createObj [ "backgroundColor" ==> Mui.Colors.Grey.``100``; "boxShadow" ==> rowBar ]

                "& .MuiDataGrid-row.odd:hover"
                ==> createObj [ "backgroundColor" ==> "white"; "boxShadow" ==> rowBar ]

                "& .MuiDataGrid-row.marked, & .MuiDataGrid-row.marked:hover"
                ==> createObj [ "backgroundColor" ==> Mui.Colors.Blue.``50``; "boxShadow" ==> rowBar ]

                "& .MuiDataGrid-cell:focus, & .MuiDataGrid-cell:focus-within"
                ==> createObj [ "outline" ==> "none" ]

                // a keyboard user still sees which cell has the focus, also when it is the checkbox inside it
                "& .MuiDataGrid-cell:focus-visible, & .MuiDataGrid-cell:has(:focus-visible)"
                ==> createObj
                        [
                            "outline" ==> $"2px solid {Mui.Colors.Blue.``700``}"
                            "outlineOffset" ==> "-2px"
                        ]

                "& .MuiDataGrid-cell"
                ==> createObj
                        [
                            "whiteSpace" ==> "normal"
                            "wordWrap" ==> "break-word"
                            "lineHeight" ==> "1.5"
                            "paddingTop" ==> "8px"
                            "paddingBottom" ==> "8px"
                            "display" ==> "flex"
                            "alignItems" ==> "center"
                        ]
            ]


    /// The style of the rows that grow with their cells, set on the box around the grid. A growing row is never lower
    /// than a row of the fixed height. The grid applies the density only to a fixed height, so the minimum follows
    /// the density with the heights the grid uses: 52, 36 compact, 67 comfortable. The cell padding follows the
    /// density too, so that a row with the 39 px selection checkbox has that height. In compact the cell has no
    /// padding and the checkbox a smaller one. The style is on the box, so that every grid has the same sx and
    /// emotion inserts the large style block of the grid root once. The selectors name the grid root, so that they
    /// outrank the cell padding of the striped style.
    let growSx =
        {|
            ``& .MuiDataGrid-root .MuiDataGrid-cell`` =
                {|
                    minHeight = 52
                    paddingY = "6px"
                |}
            ``& .MuiDataGrid-root.MuiDataGrid-root--densityCompact .MuiDataGrid-cell`` =
                {|
                    minHeight = 36
                    paddingY = 0
                |}
            ``& .MuiDataGrid-root.MuiDataGrid-root--densityCompact .MuiDataGrid-cellCheckbox .MuiCheckbox-root`` =
                {| padding = "4px" |}
            ``& .MuiDataGrid-root.MuiDataGrid-root--densityComfortable .MuiDataGrid-cell`` =
                {|
                    minHeight = 67
                    paddingY = "8px"
                |}
        |}


    [<JSX.Component>]
    let View
        (props:
            {|
                hideFilter: bool
                columns: obj[]
                rows:
                    {|
                        cells:
                            {|
                                field: string
                                value: string
                            |}[]
                        actions: ReactElement option
                    |}[]
                rowCreate: string[] -> obj
                height: string
                onRowClick: string -> unit
                // the row shown as marked; none when no row is marked
                markedRow: string option
                checkboxSelection: bool
                // the field whose value names the checkbox of a card for a screen reader; the title of the card
                // when none
                checkboxNameField: string option
                selectedRows: string[]
                // the ids of the rows whose checkbox is disabled
                uncheckableRows: string[]
                onSelectChange: string[] -> unit
                showToolbar: bool
                showFooter: bool
                // a row grows with the lines of its cells when true, else every row has the same height
                growRows: bool
                onPrint:
                    ({|
                            cells:
                                {|
                                    field: string
                                    value: string
                                |}[]
                            actions: ReactElement option
                        |}[]
                            -> unit) option
                // These two props must always be paired: both Some or both None.
                // Mixing them (one Some, one None) will cause filter changes to be silently discarded.
                selectedFilter: string[] option
                onFilterChange: (string[] -> unit) option
                // the label of the column filter above the grid
                filterLabel: string
                // the label of the text search above the grid; empty for no search
                searchLabel: string
                // the actions at the right end of the row with the filter and the search
                actions: JSX.Element option
            |})
        =
        let localState, setLocalState = React.useState [||]

        let state, setState =
            match props.selectedFilter, props.onFilterChange with
            | Some f, Some cb -> f, cb
            | _ -> localState, setLocalState

        let isMobile = Mui.Hooks.useIsMobile ()

        // the text typed into the search, shown in the field at once
        let typed, setTyped = React.useState ""

        // The text matched against every cell of a row. It is the typed text once no key came for 200 ms, so a word
        // typed in one go filters the rows once.
        let query, setQuery = React.useState ""

        React.useEffect (
            (fun () ->
                let timer = JS.setTimeout (fun () -> setQuery typed) 200
                fun () -> JS.clearTimeout timer
            ),
            [| box typed |]
        )

        // the width the user gave a column by dragging its edge, by the field of the column
        let widths, setWidths = React.useState Map.empty

        // One function for the life of the table, because the grid renders every cell again when it gets another.
        let onColumnWidthChange =
            Memo.useStableFn (fun (pars: obj) ->
                widths
                |> Map.add (pars?colDef?field |> string) (pars?width |> unbox<float>)
                |> setWidths
            )

        let search =
            if props.searchLabel |> String.length = 0 || props.rows |> Array.isEmpty then
                None
            else
                SearchField.View
                    {|
                        label = props.searchLabel
                        value = typed
                        onChange = setTyped
                        disabled = false
                    |}
                |> Some

        let columnFilter =
            if props.hideFilter then
                None
            else if props.rows |> Array.isEmpty then
                None
            else
                props.columns
                |> Array.choose (fun c ->
                    let col =
                        unbox<
                            {|
                                field: string
                                headerName: string
                                width: int
                                filterable: bool
                                sortable: bool
                            |}
                         >
                            c

                    if col.filterable then Some col else None
                )
                |> Array.tryHead

        let filter =
            columnFilter
            |> Option.map (fun column ->
                let data =
                    props.rows
                    |> Array.map _.cells
                    |> Array.map (Array.filter (fun cell -> cell.field = column.field))
                    |> Array.collect (Array.map _.value)
                    |> Array.distinct
                    |> Array.sortBy _.ToLower()

                MultiPickField.View
                    {|
                        label = props.filterLabel
                        options = data |> Array.map (fun s -> s, s)
                        selected = state
                        onChange = setState
                        isLoading = false
                        enabled = true
                    |}
            )

        // The grid puts every prop into the context of its root, so one new prop renders every cell. The props
        // below therefore stay the same objects and functions while their values do not change.
        let onRowClick = Memo.useStableFn (fun pars -> pars?id |> string |> props.onRowClick)

        let uncheckableRows = Memo.useStable props.uncheckableRows

        // A row in uncheckableRows shows a disabled checkbox.
        let isRowSelectable =
            React.useMemo (
                (fun () -> fun pars -> uncheckableRows |> Array.contains (pars?id |> string) |> not),
                [| box uncheckableRows |]
            )

        let markedRow = props.markedRow

        // Returns an alternating class name from the row index within the current page, with the
        // class marked added for the marked row.
        let getRowClassName =
            React.useMemo (
                (fun () ->
                    fun (pars: obj) ->
                        let idx: int = pars?indexRelativeToCurrentPage
                        let stripe = if idx % 2 = 0 then "even" else "odd"

                        if markedRow = Some(pars?id |> string) then
                            $"%s{stripe} marked"
                        else
                            stripe
                ),
                [| box markedRow |]
            )

        let rowHeight = if props.growRows then box autoRowHeight else null

        let needle = query.Trim().ToLowerInvariant()

        let matchesQuery
            (r:
                {|
                    cells:
                        {|
                            field: string
                            value: string
                        |}[]
                    actions: ReactElement option
                |})
            =
            // only the cells the user sees: the grid hides the id column
            needle |> String.length = 0
            || r.cells
               |> Array.exists (fun cell -> cell.field <> "id" && cell.value.ToLowerInvariant().Contains needle)

        let rows =
            props.rows
            |> Array.filter (fun r ->
                match columnFilter with
                | None -> true
                | Some column ->
                    r.cells
                    |> Array.exists (fun cell ->
                        cell.field = column.field
                        && (state |> Array.isEmpty || state |> Array.exists ((=) cell.value))
                    )
            )
            |> Array.filter matchesQuery

        let filteredRows = rows

        // the controls above the list, the same for the cards and the grid; the grid has its own
        // toolbar below them
        let controls =
            ListToolbar.View
                {|
                    search = search
                    filter = filter
                    actions = props.actions
                |}

        let onSelectionChange =
            fun selectionModel ->
                let selType: string = selectionModel?``type``
                let ids: string[] = emitJsExpr selectionModel?ids "Array.from($0)"

                let selectedIds =
                    if selType = "exclude" then
                        let excludeSet = ids |> Set.ofArray

                        rows
                        |> Array.choose (fun r ->
                            r.cells |> Array.tryFind (fun c -> c.field = "id") |> Option.map _.value
                        )
                        |> Array.filter (fun id -> excludeSet |> Set.contains id |> not)
                        // checking all rows leaves out the rows that cannot be checked
                        |> Array.filter (fun id -> props.uncheckableRows |> Array.contains id |> not)
                    else
                        ids

                props.onSelectChange selectedIds

        let onSelectionChange = Memo.useStableFn onSelectionChange

        let gridRows =
            rows
            |> Array.map _.cells
            |> Array.map (Array.map _.value)
            |> Array.map props.rowCreate
            |> Memo.useStable

        let selectedIds = Memo.useStable props.selectedRows

        let selectedRows =
            React.useMemo (
                (fun () ->
                    let jsIds: obj = emitJsExpr selectedIds "new Set($0)"

                    {|
                        ``type`` = "include"
                        ids = jsIds
                    |}
                ),
                [| box selectedIds |]
            )

        let columnDefs = Memo.useStable props.columns

        // A column the user resized gets that width without its flex, so it keeps the width.
        let columns =
            React.useMemo (
                (fun () ->
                    columnDefs
                    |> Array.map (fun c ->
                        match c?field |> string with
                        | "id" -> createObj [ "field" ==> "id"; "hide" ==> true ]
                        | field ->
                            match widths |> Map.tryFind field with
                            | Some width -> emitJsExpr (c, width) "({...$0, width: $1, flex: undefined})"
                            | None -> c
                    )
                ),
                [| box columnDefs; box widths |]
            )

        let printRows =
            Memo.useStableFn (fun () -> props.onPrint |> Option.iter (fun handlePrint -> handlePrint filteredRows))

        let hasPrint = props.onPrint |> Option.isSome

        let slotProps =
            React.useMemo (
                (fun () ->
                    let onPrint = if hasPrint then Some printRows else None
                    createObj [ "toolbar" ==> {| onPrint = onPrint |} ]
                ),
                [| box hasPrint |]
            )

        if isMobile then
            let typedColumns =
                props.columns
                |> Array.map
                    unbox<
                        {|
                            field: string
                            headerName: string
                            width: int
                            filterable: bool
                            sortable: bool
                        |}
                     >

            {|
                columns = typedColumns
                rows = rows
                filter = Some(controls |> toReact)
                onRowClick = props.onRowClick
                markedRow = props.markedRow
                checkboxSelection = props.checkboxSelection
                checkboxNameField = props.checkboxNameField
                selectedRows = props.selectedRows
                uncheckableRows = props.uncheckableRows
                onSelectChange = props.onSelectChange
            |}
            |> CardTable
        else
            let slots = if props.showToolbar then toolbarSlots else createObj []

            let boxSx =
                {|
                    height = props.height
                    display = "flex"
                    flexDirection = "column"
                |}

            let containerSx =
                if props.growRows then
                    [| box boxSx; box growSx |] |> box
                else
                    box boxSx

            let gridWrapperStyle =
                {|
                    flex = 1
                    minHeight = 0
                    width = "100%"
                |}

            JSX.jsx
                $"""
            import {{ DataGrid }} from '@mui/x-data-grid';

            <Box sx={containerSx}>
                {controls}
                <div style={gridWrapperStyle}>
                    <DataGrid
                        sx={stripedSx}
                        getRowHeight={rowHeight}
                        showToolbar={props.showToolbar}
                        checkboxSelection={props.checkboxSelection}
                        disableRowSelectionOnClick
                        disableColumnFilter
                        rowSelectionModel = {selectedRows}
                        onRowSelectionModelChange = {onSelectionChange}
                        getRowClassName={getRowClassName}
                        isRowSelectable={isRowSelectable}
                        
                        rows={gridRows}
                        slots={slots}
                        slotProps={slotProps}
                        onRowClick={onRowClick}
                        hideFooter={not props.showFooter}
                        initialState={initialState}
                        onColumnWidthChange={onColumnWidthChange}
                        columns={columns}
                    />
                    </div>
            </Box>
            """
