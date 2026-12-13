/// The dose quantity of a TPN order set at a percentage of the composition the user set: the
/// pipeline the server runs for SetOrderableDoseQuantityPerc.
module DoseQuantityPercTests

open Informedica.Utils.Lib
open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Ranges
open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
open Informedica.Logging.Lib

open Expecto
open Expecto.Flip


/// The TPN order the percentage is tested on, and the commands that move it.
module Fixture =

    // a pipeline error returns the order as far as it got, so it is a failure, not an order
    let run cmd ord =
        ord
        |> cmd
        |> OrderProcessor.processPipeline OrderLogging.noOp
        |> function
            | Ok ord -> ord
            | Error(_, msgs) ->
                let msg = $"%A{msgs}"
                invalidOp msg[..300]


    let perc p ord =
        ord |> run (fun o -> ChangeProperty(o, SetOrderableDoseQuantityPerc p))


    // the percentages of 10..100 the pipeline refuses to set on an order
    let refused ord =
        [ 10..10..100 ]
        |> List.filter (fun p ->
            ChangeProperty(ord, SetOrderableDoseQuantityPerc p)
            |> OrderProcessor.processPipeline OrderLogging.noOp
            |> Result.isError
        )


    // The per-kg limits of a component belong to its orderable quantity, the composition, not to its
    // dose: a part of the orderable may be given. So each component dose limit becomes a dilution limit
    // on the component, made absolute by the weight as Medication.create does for a solution rule.
    let withComponentDilutionLimits (med: Medication) =
        let toDilutionLimit (pc: ProductComponent) =
            match pc.Dose, med.Adjust with
            | Some dl, Some weight ->
                { pc with
                    Dose = None
                    Dilution =
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Component pc.Name) with
                            Quantity = dl.QuantityAdjust |> MinMax.apply ((*) weight)
                        }
                        |> Some
                }
            | _ -> pc

        { med with Components = med.Components |> List.map toDilutionLimit }


    // the orderable dose limited by nothing per kg: the composition and the time decide the dose
    let withoutOrderableDoseQuantityAdjust (med: Medication) =
        { med with Dose = med.Dose |> Option.map (fun dl -> { dl with QuantityAdjust = MinMax.empty }) }


    // gluc 10% fills the TPN up, between 65 and 80 mL/kg, made absolute by the weight
    let withGlucoseDilutionLimit (med: Medication) =
        let mlPerKg n =
            n
            |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram)
            |> Limit.inclusive
            |> Some

        let limit (pc: ProductComponent) =
            match med.Adjust with
            | Some weight when pc.Name = "gluc 10%" ->
                { pc with
                    Dilution =
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Component pc.Name) with
                            Quantity =
                                { MinMax.empty with
                                    Min = mlPerKg 65N
                                    Max = mlPerKg 80N
                                }
                                |> MinMax.apply ((*) weight)
                        }
                        |> Some
                }
            | _ -> pc

        { med with Components = med.Components |> List.map limit }


    // a dose rule with a dose maximum of 1100 mL and a rate maximum of 45 mL/uur; while the user
    // composes, the dose is the whole orderable, so a lower dose maximum would cap the composition
    let withDoseMax (med: Medication) =
        let max u n =
            { MinMax.empty with Max = n |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }

        let mL = Units.Volume.milliLiter

        { med with
            Dose =
                med.Dose
                |> Option.map (fun dl ->
                    { dl with
                        Quantity = 1100N |> max mL
                        Rate = 45N |> max (mL |> ValueUnit.per Units.Time.hour)
                    }
                )
        }


    // the dose count defined as at least one, not exactly one, so a dose can be a part of the
    // orderable
    let withDoseCountMinOne (med: Medication) =
        { med with
            DoseCount =
                { MinMax.empty with Min = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some }
        }


    let tpn =
        Scenarios.tpnComplete
        |> withDoseCountMinOne
        |> withComponentDilutionLimits
        |> withGlucoseDilutionLimit
        |> withoutOrderableDoseQuantityAdjust


    // the order as the server selects it
    let selected =
        lazy
            (tpn
             |> Medication.toOrder Scenarios.testStart
             |> Result.get
             |> run CalcMinMax
             |> run CalcValues)


    // every component orderable quantity solved to one value, here its median
    let compose (ord: Order) =
        let setMedian ord (cmp: Component) =
            ord
            |> run (fun o -> ChangeProperty(o, SetMedianComponentOrderableQuantity(cmp.Name |> Name.toString)))

        ord.Orderable.Components |> List.fold setMedian ord


    // the TPN as the user composes it
    let composed = lazy (selected.Value |> compose)


    // the TPN with value lists, so the component quantities are lists
    let uncomposed = lazy (selected.Value |> Tests.TestOrder.withValueLists)


    // the TPN with a dose and a rate maximum, composed as above
    let capped =
        lazy
            (tpn
             |> withDoseMax
             |> Medication.toOrder Scenarios.testStart
             |> Result.get
             |> run CalcMinMax
             |> run CalcValues
             |> compose)


    // a dose rule with a dose quantity maximum of 800 mL, below the orderable quantity of the composed TPN,
    // so a percentile of the dose quantity is not the share of the orderable quantity
    let withDoseQuantityMax (med: Medication) =
        let max =
            { MinMax.empty with
                Max =
                    800N
                    |> ValueUnit.singleWithUnit Units.Volume.milliLiter
                    |> Limit.inclusive
                    |> Some
            }

        { med with Dose = med.Dose |> Option.map (fun dl -> { dl with Quantity = max }) }


    // the TPN with a dose quantity maximum below its orderable quantity, composed as above
    let lowDoseMax =
        lazy
            (tpn
             |> withDoseQuantityMax
             |> Medication.toOrder Scenarios.testStart
             |> Result.get
             |> run CalcMinMax
             |> run CalcValues
             |> compose)


    // the composed TPN solved to one dose quantity by a first move
    let once = lazy (composed.Value |> perc 100)


    // the TPN as the live sheet gives it: Div 1 and every product divisible by 10
    let withDiv =
        { tpn with
            Div = Some 1N
            Components = tpn.Components |> List.map (fun pc -> { pc with Divisible = Some 10N })
        }


    // the TPN with Div, composed as above
    let composedWithDiv =
        lazy
            (withDiv
             |> Medication.toOrder Scenarios.testStart
             |> Result.get
             |> run CalcMinMax
             |> run CalcValues
             |> compose)


    // the user picks the median rate after a first move, so the time follows from the dose and the rate
    let rated =
        lazy
            (composed.Value
             |> perc 50
             |> run (fun o -> ChangeProperty(o, SetMedianOrderableDoseRate)))


    // the composed TPN with the time solved to the minimum of its constraints, as a reset and picking
    // the composition again leaves it
    let timeAtMin =
        lazy
            (composed.Value
             |> fun ord ->
                 { ord with Schedule = ord.Schedule |> Order.Schedule.applyToTime OrderVariable.Time.setMinValue }
             |> run SolveOrder)


    // the order with a rate that steps by n mL/uur: a larger step leaves fewer rates that fit a time
    let withRateIncr n (ord: Order) =
        let incr =
            n
            |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour)
            |> Variable.ValueRange.Increment.create
            |> Some

        let setIncr (dos: Dose) =
            let ovar = dos.Rate |> OrderVariable.Rate.toOrdVar

            { dos with
                Rate =
                    { ovar with
                        DefinedConstraints =
                            Constraints.create
                                (ovar.DefinedConstraints |> Constraints.getMin)
                                incr
                                (ovar.DefinedConstraints |> Constraints.getMax)
                                (ovar.DefinedConstraints |> Constraints.getValues)
                    }
                    |> OrderVariable.applyDefinedConstraints
                    |> Rate
            }

        { ord with Orderable = { ord.Orderable with Dose = ord.Orderable.Dose |> setIncr } }


    // the composed TPN with a rate step of n mL/uur, the rate set by the user after a first move
    let ratedWithIncr n =
        composed.Value
        |> withRateIncr n
        |> perc 50
        |> run (fun o -> ChangeProperty(o, SetMedianOrderableDoseRate))


