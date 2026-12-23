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

type ProtocolWarning = PreparationProtocol.ProtocolWarning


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


/// Processes an order with a command. Fails the test when the order cannot be solved.
let run cmd ord =
    ord
    |> cmd
    |> OrderProcessor.processPipeline OrderLogging.noOp
    |> Result.defaultWith (fun (_, msgs) -> failtest $"not solved: %A{msgs}")


/// Makes the order of a medication and calculates its values.
let calculatedOrder med =
    med
    |> Medication.toOrder Scenarios.testStart
    |> Result.defaultWith (fun e -> failtest $"no order: %A{e}")
    |> run CalcMinMax
    |> run CalcValues


/// The morphine infusion with the products for the morphine component and its values solved: the concentration of
/// 1 mg/mL and the median dose rate picked. For the patient of 14 kg the rate is 1,8 mL/hour.
let solvedInfusionWith products =
    { Scenarios.morfCont with
        Components =
            Scenarios.morfCont.Components
            |> List.mapi (fun i c -> if i = 0 then { c with Products = products } else c)
    }
    |> calculatedOrder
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
                "toDecimal"
                [
                    let mg = Units.Mass.milliGram

                    let cases =
                        [
                            1N / 10000N, 0.0001m
                            1252N / 100000N, 0.0125m
                            1234567N / 1000000N, 1.23m
                            12345N / 1000N, 12.3m
                            12346N / 10N, 1235m
                        ]

                    for v, rounded in cases do
                        test $"a single value is rounded to %M{rounded}, with 3 significant digits" {
                            v
                            |> ValueUnit.singleWithUnit mg
                            |> PharmacyDocument.toDecimal
                            |> Expect.equal "3 significant digits" (Some rounded)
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

            for year, expected in [ (2026, "17-sep-26"); (2009, "17-sep-09") ] do
                test $"shortDate writes the year %i{year} in two digits" {
                    DateTime(year, 9, 17)
                    |> PharmacyDocument.shortDate
                    |> Expect.equal "day-month-year" expected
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
let protocolTests =
    testList
        "PreparationProtocol"
        [
            test "firstUnitOf gives the unit before the slash" {
                2N
                |> ValueUnit.singleWithUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                |> PreparationProtocol.firstUnitOf
                |> Expect.equal "the mass unit" "mg"
            }

            test "firstUnitOf of a single unit gives that unit" {
                2N
                |> ValueUnit.singleWithUnit Units.Mass.milliGram
                |> PreparationProtocol.firstUnitOf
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

                    test "no limits give an empty text" {
                        none |> PreparationProtocol.adviceOf |> Expect.equal "no advice" ""
                    }

                    test "a minimum and a maximum give min - max unit" {
                        none
                        |> Constraints.setMin true (limit (1N / 10N))
                        |> Constraints.setMax true (limit (1N / 2N))
                        |> PreparationProtocol.adviceOf
                        |> Expect.equal "the range" "0,1 - 0,5 mg/kg/dag"
                    }

                    test "a minimum alone gives vanaf min unit" {
                        none
                        |> Constraints.setMin true (limit (1N / 10N))
                        |> PreparationProtocol.adviceOf
                        |> Expect.equal "from the minimum" "vanaf 0,1 mg/kg/dag"
                    }

                    test "a maximum alone gives tot max unit" {
                        none
                        |> Constraints.setMax true (limit (1N / 2N))
                        |> PreparationProtocol.adviceOf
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
                        |> PreparationProtocol.adviceOf
                        |> Expect.equal "the minimum converted" "0,1 - 1 mg/kg/uur"
                    }
                ]

            test "productNameOf without a label of the product gives the component name and form" {
                solvedInfusion.Value.Order.Orderable.Components
                |> List.head
                |> PreparationProtocol.productNameOf (fun _ -> None)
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
                        |> PreparationProtocol.productNameOf (
                            function
                            | "12345" -> Some "MORFINE 1MG/ML INJVLST"
                            | "67890" -> Some "MORFINE HCL 1MG/ML INJVLST"
                            | _ -> None
                        )
                        |> Expect.equal "both labels" "MORFINE 1MG/ML INJVLST / MORFINE HCL 1MG/ML INJVLST"
                    }

                    test "the same label is written once" {
                        morphine.Value
                        |> PreparationProtocol.productNameOf (fun _ -> Some "MORFINE 1MG/ML INJVLST")
                        |> Expect.equal "one label" "MORFINE 1MG/ML INJVLST"
                    }
                ]

            test "productNameOf gives the label of the product that applies" {
                solvedInfusion.Value.Order.Orderable.Components
                |> List.head
                |> PreparationProtocol.productNameOf (fun gpk ->
                    if gpk = "12345" then
                        Some "MORFINE 1MG/ML INJVLST"
                    else
                        None
                )
                |> Expect.equal "the label" "MORFINE 1MG/ML INJVLST"
            }
        ]


/// The four continuous medication orders of the preparation protocol example prints, for a patient of 2,5 kg, with a
/// syringe of glucose 10% as the diluent.
module ProtocolCases =

    open Informedica.GenCore.Lib.Ranges

    module BirthDate = Informedica.GenCore.Lib.Patients.BirthDate
    module Conversions = Informedica.GenCore.Lib.Conversions
    module PatientIdentity = Informedica.GenCore.Lib.Patients.PatientIdentity


    /// The dose of a case: a dose rate per kg, or a dose rate for the whole patient.
    [<RequireQualifiedAccess>]
    type CaseDose =
        | RateAdjust of ValueUnit
        | Rate of ValueUnit


    /// A case: the generic, the substance, the product strength per mL, the quantity in the syringe, the syringe
    /// volume, the dose, the expected product volume, diluent volume, rate, number of syringes and dose text, and
    /// the GPK of the product with its G-Standaard label.
    type Case =
        {
            Generic: string
            Substance: string
            Strength: ValueUnit
            Quantity: ValueUnit
            Volume: int
            Dose: CaseDose
            ProductVolume: decimal
            DiluentVolume: decimal
            Rate: decimal
            Syringes: int
            DoseText: string
            Gpk: string * string
        }


    let kg = Units.Weight.kiloGram
    let mL = Units.Volume.milliLiter
    let mg = Units.Mass.milliGram
    let perKgPer unit time = unit |> ValueUnit.per kg |> ValueUnit.per time


    let cases =
        [
            {
                Generic = "alprostadil"
                Substance = "alprostadil"
                Strength = (1N / 2N) |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (1N / 10N) |> ValueUnit.singleWithUnit mg
                Volume = 24
                Dose =
                    CaseDose.RateAdjust(
                        (125N / 9N)
                        |> ValueUnit.singleWithUnit (perKgPer Units.Mass.nanoGram Units.Time.minute)
                    )
                ProductVolume = 0.2m
                DiluentVolume = 23.8m
                Rate = 0.5m
                Syringes = 1
                DoseText = "13,9 nanog/kg/min"
                Gpk = "10001", "ALPROSTADIL 0,5MG/ML INFOPL CONC"
            }
            {
                Generic = "adrenaline"
                Substance = "adrenaline"
                Strength = (1N / 10N) |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (36N / 100N) |> ValueUnit.singleWithUnit mg
                Volume = 12
                Dose =
                    CaseDose.RateAdjust(
                        (1N / 10N)
                        |> ValueUnit.singleWithUnit (perKgPer Units.Mass.microGram Units.Time.minute)
                    )
                ProductVolume = 3.6m
                DiluentVolume = 8.4m
                Rate = 0.5m
                Syringes = 1
                DoseText = "0,1 microg/kg/min"
                Gpk = "10002", "ADRENALINE 0,1MG/ML INJVLST"
            }
            {
                Generic = "milrinone"
                Substance = "milrinone"
                Strength = 1N |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (11N / 10N) |> ValueUnit.singleWithUnit mg
                Volume = 12
                Dose =
                    CaseDose.RateAdjust(
                        (11N / 36N)
                        |> ValueUnit.singleWithUnit (perKgPer Units.Mass.microGram Units.Time.minute)
                    )
                ProductVolume = 1.1m
                DiluentVolume = 10.9m
                Rate = 0.5m
                Syringes = 1
                DoseText = "0,306 microg/kg/min"
                Gpk = "10003", "MILRINON 1MG/ML INFOPL CONC"
            }
            {
                Generic = "morfine"
                Substance = "morfine"
                Strength = 1N |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (1N / 2N) |> ValueUnit.singleWithUnit mg
                Volume = 12
                Dose = CaseDose.RateAdjust((1N / 5N) |> ValueUnit.singleWithUnit (perKgPer mg Units.Time.day))
                ProductVolume = 0.5m
                DiluentVolume = 11.5m
                Rate = 0.5m
                Syringes = 1
                DoseText = "0,2 mg/kg/dag"
                Gpk = "10004", "MORFINE 1MG/ML INJVLST"
            }
            // Not an example print: a rate of 2 mL/hour needs 4 syringes of 12 mL for 24 hours.
            {
                Generic = "morfine"
                Substance = "morfine"
                Strength = 1N |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (1N / 2N) |> ValueUnit.singleWithUnit mg
                Volume = 12
                Dose = CaseDose.RateAdjust((4N / 5N) |> ValueUnit.singleWithUnit (perKgPer mg Units.Time.day))
                ProductVolume = 0.5m
                DiluentVolume = 11.5m
                Rate = 2m
                Syringes = 4
                DoseText = "0,8 mg/kg/dag"
                Gpk = "10004", "MORFINE 1MG/ML INJVLST"
            }
            // Not an example print: a dose rate for the whole patient, not per kg.
            {
                Generic = "morfine"
                Substance = "morfine"
                Strength = 1N |> ValueUnit.singleWithUnit (mg |> ValueUnit.per mL)
                Quantity = (1N / 2N) |> ValueUnit.singleWithUnit mg
                Volume = 12
                Dose = CaseDose.Rate((1N / 48N) |> ValueUnit.singleWithUnit (mg |> ValueUnit.per Units.Time.hour))
                ProductVolume = 0.5m
                DiluentVolume = 11.5m
                Rate = 0.5m
                Syringes = 1
                DoseText = "0,0208 mg/uur"
                Gpk = "10004", "MORFINE 1MG/ML INJVLST"
            }
        ]


    /// The GPK of glucose 10%.
    let glucoseGpk = "20001"


    /// The G-Standaard label of a product by its GPK, for the products of the cases and glucose 10%.
    let productLabel gpk =
        cases
        |> List.map _.Gpk
        |> List.append [ (glucoseGpk, "GLUCOSE 10% INFVLST") ]
        |> List.tryFind (fst >> (=) gpk)
        |> Option.map snd


    /// The dose limit of the substance of a case, with the dose rate of the case as the minimum and the maximum.
    let doseLimitOf case =
        let limit = { DoseLimit.limit with DoseLimitTarget = case.Substance |> SubstanceLimitTarget }

        match case.Dose with
        | CaseDose.RateAdjust dose ->
            { limit with
                AdjustUnit = Some kg
                RateAdjust = dose |> MinMax.createExact
            }
        | CaseDose.Rate dose -> { limit with Rate = dose |> MinMax.createExact }


    /// The medication of a case: the product with the substance and glucose 10% as the diluent, with the substance
    /// quantity and the dose fixed, for a patient of 2,5 kg.
    let medicationOf case =
        { Medication.template with
            Id = "1"
            Name = case.Generic
            Route = "INTRAVENEUS"
            Quantities = case.Volume |> BigRational.fromInt |> ValueUnit.singleWithUnit mL |> Some
            Components =
                [
                    { Medication.productComponent with
                        Name = case.Generic
                        Form = "injectievloeistof"
                        Quantities = 1N |> ValueUnit.singleWithUnit mL |> Some
                        Divisible = Some 100N
                        Products =
                            [
                                {
                                    Id = fst case.Gpk
                                    FormQuantities = 1N |> ValueUnit.singleWithUnit mL |> Some
                                    Strengths =
                                        [
                                            {
                                                Substance = case.Substance
                                                Strength = case.Strength
                                            }
                                        ]
                                    Reconstitution = None
                                    Predilution = None
                                }
                            ]
                        Substances =
                            [
                                { Medication.substanceItem with
                                    Name = case.Substance
                                    Concentrations = case.Strength |> Some
                                    Dose = case |> doseLimitOf |> Some
                                    Dilution =
                                        { SolutionRule.DilutionLimit.create (DilutionTarget.Substance case.Substance) with
                                            Quantity = case.Quantity |> MinMax.createExact
                                        }
                                        |> Some
                                }
                            ]
                    }
                    { Medication.productComponent with
                        Name = "glucose 10%"
                        Form = "iv fluid"
                        Quantities = 1N |> ValueUnit.singleWithUnit mL |> Some
                        Divisible = Some 100N
                        Products =
                            [
                                {
                                    Id = glucoseGpk
                                    FormQuantities = None
                                    Strengths = []
                                    Reconstitution = None
                                    Predilution = None
                                }
                            ]
                        Substances =
                            [
                                { Medication.SubstanceItem.item with
                                    Name = "glucose"
                                    Concentrations =
                                        Units.Mass.gram
                                        |> ValueUnit.per mL
                                        |> ValueUnit.singleWithValue (1N / 10N)
                                        |> Some
                                }
                            ]
                    }
                ]
            OrderType = ContinuousOrder
            Adjust = (5N / 2N) |> ValueUnit.singleWithUnit kg |> Some
            Dose =
                { DoseLimit.limit with
                    DoseLimitTarget = OrderableLimitTarget
                    AdjustUnit = None
                }
                |> Some
            DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
        }


    /// The preparation text of the alprostadil print of 17-9-2026.
    let preparationText =
        [
            "WERK ASEPTISCH IN EEN VAN DE LAF-KASTEN met achtergrond klasse D"
            "LINE CLEARANCE UITGEVOERD? JA/NEE"
            "• Trek de benodigde hoeveelheid alprostadil 0,5 mg/ml op in een passende injectiespuit."
            "• Vul aan met glucose 10% tot de aangevraagde hoeveelheid in een injectiespuit van 50 ml."
            "• Etiketteer de injectiespuit(en)."
        ]
        |> String.concat "\n"


    /// The scenario of a case with its order calculated, the preparation text and a shelf life of 1 day.
    let scenarioOf case =
        case
        |> medicationOf
        |> calculatedOrder
        |> fun ord ->
            { Fixtures.scenario case.Generic with
                Route = "INTRAVENEUS"
                Item = Some case.Substance
                Items = [| case.Substance |]
                UseAdjust =
                    match case.Dose with
                    | CaseDose.RateAdjust _ -> true
                    | CaseDose.Rate _ -> false
                Order = ord
                PreparationText = preparationText
                ShelfLife = 1440N |> ValueUnit.singleWithUnit Units.Time.minute |> Some
            }


    /// The time of the alprostadil print.
    let printedAt = DateTime(2026, 9, 17, 17, 50, 44)


    /// The time the version of the order plan is signed.
    let signedAt = DateTime(2026, 9, 17, 10, 30, 0)


    /// The patient of the cases.
    let identity =
        BirthDate.create (Conversions.yearFromInt 2026) (Conversions.monthFromInt 9) (Conversions.dayFromInt 10)
        |> PatientIdentity.create "1234567" "Test, Baby"


    /// The bed of the patient of the cases.
    let bed = "NEO 12"


    /// Makes the preparation protocols of the order plan with the scenarios as medication orders.
    let create scenarios =
        scenarios
        |> List.map (fun sc -> OrderCategory.Medication, sc)
        |> planOf
        |> PreparationProtocol.create productLabel printedAt identity bed 1 "Dr. Test" signedAt


[<Tests>]
let protocolContentTests =
    testList
        "PreparationProtocol.create"
        [
            for case in ProtocolCases.cases do
                test $"%s{case.Generic} with %s{case.DoseText} gives the volumes, the rate, the dose and the products" {
                    let sc = ProtocolCases.scenarioOf case
                    sc.Order |> Order.isSolved |> Expect.isTrue "the order is solved"

                    match [ sc ] |> ProtocolCases.create with
                    | Ok [| doc |] ->
                        (doc.ProductVolume,
                         doc |> PreparationProtocol.preparedDiluentVolume,
                         doc.TotalVolume,
                         doc.Rate,
                         doc.Syringes)
                        |> Expect.equal
                            "product, diluent, total, rate, syringes"
                            (case.ProductVolume, case.DiluentVolume, decimal case.Volume, case.Rate, case.Syringes)

                        doc.Dose |> Expect.equal "the dose" case.DoseText

                        (doc.Product, doc.DiluentProduct)
                        |> Expect.equal "the G-Standaard labels" (snd case.Gpk, "GLUCOSE 10% INFVLST")

                        doc.ExpiresAt
                        |> Expect.equal "a day later" (Some(ProtocolCases.printedAt.AddDays 1.0))
                        doc
                        |> PreparationProtocol.labelsOf
                        |> List.length
                        |> Expect.equal "two spare labels and one for each syringe" (2 + case.Syringes)
                    | other -> failtest $"expected one protocol, got %A{other}"
                }

            test "alprostadil gives the patient, the version, the substance and the texts of the print" {
                match [ ProtocolCases.scenarioOf ProtocolCases.cases.Head ] |> ProtocolCases.create with
                | Ok [| doc |] ->
                    (doc.Identity, doc.PatientData, doc.Prescriber, doc.PrintedAt, doc.VersionNo, doc.SignedAt)
                    |> Expect.equal
                        "the patient and the version"
                        (ProtocolCases.identity,
                         PatientData.unknown,
                         "Dr. Test",
                         ProtocolCases.printedAt,
                         1,
                         ProtocolCases.signedAt)

                    (doc.Generic, doc.Substance, doc.Quantity, doc.QuantityUnit, doc.ProductAmount, doc.ProductVolume)
                    |> Expect.equal
                        "the substance and the product"
                        ("alprostadil", "alprostadil", 0.1m, "mg", 0.5m, 0.2m)

                    // The dose of the case is a norm dose of 13,9 nanog/kg/min, so the order can take 90% to 110%
                    // of the norm dose.
                    (doc.Diluent, doc.Advice, doc.PreparationText)
                    |> Expect.equal
                        "the diluent, the advice and the preparation text"
                        ("glucose 10%", "12,5 - 15,3 nanog/kg/min", ProtocolCases.preparationText)
                | other -> failtest $"expected one protocol, got %A{other}"
            }

            test "alprostadil gives the label of the print" {
                match [ ProtocolCases.scenarioOf ProtocolCases.cases.Head ] |> ProtocolCases.create with
                | Ok [| doc |] ->
                    doc
                    |> PreparationProtocol.labelOf
                    |> Expect.equal
                        "the label"
                        {
                            Date = "17-9-2026"
                            Bed = "NEO 12"
                            Patient = "Test, Baby 1234567"
                            Substance = "alprostadil 0,1 mg"
                            Volume = "in 24 ml glucose 10%"
                            Rate = "0,5 ml/uur = 13,9 nanog/kg/min"
                            Expiry = "Exp: 18-09-26 17:50"
                        }
                | other -> failtest $"expected one protocol, got %A{other}"
            }

            for storage, expiry in [ "KT", "Exp: 18-09-26 17:50 KT"; "", "Exp: 18-09-26 17:50" ] do
                test $"the label prints the storage condition \"%s{storage}\" after the expiry" {
                    let sc = { ProtocolCases.scenarioOf ProtocolCases.cases.Head with StorageCondition = storage }

                    match [ sc ] |> ProtocolCases.create with
                    | Ok [| doc |] -> (doc |> PreparationProtocol.labelOf).Expiry |> Expect.equal "the expiry" expiry
                    | other -> failtest $"expected one protocol, got %A{other}"
                }

            test "the label without a shelf life prints Exp: only" {
                let sc = { ProtocolCases.scenarioOf ProtocolCases.cases.Head with ShelfLife = None }

                match [ sc ] |> ProtocolCases.create with
                | Ok [| doc |] -> (doc |> PreparationProtocol.labelOf).Expiry |> Expect.equal "no expiry" "Exp:"
                | other -> failtest $"expected one protocol, got %A{other}"
            }

            // The same preparation of 0,1 mg from a product of 0,5 mg/mL, with the units of the rule and the product
            // varied.
            let microg = Units.Mass.microGram

            let strengthCases =
                [
                    (1N / 10N, ProtocolCases.mg), (1N / 2N, ProtocolCases.mg), (0.1m, "mg", 0.5m, "mg")
                    (1N / 10N, ProtocolCases.mg), (500N, microg), (0.1m, "mg", 500m, "microg")
                    (100N, microg), (1N / 2N, ProtocolCases.mg), (100m, "microg", 0.5m, "mg")
                ]

            for (qty, qtyUnit), (strength, strengthUnit), expected in strengthCases do
                let _, u1, _, u2 = expected

                test $"a quantity in %s{u1} and a product strength in %s{u2} each keep their own unit" {
                    let case =
                        { ProtocolCases.cases.Head with
                            Quantity = qty |> ValueUnit.singleWithUnit qtyUnit
                            Strength =
                                strength
                                |> ValueUnit.singleWithUnit (strengthUnit |> ValueUnit.per ProtocolCases.mL)
                        }

                    match [ ProtocolCases.scenarioOf case ] |> ProtocolCases.create with
                    | Ok [| doc |] ->
                        (doc.Quantity, doc.QuantityUnit, doc.ProductAmount, doc.ProductUnit)
                        |> Expect.equal "the quantity and the strength with their units" expected

                        doc.ProductVolume |> Expect.equal "the same product volume" 0.2m
                    | other -> failtest $"expected one protocol, got %A{other}"
                }

            test "a quantity of 0,0001 g is not rounded to 0, in the document and on the label" {
                let case =
                    { ProtocolCases.cases.Head with
                        Quantity = (1N / 10000N) |> ValueUnit.singleWithUnit Units.Mass.gram
                    }

                match [ ProtocolCases.scenarioOf case ] |> ProtocolCases.create with
                | Ok [| doc |] ->
                    (doc.Quantity, doc.QuantityUnit, (doc |> PreparationProtocol.labelOf).Substance)
                    |> Expect.equal "the quantity in gram" (0.0001m, "g", "alprostadil 0,0001 g")
                | other -> failtest $"expected one protocol, got %A{other}"
            }

            test "an order plan without continuous medication is refused" {
                []
                |> ProtocolCases.create
                |> Expect.equal
                    "no orders"
                    (PharmacyDocumentError.NoOrders PharmacyDocumentKind.ContinuousMedication
                     |> Error)
            }

            test "an incomplete order is refused" {
                [ Fixtures.infusion.Value ]
                |> ProtocolCases.create
                |> Expect.equal
                    "the incomplete order"
                    (PharmacyDocumentError.IncompleteOrders [| Fixtures.infusion.Value.Name |]
                     |> Error)
            }
        ]


/// Orders outside the limits of their rules.
module WarningCases =

    open Informedica.GenCore.Lib.Ranges


    /// Returns the warnings of a scenario; the first component of its order is the product.
    let warningsOf (sc: OrderScenario) =
        sc |> PreparationProtocol.warningsOf sc.Order.Orderable.Components.Head


    /// Changes the dose rate of a scenario with a number of steps, as the order dialog does.
    let stepRate cmd steps (sc: OrderScenario) =
        { sc with Order = sc.Order |> run (fun o -> ChangeProperty(o, cmd (steps, false))) }


    /// Returns the solved morphine infusion of 0,2 mg/mL with the limits of a rule that is changed by f, as after new
    /// patient data.
    let withLimitsOf f =
        let current =
            Scenarios.morfCont
            |> f
            |> Medication.toOrder Scenarios.testStart
            |> Result.defaultWith (fun e -> failtest $"no order: %A{e}")

        let sc = solvedInfusion.Value
        { sc with Order = sc.Order |> Order.withDefinedLimitsOf current |> run SolveOrder }


    /// Returns the solved morphine infusion with the limits minMax on the concentration of the morphine.
    let withConcentrationLimits minMax =
        withLimitsOf (
            Scenarios.mapSubstances
                "morfine"
                (fun sub ->
                    { sub with Dilution = sub.Dilution |> Option.map (fun d -> { d with Concentration = minMax }) }
                )
        )


    /// Returns the solved morphine infusion with the limits minMax on the dose rate of the product.
    let withProductRateLimits minMax =
        withLimitsOf (
            Scenarios.mapComponent
                "morfine"
                (fun c ->
                    { c with
                        Dose =
                            { DoseLimit.limit with
                                DoseLimitTarget = ComponentLimitTarget "morfine"
                                Rate = minMax
                            }
                            |> Some
                    }
                )
        )


    /// Returns limits with only the minimum br in the unit u.
    let minimumIn u br =
        { MinMax.empty with Min = br |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }


    /// Returns limits with only the maximum br in the unit u.
    let maximumIn u br =
        { MinMax.empty with Max = br |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }


    let mgPerML = Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter
    let mLPerHour = Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour


    /// The solved morphine infusion of 0,2 mg/mL with a maximum of 0,1 mg/mL.
    let tooConcentrated = lazy (1N / 10N |> maximumIn mgPerML |> withConcentrationLimits)


[<Tests>]
let warningTests =
    testList
        "PreparationProtocol.warningsOf"
        [
            for case in ProtocolCases.cases do
                test $"%s{case.Generic} with %s{case.DoseText} has no warnings" {
                    case
                    |> ProtocolCases.scenarioOf
                    |> WarningCases.warningsOf
                    |> Expect.equal "none" []
                }

            // The dose is 25,7 microg/kg/hour and the limits are 10 to 40; a step is 1,43 microg/kg/hour.
            for name, cmd, steps, expected in
                [
                    "at the maximum per kg", IncreaseOrderableDoseRate, 10, []
                    "above the maximum per kg", IncreaseOrderableDoseRate, 11, [ ProtocolWarning.DoseTooHigh ]
                    "at the minimum per kg", DecreaseOrderableDoseRate, 11, []
                    "below the minimum per kg", DecreaseOrderableDoseRate, 12, [ ProtocolWarning.DoseTooLow ]
                ] do
                test $"a dose %s{name}" {
                    let sc = solvedInfusion.Value |> WarningCases.stepRate cmd steps
                    sc.Order |> Order.isSolved |> Expect.isTrue "the order is solved"
                    sc |> WarningCases.warningsOf |> Expect.equal "the warnings" expected
                }

            test "a dose above the maximum for the whole patient" {
                ProtocolCases.cases
                |> List.find _.Dose.IsRate
                |> ProtocolCases.scenarioOf
                |> WarningCases.stepRate IncreaseOrderableDoseRate 1
                |> WarningCases.warningsOf
                |> Expect.equal "too high" [ ProtocolWarning.DoseTooHigh ]
            }

            test "the dose of the second substance of the product counts" {
                let items (sc: OrderScenario) = sc.Order.Orderable.Components.Head.Items
                let sc = solvedInfusion.Value
                let tooHigh = sc |> WarningCases.stepRate IncreaseOrderableDoseRate 11 |> items

                sc
                |> PreparationProtocol.warningsOf
                    { sc.Order.Orderable.Components.Head with Items = (sc |> items) @ tooHigh }
                |> Expect.equal "too high" [ ProtocolWarning.DoseTooHigh ]
            }

            for name, limits, expected in
                [
                    "above the maximum",
                    1N / 1000N |> WarningCases.maximumIn WarningCases.mLPerHour,
                    ProtocolWarning.DoseTooHigh

                    "below the minimum",
                    1000N |> WarningCases.minimumIn WarningCases.mLPerHour,
                    ProtocolWarning.DoseTooLow
                ] do
                test $"a dose of the product %s{name}" {
                    let sc = WarningCases.withProductRateLimits limits
                    sc.Order |> Order.isSolved |> Expect.isTrue "the order is solved"
                    sc |> WarningCases.warningsOf |> Expect.equal "the dose" [ expected ]
                }

            test "a concentration below the minimum of the solution rule" {
                let sc =
                    3N / 10N
                    |> WarningCases.minimumIn WarningCases.mgPerML
                    |> WarningCases.withConcentrationLimits

                sc.Order |> Order.isSolved |> Expect.isTrue "the order is solved"

                sc
                |> WarningCases.warningsOf
                |> Expect.equal "the concentration" [ ProtocolWarning.ConcentrationOutsideLimits ]
            }

            test "the concentration of the second substance of the product counts" {
                let items (sc: OrderScenario) = sc.Order.Orderable.Components.Head.Items
                let sc = solvedInfusion.Value

                sc
                |> PreparationProtocol.warningsOf
                    { sc.Order.Orderable.Components.Head with
                        Items = (sc |> items) @ (WarningCases.tooConcentrated.Value |> items)
                    }
                |> Expect.equal "the concentration" [ ProtocolWarning.ConcentrationOutsideLimits ]
            }

            for name, withNotice, expected in
                [
                    "not recalculated",
                    (fun (sc: OrderScenario) -> { sc with NotRecalculated = true }),
                    ProtocolWarning.NotRecalculated

                    "rules that no longer apply",
                    (fun (sc: OrderScenario) -> { sc with RulesNoLongerApply = true }),
                    ProtocolWarning.RulesNoLongerApply

                    "an order that fits only without the divisibility",
                    (fun (sc: OrderScenario) -> { sc with FitsOnlyWithoutDivisible = true }),
                    ProtocolWarning.NotPreparable
                ] do
                test $"only the notice of %s{name}" {
                    solvedInfusion.Value
                    |> withNotice
                    |> WarningCases.warningsOf
                    |> Expect.equal "the notice" [ expected ]
                }

            test "a concentration above the maximum of the solution rule" {
                WarningCases.tooConcentrated.Value.Order
                |> Order.isSolved
                |> Expect.isTrue "the order is solved"

                WarningCases.tooConcentrated.Value
                |> WarningCases.warningsOf
                |> Expect.equal "the concentration" [ ProtocolWarning.ConcentrationOutsideLimits ]
            }

            test "the notices of the scenario come after the dose and the concentration" {
                { (WarningCases.tooConcentrated.Value
                   |> WarningCases.stepRate IncreaseOrderableDoseRate 11) with
                    NotRecalculated = true
                    RulesNoLongerApply = true
                    FitsOnlyWithoutDivisible = true
                }
                |> WarningCases.warningsOf
                |> Expect.equal
                    "every warning"
                    [
                        ProtocolWarning.DoseTooHigh
                        ProtocolWarning.ConcentrationOutsideLimits
                        ProtocolWarning.NotRecalculated
                        ProtocolWarning.RulesNoLongerApply
                        ProtocolWarning.NotPreparable
                    ]
            }

            test "the warnings are on the preparation protocol" {
                match
                    [ solvedInfusion.Value |> WarningCases.stepRate IncreaseOrderableDoseRate 11 ]
                    |> ProtocolCases.create
                with
                | Ok [| doc |] -> doc.Warnings |> Expect.equal "the dose" [ ProtocolWarning.DoseTooHigh ]
                | other -> failtest $"expected one protocol, got %A{other}"
            }
        ]


[<Tests>]
let preparationPartsTests =
    let line = PreparationProtocol.PreparationPart.Line
    let step = PreparationProtocol.PreparationPart.Step

    testList
        "PreparationProtocol.preparationParts"
        [
            test "a text with the bullets inline gives the first line and a step for each bullet" {
                "WERK ASEPTISCH met achtergrond klasse D • Trek de morfine op. • Vul aan met glucose 10% • Meng."
                |> PreparationProtocol.preparationParts
                |> Expect.equal
                    "a line and three steps"
                    [
                        line "WERK ASEPTISCH met achtergrond klasse D"
                        step "Trek de morfine op."
                        step "Vul aan met glucose 10%"
                        step "Meng."
                    ]
            }

            test "a text with line breaks gives a line for each line before the first bullet" {
                "WERK ASEPTISCH\r\nLINE CLEARANCE? JA/NEE\n• Trek op\nin een spuit.\n• Meng"
                |> PreparationProtocol.preparationParts
                |> Expect.equal
                    "two lines and two steps"
                    [
                        line "WERK ASEPTISCH"
                        line "LINE CLEARANCE? JA/NEE"
                        step "Trek op in een spuit."
                        step "Meng"
                    ]
            }

            test "a text without bullets gives lines only" {
                "Trek op\nMeng"
                |> PreparationProtocol.preparationParts
                |> Expect.equal "lines" [ line "Trek op"; line "Meng" ]
            }

            test "an empty text gives nothing" {
                "" |> PreparationProtocol.preparationParts |> Expect.isEmpty "nothing"
            }
        ]


[<Tests>]
let syringesOfTests =
    let mLPerHour = Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour
    let rate r = r |> ValueUnit.singleWithUnit mLPerHour
    let volume v = v |> ValueUnit.singleWithUnit Units.Volume.milliLiter

    testList
        "PreparationProtocol.syringesOf"
        [
            test "0,5 mL/hour in 12 mL gives 1 syringe" {
                PreparationProtocol.syringesOf (rate (1N / 2N)) (volume 12N)
                |> Expect.equal "one" (Some 1)
            }

            test "2 mL/hour in 12 mL gives 4 syringes" {
                PreparationProtocol.syringesOf (rate 2N) (volume 12N)
                |> Expect.equal "four" (Some 4)
            }

            test "a rate just above 0,5 mL/hour in 12 mL gives 2 syringes" {
                PreparationProtocol.syringesOf (rate (501N / 1000N)) (volume 12N)
                |> Expect.equal "two" (Some 2)
            }

            test "a rate in mL/day is converted to mL/hour" {
                PreparationProtocol.syringesOf
                    (48N
                     |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Time.day))
                    (volume 12N)
                |> Expect.equal "four" (Some 4)
            }

            test "a rate of 0 gives at least 1 syringe" {
                PreparationProtocol.syringesOf (rate 0N) (volume 12N)
                |> Expect.equal "one" (Some 1)
            }

            test "a volume of 0 gives None" {
                PreparationProtocol.syringesOf (rate 2N) (volume 0N) |> Expect.isNone "none"
            }

            test "a rate with two values gives None" {
                PreparationProtocol.syringesOf ([| 1N; 2N |] |> ValueUnit.withUnit mLPerHour) (volume 12N)
                |> Expect.isNone "none"
            }
        ]


/// The parenteral solutions and the flushes of the parenteral overview example print of 17-9-2026, for a patient of
/// 2,5 kg.
module OverviewCases =

    open Informedica.GenCore.Lib.Ranges


    let mL = Units.Volume.milliLiter


    /// A solution given once a day in 20 to 24 hours at the rate in mL per hour, each component with its exact
    /// volume per day in mL.
    let solution name rate components =
        { Medication.template with
            Id = name
            Name = name
            Route = "INTRAVENEUS"
            OrderType = TimedOrder
            Adjust = (5N / 2N) |> ValueUnit.singleWithUnit Units.Weight.kiloGram |> Some
            Frequencies =
                1N
                |> ValueUnit.singleWithUnit (Units.Count.times |> ValueUnit.per Units.Time.day)
                |> Some
            Time =
                { MinMax.empty with
                    Min = 20N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                    Max = 24N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                }
            Dose =
                { DoseLimit.limit with
                    DoseLimitTarget = OrderableLimitTarget
                    AdjustUnit = None
                    Rate =
                        rate
                        |> ValueUnit.singleWithUnit (mL |> ValueUnit.per Units.Time.hour)
                        |> MinMax.createExact
                }
                |> Some
            DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
            Components =
                [
                    for cmp, volume in components do
                        { Medication.productComponent with
                            Name = cmp
                            Form = "vloeistof"
                            Quantities = 1N |> ValueUnit.singleWithUnit mL |> Some
                            Divisible = Some 100N
                            Dose =
                                { DoseLimit.limit with
                                    DoseLimitTarget = cmp |> ComponentLimitTarget
                                    Quantity = volume |> ValueUnit.singleWithUnit mL |> MinMax.createExact
                                }
                                |> Some
                        }
                ]
        }


    /// The scenario of a solution with its order calculated.
    let scenarioOf (med: Medication) =
        med
        |> calculatedOrder
        |> fun ord ->
            { Fixtures.scenario med.Name with
                Route = "INTRAVENEUS"
                Order = ord
            }


    /// TPN composition 2.
    let tpn =
        lazy
            ([
                "NaCl 3%", 4N
                "Kacetaat", 2N
                "Primene", 5N
                "Samenstelling B", 50N
                "glucose 10%", 234N
             ]
             |> solution "samenstelling 2" (123N / 10N)
             |> scenarioOf)


    let lipid =
        lazy
            ([ "SMOF 20% (incl vitintra)", 32N ]
             |> solution "SMOF 20%" (14N / 10N)
             |> scenarioOf)


    /// The arterial line: 12 mL at 0,5 mL/hour.
    let arterial =
        lazy
            ([ "NaCl 0,45% met heparine", 12N ]
             |> solution "arteriele lijn" (1N / 2N)
             |> scenarioOf)


    /// A flush of two components, 6 mL a day.
    let peripheral =
        lazy
            ([ "NaCl 0,9%", 5N; "heparine", 1N ]
             |> solution "perifere lijn" (3N / 10N)
             |> scenarioOf)


    /// A solution of 30 mL at 30 mL/hour.
    let glucose = [ "glucose 10%", 30N ] |> solution "glucose" 30N


    /// The solution of 30 mL given once a day without a rate.
    let withoutRate =
        lazy
            ({ glucose with
                OrderType = DiscontinuousOrder
                Time = MinMax.empty
                Dose = glucose.Dose |> Option.map (fun limit -> { limit with Rate = MinMax.empty })
             }
             |> scenarioOf)


    /// The solution of 30 mL at 30 mL/hour, given once.
    let givenOnce =
        lazy
            ({ glucose with
                OrderType = OnceTimedOrder
                Frequencies = None
                Time =
                    { MinMax.empty with
                        Min = (1N / 2N) |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                        Max = 2N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                    }
             }
             |> scenarioOf)


    let nutrition category (sc: Lazy<OrderScenario>) = OrderCategory.Nutrition category, sc.Value


    /// Makes the parenteral overview of the order plan with the scenarios, each in its category.
    let create scenarios =
        scenarios
        |> planOf
        |> ParenteralOverview.create
            ProtocolCases.productLabel
            ProtocolCases.printedAt
            ProtocolCases.identity
            ProtocolCases.bed
            1
            "Dr. Test"
            ProtocolCases.signedAt


[<Tests>]
let overviewTests =
    let nutrition = OverviewCases.nutrition

    testList
        "ParenteralOverview.create"
        [
            test "the example gives the volumes and the rates of the print" {
                match
                    [
                        nutrition NutritionCategory.ContinuousFlush OverviewCases.arterial
                        nutrition NutritionCategory.TPN OverviewCases.tpn
                        nutrition NutritionCategory.Lipid OverviewCases.lipid
                        for case in ProtocolCases.cases |> List.take 4 do
                            OrderCategory.Medication, ProtocolCases.scenarioOf case
                    ]
                    |> OverviewCases.create
                with
                | Ok doc ->
                    doc.Solutions
                    |> Expect.equal
                        "TPN at 12,3 mL/hour, 295 mL"
                        [
                            {
                                Name = "samenstelling 2"
                                Rate = 12.3m
                                Components =
                                    [
                                        {
                                            Name = "NaCl 3%"
                                            Volume = 4m
                                        }
                                        {
                                            Name = "Kacetaat"
                                            Volume = 2m
                                        }
                                        {
                                            Name = "Primene"
                                            Volume = 5m
                                        }
                                        {
                                            Name = "Samenstelling B"
                                            Volume = 50m
                                        }
                                        {
                                            Name = "glucose 10%"
                                            Volume = 234m
                                        }
                                    ]
                                Total = 295m
                                PerDay = 295m
                            }
                        ]

                    doc.Lipids
                    |> List.map (fun l -> l.Name, l.Rate, l.Total, l.PerDay)
                    |> Expect.equal "SMOF at 1,4 mL/hour, 32 mL" [ "SMOF 20%", 1.4m, 32m, 32m ]

                    doc.Medication
                    |> List.map (fun m -> m.Substance, m.ProductVolume, m.TotalVolume, m.Rate)
                    |> Expect.equal
                        "a syringe of each medication"
                        [
                            "alprostadil", 0.2m, 24m, 0.5m
                            "adrenaline", 3.6m, 12m, 0.5m
                            "milrinone", 1.1m, 12m, 0.5m
                            "morfine", 0.5m, 12m, 0.5m
                        ]

                    doc.TotalVolume
                    |> Expect.equal "295 + 32 + 4 x 24 x 0,5 mL, without the 12 mL of the flush" 375m

                    (doc.Identity, doc.PatientData, doc.Prescriber, doc.PrintedAt, doc.VersionNo, doc.SignedAt)
                    |> Expect.equal
                        "the patient and the version"
                        (ProtocolCases.identity,
                         PatientData.unknown,
                         "Dr. Test",
                         ProtocolCases.printedAt,
                         1,
                         ProtocolCases.signedAt)
                | Error e -> failtest $"expected a parenteral overview, got %A{e}"
            }

            test "every flush is on the parenteral overview, with the rate for a continuous flush only" {
                [
                    nutrition NutritionCategory.ContinuousFlush OverviewCases.arterial
                    nutrition NutritionCategory.DiscontinuousFlush OverviewCases.peripheral
                ]
                |> OverviewCases.create
                |> Result.map (fun doc -> doc.Flushes |> List.map (fun f -> f.Name, f.Rate, f.Volume), doc.TotalVolume)
                |> Expect.equal
                    "the flushes, and no fluid intake"
                    (Ok([ "NaCl 0,45% met heparine", Some 0.5m, 12m; "NaCl 0,9% + heparine", None, 6m ], 0m))
            }

            test "a continuous electrolyte and glucose order is a solution with 24 times its rate per day" {
                [ nutrition NutritionCategory.ElectrolyteGlucose solvedInfusion ]
                |> OverviewCases.create
                |> Result.map (fun doc -> doc.Solutions |> List.map (fun s -> s.Rate, s.PerDay), doc.TotalVolume)
                |> Expect.equal "1,8 mL/hour is 43,2 mL per day" (Ok([ 1.8m, 43.2m ], 43.2m))
            }

            test "a rate just above 1,3 mL/hour is rounded up to 1,4" {
                let sc =
                    lazy
                        ([ "glucose 10%", 30N ]
                         |> OverviewCases.solution "glucose" (1301N / 1000N)
                         |> OverviewCases.scenarioOf)

                [ nutrition NutritionCategory.ElectrolyteGlucose sc ]
                |> OverviewCases.create
                |> Result.map (_.Solutions >> List.map _.Rate)
                |> Expect.equal "rounded up" (Ok [ 1.4m ])
            }

            test "enteral orders and a discontinuous medication order are left out, also when they are not solved" {
                [
                    nutrition NutritionCategory.Lipid OverviewCases.lipid
                    nutrition NutritionCategory.EnteralFeeding Fixtures.infusion
                    nutrition NutritionCategory.EnteralSupplement Fixtures.infusion
                    OrderCategory.Medication, Fixtures.scenario "o-pcm"
                ]
                |> OverviewCases.create
                |> Result.map (fun doc ->
                    doc.Flushes, doc.Solutions, doc.Lipids |> List.map _.Name, doc.Medication, doc.TotalVolume
                )
                |> Expect.equal "the lipids only" (Ok([], [], [ "SMOF 20%" ], [], 32m))
            }

            for name, category, sc, missing in
                [
                    "a solution without a rate",
                    NutritionCategory.ElectrolyteGlucose,
                    OverviewCases.withoutRate,
                    DocumentValue.Rate
                    "a continuous flush without a rate",
                    NutritionCategory.ContinuousFlush,
                    OverviewCases.withoutRate,
                    DocumentValue.Rate
                    "a solution given once",
                    NutritionCategory.ElectrolyteGlucose,
                    OverviewCases.givenOnce,
                    DocumentValue.VolumePerDay
                ] do
                test $"%s{name} is refused" {
                    sc.Value.Order |> Order.isSolved |> Expect.isTrue "the order is solved"

                    [ nutrition category sc ]
                    |> OverviewCases.create
                    |> Expect.equal "the missing value" (Error(PharmacyDocumentError.MissingValue("glucose", missing)))
                }

            test "a plan with enteral feeding only is refused" {
                [ nutrition NutritionCategory.EnteralFeeding OverviewCases.tpn ]
                |> OverviewCases.create
                |> Expect.equal
                    "no orders"
                    (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.ParenteralOverview))
            }

            test "an incomplete order refuses the parenteral overview" {
                [
                    nutrition NutritionCategory.Lipid OverviewCases.lipid
                    OrderCategory.Medication, Fixtures.infusion.Value
                ]
                |> OverviewCases.create
                |> Expect.equal
                    "the incomplete order"
                    (Error(PharmacyDocumentError.IncompleteOrders [| Fixtures.infusion.Value.Name |]))
            }
        ]


