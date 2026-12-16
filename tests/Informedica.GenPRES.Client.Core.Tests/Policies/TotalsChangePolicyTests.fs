namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// The items of the totals that changed since they were last shown: a changed or new value of
/// the same source, never an item that is not shown, and never totals from another source.
module TotalsChangePolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


    let value item s unit =
        Some
            {
                Item = item
                Label = ""
                Unit = unit
                Norm = noNorm
                Value = Valid [| Bold s; Normal unit |]
                NormText = Valid [||]
                State = TotalState.WithinNorm
                Source = NormSource.Standard
            }


    let totals =
        { Totals.empty with
            Sodium = value (TotalItem.Micronutrient "natrium") "3" "mmol/kg/dag"
            Potassium = value (TotalItem.Micronutrient "kalium") "1" "mmol/kg/dag"
        }


    [<Tests>]
    let tests =
        testList
            "TotalsChangePolicy"
            [
                testList
                    "changedItems"
                    [
                        test "equal totals have no changed items" {
                            TotalsChangePolicy.changedItems totals totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a changed value lists only that item" {
                            { totals with Sodium = value (TotalItem.Micronutrient "natrium") "4" "mmol/kg/dag" }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should be natrium" [| "natrium" |]
                        }

                        test "an item that appears is listed" {
                            { totals with Volume = value TotalItem.Volume "100" "ml/kg/dag" }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should be volume" [| "volume" |]
                        }

                        test "an item that disappears is not listed" {
                            { totals with Sodium = None }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "an item without a value is not listed" {
                            { totals with
                                Volume =
                                    Some
                                        {
                                            Item = TotalItem.Volume
                                            Label = "volume"
                                            Unit = "mL/kg/dag"
                                            Norm = noNorm
                                            Value = Valid [||]
                                            NormText = Valid [||]
                                            State = TotalState.WithinNorm
                                            Source = NormSource.Standard
                                        }
                            }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a change of the norm alone is not listed" {
                            { totals with
                                Sodium = Some { totals.Sodium.Value with NormText = Valid [| Normal "(1 - 3)" |] }
                            }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a change of the severity alone is not listed" {
                            { totals with
                                Sodium =
                                    Some
                                        {
                                            Item = TotalItem.Micronutrient "natrium"
                                            Label = "natrium"
                                            Unit = "mmol/kg/dag"
                                            Norm = noNorm
                                            Value = Warning [| Bold "3"; Normal "mmol/kg/dag" |]
                                            NormText = Valid [||]
                                            State = TotalState.AboveNorm
                                            Source = NormSource.Standard
                                        }
                            }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "changed items come in the order of the rows" {
                            { totals with
                                Potassium = value (TotalItem.Micronutrient "kalium") "2" "mmol/kg/dag"
                                Sodium = value (TotalItem.Micronutrient "natrium") "4" "mmol/kg/dag"
                                VitaminD = value (TotalItem.Micronutrient "VitD") "5" "mmol/kg/dag"
                                Phosphate = value (TotalItem.Micronutrient "fosfaat") "1" "mmol/kg/dag"
                            }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should follow the rows" [| "natrium"; "kalium"; "fosfaat"; "vit D" |]
                        }

                        testProperty "totals never differ from themselves"
                        <| fun (t: Totals) -> TotalsChangePolicy.changedItems t t |> Array.isEmpty
                    ]

                testList
                    "observe"
                    [
                        let seen = TotalsChangePolicy.initial "plan-1" totals

                        let changed =
                            { totals with Sodium = value (TotalItem.Micronutrient "natrium") "4" "mmol/kg/dag" }

                        test "the same source reports the changed items" {
                            seen
                            |> TotalsChangePolicy.observe "plan-1" changed
                            |> snd
                            |> Expect.equal "should be natrium" [| "natrium" |]
                        }

                        test "another source reports no changed items" {
                            seen
                            |> TotalsChangePolicy.observe "plan-2" changed
                            |> snd
                            |> Expect.isEmpty "should be empty"
                        }

                        test "the totals observed are the ones seen next" {
                            seen
                            |> TotalsChangePolicy.observe "plan-2" changed
                            |> fst
                            |> Expect.equal
                                "should hold the new source and totals"
                                (TotalsChangePolicy.initial "plan-2" changed)
                        }

                        test "a change is reported once" {
                            seen
                            |> TotalsChangePolicy.observe "plan-1" changed
                            |> fst
                            |> TotalsChangePolicy.observe "plan-1" changed
                            |> snd
                            |> Expect.isEmpty "should be empty"
                        }
                    ]
            ]
