/// The laws of the calculations of an order by the order program, over the fixtures: creating an
/// order, making its values and resetting it, and the counts creation writes.
module OrderLawsTests

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip


let caps = Order.ValueCaps.defaults


/// The order after the actions, with the failure as text.
let run actions ord =
    ord
    |> OrderProcessor.OrderAction.run caps OrderLogging.noOp actions
    |> Result.mapError (fun (_, f) -> $"%A{f}")


/// The values of every variable of an order, by name.
let values ord =
    ord
    |> Order.toOrdVars
    |> List.map (fun ovar -> ovar.Variable.Name, ovar.Variable.Values)


/// The names of the variables whose values differ between two orders.
let differ ord1 ord2 =
    List.zip (ord1 |> values) (ord2 |> values)
    |> List.filter (fun (a, b) -> a <> b)
    |> List.map (fst >> fst >> Informedica.GenSolver.Lib.Variable.Name.toString)


/// The fixtures, with hydrocortison intravenous, whose rules give the dose count a minimum and no
/// maximum.
let medications () =
    [
        yield! Tests.ReferenceTests.fixtures ()
        "hydrocortisonIv", Scenarios.hydrocortisonIvText |> Tests.TestOrder.parse
    ]


module Variable = Informedica.GenSolver.Lib.Variable
module ValueRange = Variable.ValueRange
module MinMax = Informedica.GenCore.Lib.Ranges.MinMax


/// Whether every value a variable allows is whole: every value of a list, or the min and the
/// increment of a range.
let isWhole (ovar: OrderVariable) =
    let whole vu =
        vu
        |> ValueUnit.getValue
        |> Array.forall (fun (v: BigRational) -> v.Denominator = 1I)

    let vr = ovar.Variable.Values

    match vr |> ValueRange.getValSet with
    | Some vs -> vs |> ValueRange.ValueSet.toValueUnit |> whole
    | None ->
        (vr
         |> ValueRange.getMin
         |> Option.forall (ValueRange.Minimum.toValueUnit >> whole))
        && (vr
            |> ValueRange.getIncr
            |> Option.forall (ValueRange.Increment.toValueUnit >> whole))


/// Whether the lowest value a variable allows is at least 1: its min is above 1, or is 1 and
/// inclusive. A variable without a min is not.
let isAtLeastOne (ovar: OrderVariable) =
    match ovar.Variable.Values |> ValueRange.getMin with
    | Some m ->
        let v = m |> ValueRange.Minimum.toValueUnit |> ValueUnit.getValue |> Array.min
        v > 1N || (v = 1N && m |> ValueRange.Minimum.isIncl)
    | None -> false


/// The failures of the counts of an order: a frequency that is not whole, an order count that is
/// not whole or below 1, a dose count below 1.
let countFailures (ord: Order) =
    let frq = ord.Schedule |> Order.Schedule.toOrdVars |> fst
    let orderCount = ord.Orderable.OrderCount |> OrderVariable.Count.toOrdVar
    let doseCount = ord.Orderable.DoseCount |> OrderVariable.Count.toOrdVar

    [
        if frq |> Option.exists (isWhole >> not) then
            "frequency not whole"
        if (orderCount |> isWhole && orderCount |> isAtLeastOne) |> not then
            "order count not whole or below 1"
        if doseCount |> isAtLeastOne |> not then
            "dose count below 1"
    ]


/// The defined constraints of the order count and the dose count of an order.
let countConstraints (ord: Order) =
    ord.Orderable.OrderCount
    |> OrderVariable.Count.toOrdVar
    |> OrderVariable.getConstraints,
    ord.Orderable.DoseCount
    |> OrderVariable.Count.toOrdVar
    |> OrderVariable.getConstraints


/// Per fixture: the order as made from the medication, the created order, the order with values
/// and the solved order, as the dose dialog gets them.
let fixtures =
    lazy
        [
            for name, med in medications () do
                let ord = med |> Tests.TestOrder.toOrder

                let created =
                    ord
                    |> run (ord |> OrderProcessor.OrderAction.calcMinMax)
                    |> Result.defaultWith (fun e -> failtest $"%s{name} not created: %s{e}")

                let valued =
                    created
                    |> run [ OrderAction.CalcValues ]
                    |> Result.defaultWith (fun e -> failtest $"%s{name} no values: %s{e}")

                name, ord, created, valued, valued |> Tests.TestOrder.solve SolveOrder
        ]