/// Solution rules with quantities per kg, and the texts of the rows of a form.
module PicuCases =

    open Informedica.GenCore.Lib.Ranges


    let perKg = Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram

    let range u min max : MinMax =
        let limit = Option.map (ValueUnit.singleWithUnit u >> Limit.inclusive)
        { MinMax.empty with
            Min = limit min
            Max = limit max
        }

    let limit name min max =
        { SolutionRule.DilutionLimit.create (DilutionTarget.Component name) with QuantityAdjust = range perKg min max }

    /// A solution rule of the generic for the day. The limits of the diluent are on every diluent, as the rules are read.
    let rule generic day diluents (min, max) limits : SolutionRule =
        {
            Id = HashId.empty
            DataId = RuleDataId.empty
            SourceText = ""
            Generic = generic
            Form = None
            Route = "INTRAVENEUS"
            Indication = None
            GPKs = [||]
            HPKs = [||]
            DoseType = DoseType.Timed day
            PatientCategory = PatientCategory.empty
            Dose = MinMax.empty
            AdjustUnit = Some Units.Weight.kiloGram
            Diluents = diluents |> List.map (fun d -> Product.create d "" "" [||]) |> List.toArray
            SolutionLimit = SolutionRule.SolutionLimit.empty
            DilutionLimits =
                [|
                    yield! limits
                    for d in diluents do
                        limit d (Some min) (Some max)
                |]
            ShelfLife = None
            StorageCondition = ""
            MinPh = None
            MaxPh = None
            SameLine = [||]
            NotSameLine = [||]
            Notes = ""
            PrepText = ""
            AdminText = ""
        }

    /// The solution rules of Samenstelling C for a patient of 10 to 16 kg.
    let rulesC =
        let limits nacl kcl protein =
            let limit name (min, max) = limit name (Some min) (Some max)
            [ limit "NaCl 3%" nacl; limit "KCl 7,4%" kcl; limit "Samenstelling C" protein ]

        let normal = 27N / 5N, 33N / 5N
        let kcl = 27N / 20N, 33N / 20N

        [|
            limits (5N, 7N) (1N, 3N) (9N, 11N)
            |> rule "Samenstelling C" "dag 1" [ "gluc 10%"; "gluc 5%" ] (65N, 80N)
            limits normal kcl (18N, 22N)
            |> rule "Samenstelling C" "dag 2" [ "gluc 20%"; "gluc 10%" ] (50N, 65N)
            limits normal kcl (45N / 2N, 55N / 2N)
            |> rule "Samenstelling C" "dag 3" [ "gluc 30%"; "gluc 10%" ] (36N, 44N)
        |]

    let texts (part: PicuTpn.PicuPartTemplate) =
        part.Rows
        |> List.map (fun r ->
            r.Label |> Option.defaultValue (r.Names |> String.concat ", "),
            [ r.Advice.Day1; r.Advice.Day2; r.Advice.Day3 ]
        )

    let none = [ ""; ""; "" ]


