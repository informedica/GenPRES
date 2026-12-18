namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// What a field's arrows send: one command for the net clicks of one pair.
module StepPolicyTests =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Localization
    open StepPolicy

    module Order = Informedica.GenPRES.Shared.Models.Order
    module Fixtures = Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    let vu vals =
        Order.ValueUnit.create (vals |> Array.map (fun v -> string v, v)) "mL" "volume" true "nl" ""


    /// A variable with the increment incr, or none, and the values vals, or none.
    let variable incr vals =
        Order.Variable.create
            "test"
            false
            None
            false
            (incr |> Option.map (Array.singleton >> vu))
            None
            false
            (vals |> Option.map vu)


    /// An order variable with the defined increment defIncr, the large increment largeIncr and the values vals.
    let ovar defIncr largeIncr vals =
        Order.OrderVariable.create
            "test"
            (variable defIncr None)
            (variable None None)
            (variable None vals)
            (largeIncr |> Option.map (Array.singleton >> vu))
            IsNormal


    /// The value 3 mL with a small step of 0.5 and a large step of 2.
    let three = ovar (Some 0.5m) (Some 2m) (Some [| 3m |])


    /// The values the step function of the order variable predicts for each pair of net clicks, read from the keys.
    /// A key is compared as a number, because .NET writes a decimal with its scale, 4.0 for 4, and Fable does not.
    let valuesOf ceiling clicks ovar =
        match ovar |> stepTo ceiling (NumberText.exact English) with
        | Some f -> clicks |> List.map (f >> fst >> decimal)
        | None -> failtest "a step function"


    [<Tests>]
    let tests =
        testList
            "StepPolicy"
            [
                test "the clicks of one pair add up to one net count" {
                    [
                        // up twice, down once: one step up
                        net (1 + 1 - 1) 0
                        // up, then down before the field sends: nothing
                        net (1 - 1) 0
                        net 0 -3
                        net 0 0
                    ]
                    |> Expect.equal
                        "one up, nothing, three large down, nothing"
                        [ Some(Pair.Inner, 1); None; Some(Pair.Outer, -3); None ]
                }

                test "a pair rests while the other holds clicks" {
                    [
                        rests Pair.Inner 0 0
                        rests Pair.Outer 0 0
                        rests Pair.Outer 2 0
                        rests Pair.Inner 0 -1
                        rests Pair.Inner 2 0
                    ]
                    |> Expect.equal "only the other pair's clicks rest a pair" [ false; false; true; true; false ]
                }
            ]


    [<Tests>]
    let predictionTests =
        testList
            "StepPolicy prediction"
            [
                test "a small step adds the defined increment and a large step moves to a multiple of the large one" {
                    three
                    |> valuesOf None [ (1, 0); (-1, 0); (0, 1); (0, -1); (0, 2) ]
                    |> Expect.equal "3.5, 2.5, then 4, 2 and 6 on multiples of 2" [ 3.5m; 2.5m; 4m; 2m; 6m ]
                }

                test "the prediction stops at the ceiling and at one increment" {
                    three
                    |> valuesOf (Some 4m) [ (3, 0); (-10, 0) ]
                    |> Expect.equal "the ceiling 4, the floor 0.5" [ 4m; 0.5m ]
                }

                test "the label has the number in the language and the unit" {
                    match three |> step (NumberText.exact Dutch) with
                    | Some f -> (1, 0) |> f |> Expect.equal "key and label" ("3.5", "3,5 mL")
                    | None -> failtest "a step function"
                }

                test "the float noise of the server value is rounded away" {
                    ovar (Some 0.05m) None (Some [| 0.2499999999999998m |])
                    |> valuesOf None [ (1, 0) ]
                    |> Expect.equal "0.3" [ 0.3m ]
                }

                test "there is no step function without a value or an increment" {
                    [ ovar (Some 0.5m) None None; ovar None None (Some [| 3m |]) ]
                    |> List.map (step string >> Option.isSome)
                    |> Expect.equal "none of them" [ false; false ]
                }

                test "the defined increment comes from the defined constraints, else from the variable" {
                    [
                        three
                        { ovar (Some 0.5m) None None with Variable = variable (Some 1m) None }
                        { ovar None None None with Variable = variable (Some 0.25m) (Some [| 3m |]) }
                        ovar None None (Some [| 3m |])
                    ]
                    |> List.map definedIncrement
                    |> Expect.equal "0.5, 0.5 before 1, 0.25, none" [ Some 0.5m; Some 0.5m; Some 0.25m; None ]
                }

                test "the large step differs from the small one when the server sends one that is not equal" {
                    [
                        three
                        ovar (Some 0.5m) (Some 0.5m) (Some [| 3m |])
                        ovar None (Some 2m) (Some [| 3m |])
                        ovar (Some 0.5m) None (Some [| 3m |])
                    ]
                    |> List.map hasLargeStep
                    |> Expect.equal "differs, equal, no small, no large" [ true; false; true; false ]
                }

                test "the large step text is the large increment, else the defined increment" {
                    [ three; ovar (Some 0.5m) None (Some [| 3m |]); ovar None None (Some [| 3m |]) ]
                    |> List.map (largeStepText English)
                    |> Expect.equal "2, 0.5, none" [ Some "2"; Some "0.5"; None ]
                }

                test "the steps below the ceiling are counted, at least 0" {
                    [ Some 4m; Some 3m; Some 2m; None ]
                    |> List.map (fun ceiling -> three |> stepsToCeiling ceiling)
                    |> Expect.equal "2, 0, 0, none" [ Some 2; Some 0; Some 0; None ]
                }

                test "the large steps below the ceiling are the multiples of the large increment up to it" {
                    [ Some 8m; Some 4m; Some 3m; None ]
                    |> List.map (fun ceiling -> three |> largeStepsToCeiling ceiling)
                    |> Expect.equal "3, 1, 0, none" [ Some 3; Some 1; Some 0; None ]
                }

                test "the dose quantity has a ceiling only with more than one component" {
                    let ord = Fixtures.defaultFor<Order>()
                    let cmp = Fixtures.defaultFor<Component>()

                    let withComponents n =
                        { ord with
                            Order.Orderable.Components = Array.replicate n cmp
                            Order.Orderable.OrderableQuantity = ovar None None (Some [| 10m; 20m |])
                        }

                    [ withComponents 2; withComponents 1 ]
                    |> List.map doseQuantityCeiling
                    |> Expect.equal "the largest orderable quantity, then none" [ Some 20m; None ]
                }
            ]
