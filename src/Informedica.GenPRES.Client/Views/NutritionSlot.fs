namespace Views


module Client = Informedica.GenPRES.Client.Core.Client
module Trail = Informedica.GenPRES.Client.Core.Trail
module QuantityField = Components.QuantityField
module TotalsView = Totals

#nowarn "1104"

/// Holds the logic of one nutrition slot, a nutrition order that the user composes on the nutrition page, shared by
/// the enteral and the parenteral layout: the messages of the slot, the lines the slot writes to the debug log of
/// state machine steps, a React hook that builds the controls from the order context of the slot, and the layout
/// of a slot that shows its fields on one row.
module NutritionSlot =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies

    open Fable.Core
    open Fable.Core.JsInterop
    open System.Text.RegularExpressions
    open Fable.React
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Models.Order
    open Elmish
    open Utils
    open FSharp.Core
    open OrderPlanMachine


    /// Whether a context is a nutrition order of one of the categories.
    let isOneOf (categories: NutritionCategory list) (ctx: OrderContext) =
        match OrderContext.nutritionCategory ctx with
        | Some category -> categories |> List.contains category
        | None -> false


    let enteral = [ NutritionCategory.EnteralFeeding; NutritionCategory.EnteralSupplement ]


    let parenteral =
        [
            NutritionCategory.TPN
            NutritionCategory.Lipid
            NutritionCategory.ElectrolyteGlucose
        ]


    /// Returns the order context a nutrition slot shows; None without patient data.
    let contextOf (slot: Client.SlotView) = slot.Context |> OrderContextMachine.OrderContextView.context


    let busySlotSx =
        {|
            position = "relative"
            width = "100%"
        |}


    /// Shows the content of a nutrition slot, or the summary of a section, with the busy layer over it while loading
    /// is true.
    let busySlot loading content =
        let busy = Components.Disabled.busyLayer loading

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        <Box sx={busySlotSx}>
            {content}
            {busy}
        </Box>
        """


    /// The width in pixels of the last column of a field row, which holds two icon buttons.
    let actionWidth = 80


    /// Lays out the reset button and the remove button of an order side by side.
    let rowActionsSx =
        {|
            display = "flex"
            alignItems = "center"
            gap = 1
        |}


    /// Shows the reset button and the remove button of an order side by side, for the end of its row.
    let rowActions (resetButton: JSX.Element) (removeButton: JSX.Element) =
        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        <Box sx={rowActionsSx}>
            {resetButton}
            {removeButton}
        </Box>
        """


    /// The least width of a field row whose second column has the width frequencyMinWidth and whose third column
    /// has the width doseQuantityMinWidth: the first item with the room for a severity mark, the second and the
    /// third column, the dose per time without buttons, the column of the action, and the gaps. A narrower row
    /// stacks its items in one column.
    let fieldRowWidth frequencyMinWidth doseQuantityMinWidth =
        200
        + QuantityField.markWidth
        + frequencyMinWidth
        + doseQuantityMinWidth
        + QuantityField.fieldWidthWithoutSlots
        + actionWidth
        + 4 * 16


    /// The container query that holds when a box is narrower than a field row whose second column has the width
    /// frequencyMinWidth and whose third column has the width doseQuantityMinWidth, so the field row stacks its
    /// items.
    let stackedQueryFor frequencyMinWidth doseQuantityMinWidth =
        $"@container (max-width: %i{fieldRowWidth frequencyMinWidth doseQuantityMinWidth - 1}px)"


    /// The container query that holds when a box is narrower than a field row with the frequency in its second
    /// column and the dose with all its buttons in its third column, so the field row stacks its items.
    let stackedQuery = stackedQueryFor QuantityField.fieldWidthInnerSlots QuantityField.fieldWidth


    /// The class of the box that lays out the items of a field row.
    let fieldRowClass = "field-row"


    /// Lays out the fields of a feeding, a supplement or a flush on one row: the first item, the frequency
    /// or the rate, the dose quantity, the dose per time and an action such as the remove button, so these
    /// orders share the same columns. An action that is null leaves its column empty.
    /// When the row is narrower than the items need, the first item and the action share the first line and
    /// every other item takes a full line below them; the items never wrap part of the way and never scroll
    /// sideways. A container query on the row width decides this, not the window width. A field that has no
    /// buttons here drops the room for them. The second column has at least the width frequencyMinWidth, the
    /// third column at least the width doseQuantityMinWidth.
    let fieldRowWith
        (frequencyMinWidth: int)
        (doseQuantityMinWidth: int)
        (first: JSX.Element)
        (frequency: JSX.Element)
        (doseQuantity: JSX.Element)
        (dosePerTime: JSX.Element)
        (action: JSX.Element)
        =
        let containerSx =
            {| QuantityField.dropUnusedSlotsSx with
                containerType = "inline-size"
                width = "100%"
            |}

        // In one column the items become a grid: the first item and the action share the first line, the
        // action centred on the first item, and every other item takes a full line below them.
        let flexSx =
            createObj
                [
                    "display" ==> "flex"
                    "flexWrap" ==> "nowrap"
                    "gap" ==> 2
                    "alignItems" ==> "flex-end"
                    stackedQueryFor frequencyMinWidth doseQuantityMinWidth
                    ==> createObj
                            [
                                "display" ==> "grid"
                                "gridTemplateColumns" ==> "minmax(0, 1fr) auto"
                                "alignItems" ==> "stretch"
                                "& > *" ==> {| gridColumn = "1 / -1" |}
                                "& > :first-child"
                                ==> {|
                                        gridColumn = "1"
                                        gridRow = "1"
                                    |}
                                "& > :last-child"
                                ==> {|
                                        gridColumn = "2"
                                        gridRow = "1"
                                        alignSelf = "center"
                                    |}
                            ]
                ]

        // The first item reserves the room for a severity mark, as the fields do, so all gaps look the
        // same.
        let itemSx =
            {|
                flex = "1 1 0%"
                minWidth = 200
                paddingRight = $"%i{QuantityField.markWidth}px"
                ``& .MuiFormControl-root`` = {| width = "100%" |}
                ``& .MuiAutocomplete-root`` = {| minWidth = "unset" |}
            |}

        // Each column has the least width of the widest form of its field, whatever buttons the field
        // shows: the frequency or the rate, and the dose, at the widths the caller gives; the dose per time
        // without buttons. Rows given the same widths get the same columns, so a feeding with a frequency and
        // its supplements line up. A continuous feeding has a wider rate column and a narrower dose column
        // than its supplements, so its columns do not line up with theirs.
        let columnSx minWidth =
            {|
                flex = "1 1 0%"
                minWidth = minWidth
            |}

        let frequencyItemSx = columnSx frequencyMinWidth
        let doseQuantityItemSx = columnSx doseQuantityMinWidth
        let dosePerTimeItemSx = columnSx QuantityField.fieldWidthWithoutSlots

        // The last column has the same width in every row, also when it is empty, so the columns of a
        // feeding and its supplements stay in line.
        let actionItemSx =
            {|
                flex = $"0 0 %i{actionWidth}px"
                display = "flex"
                justifyContent = "flex-end"
                alignItems = "center"
                minHeight = 40
            |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        <Box sx={containerSx}>
            <Box sx={flexSx} className={fieldRowClass}>
                <Box sx={itemSx}>
                    {first}
                </Box>
                <Box sx={frequencyItemSx}>
                    {frequency}
                </Box>
                <Box sx={doseQuantityItemSx}>
                    {doseQuantity}
                </Box>
                <Box sx={dosePerTimeItemSx}>
                    {dosePerTime}
                </Box>
                <Box sx={actionItemSx}>
                    {action}
                </Box>
            </Box>
        </Box>
        """


    /// Lays out a field row whose second column holds the frequency, at the least width of the frequency with its
    /// inner buttons, and whose third column holds the dose, at the least width of the dose with all its buttons.
    let fieldRow first frequency doseQuantity dosePerTime action =
        fieldRowWith
            QuantityField.fieldWidthInnerSlots
            QuantityField.fieldWidth
            first
            frequency
            doseQuantity
            dosePerTime
            action


    /// Holds the state, the messages and the update function of a nutrition slot: the selected component and the
    /// changes of the order.
    module private Elmish =


        /// The local state of the slot: the selected component. The order is not stored here; it
        /// comes from the order context of the slot.
        type State = { SelectedComponent: string option }

        type Msg =
            | ChangeComponent of string option
            | ChangeComponentOrderableQuantity of cmp: string * string option
            | ChangeComponentDoseQuantityAdjust of cmp: string * string option
            | ChangeOrderableDoseRate of string option
            | ChangeOrderableQuantity of string option
            | ChangeFrequency of string option
            | UpdateOrderScenario of OrderContext.Target option * string option
            | ResetOrderScenario
            // Rate steps
            | DecreaseDoseRateProperty of ntimes: int * useCalc: bool
            | IncreaseDoseRateProperty of ntimes: int * useCalc: bool
            | SetMinDoseRateProperty
            | SetMaxDoseRateProperty
            | SetMedianDoseRateProperty
            // Dose Quantity steps
            | ChangeOrderableDoseQuantity of string option
            | DecreaseDoseQuantityProperty of ntimes: int * useCalc: bool
            | IncreaseDoseQuantityProperty of ntimes: int * useCalc: bool
            | SetMinDoseQuantityProperty
            | SetMaxDoseQuantityProperty
            | SetMedianDoseQuantityProperty
            | SetDoseQuantityPercProperty of perc: int
            // Sets the dose to 100% of the total; the slot sends it by itself once the TPN is composed.
            | StartDoseQuantityPercProperty
            // Component Quantity steps (carries component name)
            | DecreaseComponentQuantityProperty of cmp: string * ntimes: int * useCalc: bool
            | IncreaseComponentQuantityProperty of cmp: string * ntimes: int * useCalc: bool
            | SetMinComponentQuantityProperty of cmp: string
            | SetMaxComponentQuantityProperty of cmp: string
            | SetMedianComponentQuantityProperty of cmp: string
            // Frequency steps
            | DecreaseFrequencyProperty
            | IncreaseFrequencyProperty
            | SetMinFrequencyProperty
            | SetMaxFrequencyProperty
            | SetMedianFrequencyProperty


        /// Creates the state with the selected component from the single scenario of the order
        /// context: the component of the previous render for the same order, else the component of
        /// the scenario, else the first component. Logs an error when there is more than one scenario.
        let init (kept: DialogTabPolicy.Tab option) (ctx: OrderContext) =
            if ctx.Scenarios |> Array.length > 1 then
                Logging.error "received multiple scenarios" ctx.Scenarios.Length

            let cmp =
                ctx.Scenarios
                |> Array.tryExactlyOne
                |> Option.bind (DialogTabPolicy.tab kept >> _.Component)

            { SelectedComponent = cmp }, Cmd.none


        let update
            updateOrderScenario
            resetOrderScenario
            (stepper:
                {|
                    setRateMin: OrderLoader -> unit
                    setRateDec: int * bool -> OrderLoader -> unit
                    setRateMed: OrderLoader -> unit
                    setRateInc: int * bool -> OrderLoader -> unit
                    setRateMax: OrderLoader -> unit

                    setDoseQtyMin: OrderLoader -> unit
                    setDoseQtyDec: int * bool -> OrderLoader -> unit
                    setDoseQtyMed: OrderLoader -> unit
                    setDoseQtyInc: int * bool -> OrderLoader -> unit
                    setDoseQtyMax: OrderLoader -> unit
                    setDoseQtyPerc: int -> OrderLoader -> unit

                    setComponentQtyMin: OrderLoader -> unit
                    setComponentQtyDec: int * bool -> OrderLoader -> unit
                    setComponentQtyMed: OrderLoader -> unit
                    setComponentQtyInc: int * bool -> OrderLoader -> unit
                    setComponentQtyMax: OrderLoader -> unit

                    setFreqMin: OrderLoader -> unit
                    setFreqDec: OrderLoader -> unit
                    setFreqMed: OrderLoader -> unit
                    setFreqInc: OrderLoader -> unit
                    setFreqMax: OrderLoader -> unit
                |})
            (shown: Order option)
            (msg: Msg)
            (state: State)
            : State * Cmd<Msg>
            =
            // Every change and step acts on the order shown, which comes from the order context of
            // the slot. The plan lane holds that order; the slot state does not.
            let handleStep step =
                match shown with
                | None -> state, Cmd.none
                | Some ord ->
                    OrderLoader.create state.SelectedComponent None ord |> step
                    state, Cmd.none

            let handleStepWithCmp cmpName step =
                match shown with
                | None -> state, Cmd.none
                | Some ord ->
                    OrderLoader.create (Some cmpName) None ord |> step
                    state, Cmd.none

            // Sends a selected value of a variable of the order shown as an update; does nothing
            // without an order.
            let pick target s =
                match shown with
                | Some _ -> state, Cmd.ofMsg (UpdateOrderScenario(Some target, s))
                | None -> state, Cmd.none

            match msg with

            | UpdateOrderScenario(target, s) ->
                match shown with
                | Some ord -> updateOrderScenario (OrderLoader.create state.SelectedComponent None ord) target s
                | None -> ()

                state, Cmd.none

            | ResetOrderScenario ->
                match shown with
                | Some ord -> OrderLoader.create state.SelectedComponent None ord |> resetOrderScenario
                | None -> ()

                state, Cmd.none

            | ChangeComponent cmp ->
                match cmp with
                | None -> state, Cmd.none
                | Some _ -> { state with SelectedComponent = cmp }, Cmd.none

            | ChangeComponentOrderableQuantity(cmpName, s) ->
                pick (OrderContext.Target.Component(cmpName, ComponentProperty.OrderableQuantity)) s
            | ChangeComponentDoseQuantityAdjust(cmpName, s) ->
                pick (OrderContext.Target.Component(cmpName, ComponentProperty.DoseQuantityAdjust)) s
            | ChangeOrderableDoseRate s -> pick (OrderContext.Target.Orderable OrderableProperty.DoseRate) s
            | ChangeOrderableQuantity s -> pick (OrderContext.Target.Orderable OrderableProperty.Quantity) s
            | ChangeFrequency s -> pick (OrderContext.Target.Schedule ScheduleProperty.Frequency) s
            | ChangeOrderableDoseQuantity s -> pick (OrderContext.Target.Orderable OrderableProperty.DoseQuantity) s

            // Rate steps
            | SetMinDoseRateProperty -> handleStep stepper.setRateMin
            | DecreaseDoseRateProperty(n, uc) -> handleStep (stepper.setRateDec (n, uc))
            | SetMedianDoseRateProperty -> handleStep stepper.setRateMed
            | IncreaseDoseRateProperty(n, uc) -> handleStep (stepper.setRateInc (n, uc))
            | SetMaxDoseRateProperty -> handleStep stepper.setRateMax

            // Dose Quantity steps
            | SetMinDoseQuantityProperty -> handleStep stepper.setDoseQtyMin
            | DecreaseDoseQuantityProperty(n, uc) -> handleStep (stepper.setDoseQtyDec (n, uc))
            | SetMedianDoseQuantityProperty -> handleStep stepper.setDoseQtyMed
            | IncreaseDoseQuantityProperty(n, uc) -> handleStep (stepper.setDoseQtyInc (n, uc))
            | SetMaxDoseQuantityProperty -> handleStep stepper.setDoseQtyMax
            | SetDoseQuantityPercProperty perc -> handleStep (stepper.setDoseQtyPerc perc)
            | StartDoseQuantityPercProperty -> handleStep (stepper.setDoseQtyPerc 100)

            // Component Quantity steps
            | SetMinComponentQuantityProperty cmp -> handleStepWithCmp cmp stepper.setComponentQtyMin
            | DecreaseComponentQuantityProperty(cmp, n, uc) ->
                handleStepWithCmp cmp (stepper.setComponentQtyDec (n, uc))
            | SetMedianComponentQuantityProperty cmp -> handleStepWithCmp cmp stepper.setComponentQtyMed
            | IncreaseComponentQuantityProperty(cmp, n, uc) ->
                handleStepWithCmp cmp (stepper.setComponentQtyInc (n, uc))
            | SetMaxComponentQuantityProperty cmp -> handleStepWithCmp cmp stepper.setComponentQtyMax

            // Frequency steps
            | SetMinFrequencyProperty -> handleStep stepper.setFreqMin
            | DecreaseFrequencyProperty -> handleStep stepper.setFreqDec
            | SetMedianFrequencyProperty -> handleStep stepper.setFreqMed
            | IncreaseFrequencyProperty -> handleStep stepper.setFreqInc
            | SetMaxFrequencyProperty -> handleStep stepper.setFreqMax


    open Elmish


    /// The kind of a message: a local change of the slot, a value change, a step, an update or a reset.
    [<RequireQualifiedAccess>]
    type private Kind =
        | Local
        | Change
        | Step of string
        | Update
        | Reset


    let private kindOf msg =
        match msg with
        | ChangeComponent _ -> Kind.Local
        | UpdateOrderScenario _ -> Kind.Update
        | ResetOrderScenario -> Kind.Reset
        | SetMinDoseRateProperty
        | SetMinDoseQuantityProperty
        | SetMinComponentQuantityProperty _
        | SetMinFrequencyProperty -> Kind.Step "min"
        | DecreaseDoseRateProperty _
        | DecreaseDoseQuantityProperty _
        | DecreaseComponentQuantityProperty _
        | DecreaseFrequencyProperty -> Kind.Step "dec"
        | SetMedianDoseRateProperty
        | SetMedianDoseQuantityProperty
        | SetMedianComponentQuantityProperty _
        | SetMedianFrequencyProperty -> Kind.Step "med"
        | IncreaseDoseRateProperty _
        | IncreaseDoseQuantityProperty _
        | IncreaseComponentQuantityProperty _
        | IncreaseFrequencyProperty -> Kind.Step "inc"
        | SetMaxDoseRateProperty
        | SetMaxDoseQuantityProperty
        | SetMaxComponentQuantityProperty _
        | SetMaxFrequencyProperty -> Kind.Step "max"
        | SetDoseQuantityPercProperty _
        | StartDoseQuantityPercProperty -> Kind.Step "perc"
        | _ -> Kind.Change


    /// Returns the field a message changes, with the component name for a component field; None for a
    /// message without a field.
    let private fieldOf msg =
        match msg with
        | ChangeComponentOrderableQuantity(cmp, _)
        | SetMinComponentQuantityProperty cmp
        | DecreaseComponentQuantityProperty(cmp, _, _)
        | SetMedianComponentQuantityProperty cmp
        | IncreaseComponentQuantityProperty(cmp, _, _)
        | SetMaxComponentQuantityProperty cmp -> Some $"compOrdQty %s{cmp}"
        | ChangeComponentDoseQuantityAdjust(cmp, _) -> Some $"compDoseQtyAdj %s{cmp}"
        | ChangeOrderableDoseRate _
        | SetMinDoseRateProperty
        | DecreaseDoseRateProperty _
        | SetMedianDoseRateProperty
        | IncreaseDoseRateProperty _
        | SetMaxDoseRateProperty -> Some "ordDoseRate"
        | ChangeOrderableDoseQuantity _
        | SetMinDoseQuantityProperty
        | DecreaseDoseQuantityProperty _
        | SetMedianDoseQuantityProperty
        | IncreaseDoseQuantityProperty _
        | SetMaxDoseQuantityProperty
        | SetDoseQuantityPercProperty _
        | StartDoseQuantityPercProperty -> Some "ordDoseQty"
        | ChangeOrderableQuantity _ -> Some "ordQty"
        | ChangeFrequency _
        | SetMinFrequencyProperty
        | DecreaseFrequencyProperty
        | SetMedianFrequencyProperty
        | IncreaseFrequencyProperty
        | SetMaxFrequencyProperty -> Some "frequency"
        | ChangeComponent _
        | UpdateOrderScenario _
        | ResetOrderScenario -> None


    /// Describes a message for the trail: its case, its value and its field.
    let private describeMsg msg =
        let value (s: string option) = s |> Option.defaultValue "none"

        let steps (n: int, useCalc: bool) = if useCalc then $"%i{n} calc" else $"%i{n}"

        let case =
            match msg with
            | ChangeComponent s -> $"ChangeComponent %s{value s}"
            | ChangeComponentOrderableQuantity(_, s) -> $"ChangeComponentOrderableQuantity %s{value s}"
            | ChangeComponentDoseQuantityAdjust(_, s) -> $"ChangeComponentDoseQuantityAdjust %s{value s}"
            | ChangeOrderableDoseRate s -> $"ChangeOrderableDoseRate %s{value s}"
            | ChangeOrderableQuantity s -> $"ChangeOrderableQuantity %s{value s}"
            | ChangeFrequency s -> $"ChangeFrequency %s{value s}"
            | ChangeOrderableDoseQuantity s -> $"ChangeOrderableDoseQuantity %s{value s}"
            | UpdateOrderScenario(_, s) -> $"UpdateOrderScenario %s{value s}"
            | ResetOrderScenario -> "ResetOrderScenario"
            | DecreaseDoseRateProperty(n, uc) -> $"DecreaseDoseRateProperty %s{steps (n, uc)}"
            | IncreaseDoseRateProperty(n, uc) -> $"IncreaseDoseRateProperty %s{steps (n, uc)}"
            | SetMinDoseRateProperty -> "SetMinDoseRateProperty"
            | SetMaxDoseRateProperty -> "SetMaxDoseRateProperty"
            | SetMedianDoseRateProperty -> "SetMedianDoseRateProperty"
            | DecreaseDoseQuantityProperty(n, uc) -> $"DecreaseDoseQuantityProperty %s{steps (n, uc)}"
            | IncreaseDoseQuantityProperty(n, uc) -> $"IncreaseDoseQuantityProperty %s{steps (n, uc)}"
            | SetMinDoseQuantityProperty -> "SetMinDoseQuantityProperty"
            | SetMaxDoseQuantityProperty -> "SetMaxDoseQuantityProperty"
            | SetMedianDoseQuantityProperty -> "SetMedianDoseQuantityProperty"
            | SetDoseQuantityPercProperty perc -> $"SetDoseQuantityPercProperty %i{perc}"
            | StartDoseQuantityPercProperty -> "StartDoseQuantityPercProperty 100 automatic"
            | DecreaseComponentQuantityProperty(_, n, uc) -> $"DecreaseComponentQuantityProperty %s{steps (n, uc)}"
            | IncreaseComponentQuantityProperty(_, n, uc) -> $"IncreaseComponentQuantityProperty %s{steps (n, uc)}"
            | SetMinComponentQuantityProperty _ -> "SetMinComponentQuantityProperty"
            | SetMaxComponentQuantityProperty _ -> "SetMaxComponentQuantityProperty"
            | SetMedianComponentQuantityProperty _ -> "SetMedianComponentQuantityProperty"
            | DecreaseFrequencyProperty -> "DecreaseFrequencyProperty"
            | IncreaseFrequencyProperty -> "IncreaseFrequencyProperty"
            | SetMinFrequencyProperty -> "SetMinFrequencyProperty"
            | SetMaxFrequencyProperty -> "SetMaxFrequencyProperty"
            | SetMedianFrequencyProperty -> "SetMedianFrequencyProperty"

        match fieldOf msg with
        | Some field -> $"%s{case} field %s{field}"
        | None -> case


    /// Describes the calls a message makes for the trail, given the order shown. Without an order shown,
    /// only an update makes a call.
    let private effectsOf (shown: Order option) msg =
        let shownId = shown |> Option.map (_.Id >> Trail.Part.shortId)

        match kindOf msg, shownId with
        | Kind.Local, _ -> []
        | Kind.Update, _ ->
            match msg with
            | UpdateOrderScenario _ ->
                let id = shownId |> Option.defaultValue "none"
                [ $"CallUpdate %s{id}" ]
            | _ -> []
        | _, None -> []
        | Kind.Reset, Some id -> [ $"CallReset %s{id}" ]
        | Kind.Change, Some _ -> [ "ofMsg UpdateOrderScenario" ]
        | Kind.Step step, Some _ ->
            let field = fieldOf msg |> Option.defaultValue "?"
            [ $"CallStep %s{field} %s{step}" ]


    /// Describes the local state of the slot for the trail: the selected component. A component step
    /// names its component in the message instead.
    let private describeState (state: State) =
        let cmp = state.SelectedComponent |> Option.defaultValue "none"
        $"selected %s{cmp}"


    let halfSize =
        {|
            xs = 12
            md = 6
        |}

    let cellSx =
        {|
            minWidth = 350
            ``& .MuiFormControl-root`` = {| width = "100%" |}
        |}

    let flexEndSx = {| alignItems = "flex-end" |}

    /// Makes an element the container whose width decides whether the component rows show their columns
    /// side by side.
    let columnsContainerSx = {| containerType = "inline-size" |}


    /// The least width of the quantity field of a component and of the total volume field.
    let cmpQtyMinWidth = 350


    /// The least width of a component row with its three columns side by side: the quantity column has 4.5
    /// of the 12 parts of the row and holds the quantity field with the room for its severity mark on
    /// its left, and the row has two gaps of 16px.
    let columnsMinWidth = (cmpQtyMinWidth + QuantityField.markWidth) * 12 * 2 / 9 + 2 * 16


    /// The container query that holds while the component rows show their columns side by side.
    let columnsQuery = $"@container (min-width: %i{columnsMinWidth}px)"


    /// Lays out a component row as a grid with its items under each other, and with its three columns side
    /// by side while the container is wide enough for them. The row has the given display while it stacks,
    /// so a row that only makes sense with the columns side by side can be hidden then.
    let cmpRowSxWith display alignItems =
        createObj
            [
                "display" ==> display
                "gridTemplateColumns" ==> "minmax(0, 1fr)"
                "gap" ==> 2
                "alignItems" ==> alignItems
                columnsQuery
                ==> {|
                        display = "grid"
                        gridTemplateColumns = "minmax(0, 3fr) minmax(0, 4.5fr) minmax(0, 4.5fr)"
                    |}
            ]


    // The component rows have three columns: name, quantity and range, the last two of equal width.
    // When the panel is narrower than the columns need, the columns stack. The width of the panel decides
    // this, not the width of the window, so an open side menu is taken into account.
    let cmpRowSx = cmpRowSxWith "grid" "center"


    // the administration row lines its fields up at the bottom
    let cmpRowEndSx = cmpRowSxWith "grid" "flex-end"


    // A quantity field ends with the room for its severity mark, so the middle column gets the same
    // padding on its left while the columns are side by side.
    let cmpMiddleSx = createObj [ columnsQuery ==> {| paddingLeft = $"%i{QuantityField.markWidth}px" |} ]

    // The controls in the right column take its full width, so they have equal widths; a field fits
    // the room for its severity mark within that width.
    let cmpRightSx = {| ``& .MuiFormControl-root`` = {| width = "100%" |} |}

    // the column headings only make sense while the columns stand side by side
    let cmpHeaderSx = cmpRowSxWith "none" "center"

    // The name is in the first column, so the caption of the field is hidden from sight. The caption
    // stays in the page for screen readers, and the field uses it as the id of its select.
    let cmpQtySx =
        {|
            minWidth = cmpQtyMinWidth
            ``& .MuiFormControl-root`` = {| width = "100%" |}
            ``& [data-part="label"]`` =
                {|
                    position = "absolute"
                    width = "1px"
                    height = "1px"
                    overflow = "hidden"
                    clip = "rect(0 0 0 0)"
                    whiteSpace = "nowrap"
                |}
        |}

    // When the columns stack, the headings are hidden, so the range shows its own caption.
    let cmpRangeCaptionSx = createObj [ "display" ==> "block"; columnsQuery ==> {| display = "none" |} ]

    let alignCenterSx = {| alignItems = "center" |}


    // the summary wraps onto more lines rather than clip a value at the header's edge
    let flexOverflowSx =
        {|
            display = "flex"
            flexWrap = "wrap"
            alignItems = "center"
            width = "100%"
        |}


    // the label of a section summary takes the same width in every section, so the totals after it start at the
    // same place; a longer label is cut off. On a phone, below the large breakpoint of 1200 pixels where only the
    // volume shows, the label is narrower, so the label and the volume fit on one line.
    let summaryLabelSx =
        {|
            width =
                {|
                    xs = "8rem"
                    lg = "12rem"
                |}
            flexShrink = 0
            overflow = "hidden"
            textOverflow = "ellipsis"
            whiteSpace = "nowrap"
        |}


    /// The section panel of the nutrition page that is open, None when all panels are closed, and the function that
    /// sets it. At most one panel is open at a time.
    type OpenPanel =
        {
            /// The part whose panel is open; None when all panels are closed.
            Open: NutritionPartPolicy.NutritionPart option
            /// Sets the part whose panel is open; None closes all panels.
            SetOpen: NutritionPartPolicy.NutritionPart option -> unit
        }


    /// The open section panel, provided by the nutrition page. Outside the page no panel is open.
    let openPanel =
        React.createContext (
            defaultValue =
                {
                    Open = None
                    SetOpen = ignore
                }
        )


    /// Returns whether the panel of a part is open, and a toggle. The toggle closes the panel when it is open.
    /// Otherwise the toggle opens the panel and closes the panel that was open.
    let usePanelOpen part =
        let panel = React.useContext openPanel
        let isOpen = panel.Open = Some part

        let toggle () = panel.SetOpen(if isOpen then None else Some part)

        isOpen, toggle


    // The cells of the totals share the width of the summary after its label equally, so the same total lines up in
    // a column across the summaries above each other. On a phone the single volume cell has no least width, so it does
    // not wrap below the label.
    let private totalCellSx =
        {|
            display = "inline-flex"
            flex = "1 1 0"
            minWidth =
                {|
                    xs = "0"
                    lg = "9rem"
                |}
        |}


    /// Shows the daily volume, energy, carbohydrate, protein and fat of the totals as chips, without the norm or its
    /// severity. On a phone only the volume shows. A total that is not calculated keeps an empty cell; nothing shows
    /// while the totals are not known.
    [<JSX.Component>]
    let TotalsChips
        (props:
            {|
                totals: Totals option
                localizationTerms: Deferred<string[][]>
            |})
        =
        let context: Global.Context = React.useContext Global.context
        let getTerm = Global.getLocalizedTerm props.localizationTerms context.Localization
        let isMobile = Mui.Hooks.useIsMobile ()

        // Each total as its item, with its short label.
        let shortLabels =
            [|
                TotalItem.Volume, Terms.``Totals Volume`` |> getTerm "VOL"
                TotalItem.Energy, Terms.``Totals Energy`` |> getTerm "ENG"
                TotalItem.Carbohydrate, Terms.``Totals Carbohydrate`` |> getTerm "CARB"
                TotalItem.Protein, Terms.``Totals Protein`` |> getTerm "PROT"
                TotalItem.Fat, Terms.``Totals Fat`` |> getTerm "FAT"
            |]

        // On a phone only the volume shows, so the summary stays one line high.
        let shown =
            if isMobile then
                shortLabels |> Array.truncate 1
            else
                shortLabels

        let cellOf totals (item, label) =
            let key = item |> TotalsDisplay.key

            let chip =
                match TotalsDisplay.itemValue totals item with
                | [||] -> null
                | items ->
                    Components.ValueChip.View
                        {|
                            value = items |> Array.map TextBlockDisplay.itemText |> String.concat " "
                            // A norm applies to the totals of all the orders, not to the totals of a part.
                            severity = Severity.Normal
                            label =
                                TotalsView.totalIcon item
                                |> Option.map (fun icon ->
                                    {|
                                        icon = icon
                                        text = label
                                    |}
                                )
                        |}

            JSX.jsx
                $"""
            import Box from '@mui/material/Box';

            <Box key={key} sx={totalCellSx}>
                {chip}
            </Box>
            """

        let cells =
            match props.totals with
            | None -> [||]
            | Some totals -> shown |> Array.map (cellOf totals)

        JSX.jsx
            $"""
        import React from 'react';

        <React.Fragment>
            {cells |> unbox<seq<ReactElement>> |> React.Fragment}
        </React.Fragment>
        """


    /// The controls of one slot, built from its order context and ready to be laid out.
    type Slot =
        {
            /// The slot's name, in the user's language.
            Label: string
            /// Whether the window is narrow: filters are scrolled, not typed into.
            IsMobile: bool
            /// The order of the single scenario of the order context; None otherwise.
            Order: Order option
            /// The composition filter.
            GenericFilter: JSX.Element
            /// The indication filter, when there is more than one indication.
            IndicationFilter: JSX.Element
            /// The dose type filter, once a composition and an indication are chosen: always for a TPN or lipid slot,
            /// otherwise when there is more than one dose type.
            DoseTypeFilter: JSX.Element
            /// The frequency field, for an order given in doses.
            FrequencyControl: JSX.Element
            /// The field of the quantity given per dose.
            DoseQuantityControl: JSX.Element
            /// The adjusted dose per time, read-only.
            DosePerTimeAdjustDisplay: JSX.Element
            /// Builds a read-only field with a label and a value text, in the style of the dose per time.
            FixedDisplay: string -> string -> JSX.Element
            /// The rate and the time side by side, for a timed or continuous order.
            RateControl: JSX.Element
            /// The rate field alone, at the least width of the fields, for a timed or continuous
            /// order.
            RateField: JSX.Element
            /// The run time of the order alone, read-only, at the least width of the fields, for a timed
            /// or continuous order.
            TimeDisplay: JSX.Element
            /// The headings above the component rows.
            ComponentHeader: JSX.Element
            /// A row per component: its name, its quantity and the recommended range.
            ComponentRows: JSX.Element[]
            /// The heading above the administration fields.
            AdministrationHeading: JSX.Element
            /// The icon button that discards the changes to the order; null while there is no order.
            ResetButton: JSX.Element
            /// Sets the dose quantity to a percentage of the total.
            SetDoseQuantityPerc: int -> unit
            /// Whether the intake slider can set the dose: the TPN is composed and its dose count has
            /// a single value.
            CanSetDoseShare: bool
            /// The dose as a percentage of the total, when both have a single value.
            DoseQuantityShare: decimal option
            /// The notice that shows the share of the total while the TPN dose is less than 100% of the
            /// total, with an action that sets the dose to 100%.
            CompositionNotice: JSX.Element
            /// The warning shown when the order is locked in the plan, or when the rules give more than
            /// one scenario so no order can be shown; otherwise the notice that asks to choose the preparation,
            /// when the dose is chosen and the preparation is not solved.
            ScenarioNotice: JSX.Element
            /// The component that sets the dose of a composed TPN to 100% of the total while nothing waits. It shows
            /// nothing; the view of the order renders it once.
            IntakeStart: JSX.Element
        }


    /// Runs start after a render in which the order context or the wait changed, while nothing waits: waits is false
    /// and no quantity field counts its step clicks. Shows nothing. The component reads the count for the slot, so a
    /// count does not render the slot again.
    [<JSX.Component>]
    let IntakeStart
        (props:
            {|
                context: OrderContext
                waits: bool
                start: unit -> unit
            |})
        =
        let counting = React.useContext Global.counting
        let waits = props.waits || counting.Counting

        React.useEffect (
            (fun () ->
                if not waits then
                    props.start ()
            ),
            [| box props.context; box waits |]
        )

        Unchecked.defaultof<JSX.Element>


    /// Builds the controls of a slot from its order context; every change is sent as a command. This
    /// is a React hook: call it at the top of a component on every render.
    let useSlot
        (props:
            {|
                nutritionContext: OrderContext
                // The order plan, used to check whether the order context is locked and whether the
                // intake slider can set the dose.
                plan: OrderPlan
                // Sends a command for the order context of the slot.
                evaluateContext: string * Api.OrderViewCommand -> unit
                // Called when the recalculation list closes without a selection.
                planRestore: unit -> unit
                localizationTerms: Deferred<string[][]>
                // True while a request that changes the page is under way; the slot then sends
                // nothing on its own.
                busy: bool
                // the least width of the frequency, dose and dose per time fields
                fieldMinWidth: int option
            |})
        =
        let context: Global.Context = React.useContext Global.context
        let lang = context.Localization
        let getTerm = Global.getLocalizedTerm props.localizationTerms lang
        let recommendedRange = Terms.``Nutrition Recommended Range`` |> getTerm "Recommended range"

        let ctx = props.nutritionContext
        let ncId = props.nutritionContext.Id

        let label =
            let name = OrderContextText.label ctx

            match OrderContext.nutritionCategory ctx with
            | Some NutritionCategory.EnteralFeeding -> Terms.``Nutrition Enteral Feeding`` |> getTerm name
            | Some NutritionCategory.EnteralSupplement -> Terms.``Nutrition Enteral Supplement`` |> getTerm name
            | Some NutritionCategory.TPN -> Terms.``Nutrition TPN Protein`` |> getTerm name
            | Some NutritionCategory.Lipid -> Terms.``Nutrition TPN Lipid`` |> getTerm name
            | Some NutritionCategory.ElectrolyteGlucose -> Terms.``Nutrition Electrolytes Glucose`` |> getTerm name
            | Some NutritionCategory.ContinuousFlush -> Terms.``Nutrition Continuous Flush`` |> getTerm name
            | Some NutritionCategory.DiscontinuousFlush -> Terms.``Nutrition Discontinuous Flush`` |> getTerm name
            | None -> name

        let isMobile = Mui.Hooks.useIsMobile ()

        let markOf = ViewHelpers.markOf lang

        let evaluate cmd = props.evaluateContext (ncId, cmd)

        // Sends a filter selection as its index in the options of the field, and an emptied field as
        // a clear. A value the field does not offer is a bug: it is logged and not sent.
        let pickFilter field (options: 'a[]) (picked: 'a option) =
            PickPolicy.filterCommand field options picked
            |> ViewHelpers.sendPick evaluate picked

        let genericChange s = pickFilter OrderContext.Generic ctx.Filter.Generics s

        let indicationChange s = pickFilter OrderContext.Indication ctx.Filter.Indications s

        let doseTypeChange s =
            let dt = s |> Option.map DoseTypeText.doseTypeFromString
            pickFilter OrderContext.DoseType ctx.Filter.DoseTypes dt

        // Picks the dose type by its description. A description that matches no dose type on offer becomes
        // NoDoseType, which the filter does not offer and so does not send.
        let doseTypeDescriptionChange s =
            let dt =
                s
                |> Option.map (fun s ->
                    ctx.Filter.DoseTypes
                    |> Array.tryFind (DoseTypeText.doseTypeToDescription >> (=) s)
                    |> Option.defaultValue NoDoseType
                )

            pickFilter OrderContext.DoseType ctx.Filter.DoseTypes dt

        // Sends a selected value as its index in the values of the order variable. A value the order
        // does not offer, or a change without a matching field, is logged as a warning and not sent.
        let updateOrderScenario (ol: OrderLoader) target (s: string option) =
            let located =
                target
                |> Option.bind (fun t -> ol.Order |> OrderContext.Target.tryGet t |> Option.map (fun v -> t, v))

            match located, s with
            | Some(t, ovar), Some key ->
                match OrderContext.values ovar |> Array.tryFindIndex ((=) key) with
                | Some n -> evaluate (IntentPolicy.setNthCommand t n)
                | None -> Logging.warning "a value the field does not offer is not sent" key
            | _ -> Logging.warning "a change no field holds is not sent" s

        let resetOrderScenario (_ol: OrderLoader) = evaluate Api.OrderViewCommand.ResetOrderScenario

        let stepper =
            let create cmd = fun (_: OrderLoader) -> evaluate cmd

            let createWithN cmd = fun (n, uc) (_: OrderLoader) -> evaluate (cmd (n, uc))

            let createWithCmp cmd =
                fun (ol: OrderLoader) -> ol.Component |> Option.iter (cmd >> evaluate)

            let createWithCmpN cmd =
                fun (n, uc) (ol: OrderLoader) -> ol.Component |> Option.iter (fun c -> evaluate (cmd (c, n, uc)))

            {|
                // Dose Rate
                setRateMin = create Api.OrderViewCommand.SetMinOrderableDoseRateProperty
                setRateDec = createWithN Api.OrderViewCommand.DecreaseOrderableDoseRateProperty
                setRateMed = create Api.OrderViewCommand.SetMedianOrderableDoseRateProperty
                setRateInc = createWithN Api.OrderViewCommand.IncreaseOrderableDoseRateProperty
                setRateMax = create Api.OrderViewCommand.SetMaxOrderableDoseRateProperty
                // Dose Quantity
                setDoseQtyMin = create Api.OrderViewCommand.SetMinOrderableDoseQuantityProperty
                setDoseQtyDec = createWithN Api.OrderViewCommand.DecreaseOrderableDoseQuantityProperty
                setDoseQtyMed = create Api.OrderViewCommand.SetMedianOrderableDoseQuantityProperty
                setDoseQtyInc = createWithN Api.OrderViewCommand.IncreaseOrderableDoseQuantityProperty
                setDoseQtyMax = create Api.OrderViewCommand.SetMaxOrderableDoseQuantityProperty
                setDoseQtyPerc = fun perc -> create (Api.OrderViewCommand.SetOrderableDoseQuantityPercProperty perc)
                // Component Quantity
                setComponentQtyMin = createWithCmp Api.OrderViewCommand.SetMinComponentOrderableQuantityProperty
                setComponentQtyDec = createWithCmpN Api.OrderViewCommand.DecreaseComponentOrderableQuantityProperty
                setComponentQtyMed = createWithCmp Api.OrderViewCommand.SetMedianComponentOrderableQuantityProperty
                setComponentQtyInc = createWithCmpN Api.OrderViewCommand.IncreaseComponentOrderableQuantityProperty
                setComponentQtyMax = createWithCmp Api.OrderViewCommand.SetMaxComponentOrderableQuantityProperty
                // Frequency
                setFreqMin = create Api.OrderViewCommand.SetMinScheduleFrequencyProperty
                setFreqDec = create Api.OrderViewCommand.DecreaseScheduleFrequencyProperty
                setFreqMed = create Api.OrderViewCommand.SetMedianScheduleFrequencyProperty
                setFreqInc = create Api.OrderViewCommand.IncreaseScheduleFrequencyProperty
                setFreqMax = create Api.OrderViewCommand.SetMaxScheduleFrequencyProperty
            |}

        // The order of the single scenario of the order context; None otherwise.
        let shownOrder = ctx.Scenarios |> Array.tryExactlyOne |> Option.map _.Order

        let updateTraced msg state =
            let next, cmd = update updateOrderScenario resetOrderScenario stepper shownOrder msg state

            StepTrail.record (fun no at ->
                Trail.step "Nutrition" describeMsg id describeState no at msg (next, effectsOf shownOrder msg)
            )

            next, cmd

        // The selected component of the last render, so a server answer for the same order keeps
        // the selection.
        let kept = React.useRef<DialogTabPolicy.Tab option> None

        let state, dispatch = React.useElmish (init kept.current ctx, updateTraced, [| box ctx |])

        kept.current <-
            shownOrder
            |> Option.map (fun ord ->
                {
                    OrderId = ord.Id
                    Component = state.SelectedComponent
                    Item = None
                }
                : DialogTabPolicy.Tab
            )

        // A locked order takes no input: its fields wait as during a request, and so does the intake
        // effect, which sends without a click.
        let isLocked = PlanContextPolicy.locked props.plan ctx
        let fieldsWait = props.busy || isLocked

        // The page stays enabled while a field counts its step clicks, because the counting field is
        // on the page; the controls that send a request wait for the count. The fields use fieldsWait,
        // without the count, because the counting field must see its own request go out and come back.
        // Each control that waits for the count reads the count itself, so a count does not render the slot
        // again.
        let waitsForCount control =
            Components.CountWait.View
                {|
                    waits = fieldsWait
                    control = control
                |}

        let texts = ViewHelpers.quantityFieldTexts getTerm
        let select = ViewHelpers.orderSelect texts true fieldsWait

        let isTpn = ctx |> isOneOf [ NutritionCategory.TPN ]

        // The order and composition for which the dose was last set to 100% of the total.
        let sentFor = React.useRef (None: (string * decimal option[]) option)

        // Once the TPN is composed, its dose is set to 100% of the total, so the dose count has a
        // single value and the intake slider can take over. IntakeStart runs this while nothing waits.
        let startIntake () =
            match shownOrder with
            | Some ord when isTpn ->
                match ord |> IntakePolicy.start sentFor.current with
                | IntakePolicy.Start.Clear -> sentFor.current <- None
                | IntakePolicy.Start.Wait -> ()
                | IntakePolicy.Start.Send key ->
                    sentFor.current <- Some key
                    // Runs the update directly: a dispatch from this effect reaches the program that
                    // useElmish is replacing.
                    updateTraced StartDoseQuantityPercProperty state |> ignore
            | _ -> ()

        // While the TPN dose is less than 100% of the total, a notice shows the share and offers to set
        // the dose to 100%.
        let isDoseBelowTotal = isTpn && shownOrder |> Option.exists IntakePolicy.isDoseBelowTotal

        // The dose share as the intake slider shows it, or empty without a share. A text is compared by
        // value, so the effect below sees a change of the share and not a new object on every render.
        let doseShareText =
            shownOrder
            |> Option.bind IntakePolicy.doseShare
            |> Option.map (NumberText.ofDecimal lang 3)
            |> Option.defaultValue ""

        // the notice of the dose share may be dismissed; it comes back when the dose drops below the
        // total again or the dose share changes
        let shareNoticeDismissed, setShareNoticeDismissed = React.useState false

        React.useEffect ((fun () -> setShareNoticeDismissed false), [| box isDoseBelowTotal; box doseShareText |])

        let componentSelect = ViewHelpers.orderSelect texts true fieldsWait

        // Builds the recalculation of a field; it is allowed when the intent policy allows it for the
        // order shown.
        let reCalcOf target : ViewHelpers.ReCalc =
            {|
                allowed = shownOrder |> Option.exists (IntentPolicy.isReCalcAllowed target)
                reCalc = fun () -> evaluate (IntentPolicy.reCalcCommand target)
                restore = props.planRestore
                busy = fieldsWait
            |}
        // A read-only value has no clear button.
        let display = ViewHelpers.orderFixed texts true fieldsWait
        // The filters of a locked order show the selection and take no input. A selection is sent at
        // once, so the filters also wait during a request and while a field counts its step clicks,
        // because a request under way drops the command that follows it.
        let filterSelect lbl selected change xs =
            waitsForCount (fun waiting -> xs |> Components.FilterSelect.scrollWhen (not waiting) lbl selected change)

        let responsiveFilter lbl selected change xs =
            waitsForCount (fun waiting ->
                xs
                |> Components.FilterSelect.responsiveWhen (not waiting) isMobile lbl selected change
            )

        let displayOrder = shownOrder

        let diluentChange s =
            PickPolicy.diluentCommand ctx.Filter.Diluents s
            |> ViewHelpers.sendPick evaluate s

        let componentRows =
            match displayOrder with
            | Some ord ->
                let cmps = ord.Orderable.Components
                let diluent = ctx.Scenarios |> Array.tryExactlyOne |> Option.bind _.Diluent

                let rows =
                    CompositionPolicy.rows
                        ctx.Filter.DoseRuleComponents
                        (cmps |> Array.map _.Name)
                        ctx.Filter.Components
                        diluent
                        ctx.Filter.Diluents

                let componentName color (name: string) =
                    JSX.jsx
                        $"""
                    import Typography from '@mui/material/Typography';
                    <Typography variant="body1" color={color}>{name}</Typography>
                    """

                let checkbox name inOrder =
                    let toggle _ =
                        CompositionPolicy.toggle ctx.Filter.Components rows name |> evaluate

                    let color = if inOrder then "text.primary" else "text.disabled"

                    waitsForCount (fun waiting ->
                        JSX.jsx
                            $"""
                        import Stack from '@mui/material/Stack';
                        import Checkbox from '@mui/material/Checkbox';
                        <Stack direction="row" sx={alignCenterSx}>
                            <Checkbox checked={inOrder} disabled={waiting} onChange={toggle} />
                            {componentName color name}
                        </Stack>
                        """
                    )

                let diluentSelect name choices =
                    waitsForCount (fun waiting ->
                        Components.PickField.View
                            {|
                                label = Terms.Diluent |> getTerm "Diluent"
                                options = choices |> Array.map (fun s -> s, s)
                                selected = Some name
                                onChange = diluentChange
                                clearable = false
                                isLoading = false
                                enabled = not waiting
                                shape = Components.PickField.Shape.Scroll
                            |}
                    )

                // A row for a component of the order: the label cell, the quantity field and the range.
                let componentRow (cmp: Component) labelCell =
                    let qtyVals = cmp.OrderableQuantity |> OrderDisplay.OrderVariable.valueTextsByIncrement lang

                    let nav =
                        let cmpName = cmp.Name

                        let mode =
                            cmp.OrderableQuantity
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.ComponentQuantity ord

                        ViewHelpers.createStepper
                            dispatch
                            mode
                            (cmp.OrderableQuantity |> StepPolicy.hasLargeStep)
                            (SetMinComponentQuantityProperty cmpName)
                            (fun (n, uc) -> DecreaseComponentQuantityProperty(cmpName, n, uc))
                            (SetMedianComponentQuantityProperty cmpName)
                            (fun (n, uc) -> IncreaseComponentQuantityProperty(cmpName, n, uc))
                            (SetMaxComponentQuantityProperty cmpName)
                            (cmp.OrderableQuantity |> StepPolicy.step (NumberText.exact lang))
                            (cmp.OrderableQuantity |> StepPolicy.largeStepText lang)

                    let qtyWarning = cmp.OrderableQuantity |> markOf

                    // The label is hidden from sight but stays in the page, because the field uses it
                    // as the id of its select.
                    let qtyLabel = cmp.OrderableQuantity |> OrderDisplay.OrderVariable.label cmp.Name

                    let qtyControl =
                        componentSelect
                            false
                            qtyLabel
                            None
                            (fun s -> ChangeComponentOrderableQuantity(cmp.Name, s) |> dispatch)
                            nav
                            qtyWarning
                            (reCalcOf (OrderContext.Target.Component(cmp.Name, ComponentProperty.OrderableQuantity)))
                            (Some cmpQtyMinWidth)
                            qtyVals

                    // the range the solver calculated for the component's quantity, from the rules
                    // that bound it
                    let range, rangeCaption =
                        match
                            cmp.OrderableQuantity.CalculatedConstraints
                            |> OrderDisplay.Variable.renderValue
                                lang
                                (cmp.OrderableQuantity |> OrderDisplay.OrderVariable.precision)
                        with
                        | "" -> "", ""
                        | r -> $"(%s{r})", recommendedRange

                    JSX.jsx
                        $"""
                    import Box from '@mui/material/Box';
                    import Typography from '@mui/material/Typography';
                    <Box sx={cmpRowSx}>
                        <Box>
                            {labelCell}
                        </Box>
                        <Box sx={cmpMiddleSx}>
                            <Box sx={cmpQtySx}>
                                {qtyControl}
                            </Box>
                        </Box>
                        <Box>
                            <Typography variant="caption" color="text.secondary" sx={cmpRangeCaptionSx}>{rangeCaption}</Typography>
                            <Typography variant="body1" color="text.primary">{range}</Typography>
                        </Box>
                    </Box>
                    """

                // A row for an additive that is not in the order: only its checkbox and its name.
                let leftOutRow labelCell =
                    JSX.jsx
                        $"""
                    import Box from '@mui/material/Box';
                    <Box sx={cmpRowSx}>
                        <Box>
                            {labelCell}
                        </Box>
                    </Box>
                    """

                let componentOf name = cmps |> Array.tryFind (fun c -> c.Name = name)

                rows
                |> Array.choose (
                    function
                    | CompositionPolicy.Row.Fixed name
                    | CompositionPolicy.Row.Diluent(name, [||]) ->
                        componentOf name
                        |> Option.map (fun cmp -> componentRow cmp (componentName "text.primary" name))
                    | CompositionPolicy.Row.Additive(name, true) ->
                        componentOf name
                        |> Option.map (fun cmp -> componentRow cmp (checkbox name true))
                    | CompositionPolicy.Row.Additive(name, false) -> Some(leftOutRow (checkbox name false))
                    | CompositionPolicy.Row.Diluent(name, choices) ->
                        componentOf name
                        |> Option.map (fun cmp -> componentRow cmp (diluentSelect name choices))
                )
            | None -> [| null |]

        let selectMinWidth = props.fieldMinWidth

        let doseQtyControl =
            match displayOrder with
            | Some ord ->
                let severity = ord.Orderable.Dose.Quantity |> markOf

                let label =
                    ord.Orderable.Dose.Quantity
                    |> OrderDisplay.OrderVariable.label (Terms.``Order Dose Quantity`` |> getTerm "dose quantity")

                let vals =
                    ord.Orderable.Dose.Quantity
                    |> OrderDisplay.OrderVariable.valueTextsByIncrement lang

                let doseQtyNav =
                    ViewHelpers.createDoseQtyStepper
                        lang
                        dispatch
                        ord
                        SetMinDoseQuantityProperty
                        DecreaseDoseQuantityProperty
                        SetMedianDoseQuantityProperty
                        IncreaseDoseQuantityProperty
                        SetMaxDoseQuantityProperty

                select
                    false
                    label
                    None
                    (ChangeOrderableDoseQuantity >> dispatch)
                    doseQtyNav
                    severity
                    (reCalcOf (OrderContext.Target.Orderable OrderableProperty.DoseQuantity))
                    selectMinWidth
                    vals
            | None -> null

        let dosePerTimeAdjDisplay =
            match displayOrder with
            | Some ord ->
                ord.Orderable.Dose.PerTimeAdjust
                |> ViewHelpers.ovarDisplay lang display "dosering" selectMinWidth
            | None -> null

        let frequencyControl =
            match displayOrder with
            | Some ord when ord.Schedule.IsDiscontinuous || ord.Schedule.IsTimed ->
                let severity = ord.Schedule.Frequency |> markOf
                let label = ord.Schedule.Frequency |> OrderDisplay.OrderVariable.label "frequentie"
                let freqVals = ord.Schedule.Frequency |> OrderDisplay.OrderVariable.valueTextsByIncrement lang

                let freqNav =
                    let mode =
                        ord.Schedule.Frequency
                        |> QuantityModePolicy.decideFor QuantityModePolicy.Field.Frequency ord

                    ViewHelpers.frequencyStepper
                        dispatch
                        mode
                        SetMinFrequencyProperty
                        DecreaseFrequencyProperty
                        SetMedianFrequencyProperty
                        IncreaseFrequencyProperty
                        SetMaxFrequencyProperty

                select
                    false
                    label
                    None
                    (ChangeFrequency >> dispatch)
                    freqNav
                    severity
                    (reCalcOf (OrderContext.Target.Schedule ScheduleProperty.Frequency))
                    selectMinWidth
                    freqVals
            | _ -> null

        let genericFilter =
            let sel = ctx.Filter.Generic
            let items = ctx.Filter.Generics
            let lbl = Terms.Composition |> getTerm "Composition"

            items |> responsiveFilter lbl sel genericChange

        let isTimedOrContinuous (ord: Order) = ord.Schedule.IsTimed || ord.Schedule.IsContinuous

        // the rate field, for a timed or continuous order
        let rateField minWidth =
            match displayOrder with
            | Some ord when ord |> isTimedOrContinuous ->
                let nav =
                    let mode =
                        ord.Orderable.Dose.Rate
                        |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseRate ord

                    ViewHelpers.doseRateStepper
                        lang
                        dispatch
                        mode
                        ord.Orderable.Dose.Rate
                        SetMinDoseRateProperty
                        DecreaseDoseRateProperty
                        SetMedianDoseRateProperty
                        IncreaseDoseRateProperty
                        SetMaxDoseRateProperty

                let severity = ord.Orderable.Dose.Rate |> markOf
                let label = ord.Orderable.Dose.Rate |> OrderDisplay.OrderVariable.label "infuussnelheid"

                match ord |> FieldOpenPolicy.rateField lang with
                | FieldOpenPolicy.RateField.Choosable xs ->
                    xs
                    |> select
                        false
                        label
                        None
                        (ChangeOrderableDoseRate >> dispatch)
                        nav
                        severity
                        (reCalcOf (OrderContext.Target.Orderable OrderableProperty.DoseRate))
                        minWidth
                | FieldOpenPolicy.RateField.ReadOnly xs ->
                    xs |> display false label None ignore QuantityField.Fixed severity minWidth
            | _ -> null

        // The run time of the order, read-only, for a timed or continuous order.
        let timeDisplay minWidth =
            match displayOrder with
            | Some ord when ord |> isTimedOrContinuous ->
                ord.Schedule.Time |> ViewHelpers.ovarDisplay lang display "looptijd" minWidth
            | _ -> null

        let rateControl =
            match displayOrder with
            | Some ord when ord |> isTimedOrContinuous ->
                let rateDisplay = rateField (Some 400)
                let timeDisplay = timeDisplay (Some 400)

                JSX.jsx
                    $"""
                import Grid from '@mui/material/Grid';
                import Box from '@mui/material/Box';
                <Grid container spacing={{2}} sx={flexEndSx}>
                    <Grid size={halfSize}>
                        <Box sx={cellSx}>
                            {rateDisplay}
                        </Box>
                    </Grid>
                    <Grid size={halfSize}>
                        <Box sx={cellSx}>
                            {timeDisplay}
                        </Box>
                    </Grid>
                </Grid>
                """
            | _ -> null

        let onClickReset = fun () -> ResetOrderScenario |> dispatch

        let heading label =
            Components.SectionHeading.View
                {|
                    label = label
                    action = None
                |}

        let administrationDivider = Terms.``Prescribe Administration`` |> getTerm "Administration" |> heading

        let componentHeading = Terms.``Nutrition Component`` |> getTerm "Component" |> heading
        let quantityHeading = Terms.``Nutrition Quantity`` |> getTerm "Quantity" |> heading
        let rangeHeading = recommendedRange |> heading

        let headerRow =
            JSX.jsx
                $"""
            import Box from '@mui/material/Box';
            <Box sx={cmpHeaderSx}>
                <Box>
                    {componentHeading}
                </Box>
                <Box sx={cmpMiddleSx}>
                    {quantityHeading}
                </Box>
                <Box>
                    {rangeHeading}
                </Box>
            </Box>
            """

        // The reset discards the changes to the order. It stands beside the remove button at the end of the row
        // of the order, so each order, a supplement included, has a reset of its own.
        let resetButton =
            match displayOrder with
            | Some _ ->
                let resetLabel = Terms.Reset |> getTerm "Reset"

                // A mouse press does not move the focus, so a field being edited does not blur and start a
                // request before the click arrives.
                let keepFocus (e: Browser.Types.MouseEvent) = e.preventDefault ()

                waitsForCount (fun waiting ->
                    JSX.jsx
                        $"""
                    import IconButton from '@mui/material/IconButton';
                    import RefreshIcon from '@mui/icons-material/Refresh';
                    <IconButton
                        size="small"
                        aria-label={resetLabel}
                        disabled={waiting}
                        onClick={onClickReset}
                        onMouseDown={keepFocus}
                    >
                        <RefreshIcon fontSize="small" />
                    </IconButton>
                    """
                )
            | None -> null

        // The text of the dose share with the share in bold. The percent sign after the placeholder,
        // with or without a space before it, is in bold with the share. A text without the placeholder is shown as
        // it is.
        let doseShareMessage =
            let text =
                Terms.``Nutrition Dose Share``
                |> getTerm "The dose quantity is {0}% of the total."

            let m = Regex.Match(text, @"\{0\}(\s?%)?")

            if m.Success then
                let before = text.Substring(0, m.Index)
                let share = doseShareText + m.Groups[1].Value
                let after = text.Substring(m.Index + m.Length)

                JSX.jsx $"""<>{before}<b>{share}</b>{after}</>"""
            else
                JSX.jsx $"""<>{text}</>"""

        let setDoseTo100Text = Terms.``Nutrition Set Dose To 100`` |> getTerm "Set to 100%"

        // Sets the dose to 100% of the total as the intake slider does.
        let setDoseTo100 () = SetDoseQuantityPercProperty 100 |> dispatch

        // padding, because the Stack the notice sits in sets the top margin of its children
        let compositionNoticeSx = {| paddingTop = 1 |}

        let compositionNotice =
            if isDoseBelowTotal && not shareNoticeDismissed then
                let notice =
                    waitsForCount (fun waiting ->
                        Components.Notice.ElementView
                            {|
                                kind = Components.Notice.Kind.Info
                                title = None
                                message = doseShareMessage
                                action =
                                    Some
                                        {|
                                            label = setDoseTo100Text
                                            onClick = setDoseTo100
                                            disabled = waiting
                                        |}
                                onClose = Some(fun () -> setShareNoticeDismissed true)
                            |}
                    )

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                <Box sx={compositionNoticeSx}>{notice}</Box>
                """
            else
                null

        // With a single scenario, the term of the notice that asks to choose the preparation, once the dose is
        // chosen and the preparation is still not solved, because until then the order cannot be prescribed.
        let preparationNotice =
            ctx
            |> OrderContext.contribution
            |> Option.bind (_.Order >> ScenarioNoticePolicy.preparationNotice)

        // Warns that the order is locked in the plan, or that the rules give more than one scenario,
        // so no order is shown. Otherwise asks to choose the preparation when preparationNotice has a term.
        let scenarioNotice =
            if isLocked then
                Components.Notice.View
                    {|
                        kind = Components.Notice.Kind.Warning
                        title = None
                        message =
                            Terms.``Plan Context Locked``
                            |> getTerm (SigningPolicy.english Terms.``Plan Context Locked``)
                        action = None
                        onClose = None
                    |}
            elif ctx.Scenarios |> Array.length > 1 then
                Components.Notice.View
                    {|
                        kind = Components.Notice.Kind.Warning
                        title = None
                        message =
                            Terms.``Nutrition Several Rules``
                            |> getTerm "More than one rule was found for this choice, so no order can be shown"
                        action = None
                        onClose = None
                    |}
            else
                match preparationNotice with
                | Some term ->
                    Components.Notice.View
                        {|
                            kind = Components.Notice.Kind.Info
                            title = None
                            message = term |> getTerm (ScenarioNoticePolicy.english term)
                            action = None
                            onClose = None
                        |}
                | None -> null

        let canSetDoseShare = PlanContextPolicy.canSetDoseShare props.plan ctx

        let indicationFilter =
            if ctx.Filter.Generic.IsNone || ctx.Filter.Indications |> Array.length <= 1 then
                null
            else
                let sel = ctx.Filter.Indication
                let items = ctx.Filter.Indications
                let lbl = Terms.Indication |> getTerm "Indication"

                items |> responsiveFilter lbl sel indicationChange

        // Remembers whether the composition and indication offered more than one dose type, so that the dose
        // type field can stay visible after a selection; DoseTypeFieldPolicy decides that. Another composition or
        // indication resets this.
        let doseTypeChoice = React.useRef ((ctx.Filter.Generic, ctx.Filter.Indication), false)

        if fst doseTypeChoice.current <> (ctx.Filter.Generic, ctx.Filter.Indication) then
            doseTypeChoice.current <- (ctx.Filter.Generic, ctx.Filter.Indication), false

        if ctx.Filter.DoseTypes |> Array.length > 1 then
            doseTypeChoice.current <- (ctx.Filter.Generic, ctx.Filter.Indication), true

        let lbl = Terms.``Dose Type`` |> getTerm "Dose type"

        let doseTypeFilter =
            match ctx |> DoseTypeFieldPolicy.decide (snd doseTypeChoice.current) with
            | DoseTypeFieldPolicy.Field.Hidden -> null
            | DoseTypeFieldPolicy.Field.Descriptions ->
                let sel = ctx.Filter.DoseType |> Option.map DoseTypeText.doseTypeToDescription

                ctx.Filter.DoseTypes
                |> Array.map DoseTypeText.doseTypeToDescription
                |> responsiveFilter lbl sel doseTypeDescriptionChange
            | DoseTypeFieldPolicy.Field.Choice ->
                let sel = ctx.Filter.DoseType |> Option.map DoseTypeText.doseTypeToString

                ctx.Filter.DoseTypes
                |> Array.map (fun s -> s |> DoseTypeText.doseTypeToString, s |> DoseTypeText.doseTypeToDescription)
                |> filterSelect lbl sel doseTypeChange

        {
            Label = label
            IsMobile = isMobile
            Order = displayOrder
            GenericFilter = genericFilter
            IndicationFilter = indicationFilter
            DoseTypeFilter = doseTypeFilter
            FrequencyControl = frequencyControl
            DoseQuantityControl = doseQtyControl
            DosePerTimeAdjustDisplay = dosePerTimeAdjDisplay
            FixedDisplay =
                fun label value ->
                    display
                        false
                        label
                        None
                        ignore
                        ViewHelpers.noSteps
                        ViewHelpers.noMark
                        selectMinWidth
                        [| ("value", value) |]
            RateControl = rateControl
            RateField = rateField props.fieldMinWidth
            TimeDisplay = timeDisplay props.fieldMinWidth
            ComponentHeader = headerRow
            ComponentRows = componentRows
            AdministrationHeading = administrationDivider
            ResetButton = resetButton
            SetDoseQuantityPerc = SetDoseQuantityPercProperty >> dispatch
            CanSetDoseShare = canSetDoseShare
            DoseQuantityShare = shownOrder |> Option.bind IntakePolicy.doseShare
            CompositionNotice = compositionNotice
            ScenarioNotice = scenarioNotice
            IntakeStart =
                IntakeStart
                    {|
                        context = ctx
                        waits = fieldsWait
                        start = startIntake
                    |}
        }


    /// The gap under the heading of a slot equals the gap under the headings inside a slot, which stand in a
    /// Stack with spacing 1.
    let slotHeadingSx = {| paddingBottom = 1 |}


    /// Shows the heading of a nutrition slot with the label and an optional action, and the same gap below it as
    /// the headings inside the slot have.
    let slotHeading label action =
        let heading =
            Components.SectionHeading.View
                {|
                    label = label
                    action = action
                |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        <Box sx={slotHeadingSx}>
            {heading}
        </Box>
        """


    /// The remove button of a slot or a supplement when onRemove is given, otherwise null. The button waits while busy
    /// is true or a field counts its step clicks, because the plan takes one change at a time.
    let removeButton getTerm busy onRemove =
        match onRemove with
        | Some onRemove ->
            Components.CountWait.View
                {|
                    waits = busy
                    control =
                        fun waiting ->
                            Components.RemoveIconButton.View
                                {|
                                    label = Terms.``Delete`` |> getTerm "Delete"
                                    onRemove = onRemove
                                    busy = waiting
                                |}
                |}
        | None -> null


    /// The button with the label that starts a slot. The button waits while busy is true or a field counts its step
    /// clicks, because the plan takes one change at a time.
    let addButton label busy onClick =
        Components.CountWait.View
            {|
                waits = busy
                control =
                    fun waiting ->
                        Components.AddButton.View
                            {|
                                label = label
                                onClick = onClick
                                disabled = waiting
                            |}
            |}


    /// Lays out a slot that shows its fields on one row: the heading with the chosen composition, or the label of
    /// the slot before one is chosen, then the filters, then the details once there is an order. The slot has a
    /// remove button when onRemove is given; the button waits while busy is true or a field counts its step clicks,
    /// because the plan takes one change at a time. Before there is an order the remove button is on the heading.
    /// Once there is an order, details receives the reset and remove buttons to show them in the field row, and the
    /// composition filter is part of the details, so the filters leave it out.
    let slotFrame getTerm busy (onRemove: (unit -> unit) option) details (nutritionContext: OrderContext) (slot: Slot) =
        let removeButton = removeButton getTerm busy onRemove

        let heading =
            (if slot.Order.IsSome then None else Some removeButton)
            |> slotHeading (nutritionContext.Filter.Generic |> Option.defaultValue slot.Label)

        let filterSx = {| marginBottom = 2 |}

        let filterControls =
            JSX.jsx
                $"""
            import Stack from '@mui/material/Stack';
            <Stack direction="column" spacing={2} sx={filterSx}>
                {if slot.Order.IsSome then null else slot.GenericFilter}
                {slot.IndicationFilter}
                {slot.DoseTypeFilter}
                {slot.ScenarioNotice}
            </Stack>
            """

        let orderDetails =
            if slot.Order.IsSome then
                rowActions slot.ResetButton removeButton |> details
            else
                null

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';

        <Box>
            {heading}
            {filterControls}
            {orderDetails}
        </Box>
        """