[<Tests>]
let tests =
    testList
        "OrderProcessor calculation laws"
        [
            test "every fixture is created and gets its values" {
                fixtures.Value
                |> List.length
                |> Expect.equal "every fixture" (medications () |> List.length)
            }

            test "the commands of the order context run as the actions of the program" {
                [
                    for name, ord, created, valued, solved in fixtures.Value do
                        for cmd, action, before in
                            [
                                CalcMinMax, ord |> OrderProcessor.OrderAction.calcMinMax, ord
                                CalcValues, [ OrderAction.CalcValues ], created
                                ReCalcValues, [ OrderAction.Reset ], solved
                            ] do
                            match
                                cmd before |> OrderProcessor.processPipeline OrderLogging.noOp, before |> run action
                            with
                            | Ok a, Ok b when differ a b |> List.isEmpty -> ()
                            | _ -> $"%s{name} %A{action}"
                ]
                |> Expect.isEmpty "the command gives what the action gives"
            }

            test "a reset gives the same order whatever was set before" {
                [
                    for name, _, created, _, solved in fixtures.Value do
                        // the created order before its norm dose, every variable back to its calculated constraints
                        let first =
                            created
                            |> OrderProcessor.OrderEffect.run
                                caps
                                OrderLogging.noOp
                                [ OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated ]
                            |> Result.mapError (fun (_, f) -> $"%A{f}")
                            |> Result.bind (run [ OrderAction.Reset ])

                        match first, solved |> run [ OrderAction.Reset ] with
                        | Ok a, Ok b ->
                            for n in differ a b do
                                $"%s{name}: %s{n}"
                        | a, b -> $"%s{name}: first reset ok %b{a |> Result.isOk}, reset ok %b{b |> Result.isOk}"
                ]
                |> Expect.isEmpty "a reset forgets every set"
            }

            test "a second reset changes nothing" {
                [
                    for name, _, _, _, solved in fixtures.Value do
                        match
                            solved
                            |> run [ OrderAction.Reset ]
                            |> Result.bind (fun a -> a |> run [ OrderAction.Reset ] |> Result.map (fun b -> a, b))
                        with
                        | Ok(a, b) ->
                            for n in differ a b do
                                $"%s{name}: %s{n}"
                        | Error e -> $"%s{name}: %s{e}"
                ]
                |> Expect.isEmpty "a reset of a reset order"
            }

            test "making the values of a solved order changes nothing" {
                [
                    for name, _, _, _, solved in fixtures.Value do
                        match solved |> run [ OrderAction.CalcValues ] with
                        | Ok after ->
                            for n in differ solved after do
                                $"%s{name}: %s{n}"
                        | Error e -> $"%s{name}: %s{e}"
                ]
                |> Expect.isEmpty "the solved order kept"
            }

            test "a solve for min and max after each calculation changes nothing" {
                [
                    for name, _, created, valued, solved in fixtures.Value do
                        let reset = solved |> run [ OrderAction.Reset ]

                        for label, res in [ "created", Ok created; "valued", Ok valued; "reset", reset ] do
                            match
                                res
                                |> Result.bind (
                                    OrderProcessor.OrderEffect.run
                                        caps
                                        OrderLogging.noOp
                                        [ OrderEffect.SolveOrder SolveMode.MinMax ]
                                    >> Result.mapError (fun (_, f) -> $"%A{f}")
                                )
                            with
                            | Ok after ->
                                for n in differ (res |> Result.defaultValue after) after do
                                    $"%s{name} %s{label}: %s{n}"
                            | Error e -> $"%s{name} %s{label}: %s{e}"
                ]
                |> Expect.isEmpty "every equation holds on every result"
            }

            test "creation gives the order count exactly 1 on Once and OnceTimed, else whole and at least 1" {
                let one = ValueUnit.oneCount

                [
                    for name, med in medications () do
                        let cs, _ = med |> Tests.TestOrder.toOrder |> countConstraints

                        match med.OrderType with
                        | OnceOrder
                        | OnceTimedOrder ->
                            if
                                (cs |> Constraints.getValues) |> Option.map ValueRange.ValueSet.toValueUnit
                                <> Some one
                            then
                                $"%s{name}: %A{cs}"
                        | _ ->
                            let min = (cs |> Constraints.getMin) |> Option.map ValueRange.Minimum.toBoolValueUnit
                            let incr = (cs |> Constraints.getIncr) |> Option.map ValueRange.Increment.toValueUnit

                            if min <> Some(true, one) || incr <> Some one then
                                $"%s{name}: %A{cs}"
                ]
                |> Expect.isEmpty "the order count of every fixture"
            }

            test "creation gives the dose count 1 when the rules give it nothing, and keeps what the rules give" {
                [
                    for name, med in medications () do
                        let _, cs = med |> Tests.TestOrder.toOrder |> countConstraints
                        let fromRules = med.DoseCount.Min.IsSome || med.DoseCount.Max.IsSome
                        let isOne =
                            (cs |> Constraints.getValues) |> Option.map ValueRange.ValueSet.toValueUnit =
                                Some ValueUnit.oneCount

                        if fromRules = isOne then
                            $"%s{name}: rules %b{fromRules}, %A{cs}"
                ]
                |> Expect.isEmpty "the dose count of every fixture"

                Scenarios.hydrocortisonIvText
                |> Tests.TestOrder.parse
                |> Tests.TestOrder.toOrder
                |> fun ord -> ord.Orderable.DoseCount |> OrderVariable.Count.toOrdVar
                |> OrderVariable.hasOneValue
                |> Expect.isFalse "the dose count of hydrocortison is free"
            }

            test "creation gives a medication whose rules give no dose count a dose count of 1" {
                let _, cs =
                    { Scenarios.pcmSupp with DoseCount = MinMax.empty }
                    |> Tests.TestOrder.toOrder
                    |> countConstraints

                (cs |> Constraints.getValues)
                |> Option.map ValueRange.ValueSet.toValueUnit
                |> Expect.equal "exactly 1" (Some ValueUnit.oneCount)
            }

            test "the counts hold on every calculation" {
                [
                    for name, _, created, valued, solved in fixtures.Value do
                        for label, res in
                            [
                                "created", Ok created
                                "valued", Ok valued
                                "solved", Ok solved
                                "reset", solved |> run [ OrderAction.Reset ]
                            ] do
                            match res with
                            | Ok ord ->
                                for f in ord |> countFailures do
                                    $"%s{name} %s{label}: %s{f}"
                            | Error e -> $"%s{name} %s{label}: %s{e}"
                ]
                |> Expect.isEmpty "whole frequency and order count, counts at least 1"
            }
        ]


