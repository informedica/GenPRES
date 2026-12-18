namespace Informedica.GenPRES.Client.Core.Policies


/// Decides whether the preparation of an order is open or folded: open when every variable of the dosing section
/// and of the administration section has a single value and a preparation variable has no single value, or when the
/// order asks to choose the preparation, unless the user toggled the preparation.
module SectionFoldPolicy =

    open Informedica.GenPRES.Client.Core.Models

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    /// Whether the preparation is folded: the outcome of the rule at the last server answer, and the user's toggle
    /// since.
    type Fold =
        {
            /// Whether the rule opened the preparation at the last server answer.
            Opens: bool
            /// The user's last toggle since Opens changed; None follows the rule.
            Override: bool option
        }


    /// Whether every variable has a single value. An empty section counts as solved.
    let allSolved (ovars: OrderVariable seq) = ovars |> Seq.forall OrderDisplay.OrderVariable.isSolved


    /// Whether the variable has at least one value.
    let hasVals (ovar: OrderVariable) =
        ovar.Variable.Vals |> Option.exists (fun v -> v.Value |> Array.isEmpty |> not)


    /// The component named componentName, or the first component when the name is None. None when no component has
    /// the name.
    let selectedComponent componentName (ord: Order) =
        ord.Orderable.Components
        |> Array.tryFind (fun cmp -> componentName |> Option.forall ((=) cmp.Name))


    /// The item whose dose the dosing section shows: the item named itemName, among the items that are not
    /// additional of the component that selectedComponent picks. An item name of None, or an item name not found,
    /// takes the first such item. None when there is no component or the component has no such item.
    let dosingItem componentName itemName (ord: Order) =
        let items =
            ord
            |> selectedComponent componentName
            |> Option.map (_.Items >> Array.filter (_.IsAdditional >> not))
            |> Option.defaultValue [||]

        items
        |> Array.tryFind (fun itm -> itemName = Some itm.Name)
        |> Option.orElse (items |> Array.tryHead)


    /// The variables the dosing section shows for the item that dosingItem picks, under the conditions of its
    /// fields: the dose quantity and the dose per time for a schedule that is not continuous, the adjusted dose
    /// quantity for a once or once-timed schedule with an adjusted dose, and the dose rate for a continuous
    /// schedule. A variable without values or a range is not shown. Empty when there is no item.
    let dosingVariables useAdjust componentName itemName (ord: Order) =
        match ord |> dosingItem componentName itemName with
        | None -> []
        | Some itm ->
            let sch = ord.Schedule

            [
                if not sch.IsContinuous then
                    itm.Dose.Quantity
                if useAdjust && (sch.IsOnce || sch.IsOnceTimed) then
                    itm.Dose.QuantityAdjust
                if not sch.IsContinuous then
                    if useAdjust then
                        itm.Dose.PerTimeAdjust
                    else
                        itm.Dose.PerTime
                if sch.IsContinuous then
                    if useAdjust then itm.Dose.RateAdjust else itm.Dose.Rate
            ]
            |> List.filter OrderDisplay.OrderVariable.hasValsOrRange


    /// The variables the administration section shows, under the conditions of its fields: the frequency for a
    /// discontinuous or timed schedule, the dose quantity for a schedule that is not continuous and the
    /// administration time, each when it has values or a range, and the dose rate for a continuous, timed or once-timed
    /// schedule, also without values, because that field always shows.
    let administrationVariables (ord: Order) =
        let sch = ord.Schedule

        [
            if
                (sch.IsDiscontinuous || sch.IsTimed)
                && OrderDisplay.OrderVariable.hasValsOrRange sch.Frequency
            then
                sch.Frequency
            if
                not sch.IsContinuous
                && OrderDisplay.OrderVariable.hasValsOrRange ord.Orderable.Dose.Quantity
            then
                ord.Orderable.Dose.Quantity
            if sch.IsContinuous || sch.IsTimed || sch.IsOnceTimed then
                ord.Orderable.Dose.Rate
            if OrderDisplay.OrderVariable.hasValsOrRange sch.Time then
                sch.Time
        ]


    /// The variables the preparation section shows for the component named componentName and the item named
    /// itemName, under the conditions of its fields, as dosingItem picks them. With more than one component: the
    /// component orderable quantity when it has values or steps, the substance orderable quantity for a continuous
    /// schedule, the substance orderable concentration for a schedule that is not continuous, and the orderable
    /// quantity, each when it has values. Also the substance component concentration when it has values and more
    /// than one defined value.
    let preparationVariables componentName itemName (ord: Order) =
        let multiComponent = ord.Orderable.Components |> Array.length > 1
        let item = ord |> dosingItem componentName itemName

        let selectedCmp = ord |> selectedComponent componentName

        let hasSteps (mode: QuantityModePolicy.Mode) =
            match mode with
            | QuantityModePolicy.Mode.Navigable
            | QuantityModePolicy.Mode.Stepable -> true
            | QuantityModePolicy.Mode.Selectable
            | QuantityModePolicy.Mode.Fixed -> false

        // Unlike the other preparation fields, this field also shows a range.
        let compOrdQty =
            selectedCmp
            |> Option.filter (fun _ -> multiComponent)
            |> Option.map _.OrderableQuantity
            |> Option.filter (fun ovar ->
                OrderDisplay.OrderVariable.hasValsOrRange ovar
                || ovar
                   |> QuantityModePolicy.decideFor QuantityModePolicy.Field.ComponentQuantity ord
                   |> hasSteps
            )

        // Of the dosing item, else of the item with the name of the component.
        let substCompConc =
            let concOf (itm: Item) =
                itm.ComponentConcentration
                |> Some
                |> Option.filter (fun ovar ->
                    ovar.DefinedConstraints.Vals
                    |> Option.exists (fun vu -> vu.Value |> Array.length > 1)
                    && hasVals ovar
                )

            match item with
            | Some itm -> concOf itm
            | None ->
                selectedCmp
                |> Option.bind (fun cmp -> cmp.Items |> Array.tryFind (fun itm -> itm.Name = cmp.Name))
                |> Option.bind concOf

        let substOrbQty =
            item
            |> Option.filter (fun _ -> multiComponent && ord.Schedule.IsContinuous)
            |> Option.map _.OrderableQuantity

        let substOrbConc =
            item
            |> Option.filter (fun _ -> multiComponent && not ord.Schedule.IsContinuous)
            |> Option.map _.OrderableConcentration

        let orbQty = Some ord.Orderable.OrderableQuantity |> Option.filter (fun _ -> multiComponent)

        [
            compOrdQty
            substCompConc
            substOrbQty |> Option.filter hasVals
            substOrbConc |> Option.filter hasVals
            orbQty |> Option.filter hasVals
        ]
        |> List.choose id


    /// Whether every variable of the dosing section, for the item that dosingItem picks, and of the administration
    /// section has a single value.
    let doseAndAdministrationSolved useAdjust componentName itemName ord =
        dosingVariables useAdjust componentName itemName ord
        @ administrationVariables ord
        |> allSolved


    /// Whether the rule opens the preparation: every variable of the dosing section, for the item that dosingItem
    /// picks, and of the administration section has a single value, and a preparation variable has no single value.
    /// The preparation also opens when the order asks to choose the preparation, because the dose rate of a timed or
    /// continuous order cannot be chosen before the preparation.
    let preparationOpens useAdjust componentName itemName ord =
        (doseAndAdministrationSolved useAdjust componentName itemName ord
         && not (ord |> preparationVariables componentName itemName |> allSolved))
        || ord |> ScenarioNoticePolicy.preparationNotice |> Option.isSome


    /// The fold of the preparation when first shown, without a user toggle.
    let initial opens =
        {
            Opens = opens
            Override = None
        }


    /// The fold after a server answer: when the outcome of the rule changes, the user's toggle is dropped and the
    /// rule applies again.
    let observe opens fold = if opens = fold.Opens then fold else initial opens


    /// Whether the preparation is open: as the rule decides, unless the user toggled it.
    let isOpen fold = fold.Override |> Option.defaultValue fold.Opens


    /// The fold after the user opens or folds the preparation.
    let toggle fold = { fold with Override = Some(not (isOpen fold)) }


    /// Whether the folded heading shows that a value is still to be chosen: the preparation is folded and one of
    /// its variables has no single value.
    let preparationPending preparationVariables fold = not (isOpen fold) && not (allSolved preparationVariables)