[<Tests>]
let picuFormTests =
    let forms =
        [
            PicuTpn.PicuForm.Baxa1
            PicuTpn.PicuForm.Baxa2
            PicuTpn.PicuForm.Baxa3
            PicuTpn.PicuForm.Baxa4
            PicuTpn.PicuForm.Adult
        ]

    testList
        "the PICU forms"
        [
            testList
                "the form follows the protein solution"
                [
                    for name, form in
                        [
                            "NICU mix", PicuTpn.PicuForm.Baxa1
                            "Samenstelling B", PicuTpn.PicuForm.Baxa1
                            "Samenstelling C", PicuTpn.PicuForm.Baxa2
                            "Samenstelling D", PicuTpn.PicuForm.Baxa3
                            "Samenstelling E", PicuTpn.PicuForm.Baxa4
                            "Nutriflex 70/240", PicuTpn.PicuForm.Adult
                            "samenstelling c", PicuTpn.PicuForm.Baxa2
                        ] do
                        test name { name |> PicuTpn.formOfProtein |> Expect.equal "form" (Some form) }

                    test "glucose is not a protein solution" {
                        "gluc 10%" |> PicuTpn.formOfProtein |> Expect.isNone "no form"
                    }
                ]

            testList
                "the form follows the weight"
                [
                    for kg, form in
                        [
                            1.5m, PicuTpn.PicuForm.Baxa1
                            6.9m, PicuTpn.PicuForm.Baxa1
                            7m, PicuTpn.PicuForm.Baxa2
                            15.9m, PicuTpn.PicuForm.Baxa2
                            16m, PicuTpn.PicuForm.Baxa3
                            30.9m, PicuTpn.PicuForm.Baxa3
                            31m, PicuTpn.PicuForm.Baxa4
                            50m, PicuTpn.PicuForm.Baxa4
                            50.1m, PicuTpn.PicuForm.Adult
                        ] do
                        test $"%M{kg} kg" { kg |> PicuTpn.formOfWeight |> Expect.equal "form" form }
                ]

            test "each form has its title" {
                forms
                |> List.map PicuTpn.title
                |> Expect.equal
                    "titles"
                    [
                        "Patienten 2-6 kg: BAXA 1"
                        "Patienten 7-15 kg: BAXA 2"
                        "Patienten 16-30 kg: BAXA 3"
                        "Patienten 31-50 kg: BAXA 4"
                        "Patienten > 50 kg Volwassen schema"
                    ]
            }

            test "each form has its fixed rows, with the names of the components they print, and its spare rows" {
                let rowsOf (part: PicuTpn.PicuPartTemplate) =
                    part.Rows |> List.map (fun r -> r.Label, r.Names), part.Spare

                let nacl = Some "NaCl 3% (0,5 mmol/ml)", [ "NaCl 3%" ]
                let kcl = Some "KCl 7,4 % (1 mmol/ml)", [ "KCl 7,4%" ]
                let peditrace = Some "Peditrace", [ "Peditrace" ]
                let glucose = Some "glucose 10%", [ "gluc 10%" ]

                forms
                |> List.map (fun form -> PicuTpn.nutritionTemplate form [||] |> List.map rowsOf)
                |> Expect.equal
                    "block A"
                    [
                        [ ([ nacl; kcl; (None, [ "NICU mix"; "Samenstelling B" ]) ], 2) ]
                        [ ([ nacl; kcl; (None, [ "Samenstelling C" ]) ], 2) ]
                        [ ([ nacl; kcl; (None, [ "Samenstelling D" ]); peditrace ], 2) ]
                        [ ([ nacl; kcl; (None, [ "Samenstelling E" ]); peditrace ], 2) ]
                        [
                            ([ (Some "Nutriflex 70/240 speciaal", [ "Nutriflex 70/240" ]) ], 1)
                            ([ peditrace; glucose ], 1)
                        ]
                    ]

                let lipid =
                    None,
                    [
                        "Intralipid 20%"
                        "Intralipid 20% (incl vitintra)"
                        "SMOF 20%"
                        "SMOF 20% (incl vitintra)"
                    ]

                let vitintra = Some "Vitintra Infant", [ "Vitintra Infant" ]
                let soluvit = Some "Soluvit N", [ "Soluvit"; "Soluvit N" ]

                forms
                |> List.map (fun form -> PicuTpn.lipidTemplate form [||] |> rowsOf)
                |> Expect.equal
                    "block B, without Soluvit on BAXA 1"
                    (([ lipid; vitintra ], 0) :: List.replicate 4 ([ lipid; vitintra; soluvit ], 0))

                PicuTpn.electrolyteTemplate
                |> rowsOf
                |> Expect.equal
                    "block C"
                    ([
                        nacl
                        Some "KCl  (7,4%) (1 mmol/ml)", [ "KCl 7,4%" ]
                        Some "CaCl2 3,3% (0,225 mmol/ml)", [ "CaCl2 3,3%" ]
                        Some "MgCl2 10% (0,5 mmol/ml)", [ "MgCl2 10%" ]
                        glucose
                     ],
                     1)
            }
        ]