open Fixture


let doseQty (ord: Order) = ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar


let private valueOf (var: Variable) =
    var
    |> Variable.getValueRange
    |> Variable.ValueRange.getValSet
    |> Option.map (Variable.ValueRange.ValueSet.toValueUnit >> ValueUnit.getValue)


// the value of the dose quantity, when it holds one
let value ord = (ord |> doseQty).Variable |> valueOf


// the value of the orderable quantity, when it holds one
let orderableValue (ord: Order) =
    (ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar).Variable
    |> valueOf


// the variable of the time of the schedule, when it has one
let timeVar (ord: Order) =
    ord.Schedule
    |> Order.Schedule.getTime
    |> Option.map (fun tme -> (tme |> OrderVariable.Time.toOrdVar).Variable)


// the value of the time of the schedule, when it holds one
let timeValue = timeVar >> Option.bind valueOf


// the value of the orderable dose rate, when it holds one
let rateValue (ord: Order) =
    (ord.Orderable.Dose.Rate |> OrderVariable.Rate.toOrdVar).Variable |> valueOf


// the context of the paracetamol fixture with its single scenario on the order ord
let ctxOf ord =
    { OrderPlanTests.EvaluateFixtures.pcmContext with
        Scenarios = [| { OrderPlanTests.EvaluateFixtures.pcmScenario with Order = ord } |]
    }


// the dose quantity divided by the orderable quantity
let share ord =
    match ord |> value, ord |> orderableValue with
    | Some [| dose |], Some [| total |] -> dose / total
    | d, t -> failtest $"dose %A{d} and orderable quantity %A{t} should each hold one value"


// the distance of the dose quantity to the share times the orderable quantity
let distanceToShare s ord =
    match ord |> value, ord |> orderableValue with
    | Some [| dose |], Some [| total |] -> abs (dose - s * total)
    | d, t -> failtest $"dose %A{d} and orderable quantity %A{t} should each hold one value"


