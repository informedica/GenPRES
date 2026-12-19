namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// Whether an order variable is selectable, and what the field shows after a recalculation.
module FieldOpenPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures.PreparationFixtures

    open Expecto
    open Expecto.Flip
    open FieldOpenPolicy
    open Informedica.GenPRES.Shared.Localization
    open Informedica.GenPRES.Shared.Types


    /// A continuous order with the rate 5 or 10 mL, and the component quantity cmpQty.
    let rateOrder cmpQty =
        let ord = order [ (cmpQty, [ item solved ]) ] |> continuous
        { ord with Order.Orderable.Dose.Rate = several }


    [<Tests>]
    let tests =
        testList
            "FieldOpenPolicy"
            [
                testList
                    "an order variable"
                    [
                        for values, allowed, usable, exp in
                            [
                                3, false, true, Selectable.List
                                3, true, true, Selectable.List
                                1, true, true, Selectable.ReCalc
                                1, false, true, Selectable.No
                                0, true, true, Selectable.No
                                0, false, true, Selectable.No
                                3, true, false, Selectable.No
                                1, true, false, Selectable.No
                            ] do
                            test $"%i{values} values, allowed %b{allowed}, usable %b{usable}: %A{exp}" {
                                orderVariable values allowed usable |> Expect.equal "selectable" exp
                            }
                    ]

                testList
                    "after a recalculation"
                    [
                        test "a list of values opens, also a list of one" {
                            afterReCalc 3 |> Expect.equal "list" AfterReCalc.ShowList
                            afterReCalc 1 |> Expect.equal "list" AfterReCalc.ShowList
                        }

                        test "no values answered, a range it can step or one it cannot: no list" {
                            afterReCalc 0 |> Expect.equal "no list" AfterReCalc.NoList
                        }
                    ]

                test "only the form of a linked offer takes a pick" {
                    Informedica.GenPRES.Shared.Models.OrderContext.filterFields
                    |> List.filter offerFilter
                    |> Expect.equal "the form" [ Informedica.GenPRES.Shared.Models.OrderContext.FilterField.Form ]
                }

                testList
                    "the dose rate field"
                    [
                        test "lists the rates to choose from once the preparation is solved" {
                            rateOrder solved
                            |> rateField English
                            |> Expect.equal "should be choosable" (RateField.Choosable [| "5", "5 mL"; "10", "10 mL" |])
                        }

                        test "shows the rates as one range while the preparation is not solved" {
                            rateOrder several
                            |> rateField English
                            |> Expect.equal "should be read-only" (RateField.ReadOnly [| "fixed", "5 mL – 10 mL" |])
                        }
                    ]
            ]