[<Tests>]
let picuAdviceTests =
    testList
        "the advice of the PICU TPN letter"
        [
            testList
                "rangeText"
                [
                    for name, min, max, expected in
                        [
                            "10% below to 10% above a value gives the value", Some 9N, Some 11N, "10 ml"
                            "a value with a decimal has a decimal comma", Some(27N / 20N), Some(33N / 20N), "1,5 ml"
                            "a wider range gives the range", Some 65N, Some 80N, "65 - 80 ml"
                            "a minimum equal to the maximum gives the value", Some 5N, Some 5N, "5 ml"
                            "a maximum alone", None, Some 1N, "max 1 ml"
                            "a minimum alone", Some 2N, None, "min 2 ml"
                            "an empty range gives an empty text", None, None, ""
                        ] do
                        test name {
                            PicuCases.range PicuCases.perKg min max
                            |> PicuTpn.rangeText PicuCases.perKg
                            |> Expect.equal "text" expected
                        }

                    test "a value in L/kg is written in ml" {
                        PicuCases.range
                            (Units.Volume.liter |> ValueUnit.per Units.Weight.kiloGram)
                            (Some(9N / 1000N))
                            (Some(11N / 1000N))
                        |> PicuTpn.rangeText PicuCases.perKg
                        |> Expect.equal "text" "10 ml"
                    }
                ]

            test "a limit per kg and a limit without the weight are written together" {
                { PicuCases.limit "Peditrace" None (Some 1N) with
                    Quantity = PicuCases.range Units.Volume.milliLiter None (Some 15N)
                }
                |> PicuTpn.limitText
                |> Expect.equal "text" "max 1 ml/kg; max 15 ml"
            }

            test "a limit without the weight is written alone" {
                { PicuCases.limit "Peditrace" None None with
                    Quantity = PicuCases.range Units.Volume.milliLiter (Some 15N) (Some 15N)
                }
                |> PicuTpn.limitText
                |> Expect.equal "text" "15 ml"
            }

            test "the rules of day 1 and 3 are found by the dose text" {
                let rules =
                    [ "dag 1"; "dag 10"; "Dag 3"; "dag 3 en verder"; "" ]
                    |> List.map (fun day -> PicuCases.rule "a" day [] (1N, 1N) [])
                    |> List.toArray

                let textsOf day =
                    rules |> PicuTpn.rulesOfDay day |> Array.map (_.DoseType >> DoseType.getText)

                textsOf 1 |> Expect.equal "day 1" [| "dag 1" |]
                textsOf 2 |> Expect.equal "day 2" [||]
                textsOf 3 |> Expect.equal "day 3" [| "Dag 3"; "dag 3 en verder" |]
            }

            test "block A of BAXA 2 has the values and the glucose of each day from the solution rules" {
                PicuCases.rulesC
                |> PicuTpn.nutritionTemplate PicuTpn.PicuForm.Baxa2
                |> List.map (fun part -> PicuCases.texts part, part.Spare)
                |> Expect.equal
                    "the rows"
                    [
                        ([
                            "NaCl 3% (0,5 mmol/ml)", [ "5 - 7 ml/kg"; "6 ml/kg"; "6 ml/kg" ]
                            "KCl 7,4 % (1 mmol/ml)", [ "1 - 3 ml/kg"; "1,5 ml/kg"; "1,5 ml/kg" ]
                            "Samenstelling C", [ "10 ml/kg"; "20 ml/kg"; "25 ml/kg" ]
                            "glucose 10%", [ "65 - 80 ml/kg"; ""; "" ]
                            "glucose 20%", [ ""; "50 - 65 ml/kg"; "" ]
                            "glucose 30%", [ ""; ""; "40 ml/kg" ]
                         ],
                         2)
                    ]
            }

            test "days with the same glucose share a row" {
                [| "dag 1"; "dag 2" |]
                |> Array.map (fun day -> PicuCases.rule "a" day [ "gluc 10%" ] (9N, 11N) [])
                |> PicuTpn.glucoseRows
                |> List.map (fun r -> r.Names, r.Advice.Day1, r.Advice.Day2, r.Advice.Day3)
                |> Expect.equal "a single row" [ ([ "gluc 10%" ], "10 ml/kg", "10 ml/kg", "") ]
            }

            test "the rules of another protein solution give no advice and no glucose rows" {
                PicuCases.rulesC
                |> PicuTpn.nutritionTemplate PicuTpn.PicuForm.Baxa3
                |> List.map PicuCases.texts
                |> Expect.equal
                    "the rows without advice"
                    [
                        [
                            "NaCl 3% (0,5 mmol/ml)", PicuCases.none
                            "KCl 7,4 % (1 mmol/ml)", PicuCases.none
                            "Samenstelling D", PicuCases.none
                            "Peditrace", PicuCases.none
                        ]
                    ]
            }

            test "the adult form has two parts, without advice when there are no solution rules" {
                [||]
                |> PicuTpn.nutritionTemplate PicuTpn.PicuForm.Adult
                |> List.map (fun part -> PicuCases.texts part, part.Spare)
                |> Expect.equal
                    "the parts"
                    [
                        ([ ("Nutriflex 70/240 speciaal", PicuCases.none) ], 1)
                        ([ "Peditrace", PicuCases.none; "glucose 10%", PicuCases.none ], 1)
                    ]
            }

            test "the adult form takes the advice of its fixed rows from the solution rule of Nutriflex" {
                [|
                    PicuCases.rule
                        "Nutriflex 70/240"
                        "dag 1"
                        [ "gluc 10%" ]
                        (9N, 11N)
                        [
                            PicuCases.limit "Nutriflex 70/240" (Some 18N) (Some 22N)
                            PicuCases.limit "Peditrace" None (Some 1N)
                        ]
                |]
                |> PicuTpn.nutritionTemplate PicuTpn.PicuForm.Adult
                |> List.map PicuCases.texts
                |> Expect.equal
                    "the advice for day 1"
                    [
                        [ ("Nutriflex 70/240 speciaal", [ "20 ml/kg"; ""; "" ]) ]
                        [
                            "Peditrace", [ "max 1 ml/kg"; ""; "" ]
                            "glucose 10%", [ "10 ml/kg"; ""; "" ]
                        ]
                    ]
            }

            test "block B takes the advice from the solution rule of the lipid" {
                [|
                    PicuCases.rule "SMOF 20%" "dag 1" [] (1N, 1N) [ PicuCases.limit "SMOF 20%" (Some 5N) (Some 5N) ]
                |]
                |> PicuTpn.lipidTemplate PicuTpn.PicuForm.Baxa1
                |> _.Rows
                |> List.map _.Advice.Day1
                |> Expect.equal "the lipid and the vitamins" [ "5 ml/kg"; "" ]
            }
        ]