/// Hydrocortison intravenous on the order before the norm dose, where the dose count holds more
/// than one value: created, every variable set back to its calculated constraints, and the values
/// made.
let hydrocortisonBeforeNormDose (med: Medication) =
    let ord = med |> Tests.TestOrder.toOrder

    let created =
        ord
        |> run (ord |> OrderProcessor.OrderAction.calcMinMax)
        |> Result.defaultWith (fun e -> failtest $"not created: %s{e}")
        |> OrderProcessor.OrderEffect.run
            caps
            OrderLogging.noOp
            [ OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated ]
        |> Result.defaultWith (fun (_, f) -> failtest $"not set back: %A{f}")

    created |> run [ OrderAction.CalcValues ] |> Result.defaultValue created


let diluentDose = OrderVariableReference.ComponentDose("NaCl 0,9%", DoseProperty.Quantity)


/// The order with the values no complete order reaches dropped from the variable.
let dropImpossibleValues ovarRef ord =
    match
        ord
        |> OrderProcessor.OrderEffect.run caps OrderLogging.noOp [ OrderEffect.DropImpossibleValues ovarRef ]
    with
    | Ok o -> o
    | Error(_, f) -> failtest $"DropImpossibleValues failed: %A{f}"


/// The variable set to each of its values.
let singles ovarRef ord =
    ovarRef
    |> OrderProcessor.OrderVariableReference.tryGet ord
    |> Option.bind OrderProcessor.CompleteOrder.singles
    |> Option.defaultValue []


/// Whether a complete order sets the variable to its value.
let isPossible ovar ord =
    ord
    |> OrderProcessor.CompleteOrder.tryFindWith OrderLogging.noOp ovar
    |> Option.isSome


