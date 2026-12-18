namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// Which nutrition orders are completed and when the notice of the completed orders shows.
module CompletedOrderPolicyTests =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip

    module OrderFixtures = Informedica.GenPRES.Client.Core.Tests.OrderFixtures
    module Preparation = Informedica.GenPRES.Client.Core.Tests.OrderFixtures.PreparationFixtures


    /// The context with the orderable quantity and the dose quantity of every scenario set to a single value; the
    /// default schedule asks for no rate and no frequency, so the order of each scenario is solved.
    let solve (ctx: Types.OrderContext) =
        let value = OrderFixtures.valueIn "ml" 10m

        { ctx with
            Scenarios =
                ctx.Scenarios
                |> Array.map (fun sc ->
                    { sc with
                        Order.Orderable.OrderableQuantity.Variable.Vals = value
                        Order.Orderable.Dose.Quantity.Variable.Vals = value
                    }
                )
        }


    /// A context with a single scenario whose orderable quantity and dose quantity each have a single value.
    let solved id = OrderFixtures.context id "TPN" |> solve


    /// A context with a single scenario whose dose has no value.
    let unsolved id = OrderFixtures.context id "TPN"


    /// A solved context whose component has a single orderable quantity and an item with several concentrations.
    let severalConcentrations id =
        let ctx = solved id

        { ctx with
            Scenarios =
                ctx.Scenarios
                |> Array.map (fun sc ->
                    { sc with
                        Order =
                            sc.Order
                            |> Preparation.withComponents
                                [ (Preparation.solved, [ Preparation.item Preparation.several ]) ]
                    }
                )
        }


    [<Tests>]
    let tests =
        testList
            "CompletedOrderPolicy"
            [
                testList
                    "isSolved"
                    [
                        test "a single scenario with every value set is solved" {
                            solved "s-1" |> CompletedOrderPolicy.isSolved |> Expect.isTrue "solved"
                        }

                        test "a single scenario with several component concentrations is not solved" {
                            severalConcentrations "s-1"
                            |> CompletedOrderPolicy.isSolved
                            |> Expect.isFalse "the preparation is not solved"
                        }

                        test "a single scenario without a dose is not solved" {
                            unsolved "s-1" |> CompletedOrderPolicy.isSolved |> Expect.isFalse "not solved"
                        }

                        test "two scenarios are not solved, even when each is" {
                            let ctx = solved "s-1"

                            { ctx with Scenarios = Array.append ctx.Scenarios ctx.Scenarios }
                            |> CompletedOrderPolicy.isSolved
                            |> Expect.isFalse "two scenarios"
                        }
                    ]

                testList
                    "isCompleted"
                    [
                        test "a nutrition order with several component concentrations is not completed" {
                            CompletedOrderPolicy.isCompleted (severalConcentrations "s-1") [||]
                            |> Expect.isFalse "not completed"
                        }

                        test "a solved order without linked orders is completed" {
                            CompletedOrderPolicy.isCompleted (solved "s-1") [||]
                            |> Expect.isTrue "completed"
                        }

                        test "a solved order with a solved linked order is completed" {
                            CompletedOrderPolicy.isCompleted (solved "s-1") [| solved "l-1" |]
                            |> Expect.isTrue "completed"
                        }

                        test "a linked order that is not solved leaves the order not completed" {
                            CompletedOrderPolicy.isCompleted (solved "s-1") [| unsolved "l-1" |]
                            |> Expect.isFalse "a linked order without a dose"
                        }

                        test "a main order that is not solved is not completed" {
                            CompletedOrderPolicy.isCompleted (unsolved "s-1") [||]
                            |> Expect.isFalse "no dose"
                        }
                    ]

                testList
                    "shows"
                    [
                        test "the notice shows for a single completed slot" {
                            [ "s-1" ] |> CompletedOrderPolicy.shows |> Expect.isTrue "one slot"
                        }

                        test "the notice does not show without completed slots" {
                            [] |> CompletedOrderPolicy.shows |> Expect.isFalse "no slots"
                        }
                    ]
            ]