/// The orders of the PICU TPN letter example of 17-9-2026.
module LetterCases =

    let nutrition category rate components =
        OrderCategory.Nutrition category,
        components
        |> OverviewCases.solution "oplossing" rate
        |> OverviewCases.scenarioOf


    /// 1200 mL at 50 mL/hour.
    let tpn =
        lazy
            ([ "NaCl 3%", 60N; "KCl 7,4%", 20N; "Samenstelling C", 100N; "gluc 10%", 1020N ]
             |> nutrition NutritionCategory.TPN 50N)


    /// 70 mL at 3 mL/hour.
    let lipids =
        lazy
            ([ "Intralipid 20%", 50N; "Vitintra Infant", 10N; "Soluvit", 10N ]
             |> nutrition NutritionCategory.Lipid 3N)


    /// 60 mL at 2,5 mL/hour.
    let electrolytes =
        lazy
            ([ "CaCl2 3,3%", 5N; "MgCl2 10%", 5N; "gluc 10%", 50N ]
             |> nutrition NutritionCategory.ElectrolyteGlucose (5N / 2N))


    /// Makes the letter for the patient data, with the solution rules of Samenstelling C.
    let createFor data scenarios =
        { planOf scenarios with PatientData = data }
        |> PicuTpn.create
            PicuCases.rulesC
            ProtocolCases.printedAt
            ProtocolCases.identity
            ProtocolCases.bed
            1
            "Dr. Test"
            ProtocolCases.signedAt


    let ofWeight kg = PatientData.unknown |> SamplePatients.withWeightInKg kg


    /// Makes the letter for a patient of 10 kg. Fails the test when the letter is refused.
    let create scenarios =
        scenarios
        |> createFor (ofWeight 10m)
        |> Result.defaultWith (fun e -> failtest $"no letter: %A{e}")


    /// The rate, the rows with a volume and the total of a part.
    let printed (part: PicuTpn.PicuPart) =
        part.Rate,
        part.Rows
        |> List.filter (fun row -> row.Volume > 0m)
        |> List.map (fun row -> row.Label, row.Volume),
        part.Total


