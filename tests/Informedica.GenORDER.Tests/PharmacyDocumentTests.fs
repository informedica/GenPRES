/// The selection of the orders and the formats of a pharmacy document.
module PharmacyDocumentTests

open System
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

module Fixtures = OrderPlanTests.Fixtures


/// A product of morphine 1 mg/mL with the GPK.
let morphineProduct gpk : ComponentProduct =
    {
        Id = gpk
        FormQuantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
        Strengths =
            [
                {
                    Substance = "morfin"
                    Strength =
                        1N
                        |> ValueUnit.singleWithUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                }
            ]
        Reconstitution = None
        Predilution = None
    }


/// The morphine infusion with the products for the morphine component and its values solved: the concentration of
/// 1 mg/mL and the median dose rate picked. For the patient of 14 kg the rate is 1,8 mL/hour.
let solvedInfusionWith products =
    let run cmd ord =
        ord
        |> cmd
        |> OrderProcessor.processPipeline OrderLogging.noOp
        |> Result.defaultWith (fun (_, msgs) -> failtest $"not solved: %A{msgs}")

    { Scenarios.morfCont with
        Components =
            Scenarios.morfCont.Components
            |> List.mapi (fun i c -> if i = 0 then { c with Products = products } else c)
    }
    |> Medication.toOrder Scenarios.testStart
    |> Result.defaultWith (fun e -> failtest $"no order: %A{e}")
    |> run CalcMinMax
    |> run CalcValues
    |> run (fun o -> ChangeProperty(o, SetNthItemComponentConcentration("morfine", "morfin", 0)))
    |> run (fun o -> ChangeProperty(o, SetMedianOrderableDoseRate))
    |> fun ord ->
        { Fixtures.scenario "morfine" with
            Route = "INTRAVENEUS"
            Items = [| "morfin" |]
            Order = ord
        }


/// The morphine infusion with the product of GPK 12345, solved.
let solvedInfusion = lazy (solvedInfusionWith [ morphineProduct "12345" ])


/// An order plan with each scenario in a plan context of its own category.
let planOf (scenarios: (OrderCategory * OrderScenario) list) =
    scenarios
    |> List.mapi (fun i (cat, sc) -> PlanContext.create $"ctx-%i{i}" cat (Fixtures.context [| sc |]))
    |> List.toArray
    |> Fixtures.plan


