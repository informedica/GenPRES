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


    let sodium = TotalItem.Micronutrient "natrium"

    let potassium = TotalItem.Micronutrient "kalium"

    let phosphate = TotalItem.Micronutrient "fosfaat"

    let vitaminD = TotalItem.Micronutrient "VitD"


    /// A total of the item within its standard norm, with the value s in the unit.
    let value item s unit =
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


    let totals: Totals = [ value sodium "3" "mmol/kg/dag"; value potassium "1" "mmol/kg/dag" ]


    /// Returns the totals with the total of the same item in place of the total.
    let replace (total: IntakeTotal) (totals: Totals) =
        totals |> List.map (fun t -> if t.Item = total.Item then total else t)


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
                            totals
                            |> replace (value sodium "4" "mmol/kg/dag")
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should be natrium" [| sodium |]
                        }

                        test "an item that appears is listed" {
                            value TotalItem.Volume "100" "ml/kg/dag" :: totals
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should be volume" [| TotalItem.Volume |]
                        }

                        test "an item that disappears is not listed" {
                            totals
                            |> List.filter (fun t -> t.Item <> sodium)
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "an item without a value is not listed" {
                            { value TotalItem.Volume "" "mL/kg/dag" with Value = Valid [||] } :: totals
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a change of the norm alone is not listed" {
                            totals
                            |> replace { value sodium "3" "mmol/kg/dag" with NormText = Valid [| Normal "(1 - 3)" |] }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a change of the severity alone is not listed" {
                            totals
                            |> replace
                                { value sodium "3" "mmol/kg/dag" with
                                    Value = Warning [| Bold "3"; Normal "mmol/kg/dag" |]
                                    State = TotalState.AboveNorm
                                }
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.isEmpty "should be empty"
                        }

                        test "changed items come in the order of the totals" {
                            [
                                value sodium "4" "mmol/kg/dag"
                                value potassium "2" "mmol/kg/dag"
                                value phosphate "1" "mmol/kg/dag"
                                value vitaminD "5" "mmol/kg/dag"
                            ]
                            |> TotalsChangePolicy.changedItems totals
                            |> Expect.equal "should follow the totals" [| sodium; potassium; phosphate; vitaminD |]
                        }

                        testProperty "totals never differ from themselves"
                        <| fun (t: Totals) -> TotalsChangePolicy.changedItems t t |> Array.isEmpty
                    ]

                testList
                    "observe"
                    [
                        let seen = TotalsChangePolicy.initial "plan-1" totals

                        let changed = totals |> replace (value sodium "4" "mmol/kg/dag")

                        test "the same source reports the changed items" {
                            seen
                            |> TotalsChangePolicy.observe "plan-1" changed
                            |> snd
                            |> Expect.equal "should be natrium" [| sodium |]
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