/// Checks that the variable offers a value no complete order reaches, and that dropping the impossible values
/// removes all of those values and keeps every value with a complete order.
let dropsOnlyImpossibleValues ovarRef ord =
    ord
    |> singles ovarRef
    |> List.exists (fun s -> ord |> isPossible s |> not)
    |> Expect.isTrue "the variable offers a value no complete order reaches"

    let narrowed = ord |> dropImpossibleValues ovarRef

    narrowed
    |> singles ovarRef
    |> List.filter (fun s -> narrowed |> isPossible s |> not)
    |> Expect.isEmpty "every value left has a complete order"

    ord
    |> singles ovarRef
    |> List.filter (fun s -> ord |> isPossible s)
    |> List.length
    |> Expect.equal "every value with a complete order is kept" (narrowed |> singles ovarRef |> List.length)


let doseCountIsFree (ord: Order) =
    ord.Orderable.DoseCount
    |> OrderVariable.Count.toOrdVar
    |> OrderVariable.hasOneValue
    |> not


/// Whether the name is that of an adjusted variable or of the adjust quantity.
let isAdjusted (name: string) = name.Contains $"_%s{EquationMapping.Literals.adj}"


/// Hydrocortison intravenous with an absolute limit of 27 to 30 mg in place of 2 mg/kg.
let hydrocortisonAbsolute () =
    let perKg =
        """          AdjustUnit: kg
          QuantityAdjust:
            Min:
              Value:
                - "2"
              Unit: mg/kg
              Inclusive: true
            Max:
              Value:
                - "2"
              Unit: mg/kg
              Inclusive: true"""

    let absolute =
        """          Quantity:
            Min:
              Value:
                - "27"
              Unit: mg
              Inclusive: true
            Max:
              Value:
                - "30"
              Unit: mg
              Inclusive: true"""

    Scenarios.hydrocortisonIvText.Contains perKg
    |> Expect.isTrue "the per kg limit of the fixture"

    Scenarios.hydrocortisonIvText.Replace(perKg, absolute) |> Tests.TestOrder.parse


/// The equations of an order as mapped from the templates.
let equationStrings ord =
    match ord |> Order.equationMapping with
    | SumMapping s, ProductMapping p -> s @ p
    | _ -> failtest "a sum and a product mapping"


[<Tests>]
let adjustEquationTests =
    testList
        "Order adjust equations"
        [
            test "every fixture uses its adjusted doses, and without its per kg limits it does not" {
                [
                    for name, med in medications () do
                        if med |> Tests.TestOrder.toOrder |> EquationMapping.usesAdjust |> not then
                            $"%s{name} per kg"

                        if
                            med
                            |> Scenarios.absolute
                            |> Tests.TestOrder.toOrder
                            |> EquationMapping.usesAdjust
                        then
                            $"%s{name} absolute"
                ]
                |> Expect.isEmpty "usesAdjust"
            }

            test "the per kg fixtures keep their equations" {
                let fixtures = medications () |> Map.ofList

                [ "pcmSupp"; "cotrim"; "amfo"; "morfCont"; "tpn" ]
                |> List.map (fun name ->
                    name, fixtures[name] |> Tests.TestOrder.toOrder |> Order.equations |> List.length
                )
                |> Expect.equal
                    "the number of equations"
                    [ "pcmSupp", 38; "cotrim", 55; "amfo", 107; "morfCont", 87; "tpn", 158 ]
            }

            test "without an adjusted constraint exactly the equations with an adjusted variable are left out" {
                [
                    for name, med in medications () do
                        let perKg = med |> Tests.TestOrder.toOrder |> equationStrings
                        let absolute = med |> Scenarios.absolute |> Tests.TestOrder.toOrder |> equationStrings

                        if absolute <> (perKg |> List.filter (isAdjusted >> not)) then
                            name
                ]
                |> Expect.isEmpty "the equations without an adjusted variable"
            }

            test "the equations of paracetamol suppository go from 38 to 22" {
                Scenarios.pcmSupp
                |> Scenarios.absolute
                |> Tests.TestOrder.toOrder
                |> Order.equations
                |> List.length
                |> Expect.equal "22 of 38" 22
            }
        ]


/// Tranexaminezuur diluted with NaCl 0,9%, created and with the value lists made, before the values no complete
/// order reaches are dropped.
let tranexaminezuurBeforeDrop () =
    Scenarios.tranexaminezuurTwoStrengthsText
    |> Tests.TestOrder.parse
    |> Tests.TestOrder.toOrder
    |> Tests.TestOrder.solve CalcMinMax
    |> OrderProcessor.OrderEffect.run
        caps
        OrderLogging.noOp
        [
            OrderEffect.EnumerateOrderVariableValues(ValueCap.Default, RateList.WithRate, None)
        ]
    |> Result.defaultWith (fun (_, f) -> failtest $"no value lists: %A{f}")