let percentages = [ 10..10..100 ]


let mL n = n |> ValueUnit.singleWithUnit Units.Volume.milliLiter


[<Tests>]
let tests =
    testList
        "SetOrderableDoseQuantityPerc on a TPN order"
        [
            test "the TPN order is timed, so the dose quantity is set and not the rate" {
                selected.Value.Schedule.IsTimed |> Expect.isTrue "should be timed"
            }

            test "the selected order is preset to its component quantities and keeps its rate range" {
                // the dose is a number of the orderable, so the dose quantity is a range after the component
                // quantities are set, and the preset leaves the rate as it is
                let ord = selected.Value
                let isSolved = _.Variable >> Variable.isSolved

                ord |> Order.isComposed |> Expect.isTrue "every component quantity is set"
                ord |> doseQty |> isSolved |> Expect.isFalse "the dose quantity is a range"

                ord.Orderable.Dose.Rate
                |> OrderVariable.Rate.toOrdVar
                |> isSolved
                |> Expect.isFalse "the rate is a range"
            }

            test "the composed fixture is composed, the order with value lists is not" {
                (composed.Value |> Order.isComposed, uncomposed.Value |> Order.isComposed)
                |> Expect.equal "only the composed order should have every component set" (true, false)
            }

            for p in percentages do
                test $"a move to %i{p}%% before every component is set leaves the order unchanged" {
                    let doseQuantities (ord: Order) =
                        let cmpQuantities =
                            ord.Orderable.Components
                            |> List.map (_.OrderableQuantity >> OrderVariable.Quantity.toOrdVar)

                        ord |> doseQty, cmpQuantities

                    uncomposed.Value
                    |> OrderProcessor.processChangeProperty OrderLogging.noOp (SetOrderableDoseQuantityPerc p)
                    |> doseQuantities
                    |> Expect.equal
                        "the dose and component quantities should not change"
                        (uncomposed.Value |> doseQuantities)
                }

            test "the fixture has no Div, so the products give the step of the dose quantity" {
                (tpn.Div,
                 (selected.Value |> doseQty).DefinedConstraints
                 |> Constraints.getIncr
                 |> Option.isSome)
                |> Expect.equal "Div should be empty and the dose quantity should have a defined increment" (None, true)
            }

            test "Div steps the orderable dose quantity" {
                (composedWithDiv.Value |> doseQty).DefinedConstraints
                |> Constraints.getIncr
                |> Option.map (Variable.ValueRange.Increment.toValueUnit >> ValueUnit.getValue)
                |> Expect.equal "Div 1 should step the dose quantity by 1 mL" (Some [| 1N |])
            }

            test "with Div, 100% gives the whole orderable quantity" {
                composedWithDiv.Value
                |> perc 100
                |> value
                |> Expect.equal "should be the orderable quantity" (composedWithDiv.Value |> orderableValue)
            }

            test "the fixture limits the component orderable quantities, not the component doses" {
                tpn.Components
                |> List.forall (fun pc -> pc.Dose.IsNone && pc.Dilution.IsSome)
                |> Expect.isTrue "every component should have a dilution limit and no dose limit"
            }

            test "the fixture is within its constraints" {
                composed.Value
                |> Order.checkConstraints false
                |> Expect.isEmpty "no order variable should be outside its constraints"
            }

            for p in percentages do
                test $"a move to %i{p}%% keeps the order within its constraints" {
                    composed.Value
                    |> perc p
                    |> Order.checkConstraints false
                    |> List.map (OrderVariable.toString false)
                    |> Expect.isEmpty "no order variable should be outside its constraints"
                }

            for name, start in [ "a first move", composed; "a move after 100%", once ] do
                for p in percentages do
                    test $"%s{name} to %i{p}%% sets one dose quantity" {
                        (start.Value |> perc p |> doseQty).Variable
                        |> Variable.count
                        |> Expect.equal "should be one value" 1
                    }

                test $"%s{name}: a higher percentage gives a higher dose quantity" {
                    percentages
                    |> List.map (fun p -> start.Value |> perc p |> value)
                    |> List.pairwise
                    |> List.forall (fun (lower, higher) -> lower < higher)
                    |> Expect.isTrue "the dose quantities should rise with the percentage"
                }

            test "a move after 100% gives the dose quantity of a first move" {
                let firstMoves = percentages |> List.map (fun p -> composed.Value |> perc p |> value)

                percentages
                |> List.map (fun p -> once.Value |> perc p |> value)
                |> Expect.equal "should be the same" firstMoves
            }

            test "100% gives the whole orderable quantity" {
                composed.Value
                |> perc 100
                |> value
                |> Expect.equal "should be the orderable quantity" (composed.Value |> orderableValue)
            }

            test "the composition stays as the user set it" {
                let quantities (ord: Order) =
                    ord.Orderable.Components
                    |> List.map (_.OrderableQuantity >> OrderVariable.Quantity.toOrdVar >> _.Variable)

                composed.Value
                |> perc 50
                |> quantities
                |> Expect.equal "the component orderable quantities should not change" (composed.Value |> quantities)
            }

            test "the rate fixture has one rate and one time" {
                match rated.Value |> rateValue, rated.Value |> timeValue with
                | Some _, Some _ -> ()
                | r, t -> failtest $"rate %A{r} and time %A{t} should each hold one value"
            }

            // the time constraints of the fixture are 20 to 24 uur, the rate increment 0.1 mL/uur
            for p in percentages do
                test
                    $"a move to %i{p}%% after the user set the rate keeps the rate when the time fits, else sets the smallest rate that fits" {
                    let moved = rated.Value |> perc p

                    match moved |> value, moved |> rateValue, rated.Value |> rateValue with
                    | Some [| dose |], Some [| rate |], Some [| userRate |] ->
                        let fits r = dose / r >= 20N && dose / r <= 24N

                        let smallest =
                            let tenths = dose / 24N * 10N
                            let whole = tenths.Numerator / tenths.Denominator |> BigRational.FromBigInt
                            (if whole = tenths then whole else whole + 1N) / 10N

                        rate |> Expect.equal "the rate" (if fits userRate then userRate else smallest)
                    | d, r, u -> failtest $"dose %A{d}, rate %A{r} and user rate %A{u} should each hold one value"
                }

                test $"a move to %i{p}%% after the user set the rate keeps the order within its constraints" {
                    rated.Value
                    |> perc p
                    |> Order.checkConstraints false
                    |> List.map (OrderVariable.toString false)
                    |> Expect.isEmpty "no order variable should be outside its constraints"
                }

            for p in percentages do
                test $"a move to %i{p}%% keeps the dose and rate maximum of the rule" {
                    capped.Value
                    |> perc p
                    |> Order.checkConstraints false
                    |> List.map (OrderVariable.toString false)
                    |> Expect.isEmpty "no order variable should be outside its constraints"
                }

            test "a move after the user set the rate gives the dose quantity of a first move" {
                let firstMoves = percentages |> List.map (fun p -> composed.Value |> perc p |> value)

                percentages
                |> List.map (fun p -> rated.Value |> perc p |> value)
                |> Expect.equal "should be the same" firstMoves
            }

            test "the time fixture has the time solved to the minimum of its constraints" {
                timeAtMin.Value
                |> timeValue
                |> Expect.equal "should be 20 hours" (Some [| 20N |])
            }

            test "no percentage is refused with the time solved to its minimum" {
                timeAtMin.Value |> refused |> Expect.isEmpty "every percentage should be set"
            }

            test "with the time solved to its minimum the dose quantities are those of a first move" {
                let firstMoves = percentages |> List.map (fun p -> composed.Value |> perc p |> value)

                percentages
                |> List.map (fun p -> timeAtMin.Value |> perc p |> value)
                |> Expect.equal "should be the same" firstMoves
            }

            for p in percentages do
                test $"a move to %i{p}%% with the time solved to its minimum gives the time its constraints back" {
                    timeAtMin.Value
                    |> perc p
                    |> timeVar
                    |> Expect.equal "the time should be that of a first move" (composed.Value |> perc p |> timeVar)
                }

                test $"a move to %i{p}%% with the time solved to its minimum keeps the order within its constraints" {
                    timeAtMin.Value
                    |> perc p
                    |> Order.checkConstraints false
                    |> List.map (OrderVariable.toString false)
                    |> Expect.isEmpty "no order variable should be outside its constraints"
                }

            // the rate is the dose quantity over a time of 20 to 24 hours, so a percentage is refused
            // only when no multiple of the rate step lies in that range
            for step in [ 1N; 2N; 5N ] do
                test $"with a rate step of %A{step} mL/uur a percentage is refused only when no rate fits the time" {
                    let noRateFits p =
                        match composed.Value |> perc p |> value with
                        | Some [| qty |] ->
                            // the first whole number of steps at or above the lowest rate
                            let steps = qty / 24N / step
                            let whole = steps.Numerator / steps.Denominator |> BigRational.FromBigInt
                            let lowest = if whole = steps then whole else whole + 1N

                            lowest * step > qty / 20N
                        | _ -> false

                    ratedWithIncr step
                    |> refused
                    |> Expect.equal "should be the percentages without a rate" (percentages |> List.filter noRateFits)
                }

            test "the command of the order context sets the dose of its one scenario at the percentage" {
                let ctx =
                    { OrderPlanTests.EvaluateFixtures.pcmContext with
                        Scenarios =
                            [|
                                { OrderPlanTests.EvaluateFixtures.pcmScenario with Order = composed.Value }
                            |]
                    }

                OrderContext.SetOrderableDoseQuantityPercProperty(ctx, 50)
                |> OrderContext.evaluate Scenarios.testStart OrderLogging.noOp (OrderPlanTests.NoRules())
                |> Result.map (OrderContext.Command.get >> _.Scenarios >> Array.map (_.Order >> value))
                |> Expect.equal "the dose of a move to 50%" (Ok [| composed.Value |> perc 50 |> value |])
            }

            test "the composed TPN got the median preset" {
                composed.Value |> OrderProcessor.OrderAction.gotPreset |> Expect.isTrue "preset"
            }

            // the expected rate is the median of the rates that the dose quantity after the move allows
            for name, cmd, dose, rate in
                [
                    "to 100%", SetOrderableDoseQuantityPerc 100, 1079N, 99N / 2N
                    "to 50%", SetOrderableDoseQuantityPerc 50, 540N, 124N / 5N
                    "to the nearest at least 300 mL",
                    SetOrderableDoseQuantityNearest(300N |> mL, NearestSide.AtLeast),
                    300N,
                    69N / 5N
                    "to the nearest at most 400 mL",
                    SetOrderableDoseQuantityNearest(400N |> mL, NearestSide.AtMost(100N |> mL)),
                    400N,
                    92N / 5N
                ] do
                test $"a move %s{name} sets the rate to its median, and the order is solved" {
                    let moved = composed.Value |> run (fun o -> ChangeProperty(o, cmd))

                    moved |> Order.isSolved |> Expect.isTrue "solved"
                    (moved |> value, moved |> rateValue)
                    |> Expect.equal "the dose and the rate" (Some [| dose |], Some [| rate |])
                }
        ]


