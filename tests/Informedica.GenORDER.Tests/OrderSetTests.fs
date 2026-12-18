/// Setting an order value by the order program: a select and a step, over the fixtures.
module OrderSetTests

open Informedica.Utils.Lib
open Informedica.Utils.Lib.BCL
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

module Ref = OrderProcessor.OrderVariableReference


let run = OrderReCalcTests.run


/// The order with the property command applied, as the order context runs it.
let change cmd ord = ord |> run (fun o -> ChangeProperty(o, cmd))


/// The value a variable holds, none when it holds more than one.
let held ovarRef ord =
    ovarRef |> Ref.tryGet ord |> Option.bind OrderVariable.solvedValue


/// The min, max and median commands of the basic variables of an order.
let selects (ord: Order) =
    [
        SetMinScheduleFrequency
        SetMaxScheduleFrequency
        SetMedianScheduleFrequency
        SetMinOrderableDoseRate
        SetMaxOrderableDoseRate
        SetMedianOrderableDoseRate

        if ord.Schedule |> Order.Schedule.isContinuous |> not then
            SetMinOrderableDoseQuantity
            SetMaxOrderableDoseQuantity
            SetMedianOrderableDoseQuantity

        for c in ord.Orderable.Components do
            let c = c.Name |> Name.toString
            SetMinComponentOrderableQuantity c
            SetMaxComponentOrderableQuantity c
            SetMedianComponentOrderableQuantity c
    ]


[<Tests>]
let tests =
    testList
        "OrderProcessor set"
        [
            test "a min, max or median of the dose quantity is refused on a continuous order, and keeps the order" {
                let ord = Scenarios.morfCont |> OrderReCalcTests.processed

                [
                    SetMinOrderableDoseQuantity
                    SetMaxOrderableDoseQuantity
                    SetMedianOrderableDoseQuantity
                ]
                |> List.map (fun cmd ->
                    match ord |> change cmd with
                    | Error(o, msgs) -> o = ord && msgs |> List.isEmpty
                    | Ok _ -> false
                )
                |> Expect.equal "every command refused" [ true; true; true ]
            }

            test "a step on a component quantity that holds a list is refused, and keeps the order" {
                // the tpn is preset, so the value lists are made for it
                let ord = Scenarios.tpn |> OrderReCalcTests.processed |> Tests.TestOrder.withValueLists

                let gluc = OrderVariableReference.ComponentOrderableQuantity "gluc 10%"

                gluc
                |> Ref.tryGet ord
                |> Option.exists (OrderVariable.hasOneValue >> not)
                |> Expect.isTrue "gluc 10% holds a list"

                match ord |> change (IncreaseComponentOrderableQuantity("gluc 10%", 1, true)) with
                | Error(o, msgs) ->
                    o |> Expect.equal "the order kept" ord
                    msgs |> Expect.isEmpty "a refusal has no messages"
                | Ok _ -> failtest "a step on a list"
            }

            test "a min, max, median or first value of a field that holds one value keeps it" {
                let cases =
                    [
                        for name, ord in Tests.RecipeTests.solvedFixtures.Value do
                            for ovarRef in ord |> Tests.RecipeTests.stepRefs do
                                match ord |> held ovarRef with
                                | None -> ()
                                | Some vu ->
                                    for choice in [ Choice.Min; Choice.Max; Choice.Median; Choice.Nth 0 ] do
                                        name, ord, ovarRef, choice, vu
                    ]

                cases |> Expect.isNonEmpty "fields that hold one value"

                [
                    for name, ord, ovarRef, choice, vu in cases do
                        match
                            ord
                            |> OrderProcessor.OrderAction.run
                                Order.ValueCaps.defaults
                                OrderLogging.noOp
                                [ OrderAction.Set(ovarRef, choice) ]
                        with
                        | Error(_, ActionFailure.NoRecipe _) -> ()
                        | Error(_, f) -> $"%s{name} %A{ovarRef} %A{choice}: %A{f}"
                        | Ok after ->
                            if after |> held ovarRef <> Some vu then
                                $"%s{name} %A{ovarRef} %A{choice}: the value changed"
                ]
                |> Expect.isEmpty "the value kept"
            }

            test "every min, max and median of a basic variable of the processed fixtures solves" {
                [
                    for name, med in Tests.ReferenceTests.fixtures () do
                        let ord = med |> OrderReCalcTests.processed

                        for cmd in ord |> selects do
                            match ord |> change cmd with
                            | Ok _ -> ()
                            // a variable that offers nothing to choose is refused, as a select of nothing
                            | Error(_, []) -> ()
                            | Error(_, msgs) -> $"%s{name} %A{cmd}: %A{msgs}"
                ]
                |> Expect.isEmpty "every select solves or is refused"
            }

            testList
                "a min, max or median of the dose rate"
                [
                    let rateCommands = [ SetMinOrderableDoseRate; SetMaxOrderableDoseRate; SetMedianOrderableDoseRate ]

                    let solve cmd ord =
                        ord
                        |> change cmd
                        |> Result.defaultWith (fun (_, msgs) -> failtest $"not solved: %A{msgs}")

                    test "changes nothing while a waiting rate has a dose quantity with more than one value" {
                        // the timed amfo with NaCl and two strengths gets no preset, so the dose quantity
                        // has more than one value
                        let ord = Scenarios.amfoWithNaClTwoStrengthsTimed |> OrderReCalcTests.processed

                        ord |> Order.rateWaits |> Expect.isTrue "the rate waits"
                        ord
                        |> OrderReCalcTests.doseQuantity
                        |> OrderVariable.isSolved
                        |> Expect.isFalse "more than one dose quantity"

                        rateCommands
                        |> List.map (fun cmd -> ord |> solve cmd = ord)
                        |> Expect.equal "every command keeps the order" [ true; true; true ]
                    }

                    test "sets the rate once the dose quantity has one value" {
                        // the reset of the morfine timed with NaCl offers the rate list 2,1 to 2,5 mL/uur
                        let ord =
                            Scenarios.morfTimedWithNaCl
                            |> Tests.TestOrder.processed
                            |> Tests.TestOrder.solve ReCalcValues

                        ord
                        |> OrderReCalcTests.doseQuantity
                        |> OrderVariable.isSolved
                        |> Expect.isTrue "one dose quantity"
                        ord
                        |> OrderReCalcTests.rate
                        |> OrderVariable.isSolved
                        |> Expect.isFalse "more than one rate"

                        rateCommands
                        |> List.map (fun cmd -> ord |> solve cmd |> OrderReCalcTests.rate |> Tests.TestOrder.valuesOf)
                        |> Expect.equal
                            "the min, max and median rate"
                            [ [| 21N / 10N |]; [| 25N / 10N |]; [| 23N / 10N |] ]
                    }

                    test "sets one rate on a continuous order" {
                        let ord = Scenarios.morfCont |> OrderReCalcTests.processed

                        rateCommands
                        |> List.map (fun cmd -> ord |> solve cmd |> OrderReCalcTests.rate |> OrderVariable.isSolved)
                        |> Expect.equal "every command sets one rate" [ true; true; true ]
                    }
                ]
        ]
