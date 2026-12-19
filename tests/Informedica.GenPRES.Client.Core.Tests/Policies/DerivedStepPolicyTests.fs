namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// Which orderable dose a step of an item dose or of the administration time changes, and the value that follows.
module DerivedStepPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Localization

    module Preparation = Informedica.GenPRES.Client.Core.Tests.OrderFixtures.PreparationFixtures


    /// An order variable with an increment and the single value v.
    let solvedAt v =
        QuantityModePolicyTests.variable None None None (Some [| v |])
        |> QuantityModePolicyTests.withIncr

    let unsolved = QuantityModePolicyTests.unsolvedVar

    /// An order with one component and the schedule set by f, a dose quantity of 10, a rate of 5 and a time of 2.
    let order f =
        let ord = QuantityModePolicyTests.order [ solvedAt 10m ] (solvedAt 10m)

        let schedule =
            { ord.Schedule with
                IsOnce = false
                IsOnceTimed = false
                IsContinuous = false
                IsDiscontinuous = false
                IsTimed = false
                Time = solvedAt 2m
            }

        { ord with
            Schedule = f schedule
            Order.Orderable.Dose.Rate = solvedAt 5m
        }

    let once = order (fun s -> { s with IsOnce = true })
    let onceTimed = order (fun s -> { s with IsOnceTimed = true })
    let discontinuous = order (fun s -> { s with IsDiscontinuous = true })
    let timed = order (fun s -> { s with IsTimed = true })
    let continuous = order (fun s -> { s with IsContinuous = true })

    /// The field that is stepped and the value of the orderable dose that is stepped.
    let steppedOf = Option.map (fun (step: DerivedStepPolicy.Step) -> step.Field, step.Stepped)

    let doseQuantity = QuantityModePolicy.Field.DoseQuantity, 10m
    let doseRate = QuantityModePolicy.Field.DoseRate, 5m


    /// The order with an item in several concentrations in each component, so the preparation is not solved.
    let withItemInSeveralConcentrations (ord: Order) =
        let components =
            ord.Orderable.Components
            |> Array.map (fun cmp -> { cmp with Items = [| Preparation.item unsolved |] })

        { ord with Order.Orderable.Components = components }


    [<Tests>]
    let tests =
        testList
            "DerivedStepPolicy"
            [
                for name, ord, exp in
                    [
                        "once", once, doseQuantity
                        "once timed", onceTimed, doseQuantity
                        "discontinuous", discontinuous, doseQuantity
                        "timed", timed, doseQuantity
                        "continuous", continuous, doseRate
                    ] do
                    test $"an item dose of a %s{name} order steps the %A{fst exp}" {
                        solvedAt 3m
                        |> DerivedStepPolicy.ofItemDose ord
                        |> steppedOf
                        |> Expect.equal "the orderable dose of the schedule" (Some exp)
                    }

                for name, ord, exp in
                    [
                        "once", once, None
                        "once timed", onceTimed, Some doseRate
                        "discontinuous", discontinuous, None
                        "timed", timed, Some doseRate
                        "continuous", continuous, None
                    ] do
                    test $"the administration time of a %s{name} order steps %A{exp |> Option.map fst}" {
                        ord
                        |> DerivedStepPolicy.ofTime
                        |> steppedOf
                        |> Expect.equal "the rate, only with an administration time" exp
                    }

                test "an item dose follows the dose quantity by the same factor" {
                    solvedAt 3m
                    |> DerivedStepPolicy.ofItemDose discontinuous
                    |> Option.map (DerivedStepPolicy.valueAt 12m)
                    |> Expect.equal "3 at 10 is 3.6 at 12" (Some 3.6m)
                }

                test "the administration time follows the rate by the inverse factor" {
                    timed
                    |> DerivedStepPolicy.ofTime
                    |> Option.map (DerivedStepPolicy.valueAt 4m)
                    |> Expect.equal "2 at 5 is 2.5 at 4" (Some 2.5m)
                }

                for lang, exp in [ Dutch, "3,6 mg"; English, "3.6 mg" ] do
                    test $"the text of the value that follows is in %A{lang} with its unit" {
                        let inML =
                            { discontinuous with
                                Order.Orderable.Dose.Quantity.Variable.Vals =
                                    discontinuous.Orderable.Dose.Quantity.Variable.Vals
                                    |> Option.map (fun vu -> { vu with Unit = "mL" })
                            }

                        solvedAt 3m
                        |> DerivedStepPolicy.ofItemDose inML
                        |> Option.map (DerivedStepPolicy.textAt lang 12m)
                        |> Expect.equal "the number in the language and the unit of the item dose" (Some exp)
                    }

                test "the text of the time that follows has two significant digits" {
                    timed
                    |> DerivedStepPolicy.ofTime
                    |> Option.map (DerivedStepPolicy.textAt Dutch 3m)
                    |> Expect.equal "2 at a rate of 5 is 3,3 at a rate of 3" (Some "3,3 mg")
                }

                test "the text of an item dose has three significant digits" {
                    solvedAt 25.55m
                    |> DerivedStepPolicy.ofItemDose discontinuous
                    |> Option.map (DerivedStepPolicy.textAt Dutch 10m)
                    |> Expect.equal "25.55 is written as 25,6" (Some "25,6 mg")
                }

                // A step function of the orderable dose with a small step: the key is 10 plus 0.1 per small click.
                let stepTenth (small: int, _: int) = string (10m + 0.1m * decimal small), "orderable dose"

                for dose, exp in
                    [
                        10m, [ "10 mg"; "10,1 mg"; "10,2 mg"; "10,3 mg" ]
                        26m, [ "26 mg"; "26,3 mg"; "26,5 mg"; "26,8 mg" ]
                        2.4m, [ "2,4 mg"; "2,42 mg"; "2,45 mg"; "2,47 mg" ]
                    ] do
                    test $"each of three small steps changes the text of an item dose of %M{dose}" {
                        let step = solvedAt dose |> DerivedStepPolicy.ofItemDose discontinuous

                        [ 0; 1; 2; 3 ]
                        |> List.choose (fun n ->
                            step
                            |> Option.map (fun s -> (n, 0) |> DerivedStepPolicy.stepOf Dutch s stepTenth |> snd)
                        )
                        |> Expect.equal "the texts after 0, 1, 2 and 3 steps" exp
                    }

                // The step function of the orderable dose: the key is 10 plus 1 per small click and 5 per large click.
                let stepDose (small: int, large: int) =
                    string (10m + decimal small + 5m * decimal large), "orderable dose"

                test "a step of an item dose shows the item dose that follows" {
                    solvedAt 3m
                    |> DerivedStepPolicy.ofItemDose discontinuous
                    |> Option.map (fun step -> (2, 0) |> DerivedStepPolicy.stepOf Dutch step stepDose)
                    |> Expect.equal "two clicks up give 12 and 3,6 mg" (Some("12", "3,6 mg"))
                }

                test "a step of the time steps the rate in the opposite direction" {
                    timed
                    |> DerivedStepPolicy.ofTime
                    |> Option.map (fun step -> (1, 1) |> DerivedStepPolicy.stepOf Dutch step stepDose)
                    |> Expect.equal
                        "a small and a large click up give a rate of 4 and a time of 2,5"
                        (Some("4", "2,5 mg"))
                }

                test "an item dose with several values is not stepped" {
                    unsolved
                    |> DerivedStepPolicy.ofItemDose discontinuous
                    |> Expect.isNone "no single value to step from"
                }

                test "an item dose of an order with an unsolved component quantity is not stepped" {
                    let components =
                        discontinuous.Orderable.Components
                        |> Array.map (fun cmp -> { cmp with OrderableQuantity = unsolved })

                    let ord = { discontinuous with Order.Orderable.Components = components }

                    solvedAt 3m
                    |> DerivedStepPolicy.ofItemDose ord
                    |> Expect.isNone "the order is not solved"
                }

                test
                    "an item dose of a continuous order with a single rate and an item in several concentrations is not stepped" {
                    solvedAt 3m
                    |> DerivedStepPolicy.ofItemDose (continuous |> withItemInSeveralConcentrations)
                    |> Expect.isNone "the rate is fixed while the preparation is not solved"
                }

                test "the time of a timed order with a single rate and an item in several concentrations is not stepped" {
                    timed
                    |> withItemInSeveralConcentrations
                    |> DerivedStepPolicy.ofTime
                    |> Expect.isNone "the rate is fixed while the preparation is not solved"
                }
            ]
