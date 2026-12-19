namespace Informedica.GenOrder.Lib


/// Processes an order by a command, as an action of the order program or through a pipeline of solve steps. A failure
/// returns the order with the solver messages; a refusal by the order program that is not a failed solve returns the
/// order with no messages.
module OrderProcessor =

    open System.Collections.Concurrent
    open Informedica.Utils.Lib
    open Order

    module Quantity = OrderVariable.Quantity
    module Concentration = OrderVariable.Concentration
    module Time = OrderVariable.Time
    module Count = OrderVariable.Count
    module Rate = OrderVariable.Rate
    module Frequency = OrderVariable.Frequency
    module PerTime = OrderVariable.PerTime
    module QuantityAdjust = OrderVariable.QuantityAdjust
    module PerTimeAdjust = OrderVariable.PerTimeAdjust
    module RateAdjust = OrderVariable.RateAdjust
    module Dose = Orderable.Dose
    module Increment = Informedica.GenSolver.Lib.Variable.ValueRange.Increment
    module Variable = Informedica.GenSolver.Lib.Variable


    /// The logger of the logging library, named here so that a copy of a logger can set its Log function.
    type Logger = Informedica.Logging.Lib.Logger


    /// Returns the order unchanged. Logs a warning for ComponentInStock, which is not implemented;
    /// the order program runs the other property commands.
    let processChangeProperty logger cmd ord =
        match cmd with
        | ComponentInStock _ ->
            $"{cmd} not implemented" |> Events.OrderScenario |> Logging.logWarning logger
            ord
        | _ -> ord


    type GenSolverExceptionMsg = Informedica.GenSolver.Lib.Types.Exceptions.Message


    let (|NoConstraintsApplied|NoValues|HasValues|DoseSolved|) ord =
        match ord with
        | _ when ord |> areAllConstraintsNotApplied -> NoConstraintsApplied
        | _ when ord |> hasValues -> HasValues
        | _ when ord |> doseIsSolved -> DoseSolved
        | _ -> NoValues


    let printState =
        function
        | NoConstraintsApplied -> "NoConstraintsApplied"
        | NoValues -> "NoValues"
        | HasValues -> "HasValues"
        | DoseSolved -> "DoseSolved"


    /// The schedule kind of an order, used to classify the order for the pipeline steps.
    type PrescriptionKind =
        | PKOnce
        | PKOnceTimed
        | PKDiscontinuous
        | PKContinuous
        | PKTimed


    /// The state of an order that the guards of the pipeline steps read to decide whether a step runs.
    type OrderState =
        {
            /// True when no order variable has constraints applied.
            IsConstraintsNotApplied: bool
            /// True when the order variables that are checked for the schedule have values.
            HasValues: bool
            /// True when the dose quantity, or the dose rate on a continuous schedule, has values.
            CanSetNormDose: bool
            /// True when the dose variables of the order are solved.
            DoseIsSolved: bool
            /// True when every order variable with constraints has one value, the order count left out.
            OrderIsSolved: bool
            /// The schedule kind of the order.
            PrescriptionKind: PrescriptionKind
        }


    /// Classify an order into an OrderState
    let classify (ord: Order) : OrderState =
        let kind =
            match ord.Schedule with
            | Once -> PKOnce
            | OnceTimed _ -> PKOnceTimed
            | Discontinuous _ -> PKDiscontinuous
            | Continuous _ -> PKContinuous
            | Timed _ -> PKTimed

        {
            IsConstraintsNotApplied = ord |> areAllConstraintsNotApplied
            HasValues = ord |> hasValues
            CanSetNormDose = ord |> canSetNormDose
            DoseIsSolved = ord |> doseIsSolved
            OrderIsSolved = ord |> isSolved
            PrescriptionKind = kind
        }


    /// A pipeline step with a name, a guard that decides from the order state whether the step runs,
    /// and a run function that returns the processed order, or the order and the solver messages.
    type Step =
        {
            Name: string
            Guard: OrderState -> bool
            Run: Order -> Result<Order, Order * GenSolverExceptionMsg list>
        }


    /// Runs the pipeline steps of the command, without the order program. The caps give the maximum number of
    /// values a pruned variable keeps, per schedule. Returns the processed order, or the order and the solver
    /// messages of the failed step. Throws an ArgumentException for a command that the order program runs.
    let rec processCommandWith caps logger cmd =

        let runStep (step: Step) (ord: Order) =
            if step.Guard(classify ord) then
                $"\n=== PIPELINE START {step.Name} ===\n"
                |> Events.OrderScenario
                |> Logging.logInfo logger

                step.Run ord
                |> function
                    | Ok ord -> Ok ord
                    | Error(ord, msgs) ->
                        $"Error in {step.Name}" |> Events.OrderScenario |> Logging.logInfo logger

                        Error(ord, msgs)

                |> fun res ->
                    $"\n=== PIPELINE END {step.Name} ===\n"
                    |> Events.OrderScenario
                    |> Logging.logInfo logger

                    res

            else
                Ok ord

        let runPipeline (ord: Order) (steps: Step list) =
            (Ok ord, steps)
            ||> List.fold (fun acc step -> acc |> Result.bind (runStep step))

        // Core step functions
        let calcMinMaxStep = calcMinMax logger

        let applyCalculatedConstraintsStep = applyCalculatedConstraints >> Ok

        let increaseIncrementStep ord = ord |> increaseIncrements logger 10

        let calcValuesStep useMax skipRate ord = ord |> minIncrMaxToValues caps useMax skipRate logger None

        // On a timed or once timed order, makes the rate values when the dose quantity has one value
        // and the rate is still a range.
        let rateStage useMax (ord: Order) =
            if
                ord |> rateWaits
                && ord.Orderable.Dose.Quantity |> Quantity.toOrdVar |> OrderVariable.isSolved
                && ord.Orderable.Dose |> Dose.rateIsRange
            then
                ord |> calcValuesStep useMax false
            else
                Ok ord

        // When the rate stage turns the rate range into a list, sets the rate to the median of the list
        // and solves the order, as the norm dose sets the median dose quantity. A rate that already is a
        // list, as after a reset or a recalculation of an order without the median preset, is not changed,
        // so a value can be picked from it.
        let rateStageWithMedian useMax (ord: Order) =
            if ord.Orderable.Dose |> Dose.rateIsRange |> not then
                Ok ord
            else
                ord
                |> rateStage useMax
                |> Result.bind (fun ord ->
                    if ord.Orderable.Dose |> Dose.rateIsRange then
                        Ok ord
                    else
                        let dos =
                            { ord.Orderable.Dose with
                                Rate = ord.Orderable.Dose.Rate |> Rate.apply OrderVariable.setMedianValue
                            }
                        let medOrd = { ord with Orderable = { ord.Orderable with Dose = dos } }

                        // a list of one rate is its own median and needs no solve
                        if medOrd = ord then
                            Ok ord
                        else
                            medOrd |> solveOrder "Median Rate" true logger
                )

        let solveStep ord = solveOrder "Solve Order Step" true logger ord

        let pickNearestHigherElseLowerComponentQuantityStep ord =
            ord |> pickNearestHigherElseLowerComponentQuantity logger

        let finalSolveStep =
            {
                Name = "final-solve"
                Guard = (_.OrderIsSolved >> not)
                Run = solveStep
            }

        // Makes values when the order has none, solves the order when it is not solved, picks the
        // component quantity, and then makes the rate list and sets the rate to its median.
        let solveSteps ord =
            [
                {
                    Name = "solve-order: ensure-values-1"
                    Guard = (_.HasValues >> not)
                    Run = calcValuesStep (ord |> hasAtMostTwoComponents) (ord |> rateWaits)
                }
                finalSolveStep
                {
                    Name = "solve-order: pick-cmp-qty"
                    Guard = (fun _ -> true)
                    Run = pickNearestHigherElseLowerComponentQuantityStep
                }
                {
                    Name = "solve-order: calc-rate-values"
                    Guard = (fun _ -> true)
                    Run = rateStageWithMedian (ord |> hasAtMostTwoComponents)
                }
            ]

        match cmd with
        // The order program runs these commands through processPipelineWith.
        | CalcMinMax _
        | CalcValues _
        | ReCalcValues _
        | Readjust _
        | SetComponentQuantities _
        | SetDoseAndRate _ -> invalidArg (nameof cmd) "the order program runs this command"
        | IncreaseIncrements ord ->
            [
                {
                    Name = "increase-increment: increase-increment"
                    Guard = (fun _ -> true)
                    Run = increaseIncrementStep
                }
            ]
            |> runPipeline ord

        | SolveOrder ord -> ord |> solveSteps |> runPipeline ord

        | ChangeProperty(ord, cmd) ->
            [
                {
                    Name = $"change-property: {cmd}"
                    Guard = (fun _ -> true)
                    Run = processChangeProperty logger cmd >> Ok
                }
                {
                    Name = "change-property: solve-minmax"
                    Guard = (fun _ -> true)
                    Run = calcMinMaxStep
                }
            ]
            |> runPipeline ord


    /// Finds the order variable that a reference names, tells whether the variable is basic for a schedule and lists
    /// the adjusted and the invariant variables.
    module OrderVariableReference =


        /// Returns the order variable that the reference names, or None when the order has no such variable.
        let tryGet (ord: Order) ovarRef =
            let tryComponent c = ord.Orderable |> Orderable.tryComponent c

            let tryItem c i = tryComponent c |> Option.bind (Orderable.Component.tryItem i)

            match ovarRef with
            | OrderVariableReference.OrderAdjust -> ord.Adjust |> Quantity.toOrdVar |> Some
            | OrderVariableReference.ScheduleFrequency ->
                ord.Schedule |> Schedule.getFrequency |> Option.map Frequency.toOrdVar
            | OrderVariableReference.ScheduleTime ->
                match ord.Schedule with
                | Continuous tme
                | OnceTimed tme
                | Timed(_, tme) -> tme |> Time.toOrdVar |> Some
                | _ -> None
            | OrderVariableReference.OrderableQuantity -> ord.Orderable.OrderableQuantity |> Quantity.toOrdVar |> Some
            | OrderVariableReference.OrderableQuantityAdjust ->
                ord.Orderable.OrderableQuantityAdjust |> QuantityAdjust.toOrdVar |> Some
            | OrderVariableReference.OrderableDoseCount -> ord.Orderable.DoseCount |> Count.toOrdVar |> Some
            | OrderVariableReference.OrderableOrderCount -> ord.Orderable.OrderCount |> Count.toOrdVar |> Some
            | OrderVariableReference.OrderDuration -> ord.Duration |> Time.toOrdVar |> Some
            | OrderVariableReference.OrderableOrderQuantity -> ord.Orderable.OrderQuantity |> Quantity.toOrdVar |> Some
            | OrderVariableReference.OrderableDose p -> ord.Orderable.Dose |> Dose.toOrdVar p |> Some
            | OrderVariableReference.ComponentOrderQuantity c ->
                tryComponent c |> Option.map (_.OrderQuantity >> Quantity.toOrdVar)
            | OrderVariableReference.ComponentOrderCount c ->
                tryComponent c |> Option.map (_.OrderCount >> Count.toOrdVar)
            | OrderVariableReference.ComponentQuantity c ->
                tryComponent c |> Option.map (_.ComponentQuantity >> Quantity.toOrdVar)
            | OrderVariableReference.ComponentOrderableQuantity c ->
                tryComponent c |> Option.map (_.OrderableQuantity >> Quantity.toOrdVar)
            | OrderVariableReference.ComponentOrderableQuantityAdjust c ->
                tryComponent c
                |> Option.map (_.OrderableQuantityAdjust >> QuantityAdjust.toOrdVar)
            | OrderVariableReference.ComponentOrderableCount c ->
                tryComponent c |> Option.map (_.OrderableCount >> Count.toOrdVar)
            | OrderVariableReference.ComponentOrderableConcentration c ->
                tryComponent c
                |> Option.map (_.OrderableConcentration >> Concentration.toOrdVar)
            | OrderVariableReference.ComponentDose(c, p) -> tryComponent c |> Option.map (_.Dose >> Dose.toOrdVar p)
            | OrderVariableReference.ItemComponentQuantity(c, i) ->
                tryItem c i |> Option.map (_.ComponentQuantity >> Quantity.toOrdVar)
            | OrderVariableReference.ItemComponentConcentration(c, i) ->
                tryItem c i |> Option.map (_.ComponentConcentration >> Concentration.toOrdVar)
            | OrderVariableReference.ItemOrderableQuantity(c, i) ->
                tryItem c i |> Option.map (_.OrderableQuantity >> Quantity.toOrdVar)
            | OrderVariableReference.ItemOrderableQuantityAdjust(c, i) ->
                tryItem c i |> Option.map (_.OrderableQuantityAdjust >> QuantityAdjust.toOrdVar)
            | OrderVariableReference.ItemOrderableConcentration(c, i) ->
                tryItem c i |> Option.map (_.OrderableConcentration >> Concentration.toOrdVar)
            | OrderVariableReference.ItemDose(c, i, p) -> tryItem c i |> Option.map (_.Dose >> Dose.toOrdVar p)


        /// Returns true when the variable is basic for the schedule, so the other order variables are calculated
        /// from it: the frequency when the schedule has one, the dose quantity unless the schedule is continuous,
        /// the dose rate when the schedule has a time, the orderable quantity of each component, and the order
        /// count unless the schedule is once or once timed.
        let isBasic sch ovarRef =
            match ovarRef with
            | OrderVariableReference.ScheduleFrequency -> sch |> Schedule.hasFrequency
            | OrderVariableReference.OrderableDose DoseProperty.Quantity -> sch |> Schedule.isContinuous |> not
            | OrderVariableReference.OrderableDose DoseProperty.Rate -> sch |> Schedule.hasTime
            | OrderVariableReference.ComponentOrderableQuantity _ -> true
            | OrderVariableReference.OrderableOrderCount -> not (sch |> Schedule.isOnce || sch |> Schedule.isOnceTimed)
            | _ -> false


        /// Returns the references to the per kg or per m2 variables: the quantity in the orderable per adjust
        /// unit of the orderable, every component and every item, and the adjusted doses of the orderable, every
        /// component and every item.
        let adjusted (ord: Order) =
            let name = WrappedString.Name.toString

            [
                OrderVariableReference.OrderableQuantityAdjust

                for c in ord.Orderable.Components do
                    OrderVariableReference.ComponentOrderableQuantityAdjust(c.Name |> name)

                    for i in c.Items do
                        OrderVariableReference.ItemOrderableQuantityAdjust(c.Name |> name, i.Name |> name)

                for p in
                    [
                        DoseProperty.QuantityAdjust
                        DoseProperty.PerTimeAdjust
                        DoseProperty.RateAdjust
                        DoseProperty.TotalAdjust
                    ] do
                    OrderVariableReference.OrderableDose p

                    for c in ord.Orderable.Components do
                        OrderVariableReference.ComponentDose(c.Name |> name, p)

                        for i in c.Items do
                            OrderVariableReference.ItemDose(c.Name |> name, i.Name |> name, p)
            ]


        /// Returns the references to the invariant variables: the adjust quantity, the component quantity
        /// of each component, the component quantity and concentration of each item, and on a continuous
        /// schedule the dose count.
        let invariants (ord: Order) =
            let name = WrappedString.Name.toString
            let cmps = ord.Orderable.Components

            [
                OrderVariableReference.OrderAdjust

                for c in cmps do
                    OrderVariableReference.ComponentQuantity(c.Name |> name)

                for c in cmps do
                    for i in c.Items do
                        OrderVariableReference.ItemComponentQuantity(c.Name |> name, i.Name |> name)
                        OrderVariableReference.ItemComponentConcentration(c.Name |> name, i.Name |> name)

                if ord.Schedule |> Schedule.isContinuous then
                    OrderVariableReference.OrderableDoseCount
            ]


    /// Searches for complete orders, in which every variable has one value and every equation holds, and drops the
    /// values that a search proves no complete order reaches. The search fixes the free variables one at a time and
    /// solves the order for the minimum and the maximum after each value, so values that the equations then rule out
    /// are removed before the search tries them.
    module CompleteOrder =

        open Informedica.GenUnits.Lib


        /// The maximum number of solves in one search.
        let maxSolves = 1000


        /// Returns the names of the basic variables and the invariants that occur in the order equations.
        /// The order count is left out because it has no maximum, so every multiple of a total over the
        /// order is reached. A variable outside the equations, such as the adjust quantity of an order
        /// without an adjusted dose, is not searched.
        let freeNames (ord: Order) =
            let names = (ord |> Determination.ofOrder).Names

            [
                OrderVariableReference.ScheduleFrequency
                OrderVariableReference.OrderableDose DoseProperty.Quantity
                OrderVariableReference.OrderableDose DoseProperty.Rate
                yield! ord |> components |> List.map OrderVariableReference.ComponentOrderableQuantity
            ]
            |> List.filter (OrderVariableReference.isBasic ord.Schedule)
            |> fun basics -> basics @ (ord |> OrderVariableReference.invariants)
            |> List.choose (OrderVariableReference.tryGet ord)
            |> List.map OrderVariable.getName
            |> List.filter names.Contains


        /// Returns the order variable with the name. Throws when the order has no such variable.
        let byName ord name =
            ord |> toOrdVars |> List.find (OrderVariable.getName >> (=) name)


        /// Returns the variable with its values replaced by the values of the value unit vu.
        let withValues vu (ovar: OrderVariable) =
            { ovar with Variable = ovar.Variable |> Informedica.GenOrder.Lib.Variable.replaceValuesWithValueUnit vu }


        /// Returns one copy of the variable for each of its values, with that single value. Returns None
        /// when the range of the variable cannot be listed in at most 100000 values.
        let singles (ovar: OrderVariable) =
            ovar.Variable.Values
            |> Variable.ValueRange.tryToValueSet 100000
            |> Option.map (fun vs ->
                let vu = vs |> Variable.ValueRange.ValueSet.toValueUnit
                let u = vu |> ValueUnit.getUnit

                [
                    for v in vu |> ValueUnit.getValue -> ovar |> withValues (v |> ValueUnit.singleWithUnit u)
                ]
            )


        /// Returns true when the messages of a failed solve prove that the order cannot hold the values
        /// it was solved with. A loop limit, a value set too large to list or an unexpected exception
        /// proves nothing.
        let rec proves msgs =
            msgs
            |> List.forall (
                function
                | Informedica.GenSolver.Lib.Types.Exceptions.SolverTooManyLoops _
                | Informedica.GenSolver.Lib.Types.Exceptions.ValueSetOverflow _
                | Informedica.GenSolver.Lib.Types.Exceptions.UnexpectedException _ -> false
                | Informedica.GenSolver.Lib.Types.Exceptions.SolverErrored(_, ms, _) -> ms |> proves
                | _ -> true
            )


        /// The outcome of a search.
        type Search =
            {
                /// The complete orders found.
                Complete: Order list
                /// The number of solves the search took.
                Solves: int
                /// False when the search stopped at maxSolves, or on a variable that holds a range
                /// that cannot be listed.
                Finished: bool
            }


        /// Replaces the order variable with the same name by ovar and solves the order for min and max.
        let setAndSolve logger (ovar: OrderVariable) ord =
            ord
            |> mapOrdVars (fun o -> if o.Variable.Name = ovar.Variable.Name then ovar else o)
            |> solveMinMax "Complete order" false logger


        /// Returns every complete order that the order allows, or only the first one when firstOnly is true.
        /// The search stops after maxSolves solves.
        let search logger firstOnly ord =
            let names = ord |> freeNames

            let isDone acc =
                acc.Solves >= maxSolves || firstOnly && acc.Complete |> List.isEmpty |> not

            let rec go acc ord =
                match names |> List.map (byName ord) |> List.filter (OrderVariable.hasOneValue >> not) with
                | [] -> { acc with Complete = ord :: acc.Complete }
                | unsolved ->
                    match unsolved |> List.map singles |> List.sequenceOption with
                    | None -> { acc with Finished = false }
                    | Some lists ->
                        // the variable with the fewest values first, so the search branches as late as possible
                        lists
                        |> List.minBy List.length
                        |> List.fold
                            (fun acc v ->
                                if acc |> isDone then
                                    { acc with Finished = acc.Finished && acc.Solves < maxSolves }
                                else
                                    let acc = { acc with Solves = acc.Solves + 1 }

                                    match ord |> setAndSolve logger v with
                                    | Ok o -> go acc o
                                    | Error(_, msgs) when msgs |> proves -> acc
                                    // a failure that proves nothing leaves the branch undecided
                                    | Error _ -> { acc with Finished = false }
                            )
                            acc

            go
                {
                    Complete = []
                    Solves = 0
                    Finished = true
                }
                ord


        /// Returns the first complete order in which the variable has the value of ovar, or None.
        let tryFindWith logger ovar ord =
            ord
            |> setAndSolve logger ovar
            |> Result.toOption
            |> Option.bind (search logger true >> _.Complete >> List.tryHead)


        /// Returns true when no complete order has the variable set to the value of ovar: the solve with
        /// the value fails with messages that prove it, or a finished search finds no complete order.
        /// Returns false for a failure that proves nothing, or for a search that stops at maxSolves or at
        /// a range that cannot be listed.
        let isProvenImpossible logger ovar ord =
            match ord |> setAndSolve logger ovar with
            | Error(_, msgs) -> msgs |> proves
            | Ok o ->
                let s = o |> search logger true
                s.Complete |> List.isEmpty && s.Finished


        /// Removes from the value list of the variable each value that a search proves impossible, with one
        /// search per value, run in parallel. A value that a search cannot decide stays in the list. Returns
        /// the variable unchanged when it has no list of more than one value, and None when every value in
        /// the list is proven impossible.
        let dropProvenImpossible logger ord (ovar: OrderVariable) =
            match ovar |> singles with
            | Some(_ :: _ :: _ as ss) ->
                let keep s = ord |> isProvenImpossible logger s |> not

                match
                    ss
                    |> List.toArray
                    |> Array.Parallel.choose (fun s -> if keep s then Some s else None)
                with
                | [||] -> None
                | kept ->
                    let vu =
                        kept
                        |> Array.toList
                        |> List.choose OrderVariable.solvedValue
                        |> ValueUnit.collectValues

                    ovar |> withValues vu |> Some
            | _ -> Some ovar


    /// Returns the value a choice selects from the current range of an order variable. Returns a failure when the
    /// choice is not allowed or finds no value.
    module Choice =


        /// Returns the value that the choice selects from the current range of the variable. Returns
        /// NotSettable when the shape does not allow the choice, and ValueNotInRange when no value is found.
        let select ovarRef choice (ovar: OrderVariable) =
            let notSettable reason = Error(ActionFailure.NotSettable(ovarRef, reason))

            // the median of a range with a value count is its value at half the count, as in a list
            let median (ovar: OrderVariable) =
                match ovar |> OrderVariable.shape, ovar.Variable |> Variable.valueCount with
                | Shape.SelectableRange, Some n -> ovar |> OrderVariable.setNthValue (n / 2)
                | _ -> ovar |> OrderVariable.setMedianValue

            let fromList ovar =
                let take f = ovar |> f |> OrderVariable.solvedValue |> Ok

                let doseQuantityOnly reason set =
                    if ovarRef = OrderVariableReference.OrderableDose DoseProperty.Quantity then
                        take set
                    else
                        notSettable reason

                match choice with
                | Choice.Min -> take OrderVariable.setMinValue
                | Choice.Max -> take OrderVariable.setMaxValue
                | Choice.Median -> take median
                | Choice.Nth n -> take (OrderVariable.setNthValue n)
                | Choice.Percentile p ->
                    doseQuantityOnly
                        "a percentile is only for the orderable dose quantity"
                        (OrderVariable.setPercValue p)
                | Choice.Nearest(target, side) ->
                    doseQuantityOnly
                        "a nearest value is only for the orderable dose quantity"
                        (OrderVariable.setNearestValue target side)
                | Choice.Step _ -> notSettable "a range is not steppable"
                |> Result.bind (
                    function
                    | Some vu -> Ok vu
                    | None -> Error(ActionFailure.ValueNotInRange ovarRef)
                )

            match choice, ovar |> OrderVariable.shape with
            // A variable with one value returns that value, so the order is solved again unchanged.
            | (Choice.Min | Choice.Max | Choice.Median | Choice.Nth 0), _ when ovar |> OrderVariable.hasOneValue ->
                ovar |> fromList
            | _, Shape.SelectableList -> ovar |> fromList
            // a percentile and a nearest value count the increments from min to max, not the values of a pruned list
            | (Choice.Percentile _ | Choice.Nearest _), Shape.SelectableRange -> ovar |> fromList
            // A range with a value count is read from its min, increment and max without listing its
            // values, which can be more than a value set holds. As in a list, an nth value outside the
            // count is not in the range.
            | Choice.Nth n, Shape.SelectableRange when
                ovar.Variable |> Variable.valueCount |> Option.exists (fun c -> n < 0 || n >= c)
                ->
                Error(ActionFailure.ValueNotInRange ovarRef)
            | _, Shape.SelectableRange when ovar.Variable |> Variable.valueCount |> Option.isSome -> ovar |> fromList
            | _, Shape.SelectableRange -> ovar |> OrderVariable.minIncrMaxToValues [] None |> fromList
            | Choice.Step(n, incr), Shape.Steppable ->
                // a step is not bounded by the constraints; it never goes below one increment
                let useCalc = incr = StepIncrement.Calculated

                let step =
                    if n >= 0 then
                        OrderVariable.increase useCalc n
                    else
                        OrderVariable.decrease useCalc -n

                match ovar |> step |> OrderVariable.solvedValue with
                | Some vu -> Ok vu
                | None -> Error(ActionFailure.ValueNotInRange ovarRef)
            | _, Shape.Steppable -> notSettable "one value only steps"
            | _, Shape.NotSettable -> notSettable "the range offers nothing to choose"


    /// Sets an order variable back to a target range, such as its calculated constraints, its defined constraints or
    /// any positive value.
    module SetBackTo =


        /// Sets the order variable back to the target. For DefinedUpToOrderable, the orderable quantity
        /// of the order is the maximum.
        let apply target (ord: Order) ovar =
            match target with
            | SetBackTo.Calculated -> ovar |> OrderVariable.applyCalculatedConstraints
            | SetBackTo.CalculatedElseDefined -> ovar |> OrderVariable.applyConstraints
            | SetBackTo.Defined -> ovar |> OrderVariable.applyDefinedConstraints
            | SetBackTo.DefinedUpToOrderable ->
                ovar
                |> OrderVariable.applyDefinedConstraints
                |> OrderVariable.setMaxToValueOf (ord.Orderable.OrderableQuantity |> Quantity.toOrdVar)
            | SetBackTo.MinIncr -> ovar |> OrderVariable.applyOnlyMinIncrConstraints
            | SetBackTo.AnyPositive -> ovar |> OrderVariable.free
            | SetBackTo.PositiveOffIncrement -> ovar |> OrderVariable.setToNonZeroPositive
            | SetBackTo.One -> ovar |> OrderVariable.setToOne
            | SetBackTo.AtLeastOne -> ovar |> OrderVariable.setToAtLeastOne


    /// Tells whether a condition, such as a dose with a single value for every variable, holds on an order.
    module OrderCondition =


        /// Whether the condition holds on the order.
        let holds condition ord =
            match condition with
            | OrderCondition.DoseSolved -> ord |> doseIsSolved
            | OrderCondition.OrderSolved -> ord |> isSolved
            | OrderCondition.HasValues -> ord |> hasValues
            | OrderCondition.CanSetNormDose -> ord |> canSetNormDose
            | OrderCondition.DoseQuantityNotSolved ->
                ord.Orderable.Dose.Quantity
                |> Quantity.toOrdVar
                |> OrderVariable.isSolved
                |> not


    /// Runs the effects of an action on an order, such as setting a variable back, selecting a value or solving the
    /// order. A failed effect returns the order as it was before the effect.
    module OrderEffect =

        open Informedica.GenUnits.Lib


        /// Maps the error of a solve or calculation to SolveFailed with the solver messages, together
        /// with the order it failed on.
        let ofSolve result =
            result
            |> Result.mapError (fun (ord, msgs) -> ord, ActionFailure.SolveFailed msgs)


        /// Solves the order for min and max, or with values, as the mode says.
        let solve logger mode ord =
            match mode with
            | SolveMode.MinMax -> ord |> solveMinMax "Order effect" true logger
            | SolveMode.Values -> ord |> solveOrder "Order effect" true logger
            |> ofSolve


        /// Applies f to the variable that the reference names. Returns NoSuchVariable when the order has
        /// no such variable.
        let withVar ovarRef ord f =
            match ovarRef |> OrderVariableReference.tryGet ord with
            | None -> Error(ord, ActionFailure.NoSuchVariable ovarRef)
            | Some ovar -> ovar |> f


        /// Turns the basic variables into value lists with the cap; WithoutRate leaves the rate out.
        /// The lists include the values of the original order.
        let enumerate caps logger cap rate original ord =
            ord
            |> minIncrMaxToValues caps (cap = ValueCap.Larger) (rate = RateList.WithoutRate) logger original
            |> ofSolve


        /// Makes the rate list of a timed or once timed order whose dose quantity has one value and whose
        /// rate is a range. With SelectMedianRate, a rate that became a list is set to its median and the
        /// order is solved.
        let rateValues caps logger cap selection original (ord: Order) =
            let rateList ord =
                if
                    ord |> rateWaits
                    && ord.Orderable.Dose.Quantity |> Quantity.toOrdVar |> OrderVariable.isSolved
                    && ord.Orderable.Dose |> Dose.rateIsRange
                then
                    ord |> enumerate caps logger cap RateList.WithRate original
                else
                    Ok ord

            match selection with
            | RateSelection.OfferRates -> ord |> rateList
            | RateSelection.SelectMedianRate when ord.Orderable.Dose |> Dose.rateIsRange |> not -> Ok ord
            | RateSelection.SelectMedianRate ->
                ord
                |> rateList
                |> Result.bind (fun ord ->
                    // A rate that did not become a list, or a list of one rate, is not changed.
                    if ord.Orderable.Dose |> Dose.rateIsList |> not then
                        Ok ord
                    else
                        { ord with
                            Order.Orderable.Dose.Rate =
                                ord.Orderable.Dose.Rate |> Rate.apply OrderVariable.setMedianValue
                        }
                        |> solveOrder "Median Rate" true logger
                        |> ofSolve
                )


        /// Returns the names of the variables that the variables in kept do not determine, without the
        /// variables in stays.
        let undetermined kept stays ord =
            let names refs =
                refs
                |> List.choose (OrderVariableReference.tryGet ord)
                |> List.map OrderVariable.getName
                |> Set.ofList

            (ord |> Determination.undeterminedBy (names kept)) - names stays


        /// Returns the names of the variables that the effect sets back, with the target. Returns None for
        /// an effect that sets nothing back, and NoSuchVariable for a reference the order does not have.
        let setsBack ord effect =
            match effect with
            | OrderEffect.SetAllOrderVariableRangesBack target ->
                Ok(Some(ord |> toOrdVars |> List.map OrderVariable.getName |> Set.ofList, target))
            | OrderEffect.SetOrderVariableRangeBack(ovarRef, target) ->
                withVar ovarRef ord (fun ovar -> Ok(Some(Set.singleton (ovar |> OrderVariable.getName), target)))
            | OrderEffect.SetBackUndetermined(kept, stays, target) -> Ok(Some(ord |> undetermined kept stays, target))
            | _ -> Ok None


        /// Returns the names of the variables that the effects set back, also within each list of a FirstThatSucceeds.
        let rec setBackNames ord effects =
            effects
            |> List.map (
                function
                | OrderEffect.FirstThatSucceeds lists -> lists |> List.map (setBackNames ord) |> Set.unionMany
                | eff ->
                    eff
                    |> setsBack ord
                    |> Result.toOption
                    |> Option.flatten
                    |> Option.map fst
                    |> Option.defaultValue Set.empty
            )
            |> Set.unionMany


        /// Returns true when an effect records or recalculates the calculated constraints.
        let recordsConstraints effects =
            effects
            |> List.exists (
                function
                | OrderEffect.RecordCalculatedConstraints
                | OrderEffect.RecalculateConstraints _ -> true
                | _ -> false
            )


        /// Runs one effect. A failure returns the order as it was before the effect, not the partly
        /// solved order of a failed solve.
        let rec apply caps logger effect ord =
            ord |> applyEffect caps logger effect |> Result.mapError (fun (_, f) -> ord, f)


        /// Runs one effect; a failure returns the order the effect failed on.
        and applyEffect caps logger effect (ord: Order) =
            match effect with
            | OrderEffect.SetAllOrderVariableRangesBack _
            | OrderEffect.SetOrderVariableRangeBack _
            | OrderEffect.SetBackUndetermined _ ->
                match setsBack ord effect with
                | Error f -> Error f
                | Ok None -> Ok ord
                | Ok(Some(names, target)) ->
                    ord
                    |> mapOrdVars (fun ovar ->
                        if names |> Set.contains (ovar |> OrderVariable.getName) then
                            ovar |> SetBackTo.apply target ord
                        else
                            ovar
                    )
                    |> Ok
            | OrderEffect.ConstrainOrderVariableRange(ovarRef, vu) ->
                withVar
                    ovarRef
                    ord
                    (fun ovar ->
                        match ovar |> OrderVariable.tryConstrain vu with
                        | Some ovar -> Ok(ord |> fromOrdVars [ ovar ])
                        | None -> Error(ord, ActionFailure.ValueNotInRange ovarRef)
                    )
            | OrderEffect.SelectOrderVariableValue(ovarRef, choice) ->
                withVar
                    ovarRef
                    ord
                    (fun ovar ->
                        match ovar |> Choice.select ovarRef choice with
                        | Ok vu -> ord |> apply caps logger (OrderEffect.ConstrainOrderVariableRange(ovarRef, vu))
                        | Error f -> Error(ord, f)
                    )
            | OrderEffect.SolveOrder mode -> ord |> solve logger mode
            | OrderEffect.EnumerateOrderVariableValues(cap, rate, original) ->
                ord |> enumerate caps logger cap rate original
            | OrderEffect.EnumerateRateValues(cap, selection, original) ->
                ord |> rateValues caps logger cap selection original
            | OrderEffect.CoarsenIncrements maxCount -> ord |> increaseIncrements logger maxCount |> ofSolve
            | OrderEffect.RecordCalculatedConstraints -> ord |> setCalculatedConstraints |> Ok
            | OrderEffect.SetNormDose -> ord |> solveNormDose logger |> ofSolve
            | OrderEffect.SelectNearestComponentQuantity ->
                ord |> pickNearestHigherElseLowerComponentQuantity logger |> ofSolve
            // With one dose count and one component, a complete order reaches every value that a solve
            // leaves, so no value is dropped. With more than one component, a solve can leave a sum of
            // component quantities that no pair of component quantities within the limits gives.
            | OrderEffect.DropImpossibleValues _ when
                ord.Orderable.DoseCount |> Count.toOrdVar |> OrderVariable.hasOneValue
                && ord.Orderable.Components |> List.length = 1
                ->
                Ok ord
            | OrderEffect.DropImpossibleValues ovarRef ->
                withVar
                    ovarRef
                    ord
                    (fun ovar ->
                        match ovar |> CompleteOrder.dropProvenImpossible logger ord with
                        | Some ovar -> ord |> fromOrdVars [ ovar ] |> solve logger SolveMode.Values
                        | None -> Error(ord, ActionFailure.ValueNotInRange ovarRef)
                    )
            | OrderEffect.Unless(conditions, eff) ->
                if conditions |> List.exists (fun c -> ord |> OrderCondition.holds c) then
                    Ok ord
                else
                    ord |> apply caps logger eff
            | OrderEffect.RecalculateConstraints effects ->
                match ord |> withoutCalculatedConstraints |> run caps logger effects with
                | Ok calculated -> ord |> withCalculatedConstraintsOf calculated |> Ok
                | Error(_, f) ->
                    // The effect returns the order unchanged, so the failure is logged, not returned.
                    $"The calculated constraints stay as they are, the effects failed: %A{f}"
                    |> Events.OrderScenario
                    |> Logging.logWarning logger

                    Ok ord
            | OrderEffect.RequireWithinDefinedConstraints ovarRef ->
                withVar
                    ovarRef
                    ord
                    (fun ovar ->
                        if ovar |> OrderVariable.isWithinConstraints false then
                            Ok ord
                        else
                            Error(ord, ActionFailure.ValueNotInRange ovarRef)
                    )
            | OrderEffect.SelectDoseShare share ->
                // The target is read here, because the effects of a step are made from the order before the
                // step, which does not know the new orderable quantity.
                match
                    ord.Orderable.OrderableQuantity
                    |> OrderVariable.Quantity.toOrdVar
                    |> OrderVariable.solvedValue
                with
                | Some total ->
                    let target = total |> ValueUnit.mapValues (fun v -> v * share)
                    let qty = OrderVariableReference.OrderableDose DoseProperty.Quantity

                    ord
                    |> apply
                        caps
                        logger
                        (OrderEffect.SelectOrderVariableValue(qty, Choice.Nearest(target, NearestSide.Closest)))
                | None -> Error(ord, ActionFailure.ValueNotInRange OrderVariableReference.OrderableQuantity)
            | OrderEffect.FirstThatSucceeds lists ->
                // Each list runs on the order as it was before the effect. The failure of the last list is
                // returned when no list succeeds.
                let rec first =
                    function
                    | [] -> Ok ord
                    | [ effects ] -> ord |> run caps logger effects
                    | effects :: rest ->
                        match ord |> run caps logger effects with
                        | Ok o -> Ok o
                        | Error(_, f) ->
                            $"FirstThatSucceeds tries the next list, the list failed: %A{f}"
                            |> Events.OrderScenario
                            |> Logging.logInfo logger

                            first rest

                first lists
            | OrderEffect.KeepOrderOnFailure effects ->
                match ord |> run caps logger effects with
                | Ok o -> Ok o
                | Error(_, f) ->
                    // The effect returns the order unchanged, so the failure is logged, not returned.
                    $"KeepOrderOnFailure kept the order, the effects failed: %A{f}"
                    |> Events.OrderScenario
                    |> Logging.logWarning logger

                    Ok ord


        /// Runs the effects in sequence; the first failure stops them.
        and run caps logger effects ord =
            (Ok ord, effects)
            ||> List.fold (fun acc eff -> acc |> Result.bind (apply caps logger eff))


        /// Adapts the effects to the order of one combination of concentrations. An enumerate effect
        /// includes the values of the original order only when they belong to that combination, so a
        /// value of one concentration is not included in another.
        let forConcentration (ord: Order) effs =
            let invariants =
                ord
                |> OrderVariableReference.invariants
                |> List.choose (OrderVariableReference.tryGet ord)
                |> OrderVariable.byName

            // A value of the original order belongs when the invariant of this combination allows it.
            let belongs (held: OrderVariable) =
                match invariants |> Map.tryFind held.Variable.Name with
                | None -> true
                | Some ovar ->
                    match
                        held |> OrderVariable.getValSetValueUnit, (ovar.DefinedConstraints |> Constraints.getValues)
                    with
                    | Some h, Some vs ->
                        vs
                        |> Variable.ValueRange.ValueSet.toValueUnit
                        |> ValueUnit.intersect h
                        |> ValueUnit.isEmpty
                        |> not
                    | _ -> true

            let originalBelongs original =
                original
                |> toOrdVars
                |> List.filter OrderVariable.hasOneValue
                |> List.forall belongs

            let rec adapt =
                function
                | OrderEffect.EnumerateOrderVariableValues(cap, rate, Some original) when
                    original |> originalBelongs |> not
                    ->
                    OrderEffect.EnumerateOrderVariableValues(cap, rate, None)
                | OrderEffect.EnumerateRateValues(cap, selection, Some original) when original |> originalBelongs |> not ->
                    OrderEffect.EnumerateRateValues(cap, selection, None)
                | OrderEffect.FirstThatSucceeds lists ->
                    lists |> List.map (List.map adapt) |> OrderEffect.FirstThatSucceeds
                | eff -> eff

            effs |> List.map adapt


    /// Decides what a choice on an order variable runs: no command, a command that sets only the value, or a recipe
    /// before the value.
    module SetCommand =


        /// Returns the shape of the variable, but NotSettable for a steppable variable that is not basic
        /// for the schedule. A list is selectable. A range gives a value through ofSet only on a basic
        /// variable, because the range of a derived variable can hold values that no complete order reaches.
        let settable sch ovarRef ovar =
            match ovar |> OrderVariable.shape with
            | Shape.Steppable when ovarRef |> OrderVariableReference.isBasic sch |> not -> Shape.NotSettable
            | shape -> shape


        /// Returns the set command for a choice on a variable with the given shape. A step on a variable
        /// that is not steppable gives no command. A step on the frequency, the dose quantity, the dose
        /// rate or a component orderable quantity, and a percentile of the dose quantity, run a recipe that
        /// first sets back the variables that depend on the set variable, so they follow the new value.
        /// A min, max, median or nth sets only the value: from a list on any variable, from a range only on
        /// a basic variable. On a steppable or not settable variable it also sets only the value, and
        /// Choice.select then refuses it. On a continuous schedule a min, max or median of the dose quantity
        /// gives no command, because the dose quantity is not basic there and the rate has its own choices.
        let ofSet ovarRef sch shape choice =
            match ovarRef, choice with
            | _, Choice.Step _ when shape <> Shape.Steppable -> SetCommand.NoCommand
            | OrderVariableReference.OrderableDose DoseProperty.Quantity, (Choice.Min | Choice.Max | Choice.Median) when
                sch |> Schedule.isContinuous
                ->
                SetCommand.NoCommand
            | OrderVariableReference.ScheduleFrequency, Choice.Step _ ->
                SetCommand.WithRecipe Recipe.ScheduleFrequencyStep
            | OrderVariableReference.OrderableDose DoseProperty.Quantity, Choice.Step _ ->
                SetCommand.WithRecipe Recipe.OrderableDoseQuantityStep
            // on Continuous the dose quantity is not basic, so it has no percentile and no nearest value
            | OrderVariableReference.OrderableDose DoseProperty.Quantity, (Choice.Percentile _ | Choice.Nearest _) when
                ovarRef |> OrderVariableReference.isBasic sch
                ->
                SetCommand.WithRecipe Recipe.OrderableDoseQuantityPercentile
            | OrderVariableReference.OrderableDose DoseProperty.Rate, Choice.Step _ ->
                SetCommand.WithRecipe Recipe.OrderableDoseRateStep
            | OrderVariableReference.ComponentOrderableQuantity c, Choice.Step _ ->
                SetCommand.WithRecipe(Recipe.ComponentOrderableQuantityStep c)
            | _, (Choice.Min | Choice.Max | Choice.Median | Choice.Nth _) when
                shape = Shape.SelectableRange
                && ovarRef |> OrderVariableReference.isBasic sch |> not
                ->
                SetCommand.NoCommand
            | _, (Choice.Min | Choice.Max | Choice.Median | Choice.Nth _) -> SetCommand.ValueOnly
            | _ -> SetCommand.NoCommand


    /// Returns the effects of each recipe, a step or percentile on a variable or a recalculation, and returns the
    /// recalculation recipe for a variable on the schedule of an order.
    module Recipe =


        /// Returns the references to the orderable quantity of each component, the preparation that a
        /// recipe does not change.
        let keptPreparation ord =
            ord |> components |> List.map OrderVariableReference.ComponentOrderableQuantity


        /// Sets every variable that the variables in kept do not determine back to any positive value,
        /// except the variables in stays, such as the target of a step, which gets the value of the step.
        let freeUndetermined kept stays =
            OrderEffect.SetBackUndetermined(kept, stays, SetBackTo.AnyPositive)


        /// Returns the effect that sets the variable back to the target.
        let setFloor ovarRef target = OrderEffect.SetOrderVariableRangeBack(ovarRef, target)


        /// Returns the dose rate reference when the schedule has an administration time, so a step keeps
        /// the rate.
        let keptRate (ord: Order) =
            [
                if ord.Schedule |> Schedule.hasTime then
                    OrderVariableReference.OrderableDose DoseProperty.Rate
            ]


        /// Returns the dose rate reference when the step keeps the rate and the schedule has an administration
        /// time.
        let stepKeptRate stepRate ord =
            match stepRate with
            | StepTimedDoseRate.Kept -> ord |> keptRate
            | StepTimedDoseRate.Released -> []


        /// Returns the effects that set the dose rate back to its defined constraints and the time to its
        /// calculated constraints, when the step releases the rate and the schedule has an administration time.
        let releasedRate stepRate (ord: Order) =
            [
                match stepRate with
                | StepTimedDoseRate.Released when ord.Schedule |> Schedule.hasTime ->
                    setFloor (OrderVariableReference.OrderableDose DoseProperty.Rate) SetBackTo.Defined
                    setFloor OrderVariableReference.ScheduleTime SetBackTo.Calculated
                | _ -> ()
            ]


        /// The step of the frequency: keeps the dose quantity, the preparation, the rate, the order
        /// count and the invariants, so the doses per time follow the frequency.
        let scheduleFrequencyStep ord =
            [
                freeUndetermined
                    [
                        OrderVariableReference.OrderableDose DoseProperty.Quantity
                        yield! ord |> keptPreparation
                        yield! ord |> keptRate
                        OrderVariableReference.OrderableOrderCount
                        yield! ord |> OrderVariableReference.invariants
                    ]
                    [ OrderVariableReference.ScheduleFrequency ]
            ]


        /// The step of the dose quantity: keeps the frequency, the rate unless the step releases it, the
        /// order count, the invariants and, with more than one component, the preparation. The dose count
        /// goes to 1 with one component, to at least 1 with more. The orderable quantity of a single
        /// component is freed with the rest, and so keeps its increment.
        let orderableDoseQuantityStep stepRate ord =
            let isSingle = ord |> components |> List.length = 1

            [
                freeUndetermined
                    [
                        OrderVariableReference.ScheduleFrequency
                        yield! ord |> stepKeptRate stepRate
                        OrderVariableReference.OrderableOrderCount

                        if not isSingle then
                            yield! ord |> keptPreparation

                        yield! ord |> OrderVariableReference.invariants
                    ]
                    [ OrderVariableReference.OrderableDose DoseProperty.Quantity ]

                if isSingle then
                    setFloor OrderVariableReference.OrderableDoseCount SetBackTo.One
                else
                    setFloor OrderVariableReference.OrderableDoseCount SetBackTo.AtLeastOne

                yield! ord |> releasedRate stepRate
            ]


        /// The percentile of the dose quantity: keeps the frequency, the preparation, the order count
        /// and the invariants. The dose quantity goes to its defined constraints up to the orderable
        /// quantity, the adjusted dose quantity and the dose rate to their defined constraints, the dose
        /// count to at least 1, and on a schedule with a time the time to its calculated constraints.
        let orderableDoseQuantityPercentile (ord: Order) =
            let dose = OrderVariableReference.OrderableDose

            [
                freeUndetermined
                    [
                        OrderVariableReference.ScheduleFrequency
                        yield! ord |> keptPreparation
                        OrderVariableReference.OrderableOrderCount
                        yield! ord |> OrderVariableReference.invariants
                    ]
                    []

                if ord.Schedule |> Schedule.hasTime then
                    setFloor OrderVariableReference.ScheduleTime SetBackTo.Calculated

                setFloor (dose DoseProperty.Quantity) SetBackTo.DefinedUpToOrderable
                setFloor (dose DoseProperty.QuantityAdjust) SetBackTo.Defined
                setFloor (dose DoseProperty.Rate) SetBackTo.Defined
                setFloor OrderVariableReference.OrderableDoseCount SetBackTo.AtLeastOne
            ]


        /// The step of the dose rate: keeps the frequency, the dose quantity, the preparation, the
        /// order count and the invariants, so the time and the rates of the components and items
        /// follow the rate.
        let orderableDoseRateStep ord =
            [
                freeUndetermined
                    [
                        OrderVariableReference.ScheduleFrequency
                        OrderVariableReference.OrderableDose DoseProperty.Quantity
                        yield! ord |> keptPreparation
                        OrderVariableReference.OrderableOrderCount
                        yield! ord |> OrderVariableReference.invariants
                    ]
                    [ OrderVariableReference.OrderableDose DoseProperty.Rate ]
            ]


        /// The step of the orderable quantity of the component name: keeps the frequency, the
        /// orderable quantities of the other components, the rate unless the step releases it, the order
        /// count, the invariants and, with one component, the dose quantity. The orderable quantity of the
        /// orderable goes to its min and increment; with more than one component the dose quantity goes to
        /// its min and increment and the dose count to 1, or to at least 1 when the step releases the rate.
        let componentOrderableQuantityStep stepRate name ord =
            let isSingle = ord |> components |> List.length = 1

            [
                freeUndetermined
                    [
                        OrderVariableReference.ScheduleFrequency

                        for c in ord |> components do
                            if BCL.String.equalsCapInsens c name |> not then
                                OrderVariableReference.ComponentOrderableQuantity c

                        yield! ord |> stepKeptRate stepRate
                        OrderVariableReference.OrderableOrderCount

                        if isSingle then
                            OrderVariableReference.OrderableDose DoseProperty.Quantity

                        yield! ord |> OrderVariableReference.invariants
                    ]
                    [ OrderVariableReference.ComponentOrderableQuantity name ]

                setFloor OrderVariableReference.OrderableQuantity SetBackTo.MinIncr

                if not isSingle then
                    setFloor (OrderVariableReference.OrderableDose DoseProperty.Quantity) SetBackTo.MinIncr

                    // A step that releases the rate selects the dose share afterwards, so the dose may be a part
                    // of the orderable quantity and the whole orderable quantity need not fit the rate and time.
                    match stepRate with
                    | StepTimedDoseRate.Kept -> setFloor OrderVariableReference.OrderableDoseCount SetBackTo.One
                    | StepTimedDoseRate.Released ->
                        setFloor OrderVariableReference.OrderableDoseCount SetBackTo.AtLeastOne

                yield! ord |> releasedRate stepRate
            ]


        /// Returns the references in refs whose variables lie within their constraints, so a variable
        /// that a step moved outside its constraints is set back by the recalculation.
        let keptWithinConstraints ord refs =
            refs
            |> List.filter (
                OrderVariableReference.tryGet ord
                >> Option.exists (OrderVariable.isWithinConstraints true)
            )


        /// Sets every variable that the variables in kept, within their constraints, do not determine back
        /// to its calculated constraints.
        let setBackUndetermined ord kept =
            OrderEffect.SetBackUndetermined(kept |> keptWithinConstraints ord, [], SetBackTo.Calculated)


        /// The recalculation of the kind Dose: keeps the frequency, the order count and the invariants.
        /// The preparation is not kept, because a fixed preparation limits the dose to the preparation
        /// divided by the dose count, a single value when the dose count has one value.
        let reCalcDose ord =
            [
                [
                    OrderVariableReference.ScheduleFrequency
                    OrderVariableReference.OrderableOrderCount
                    yield! ord |> OrderVariableReference.invariants
                ]
                |> setBackUndetermined ord
            ]


        /// The recalculation of the kind Per time: keeps the order count and the invariants, but not the
        /// frequency, because the dose per time is the dose quantity times the frequency. When the order has
        /// one component and the calculated constraints of the dose quantity hold one value, only the product
        /// can change the dose per time, so the component quantity and the item quantities and
        /// concentrations of that component are not kept either.
        let reCalcPerTime (ord: Order) =
            let name = WrappedString.Name.toString

            let isQuantityFixed =
                ord.Orderable.Dose.Quantity
                |> Quantity.toOrdVar
                |> OrderVariable.hasOneCalculatedValue

            let product =
                match ord.Orderable.Components with
                | [ c ] when isQuantityFixed ->
                    [
                        OrderVariableReference.ComponentQuantity(c.Name |> name)

                        for i in c.Items do
                            OrderVariableReference.ItemComponentQuantity(c.Name |> name, i.Name |> name)
                            OrderVariableReference.ItemComponentConcentration(c.Name |> name, i.Name |> name)
                    ]
                | _ -> []

            [
                [
                    OrderVariableReference.OrderableOrderCount
                    yield! ord |> OrderVariableReference.invariants |> List.except product
                ]
                |> setBackUndetermined ord
            ]


        /// The recalculation of the kind Time: keeps the frequency, the order count and the invariants.
        /// It also keeps the preparation and the dose quantity, except when the preparation is outside its
        /// constraints or the time is fixed. A fixed time ties the dose to the rate, and a dose count with
        /// one value ties the preparation to the dose.
        let reCalcTime ord =
            let isTimeFixed = ord.Schedule |> Schedule.isTimeFixed
            let isPrepFree = ord |> isPrepWithinConstraints |> not || isTimeFixed

            [
                [
                    OrderVariableReference.ScheduleFrequency
                    OrderVariableReference.OrderableOrderCount

                    // On a continuous schedule the dose quantity is the preparation, which the recipe
                    // keeps or frees together with the preparation.
                    if ord.Schedule |> Schedule.isContinuous |> not && not isPrepFree then
                        OrderVariableReference.OrderableDose DoseProperty.Quantity

                    if not isPrepFree then
                        yield! ord |> keptPreparation

                    yield! ord |> OrderVariableReference.invariants
                ]
                |> setBackUndetermined ord
            ]


        /// The effects of a recipe on the order, with a step of the dose quantity or of a component orderable
        /// quantity treating the rate as stepRate says.
        let effectsWith stepRate recipe ord =
            match recipe with
            | Recipe.ScheduleFrequencyStep -> ord |> scheduleFrequencyStep
            | Recipe.OrderableDoseQuantityStep -> ord |> orderableDoseQuantityStep stepRate
            | Recipe.OrderableDoseQuantityPercentile -> ord |> orderableDoseQuantityPercentile
            | Recipe.OrderableDoseRateStep -> ord |> orderableDoseRateStep
            | Recipe.ComponentOrderableQuantityStep c -> ord |> componentOrderableQuantityStep stepRate c
            | Recipe.ReCalcDose -> ord |> reCalcDose
            | Recipe.ReCalcPerTime -> ord |> reCalcPerTime
            | Recipe.ReCalcTime -> ord |> reCalcTime


        /// The effects of a recipe on the order; a step keeps the rate.
        let effects recipe ord = ord |> effectsWith StepTimedDoseRate.Kept recipe


        /// Returns the recalculation recipe for the variable on the schedule of the order: Dose, Per time
        /// or Time. Returns None for a variable that no recipe recalculates on that schedule, and for an
        /// item dose of a component without dose constraints.
        let forReCalcCommand ovarRef (ord: Order) =
            let isUnconstrained =
                match ovarRef with
                | OrderVariableReference.ItemDose(c, _, _) ->
                    ord.Orderable
                    |> Orderable.tryComponent c
                    |> Option.exists Orderable.Component.isDoseConstrained
                    |> not
                | _ -> false

            // No recalculation command names the orderable dose quantity or rate; the order program
            // recalculates them for its own actions.
            let kind =
                match ovarRef with
                | OrderVariableReference.OrderableDose DoseProperty.Quantity
                | OrderVariableReference.ItemDose(_, _, DoseProperty.Quantity)
                | OrderVariableReference.ItemDose(_, _, DoseProperty.QuantityAdjust) -> Some Recipe.ReCalcDose
                | OrderVariableReference.ItemDose(_, _, DoseProperty.PerTime)
                | OrderVariableReference.ItemDose(_, _, DoseProperty.PerTimeAdjust) -> Some Recipe.ReCalcPerTime
                | OrderVariableReference.ScheduleTime
                | OrderVariableReference.OrderableDose DoseProperty.Rate
                | OrderVariableReference.ItemDose(_, _, DoseProperty.Rate)
                | OrderVariableReference.ItemDose(_, _, DoseProperty.RateAdjust) -> Some Recipe.ReCalcTime
                | _ -> None

            match kind, ord.Schedule with
            | _ when isUnconstrained -> None
            | Some Recipe.ReCalcDose, (Once | Discontinuous _ | Timed _ | OnceTimed _)
            | Some Recipe.ReCalcPerTime, (Discontinuous _ | Timed _)
            | Some Recipe.ReCalcTime, (Continuous _ | Timed _ | OnceTimed _) -> kind
            | _ -> None


    /// Returns the solver messages of a failed solve, and an empty list for any other action failure.
    module ActionFailure =

        /// Returns the solver messages of a SolveFailed failure, and an empty list for any other failure.
        let toMessages =
            function
            | ActionFailure.SolveFailed msgs -> msgs
            | _ -> []


    /// Returns the effects of an action on an order and runs actions, once per combination of concentrations when a
    /// component has several concentrations.
    module OrderAction =

        open FsToolkit.ErrorHandling
        open Informedica.Utils.Lib.BCL
        open Informedica.GenUnits.Lib


        /// The smallest number of components an order has to get the median preset.
        let minPresetComponents = 2


        /// Whether an order gets the median preset: an order that is not continuous, with at least
        /// minPresetComponents components, each with one concentration. An order with a component that has more
        /// than one concentration does not, because the prescriber chooses the concentration first. A continuous
        /// order does not, because the prescriber chooses the concentration through the component quantities.
        let getsPreset (ord: Order) =
            let hasOneConcentration cmp =
                cmp |> Orderable.Component.concentrations (fun _ -> true) |> List.length <= 1

            ord.Schedule |> Schedule.isContinuous |> not
            && ord.Orderable.Components |> List.length >= minPresetComponents
            && ord.Orderable.Components |> List.forall hasOneConcentration


        /// Whether an order got the median preset when it was made: the check of getsPreset on the order with every
        /// variable set back to its defined constraints. The calculation of the min and max can leave a single
        /// concentration of a component, and the order then still gets no preset after a reset or a recalculation.
        let gotPreset ord =
            ord |> mapOrdVars OrderVariable.applyDefinedConstraints |> getsPreset


        /// Whether the median preset of an order also sets the dose rate: the order got the median preset and its
        /// rate waits for the dose quantity, as the rate of a timed or once timed order does.
        let gotRatePreset ord = ord |> rateWaits && ord |> gotPreset


        /// The effect that fails when the administration time lies outside its defined constraints.
        let timeFits = OrderEffect.RequireWithinDefinedConstraints OrderVariableReference.ScheduleTime


        /// The effect that sets the dose rate to its median and solves the order for min and max, unless the dose
        /// quantity is not a single value. When the median cannot be set, the order stays as it was.
        let medianRate =
            OrderEffect.Unless(
                [ OrderCondition.DoseQuantityNotSolved ],
                OrderEffect.KeepOrderOnFailure
                    [
                        OrderEffect.SelectOrderVariableValue(
                            OrderVariableReference.OrderableDose DoseProperty.Rate,
                            Choice.Median
                        )
                        OrderEffect.SolveOrder SolveMode.MinMax
                    ]
            )


        /// Returns the effect that sets the orderable quantity of each component to its median, in the order of the
        /// components, and solves the order for min and max after each one. When a component quantity cannot be set
        /// to a median, the order stays as it was.
        let medianComponentQuantities (ord: Order) =
            ord.Orderable.Components
            |> List.collect (fun cmp ->
                [
                    cmp.Name
                    |> WrappedString.Name.toString
                    |> OrderVariableReference.ComponentOrderableQuantity
                    |> fun ovarRef -> OrderEffect.SelectOrderVariableValue(ovarRef, Choice.Median)
                    OrderEffect.SolveOrder SolveMode.MinMax
                ]
            )
            |> OrderEffect.KeepOrderOnFailure


        /// Returns the preset actions of an order, so that the order is solved when it is shown. An order that gets
        /// the median preset gets its component quantities set to their medians, and then its dose rate when the
        /// rate waits for the dose quantity. Any other order gets no preset actions.
        let presetActions ord =
            [
                if ord |> getsPreset then
                    OrderAction.PresetMedianComponentQuantities

                    if ord |> rateWaits then
                        OrderAction.PresetMedianRate
            ]


        /// Returns the effect that sets the dose rate to rate when the time fits it, else to the smallest rate
        /// that fits, so the time is as long as its constraints allow.
        let rateElseSmallest rate =
            let rte = OrderVariableReference.OrderableDose DoseProperty.Rate

            OrderEffect.FirstThatSucceeds
                [
                    [
                        OrderEffect.ConstrainOrderVariableRange(rte, rate)
                        OrderEffect.SolveOrder SolveMode.MinMax
                        timeFits
                    ]
                    [
                        OrderEffect.SelectOrderVariableValue(rte, Choice.Min)
                        OrderEffect.SolveOrder SolveMode.MinMax
                    ]
                ]


        /// Returns the effects that keep the dose rate of the order when the time fits it, else set the
        /// smallest rate that fits. Returns no effects when the rate has no single value.
        let keepRateElseSmallest (ord: Order) =
            match
                ord.Orderable.Dose.Rate
                |> OrderVariable.Rate.toOrdVar
                |> OrderVariable.solvedValue
            with
            | Some rate -> [ rateElseSmallest rate ]
            | None -> []


        /// Returns the dose quantity divided by the orderable quantity, when both have a single value and the
        /// orderable quantity is above 0.
        let doseShare (ord: Order) =
            let single q =
                q
                |> OrderVariable.Quantity.toOrdVar
                |> OrderVariable.solvedValue
                |> Option.bind (ValueUnit.getBaseValue >> Array.tryExactlyOne)

            match ord.Orderable.Dose.Quantity |> single, ord.Orderable.OrderableQuantity |> single with
            | Some dose, Some total when total > 0N -> Some(dose / total)
            | _ -> None


        /// Returns the effects of an action on the order. Returns NoSuchVariable for a reference the order
        /// does not have, and NoRecipe for an action without a recipe.
        let rec effects action (ord: Order) =
            let cap =
                if ord |> hasAtMostTwoComponents then
                    ValueCap.Larger
                else
                    ValueCap.Default

            let rate =
                if ord |> rateWaits then
                    RateList.WithoutRate
                else
                    RateList.WithRate

            // Makes the value lists from the constraints, unless the dose or the order is solved, and drops
            // the orderable quantities that no complete order reaches. An order with more than two
            // components keeps its ranges.
            let calcValues =
                let unsolved eff =
                    OrderEffect.Unless([ OrderCondition.DoseSolved; OrderCondition.OrderSolved ], eff)

                [
                    if ord |> hasAtMostTwoComponents then
                        unsolved (OrderEffect.EnumerateOrderVariableValues(ValueCap.Default, rate, None))

                        if ord |> rateWaits then
                            unsolved (
                                OrderEffect.EnumerateRateValues(ValueCap.Default, RateSelection.SelectMedianRate, None)
                            )

                        unsolved (OrderEffect.DropImpossibleValues OrderVariableReference.OrderableQuantity)
                ]

            // Makes the value lists when the order has none, solves with values when the order is not
            // solved, picks the nearest component quantity and makes the rate list.
            let values selection original =
                [
                    OrderEffect.Unless(
                        [ OrderCondition.HasValues ],
                        OrderEffect.EnumerateOrderVariableValues(cap, rate, None)
                    )
                    OrderEffect.Unless([ OrderCondition.OrderSolved ], OrderEffect.SolveOrder SolveMode.Values)
                    OrderEffect.SelectNearestComponentQuantity
                    OrderEffect.EnumerateRateValues(cap, selection, original)
                ]

            // Solves the constraints for min and max, coarsens the increments and records the result
            // as the calculated constraints.
            let calculateConstraints =
                [
                    OrderEffect.SetAllOrderVariableRangesBack SetBackTo.CalculatedElseDefined
                    OrderEffect.SolveOrder SolveMode.MinMax
                    OrderEffect.CoarsenIncrements 10
                    OrderEffect.RecordCalculatedConstraints
                ]

            match action with
            // A min, max or median of the dose rate changes nothing on an order whose rate waits for the dose
            // quantity while that dose quantity has more than one value, as the median preset does. The rate
            // range is then the hull of the rates of every dose quantity, so its min, max or median can belong
            // to no complete order.
            | OrderAction.Set(OrderVariableReference.OrderableDose DoseProperty.Rate,
                              (Choice.Min | Choice.Max | Choice.Median)) when
                ord |> rateWaits
                && ord |> OrderCondition.holds OrderCondition.DoseQuantityNotSolved
                ->
                Ok []
            | OrderAction.Set(ovarRef, choice) ->
                // An nth is solved with values, as a selection from a list is. On an order without lists, a
                // solve for min and max first carries the value through, because the lists are made with a cap
                // that thins them, and a list thinned before the narrowing can miss the values that the set
                // value needs. A min, max or median on an order with lists is solved with values, because a
                // solve for min and max leaves every listed value within the new bounds, also the values that
                // the set value no longer reaches. The other choices are solved for min and max.
                let solve =
                    match choice with
                    | Choice.Nth _ when ord |> hasValues -> values RateSelection.SelectMedianRate None
                    | Choice.Nth _ ->
                        OrderEffect.SolveOrder SolveMode.MinMax
                        :: values RateSelection.SelectMedianRate None
                    | Choice.Min
                    | Choice.Max
                    | Choice.Median when ord |> hasValues -> [ OrderEffect.SolveOrder SolveMode.Values ]
                    | _ -> [ OrderEffect.SolveOrder SolveMode.MinMax ]

                let setValue recipe ovar =
                    // The value is selected from the range before the recipe runs. A step sets the
                    // variable back to any positive value before the new value; any other choice
                    // narrows the range.
                    let replace =
                        match choice with
                        | Choice.Step _ -> [ OrderEffect.SetOrderVariableRangeBack(ovarRef, SetBackTo.AnyPositive) ]
                        | _ -> []

                    ovar
                    |> Choice.select ovarRef choice
                    |> Result.map (fun vu ->
                        recipe
                        @ replace
                        @ [ OrderEffect.ConstrainOrderVariableRange(ovarRef, vu) ]
                        @ solve
                    )

                match ovarRef |> OrderVariableReference.tryGet ord with
                | None -> Error(ActionFailure.NoSuchVariable ovarRef)
                | Some ovar ->
                    match
                        SetCommand.ofSet ovarRef ord.Schedule (ovar |> SetCommand.settable ord.Schedule ovarRef) choice
                    with
                    | SetCommand.NoCommand -> Error(ActionFailure.NoRecipe action)
                    // A percentile changes nothing until every component orderable quantity has one value.
                    | SetCommand.WithRecipe Recipe.OrderableDoseQuantityPercentile when ord |> isComposed |> not ->
                        Ok []
                    // A percentile is selected from the range its recipe gives. A timed order keeps its rate when
                    // the time fits, else gets the smallest rate that fits. An order without a single rate that got
                    // the median preset gets the median rate, as the preset sets it.
                    | SetCommand.WithRecipe Recipe.OrderableDoseQuantityPercentile ->
                        Ok
                            [
                                yield! ord |> Recipe.effects Recipe.OrderableDoseQuantityPercentile
                                OrderEffect.SelectOrderVariableValue(ovarRef, choice)
                                yield! solve

                                match ord.Schedule |> Schedule.hasTime, ord |> keepRateElseSmallest with
                                | true, (_ :: _ as effs) -> yield! effs
                                | _ when ord |> gotRatePreset -> medianRate
                                | _ -> ()
                            ]
                    // A step of the dose quantity on a timed order keeps the rate while the time fits, else
                    // releases the rate and sets the smallest rate that fits.
                    | SetCommand.WithRecipe(Recipe.OrderableDoseQuantityStep as recipe) when
                        ord.Schedule |> Schedule.hasTime
                        ->
                        match
                            ovar |> setValue (ord |> Recipe.effectsWith StepTimedDoseRate.Kept recipe),
                            ovar |> setValue (ord |> Recipe.effectsWith StepTimedDoseRate.Released recipe)
                        with
                        | Ok kept, Ok released ->
                            Ok
                                [
                                    OrderEffect.FirstThatSucceeds
                                        [ kept @ [ timeFits ]; released @ (ord |> keepRateElseSmallest) ]
                                ]
                        | Error f, _
                        | _, Error f -> Error f
                    // A step of the dose rate on a timed order keeps the dose quantity while the time fits, else
                    // gives the dose quantity its range again and selects the dose closest to the old dose, so the
                    // dose changes by the least amount that fits the time.
                    | SetCommand.WithRecipe(Recipe.OrderableDoseRateStep as recipe) when
                        ord.Schedule |> Schedule.hasTime
                        ->
                        let qty = OrderVariableReference.OrderableDose DoseProperty.Quantity

                        match
                            ord.Orderable.Dose.Quantity
                            |> OrderVariable.Quantity.toOrdVar
                            |> OrderVariable.solvedValue,
                            ovar |> setValue (ord |> Recipe.effects recipe),
                            ovar |> setValue (ord |> Recipe.effects Recipe.OrderableDoseQuantityPercentile)
                        with
                        | Some dose, Ok kept, Ok released ->
                            let closestDose =
                                [
                                    OrderEffect.SelectOrderVariableValue(qty, Choice.Nearest(dose, NearestSide.Closest))
                                    OrderEffect.SolveOrder SolveMode.MinMax
                                ]

                            Ok
                                [
                                    OrderEffect.FirstThatSucceeds [ kept @ [ timeFits ]; released @ closestDose ]
                                ]
                        | None, _, _ -> ovar |> setValue (ord |> Recipe.effects recipe)
                        | _, Error f, _
                        | _, _, Error f -> Error f
                    // A step of a component orderable quantity on a timed order with more than one component
                    // releases the rate, steps the component, gives the dose quantity its range again, and selects
                    // the dose closest to the old share of the new orderable quantity. The rate is kept when the
                    // time fits, else the smallest rate that fits is set.
                    | SetCommand.WithRecipe(Recipe.ComponentOrderableQuantityStep _ as recipe) when
                        ord.Schedule |> Schedule.hasTime && ord.Orderable.Components |> List.length > 1
                        ->
                        match ord |> doseShare with
                        | Some share ->
                            ovar
                            |> setValue (ord |> Recipe.effectsWith StepTimedDoseRate.Released recipe)
                            |> Result.map (fun step ->
                                [
                                    yield! step
                                    yield! ord |> Recipe.effects Recipe.OrderableDoseQuantityPercentile
                                    OrderEffect.SelectDoseShare share
                                    OrderEffect.SolveOrder SolveMode.MinMax

                                    match ord |> keepRateElseSmallest with
                                    | [] when ord |> gotRatePreset -> medianRate
                                    | effs -> yield! effs
                                ]
                            )
                        | None -> ovar |> setValue (ord |> Recipe.effects recipe)
                    | SetCommand.WithRecipe recipe -> ovar |> setValue (ord |> Recipe.effects recipe)
                    | SetCommand.ValueOnly -> ovar |> setValue []
            | OrderAction.ReCalc ovarRef ->
                match ovarRef |> OrderVariableReference.tryGet ord, Recipe.forReCalcCommand ovarRef ord with
                | None, _ -> Error(ActionFailure.NoSuchVariable ovarRef)
                | _, None -> Error(ActionFailure.NoRecipe action)
                | Some _, Some recipe ->
                    // After a Dose or Per time recalculation the increments are coarsened before the lists
                    // are made. The lists include the values of the order as the action received it, so those
                    // values stay selectable. The rate list is offered without a selected rate, except for an
                    // order that got the median preset, whose rate is set to the median of the list.
                    let rateSelection =
                        if ord |> gotRatePreset then
                            RateSelection.SelectMedianRate
                        else
                            RateSelection.OfferRates

                    Ok
                        [
                            yield! ord |> Recipe.effects recipe
                            OrderEffect.SolveOrder SolveMode.MinMax
                            if recipe = Recipe.ReCalcDose || recipe = Recipe.ReCalcPerTime then
                                OrderEffect.CoarsenIncrements 100
                            OrderEffect.EnumerateOrderVariableValues(ValueCap.Larger, rate, Some ord)
                            yield! values rateSelection (Some ord)
                            OrderEffect.SolveOrder SolveMode.Values
                            OrderEffect.DropImpossibleValues ovarRef
                        ]
            // An order without a per kg or per m2 limit is not changed by another adjust value.
            | OrderAction.Readjust when
                not (
                    ord |> EquationMapping.usesAdjust
                    || ord |> EquationMapping.usesOrderableQuantityAdjust
                )
                ->
                Ok []
            | OrderAction.Readjust ->
                // The dose values and the component quantities are given, so each per kg or per m2 value is
                // calculated from them, also when it falls outside its constraints or off its increment.
                Ok
                    [
                        OrderEffect.RecalculateConstraints calculateConstraints

                        for ovarRef in ord |> OrderVariableReference.adjusted do
                            OrderEffect.SetOrderVariableRangeBack(ovarRef, SetBackTo.PositiveOffIncrement)

                        OrderEffect.SolveOrder SolveMode.Values
                    ]
            | OrderAction.CalcConstraints -> Ok calculateConstraints
            | OrderAction.PresetMedianComponentQuantities -> Ok [ ord |> medianComponentQuantities ]
            | OrderAction.PresetMedianRate -> Ok [ medianRate ]
            // The norm dose needs dose values. When making them or setting the norm dose fails, the order stays as
            // it was.
            | OrderAction.SetNormDose ->
                Ok
                    [
                        if ord |> hasNormDose && ord |> hasAtMostTwoComponents then
                            OrderEffect.KeepOrderOnFailure
                                [
                                    OrderEffect.Unless(
                                        [ OrderCondition.CanSetNormDose ],
                                        OrderEffect.KeepOrderOnFailure
                                            [ OrderEffect.EnumerateOrderVariableValues(ValueCap.Larger, rate, None) ]
                                    )

                                    OrderEffect.SetNormDose
                                ]
                    ]
            | OrderAction.Reset when ord |> gotPreset ->
                // A reset sets the order back to its calculated constraints. When the order got the median
                // preset when it was made, the reset sets each component quantity to its median again, and the
                // rate too when the rate waits for the dose quantity. When the order is still not solved after
                // that, the reset makes the value lists in the same way as for an order without the preset.
                let unlessSolved eff = OrderEffect.Unless([ OrderCondition.OrderSolved ], eff)

                ord
                |> presetActions
                |> List.traverseResultM (fun presetAction -> ord |> effects presetAction)
                |> Result.map (fun presets ->
                    [
                        OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated
                        yield! presets |> List.concat
                        unlessSolved (OrderEffect.EnumerateOrderVariableValues(cap, rate, None))
                        unlessSolved (OrderEffect.EnumerateRateValues(cap, RateSelection.OfferRates, None))
                        unlessSolved (OrderEffect.SolveOrder SolveMode.Values)
                    ]
                )
            | OrderAction.Reset ->
                // Creating the order set calculated constraints within the defined constraints of every
                // variable, so the reset goes back to them.
                Ok
                    [
                        OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated
                        OrderEffect.EnumerateOrderVariableValues(cap, rate, None)
                        if ord |> rateWaits then
                            OrderEffect.EnumerateRateValues(cap, RateSelection.OfferRates, None)
                        OrderEffect.Unless([ OrderCondition.OrderSolved ], OrderEffect.SolveOrder SolveMode.Values)
                    ]
            | OrderAction.SetComponentQuantities qtys ->
                // A given quantity need not lie on the increments of the order components, so every
                // variable goes back to its defined constraints first. A quantity outside those constraints,
                // as a step can set, is set as a step sets it. A quantity that the order does not allow
                // either way leaves the range of its component unchanged. A component without a given
                // quantity gets its median.
                Ok
                    [
                        OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Defined
                        OrderEffect.SolveOrder SolveMode.MinMax
                        for cmp, qty in qtys do
                            let cmpRef = OrderVariableReference.ComponentOrderableQuantity cmp

                            OrderEffect.KeepOrderOnFailure
                                [
                                    OrderEffect.FirstThatSucceeds
                                        [
                                            [
                                                OrderEffect.ConstrainOrderVariableRange(cmpRef, qty)
                                                OrderEffect.SolveOrder SolveMode.MinMax
                                            ]
                                            [
                                                yield!
                                                    ord
                                                    |> Recipe.effectsWith
                                                        StepTimedDoseRate.Released
                                                        (Recipe.ComponentOrderableQuantityStep cmp)
                                                OrderEffect.SetOrderVariableRangeBack(cmpRef, SetBackTo.AnyPositive)
                                                OrderEffect.ConstrainOrderVariableRange(cmpRef, qty)
                                                OrderEffect.SolveOrder SolveMode.MinMax
                                            ]
                                        ]
                                ]

                        // A component without a given quantity, such as a component that was just added, gets the
                        // median of its range, as the preset of a new order gives it.
                        let given = qtys |> List.map fst

                        for cmp in ord.Orderable.Components do
                            let cmpName = cmp.Name |> WrappedString.Name.toString

                            if given |> List.exists (BCL.String.equalsCapInsens cmpName) |> not then
                                OrderEffect.KeepOrderOnFailure
                                    [
                                        OrderEffect.SelectOrderVariableValue(
                                            OrderVariableReference.ComponentOrderableQuantity cmpName,
                                            Choice.Median
                                        )
                                        OrderEffect.SolveOrder SolveMode.MinMax
                                    ]
                        // The same value lists as a newly created order gets.
                        yield! calcValues
                    ]
            // The dose quantity is set as a percentile sets it, so the dose count and the time follow.
            | OrderAction.SetDoseAndRate(dose, rate) when ord |> isComposed && ord.Schedule |> Schedule.hasTime ->
                let qty = OrderVariableReference.OrderableDose DoseProperty.Quantity

                Ok
                    [
                        yield! ord |> Recipe.effects Recipe.OrderableDoseQuantityPercentile
                        match dose with
                        | DoseTarget.Quantity vu ->
                            OrderEffect.SelectOrderVariableValue(qty, Choice.Nearest(vu, NearestSide.AtLeast))
                        | DoseTarget.Share share -> OrderEffect.SelectDoseShare share
                        OrderEffect.SolveOrder SolveMode.MinMax

                        match rate with
                        | Some vu -> rateElseSmallest vu
                        | None when ord |> gotRatePreset -> medianRate
                        | None -> ()
                    ]
            | OrderAction.SetDoseAndRate _ -> Ok []
            | OrderAction.CalcValues -> Ok calcValues


        /// The maximum number of concentration combinations for which an order is solved one by one.
        /// Above it the order is solved once, with every concentration.
        let maxConcentrations = 128


        /// The maximum number of values that the union of the orders per concentration lists.
        /// Above it the union is a range.
        let maxUnionValues = 200


        /// Returns the actions CalcMinMax runs on an order: the constraints, then the preset actions of the order,
        /// then the norm dose. The preset comes before the norm dose, so a norm dose cannot leave component quantities
        /// that no complete order with that dose reaches.
        let calcMinMax ord =
            [
                OrderAction.CalcConstraints
                yield! ord |> presetActions
                OrderAction.SetNormDose
            ]


        /// Runs the actions as one: the effects of every action are decided on the original order and run in the
        /// order of the actions. A failure returns the order as it was before the actions. When a component has
        /// more than one concentration, the effects run once per combination of concentrations, in parallel. The
        /// result is the union of the runs that succeed, so no value of one concentration is combined with a value
        /// of another. When every run fails, the first failure is returned. When the union cannot be listed, the
        /// effects run on the whole order; the rates of an order whose rate waits for its dose quantity count as
        /// listed.
        let runPerConcentration caps logger actions ord =
            // A norm dose set on the union of the runs no longer finds the combinations of concentrations, so the
            // actions of CalcMinMax run within each run.
            match actions |> List.traverseResultM (fun action -> ord |> effects action) with
            | Error f -> Error(ord, f)
            | Ok effs ->
                let effs = effs |> List.concat
                let setBack = OrderEffect.setBackNames ord effs
                let setsBack (ovar: OrderVariable) = setBack |> Set.contains ovar.Variable.Name
                let runOne log o =
                    o |> OrderEffect.run caps log (effs |> OrderEffect.forConcentration o)

                let logInto (events: ConcurrentQueue<_>) =
                    { logger with
                        Logger.Log =
                            fun e ->
                                if logger.Enabled e.Level then
                                    events.Enqueue e
                    }

                let runWhole () =
                    ord
                    |> OrderEffect.run caps logger effs
                    |> Result.mapError (fun (_, f) -> ord, f)

                let waiting = ord |> waitingRateNames

                match ord |> splitPerConcentration maxConcentrations setsBack with
                | [ o ] -> o |> runOne logger |> Result.mapError (fun (_, f) -> ord, f)
                | ords ->
                    // Each run logs into its own queue, and the queues are passed on to the logger in split order after
                    // the runs, also when a run throws, so the events of the runs do not interleave. A queue is used
                    // because one run can log from parallel searches.
                    let runs = ords |> List.toArray |> Array.map (fun o -> o, ConcurrentQueue())

                    let results =
                        try
                            runs
                            |> Array.Parallel.map (fun (o, events) -> o |> runOne (logInto events))
                            |> Array.toList
                        finally
                            for _, events in runs do
                                events |> Seq.iter logger.Log

                    match results |> List.choose Result.toOption with
                    | [] -> results |> List.head |> Result.mapError (fun (_, f) -> ord, f)
                    // A union that becomes a range would offer values that no concentration allows, so
                    // the effects run on the whole order. A waiting rate offers no values, so it stays a
                    // range on an increment.
                    | oks when oks |> isListedUnion waiting maxUnionValues |> not -> runWhole ()
                    | oks ->
                        Ok(
                            oks
                            |> unionPerConcentration maxUnionValues (effs |> OrderEffect.recordsConstraints) waiting ord
                        )


        /// Returns the order with only the value lists it offers: a waiting rate is a range while the dose
        /// quantity has more than one value, and an item orderable concentration is a range while the
        /// orderable quantity has more than one value.
        let offered = waitingRatesToRanges >> orderableConcentrationsToRanges


        /// Runs the actions as runPerConcentration and returns the order with only the value lists it offers.
        let run caps logger actions ord =
            ord |> runPerConcentration caps logger actions |> Result.map offered


    /// Maps an order command or a property command to the actions of the order program. Returns None for a command
    /// that the pipeline processes.
    module CommandBridge =

        /// Returns the order program action for a property command, or None for ComponentInStock,
        /// which the pipeline of the command processes.
        let ofChangeProperty cmd =
            let step n useCalc =
                Choice.Step(
                    n,
                    (if useCalc then
                         StepIncrement.Calculated
                     else
                         StepIncrement.Defined)
                )

            let set ovarRef choice = Some(OrderAction.Set(ovarRef, choice))
            let reCalc ovarRef = Some(OrderAction.ReCalc ovarRef)
            let frq = OrderVariableReference.ScheduleFrequency
            let tme = OrderVariableReference.ScheduleTime
            let orbQty = OrderVariableReference.OrderableQuantity
            let qty = OrderVariableReference.OrderableDose DoseProperty.Quantity
            let rte = OrderVariableReference.OrderableDose DoseProperty.Rate
            let cmpQty c = OrderVariableReference.ComponentOrderableQuantity c
            let cmpQtyAdj c =
                OrderVariableReference.ComponentDose(c, DoseProperty.QuantityAdjust)
            let itmDose c i p = OrderVariableReference.ItemDose(c, i, p)
            let itmCmpCnc c i = OrderVariableReference.ItemComponentConcentration(c, i)
            let itmOrbCnc c i = OrderVariableReference.ItemOrderableConcentration(c, i)
            let itmOrbQty c i = OrderVariableReference.ItemOrderableQuantity(c, i)

            match cmd with
            | IncreaseScheduleFrequency -> set frq (step 1 false)
            | DecreaseScheduleFrequency -> set frq (step -1 false)
            | SetMinScheduleFrequency -> set frq Choice.Min
            | SetMaxScheduleFrequency -> set frq Choice.Max
            | SetMedianScheduleFrequency -> set frq Choice.Median
            | IncreaseOrderableDoseQuantity(n, useCalc) -> set qty (step n useCalc)
            | DecreaseOrderableDoseQuantity(n, useCalc) -> set qty (step -n useCalc)
            | SetOrderableDoseQuantityPerc p -> set qty (Choice.Percentile p)
            | SetOrderableDoseQuantityNearest(target, side) -> set qty (Choice.Nearest(target, side))
            | SetMinOrderableDoseQuantity -> set qty Choice.Min
            | SetMaxOrderableDoseQuantity -> set qty Choice.Max
            | SetMedianOrderableDoseQuantity -> set qty Choice.Median
            | IncreaseOrderableDoseRate(n, useCalc) -> set rte (step n useCalc)
            | DecreaseOrderableDoseRate(n, useCalc) -> set rte (step -n useCalc)
            | SetMinOrderableDoseRate -> set rte Choice.Min
            | SetMaxOrderableDoseRate -> set rte Choice.Max
            | SetMedianOrderableDoseRate -> set rte Choice.Median
            | IncreaseComponentOrderableQuantity(c, n, useCalc) -> set (cmpQty c) (step n useCalc)
            | DecreaseComponentOrderableQuantity(c, n, useCalc) -> set (cmpQty c) (step -n useCalc)
            | SetMinComponentOrderableQuantity c -> set (cmpQty c) Choice.Min
            | SetMaxComponentOrderableQuantity c -> set (cmpQty c) Choice.Max
            | SetMedianComponentOrderableQuantity c -> set (cmpQty c) Choice.Median
            | SetNthScheduleFrequency n -> set frq (Choice.Nth n)
            | SetNthScheduleTime n -> set tme (Choice.Nth n)
            | SetNthOrderableQuantity n -> set orbQty (Choice.Nth n)
            | SetNthOrderableDoseQuantity n -> set qty (Choice.Nth n)
            | SetNthOrderableDoseRate n -> set rte (Choice.Nth n)
            | SetNthComponentOrderableQuantity(c, n) -> set (cmpQty c) (Choice.Nth n)
            | SetNthComponentDoseQuantityAdjust(c, n) -> set (cmpQtyAdj c) (Choice.Nth n)
            | SetNthItemDoseQuantity(c, i, n) -> set (itmDose c i DoseProperty.Quantity) (Choice.Nth n)
            | SetNthItemDoseQuantityAdjust(c, i, n) -> set (itmDose c i DoseProperty.QuantityAdjust) (Choice.Nth n)
            | SetNthItemDosePerTime(c, i, n) -> set (itmDose c i DoseProperty.PerTime) (Choice.Nth n)
            | SetNthItemDosePerTimeAdjust(c, i, n) -> set (itmDose c i DoseProperty.PerTimeAdjust) (Choice.Nth n)
            | SetNthItemDoseRate(c, i, n) -> set (itmDose c i DoseProperty.Rate) (Choice.Nth n)
            | SetNthItemDoseRateAdjust(c, i, n) -> set (itmDose c i DoseProperty.RateAdjust) (Choice.Nth n)
            | SetNthItemComponentConcentration(c, i, n) -> set (itmCmpCnc c i) (Choice.Nth n)
            | SetNthItemOrderableConcentration(c, i, n) -> set (itmOrbCnc c i) (Choice.Nth n)
            | SetNthItemOrderableQuantity(c, i, n) -> set (itmOrbQty c i) (Choice.Nth n)
            | ReCalcScheduleTime -> reCalc tme
            | ReCalcOrderableQuantity -> reCalc orbQty
            | ReCalcComponentDoseQuantityAdjust c -> reCalc (cmpQtyAdj c)
            | ReCalcItemDoseQuantity(c, i) -> reCalc (itmDose c i DoseProperty.Quantity)
            | ReCalcItemDoseQuantityAdjust(c, i) -> reCalc (itmDose c i DoseProperty.QuantityAdjust)
            | ReCalcItemDosePerTime(c, i) -> reCalc (itmDose c i DoseProperty.PerTime)
            | ReCalcItemDosePerTimeAdjust(c, i) -> reCalc (itmDose c i DoseProperty.PerTimeAdjust)
            | ReCalcItemDoseRate(c, i) -> reCalc (itmDose c i DoseProperty.Rate)
            | ReCalcItemDoseRateAdjust(c, i) -> reCalc (itmDose c i DoseProperty.RateAdjust)
            | ReCalcItemOrderableConcentration(c, i) -> reCalc (itmOrbCnc c i)
            | ReCalcItemOrderableQuantity(c, i) -> reCalc (itmOrbQty c i)
            | ComponentInStock _ -> None


        /// Returns the order and the order program actions for a command, or None for a command that
        /// the pipeline processes.
        let ofOrderCommand =
            function
            | CalcMinMax ord -> Some(ord, ord |> OrderAction.calcMinMax)
            | CalcValues ord -> Some(ord, [ OrderAction.CalcValues ])
            | ReCalcValues ord -> Some(ord, [ OrderAction.Reset ])
            // The adjust value is set before the action, so the action starts from an order with that value.
            | Readjust(ord, adjust) -> Some(ord |> withAdjustValue adjust, [ OrderAction.Readjust ])
            | SetComponentQuantities(ord, qtys) -> Some(ord, [ OrderAction.SetComponentQuantities qtys ])
            | SetDoseAndRate(ord, dose, rate) -> Some(ord, [ OrderAction.SetDoseAndRate(dose, rate) ])
            | ChangeProperty(ord, cmd) -> cmd |> ofChangeProperty |> Option.map (fun action -> ord, [ action ])
            | IncreaseIncrements _
            | SolveOrder _ -> None


    /// Processes an order by the command. A command with order program actions runs as those actions,
    /// any other command through its pipeline. Either way the result has only the value lists the order
    /// offers. A refusal by the order program returns no solver messages.
    let processPipelineWith caps logger cmd =
        match cmd |> CommandBridge.ofOrderCommand with
        | Some(ord, actions) ->
            ord
            |> OrderAction.run caps logger actions
            |> Result.mapError (fun (o, f) -> o, f |> ActionFailure.toMessages)
        | None -> cmd |> processCommandWith caps logger |> Result.map OrderAction.offered


    /// Processes an order by the command, with the default caps for pruned variables.
    let processPipeline logger cmd = processPipelineWith ValueCaps.defaults logger cmd