/// The rate rule for a step of the dose quantity and the dose rule for a step of the dose rate on a timed order.
[<Tests>]
let rateRuleTests =
    testList
        "the rate rule and the dose rule of a step on a timed order"
        [
            // a step keeps the rate while the time fits, else sets the smallest rate that fits
            for n, rate in [ 1, 124N / 5N; 50, 124N / 5N; 100, 267N / 10N; -10, 124N / 5N; -100, 92N / 5N ] do
                test $"a dose quantity step of %+i{n} mL after the user set the rate gives the rate %A{rate}" {
                    let cmd =
                        if n > 0 then
                            IncreaseOrderableDoseQuantity(n, false)
                        else
                            DecreaseOrderableDoseQuantity(-n, false)

                    let stepped = rated.Value |> run (fun o -> ChangeProperty(o, cmd))

                    stepped |> Order.isSolved |> Expect.isTrue "solved"
                    stepped
                    |> Order.checkConstraints false
                    |> Expect.isEmpty "within the constraints"
                    stepped |> rateValue |> Expect.equal "the rate" (Some [| rate |])
                }

            test "a raised rate is the smallest rate that fits: 0.1 mL/uur less puts the time over its maximum" {
                let stepped =
                    rated.Value
                    |> run (fun o -> ChangeProperty(o, IncreaseOrderableDoseQuantity(100, false)))

                // the time maximum of the fixture is 24 uur, the rate increment 0.1 mL/uur
                match stepped |> value, stepped |> rateValue with
                | Some [| dose |], Some [| rate |] ->
                    (dose / rate <= 24N, dose / (rate - 1N / 10N) > 24N)
                    |> Expect.equal "the rate fits, 0.1 mL/uur less does not" (true, true)
                | _ -> failtest "the dose and the rate should have one value"
            }

            // a rate step keeps the dose while the time fits; the time constraints of the fixture are 20 to 24 uur,
            // the rate increment 0.1 mL/uur, the dose increment 1 mL
            let rateCmd n =
                if n > 0 then
                    IncreaseOrderableDoseRate(n, false)
                else
                    DecreaseOrderableDoseRate(-n, false)

            let rateStep n = rated.Value |> run (fun o -> ChangeProperty(o, rateCmd n))

            for n in [ -1; -23; 22 ] do
                test $"a rate step of %+i{n} that keeps the time within its constraints keeps the dose" {
                    let stepped = rateStep n

                    stepped
                    |> Order.checkConstraints false
                    |> Expect.isEmpty "within the constraints"
                    stepped |> value |> Expect.equal "the dose" (rated.Value |> value)
                }

            for n in [ -24; -30 ] do
                test $"a rate step of %+i{n} past the time maximum sets the largest dose that fits" {
                    let stepped = rateStep n

                    stepped |> Order.isSolved |> Expect.isTrue "solved"
                    stepped
                    |> Order.checkConstraints false
                    |> Expect.isEmpty "within the constraints"

                    match stepped |> value, stepped |> rateValue with
                    | Some [| dose |], Some [| rate |] ->
                        (dose <= rate * 24N, dose + 1N > rate * 24N)
                        |> Expect.equal "the dose fits 24 uur, 1 mL more does not" (true, true)
                    | d, r -> failtest $"dose %A{d} and rate %A{r} should each hold one value"
                }

            for n in [ 23; 40 ] do
                test $"a rate step of %+i{n} under the time minimum sets the smallest dose that fits" {
                    let stepped = rateStep n

                    stepped |> Order.isSolved |> Expect.isTrue "solved"
                    stepped
                    |> Order.checkConstraints false
                    |> Expect.isEmpty "within the constraints"

                    match stepped |> value, stepped |> rateValue with
                    | Some [| dose |], Some [| rate |] ->
                        (dose >= rate * 20N, dose - 1N < rate * 20N)
                        |> Expect.equal "the dose fits 20 uur, 1 mL less does not" (true, true)
                    | d, r -> failtest $"dose %A{d} and rate %A{r} should each hold one value"
                }

            // timed amfotericine B at 50 mL and 40 mL/uur, a time of 1.25 uur within 1 to 2 uur, a rate increment
            // of 0.1 mL/uur and a dose limit of 3 to 5 mg/kg/dag
            let amfoRated =
                lazy
                    (Scenarios.amfoWithNaClTwoStrengthsTimed
                     |> Tests.TestOrder.toOrder
                     |> OrderProcessor.OrderAction.run
                         Order.ValueCaps.defaults
                         OrderLogging.noOp
                         OrderAction.CalcConstraints
                     |> Result.bind (
                         OrderProcessor.OrderAction.run
                             Order.ValueCaps.defaults
                             OrderLogging.noOp
                             OrderAction.CalcValues
                     )
                     |> function
                         | Ok ord -> ord
                         | Error(_, f) -> invalidOp $"%A{f}"
                     |> run (fun o -> ChangeProperty(o, SetNthOrderableDoseQuantity 0))
                     |> run (fun o -> ChangeProperty(o, SetMedianOrderableDoseRate)))

            let amfoStep n =
                amfoRated.Value
                |> fun o -> ChangeProperty(o, rateCmd n) |> OrderProcessor.processPipeline OrderLogging.noOp

            let outsideNames ord =
                ord
                |> Order.checkConstraints true
                |> List.map (_.Variable.Name >> Name.toString)

            test "the timed amfotericine B starts at 50 mL and 40 mL/uur within all constraints" {
                (amfoRated.Value |> value, amfoRated.Value |> rateValue, amfoRated.Value |> outsideNames)
                |> Expect.equal "the dose, the rate and no variable outside" (Some [| 50N |], Some [| 40N |], [])
            }

            test "a rate step down on a medication order that keeps the time within its constraints keeps the dose" {
                match amfoStep -100 with
                | Ok stepped ->
                    (stepped |> value, stepped |> rateValue)
                    |> Expect.equal "the dose and the rate" (Some [| 50N |], Some [| 30N |])
                | Error(_, msgs) -> failtest $"refused: %A{msgs}"
            }

            test "a rate step down on a medication order past the time maximum lowers the dose and keeps the orderable" {
                match amfoStep -200 with
                | Ok stepped ->
                    (stepped |> value, stepped |> rateValue, stepped |> timeValue, stepped |> orderableValue)
                    |> Expect.equal
                        "the dose, the rate, the time and the orderable quantity"
                        (Some [| 40N |], Some [| 20N |], Some [| 2N |], Some [| 50N |])

                    stepped
                    |> outsideNames
                    |> List.exists _.EndsWith("_dos_cnt")
                    |> Expect.isTrue "the dose count is outside its constraint, as the orderable quantity stays"
                | Error(_, msgs) -> failtest $"refused: %A{msgs}"
            }

            test "a rate step down that lowers the dose below the dose limit leaves the dose outside its constraints" {
                match amfoStep -300 with
                | Ok stepped ->
                    stepped |> value |> Expect.equal "the dose" (Some [| 20N |])

                    stepped
                    |> outsideNames
                    |> List.exists _.EndsWith("_dos_ptm_adj")
                    |> Expect.isTrue "the dose per kg per day is outside its constraints, so the dose is marked"
                | Error(_, msgs) -> failtest $"refused: %A{msgs}"
            }

            test "a rate step up on a medication order past the time minimum where no dose fits is refused" {
                amfoStep 200 |> Result.isError |> Expect.isTrue "refused"
            }

            testList
                "the order context on a rate step that changes the dose"
                [
                    let evaluate cmd =
                        cmd
                        |> OrderContext.evaluate Scenarios.testStart OrderLogging.noOp (OrderPlanTests.NoRules())
                        |> function
                            | Ok cmd -> cmd |> OrderContext.Command.get |> _.Scenarios |> Array.exactlyOne
                            | Error msgs -> failtest $"%A{msgs}"

                    let evaluateOutcome cmd =
                        cmd
                        |> OrderContext.evaluateOutcome Scenarios.testStart OrderLogging.noOp (OrderPlanTests.NoRules())

                    let hasNotice (sc: OrderScenario) =
                        sc.Prescription
                        |> Array.concat
                        |> Array.contains (Warning OrderScenario.doseChangedNotice)

                    test "a step that lowers the dose marks the scenario and shows the notice" {
                        let sc =
                            OrderContext.DecreaseOrderableDoseRateProperty(ctxOf amfoRated.Value, 200, false)
                            |> evaluate

                        (sc.DoseChangedToFitTime, sc |> hasNotice)
                        |> Expect.equal "the mark and the notice" (true, true)
                    }

                    test "a step up that raises the dose marks the scenario and shows the notice" {
                        let sc =
                            OrderContext.IncreaseOrderableDoseRateProperty(ctxOf rated.Value, 40, false)
                            |> evaluate

                        (sc.DoseChangedToFitTime, sc |> hasNotice)
                        |> Expect.equal "the mark and the notice" (true, true)
                    }

                    test "a step that keeps the dose does not mark the scenario" {
                        let sc =
                            OrderContext.DecreaseOrderableDoseRateProperty(ctxOf amfoRated.Value, 100, false)
                            |> evaluate

                        (sc.DoseChangedToFitTime, sc |> hasNotice)
                        |> Expect.equal "no mark and no notice" (false, false)
                    }

                    test "a rate step up where no dose fits is refused with NoDoseFitsTime and the context as sent" {
                        let sent = ctxOf amfoRated.Value
                        let cmd = OrderContext.IncreaseOrderableDoseRateProperty(sent, 200, false)

                        match cmd |> evaluateOutcome with
                        | Ok(Refused(back, Refusal.NoDoseFitsTime)) ->
                            back |> OrderContext.Command.get |> Expect.equal "the context as sent" sent
                        | _ -> failtest "not refused with NoDoseFitsTime"
                    }

                    test "a rate step that keeps the dose is not refused" {
                        let cmd = OrderContext.IncreaseOrderableDoseRateProperty(ctxOf amfoRated.Value, 1, false)

                        match cmd |> evaluateOutcome with
                        | Ok(Evaluated _) -> ()
                        | _ -> failtest "refused"
                    }

                    test "the next command on the order removes the mark" {
                        let lowered =
                            OrderContext.DecreaseOrderableDoseRateProperty(ctxOf amfoRated.Value, 200, false)
                            |> evaluate

                        let next =
                            OrderContext.IncreaseOrderableDoseRateProperty(
                                { ctxOf lowered.Order with Scenarios = [| lowered |] },
                                1,
                                false
                            )
                            |> evaluate

                        (next.DoseChangedToFitTime, next |> hasNotice)
                        |> Expect.equal "no mark and no notice" (false, false)
                    }
                ]
        ]