[<Tests>]
let picuLetterTests =
    testList
        "PicuTpn.create"
        [
            test "a TPN with Samenstelling C gives BAXA 2 with the volumes, the rates and the totals of the orders" {
                let doc =
                    [
                        LetterCases.tpn.Value
                        LetterCases.lipids.Value
                        LetterCases.electrolytes.Value
                        OrderCategory.Medication, solvedInfusion.Value
                        OverviewCases.nutrition NutritionCategory.ContinuousFlush OverviewCases.arterial
                        OverviewCases.nutrition NutritionCategory.DiscontinuousFlush OverviewCases.peripheral
                    ]
                    |> LetterCases.create

                doc.Form |> Expect.equal "BAXA 2" PicuTpn.PicuForm.Baxa2

                doc.Nutrition
                |> List.map LetterCases.printed
                |> Expect.equal
                    "block A"
                    [
                        (Some 50m,
                         [
                             "NaCl 3% (0,5 mmol/ml)", 60m
                             "KCl 7,4 % (1 mmol/ml)", 20m
                             "Samenstelling C", 100m
                             "glucose 10%", 1020m
                         ],
                         1200m)
                    ]

                doc.Lipids
                |> List.map LetterCases.printed
                |> Expect.equal
                    "block B"
                    [
                        (Some 3m, [ "Intralipid 20%", 50m; "Vitintra Infant", 10m; "Soluvit N", 10m ], 70m)
                    ]

                doc.Electrolytes
                |> List.map LetterCases.printed
                |> Expect.equal
                    "block C"
                    [
                        (Some 2.5m,
                         [
                             "CaCl2 3,3% (0,225 mmol/ml)", 5m
                             "MgCl2 10% (0,5 mmol/ml)", 5m
                             "glucose 10%", 50m
                         ],
                         60m)
                    ]

                (doc.TotalVolume, doc |> PicuTpn.volumePerKg)
                |> Expect.equal "1200 + 70 + 60 mL without the medication and the flushes, for 10 kg" (1330m, Some 133m)

                (doc.Identity, doc.PatientData, doc.Prescriber, doc.PrintedAt, doc.VersionNo, doc.SignedAt)
                |> Expect.equal
                    "the patient and the version"
                    (ProtocolCases.identity,
                     LetterCases.ofWeight 10m,
                     "Dr. Test",
                     ProtocolCases.printedAt,
                     1,
                     ProtocolCases.signedAt)
            }

            test "the rows have the advice of the solution rules, also a row without a component" {
                let doc = [ LetterCases.tpn.Value ] |> LetterCases.create

                doc.Nutrition
                |> List.collect _.Rows
                |> List.map (fun row -> row.Label, row.Advice.Day1, row.Advice.Day2, row.Advice.Day3, row.Volume)
                |> Expect.equal
                    "the fixed rows, the glucose rows and two empty rows"
                    [
                        "NaCl 3% (0,5 mmol/ml)", "5 - 7 ml/kg", "6 ml/kg", "6 ml/kg", 60m
                        "KCl 7,4 % (1 mmol/ml)", "1 - 3 ml/kg", "1,5 ml/kg", "1,5 ml/kg", 20m
                        "Samenstelling C", "10 ml/kg", "20 ml/kg", "25 ml/kg", 100m
                        "glucose 10%", "65 - 80 ml/kg", "", "", 1020m
                        "glucose 20%", "", "50 - 65 ml/kg", "", 0m
                        "glucose 30%", "", "", "40 ml/kg", 0m
                        "", "", "", "", 0m
                        "", "", "", "", 0m
                    ]
            }

            test "a block without an order has the fixed rows without a volume and without a rate" {
                let doc = [ LetterCases.tpn.Value ] |> LetterCases.create

                (doc.Lipids @ doc.Electrolytes |> List.map LetterCases.printed, doc.Lipids.Head.Rows |> List.map _.Label)
                |> Expect.equal
                    "no volumes; the row of the lipid has the name of the first lipid"
                    ([ None, [], 0m; None, [], 0m ], [ "Intralipid 20%"; "Vitintra Infant"; "Soluvit N" ])
            }

            test "each of two orders in a block has its own part" {
                let glucose =
                    [ ("gluc 10%", 120N) ]
                    |> LetterCases.nutrition NutritionCategory.ElectrolyteGlucose 5N

                [ LetterCases.electrolytes.Value; glucose ]
                |> LetterCases.create
                |> fun doc -> doc.Electrolytes |> List.map LetterCases.printed
                |> Expect.equal
                    "two parts, each with its own rate and total"
                    [
                        (Some 2.5m,
                         [
                             "CaCl2 3,3% (0,225 mmol/ml)", 5m
                             "MgCl2 10% (0,5 mmol/ml)", 5m
                             "glucose 10%", 50m
                         ],
                         60m)
                        (Some 5m, [ ("glucose 10%", 120m) ], 120m)
                    ]
            }

            test "a component without a fixed row takes a spare row, and gets a new row when the spare rows are full" {
                let spareRows components =
                    components
                    |> LetterCases.nutrition NutritionCategory.TPN 50N
                    |> List.singleton
                    |> LetterCases.create
                    |> _.Nutrition
                    |> List.collect _.Rows
                    |> List.skip 6
                    |> List.map (fun row -> row.Label, row.Volume)

                [ "gluc 15%", 200N; "Samenstelling C", 1000N ]
                |> spareRows
                |> Expect.equal "a spare row and an empty row" [ "gluc 15%", 200m; "", 0m ]

                [ "water", 100N; "Samenstelling C", 1000N; "gluc 15%", 50N; "Peditrace", 10N ]
                |> spareRows
                |> Expect.equal "three rows" [ "water", 100m; "gluc 15%", 50m; "Peditrace", 10m ]
            }

            test "a TPN without a protein solution is in block C" {
                let doc =
                    [
                        [ "NaCl 3%", 60N; "KCl 7,4%", 20N; "gluc 10%", 1020N ]
                        |> LetterCases.nutrition NutritionCategory.TPN 50N
                    ]
                    |> LetterCases.create

                (doc.Form,
                 doc.Nutrition |> List.map LetterCases.printed,
                 doc.Electrolytes |> List.map LetterCases.printed)
                |> Expect.equal
                    "the form for 10 kg, block A empty"
                    (PicuTpn.PicuForm.Baxa2,
                     [ (None, [], 0m) ],
                     [
                         (Some 50m,
                          [
                              "NaCl 3% (0,5 mmol/ml)", 60m
                              "KCl  (7,4%) (1 mmol/ml)", 20m
                              "glucose 10%", 1020m
                          ],
                          1100m)
                     ])
            }

            test "Nutriflex gives the adult form with two parts, both with the rate, and NaCl in the first part only" {
                let doc =
                    [
                        [
                            "Nutriflex 70/240", 1000N
                            "Peditrace", 15N
                            "gluc 10%", 100N
                            "NaCl 3%", 20N
                        ]
                        |> LetterCases.nutrition NutritionCategory.TPN 50N
                    ]
                    |> LetterCases.create

                (doc.Form, doc.Nutrition |> List.map LetterCases.printed)
                |> Expect.equal
                    "Nutriflex, then Peditrace and glucose; the form follows from Nutriflex, not from 10 kg"
                    (PicuTpn.PicuForm.Adult,
                     [
                         Some 50m, [ "Nutriflex 70/240 speciaal", 1000m; "NaCl 3%", 20m ], 1020m
                         Some 50m, [ "Peditrace", 15m; "glucose 10%", 100m ], 115m
                     ])
            }

            test "a patient without a weight is refused without a protein solution only" {
                let formFor scenarios = scenarios |> LetterCases.createFor PatientData.unknown

                [ LetterCases.lipids.Value ]
                |> formFor
                |> Expect.equal "no weight" (Error PharmacyDocumentError.NoWeight)

                [ LetterCases.tpn.Value ]
                |> formFor
                |> Result.map (fun doc -> doc.Form, doc |> PicuTpn.volumePerKg)
                |> Expect.equal "the form of the protein solution" (Ok(PicuTpn.PicuForm.Baxa2, None))
            }

            test "the fluid intake has the volume per day of a continuous order, not the volume of the syringe" {
                [ OverviewCases.nutrition NutritionCategory.ElectrolyteGlucose solvedInfusion ]
                |> LetterCases.createFor (LetterCases.ofWeight 9.6m)
                |> Result.map (fun doc ->
                    doc.Electrolytes |> List.map (fun part -> part.Rate, part.Total),
                    doc.TotalVolume,
                    doc |> PicuTpn.volumePerKg
                )
                |> Expect.equal
                    "50 mL at 1,8 mL/hour is 43,2 mL per day; 4,5 mL/kg is rounded up"
                    (Ok([ (Some 1.8m, 50m) ], 43.2m, Some 5m))
            }

            test "a plan with medication and enteral feeding only is refused" {
                [
                    OrderCategory.Medication, solvedInfusion.Value
                    OrderCategory.Nutrition NutritionCategory.EnteralFeeding, solvedInfusion.Value
                ]
                |> LetterCases.createFor (LetterCases.ofWeight 10m)
                |> Expect.equal "no TPN" (Error(PharmacyDocumentError.NoOrders PharmacyDocumentKind.Tpn))
            }

            test "a lipid order that is not solved refuses the letter" {
                [
                    LetterCases.tpn.Value
                    OrderCategory.Nutrition NutritionCategory.Lipid, Fixtures.infusion.Value
                ]
                |> LetterCases.createFor (LetterCases.ofWeight 10m)
                |> Expect.equal
                    "the generic of the order"
                    (Error(PharmacyDocumentError.IncompleteOrders [| Fixtures.infusion.Value.Name |]))
            }
        ]