[<Tests>]
let tests =
    testList
        "PharmacyDocument"
        [
            testList
                "formatDecimal"
                [
                    for d, text in [ 0.125m, "0,125"; 1.5m, "1,5"; 2m, "2"; 1.23456m, "1,235"; 1250.5m, "1250,5" ] do
                        test $"%M{d} is %s{text}" {
                            PharmacyDocument.formatDecimal d
                            |> Expect.equal "a decimal comma, at most 3 decimals" text
                        }
                ]

            testList
                "round"
                [
                    let cases = [ 1.125m, 2, 1.13m; -1.125m, 2, -1.13m; 1.2346m, 2, 1.23m; 2.5m, 0, 3m ]

                    for d, decimals, rounded in cases do
                        test $"%M{d} to %i{decimals} decimals is %M{rounded}" {
                            d
                            |> PharmacyDocument.round decimals
                            |> Expect.equal "a half away from zero" rounded
                        }
                ]

            testList
                "toDecimal"
                [
                    let mg = Units.Mass.milliGram

                    test "a single value is rounded to 3 decimals" {
                        1234567N / 1000000N
                        |> ValueUnit.singleWithUnit mg
                        |> PharmacyDocument.toDecimal
                        |> Expect.equal "3 decimals" (Some 1.235m)
                    }

                    test "a value unit without a value has no decimal" {
                        [||]
                        |> ValueUnit.withUnit mg
                        |> PharmacyDocument.toDecimal
                        |> Expect.isNone "no value"
                    }

                    test "a value unit with two values has no decimal" {
                        [| 1N; 2N |]
                        |> ValueUnit.withUnit mg
                        |> PharmacyDocument.toDecimal
                        |> Expect.isNone "two values"
                    }
                ]

            test "valueUnitText writes 3 significant digits, a decimal comma and a lower case ml" {
                12346N / 10000N
                |> ValueUnit.singleWithUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                |> PharmacyDocument.valueUnitText
                |> Expect.equal "3 significant digits" "1,23 mg/ml"
            }

            test "headerDate writes the short name of the month" {
                DateTime(2026, 9, 17)
                |> PharmacyDocument.headerDate
                |> Expect.equal "day-month-year" "17-sep-2026"
            }

            test "labelDate writes the number of the month" {
                DateTime(2026, 9, 17)
                |> PharmacyDocument.labelDate
                |> Expect.equal "day-month-year" "17-9-2026"
            }

            testList
                "scenariosOf"
                [
                    test "a plan without continuous medication is refused" {
                        planOf [ (OrderCategory.Medication, Fixtures.scenario "o-pcm") ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.ContinuousMedication
                        |> Expect.equal
                            "no orders"
                            (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.ContinuousMedication))
                    }

                    test "a plan without TPN is refused for a TPN document" {
                        planOf [ (OrderCategory.Medication, solvedInfusion.Value) ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.Tpn
                        |> Expect.equal "no orders" (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.Tpn))
                    }

                    test "a continuous medication order that is not solved refuses the document" {
                        planOf
                            [
                                OrderCategory.Medication, solvedInfusion.Value
                                OrderCategory.Medication, { Fixtures.infusion.Value with Name = "dopamine" }
                            ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.ContinuousMedication
                        |> Expect.equal
                            "the generic of the order"
                            (Error(PharmacyDocumentError.IncompleteOrders [| "dopamine" |]))
                    }

                    test "the solved continuous medication orders are selected, the discontinuous order is not" {
                        planOf
                            [
                                OrderCategory.Medication, Fixtures.scenario "o-pcm"
                                OrderCategory.Medication, solvedInfusion.Value
                            ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.ContinuousMedication
                        |> Result.map (Array.map _.Name)
                        |> Expect.equal "the infusion" (Ok [| "morfine" |])
                    }

                    test "a continuous order in a TPN context is not continuous medication" {
                        planOf [ (OrderCategory.Nutrition NutritionCategory.TPN, solvedInfusion.Value) ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.ContinuousMedication
                        |> Expect.equal
                            "no orders"
                            (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.ContinuousMedication))
                    }

                    test "an enteral feeding context is not a TPN order" {
                        planOf
                            [
                                (OrderCategory.Nutrition NutritionCategory.EnteralFeeding, solvedInfusion.Value)
                            ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.Tpn
                        |> Expect.equal "no orders" (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.Tpn))
                    }

                    test "the solved order in a TPN context is selected for a TPN document" {
                        planOf [ (OrderCategory.Nutrition NutritionCategory.TPN, solvedInfusion.Value) ]
                        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.Tpn
                        |> Result.map (Array.map _.Name)
                        |> Expect.equal "the TPN order" (Ok [| "morfine" |])
                    }
                ]

            testList
                "values of an order variable"
                [
                    let rate (sc: OrderScenario) = sc.Order.Orderable.Dose.Rate |> OrderVariable.Rate.toOrdVar

                    test "a variable with a range has no single value" {
                        Fixtures.infusion.Value
                        |> rate
                        |> PharmacyDocument.singleValue
                        |> Expect.isNone "a range"
                    }

                    test "a solved variable has a single value" {
                        solvedInfusion.Value
                        |> rate
                        |> PharmacyDocument.singleValue
                        |> Option.map (ValueUnit.getValue >> Array.length)
                        |> Expect.equal "one value" (Some 1)
                    }

                    test "decimalIn converts the single value to the unit" {
                        let ovar = solvedInfusion.Value |> rate
                        let mL = Units.Volume.milliLiter

                        (ovar |> PharmacyDocument.decimalIn (mL |> ValueUnit.per Units.Time.hour),
                         ovar |> PharmacyDocument.decimalIn (mL |> ValueUnit.per Units.Time.day))
                        |> Expect.equal "1,8 mL/hour is 43,2 mL/day" (Some 1.8m, Some 43.2m)
                    }

                    test "decimalIn rounds to 2 decimals" {
                        solvedInfusion.Value
                        |> rate
                        |> PharmacyDocument.decimalIn (Units.Volume.liter |> ValueUnit.per Units.Time.day)
                        |> Expect.equal "0,0432 L/day rounded to 0,04" (Some 0.04m)
                    }

                    test "decimalIn and textOf give None for a range" {
                        let ovar = Fixtures.infusion.Value |> rate

                        (ovar |> PharmacyDocument.decimalIn Units.Volume.milliLiter, ovar |> PharmacyDocument.textOf)
                        |> Expect.equal "no value" (None, None)
                    }

                    test "textOf writes a lower case ml" {
                        solvedInfusion.Value
                        |> rate
                        |> PharmacyDocument.textOf
                        |> Expect.equal "the rate" (Some "1,8 ml/uur")
                    }
                ]
        ]


[<Tests>]
let vtgmTests =
    testList
        "Vtgm"
        [
            test "firstUnitOf gives the unit before the slash" {
                2N
                |> ValueUnit.singleWithUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                |> Vtgm.firstUnitOf
                |> Expect.equal "the mass unit" "mg"
            }

            test "firstUnitOf of a single unit gives that unit" {
                2N
                |> ValueUnit.singleWithUnit Units.Mass.milliGram
                |> Vtgm.firstUnitOf
                |> Expect.equal "mg" "mg"
            }

            testList
                "adviceOf"
                [
                    let limit n =
                        n
                        |> ValueUnit.singleWithUnit (
                            Units.Mass.milliGram
                            |> ValueUnit.per Units.Weight.kiloGram
                            |> ValueUnit.per Units.Time.day
                        )
                        |> Some

                    let none = Constraints.create None None None None

                    test "no limits give an empty text" { none |> Vtgm.adviceOf |> Expect.equal "no advice" "" }

                    test "a minimum and a maximum give min - max unit" {
                        none
                        |> Constraints.setMin true (limit (1N / 10N))
                        |> Constraints.setMax true (limit (1N / 2N))
                        |> Vtgm.adviceOf
                        |> Expect.equal "the range" "0,1 - 0,5 mg/kg/dag"
                    }

                    test "a minimum alone gives vanaf min unit" {
                        none
                        |> Constraints.setMin true (limit (1N / 10N))
                        |> Vtgm.adviceOf
                        |> Expect.equal "from the minimum" "vanaf 0,1 mg/kg/dag"
                    }

                    test "a maximum alone gives tot max unit" {
                        none
                        |> Constraints.setMax true (limit (1N / 2N))
                        |> Vtgm.adviceOf
                        |> Expect.equal "to the maximum" "tot 0,5 mg/kg/dag"
                    }

                    test "a minimum in microgram is written in the mg of the maximum" {
                        let perKgHour u =
                            u |> ValueUnit.per Units.Weight.kiloGram |> ValueUnit.per Units.Time.hour

                        none
                        |> Constraints.setMin
                            true
                            (100N |> ValueUnit.singleWithUnit (perKgHour Units.Mass.microGram) |> Some)
                        |> Constraints.setMax
                            true
                            (1N |> ValueUnit.singleWithUnit (perKgHour Units.Mass.milliGram) |> Some)
                        |> Vtgm.adviceOf
                        |> Expect.equal "the minimum converted" "0,1 - 1 mg/kg/uur"
                    }
                ]

            test "productNameOf without a label of the product gives the component name and form" {
                solvedInfusion.Value.Order.Orderable.Components
                |> List.head
                |> Vtgm.productNameOf (fun _ -> None)
                |> Expect.equal "name and form" "morfine injectievloeistof"
            }

            testList
                "productNameOf of two products that apply"
                [
                    let morphine =
                        lazy
                            (solvedInfusionWith [ morphineProduct "12345"; morphineProduct "67890" ])
                                .Order.Orderable.Components
                            |> List.head

                    test "two labels are joined by a slash" {
                        morphine.Value
                        |> Vtgm.productNameOf (
                            function
                            | "12345" -> Some "MORFINE 1MG/ML INJVLST"
                            | "67890" -> Some "MORFINE HCL 1MG/ML INJVLST"
                            | _ -> None
                        )
                        |> Expect.equal "both labels" "MORFINE 1MG/ML INJVLST / MORFINE HCL 1MG/ML INJVLST"
                    }

                    test "the same label is written once" {
                        morphine.Value
                        |> Vtgm.productNameOf (fun _ -> Some "MORFINE 1MG/ML INJVLST")
                        |> Expect.equal "one label" "MORFINE 1MG/ML INJVLST"
                    }
                ]

            test "productNameOf gives the label of the product that applies" {
                solvedInfusion.Value.Order.Orderable.Components
                |> List.head
                |> Vtgm.productNameOf (fun gpk ->
                    if gpk = "12345" then
                        Some "MORFINE 1MG/ML INJVLST"
                    else
                        None
                )
                |> Expect.equal "the label" "MORFINE 1MG/ML INJVLST"
            }
        ]