[<Tests>]
let doseShareTests =
    testList
        "a component step on a timed order keeps the dose share"
        [
            let componentStep n (ord: Order) =
                ord
                |> run (fun o -> ChangeProperty(o, IncreaseComponentOrderableQuantity("gluc 10%", n, false)))

            // the dose is within half a dose increment of 1 mL of the old dose divided by the old orderable
            // quantity times the new one
            for p in [ 30; 50; 70; 90 ] do
                test
                    $"a step of gluc 10%% at %i{p}%% keeps the dose within half a dose increment of the share of the orderable quantity" {
                    let start = composed.Value |> perc p
                    let stepped = start |> componentStep 1

                    stepped |> Order.isSolved |> Expect.isTrue "solved"

                    stepped
                    |> Order.checkConstraints false
                    |> Expect.isEmpty "within the constraints"

                    stepped
                    |> distanceToShare (start |> share)
                    |> fun d ->
                        (d, 1N / 2N)
                        |> Expect.isLessThanOrEqual "within half a dose increment of the share"
                }

            test "a step of gluc 10% at 50% keeps the rate the user set when the time fits" {
                rated.Value
                |> componentStep 1
                |> rateValue
                |> Expect.equal "the rate" (Some [| 124N / 5N |])
            }

            test
                "a component step on a dose quantity with a maximum below the orderable quantity keeps the dose within half a dose increment of the share" {
                let start = lowDoseMax.Value |> perc 50
                let stepped = start |> componentStep 10

                stepped
                |> orderableValue
                |> Expect.notEqual "the orderable quantity changed" (start |> orderableValue)

                stepped
                |> distanceToShare (start |> share)
                |> fun d ->
                    (d, 1N / 2N)
                    |> Expect.isLessThanOrEqual "within half a dose increment of the share"
            }

            test
                "a component step past what one administration at the rate maximum can give keeps the dose within half a dose increment of the share" {
                // 45 mL/uur over at most 24 uur gives at most 1080 mL in one administration
                let start = capped.Value |> perc 50
                let stepped = start |> componentStep 10

                stepped
                |> orderableValue
                |> Option.exists (Array.forall (fun v -> v > 1080N))
                |> Expect.isTrue "the orderable quantity is more than 1080 mL"

                stepped
                |> distanceToShare (start |> share)
                |> fun d ->
                    (d, 1N / 2N)
                    |> Expect.isLessThanOrEqual "within half a dose increment of the share"
            }

            test "five component steps in a row stay within half a dose increment of the first share" {
                let start = composed.Value |> perc 70

                let distances =
                    [ 1..5 ]
                    |> List.scan (fun ord _ -> ord |> componentStep 10) start
                    |> List.tail
                    |> List.map (distanceToShare (start |> share))

                distances
                |> List.forall (fun d -> d <= 1N / 2N)
                |> Expect.isTrue $"each step within half a dose increment of the first share: %A{distances}"
            }
        ]