[<Tests>]
let impossibleValuesTests =
    let hydrocortison () = Scenarios.hydrocortisonIvText |> Tests.TestOrder.parse

    testList
        "OrderProcessor impossible values"
        [
            test "with a weight the values no complete order reaches are dropped, and the others kept" {
                let ord = hydrocortison () |> hydrocortisonBeforeNormDose
                ord |> doseCountIsFree |> Expect.isTrue "the dose count is free"

                ord |> dropsOnlyImpossibleValues diluentDose
            }

            test "an absolute rule without a weight" {
                let ord = { hydrocortisonAbsolute () with Adjust = None } |> hydrocortisonBeforeNormDose
                let adjust = ord.Adjust |> OrderVariable.Quantity.toOrdVar |> OrderVariable.getName

                (ord |> Determination.ofOrder).Names
                |> Set.map Variable.Name.toString
                |> Set.filter isAdjusted
                |> Expect.isEmpty "no adjust equation is left"

                ord
                |> OrderProcessor.CompleteOrder.freeNames
                |> List.contains adjust
                |> Expect.isFalse "the adjust quantity is not an input of the search"

                let search = ord |> OrderProcessor.CompleteOrder.search OrderLogging.noOp false

                search.Finished |> Expect.isTrue "the search finishes"
                search.Complete |> Expect.isNonEmpty "the search finds a complete order"
            }

            test "only a failure that says the values do not fit proves them impossible" {
                let notFit = Informedica.GenSolver.Lib.Types.Exceptions.SolverInvalidEquations []
                let loops = Informedica.GenSolver.Lib.Types.Exceptions.SolverTooManyLoops(10, [])
                let overflow = Informedica.GenSolver.Lib.Types.Exceptions.ValueSetOverflow 10
                let thrown = Informedica.GenSolver.Lib.Types.Exceptions.UnexpectedException(exn "thrown")
                let errored ms =
                    Informedica.GenSolver.Lib.Types.Exceptions.SolverErrored(1, ms, [])

                [
                    [ notFit ]
                    [ loops ]
                    [ overflow ]
                    [ thrown ]
                    [ notFit; loops ]
                    [ errored [ notFit ] ]
                    [ errored [ loops ] ]
                ]
                |> List.map OrderProcessor.CompleteOrder.proves
                |> Expect.equal
                    "a proof only without a limit or an exception"
                    [ true; false; false; false; false; true; false ]
            }

            test "with two components and one dose count the values no complete order reaches are dropped" {
                let ord = tranexaminezuurBeforeDrop ()
                ord |> doseCountIsFree |> Expect.isFalse "the dose count is 1"

                ord |> dropsOnlyImpossibleValues OrderVariableReference.OrderableQuantity
            }

            test "the value stage offers no orderable quantity that fails when picked" {
                let ord =
                    Scenarios.tranexaminezuurTwoStrengthsText
                    |> Tests.TestOrder.parse
                    |> Tests.TestOrder.toOrder
                    |> Tests.TestOrder.solve CalcMinMax
                    |> Tests.TestOrder.solve CalcValues

                let n = ord |> singles OrderVariableReference.OrderableQuantity |> List.length
                n > 1 |> Expect.isTrue "the orderable quantity offers more than one value"

                [ 0 .. n - 1 ]
                |> List.filter (fun i ->
                    ChangeProperty(ord, SetNthOrderableQuantity i)
                    |> OrderProcessor.processPipeline OrderLogging.noOp
                    |> Result.isError
                )
                |> Expect.isEmpty "no pick fails"
            }

            test "with one dose count and one component nothing is dropped" {
                let ord = Scenarios.pcmDrink |> Tests.TestOrder.processed
                ord |> doseCountIsFree |> Expect.isFalse "the dose count is 1"

                ord
                |> OrderProcessor.OrderEffect.run
                    caps
                    OrderLogging.noOp
                    [
                        OrderEffect.DropImpossibleValues(OrderVariableReference.OrderableDose DoseProperty.Quantity)
                    ]
                |> Result.toOption
                |> Option.map (differ ord)
                |> Expect.equal "the order kept" (Some [])
            }
        ]
