namespace Informedica.GenPRES.Client.Core.Policies

/// Decides which values each column of the order plan table shows, which cells the user can step, and which order
/// variable a cell steps. A cell can be stepped only when its order context is not locked, the variable may be changed
/// in the plan, and the value has steps.
module PlanCellPolicy =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Shared.Types

    module SharedOrderContext = Informedica.GenPRES.Shared.Models.OrderContext


    /// A column of the order plan table.
    [<RequireQualifiedAccess>]
    type Column =
        /// The medication name.
        | Medication
        /// The route.
        | Route
        /// The frequency, or the dose rate of a continuous order.
        | Frequency
        /// The item dose quantity, or the item orderable quantity of a continuous order.
        | Quantity
        /// The orderable dose quantity, or the orderable quantity of a continuous order.
        | Solution
        /// The adjusted dose, or the dose itself without an adjusted dose.
        | Dose


    /// Returns the items whose dose the table shows: the items of the first component without the additional items.
    let dosedItems (ord: Order) =
        ord.Orderable.Components
        |> Array.tryHead
        |> Option.map (_.Items >> Array.filter (_.IsAdditional >> not))
        |> Option.defaultValue [||]


    /// Returns the adjusted dose and the dose itself of an item, by the schedule of the order: the dose rate of a
    /// continuous order, the dose per time of a discontinuous or timed order, and the dose quantity of any other order.
    let itemDoses (ord: Order) (item: Item) =
        let schedule = ord.Schedule

        if schedule.IsContinuous then
            {|
                Adjusted = item.Dose.RateAdjust
                Absolute = item.Dose.Rate
            |}
        elif schedule.IsDiscontinuous || schedule.IsTimed then
            {|
                Adjusted = item.Dose.PerTimeAdjust
                Absolute = item.Dose.PerTime
            |}
        else
            {|
                Adjusted = item.Dose.QuantityAdjust
                Absolute = item.Dose.Quantity
            |}


    /// Returns the dose of an item that the table shows: the adjusted dose when it has a value, otherwise the dose
    /// itself. A dose without a limit per kg or per m2 leaves the adjusted dose without values.
    let shownDose (ord: Order) (item: Item) =
        let doses = item |> itemDoses ord

        if doses.Adjusted |> OrderDisplay.OrderVariable.hasValsOrRange then
            doses.Adjusted
        else
            doses.Absolute


    /// Returns the order variables whose values a column shows, by the schedule of the order. Empty for the medication
    /// and the route, and for the frequency of an order without a frequency or a continuous dose rate.
    let shownIn (column: Column) (ord: Order) =
        let schedule = ord.Schedule
        let items = ord |> dosedItems

        match column with
        | Column.Medication
        | Column.Route -> [||]
        | Column.Frequency when schedule.IsDiscontinuous || schedule.IsTimed -> [| schedule.Frequency |]
        | Column.Frequency when schedule.IsContinuous -> [| ord.Orderable.Dose.Rate |]
        | Column.Frequency -> [||]
        | Column.Quantity when schedule.IsContinuous -> items |> Array.map _.OrderableQuantity
        | Column.Quantity -> items |> Array.map _.Dose.Quantity
        | Column.Solution when schedule.IsContinuous -> [| ord.Orderable.OrderableQuantity |]
        | Column.Solution -> [| ord.Orderable.Dose.Quantity |]
        | Column.Dose -> items |> Array.map (shownDose ord)


    /// Returns the text of the values a column shows, with the numbers in the language lang: a single value or range
    /// as it is, and the values of several items grouped by unit. The values of the items have three significant
    /// digits, as in the order view. The frequency and the solution column show one order variable with the
    /// precision of that order variable. Empty without values.
    let textOf lang (column: Column) (ord: Order) =
        let ovars = ord |> shownIn column

        let prec =
            match column with
            | Column.Quantity
            | Column.Dose -> 3
            | Column.Medication
            | Column.Route
            | Column.Frequency
            | Column.Solution ->
                ovars
                |> Array.tryHead
                |> Option.map OrderDisplay.OrderVariable.precision
                |> Option.defaultValue 3

        // the text of several values takes the spaces out of each value, so a single value keeps its own text
        match ovars |> Array.map _.Variable with
        | [| var |] -> var |> OrderDisplay.Variable.renderValue lang prec
        | vars -> vars |> OrderDisplay.Variable.renderValues lang prec


    /// Returns the field and order variable with a step command that a column shows, by the schedule of
    /// the order; None when the column has no such variable. For a continuous order the frequency column
    /// shows the dose rate, and the solution column shows the orderable quantity, which has no step command.
    let fieldOf (column: Column) (ord: Order) : (QuantityModePolicy.Field * OrderVariable) option =
        let field =
            match column with
            | Column.Frequency when ord.Schedule.IsContinuous -> Some QuantityModePolicy.Field.DoseRate
            | Column.Frequency -> Some QuantityModePolicy.Field.Frequency
            | Column.Solution when ord.Schedule.IsContinuous |> not -> Some QuantityModePolicy.Field.DoseQuantity
            | Column.Solution
            | Column.Medication
            | Column.Route
            | Column.Quantity
            | Column.Dose -> None

        Option.map2 (fun field ovar -> field, ovar) field (ord |> shownIn column |> Array.tryHead)


    /// Returns the field and order variable that a cell of a context steps in the given plan; None when the
    /// cell shows only text.
    let stepable plan (ctx: OrderContext) (column: Column) =
        SharedOrderContext.contribution ctx
        |> Option.filter (fun _ -> not (PlanContextPolicy.locked plan ctx))
        |> Option.bind (fun sc ->
            fieldOf column sc.Order
            |> Option.filter (fun (field, ovar) ->
                PlanContextPolicy.editable field
                && QuantityModePolicy.decideFor field sc.Order ovar = QuantityModePolicy.Mode.Stepable
            )
        )


    /// What the dose cell of an order lets the user do.
    [<RequireQualifiedAccess>]
    type DoseCell =
        /// The cell shows only text.
        | Text
        /// The cell steps the dose of the only dosed item, the order variable given.
        | Step of DerivedStepPolicy.Step * OrderVariable
        /// The cell opens the order, where the user chooses which of the items to step.
        | OpenOrder


    /// Returns what the dose cell of a context does in the given plan. An order with several dosed items opens,
    /// because a step changes the dose of every item. Text when the order is locked or cannot be stepped.
    let doseCell plan (ctx: OrderContext) =
        SharedOrderContext.contribution ctx
        |> Option.filter (fun _ -> not (PlanContextPolicy.locked plan ctx))
        |> Option.bind (fun sc ->
            let doses = sc.Order |> shownIn Column.Dose

            doses
            |> Array.tryPick (fun dose ->
                dose
                |> DerivedStepPolicy.ofItemDose sc.Order
                |> Option.map (fun step ->
                    if doses |> Array.length > 1 then
                        DoseCell.OpenOrder
                    else
                        DoseCell.Step(step, dose)
                )
            )
        )
        |> Option.defaultValue DoseCell.Text


    /// What a severity mark in a cell is about.
    [<RequireQualifiedAccess>]
    type Marked =
        /// The value of the cell, or another form of the same dose, such as the dose itself when the cell shows the
        /// adjusted dose. The mark needs no name.
        | Shown
        /// The same for one of several items in the cell, with the name of the item.
        | Item of string
        /// The administration time.
        | Time
        /// The dose rate.
        | Rate
        /// The dose rate of an item, with the name of the item.
        | ItemRate of string
        /// The total quantity of the preparation.
        | Total
        /// The quantity of a component or an item in the preparation, with its name.
        | Quantity of string
        /// The concentration of a component or an item in the preparation, with its name.
        | Concentration of string


    /// Returns the order variable with the level caution when it has any raised level.
    let asCaution (ovar: OrderVariable) =
        match ovar.Level with
        | IsNormal -> ovar
        | IsCaution
        | IsWarning
        | IsAlert -> { ovar with Level = IsCaution }


    /// Returns what the caution of a component in a preparation is about: each quantity or concentration that is
    /// outside its limits, or the quantity when the limits do not show the reason. Empty without a caution. The level
    /// of the quantity covers the concentrations, which have no level of their own.
    let componentCautions (cmp: Component) =
        match cmp.OrderableQuantity.Level with
        | IsNormal -> [||]
        | IsCaution
        | IsWarning
        | IsAlert ->
            let outside =
                [|
                    Marked.Quantity cmp.Name, cmp.OrderableQuantity
                    Marked.Concentration cmp.Name, cmp.OrderableConcentration
                    for item in cmp.Items do
                        Marked.Concentration item.Name, item.OrderableConcentration
                |]
                |> Array.filter (fun (_, ovar) ->
                    SeverityReasonPolicy.ofConstraints ovar.DefinedConstraints ovar.Variable
                    |> Option.isSome
                )

            if outside |> Array.isEmpty then
                [| Marked.Quantity cmp.Name, cmp.OrderableQuantity |]
            else
                outside
                |> Array.map (fun (marked, ovar) -> marked, { ovar with Level = cmp.OrderableQuantity.Level })


    /// Returns whether a mark is about the value the cell shows, which takes the colour of the severity of the mark.
    let isShown (about: Marked) =
        match about with
        | Marked.Shown
        | Marked.Item _ -> true
        | Marked.Time
        | Marked.Rate
        | Marked.ItemRate _
        | Marked.Total
        | Marked.Quantity _
        | Marked.Concentration _ -> false


    /// Returns the quantity in the preparation of each item of the components, without the additional items.
    let itemQuantities (components: Component[]) =
        components
        |> Array.collect _.Items
        |> Array.filter (_.IsAdditional >> not)
        |> Array.map (fun item -> Marked.Quantity item.Name, item.OrderableQuantity)


    /// Returns the order variables whose severity marks a cell of an order, each with what it is about. The dose
    /// column checks the adjusted dose and the dose itself, so a dose above an absolute maximum is marked although the
    /// cell shows the adjusted dose. For an order with an administration time the dose column also checks the dose
    /// rate of each item, with its own level. The solution column also checks the preparation, the administration time
    /// of an order that has one, and the rate of a timed order, which have no column.
    let markedBy (column: Column) (ord: Order) =
        let schedule = ord.Schedule
        let items = ord |> dosedItems
        let dose = ord.Orderable.Dose
        let components = ord.Orderable.Components

        let shown = ord |> shownIn column |> Array.map (fun ovar -> Marked.Shown, ovar)

        let ofItems vars =
            items
            |> Array.collect (fun item ->
                let about =
                    if items |> Array.length > 1 then
                        Marked.Item item.Name
                    else
                        Marked.Shown

                item |> vars |> Array.map (fun ovar -> about, ovar)
            )

        match column with
        | Column.Medication
        | Column.Route
        | Column.Frequency -> shown
        | Column.Quantity when schedule.IsContinuous -> ofItems (fun item -> [| item.OrderableQuantity |])
        // the dose cell shows a dose per time, so a limit per dose is marked here
        | Column.Quantity when schedule.IsDiscontinuous || schedule.IsTimed ->
            ofItems (fun item -> [| item.Dose.QuantityAdjust; item.Dose.Quantity |])
        | Column.Quantity -> ofItems (fun item -> [| item.Dose.Quantity |])
        | Column.Solution when schedule.IsContinuous ->
            [|
                yield! shown
                yield! components |> Array.collect componentCautions
                // the quantity column marks the items of the first component
                yield! components[1..] |> itemQuantities
                Marked.Time, schedule.Time
            |]
        | Column.Solution ->
            [|
                yield! shown
                Marked.Shown, dose.QuantityAdjust
                // without items no other cell shows the dose of the order
                if items |> Array.isEmpty then
                    Marked.Shown, dose.PerTimeAdjust
                    Marked.Shown, dose.PerTime
                Marked.Total, ord.Orderable.OrderableQuantity
                yield! components |> Array.collect componentCautions
                yield! components |> itemQuantities
                if schedule.IsTimed || schedule.IsOnceTimed then
                    Marked.Time, schedule.Time
                    // a rate outside its limits is a caution when the order has an administration time
                    Marked.Rate, dose.Rate |> asCaution
            |]
        | Column.Dose ->
            [|
                yield!
                    ofItems (fun item ->
                        let doses = item |> itemDoses ord
                        [| doses.Adjusted; doses.Absolute |]
                    )
                if schedule.IsTimed || schedule.IsOnceTimed then
                    for item in items do
                        Marked.ItemRate item.Name, item.Dose.RateAdjust
                        Marked.ItemRate item.Name, item.Dose.Rate
            |]