[<Tests>]
let doseAgainTests =
    testList
        "a diluent choice and a component selection set the dose and the rate again"
        [
            let cmpQuantities (ord: Order) =
                ord.Orderable.Components
                |> List.map (fun c -> (c.OrderableQuantity |> OrderVariable.Quantity.toOrdVar).Variable |> valueOf)

            test
                "the dose set again at a share on a dose quantity with a maximum below the orderable quantity is within half a dose increment of the share" {
                let start = lowDoseMax.Value |> perc 50

                // a different dose and a different orderable quantity than the start
                let changed =
                    lowDoseMax.Value
                    |> perc 100
                    |> run (fun o -> ChangeProperty(o, IncreaseComponentOrderableQuantity("gluc 10%", 10, false)))

                let again =
                    changed
                    |> run (fun o -> SetDoseAndRate(o, DoseTarget.Share(start |> share), None))

                again
                |> orderableValue
                |> Expect.notEqual "the orderable quantity changed" (start |> orderableValue)

                again
                |> distanceToShare (start |> share)
                |> fun d ->
                    (d, 1N / 2N)
                    |> Expect.isLessThanOrEqual "within half a dose increment of the share"
            }

            // a diluent choice and a component selection rebuild the order; the order as sent gives the values
            // that are set again
            for name, sent in
                [
                    "50% and a rate set by the user", (fun () -> rated.Value)
                    "30%", (fun () -> composed.Value |> perc 30)
                ] do
                for change, cmdOf in
                    [
                        "a diluent choice",
                        fun ctx -> OrderContext.ChangeFilter(ctx, OrderCategory.Medication, FilterField.Diluent, Some 0)
                        "a component selection", fun ctx -> OrderContext.SetNthComponents(ctx, [| 0 |])
                    ] do
                    test $"%s{change} at %s{name} sets the composition, the dose, the rate and the time again" {
                        let sent = sent ()

                        let restored =
                            ctxOf selected.Value
                            |> OrderContext.restoreQuantities OrderLogging.noOp (ctxOf sent |> cmdOf)
                            |> _.Scenarios
                            |> Array.exactlyOne
                            |> _.Order

                        (restored |> cmpQuantities, restored |> value, restored |> rateValue, restored |> timeValue)
                        |> Expect.equal
                            "as sent"
                            (sent |> cmpQuantities, sent |> value, sent |> rateValue, sent |> timeValue)
                    }

            test "a quantity a step set outside its constraints is set again on the order made again" {
                // the fewest steps of the calculated increment of a component that take the order outside its
                // constraints
                let stepped =
                    [
                        for cmp in composed.Value.Orderable.Components do
                            for n in 1..20 do
                                cmp.Name |> Name.toString, n
                    ]
                    |> List.tryPick (fun (c, n) ->
                        ChangeProperty(composed.Value, IncreaseComponentOrderableQuantity(c, n, true))
                        |> OrderProcessor.processPipeline OrderLogging.noOp
                        |> Result.toOption
                        |> Option.filter (Order.checkConstraints false >> List.isEmpty >> not)
                    )
                    |> Option.defaultWith (fun () -> failtest "no step leaves a value outside its constraints")

                let qtys = stepped |> OrderContext.componentQuantities |> Option.get

                selected.Value
                |> run (fun o -> SetComponentQuantities(o, qtys))
                |> cmpQuantities
                |> Expect.equal "the quantities as stepped" (stepped |> cmpQuantities)
            }

            test "a component without a given quantity gets one value, the median of its range" {
                let qtys = composed.Value |> OrderContext.componentQuantities |> Option.get

                selected.Value
                |> run (fun o -> SetComponentQuantities(o, qtys |> List.tail))
                |> Order.isComposed
                |> Expect.isTrue "every component quantity has one value"
            }

            test "a component the order made again does not have gets no quantity, and the others are set again" {
                // the order made again after the last component was turned off
                let without (ord: Order) =
                    { ord with
                        Orderable =
                            { ord.Orderable with
                                Components = ord.Orderable.Components |> List.take (ord.Orderable.Components.Length - 1)
                            }
                    }

                // a reference the order does not have is logged as a warning; the other levels are left out,
                // because their messages are expensive to make
                let events = ResizeArray()

                let logger =
                    {
                        Log = events.Add
                        Enabled = fun level -> level >= Level.Warning
                    }

                let restored =
                    ctxOf (selected.Value |> without)
                    |> OrderContext.setComponentQuantities logger (ctxOf composed.Value)
                    |> _.Scenarios
                    |> Array.exactlyOne
                    |> _.Order

                events
                |> Seq.filter (fun e -> $"%A{e.Message}".Contains "NoSuchVariable")
                |> Seq.length
                |> Expect.equal "no attempt on the removed component" 0

                restored
                |> cmpQuantities
                |> Expect.equal "the quantities of the other components" (composed.Value |> without |> cmpQuantities)
            }
        ]
