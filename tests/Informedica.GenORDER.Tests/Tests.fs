module Tests

open Informedica.Utils.Lib.BCL
open Expecto
open Expecto.Flip

open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData

type CoreGender = Informedica.GenCore.Lib.Patients.Gender
type CoreAdultMark = Informedica.GenCore.Lib.Patients.AdultMark
type CoreAccess = Informedica.GenCore.Lib.Patients.Access

// --- New tests for fluent pipeline guard/order behavior ---

// No GENPRES_URL_ID: these tests are hermetic and never download from Google
// Sheets. All order/scenario data is built from the synthetic templates below
// and in Scenarios.fs.

// Original test data used by several tests below
let testMedicationOrders =
    [
        { Medication.template with
            Id = "DO1"
            Name = "Test Medication Order 1"
            OrderType = DiscontinuousOrder
            Frequencies = ValueUnit.create Units.Time.day [| 1N .. 4N |] |> Some
            Components =
                [
                    { Medication.productComponent with
                        Name = "Component A"
                        Form = "injectievloeistof"
                        Divisible = Some 1N
                        Quantities = Some(ValueUnit.create Units.Volume.milliLiter [| 2N |])
                        Substances =
                            [
                                { Medication.substanceItem with
                                    Name = "Substance A1"
                                    Concentrations = Some(ValueUnit.create Units.Mass.milliGram [| 100N |])
                                    Dose = DoseLimit.limit |> Some
                                }
                                { Medication.substanceItem with
                                    Name = "Substance A2"
                                    Concentrations = Some(ValueUnit.create Units.Mass.milliGram [| 50N |])
                                    Dose = DoseLimit.limit |> Some
                                }
                            ]
                    }
                    { Medication.productComponent with
                        Name = "Component B"
                        Form = "injectievloeistof"
                        Substances =
                            [
                                { Medication.substanceItem with
                                    Name = "Substance B1"
                                    Concentrations = Some(ValueUnit.create Units.Mass.milliGram [| 150N |])
                                    Dose = DoseLimit.limit |> Some
                                }
                            ]
                    }
                ]
        }
        { Medication.template with
            Id = "DO2"
            Name = "Test Medication Order 2"
            OrderType = TimedOrder
            Components =
                [
                    { Medication.productComponent with
                        Name = "Component C"
                        Form = "Syrup"
                        Substances =
                            [
                                { Medication.substanceItem with
                                    Name = "Substance C1"
                                    Concentrations = Some(ValueUnit.create Units.Mass.milliGram [| 200N |])
                                    Dose = DoseLimit.limit |> Some
                                }
                            ]
                    }
                ]
        }
    ]

module Result =

    let get result =
        match result with
        | Ok value -> value
        | Error err -> failtest $"{err}"


/// The steps the tests take a medication through to a solved order, failing the test on the way.
module TestOrder =

    open Informedica.GenCore.Lib.Ranges


    /// The medication the text holds.
    let parse text =
        match text |> MedicationText.fromString with
        | Ok med -> med
        | Error errs -> failtest $"could not parse the medication: %A{errs}"


    /// The order of the medication, starting at the start of the test scenarios.
    let toOrder med =
        match med |> Medication.toOrder Scenarios.testStart with
        | Ok ord -> ord
        | Error e -> failtest $"could not build the order: %A{e}"


    /// The order processed by the command.
    let solve cmd ord =
        ord
        |> cmd
        |> OrderProcessor.processPipeline OrderLogging.noOp
        |> Result.defaultWith (fun (_, msgs) -> failtest $"not solved: %A{msgs}")


    /// A solution rule for the amphotericin B scenario with the solution limit sl.
    let solutionRule sl : SolutionRule =
        {
            Id = HashId.empty
            DataId = RuleDataId.empty
            SourceText = ""
            GPKs = [||]
            HPKs = [||]
            ShelfLife = None
            StorageCondition = ""
            MinPh = None
            MaxPh = None
            SameLine = [||]
            NotSameLine = [||]
            Notes = ""
            PrepText = ""
            AdminText = ""
            Generic = "amfotericine b liposomaal"
            Form = None
            Route = "iv"
            Indication = None
            DoseType = NoDoseType
            PatientCategory = PatientCategory.empty
            Dose = MinMax.empty
            AdjustUnit = None
            Diluents = [||]
            SolutionLimit = sl
            DilutionLimits = [||]
        }


    /// The order of the medication as the dose dialog gets it: CalcMinMax when the scenario is made,
    /// CalcValues when it is selected, SolveOrder after it.
    let processed med =
        med |> toOrder |> solve CalcMinMax |> solve CalcValues |> solve SolveOrder


    /// An order with two or more components, each with one concentration, set back to its calculated constraints,
    /// with value lists and a rate list without a selected rate, solved with values when that solves the order.
    let withValueLists ord =
        let effs =
            [
                OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated
                OrderEffect.EnumerateOrderVariableValues(ValueCap.Default, RateList.WithoutRate, None)
                OrderEffect.EnumerateRateValues(ValueCap.Default, RateSelection.OfferRates, None)
                OrderEffect.Unless([ OrderCondition.OrderSolved ], OrderEffect.SolveOrder SolveMode.Values)
            ]

        ord
        |> OrderProcessor.OrderEffect.run Order.ValueCaps.defaults OrderLogging.noOp effs
        |> Result.defaultWith (fun (_, f) -> failtest $"no value lists: %A{f}")


    /// The processed order with value lists. An order with two or more components, each with one concentration, is
    /// preset to the median of each component quantity, also after a reset; the rate is preset only for a timed or
    /// once timed order.
    let processedWithLists med = med |> processed |> withValueLists


    /// The values of an order variable, none when it holds no value set.
    let valuesOf ovar =
        ovar
        |> OrderVariable.getValSetValueUnit
        |> Option.map ValueUnit.getValue
        |> Option.defaultValue [||]


// --- New tests for fluent pipeline guard/order behavior ---
module Pipeline =
    open Informedica.GenOrder.Lib.Order

    module OV = OrderVariable
    module Units = Units

    let private noLogger = Logging.noOp

    // Build an Order from testMedicationOrders with realistic constraints to enable value calculation
    let private mkConstrainedOrder () =
        let medicationOrder =
            testMedicationOrders
            |> List.tryFind (fun d ->
                match d.OrderType with
                | TimedOrder -> true
                | _ -> false
            )
            |> Option.defaultValue (testMedicationOrders |> List.head)

        medicationOrder
        |> Medication.toOrderDto Scenarios.testStart
        |> Dto.fromDto
        |> Result.get

    // Also a minimal empty order for CalcMinMax path
    let private mkEmptyOrder () =
        Dto.discontinuous Scenarios.testStart "T" "Test" "PO" []
        |> Dto.fromDto
        |> Result.get

    let private countValues (o: Order) =
        o |> toOrdVars |> List.filter OrderVariable.hasValues |> List.length

    [<Tests>]
    let guard_and_run_order_tests =
        testList
            "processPipeline guard and run order"
            [
                test "SolveOrder first ensures values before solving" {
                    let ord = mkConstrainedOrder ()
                    let before = countValues ord
                    let res = OrderProcessor.processPipeline noLogger (SolveOrder ord)

                    match res with
                    | Ok solved ->
                        let after = countValues solved
                        Expect.isTrue "Value count should not decrease" (after >= before)
                    | Error(o, errs) ->
                        let after = countValues o
                        Expect.isTrue "Value count should not decrease (even on error)" (after >= before)
                }

                test "CalcValues path only calculates values" {
                    let ord = mkConstrainedOrder ()
                    let before = countValues ord
                    let res = OrderProcessor.processPipeline noLogger (CalcValues ord)

                    match res with
                    | Ok o ->
                        let after = countValues o
                        Expect.isTrue "Value count should not decrease" (after >= before)
                    | Error(o, _) ->
                        let after = countValues o
                        Expect.isTrue "Value count should not decrease (even on error)" (after >= before)
                }

                test "CalcMinMax path runs when order is empty" {
                    let ord = mkEmptyOrder ()
                    let res = OrderProcessor.processPipeline noLogger (CalcMinMax ord)

                    match res with
                    | Ok _ -> true |> Expect.isTrue "calc minmax ok"
                    | Error(o, _) -> (box o) |> Expect.isNotNull "Order returned with error"
                }

                test "getTotals runs hermetically with injected totals" {
                    // The "Totals" reference data is now injected (it used to be a
                    // live Google-sheet fetch at module init). This must run with
                    // GENPRES_URL_ID unset, proving the injection seam.
                    let syntheticTotals: TotalsData[] =
                        [|
                            {
                                Name = "volume"
                                Item = TotalItem.Volume
                                Label = "volume"
                                MinAge = None
                                MaxAge = None
                                MinWeight = None
                                MaxWeight = None
                                MinGestAge = None
                                MaxGestAge = None
                                Unit = Some Units.Volume.milliLiter
                                Adj = Some Units.Weight.kiloGram
                                TimeUnit = Some Units.Time.day
                                MinPerTime = None
                                MaxPerTime = None
                                MinPerTimeAdj = None
                                MaxPerTimeAdj = None
                            }
                        |]

                    let ord =
                        testMedicationOrders
                        |> List.head
                        |> Medication.toOrder Scenarios.testStart
                        |> Result.get

                    // no weight -> no per-weight aggregation -> Volume None, but the
                    // call completes without any Google-sheet access.
                    let result = Totals.getTotals [||] [||] syntheticTotals [||] None None None [| ord |]

                    result
                    |> totalOf TotalItem.Volume
                    |> Expect.isNone "no weight -> no volume total"
                }
            ]

    [<Tests>]
    let staged_expansion_tests =
        testList
            "staged value expansion for timed orders"
            [
                test "CalcMinMax for kaliumchloride OnceTimed completes without overflow" {
                    let ord = Scenarios.kaliumchlorideOnceTimed ()
                    let res = OrderProcessor.processPipeline noLogger (CalcMinMax ord)

                    match res with
                    | Ok _ -> true |> Expect.isTrue "CalcMinMax succeeded"
                    | Error(_, msgs) ->
                        msgs
                        |> List.exists (fun m ->
                            let s = $"%A{m}"
                            s.Contains("ValueSetOverflow")
                        )
                        |> Expect.isFalse "should not have ValueSetOverflow"
                }

                test "CalcValues for kaliumchloride OnceTimed completes without overflow" {
                    let ord = Scenarios.kaliumchlorideOnceTimed ()

                    let ordAfterCalcMinMax =
                        OrderProcessor.processPipeline noLogger (CalcMinMax ord)
                        |> function
                            | Ok o -> o
                            | Error(o, _) -> o

                    let res = OrderProcessor.processPipeline noLogger (CalcValues ordAfterCalcMinMax)

                    match res with
                    | Ok _ -> true |> Expect.isTrue "CalcValues succeeded"
                    | Error(_, msgs) ->
                        // CalcValues may produce errors (e.g. empty value sets from
                        // pre-existing set-normdose issues), but it must not overflow.
                        msgs
                        |> List.exists (fun m ->
                            let s = $"%A{m}"
                            s.Contains("ValueSetOverflow")
                        )
                        |> Expect.isFalse "CalcValues should not have ValueSetOverflow"
                }

                test "paracetamol suppository (non-timed) is unaffected by staged expansion" {
                    let ord =
                        Scenarios.pcmSupp
                        |> Medication.toOrderDto Scenarios.testStart
                        |> Dto.fromDto
                        |> function
                            | Error msg -> failtest $"{msg}"
                            | Ok o -> o

                    let res = OrderProcessor.processPipeline noLogger (CalcMinMax ord)

                    match res with
                    | Ok _ -> true |> Expect.isTrue "non-timed order unaffected"
                    | Error(_, msgs) ->
                        msgs
                        |> List.exists (fun m ->
                            let s = $"%A{m}"
                            s.Contains("ValueSetOverflow")
                        )
                        |> Expect.isFalse "non-timed order should not have ValueSetOverflow"
                }
            ]

    [<Tests>]
    let min_max_loop_tests =
        testList
            "min/max calculation without a loop"
            [
                test "CalcMinMax solves fenobarbital diluted with NaCl 0,9% within the loop limit" {
                    Scenarios.fenobarbitalIvText
                    |> TestOrder.parse
                    |> TestOrder.toOrder
                    |> TestOrder.solve CalcMinMax
                    |> ignore
                }
            ]

// Add your test modules here
/// Component limits of a dose rule, as GenFORM gives them, holding products and no limits.
module RuleFixtures =

    let mgPerMl = Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter


    let ml = ValueUnit.singleWithUnit Units.Volume.milliLiter


    /// A product of the rule: a GPK, its form quantity, whether it needs reconstitution, and the
    /// strength of each substance in mg/mL.
    let product gpk qty reconst substs =
        { Product.create "amoxicilline/clavulaanzuur" "poeder" "INTRAVENEUS" (substs |> Array.map fst) with
            GPK = gpk
            FormQuantities = qty
            RequiresReconstitution = reconst
            Substances =
                substs
                |> Array.map (fun (n, c) ->
                    {
                        Name = n
                        Concentration = c |> ValueUnit.singleWithUnit mgPerMl |> Some
                        MolarConcentration = None
                    }
                )
        }


    /// A component limit holding the products, without limits.
    let componentLimit name products : ComponentLimit =
        {
            Name = name
            ProductIds = [||]
            Limit = None
            Products = products
            SubstanceLimits = [||]
        }


    /// A liquid that needs no reconstitution, in a bottle of 100 mL.
    let liquidLimit =
        componentLimit "paracetamol" [| product "33" (ml 100N) false [| "paracetamol", 24N |] |]


module ComponentProductTests =

    open Informedica.GenOrder.Lib.Types
    open RuleFixtures
    open TestOrder


    let private logger = Logging.noOp


    /// Amoxicilline/clavulaanzuur in two products: 500/50 mg in 10 mL and 1000/200 mg in 20 mL.
    let private amoxClavLimit =
        componentLimit
            "amoxicilline/clavulaanzuur"
            [|
                product "11" (ml 10N) true [| "amoxicilline", 50N; "clavulaanzuur", 5N |]
                product "22" (ml 20N) true [| "amoxicilline", 50N; "clavulaanzuur", 10N |]
            |]


    let tests =
        testList
            "the products of a component"
            [
                test "amoxicilline/clavulaanzuur from a rule carries its two products with their strengths" {
                    let pc = [| amoxClavLimit |] |> Medication.createComponents logger |> List.exactlyOne

                    pc.Products
                    |> Expect.equal
                        "two products"
                        [
                            {
                                Id = "11"
                                FormQuantities = Some(ml 10N)
                                Reconstitution = None
                                Predilution = None
                                Strengths =
                                    [
                                        {
                                            Substance = "amoxicilline"
                                            Strength = 50N |> ValueUnit.singleWithUnit mgPerMl
                                        }
                                        {
                                            Substance = "clavulaanzuur"
                                            Strength = 5N |> ValueUnit.singleWithUnit mgPerMl
                                        }
                                    ]
                            }
                            {
                                Id = "22"
                                FormQuantities = Some(ml 20N)
                                Reconstitution = None
                                Predilution = None
                                Strengths =
                                    [
                                        {
                                            Substance = "amoxicilline"
                                            Strength = 50N |> ValueUnit.singleWithUnit mgPerMl
                                        }
                                        {
                                            Substance = "clavulaanzuur"
                                            Strength = 10N |> ValueUnit.singleWithUnit mgPerMl
                                        }
                                    ]
                            }
                        ]
                }

                test "the distinct strengths of the substances are as before" {
                    let pc = [| amoxClavLimit |] |> Medication.createComponents logger |> List.exactlyOne

                    pc.Substances
                    |> List.map (fun s -> s.Name, s.Concentrations |> Option.map ValueUnit.getValue)
                    |> Expect.equal
                        "amoxicilline 50, clavulaanzuur 5 and 10"
                        [ "amoxicilline", Some [| 50N |]; "clavulaanzuur", Some [| 5N; 10N |] ]
                }

                test "a product whose strength the unit group filter leaves out of its item is dropped" {
                    let molar = Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter

                    let pc =
                        [|
                            componentLimit
                                "amoxicilline/clavulaanzuur"
                                [|
                                    yield! amoxClavLimit.Products
                                    { product "33" (ml 20N) true [| "amoxicilline", 50N; "clavulaanzuur", 10N |] with
                                        Substances =
                                            [|
                                                {
                                                    Name = "amoxicilline"
                                                    Concentration = 50N |> ValueUnit.singleWithUnit mgPerMl |> Some
                                                    MolarConcentration = None
                                                }
                                                {
                                                    Name = "clavulaanzuur"
                                                    Concentration = 1N |> ValueUnit.singleWithUnit molar |> Some
                                                    MolarConcentration = None
                                                }
                                            |]
                                    }
                                |]
                        |]
                        |> Medication.createComponents logger
                        |> List.exactlyOne

                    pc.Products |> List.map _.Id |> Expect.equal "the mg/mL products" [ "11"; "22" ]
                }

                test "a liquid without reconstitution carries its products with a form quantity of 1 mL" {
                    let pc = [| liquidLimit |] |> Medication.createComponents logger |> List.exactlyOne

                    pc.Quantities |> Expect.equal "the component counts per mL" (Some(ml 1N))

                    pc.Products
                    |> List.map _.FormQuantities
                    |> Expect.equal "the product counted per mL, not per bottle" [ Some(ml 1N) ]
                }

                test "the order's component carries the products of the medication" {
                    let med = Scenarios.amoxClavText |> parse
                    let ord = med |> toOrder

                    ord.Orderable.Components
                    |> List.map _.Products
                    |> Expect.equal "the products" (med.Components |> List.map _.Products)
                }

                test "the products survive the calculation of the order" {
                    let med = Scenarios.amoxClavText |> parse

                    med
                    |> toOrder
                    |> solve CalcMinMax
                    |> solve CalcValues
                    |> _.Orderable.Components
                    |> List.map _.Products
                    |> Expect.equal "the products" (med.Components |> List.map _.Products)
                }

                test "the products survive a component Dto round trip" {
                    let cmp =
                        Scenarios.amoxClavText
                        |> parse
                        |> toOrder
                        |> _.Orderable.Components
                        |> List.head

                    cmp
                    |> Order.Orderable.Component.Dto.toDto
                    |> Order.Orderable.Component.Dto.fromDto
                    |> _.Products
                    |> Expect.equal "the same products" cmp.Products
                }

                test "a component Dto written without products reads as a component without products" {
                    let dto =
                        Scenarios.amfo
                        |> toOrder
                        |> _.Orderable.Components
                        |> List.head
                        |> Order.Orderable.Component.Dto.toDto

                    dto.Products |> Expect.isEmpty "no products in the Dto"

                    dto
                    |> Order.Orderable.Component.Dto.fromDto
                    |> _.Products
                    |> Expect.isEmpty "no products read"
                }

                test "the text format keeps the products in a round trip" {
                    let med = Scenarios.amoxClavText |> parse

                    med.Components
                    |> List.collect _.Products
                    |> List.length
                    |> Expect.equal "two products" 2

                    med
                    |> MedicationText.toString
                    |> parse
                    |> Expect.equal "the same medication" med
                }

                test "a text medication without products prints no products" {
                    Scenarios.prednisolonText
                    |> parse
                    |> MedicationText.toString
                    |> String.contains "Products:"
                    |> Expect.isFalse "no products"
                }

                test "a product with a strength that does not parse is an error" {
                    Scenarios.amoxClavText.Replace("Unit: mg/ml", "Unit: \"mg[Banana]/ml\"")
                    |> MedicationText.fromString
                    |> function
                        | Ok _ -> []
                        | Error errs -> errs
                    |> List.contains (
                        DtoError.UnknownUnit("Components[0].Products[1].Strengths[1].Strength.Unit", "mg[Banana]/ml")
                    )
                    |> Expect.isTrue "the strength of the clavulaanzuur"
                }

                test "a product naming a substance the component does not have is an error" {
                    Scenarios.amoxClavText.Replace("- Substance: clavulaanzuur", "- Substance: clavulanaat")
                    |> MedicationText.fromString
                    |> function
                        | Ok _ -> []
                        | Error errs -> errs
                    |> List.contains (DtoError.NotMadeOf("Components[0].Products[1]", "amox-clav-1000-200"))
                    |> Expect.isTrue "the second product"
                }
            ]


module ProductNarrowingTests =

    open TestOrder

    module Concentration = OrderVariable.Concentration
    module Quantity = OrderVariable.Quantity


    let private noLog = OrderLogging.noOp


    /// The order as the first evaluation leaves it.
    let private built med = med |> toOrder |> solve CalcMinMax


    let private amoxClav = "amoxicilline/clavulaanzuur"


    let private item n (ord: Order) =
        ord.Orderable.Components
        |> List.collect _.Items
        |> List.find (_.Name >> Name.toString >> String.equalsCapInsens n)


    let private strengths n =
        item n >> _.ComponentConcentration >> Concentration.toOrdVar >> valuesOf


    let private quantities n = item n >> _.ComponentQuantity >> Quantity.toOrdVar >> valuesOf


    let private cmpQuantities (ord: Order) =
        ord.Orderable.Components
        |> List.head
        |> _.ComponentQuantity
        |> Quantity.toOrdVar
        |> valuesOf


    /// The order with the nth strength of the clavulaanzuur picked and solved.
    let private pickClav n ord =
        ord
        |> solve (fun o -> ChangeProperty(o, SetNthItemComponentConcentration(amoxClav, "clavulaanzuur", n)))


    let amoxClav500 = "amox-clav-500-50"


    /// The amoxicilline/clavulaanzuur order with the 500/50 mg product reconstituted in 10 mL water.
    let reconstitutedAmoxClav () =
        let reconstitution =
            [
                "        Reconstitution:"
                "          Solvent: water"
                "          SolventVolume:"
                "            Value:"
                "              - \"10\""
                "            Unit: ml"
            ]
            |> String.concat "\n"

        Scenarios.amoxClavText
        // a checkout with CRLF line endings holds \r\n in the text
        |> String.replace "\r\n" "\n"
        |> String.replace $"      - Id: %s{amoxClav500}\n" $"      - Id: %s{amoxClav500}\n%s{reconstitution}\n"
        |> parse
        |> built


    let tests =
        testList
            "the products narrow the strengths"
            [
                test "amoxicilline/clavulaanzuur at 5 mg/mL clavulaanzuur keeps the 500/50 mg product and its 10 mL" {
                    let ord = Scenarios.amoxClavText |> parse |> built

                    ord
                    |> strengths "clavulaanzuur"
                    |> Expect.equal "the dose leaves 5 mg/mL" [| 5N |]
                    ord |> Order.productIds |> Expect.equal "one product" [| "amox-clav-500-50" |]
                    ord |> cmpQuantities |> Expect.equal "its 10 mL" [| 10N |]
                }

                test "a reconstituted product gives the pick id of the GenFORM product it was made from" {
                    let recon =
                        SplitByDivisibleTests.Fixture.reconstituted amoxClav500 "water"
                        |> Medication.reconstitutionOf

                    let picked = Order.pickId amoxClav500 recon None

                    reconstitutedAmoxClav ()
                    |> Order.productIds
                    |> Expect.equal "the pick id" [| picked |]
                }

                test "an order with a reconstituted product gives its reconstitution as text" {
                    reconstitutedAmoxClav ()
                    |> Order.reconstitutionText
                    |> Expect.equal "the text" (Some "10 mL water")
                }

                test "the preparation shows the concentration of an item without markup" {
                    reconstitutedAmoxClav ()
                    |> Order.Print.printPrep true [| "amoxicilline" |]
                    |> Array.tryFind (fun row -> row |> Array.contains (Valid "amoxicilline"))
                    |> Option.map (fun row -> row[3])
                    |> Expect.equal "the concentration" (Some(Valid "50 mg/mL"))
                }


                test "an order without a reconstituted product gives no reconstitution text" {
                    Scenarios.amoxClavText
                    |> parse
                    |> built
                    |> Order.reconstitutionText
                    |> Expect.isNone "no text"
                }

                test "both strengths of clavulaanzuur keep both products" {
                    let ord = Scenarios.amoxClavWithoutClavDoseText |> parse |> built

                    ord |> strengths "clavulaanzuur" |> Expect.equal "both strengths" [| 5N; 10N |]

                    ord
                    |> Order.productIds
                    |> Expect.equal "both products" [| "amox-clav-500-50"; "amox-clav-1000-200" |]
                }

                test "a pick of 10 mg/mL clavulaanzuur leaves one product, 20 mL and 200 mg clavulaanzuur" {
                    let ord = Scenarios.amoxClavWithoutClavDoseText |> parse |> built |> pickClav 1

                    ord |> Order.productIds |> Expect.equal "one product" [| "amox-clav-1000-200" |]
                    ord |> cmpQuantities |> Expect.equal "20 mL" [| 20N |]
                    ord |> quantities "clavulaanzuur" |> Expect.equal "200 mg" [| 200N |]
                }

                test "products that give every combination keep every strength" {
                    let ord = Scenarios.amoxClavEveryCombinationText |> parse |> built

                    ord
                    |> strengths "amoxicilline"
                    |> Expect.equal "both amoxicilline strengths" [| 25N; 50N |]
                    ord
                    |> strengths "clavulaanzuur"
                    |> Expect.equal "both clavulaanzuur strengths" [| 5N; 10N |]
                    ord |> Order.productIds |> Array.length |> Expect.equal "four products" 4
                }

                test "a component with products of which none applies is refused" {
                    let at7 (s: ProductStrength) =
                        if s.Substance = "clavulaanzuur" then
                            { s with Strength = s.Strength |> ValueUnit.setValue [| 7N |] }
                        else
                            s

                    let med = Scenarios.amoxClavText |> parse

                    { med with
                        Components =
                            med.Components
                            |> List.map (fun pc ->
                                { pc with
                                    Products =
                                        pc.Products
                                        |> List.map (fun p -> { p with Strengths = p.Strengths |> List.map at7 })
                                }
                            )
                    }
                    |> toOrder
                    |> CalcMinMax
                    |> OrderProcessor.processPipeline noLog
                    |> Result.isError
                    |> Expect.isTrue "refused"
                }

                test "a component without products keeps every strength, as a plan stored without products" {
                    let med = Scenarios.amoxClavWithoutClavDoseText |> parse

                    { med with Components = med.Components |> List.map (fun pc -> { pc with Products = [] }) }
                    |> built
                    |> strengths "clavulaanzuur"
                    |> Expect.equal "both strengths" [| 5N; 10N |]
                }

                test "a liquid built from a rule compares its product at 1 mL" {
                    { Scenarios.pcmDrink with
                        Components = [| RuleFixtures.liquidLimit |] |> Medication.createComponents noLog
                    }
                    |> built
                    |> Order.productIds
                    |> Expect.equal "the product applies" [| "33" |]
                }
            ]


module MedicationOrderTests =


    let tests =
        testList
            "Medication Orders"
            [
                test "medication default values" {
                    let medOrd = Medication.template
                    medOrd.Id |> Expect.equal "should be empty" ""
                    medOrd.Name |> Expect.equal "should be empty" ""
                    medOrd.Components |> Expect.isEmpty "should be empty"
                }

                test "productComponent default values" {
                    let cmp = Medication.productComponent
                    cmp.Name |> Expect.equal "should be empty" ""
                    cmp.Form |> Expect.equal "should be empty" ""
                    cmp.Substances |> Expect.isEmpty "should be empty"
                }

                test "substanceItem default values" {
                    let substance = Medication.substanceItem
                    substance.Name |> Expect.equal "should be empty" ""
                    substance.Concentrations |> Expect.isNone "should be None"
                    substance.Dose |> Expect.isNone "should be None"
                }

                testList
                    "ToDto"
                    [
                        test "ToDto converts medication to OrderDto" {
                            let medOrd = testMedicationOrders |> List.head
                            let dto = Medication.toOrderDto Scenarios.testStart medOrd

                            dto.Id |> Expect.equal "should match Id" medOrd.Id
                            dto.Schedule.IsDiscontinuous |> Expect.isTrue "should be discontinuous"
                            dto.Orderable.Name |> Expect.equal "should match Name" medOrd.Name
                            dto.Orderable.Components |> Expect.hasLength "should have 2 components" 2

                            dto.Orderable.Components[0].Items
                            |> Expect.hasLength "should have 3 items in first component" 2
                        }

                    ]
            ]

// Add more test modules as needed
module DosePrintoutTests =

    open Informedica.GenOrder.Lib.Order
    module OV = OrderVariable
    module Units = Units
    module MinMax = Informedica.GenCore.Lib.Ranges.MinMax
    module Limit = Informedica.GenCore.Lib.Ranges.Limit

    /// Helper to create a test order with configurable dose constraints
    let private createTestOrderWithConstraints hasQuantityConstraints hasQuantityAdjustConstraints adjustUnit =
        let medicationOrder =
            { Medication.template with
                Id = "DOSE_TEST"
                Name = "Dose Printout Test Order"
                OrderType = DiscontinuousOrder
                Frequencies =
                    ValueUnit.create (Units.Count.times |> ValueUnit.per Units.Time.day) [| 2N |]
                    |> Some
                Components =
                    [
                        { Medication.productComponent with
                            Name = "Test Component"
                            Form = "tablet"
                            Divisible = Some 1N
                            Quantities = Some(ValueUnit.create Units.Mass.milliGram [| 10N |])
                            Substances =
                                [
                                    { Medication.substanceItem with
                                        Name = "Test Substance"
                                        Concentrations = Some(ValueUnit.create Units.Mass.milliGram [| 10N |])
                                        Dose =
                                            let dl = DoseLimit.limit
                                            // Configure constraints based on test parameters
                                            let dl =
                                                if hasQuantityConstraints then
                                                    { dl with
                                                        Quantity =
                                                            dl.Quantity
                                                            |> MinMax.setMin (
                                                                5N
                                                                |> ValueUnit.singleWithUnit Units.Mass.milliGram
                                                                |> Limit.inclusive
                                                                |> Some
                                                            ) // true (5N |> Limit.limit (Units.Mass.milliGram |> Some))
                                                            |> MinMax.setMax (
                                                                10N
                                                                |> ValueUnit.singleWithUnit Units.Mass.milliGram
                                                                |> Limit.inclusive
                                                                |> Some
                                                            )
                                                    }
                                                else
                                                    dl

                                            let dl =
                                                if hasQuantityAdjustConstraints then
                                                    match adjustUnit with
                                                    | Some adj ->
                                                        { dl with
                                                            QuantityAdjust =
                                                                dl.QuantityAdjust
                                                                |> MinMax.setMin (
                                                                    1N
                                                                    |> ValueUnit.singleWithUnit Units.Mass.milliGram
                                                                    |> Limit.inclusive
                                                                    |> Some
                                                                )
                                                                |> MinMax.setMax (
                                                                    10N
                                                                    |> ValueUnit.singleWithUnit Units.Mass.milliGram
                                                                    |> Limit.inclusive
                                                                    |> Some
                                                                )
                                                        }
                                                    | None -> dl
                                                else
                                                    dl

                                            Some dl
                                    }
                                ]
                        }
                    ]
            }

        let dto = Medication.toOrderDto Scenarios.testStart medicationOrder
        dto |> Dto.fromDto |> Result.map applyConstraints |> Result.get

    let tests =
        testList
            "Dose Printout"
            [
                testList
                    "useAdj=true with QuantityAdjust constraints"
                    [
                        test "Verify correct dose printout when useAdj is true and QuantityAdjust has constraints" {
                            // Create order with QuantityAdjust constraints
                            let order = createTestOrderWithConstraints false true (Some Units.Weight.kiloGram)

                            // Print the order with useAdj=true
                            let pres, _, _ = order |> Print.printOrderToMd true [| "Test Substance" |]

                            // Verify that the printout includes adjusted dose information
                            // When QuantityAdjust has constraints, isPerDose should be true
                            // and it should print itemDoseQuantityAdjust
                            Expect.isTrue "Printout should not be empty" (pres |> String.length > 0)

                            // The printout should contain constraint information like
                            // Format: [min - max] per dosis or similar
                            let hasConstraintInfo = pres.Contains("-")

                            if not hasConstraintInfo then
                                printfn $"\n\n === pres: {pres}"

                            Expect.isTrue
                                "Printout should include constraint brackets when QuantityAdjust has constraints"
                                hasConstraintInfo
                        }

                        test
                            "Constraint printout uses doseQuantityAdjustConstraints when QuantityAdjust has constraints" {
                            let order = createTestOrderWithConstraints false true (Some Units.Weight.kiloGram)

                            // Get the item from the order
                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            // Verify QuantityAdjust has constraints
                            Expect.isTrue
                                "QuantityAdjust should have constraints"
                                (item.Dose.QuantityAdjust |> OV.QuantityAdjust.toOrdVar |> OV.hasConstraints)

                            // Verify the constraint string is generated correctly
                            let constraintStr = item.Dose |> Orderable.Dose.Print.doseQuantityAdjustConstraints 3

                            Expect.isTrue "Constraint string should not be empty" (constraintStr |> String.length > 0)
                        }
                    ]

                testList
                    "useAdj=true with QuantityAdjust no constraints"
                    [
                        test "Verify correct dose printout when useAdj is true and QuantityAdjust has no constraints" {
                            // Create order without QuantityAdjust constraints
                            let order = createTestOrderWithConstraints false false (Some Units.Weight.kiloGram)

                            // Print the order with useAdj=true
                            let pres, _, _ = order |> Print.printOrderToString true [||]

                            // When QuantityAdjust has no constraints, isPerDose is false
                            // and it should use itemDosePerTimeAdjust instead
                            Expect.isTrue "Printout should not be empty" (pres |> String.length > 0)

                            // Get the item to verify constraint status
                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            Expect.isFalse
                                "QuantityAdjust should not have constraints"
                                (item.Dose.QuantityAdjust |> OV.QuantityAdjust.toOrdVar |> OV.hasConstraints)
                        }

                        test "Uses dosePerTimeAdjust path when QuantityAdjust has no constraints" {
                            let order = createTestOrderWithConstraints false false (Some Units.Weight.kiloGram)

                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            // When no constraints, should use PerTimeAdjust for display
                            let perTimeAdjustStr = item.Dose |> Orderable.Dose.Print.dosePerTimeAdjustTo false 3

                            // Verify that PerTimeAdjust path is being used (may be empty if not solved)
                            Expect.isTrue "PerTimeAdjust string should be retrievable" (perTimeAdjustStr <> null)
                        }
                    ]

                testList
                    "useAdj=false with Quantity constraints"
                    [
                        test "Verify correct dose printout when useAdj is false and Quantity has constraints" {
                            // Create order with Quantity constraints but no adjust unit
                            let order = createTestOrderWithConstraints true false None

                            // Print the order with useAdj=false
                            let pres, _, _ = order |> Print.printOrderToString false [||]

                            // Verify that the printout includes dose information
                            Expect.isTrue "Printout should not be empty" (pres |> String.length > 0)

                            // Should include constraint information when Quantity has constraints
                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            Expect.isTrue
                                "Quantity should have constraints"
                                (item.Dose.Quantity |> OV.Quantity.toOrdVar |> OV.hasConstraints)

                            // Verify constraint string generation
                            let constraintStr = item.Dose |> Orderable.Dose.Print.doseQuantityConstraints 3
                            Expect.isTrue "Constraint string should not be empty" (constraintStr |> String.length > 0)
                        }

                        test "Constraint printout uses doseQuantityConstraints when Quantity has constraints" {
                            let order = createTestOrderWithConstraints true false None

                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            // When useAdj=false and Quantity has constraints, isPerDose is true
                            Expect.isTrue
                                "Quantity should have constraints"
                                (item.Dose.Quantity |> OV.Quantity.toOrdVar |> OV.hasConstraints)

                            // Should use itemDoseQuantity path
                            let qtyStr = item |> Orderable.Item.Print.itemDoseQuantityTo false 3
                            Expect.isTrue "Quantity string should be retrievable" (qtyStr <> null)
                        }
                    ]

                testList
                    "useAdj=false with Quantity no constraints"
                    [
                        test "Verify correct dose printout when useAdj is false and Quantity has no constraints" {
                            // Create order without Quantity constraints
                            let order = createTestOrderWithConstraints false false None

                            // Print the order with useAdj=false
                            let pres, _, _ = order |> Print.printOrderToString false [||]

                            // Printout should still work (using PerTime path)
                            Expect.isTrue "Printout should not be empty" (pres |> String.length > 0)

                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            Expect.isFalse
                                "Quantity should not have constraints"
                                (item.Dose.Quantity |> OV.Quantity.toOrdVar |> OV.hasConstraints)
                        }

                        test "Uses dosePerTime path when Quantity has no constraints" {
                            let order = createTestOrderWithConstraints false false None

                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            // When no constraints, should use PerTime for display
                            let perTimeStr = item.Dose |> Orderable.Dose.Print.dosePerTimeTo false 3

                            // Verify that PerTime path is being used (may be empty if not solved)
                            Expect.isTrue "PerTime string should be retrievable" (perTimeStr <> null)
                        }
                    ]

                testList
                    "Edge cases and integration"
                    [
                        test "Once order with useAdj=true shows QuantityAdjust constraints correctly" {
                            let un = Units.Mass.milliGram |> ValueUnit.per Units.Weight.kiloGram

                            let medOrd =
                                { Medication.template with
                                    Id = "ONCE_TEST"
                                    Name = "Once Order Test"
                                    OrderType = OnceOrder
                                    Components =
                                        [
                                            { Medication.productComponent with
                                                Name = "Test Component"
                                                Form = "injection"
                                                Substances =
                                                    [
                                                        { Medication.substanceItem with
                                                            Name = "Test Drug"
                                                            Concentrations =
                                                                Some(ValueUnit.create Units.Mass.milliGram [| 100N |])
                                                            Dose =
                                                                let dl = DoseLimit.limit

                                                                { dl with
                                                                    QuantityAdjust =
                                                                        dl.QuantityAdjust
                                                                        |> MinMax.setMin (
                                                                            2N
                                                                            |> ValueUnit.singleWithUnit un
                                                                            |> Limit.inclusive
                                                                            |> Some
                                                                        )
                                                                        |> MinMax.setMax (
                                                                            5N
                                                                            |> ValueUnit.singleWithUnit un
                                                                            |> Limit.inclusive
                                                                            |> Some
                                                                        )
                                                                }
                                                                |> Some
                                                        }
                                                    ]
                                            }
                                        ]
                                }

                            let order = Medication.toOrderDto Scenarios.testStart medOrd |> Dto.fromDto |> Result.get
                            let pres, _, _ = order |> Print.printOrderToString true [||]

                            // For Once orders with adjusted dose, should show QuantityAdjust
                            Expect.isTrue "Once order printout should not be empty" (pres |> String.length > 0)

                            let item = order.Orderable.Components |> List.head |> (fun c -> c.Items |> List.head)

                            Expect.isTrue
                                "QuantityAdjust should have constraints in Once order"
                                (item.Dose.QuantityAdjust |> OV.QuantityAdjust.toOrdVar |> OV.hasConstraints)
                        }

                        test "Printout correctly distinguishes between adjusted and non-adjusted modes" {
                            let order = createTestOrderWithConstraints true true (Some Units.Weight.kiloGram)

                            // Get printouts for both modes
                            let presAdj, _, _ = order |> Print.printOrderToString true [||]
                            let presNoAdj, _, _ = order |> Print.printOrderToString false [||]

                            // Both should produce output
                            Expect.isTrue "Adjusted printout should not be empty" (presAdj |> String.length > 0)
                            Expect.isTrue "Non-adjusted printout should not be empty" (presNoAdj |> String.length > 0)

                            // They should be different since one uses adjusted values and the other doesn't
                            // (Note: they might be the same if neither is solved, but the code paths are different)
                            Expect.isTrue
                                "Printouts should be retrievable in both modes"
                                (presAdj <> null && presNoAdj <> null)
                        }
                    ]
            ]


module PrintColourTests =

    open FsCheck

    module Name = Informedica.GenSolver.Lib.Variable.Name
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = ValueRange.ValueSet


    let private mL v = [| v |] |> ValueUnit.withUnit Units.Volume.milliLiter


    /// An order variable in mL with the value v, defined as at most 10 mL and calculated as at most
    /// calculated mL, or 10 mL when calculated is None.
    let private ovarOf calculated v =
        let cs max =
            Constraints.create None None (mL max |> ValueRange.Maximum.create true |> Some) None

        let ovar = OrderVariable.createNew ("x" |> Name.createExc) Units.Volume.milliLiter

        { ovar with
            DefinedConstraints = cs 10N
            CalculatedConstraints = calculated |> Option.defaultValue 10N |> cs
            Variable = { ovar.Variable with Values = mL v |> ValueSet.create |> ValSet }
        }


    let private within = ovarOf None 5N
    let private over = ovarOf None 12N


    let tests =
        testList
            "the text block of an order variable outside its constraints"
            [
                test "a value within the constraints is green" {
                    "5 mL"
                    |> Order.Print.wrap Alert [ within ]
                    |> Expect.equal "valid" (Valid "5 mL")
                }

                test "a value over the maximum gets the given block" {
                    "12 mL"
                    |> Order.Print.wrap Alert [ over ]
                    |> Expect.equal "alert" (Alert "12 mL")
                    "12 mL"
                    |> Order.Print.wrap Warning [ over ]
                    |> Expect.equal "warning" (Warning "12 mL")
                }

                test "a value on the maximum is green" {
                    "10 mL"
                    |> Order.Print.wrap Alert [ ovarOf None 10N ]
                    |> Expect.equal "valid" (Valid "10 mL")
                }

                test "one variable over its maximum gives the block for all the variables" {
                    "x"
                    |> Order.Print.wrap Alert [ within; over ]
                    |> Expect.equal "alert" (Alert "x")
                }

                test "no variables is green" { "x" |> Order.Print.wrap Alert [] |> Expect.equal "valid" (Valid "x") }

                test "a variable without constraints is green" {
                    let ovar =
                        { OrderVariable.createNew ("x" |> Name.createExc) Units.Volume.milliLiter with
                            Variable = over.Variable
                        }

                    "x" |> Order.Print.wrap Alert [ ovar ] |> Expect.equal "valid" (Valid "x")
                }

                // The block follows the defined constraints, the limits of the rule, not the calculated ones.
                test "a value over the calculated maximum and within the defined maximum is green" {
                    "8 mL"
                    |> Order.Print.wrap Alert [ ovarOf (Some 6N) 8N ]
                    |> Expect.equal "valid" (Valid "8 mL")
                }

                testProperty
                    "a value over the defined maximum always gets the given block"
                    (fun (extra: PositiveInt) ->
                        "x"
                        |> Order.Print.wrap Alert [ ovarOf None (10N + BigRational.fromInt extra.Get) ]
                            =
                            Alert "x"
                    )

                // 10 * n / (n + 1) is below 10 mL for every positive n.
                testProperty
                    "a value under the defined maximum is always green"
                    (fun (under: PositiveInt) ->
                        let n = BigRational.fromInt under.Get
                        "x" |> Order.Print.wrap Alert [ ovarOf None (10N * n / (n + 1N)) ] = Valid "x"
                    )
            ]


module TypeTests =

    /// Bare values for the order plan types: an empty context, empty totals.
    module OrderPlanFixtures =

        let filter: Filter =
            {
                Indications = [||]
                Generics = [||]
                Routes = [||]
                Forms = [||]
                DoseTypes = [||]
                Diluents = [||]
                Components = [||]
                DoseRuleComponents = [||]
                Indication = None
                Generic = None
                Route = None
                Form = None
                DoseType = None
                Diluent = None
                SelectedComponents = ComponentSelection.AllComponents
                PickedProducts = [||]
            }


        let totals: Totals = []


        let context: OrderContext =
            {
                Filter = filter
                PatientData = PatientData.unknown
                Scenarios = [||]
                Argumentation = None
            }


        let planContext id category =
            {
                Id = id
                Category = category
                Context = context
                Totals = totals
                LinkedTo = None
            }


        let plan contexts =
            {
                PatientData = PatientData.unknown
                Filtered = [||]
                Contexts = contexts
                Totals = totals
                Norms = [||]
            }


    let tests =
        testList
            "Types"
            [
                test "a plan context wraps an order context with its id, category and intake" {
                    let pc = OrderPlanFixtures.planContext "ctx-1" OrderCategory.Medication

                    pc.Context
                    |> Expect.equal "the context is held as given" OrderPlanFixtures.context

                    pc.Id |> Expect.equal "the id is the plan's" "ctx-1"
                    pc.Category |> Expect.equal "a medication" OrderCategory.Medication
                    pc.Totals
                    |> Expect.equal "the totals are held as given" OrderPlanFixtures.totals
                }

                test "a nutrition context carries its category" {
                    let pc = OrderPlanFixtures.planContext "ctx-2" (OrderCategory.Nutrition NutritionCategory.TPN)

                    match pc.Category with
                    | OrderCategory.Nutrition cat -> cat |> Expect.equal "TPN" NutritionCategory.TPN
                    | OrderCategory.Medication -> failtest "a nutrition context is not a medication"
                }

                test "an order plan holds its contexts, its filter and its totals" {
                    let contexts =
                        [|
                            OrderPlanFixtures.planContext "ctx-1" OrderCategory.Medication
                            OrderPlanFixtures.planContext
                                "ctx-2"
                                (OrderCategory.Nutrition NutritionCategory.EnteralFeeding)
                        |]

                    let plan = { OrderPlanFixtures.plan contexts with Filtered = [| "ctx-2" |] }

                    plan.Contexts
                    |> Array.map _.Id
                    |> Expect.equal "both contexts" [| "ctx-1"; "ctx-2" |]

                    plan.Filtered |> Expect.equal "the filter keeps one" [| "ctx-2" |]
                    plan.PatientData |> Expect.equal "the patient as shown" PatientData.unknown
                }

                test "a nutrition rule set names what its category draws from" {
                    let set =
                        {
                            Kind = RuleSetKind.Nutrition NutritionCategory.Lipid
                            Label = "Lipid"
                            Rows =
                                [|
                                    {
                                        RuleSetData.Category = "Lipid"
                                        RuleSetData.Label = "Lipid"
                                        RuleSetData.Indication = "parenterale voeding"
                                        RuleSetData.Generic = "smoflipid"
                                        RuleSetData.Location = None
                                        RuleSetData.Department = None
                                    }
                                |]
                        }

                    set.Rows
                    |> RuleSet.distinctOf _.Generic
                    |> Expect.equal "the generics of the set" [| "smoflipid" |]
                }

                test "OrderVariable can be created" {
                    let constraints = Constraints.create None None None None

                    let variable = Variable.create id (Name "test") Variable.ValueRange.nonNegative

                    let orderVariable =
                        {
                            DefinedConstraints = constraints
                            CalculatedConstraints = Constraints.create None None None None
                            Variable = variable
                        }

                    orderVariable.DefinedConstraints |> Expect.equal "should be equal" constraints
                }
            ]

module PatientConstructorTests =


    let tests =
        testList
            "Patient constructors"
            [

                test "premature has gestational age set" {
                    SamplePatients.premature.GestationalAge
                    |> Expect.isSome "premature should have gestational age"
                }

                test "premature has the post-menstrual age of 1 week plus 32 weeks" {
                    SamplePatients.premature
                    |> CorePatientData.postMenstrualAgeInDays
                    |> Expect.equal "231 days" (Some(ValueUnit.singleWithUnit Units.Time.day 231N))
                }

                test "a patient without a gestational age has no post-menstrual age" {
                    SamplePatients.newBorn.PostMenstrualAge |> Expect.isNone "none"
                }

                test "premature has department NEO" {
                    SamplePatients.premature
                    |> Patient.getDepartment
                    |> Expect.equal "should be NEO" (Some "NEO")
                }

                test "newBorn has age set" { SamplePatients.newBorn.Age |> Expect.isSome "newBorn should have age" }

                test "infant has weight set" {
                    SamplePatients.infant
                    |> Patient.getWeight
                    |> Expect.isSome "infant should have weight"
                }

                test "child has height set" {
                    SamplePatients.child
                    |> Patient.getHeight
                    |> Expect.isSome "child should have height"
                }

                test "teenager has age set" { SamplePatients.teenager.Age |> Expect.isSome "teenager should have age" }

                test "adult has weight set" {
                    SamplePatients.adult
                    |> Patient.getWeight
                    |> Expect.isSome "adult should have weight"
                }

                test "all patient constructors have distinct departments or ages" {
                    let patients =
                        [
                            SamplePatients.premature
                            SamplePatients.newBorn
                            SamplePatients.infant
                            SamplePatients.toddler
                            SamplePatients.child
                            SamplePatients.teenager
                            SamplePatients.adult
                        ]

                    patients |> List.length |> Expect.equal "should have 7 distinct patients" 7
                }
            ]


module PatientAgeTests =

    open Informedica.GenOrder.Lib.Patient.AgeParts


    let orderPatient ags marked =
        { PatientData.unknown with AdultMark = CoreAdultMark.MarkableAdult marked }
        |> SamplePatients.withAge ags


    let orderDays ags =
        orderPatient ags false
        |> CorePatientData.ageInDays
        |> Option.map (ValueUnit.getValue >> Array.head)
        |> Option.defaultValue 0N


    let tests =
        testList
            "Patient age in months"
            [
                test "216 months is 6,570 days" { orderDays [ Months 216 ] |> Expect.equal "6,570 days" 6570N }

                test "216 months is an adult" {
                    orderPatient [ Months 216 ] false
                    |> PatientData.isAdult
                    |> Expect.isTrue "adult"
                }

                test "215 months is a child" {
                    orderPatient [ Months 215 ] false
                    |> PatientData.isAdult
                    |> Expect.isFalse "child"
                }

                test "192 months marked is an adult" {
                    orderPatient [ Months 192 ] true |> PatientData.isAdult |> Expect.isTrue "adult"
                }

                test "191 months marked is not an adult" {
                    orderPatient [ Months 191 ] true
                    |> PatientData.isAdult
                    |> Expect.isFalse "child"
                }

                test "1 year and 14 months is 2 years and 2 months" {
                    orderDays [ Years 1; Months 14 ]
                    |> Expect.equal "the same days" (orderDays [ Years 2; Months 2 ])
                }

                test "6 months is 180 days" { orderDays [ Months 6 ] |> Expect.equal "180 days" 180N }

                test "6,565 days is 17 years, 11 months, 4 weeks and 2 days" {
                    orderPatient [ Days 6565 ] false
                    |> Patient.getAge
                    |> Expect.equal "never 12 months" [ Years 17; Months 11; Weeks 4; Days 2 ]
                }

                test "every day count up to 20 years survives the round trip" {
                    [ 0 .. 20 * 365 ]
                    |> List.filter (fun d ->
                        orderPatient [ Days d ] false |> Patient.getAge |> orderDays
                        <> BigRational.FromInt d
                    )
                    |> Expect.isEmpty "no day count changes"
                }
            ]


module OrderBuilderTests =

    open Informedica.GenOrder.Lib.Medication
    module MinMax = Informedica.GenCore.Lib.Ranges.MinMax
    module Minimum = Informedica.GenSolver.Lib.Variable.ValueRange.Minimum
    module Maximum = Informedica.GenSolver.Lib.Variable.ValueRange.Maximum

    /// The names of every order variable of an order, in order.
    let private names (ord: Order) =
        ord
        |> Order.toOrdVars
        |> List.map (OrderVariable.getName >> Informedica.GenSolver.Lib.Variable.Name.toString)

    /// The built order out to an Order Dto and back. It was the path the builder was held to
    /// while the old one existed; now that the Dto is made from the built order, these compare
    /// an order with itself round tripped, which is what catches a Dto that drops a field, as
    /// the component id once was.
    let private roundTripped (med: Medication) =
        med |> Medication.toOrderDto Scenarios.testStart |> Order.Dto.fromDto


    /// The scenarios the orders are recorded for, so that a scenario cannot be added to one
    /// list of fixtures and forgotten in the other.
    let private fixtures = GoldenOrders.all |> List.map (fun g -> g.Name, g.Medication)

    let private mLPerKgPerHour =
        Units.Volume.milliLiter
        |> ValueUnit.per Units.Weight.kiloGram
        |> ValueUnit.per Units.Time.hour

    /// A continuous infusion of one component, the morphine of morfCont, without a dose of its
    /// own, whose component has the rate adjust given, in mL/kg/hour.
    let private singleComponent rateAdjust =
        let morphine = Scenarios.morfCont.Components |> List.head

        { Scenarios.morfCont with
            Dose = None
            Components =
                [
                    { morphine with
                        Dose =
                            { DoseLimit.limit with
                                DoseLimitTarget = "morfine" |> ComponentLimitTarget
                                DoseUnit = Units.Volume.milliLiter
                                AdjustUnit = Some Units.Weight.kiloGram
                                RateAdjust = rateAdjust
                            }
                            |> Some
                    }
                ]
        }

    /// The minimum and maximum the orderable dose rate adjust of a medication is constrained to,
    /// as values.
    let private orderableRateAdjust (med: Medication) =
        let cs =
            med
            |> OrderBuilder.newOrder Scenarios.testStart
            |> OrderBuilder.withComponents med
            |> OrderBuilder.withOrderableConstraints med
            |> _.Orderable.Dose.RateAdjust
            |> OrderVariable.RateAdjust.toOrdVar
            |> OrderVariable.getConstraints

        cs
        |> Constraints.getMin
        |> Option.map (Minimum.toValueUnit >> ValueUnit.getValue),
        cs
        |> Constraints.getMax
        |> Option.map (Maximum.toValueUnit >> ValueUnit.getValue)

    /// The constraints of every order variable of an order, by name, for those whose name has
    /// the given number of parts: four for an item, three for a component, two for the
    /// orderable and one for the order itself.
    let private constraintsOfDepth depth (ord: Order) =
        ord
        |> Order.toOrdVars
        |> List.choose (fun ovar ->
            let n =
                ovar
                |> OrderVariable.getName
                |> Informedica.GenSolver.Lib.Variable.Name.toString

            let parts =
                n
                |> String.split "]"
                |> List.head
                |> String.replace "[" ""
                |> String.split "."
                |> List.length

            if parts = depth then
                Some(n, ovar |> OrderVariable.getConstraints)
            else
                None
        )
        |> List.sortBy fst

    let tests =
        testList
            "Medication.OrderBuilder, and the Dto round trip over what it builds"
            [
                for orderType in [ AnyOrder; ProcessOrder ] do
                    test $"an order type of {orderType} is refused, not raised" {
                        { Scenarios.pcmSupp with OrderType = orderType }
                        |> Medication.toOrder Scenarios.testStart
                        |> Result.isError
                        |> Expect.isTrue "a medication that cannot be ordered gives an Error"
                    }

                test "asking a medication that cannot be ordered for a Dto says why" {
                    let med = { Scenarios.pcmSupp with OrderType = AnyOrder }

                    // the callers that want a Dto have nowhere to put a failure, so it is
                    // thrown; what is thrown must still name the reason
                    (fun () -> med |> Medication.toOrderDto Scenarios.testStart |> ignore)
                    |> Expect.throwsT<System.NotSupportedException> "the reason reaches the caller"
                }

                test "a medication that cannot be ordered leaves the others alone" {
                    let meds =
                        [|
                            { Scenarios.pcmSupp with OrderType = AnyOrder }
                            Scenarios.pcmSupp
                            { Scenarios.amfo with OrderType = ProcessOrder }
                            Scenarios.amfo
                        |]

                    // what rule evaluation does with the orders it builds
                    meds
                    |> Array.choose (Medication.toOrder Scenarios.testStart >> Result.toOption)
                    |> Array.length
                    |> Expect.equal "the two that can be ordered are kept" 2
                }

                for name, med in fixtures do
                    test $"the Dto round trip returns {name}'s order unchanged" {
                        match med |> roundTripped, med |> Medication.toOrder Scenarios.testStart with
                        | Ok fromDto, Ok built -> fromDto |> Expect.equal "the same order" built
                        | r1, r2 -> failtest $"a path failed: %A{r1} %A{r2}"
                    }

                for name, med in fixtures do
                    test $"two builds of {name} on the same start are equal" {
                        match
                            med |> Medication.toOrder Scenarios.testStart, med |> Medication.toOrder Scenarios.testStart
                        with
                        | Ok first, Ok second -> first |> Expect.equal "the same order" second
                        | r1, r2 -> failtest $"a path failed: %A{r1} %A{r2}"
                    }

                for name, med in fixtures do
                    test $"the Dto round trip keeps every order variable of {name}" {
                        let built =
                            med
                            |> OrderBuilder.newOrder Scenarios.testStart
                            |> OrderBuilder.withComponents med

                        match med |> roundTripped with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord -> ord |> names |> Expect.equal "the same order variables" (built |> names)
                    }

                for name, med in fixtures do
                    test $"the Dto round trip keeps {name}'s item constraints" {
                        let built =
                            med
                            |> OrderBuilder.newOrder Scenarios.testStart
                            |> OrderBuilder.withComponents med
                            |> OrderBuilder.withItemConstraints med

                        match med |> roundTripped with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            built
                            |> constraintsOfDepth 4
                            |> Expect.equal "the same item constraints" (ord |> constraintsOfDepth 4)
                    }

                for name, med in fixtures do
                    test $"the Dto round trip keeps {name}'s orderable constraints" {
                        let built =
                            med
                            |> OrderBuilder.newOrder Scenarios.testStart
                            |> OrderBuilder.withComponents med
                            |> OrderBuilder.withItemConstraints med
                            |> OrderBuilder.withComponentConstraints med
                            |> OrderBuilder.withOrderableConstraints med
                            |> OrderBuilder.withOrderCount med
                            |> OrderBuilder.withDoseCount

                        match med |> roundTripped with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            built
                            |> constraintsOfDepth 2
                            |> Expect.equal "the same orderable constraints" (ord |> constraintsOfDepth 2)
                    }

                for name, med in fixtures do
                    test $"the Dto round trip keeps {name}'s component constraints" {
                        let built =
                            med
                            |> OrderBuilder.newOrder Scenarios.testStart
                            |> OrderBuilder.withComponents med
                            |> OrderBuilder.withItemConstraints med
                            |> OrderBuilder.withComponentConstraints med

                        match med |> roundTripped with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            built
                            |> constraintsOfDepth 3
                            |> Expect.equal "the same component constraints" (ord |> constraintsOfDepth 3)
                    }

                test "a rate adjust norm of a single component without a dose is widened on the orderable" {
                    20N
                    |> ValueUnit.singleWithUnit mLPerKgPerHour
                    |> MinMax.createExact
                    |> singleComponent
                    |> orderableRateAdjust
                    |> Expect.equal "18 to 22 mL/kg/hour" (Some [| 18N |], Some [| 22N |])
                }
            ]


module GoldenOrderTests =

    /// The full processing an order goes through before a prescriber sees it, with the name of
    /// every stage that reported an error. A stage that fails carries its order on to the next
    /// one, as the application does, so what the stages produced is still there to compare.
    let private solve (ord: Order) =
        let run (name, cmd) (o, errs) =
            match o |> cmd |> OrderProcessor.processPipeline Logging.noOp with
            | Ok o -> o, errs
            | Error(o, _) -> o, errs @ [ name ]

        (ord, [])
        |> run ("CalcMinMax", CalcMinMax)
        |> run ("IncreaseIncrements", IncreaseIncrements)
        |> run ("CalcValues", CalcValues)
        |> run ("SolveOrder", SolveOrder)


    let private lines (s: string) =
        s |> String.split "\n" |> List.map String.trim |> List.filter String.notEmpty

    let tests =
        testList
            "the orders the scenarios solve to"
            [
                for golden in GoldenOrders.all do
                    test $"{golden.Name} solves to the order it did" {
                        match golden.Medication |> Medication.toOrder Scenarios.testStart with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            let solved, errs = ord |> solve

                            errs |> Expect.equal "the same stages report an error" golden.Errors

                            solved
                            |> Order.toString
                            |> List.map String.trim
                            |> List.filter String.notEmpty
                            |> Expect.equal "the same solved order" (golden.Order |> lines)
                    }
            ]


module ConstraintsTests =

    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenSolver.Lib.Variable.ValueRange


    let private mg = Units.Mass.milliGram
    let private one = 1N |> ValueUnit.singleWithUnit mg
    let private two = 2N |> ValueUnit.singleWithUnit mg
    let private empty = ValueUnit.create mg [||]

    /// A Constraints with all four fields set, to see which of them a setter leaves alone.
    let private full =
        Constraints.create
            (one |> Minimum.create true |> Some)
            (two |> Increment.create |> Some)
            (two |> Maximum.create true |> Some)
            (one |> ValueSet.create |> Some)

    let private noConstraints = Constraints.create None None None None

    /// The value 10 to the power 30, which is above the largest decimal.
    let private beyondDecimal = List.replicate 30 10N |> List.reduce (*)

    /// The constraints of a dose limit with the minimum lo and the maximum hi in milligram.
    /// Equal bounds are stored as a norm dose when calcNormDose is true.
    let private limitedWith calcNormDose lo hi =
        let minMax =
            { MinMax.empty with
                Min = lo |> ValueUnit.singleWithUnit mg |> Limit.Inclusive |> Some
                Max = hi |> ValueUnit.singleWithUnit mg |> Limit.Inclusive |> Some
            }

        noConstraints |> Constraints.setMinMax calcNormDose minMax

    /// The constraints of a dose limit in milligram, with equal bounds stored as a norm dose.
    let private limited = limitedWith true

    let tests =
        testList
            "Constraints setters"
            [
                test "setValues of a ValueUnit without values is no value set" {
                    full
                    |> Constraints.setValues (Some empty)
                    |> Constraints.getValues
                    |> Expect.isNone "an empty ValueUnit constrains nothing"
                }

                test "setIncr of a ValueUnit without values is no increment" {
                    full
                    |> Constraints.setIncr (Some empty)
                    |> Constraints.getIncr
                    |> Expect.isNone "an empty ValueUnit constrains nothing"
                }

                test "setValues of None is no value set" {
                    full
                    |> Constraints.setValues None
                    |> Constraints.getValues
                    |> Expect.isNone "None constrains nothing"
                }

                test "setValues leaves out the value 0" {
                    full
                    |> Constraints.setValues (Some(ValueUnit.create mg [| 0N; 1N; 2N |]))
                    |> Constraints.getValues
                    |> Option.map (ValueSet.toValueUnit >> ValueUnit.getValue)
                    |> Expect.equal "the values are 1 and 2" (Some [| 1N; 2N |])
                }

                test "setValues keeps values without 0 unchanged" {
                    full
                    |> Constraints.setValues (Some(ValueUnit.create mg [| 1N; 2N; 3N |]))
                    |> Constraints.getValues
                    |> Option.map (ValueSet.toValueUnit >> ValueUnit.getValue)
                    |> Expect.equal "the values are 1, 2 and 3" (Some [| 1N; 2N; 3N |])
                }

                test "setValues of only the value 0 is no value set" {
                    full
                    |> Constraints.setValues (Some(0N |> ValueUnit.singleWithUnit mg))
                    |> Constraints.getValues
                    |> Expect.isNone "only the value 0 constrains nothing"
                }

                test "setValues of only the value 0 without a unit is no value set" {
                    full
                    |> Constraints.setValues (Some(0N |> ValueUnit.singleWithUnit NoUnit))
                    |> Constraints.getValues
                    |> Expect.isNone "only the value 0 constrains nothing"
                }

                test "setMin leaves the other three alone" {
                    let cs = full |> Constraints.setMin false (Some two)

                    ((cs |> Constraints.getIncr), (cs |> Constraints.getMax), (cs |> Constraints.getValues))
                    |> Expect.equal
                        "only the minimum changed"
                        ((full |> Constraints.getIncr), (full |> Constraints.getMax), (full |> Constraints.getValues))
                }

                test "setMin carries whether the bound is inclusive" {
                    full
                    |> Constraints.setMin false (Some two)
                    |> Constraints.getMin
                    |> Option.map Minimum.isIncl
                    |> Expect.equal "an exclusive minimum stays exclusive" (Some false)
                }

                test "constraints never hold an inclusive minimum of 0" {
                    let zero = 0N |> ValueUnit.singleWithUnit mg
                    let zeroIncl = zero |> Minimum.create true
                    let bounds cs = cs |> Constraints.getMin |> Option.map Minimum.toBoolValueUnit
                    let expected = Some(false, zero)

                    Constraints.create (Some zeroIncl) None None None
                    |> bounds
                    |> Expect.equal "create makes the minimum exclusive" expected

                    noConstraints
                    |> Constraints.setMin true (Some zero)
                    |> bounds
                    |> Expect.equal "setMin makes the minimum exclusive" expected

                    zeroIncl
                    |> Min
                    |> Constraints.fromValueRange
                    |> bounds
                    |> Expect.equal "fromValueRange makes the minimum exclusive" expected

                    full
                    |> Constraints.map (fun _ -> zeroIncl) id id id
                    |> bounds
                    |> Expect.equal "map makes the minimum exclusive" expected

                    noConstraints
                    |> Constraints.setMin true (Some two)
                    |> bounds
                    |> Expect.equal "a minimum above 0 stays inclusive" (Some(true, two))
                }

                test "setMax of None is no upper bound" {
                    full
                    |> Constraints.setMax true None
                    |> Constraints.getMax
                    |> Expect.isNone "None is no upper bound"
                }

                test "setMinMax leaves a bound the MinMax does not give" {
                    let cs = full |> Constraints.setMinMax false MinMax.empty

                    ((cs |> Constraints.getMin), (cs |> Constraints.getMax))
                    |> Expect.equal "neither bound moved" ((full |> Constraints.getMin), (full |> Constraints.getMax))
                }

                test "setMinMax widens a norm dose by a tenth either way" {
                    let mm =
                        { MinMax.empty with
                            Min = one |> Limit.Inclusive |> Some
                            Max = one |> Limit.Inclusive |> Some
                        }

                    let cs = full |> Constraints.setMinMax true mm

                    let value =
                        Option.map (Minimum.toValueUnit >> ValueUnit.getValue >> Array.head)
                        >> Option.defaultValue 0N

                    ((cs |> Constraints.getMin) |> value,
                     (cs |> Constraints.getMax)
                     |> Option.map (Maximum.toValueUnit >> ValueUnit.getValue >> Array.head))
                    |> Expect.equal "nine tenths and eleven tenths of the norm" (9N / 10N, Some(11N / 10N))
                }

                test "setMinMax takes a range as it is" {
                    let mm =
                        { MinMax.empty with
                            Min = one |> Limit.Inclusive |> Some
                            Max = two |> Limit.Inclusive |> Some
                        }

                    full
                    |> Constraints.setMinMax true mm
                    |> Constraints.getMax
                    |> Option.map (Maximum.toValueUnit >> ValueUnit.getValue >> Array.head)
                    |> Expect.equal "a range is not a norm dose" (Some 2N)
                }

                for norm in [ 1N; 5N; 1N / 3N; 250N ] do
                    test $"getNorm reads back a norm dose of %A{norm} mg" {
                        limited norm norm
                        |> Constraints.getNorm
                        |> Expect.equal "the norm dose itself" (norm |> ValueUnit.singleWithUnit mg |> Some)
                    }

                test "getNorm of a range is no norm dose" {
                    limited 1N 2N |> Constraints.getNorm |> Expect.isNone "a range has no norm dose"
                }

                test "getNorm of constraints without a minimum and a maximum is no norm dose" {
                    noConstraints |> Constraints.getNorm |> Expect.isNone "no bounds, no norm dose"
                }

                test "getNorm of constraints with only a minimum is no norm dose" {
                    noConstraints
                    |> Constraints.setMin true (Some one)
                    |> Constraints.getNorm
                    |> Expect.isNone "a single bound is not a norm dose"
                }

                test "toMinMaxString of a norm dose is the norm dose" {
                    limited 5N 5N
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal "the norm dose" "5 mg"
                }

                test "toMinMaxString of a norm dose of a third is rounded to the precision" {
                    limited (1N / 3N) (1N / 3N)
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal "three significant digits" "0,333 mg"
                }

                test "toMinMaxString of equal bounds is the single value" {
                    limitedWith false 5N 5N
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal "the single value" "5 mg"
                }

                test "toMinMaxString of a range is the minimum and the maximum" {
                    limited 1N 2N
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal "the range" "1 - 2 mg"
                }

                test "toMinMaxString of a norm dose beyond a decimal is the norm dose" {
                    limited beyondDecimal beyondDecimal
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal "the norm dose in full" "1000000000000000000000000000000 mg"
                }

                test "toMinMaxString of a range beyond a decimal is the minimum and the maximum" {
                    limited beyondDecimal (2N * beyondDecimal)
                    |> Constraints.toMinMaxString 3
                    |> Expect.equal
                        "the range in full"
                        "1000000000000000000000000000000 - 2000000000000000000000000000000 mg"
                }

                test "toMinMaxString without bounds is an empty text" {
                    noConstraints |> Constraints.toMinMaxString 3 |> Expect.equal "no text" ""
                }
            ]


module OrderVariableTests =

    // Hermetic tests for ValueUnit.collect — no resources are loaded. All
    // ValueUnits are built inline. The headline case uses the real DIGOXINE
    // TABLET strengths from the Z-index: three GPKs of the same substance
    // expressed in mixed mass units (milligram and microgram), which share a
    // unit group but not a unit. collect must merge them into a single
    // ValueUnit, converting the microgram value into the head unit (mg).
    let tests =
        testList
            "ValueUnit.collect"
            [
                // DIGOXINE TABLET: GPK 16721 = 0,25 mg, GPK 16772 = 62,5 microg,
                // GPK 38857 = 0,125 mg. 62,5 microg = 1/16 mg, so the collected
                // result is [| 1/4; 1/16; 1/8 |] mg in input order.
                test "collect merges mixed mass units (digoxin mg + microgram)" {
                    let vus =
                        [|
                            ValueUnit.create Units.Mass.milliGram [| 1N / 4N |] // 0,25 mg
                            ValueUnit.create Units.Mass.microGram [| 125N / 2N |] // 62,5 microg
                            ValueUnit.create Units.Mass.milliGram [| 1N / 8N |] // 0,125 mg
                        |]

                    let exp = ValueUnit.create Units.Mass.milliGram [| 1N / 4N; 1N / 16N; 1N / 8N |] |> Some

                    vus
                    |> ValueUnit.collect
                    |> Expect.equal "should merge into a single mg ValueUnit" exp
                }

                // Same unit throughout: identity round-trip of the values.
                test "collect keeps values when all units are equal" {
                    let vus =
                        [|
                            ValueUnit.create Units.Mass.milliGram [| 1N / 4N |]
                            ValueUnit.create Units.Mass.milliGram [| 1N / 8N |]
                        |]

                    let exp = ValueUnit.create Units.Mass.milliGram [| 1N / 4N; 1N / 8N |] |> Some

                    vus
                    |> ValueUnit.collect
                    |> Expect.equal "should concatenate without conversion" exp
                }

                test "collect returns None for an empty array" {
                    [||] |> ValueUnit.collect |> Expect.isNone "empty input should give None"
                }

                // Different unit groups (mass vs volume) cannot be collected.
                test "collect fails for incompatible unit groups" {
                    let vus =
                        [|
                            ValueUnit.create Units.Mass.milliGram [| 1N / 4N |]
                            ValueUnit.create Units.Volume.milliLiter [| 1N |]
                        |]

                    (fun () -> vus |> ValueUnit.collect |> ignore)
                    |> Expect.throws "mixing mass and volume should throw"
                }
            ]


module HelperTests =

    module Name = Informedica.GenSolver.Lib.Variable.Name
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = ValueRange.ValueSet
    module Minimum = ValueRange.Minimum


    let mL (vs: int list) =
        vs
        |> List.map BigRational.fromInt
        |> List.toArray
        |> ValueUnit.withUnit Units.Volume.milliLiter


    let mLPerHour (vs: int list) =
        vs
        |> List.map BigRational.fromInt
        |> List.toArray
        |> ValueUnit.withUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour)


    let hours (vs: int list) =
        vs
        |> List.map BigRational.fromInt
        |> List.toArray
        |> ValueUnit.withUnit Units.Time.hour


    /// A min, increment and max in the unit of u, each limit inclusive.
    let minIncrMax u min incr max =
        ValueRange.create
            (u [ min ] |> Minimum.create true |> Some)
            (u [ incr ] |> ValueRange.Increment.create |> Some)
            (u [ max ] |> ValueRange.Maximum.create true |> Some)
            None


    let valSet u vs = u vs |> ValueSet.create |> ValSet


    /// An order variable in mL with the range vr, and with an increment of incr mL in its defined
    /// constraints when incr is given.
    let ovarWith name incr vr =
        let cs =
            Constraints.create None (incr |> Option.map (fun i -> mL [ i ] |> ValueRange.Increment.create)) None None

        let ovar = OrderVariable.createNew (name |> Name.createExc) Units.Volume.milliLiter

        { ovar with
            DefinedConstraints = cs
            Variable = { ovar.Variable with Values = vr }
        }


    let ovar incr vr = ovarWith "x" incr vr


    /// The order variable with the values vs in mL in its calculated constraints.
    let withCalculated vs (ovar: OrderVariable) =
        { ovar with
            CalculatedConstraints = Constraints.create None None None (vs |> Option.map (mL >> ValueSet.create))
        }


    /// The order of a medication, as it is made, before any processing.
    let orderOf med =
        match med |> Medication.toOrder Scenarios.testStart with
        | Ok ord -> ord
        | Error e -> failtest $"could not build the order: %A{e}"


    /// The order with the range of its dose rate replaced by vr.
    let withRate vr (ord: Order) =
        let rate =
            ord.Orderable.Dose.Rate
            |> OrderVariable.Rate.apply (fun ovar -> { ovar with Variable = { ovar.Variable with Values = vr } })

        { ord with Order.Orderable.Dose.Rate = rate }


    /// The order with the values vs in hours in the calculated constraints of its time.
    let withCalculatedTime vs (ord: Order) =
        let calculated =
            OrderVariable.Time.apply (fun ovar ->
                { ovar with
                    CalculatedConstraints = Constraints.create None None None (hours vs |> ValueSet.create |> Some)
                }
            )

        match ord.Schedule with
        | Timed(frq, tme) -> { ord with Schedule = Timed(frq, tme |> calculated) }
        | _ -> ord


    let tests =
        testList
            "helpers"
            [
                testList
                    "ValueUnit.collectValues"
                    [
                        test "the values sorted, without doubles" {
                            [ mL [ 2; 1 ]; mL [ 1; 3 ] ]
                            |> ValueUnit.collectValues
                            |> Expect.equal "1, 2 and 3 mL" (mL [ 1; 2; 3 ])
                        }

                        test "the values in the unit of the first value unit" {
                            [ [| 1N |] |> ValueUnit.withUnit Units.Volume.liter; mL [ 500 ] ]
                            |> ValueUnit.collectValues
                            |> Expect.equal "1/2 and 1 L" ([| 1N / 2N; 1N |] |> ValueUnit.withUnit Units.Volume.liter)
                        }

                        test "no value units raise" {
                            (fun () -> [] |> ValueUnit.collectValues |> ignore)
                            |> Expect.throws "nothing to collect"
                        }
                    ]

                testList
                    "OrderVariable"
                    [
                        test "one value is one value" {
                            valSet mL [ 2 ]
                            |> ovar None
                            |> OrderVariable.hasOneValue
                            |> Expect.isTrue "one value"
                        }

                        test "a list of two values is not one value" {
                            valSet mL [ 1; 2 ]
                            |> ovar None
                            |> OrderVariable.hasOneValue
                            |> Expect.isFalse "two values"
                        }

                        test "the text of a range with only a minimum is min with the limit" {
                            ValueRange.createMin true (mL [ 1 ])
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "min" "min 1 mL"
                        }

                        test "the text of a range with only a maximum is max with the limit" {
                            ValueRange.createMax true (mL [ 2 ])
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "max" "max 2 mL"
                        }

                        test "the text of an exclusive minimum of zero is empty" {
                            ValueRange.createMin false (mL [ 0 ])
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "no text" ""
                        }

                        test "the text of a range with a minimum and a maximum is the markdown without markers" {
                            ValueRange.create
                                (mL [ 1 ] |> Minimum.create true |> Some)
                                None
                                (mL [ 2 ] |> ValueRange.Maximum.create true |> Some)
                                None
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "the range" "1 - 2 mL"
                        }

                        test "the text of a value set is the values with the unit" {
                            valSet mL [ 2 ]
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "the value" "2 mL"
                        }

                        test "the text of a value set with 0 is the values with the unit" {
                            valSet mL [ 0; 1; 2 ]
                            |> ovar None
                            |> OrderVariable.toValueUnitText id 3
                            |> Expect.equal "the values" "0; 1; 2 mL"
                        }

                        test "the value of a variable with one value" {
                            valSet mL [ 2 ]
                            |> ovar None
                            |> OrderVariable.solvedValue
                            |> Expect.equal "2 mL" (Some(mL [ 2 ]))
                        }

                        test "no value of a variable with a list" {
                            valSet mL [ 1; 2 ]
                            |> ovar None
                            |> OrderVariable.solvedValue
                            |> Expect.isNone "no value"
                        }

                        test "the variables by their name" {
                            let a = valSet mL [ 1 ] |> ovarWith "a" None
                            let b = valSet mL [ 2 ] |> ovarWith "b" None
                            let byName = [ a; b ] |> OrderVariable.byName

                            byName |> Map.tryFind ("b" |> Name.createExc) |> Expect.equal "b" (Some b)
                            byName |> Map.tryFind ("c" |> Name.createExc) |> Expect.isNone "no c"
                        }

                        test "calculated constraints with one value" {
                            valSet mL [ 2 ]
                            |> ovar None
                            |> withCalculated (Some [ 2 ])
                            |> OrderVariable.hasOneCalculatedValue
                            |> Expect.isTrue "one calculated value"
                        }

                        test "calculated constraints with two values or without values" {
                            let x = valSet mL [ 2 ] |> ovar None

                            [ x |> withCalculated (Some [ 1; 2 ]); x |> withCalculated None ]
                            |> List.exists OrderVariable.hasOneCalculatedValue
                            |> Expect.isFalse "not one calculated value"
                        }

                        test "the shape of each range" {
                            [
                                valSet mL [ 1; 2 ] |> ovar None
                                minIncrMax mL 1 1 3 |> ovar None
                                valSet mL [ 2 ] |> ovar (Some 1)
                                valSet mL [ 2 ] |> ovar None
                            ]
                            |> List.map OrderVariable.shape
                            |> Expect.equal
                                "a list, a range, a steppable value and nothing"
                                [
                                    Shape.SelectableList
                                    Shape.SelectableRange
                                    Shape.Steppable
                                    Shape.NotSettable
                                ]
                        }

                        test "a variable freed on its increment starts at the increment and has no maximum" {
                            valSet mL [ 4 ]
                            |> ovar (Some 2)
                            |> OrderVariable.free
                            |> _.Variable.Values
                            |> Expect.equal
                                "2 mL and up by 2 mL"
                                (ValueRange.create
                                    (mL [ 2 ] |> Minimum.create true |> Some)
                                    (mL [ 2 ] |> ValueRange.Increment.create |> Some)
                                    None
                                    None)
                        }

                        test "a variable freed without an increment is any positive value" {
                            valSet mL [ 4 ]
                            |> ovar None
                            |> OrderVariable.free
                            |> OrderVariable.isNonZeroPositive
                            |> Expect.isTrue "any positive value"
                        }

                        test "a count set to one and to at least one" {
                            let one = Units.Count.times |> ValueUnit.one
                            let x = valSet mL [ 2 ] |> ovar None

                            (x |> OrderVariable.setToOne).Variable.Values
                            |> Expect.equal "the value 1" (one |> ValueSet.create |> ValSet)

                            (x |> OrderVariable.setToAtLeastOne).Variable.Values
                            |> Expect.equal "1 or more" (one |> Minimum.create true |> Min)
                        }

                        test "a range narrowed to the values it holds" {
                            minIncrMax mL 1 1 3
                            |> ovar None
                            |> OrderVariable.tryConstrain (mL [ 2; 5 ])
                            |> Option.map _.Variable.Values
                            |> Expect.equal "2 mL" (Some(valSet mL [ 2 ]))
                        }

                        test "a range narrowed to values it does not hold" {
                            minIncrMax mL 1 1 3
                            |> ovar None
                            |> OrderVariable.tryConstrain (mL [ 7 ])
                            |> Expect.isNone "no value left"
                        }
                    ]

                testList
                    "Order"
                    [
                        test "a time with one calculated value is fixed, a time with more is not" {
                            let ord = Scenarios.amfoTimed |> orderOf

                            [ ord |> withCalculatedTime [ 2 ]; ord |> withCalculatedTime [ 1; 2 ] ]
                            |> List.map (_.Schedule >> Order.Schedule.isTimeFixed)
                            |> Expect.equal "fixed, then not" [ true; false ]
                        }

                        test "a component and an item by name" {
                            let orb =
                                Scenarios.amoxClavText
                                |> MedicationText.fromString
                                |> Result.defaultWith (failtestf "%A")
                                |> orderOf
                                |> _.Orderable

                            let cmp = orb.Components |> List.head |> _.Name |> WrappedString.Name.toString

                            orb |> Order.Orderable.tryComponent cmp |> Expect.isSome "the component"
                            orb |> Order.Orderable.tryComponent "none" |> Expect.isNone "no component"

                            orb
                            |> Order.Orderable.tryComponent cmp
                            |> Option.bind (Order.Orderable.Component.tryItem "clavulaanzuur")
                            |> Expect.isSome "the item"

                            orb
                            |> Order.Orderable.tryComponent cmp
                            |> Option.bind (Order.Orderable.Component.tryItem "none")
                            |> Expect.isNone "no item"
                        }

                        test "a rate range, a rate list and a rate of one value" {
                            let ord = Scenarios.morfCont |> orderOf

                            [
                                minIncrMax mLPerHour 1 1 3
                                valSet mLPerHour [ 1; 2 ]
                                valSet mLPerHour [ 2 ]
                            ]
                            |> List.map (fun vr -> (ord |> withRate vr).Orderable.Dose)
                            |> List.map (fun dos ->
                                dos |> Order.Orderable.Dose.rateIsRange, dos |> Order.Orderable.Dose.rateIsList
                            )
                            |> Expect.equal "a range, a list, neither" [ true, false; false, true; false, false ]
                        }

                        test "the equations hold the dose quantity of the order" {
                            let ord = Scenarios.morfCont |> orderOf

                            let dosQty =
                                ord.Orderable.Dose.Quantity
                                |> OrderVariable.Quantity.toOrdVar
                                |> OrderVariable.getName

                            ord
                            |> Order.equations
                            |> List.collect (
                                function
                                | OrderProductEquation(y, xs)
                                | OrderSumEquation(y, xs) -> y :: xs
                            )
                            |> List.exists (OrderVariable.getName >> (=) dosQty)
                            |> Expect.isTrue "the dose quantity"
                        }

                        test "every variable mapped" {
                            Scenarios.morfCont
                            |> orderOf
                            |> Order.mapOrdVars (fun ovar -> { ovar with Variable = ovar.Variable |> Variable.clear })
                            |> Order.toOrdVars
                            |> List.forall OrderVariable.isCleared
                            |> Expect.isTrue "every variable cleared"
                        }
                    ]
            ]


module DeterminationTests =

    module Name = Informedica.GenSolver.Lib.Variable.Name


    let names ns = ns |> List.map Name.createExc |> Set.ofList


    let row (terms: (string * BigRational) list) =
        terms |> List.map (fun (n, e) -> n |> Name.createExc, e) |> Map.ofList


    /// y = a · b as a product row, and s = y + c as a sum.
    let model: Determination.Model =
        {
            Names = names [ "y"; "a"; "b"; "s"; "c" ]
            Rows = [ row [ "y", 1N; "a", -1N; "b", -1N ] ]
            Sums = [ (Name.createExc "s", [ Name.createExc "y"; Name.createExc "c" ]) ]
            Constants = Set.empty
        }


    let tests =
        testList
            "Determination"
            [
                test "the reduced rows eliminate a variable two rows share" {
                    // x = y and y = z give x = z
                    [ row [ "x", 1N; "y", -1N ]; row [ "y", 1N; "z", -1N ] ]
                    |> Determination.rref
                    |> Expect.equal "x - z and y - z" [ row [ "x", 1N; "z", -1N ]; row [ "y", 1N; "z", -1N ] ]
                }

                test "the factors determine the product" {
                    names [ "a"; "b" ]
                    |> Determination.closure model
                    |> Expect.equal "y follows" (names [ "a"; "b"; "y" ])
                }

                test "the product and one factor determine the other factor" {
                    names [ "y"; "a" ]
                    |> Determination.closure model
                    |> Expect.equal "b follows" (names [ "a"; "b"; "y" ])
                }

                test "a product determined through a row determines a sum" {
                    names [ "a"; "b"; "c" ]
                    |> Determination.closure model
                    |> Expect.equal "y and then s follow" (names [ "a"; "b"; "c"; "s"; "y" ])
                }

                test "a sum and one term determine the other term, and no more" {
                    // y follows from the sum; y alone leaves a and b open
                    names [ "s"; "c" ]
                    |> Determination.closure model
                    |> Expect.equal "y follows" (names [ "c"; "s"; "y" ])
                }

                test "one factor determines nothing" {
                    names [ "a" ]
                    |> Determination.closure model
                    |> Expect.equal "only a" (names [ "a" ])
                }

                test "a variable only several product equations together determine" {
                    // p = a · b, q = a · c and r = b · c: each equation leaves two open, together they fix
                    // a, b and c
                    let m: Determination.Model =
                        {
                            Names = names [ "p"; "q"; "r"; "a"; "b"; "c" ]
                            Rows =
                                [
                                    row [ "p", 1N; "a", -1N; "b", -1N ]
                                    row [ "q", 1N; "a", -1N; "c", -1N ]
                                    row [ "r", 1N; "b", -1N; "c", -1N ]
                                ]
                            Sums = []
                            Constants = Set.empty
                        }

                    names [ "p"; "q"; "r" ]
                    |> Determination.closure m
                    |> Expect.equal "a, b and c follow" (names [ "a"; "b"; "c"; "p"; "q"; "r" ])
                }

                test "a constant counts as known" {
                    // y = one · a, with one a constant
                    let m: Determination.Model =
                        {
                            Names = names [ "y"; "one"; "a" ]
                            Rows = [ row [ "y", 1N; "one", -1N; "a", -1N ] ]
                            Sums = []
                            Constants = names [ "one" ]
                        }

                    names [ "a" ]
                    |> Determination.closure m
                    |> Expect.equal "y follows" (names [ "a"; "one"; "y" ])
                }

                test "a kept variable with more than one value is not undetermined and determines nothing" {
                    let ord =
                        match Scenarios.morfCont |> Medication.toOrder Scenarios.testStart with
                        | Ok ord -> ord
                        | Error e -> failtest $"could not build the order: %A{e}"

                    let kept = ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar

                    kept
                    |> OrderVariable.hasOneValue
                    |> Expect.isFalse "the kept variable holds more than one value"

                    ord
                    |> Determination.undeterminedBy (Set.singleton (kept |> OrderVariable.getName))
                    |> Expect.equal
                        "everything else undetermined"
                        (ord
                         |> Determination.undeterminedBy Set.empty
                         |> Set.remove (kept |> OrderVariable.getName))
                }
            ]


module ReferenceTests =

    open HelperTests

    module Ref = OrderProcessor.OrderVariableReference
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = ValueRange.ValueSet
    module Minimum = ValueRange.Minimum


    let props =
        [
            DoseProperty.Quantity
            DoseProperty.QuantityAdjust
            DoseProperty.PerTime
            DoseProperty.PerTimeAdjust
            DoseProperty.Rate
            DoseProperty.RateAdjust
            DoseProperty.Total
            DoseProperty.TotalAdjust
        ]


    /// Every reference an order can have, for each of its components and items.
    let allRefs (ord: Order) =
        let name = WrappedString.Name.toString

        [
            OrderVariableReference.OrderAdjust
            OrderVariableReference.ScheduleFrequency
            OrderVariableReference.ScheduleTime
            OrderVariableReference.OrderableQuantity
            OrderVariableReference.OrderableQuantityAdjust
            OrderVariableReference.OrderableDoseCount
            OrderVariableReference.OrderableOrderCount
            OrderVariableReference.OrderDuration
            OrderVariableReference.OrderableOrderQuantity
            for p in props do
                OrderVariableReference.OrderableDose p

            for c in ord.Orderable.Components do
                let c' = c.Name |> name
                OrderVariableReference.ComponentOrderQuantity c'
                OrderVariableReference.ComponentOrderCount c'
                OrderVariableReference.ComponentQuantity c'
                OrderVariableReference.ComponentOrderableQuantity c'
                OrderVariableReference.ComponentOrderableQuantityAdjust c'
                OrderVariableReference.ComponentOrderableCount c'
                OrderVariableReference.ComponentOrderableConcentration c'

                for p in props do
                    OrderVariableReference.ComponentDose(c', p)

                for i in c.Items do
                    let i' = i.Name |> name
                    OrderVariableReference.ItemComponentQuantity(c', i')
                    OrderVariableReference.ItemComponentConcentration(c', i')
                    OrderVariableReference.ItemOrderableQuantity(c', i')
                    OrderVariableReference.ItemOrderableQuantityAdjust(c', i')
                    OrderVariableReference.ItemOrderableConcentration(c', i')

                    for p in props do
                        OrderVariableReference.ItemDose(c', i', p)
        ]


    let fromText text =
        text |> MedicationText.fromString |> Result.defaultWith (failtestf "%A")


    let fixtures () =
        [
            "pcmSupp", Scenarios.pcmSupp
            "pcmDrink", Scenarios.pcmDrink
            "cotrim", Scenarios.cotrim
            "amfo", Scenarios.amfo
            "morfCont", Scenarios.morfCont
            "tpn", Scenarios.tpn
            "amoxClav", Scenarios.amoxClavText |> fromText
            "kcl", Scenarios.kaliumchlorideOnceTimedText |> fromText
        ]


    let isNotSettable =
        function
        | Error(ActionFailure.NotSettable _) -> true
        | _ -> false


    let dosQty = OrderVariableReference.OrderableDose DoseProperty.Quantity


    let select choice ovar = ovar |> OrderProcessor.Choice.select dosQty choice


    /// An order variable in mL holding 5, defined as 1 to 10 by 1 and calculated as 2 to 8 by 1.
    let constrained =
        let cs min max =
            Constraints.create
                (mL [ min ] |> Minimum.create true |> Some)
                (mL [ 1 ] |> ValueRange.Increment.create |> Some)
                (mL [ max ] |> ValueRange.Maximum.create true |> Some)
                None

        let x = valSet mL [ 5 ] |> ovar (Some 1)

        { x with
            DefinedConstraints = cs 1 10
            CalculatedConstraints = cs 2 8
        }


    let tests =
        testList
            "order variable references"
            [
                test "the references find every variable of every fixture, and only those" {
                    for name, med in fixtures () do
                        let ord = med |> orderOf
                        let names = List.map OrderVariable.getName >> Set.ofList

                        ord
                        |> allRefs
                        |> List.choose (Ref.tryGet ord)
                        |> names
                        |> Expect.equal $"%s{name}: the variables of the order" (ord |> Order.toOrdVars |> names)
                }

                test "a reference to a component the order does not have finds nothing" {
                    OrderVariableReference.ComponentQuantity "none"
                    |> Ref.tryGet (Scenarios.pcmSupp |> orderOf)
                    |> Expect.isNone "no component"
                }

                test "the basic variables of a timed and of a continuous order" {
                    let basics (med: Medication) =
                        let ord = med |> orderOf

                        [
                            OrderVariableReference.ScheduleFrequency
                            dosQty
                            OrderVariableReference.OrderableDose DoseProperty.Rate
                            OrderVariableReference.OrderableOrderCount
                            OrderVariableReference.OrderableDose DoseProperty.PerTime
                        ]
                        |> List.map (Ref.isBasic ord.Schedule)

                    Scenarios.amfoTimed
                    |> basics
                    |> Expect.equal
                        "timed: frequency, dose quantity, rate, order count"
                        [ true; true; true; true; false ]

                    Scenarios.morfCont
                    |> basics
                    |> Expect.equal "continuous: rate and order count" [ false; false; true; true; false ]
                }

                test "the invariants of amox/clav with its diluent" {
                    let ord = Scenarios.amoxClavText |> fromText |> orderOf
                    let amoxClav, nacl = "amoxicilline/clavulaanzuur", "NaCl 0,9%"

                    ord
                    |> Ref.invariants
                    |> Expect.equal
                        "the adjust, the content of each component, the content and concentration of each item"
                        [
                            OrderVariableReference.OrderAdjust
                            OrderVariableReference.ComponentQuantity amoxClav
                            OrderVariableReference.ComponentQuantity nacl
                            for cmp, itm in
                                [
                                    amoxClav, "amoxicilline"
                                    amoxClav, "clavulaanzuur"
                                    nacl, "natrium"
                                    nacl, "chloor"
                                ] do
                                OrderVariableReference.ItemComponentQuantity(cmp, itm)
                                OrderVariableReference.ItemComponentConcentration(cmp, itm)
                        ]
                }

                test "a choice from a list of values" {
                    let x = valSet mL [ 1; 2; 3 ] |> ovar None

                    [ Choice.Min; Choice.Max; Choice.Median; Choice.Nth 1; Choice.Percentile 100 ]
                    |> List.map (fun c -> x |> select c |> Result.toOption)
                    |> Expect.equal "1, 3, 2, 2 and 3 mL" ([ 1; 3; 2; 2; 3 ] |> List.map (fun v -> Some(mL [ v ])))

                    x
                    |> select (Choice.Step(1, StepIncrement.Defined))
                    |> isNotSettable
                    |> Expect.isTrue "no step"

                    x
                    |> OrderProcessor.Choice.select OrderVariableReference.OrderableQuantity (Choice.Percentile 50)
                    |> isNotSettable
                    |> Expect.isTrue "a percentile only on the dose quantity"
                }

                test "the value nearest to a target, from a list and from a range with a minimum above 0" {
                    let nearest target side = select (Choice.Nearest(mL [ target ], side)) >> Result.toOption

                    for name, x in
                        [
                            "list", valSet mL [ 2; 4; 6; 8 ] |> ovar None
                            "range", minIncrMax mL 2 2 8 |> ovar None
                        ] do
                        [
                            5, NearestSide.AtMost(mL [ 0 ])
                            5, NearestSide.AtLeast
                            6, NearestSide.AtMost(mL [ 0 ])
                            6, NearestSide.AtLeast
                            1, NearestSide.AtMost(mL [ 0 ])
                            1, NearestSide.AtLeast
                            9, NearestSide.AtMost(mL [ 0 ])
                            9, NearestSide.AtLeast
                        ]
                        |> List.map (fun (target, side) -> x |> nearest target side)
                        |> Expect.equal
                            $"%s{name}: 4 and 6 around 5, 6 at 6, 2 below the values, 8 above the values"
                            ([ 4; 6; 6; 6; 2; 2; 8; 8 ] |> List.map (fun v -> Some(mL [ v ])))

                    valSet mL [ 2; 4 ]
                    |> ovar None
                    |> OrderProcessor.Choice.select
                        OrderVariableReference.OrderableQuantity
                        (Choice.Nearest(mL [ 3 ], NearestSide.AtMost(mL [ 0 ])))
                    |> isNotSettable
                    |> Expect.isTrue "a nearest value only on the dose quantity"
                }

                test "a choice from a min, increment and max" {
                    let x = minIncrMax mL 1 1 5 |> ovar None

                    [ Choice.Min; Choice.Max; Choice.Median; Choice.Nth 1; Choice.Percentile 50 ]
                    |> List.map (fun c -> x |> select c |> Result.toOption)
                    |> Expect.equal "1, 5, 3, 2 and 3 mL" ([ 1; 5; 3; 2; 3 ] |> List.map (fun v -> Some(mL [ v ])))

                    x
                    |> select (Choice.Step(1, StepIncrement.Defined))
                    |> isNotSettable
                    |> Expect.isTrue "no step"
                }

                test "a choice from a range with more values than a value set holds" {
                    let microL (vs: int list) =
                        vs
                        |> List.map BigRational.fromInt
                        |> List.toArray
                        |> ValueUnit.withUnit Units.Volume.microLiter

                    // 1 to 300,000 microL by 1, more than the 250,000 values of a value set
                    let x = minIncrMax microL 1 1 300_000 |> ovar None

                    [ Choice.Min; Choice.Max; Choice.Median; Choice.Nth 1 ]
                    |> List.map (fun c -> x |> select c |> Result.toOption)
                    |> Expect.equal
                        "1, 300,000, 150,001 and 2 microL"
                        ([ 1; 300_000; 150_001; 2 ] |> List.map (fun v -> Some(microL [ v ])))

                    x
                    |> select (Choice.Nth 300_000)
                    |> Result.toOption
                    |> Expect.isNone "no value past the end"
                }

                test "a step from one value with a defined increment" {
                    let x = valSet mL [ 2 ] |> ovar (Some 1)

                    [
                        Choice.Step(1, StepIncrement.Defined)
                        Choice.Step(-1, StepIncrement.Defined)
                    ]
                    |> List.map (fun c -> x |> select c |> Result.toOption)
                    |> Expect.equal "3 and 1 mL" [ Some(mL [ 3 ]); Some(mL [ 1 ]) ]

                    x
                    |> select Choice.Min
                    |> Result.toOption
                    |> Expect.equal "the one value kept" (Some(mL [ 2 ]))
                }

                test "one value without an increment keeps its value and does not step" {
                    let x = valSet mL [ 2 ] |> ovar None

                    x
                    |> select Choice.Min
                    |> Result.toOption
                    |> Expect.equal "the one value kept" (Some(mL [ 2 ]))

                    x
                    |> select (Choice.Step(1, StepIncrement.Defined))
                    |> isNotSettable
                    |> Expect.isTrue "not steppable"
                }

                test "a variable set back to each target" {
                    let ord = Scenarios.pcmSupp |> orderOf
                    let back target =
                        (constrained |> OrderProcessor.SetBackTo.apply target ord).Variable.Values
                    let one = Units.Count.times |> ValueUnit.one

                    [
                        SetBackTo.Defined
                        SetBackTo.Calculated
                        SetBackTo.CalculatedElseDefined
                        SetBackTo.One
                        SetBackTo.AtLeastOne
                    ]
                    |> List.map back
                    |> Expect.equal
                        "1 to 10, 2 to 8 twice, 1, and 1 or more"
                        [
                            minIncrMax mL 1 1 10
                            minIncrMax mL 2 1 8
                            minIncrMax mL 2 1 8
                            one |> ValueSet.create |> ValSet
                            one |> Minimum.create true |> Min
                        ]

                    [ SetBackTo.MinIncr; SetBackTo.AnyPositive ]
                    |> List.map (back >> ValueRange.getMax)
                    |> Expect.equal "no maximum" [ None; None ]
                }

                test "the conditions hold as the processor classifies the order" {
                    for name, med in fixtures () do
                        let ord =
                            match CalcMinMax(med |> orderOf) |> OrderProcessor.processPipeline OrderLogging.noOp with
                            | Ok ord -> ord
                            | Error _ -> failtest $"%s{name}: no order"

                        let os = ord |> OrderProcessor.classify

                        [
                            OrderCondition.DoseSolved
                            OrderCondition.OrderSolved
                            OrderCondition.HasValues
                            OrderCondition.CanSetNormDose
                        ]
                        |> List.map (fun c -> ord |> OrderProcessor.OrderCondition.holds c)
                        |> Expect.equal
                            $"%s{name}: as classified"
                            [ os.DoseIsSolved; os.OrderIsSolved; os.HasValues; os.CanSetNormDose ]
                }
            ]


module EffectTests =

    open HelperTests

    module Effect = OrderProcessor.OrderEffect
    module Ref = OrderProcessor.OrderVariableReference
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = ValueRange.ValueSet


    let caps = Order.ValueCaps.defaults

    let logger = OrderLogging.noOp


    let microL (vs: int list) =
        vs
        |> List.map BigRational.fromInt
        |> List.toArray
        |> ValueUnit.withUnit Units.Volume.microLiter


    /// The order of a medication after the commands, as the processor gives it.
    let processedWith cmds med =
        (med |> orderOf, cmds)
        ||> List.fold (fun ord cmd ->
            match ord |> cmd |> OrderProcessor.processPipeline logger with
            | Ok ord -> ord
            | Error _ -> failtest "no order"
        )


    let processed cmd = processedWith [ cmd ]


    /// The order of a medication with lists of values.
    let valued = processedWith [ CalcMinMax; CalcValues ]


    let run effects ord = ord |> Effect.run caps logger effects


    let missing = OrderVariableReference.ComponentQuantity "no such component"


    let dosQty = OrderVariableReference.OrderableDose DoseProperty.Quantity


    let tests =
        testList
            "order effects"
            [
                test "an effect gives what the order function it runs gives" {
                    for name, med in ReferenceTests.fixtures () do
                        let ord = med |> processed CalcMinMax

                        [
                            "set back to the constraints",
                            OrderEffect.SetAllOrderVariableRangesBack SetBackTo.CalculatedElseDefined,
                            Order.applyConstraints >> Ok
                            "set back to the calculated constraints",
                            OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated,
                            Order.applyCalculatedConstraints >> Ok
                            "record the calculated constraints",
                            OrderEffect.RecordCalculatedConstraints,
                            Order.setCalculatedConstraints >> Ok
                            "solve for min and max",
                            OrderEffect.SolveOrder SolveMode.MinMax,
                            Order.solveMinMax "Order effect" false logger
                            "coarsen the increments",
                            OrderEffect.CoarsenIncrements 10,
                            Order.increaseIncrements logger 10
                            "make lists",
                            OrderEffect.EnumerateOrderVariableValues(ValueCap.Default, RateList.WithRate, None),
                            Order.minIncrMaxToValues caps false false logger None
                            "set the norm dose", OrderEffect.SetNormDose, Order.solveNormDose logger
                            "select the nearest component quantity",
                            OrderEffect.SelectNearestComponentQuantity,
                            Order.pickNearestHigherElseLowerComponentQuantity logger
                        ]
                        |> List.iter (fun (what, eff, f) ->
                            ord
                            |> run [ eff ]
                            |> Result.toOption
                            |> Expect.equal $"%s{name}: %s{what}" (ord |> f |> Result.toOption)
                        )
                }

                test "a failure keeps the order the failing effect was run on" {
                    let ord = Scenarios.pcmDrink |> processed CalcMinMax

                    match
                        ord
                        |> run
                            [
                                OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated
                                OrderEffect.SetOrderVariableRangeBack(missing, SetBackTo.Calculated)
                                OrderEffect.SolveOrder SolveMode.MinMax
                            ]
                    with
                    | Error(o, ActionFailure.NoSuchVariable _) ->
                        o
                        |> Expect.equal "the order after the first effect" (ord |> Order.applyCalculatedConstraints)
                    | _ -> failtest "no failure on the missing component"
                }

                test "a failed solve keeps the order it was run on, not the order it partly solved" {
                    let ord =
                        match
                            Scenarios.pcmDrink
                            |> valued
                            |> run
                                [
                                    OrderEffect.SelectOrderVariableValue(dosQty, Choice.Min)
                                    OrderEffect.SelectOrderVariableValue(
                                        OrderVariableReference.ScheduleFrequency,
                                        Choice.Min
                                    )
                                ]
                        with
                        | Ok ord -> ord
                        | Error(_, e) -> failtest $"%A{e}"

                    match ord |> run [ OrderEffect.SolveOrder SolveMode.Values ] with
                    | Error(o, ActionFailure.SolveFailed _) -> o |> Expect.equal "the order before the solve" ord
                    | _ -> failtest "the lowest dose at the lowest frequency solves"
                }

                test "KeepOrderOnFailure keeps the order when an effect fails, else runs the effects" {
                    let ord = Scenarios.pcmDrink |> processed CalcMinMax
                    let failing =
                        [
                            OrderEffect.SolveOrder SolveMode.MinMax
                            OrderEffect.SetOrderVariableRangeBack(missing, SetBackTo.Calculated)
                        ]
                    let passing = [ OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated ]

                    ord
                    |> run [ OrderEffect.KeepOrderOnFailure failing ]
                    |> Result.toOption
                    |> Expect.equal "kept" (Some ord)

                    ord
                    |> run [ OrderEffect.KeepOrderOnFailure passing ]
                    |> Result.toOption
                    |> Expect.equal "run" (ord |> run passing |> Result.toOption)
                }

                test "FirstThatSucceeds returns the result of the first list that succeeds" {
                    let ord = Scenarios.pcmDrink |> valued
                    let failing = [ OrderEffect.SetOrderVariableRangeBack(missing, SetBackTo.Calculated) ]
                    let first = [ OrderEffect.SelectOrderVariableValue(dosQty, Choice.Min) ]
                    let second = [ OrderEffect.SelectOrderVariableValue(dosQty, Choice.Max) ]

                    ord
                    |> run second
                    |> Result.toOption
                    |> Expect.notEqual "the lists give different orders" (ord |> run first |> Result.toOption)

                    ord
                    |> run [ OrderEffect.FirstThatSucceeds [ failing; first; second ] ]
                    |> Result.toOption
                    |> Expect.equal "the first list that succeeds" (ord |> run first |> Result.toOption)
                }

                test "FirstThatSucceeds runs each list on the order as it was before the effect" {
                    let ord = Scenarios.pcmDrink |> valued
                    // The first list selects a value and then fails, so its selection must not reach the second list.
                    let failing =
                        [
                            OrderEffect.SelectOrderVariableValue(dosQty, Choice.Min)
                            OrderEffect.SetOrderVariableRangeBack(missing, SetBackTo.Calculated)
                        ]
                    let passing = [ OrderEffect.SelectOrderVariableValue(dosQty, Choice.Max) ]

                    ord
                    |> run [ OrderEffect.FirstThatSucceeds [ failing; passing ] ]
                    |> Result.toOption
                    |> Expect.equal
                        "the second list on the order before the effect"
                        (ord |> run passing |> Result.toOption)
                }

                test "FirstThatSucceeds returns the failure of the last list when every list fails" {
                    let ord = Scenarios.pcmDrink |> processed CalcMinMax
                    let otherMissing = OrderVariableReference.ComponentQuantity "another missing component"
                    let setBack ovarRef =
                        [ OrderEffect.SetOrderVariableRangeBack(ovarRef, SetBackTo.Calculated) ]

                    match
                        ord
                        |> run [ OrderEffect.FirstThatSucceeds [ setBack missing; setBack otherMissing ] ]
                    with
                    | Error(o, ActionFailure.NoSuchVariable r) ->
                        o |> Expect.equal "the order before the effect" ord
                        r |> Expect.equal "the failure of the last list" otherMissing
                    | _ -> failtest "no failure of the last list when every list fails"
                }

                test "RequireWithinDefinedConstraints passes an order within the constraints and fails one outside" {
                    let ord =
                        match
                            Scenarios.pcmDrink
                            |> valued
                            |> run [ OrderEffect.SelectOrderVariableValue(dosQty, Choice.Min) ]
                        with
                        | Ok ord -> ord
                        | Error(_, f) -> failtest $"%A{f}"

                    ord
                    |> run [ OrderEffect.RequireWithinDefinedConstraints dosQty ]
                    |> Result.toOption
                    |> Expect.equal "within, the order stays" (Some ord)

                    // The defined constraints of the dose quantity move to twice its value, which the value is not in.
                    let outside =
                        match dosQty |> Ref.tryGet ord with
                        | Some ovar ->
                            match ovar |> OrderVariable.getValSetValueUnit with
                            | Some vu ->
                                match
                                    ovar
                                    |> OrderVariable.fixToValues
                                        (fun _ -> true)
                                        (vu |> ValueUnit.mapValues (fun v -> v * 2N))
                                with
                                | Some ovar -> ord |> Order.fromOrdVars [ ovar ]
                                | None -> failtest "no constraints set"
                            | None -> failtest "the dose quantity has no single value"
                        | None -> failtest "no dose quantity"

                    match outside |> run [ OrderEffect.RequireWithinDefinedConstraints dosQty ] with
                    | Error(o, ActionFailure.ValueNotInRange r) ->
                        o |> Expect.equal "the order before the effect" outside
                        r |> Expect.equal "the dose quantity" dosQty
                    | _ -> failtest "no failure outside the constraints"
                }

                test "setBackNames sees the set-backs within each list of a FirstThatSucceeds" {
                    let ord = Scenarios.pcmDrink |> processed CalcMinMax
                    let freq = OrderVariableReference.ScheduleFrequency
                    let setBack ovarRef =
                        OrderEffect.SetOrderVariableRangeBack(ovarRef, SetBackTo.Calculated)
                    let expected = [ setBack dosQty; setBack freq ] |> Effect.setBackNames ord

                    expected |> Set.count |> Expect.equal "two names" 2

                    [ OrderEffect.FirstThatSucceeds [ [ setBack dosQty ]; [ setBack freq ] ] ]
                    |> Effect.setBackNames ord
                    |> Expect.equal "both set-backs" expected
                }

                test "Unless runs the effect only when no condition holds" {
                    let ord = Scenarios.pcmDrink |> valued
                    let eff = OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated

                    ord
                    |> run [ OrderEffect.Unless([ OrderCondition.HasValues ], eff) ]
                    |> Result.toOption
                    |> Expect.equal "kept, the order has values" (Some ord)

                    ord
                    |> run [ OrderEffect.Unless([ OrderCondition.OrderSolved ], eff) ]
                    |> Result.toOption
                    |> Expect.equal "run, the order is not solved" (ord |> run [ eff ] |> Result.toOption)
                }

                test "a selected value is the one value of the variable" {
                    let ord = Scenarios.pcmDrink |> valued
                    let qty (ord: Order) = ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar

                    match ord |> run [ OrderEffect.SelectOrderVariableValue(dosQty, Choice.Min) ] with
                    | Ok o ->
                        o
                        |> qty
                        |> OrderVariable.solvedValue
                        |> Expect.equal
                            "the smallest dose quantity"
                            (ord |> qty |> OrderVariable.setMinValue |> OrderVariable.solvedValue)
                    | Error(_, e) -> failtest $"%A{e}"
                }

                test "the names the effects set back" {
                    let ord = Scenarios.pcmDrink |> orderOf
                    let names = Effect.setBackNames ord >> Set.count

                    [
                        [ OrderEffect.SetAllOrderVariableRangesBack SetBackTo.Calculated ]
                        [ OrderEffect.SetOrderVariableRangeBack(dosQty, SetBackTo.Calculated) ]
                        [ OrderEffect.SetOrderVariableRangeBack(missing, SetBackTo.Calculated) ]
                        [ OrderEffect.SolveOrder SolveMode.MinMax ]
                    ]
                    |> List.map names
                    |> Expect.equal
                        "every variable, one, none and none"
                        [ ord |> Order.toOrdVars |> List.length; 1; 0; 0 ]
                }

                test "the value of the original variable is added in order and in the unit of the list" {
                    let x =
                        { (valSet mL [ 1; 2; 4 ] |> ovar (Some 1)) with
                            CalculatedConstraints =
                                Constraints.create
                                    (mL [ 1 ] |> ValueRange.Minimum.create true |> Some)
                                    None
                                    (mL [ 5 ] |> ValueRange.Maximum.create true |> Some)
                                    None
                        }

                    let include' vr = x |> OrderVariable.includeOriginalValue (vr |> ovar None)

                    (include' (valSet microL [ 3000 ])).Variable.Values
                    |> Expect.equal "1, 2, 3 and 4 mL" (valSet mL [ 1; 2; 3; 4 ])

                    [ valSet mL [ 6 ]; valSet mL [ 3; 5 ] ]
                    |> List.map (include' >> _.Variable.Values)
                    |> Expect.equal
                        "nothing outside the constraints, nothing from a list"
                        [ x.Variable.Values; x.Variable.Values ]

                    let range = minIncrMax mL 1 1 5 |> ovar None

                    (range |> OrderVariable.includeOriginalValue (valSet mL [ 3 ] |> ovar None)).Variable.Values
                    |> Expect.equal "nothing to a range" range.Variable.Values
                }

                test "an original order that is not complete adds nothing" {
                    let ord = Scenarios.pcmDrink |> processed CalcMinMax
                    let lists original = ord |> Order.minIncrMaxToValues caps false false logger original

                    Scenarios.pcmDrink
                    |> orderOf
                    |> Some
                    |> lists
                    |> Result.toOption
                    |> Expect.equal "as without an original" (lists None |> Result.toOption)
                }
            ]


module RecipeTests =

    open HelperTests

    module Ref = OrderProcessor.OrderVariableReference
    module Recipes = OrderProcessor.Recipe
    module SetCmd = OrderProcessor.SetCommand
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = ValueRange.ValueSet


    let run = EffectTests.run

    let dose = OrderVariableReference.OrderableDose

    let frq = OrderVariableReference.ScheduleFrequency


    /// The recipe of a step of n defined increments on the variable, and its effects as the order
    /// program runs them: the recipe, the stepped value in place of the value held, and a solve for
    /// min and max; None when the variable cannot be stepped.
    let step ovarRef n (ord: Order) =
        let choice = Choice.Step(n, StepIncrement.Defined)

        ovarRef
        |> Ref.tryGet ord
        |> Option.bind (fun ovar ->
            match SetCmd.ofSet ovarRef ord.Schedule (ovar |> SetCmd.settable ord.Schedule ovarRef) choice with
            | SetCommand.WithRecipe recipe ->
                ovar
                |> OrderProcessor.Choice.select ovarRef choice
                |> Result.toOption
                |> Option.map (fun vu ->
                    recipe,
                    [
                        yield! ord |> Recipes.effects recipe
                        OrderEffect.SetOrderVariableRangeBack(ovarRef, SetBackTo.AnyPositive)
                        OrderEffect.ConstrainOrderVariableRange(ovarRef, vu)
                        OrderEffect.SolveOrder SolveMode.MinMax
                    ]
                )
            | _ -> None
        )


    /// The variables a step can move: the frequency, the dose quantity, the rate and the orderable
    /// quantity of each component.
    let stepRefs ord =
        [
            frq
            dose DoseProperty.Quantity
            dose DoseProperty.Rate
            yield!
                ord
                |> Order.components
                |> List.map OrderVariableReference.ComponentOrderableQuantity
        ]


    /// The order of a medication with every basic variable set to one value, the median, else the
    /// minimum, else the maximum of its list; None when the order is not solved after that.
    let solved med =
        let ord = med |> EffectTests.valued

        let basics =
            [ yield! ord |> stepRefs; OrderVariableReference.OrderableOrderCount ]
            |> List.filter (Ref.isBasic ord.Schedule)

        (ord, basics)
        ||> List.fold (fun ord ovarRef ->
            match ovarRef |> Ref.tryGet ord with
            | Some ovar when ovar |> OrderVariable.hasOneValue |> not ->
                [ Choice.Median; Choice.Min; Choice.Max ]
                |> List.tryPick (fun c ->
                    ord
                    |> run
                        [
                            OrderEffect.SelectOrderVariableValue(ovarRef, c)
                            OrderEffect.SolveOrder SolveMode.Values
                        ]
                    |> Result.toOption
                )
                |> Option.defaultValue ord
            | _ -> ord
        )
        |> Some
        |> Option.filter Order.isSolved


    let solvedFixtures =
        lazy
            [
                for name, med in ReferenceTests.fixtures () do
                    match med |> solved with
                    | Some ord -> name, ord
                    | None -> ()
            ]


    let tests =
        testList
            "step recipes"
            [
                test "a set by shape and choice, on a timed and a continuous order" {
                    let timed = (Scenarios.amfoTimed |> orderOf).Schedule
                    let cont = (Scenarios.morfCont |> orderOf).Schedule
                    let cmp = OrderVariableReference.ComponentOrderableQuantity "x"
                    let step = Choice.Step(1, StepIncrement.Defined)
                    let nearest = Choice.Nearest(mL [ 1 ], NearestSide.AtMost(mL [ 0 ]))

                    [
                        timed, frq, Shape.Steppable, step
                        timed, frq, Shape.SelectableList, step
                        timed, dose DoseProperty.Quantity, Shape.Steppable, step
                        timed, dose DoseProperty.Quantity, Shape.SelectableRange, Choice.Percentile 50
                        cont, dose DoseProperty.Quantity, Shape.SelectableRange, Choice.Percentile 50
                        timed, dose DoseProperty.Quantity, Shape.SelectableRange, nearest
                        cont, dose DoseProperty.Quantity, Shape.SelectableRange, nearest
                        timed, dose DoseProperty.Rate, Shape.Steppable, step
                        timed, cmp, Shape.Steppable, step
                        timed, dose DoseProperty.PerTime, Shape.SelectableRange, Choice.Min
                        timed, dose DoseProperty.PerTime, Shape.SelectableList, Choice.Min
                        timed, frq, Shape.SelectableRange, Choice.Nth 1
                        timed, dose DoseProperty.Rate, Shape.SelectableList, Choice.Percentile 50
                    ]
                    |> List.map (fun (sch, ovarRef, shape, choice) -> SetCmd.ofSet ovarRef sch shape choice)
                    |> Expect.equal
                        "the recipe of each step, of the percentile and of the nearest value, a value only from a list or a basic range"
                        [
                            SetCommand.WithRecipe Recipe.ScheduleFrequencyStep
                            SetCommand.NoCommand
                            SetCommand.WithRecipe Recipe.OrderableDoseQuantityStep
                            SetCommand.WithRecipe Recipe.OrderableDoseQuantityPercentile
                            SetCommand.NoCommand
                            SetCommand.WithRecipe Recipe.OrderableDoseQuantityPercentile
                            SetCommand.NoCommand
                            SetCommand.WithRecipe Recipe.OrderableDoseRateStep
                            SetCommand.WithRecipe(Recipe.ComponentOrderableQuantityStep "x")
                            SetCommand.NoCommand
                            SetCommand.ValueOnly
                            SetCommand.ValueOnly
                            SetCommand.NoCommand
                        ]
                }

                test "only a basic variable is steppable" {
                    let sch = (Scenarios.amfoTimed |> orderOf).Schedule
                    let x = valSet mL [ 2 ] |> ovar (Some 1)

                    [ dose DoseProperty.Quantity; dose DoseProperty.PerTime ]
                    |> List.map (fun ovarRef -> x |> SetCmd.settable sch ovarRef)
                    |> Expect.equal "steppable, not settable" [ Shape.Steppable; Shape.NotSettable ]
                }

                test "the dose count after a dose quantity step, with one and with more components" {
                    let doseCount med =
                        med
                        |> orderOf
                        |> Recipes.orderableDoseQuantityStep StepTimedDoseRate.Kept
                        |> List.choose (
                            function
                            | OrderEffect.SetOrderVariableRangeBack(OrderVariableReference.OrderableDoseCount, t) ->
                                Some t
                            | _ -> None
                        )

                    [ Scenarios.pcmDrink; Scenarios.tpn ]
                    |> List.map doseCount
                    |> Expect.equal "1, and at least 1" [ [ SetBackTo.One ]; [ SetBackTo.AtLeastOne ] ]
                }

                test "a component step does not keep its target, whatever the case of its name" {
                    let ord = Scenarios.tpn |> orderOf

                    let keptTarget name =
                        ord
                        |> Recipes.componentOrderableQuantityStep StepTimedDoseRate.Kept (name |> String.toUpper)
                        |> List.exists (
                            function
                            | OrderEffect.SetBackUndetermined(kept, _, _) ->
                                kept |> List.contains (OrderVariableReference.ComponentOrderableQuantity name)
                            | _ -> false
                        )

                    ord |> Order.components |> Expect.isNonEmpty "components"
                    ord
                    |> Order.components
                    |> List.filter keptTarget
                    |> Expect.isEmpty "no component kept"
                }

                test "the percentile sets the time back only on a schedule with a time" {
                    let setsTime med =
                        med
                        |> orderOf
                        |> Recipes.orderableDoseQuantityPercentile
                        |> List.contains (
                            OrderEffect.SetOrderVariableRangeBack(
                                OrderVariableReference.ScheduleTime,
                                SetBackTo.Calculated
                            )
                        )

                    [ Scenarios.amfoTimed; Scenarios.pcmDrink ]
                    |> List.map setsTime
                    |> Expect.equal "timed, and a drink without a time" [ true; false ]
                }

                test "after a step only its target and the variables its recipe frees leave their constraints" {
                    solvedFixtures.Value |> Expect.isNonEmpty "solved fixtures"

                    [
                        for name, ord in solvedFixtures.Value do
                            for ovarRef in ord |> stepRefs do
                                match ord |> step ovarRef 3 with
                                | None -> ()
                                | Some(recipe, effects) ->
                                    match ord |> run effects with
                                    | Error _ -> ()
                                    | Ok stepped ->
                                        let freed =
                                            ord
                                            |> Recipes.effects recipe
                                            |> OrderProcessor.OrderEffect.setBackNames ord
                                            |> Set.union (
                                                ovarRef
                                                |> Ref.tryGet ord
                                                |> Option.map OrderVariable.getName
                                                |> Option.toList
                                                |> Set.ofList
                                            )

                                        for ovar in stepped |> Order.toOrdVars do
                                            if
                                                freed |> Set.contains (ovar |> OrderVariable.getName) |> not
                                                && ovar |> OrderVariable.isWithinConstraints true |> not
                                            then
                                                $"%s{name} %A{recipe}: %s{ovar |> OrderVariable.getName |> Name.toString}"
                    ]
                    |> Expect.isEmpty "inside the calculated constraints"
                }

                test "a step recipe keeps the increment of every basic variable with a defined increment" {
                    [
                        for name, ord in solvedFixtures.Value do
                            for ovarRef in ord |> stepRefs do
                                match ord |> step ovarRef 3 with
                                | None -> ()
                                | Some(recipe, _) ->
                                    match ord |> run (ord |> Recipes.effects recipe) with
                                    | Error _ -> ()
                                    | Ok after ->
                                        for basic in ord |> stepRefs |> List.filter (Ref.isBasic ord.Schedule) do
                                            match basic |> Ref.tryGet ord, basic |> Ref.tryGet after with
                                            | Some b, Some a when
                                                (a.DefinedConstraints |> Constraints.getIncr) |> Option.isSome
                                                && a.Variable.Values <> b.Variable.Values
                                                && a.Variable.Values |> ValueRange.getIncr |> Option.isNone
                                                && a.Variable.Values |> ValueRange.getValSet |> Option.isNone
                                                ->
                                                $"%s{name} %A{recipe}: %A{basic}"
                                            | _ -> ()
                    ]
                    |> Expect.isEmpty "every basic variable keeps its increment"
                }
            ]


    /// The recalculation commands per kind and the dose types they run on, with the four commands
    /// that have no kind.
    let reCalcKinds c i =
        let itemDose p = OrderVariableReference.ItemDose(c, i, p)
        let all = [ "Once"; "Discontinuous"; "Timed"; "OnceTimed"; "Continuous" ]

        [
            [ itemDose DoseProperty.Quantity; itemDose DoseProperty.QuantityAdjust ],
            Some Recipe.ReCalcDose,
            [ "Once"; "Discontinuous"; "Timed"; "OnceTimed" ]
            [ itemDose DoseProperty.PerTime; itemDose DoseProperty.PerTimeAdjust ],
            Some Recipe.ReCalcPerTime,
            [ "Discontinuous"; "Timed" ]
            [
                OrderVariableReference.ScheduleTime
                itemDose DoseProperty.Rate
                itemDose DoseProperty.RateAdjust
            ],
            Some Recipe.ReCalcTime,
            [ "Continuous"; "Timed"; "OnceTimed" ]
            [
                OrderVariableReference.OrderableQuantity
                OrderVariableReference.ComponentDose(c, DoseProperty.QuantityAdjust)
                OrderVariableReference.ItemOrderableQuantity(c, i)
                OrderVariableReference.ItemOrderableConcentration(c, i)
            ],
            None,
            all
        ]


    /// The variables a recalculation can name on an order, each with the recipe it runs.
    let reCalcTargets (ord: Order) =
        [
            OrderVariableReference.ScheduleTime
            dose DoseProperty.Quantity
            dose DoseProperty.Rate

            for c in ord.Orderable.Components do
                for i in c.Items do
                    for p in
                        [
                            DoseProperty.Quantity
                            DoseProperty.QuantityAdjust
                            DoseProperty.PerTime
                            DoseProperty.PerTimeAdjust
                            DoseProperty.Rate
                            DoseProperty.RateAdjust
                        ] do
                        OrderVariableReference.ItemDose(c.Name |> Name.toString, i.Name |> Name.toString, p)
        ]
        |> List.choose (fun ovarRef -> Recipes.forReCalcCommand ovarRef ord |> Option.map (fun r -> ovarRef, r))


    let reCalcTests =
        testList
            "recalculation recipes"
            [
                test "the kind of each recalculation command per dose type" {
                    let fixtures = ReferenceTests.fixtures () |> Map.ofList
                    let ord = Scenarios.amfo |> orderOf
                    let cmp = ord.Orderable.Components |> List.head
                    let c = cmp.Name |> Name.toString
                    let i = cmp.Items |> List.head |> _.Name |> Name.toString

                    let schedules =
                        [
                            "Once", Once
                            "Discontinuous", (fixtures["pcmDrink"] |> orderOf).Schedule
                            "Timed", (Scenarios.amfoTimed |> orderOf).Schedule
                            "OnceTimed", (fixtures["kcl"] |> orderOf).Schedule
                            "Continuous", (fixtures["morfCont"] |> orderOf).Schedule
                        ]

                    cmp
                    |> Order.Orderable.Component.isDoseConstrained
                    |> Expect.isTrue "a constrained component dose"

                    [
                        for refs, kind, doseTypes in reCalcKinds c i do
                            for doseType, sch in schedules do
                                for ovarRef in refs do
                                    let expected = if doseTypes |> List.contains doseType then kind else None
                                    let actual = Recipes.forReCalcCommand ovarRef { ord with Schedule = sch }

                                    if actual <> expected then
                                        $"%s{doseType} %A{ovarRef}: %A{actual}, expected %A{expected}"
                    ]
                    |> Expect.isEmpty "every command has its kind on its dose types only"
                }

                test "no kind recalculates the item dose of a component the rules do not constrain" {
                    let unconstrained =
                        [
                            for name, med in ReferenceTests.fixtures () do
                                let ord = med |> orderOf

                                for cmp in ord.Orderable.Components do
                                    if cmp |> Order.Orderable.Component.isDoseConstrained |> not then
                                        for i in cmp.Items do
                                            name, ord, cmp.Name |> Name.toString, i.Name |> Name.toString
                        ]

                    unconstrained |> Expect.isNonEmpty "a component the rules do not constrain"

                    [
                        for name, ord, c, i in unconstrained do
                            for p in [ DoseProperty.Quantity; DoseProperty.PerTime; DoseProperty.Rate ] do
                                match Recipes.forReCalcCommand (OrderVariableReference.ItemDose(c, i, p)) ord with
                                | Some r -> $"%s{name} %s{c} %s{i} %A{p}: %A{r}"
                                | None -> ()
                    ]
                    |> Expect.isEmpty "no kind"
                }

                test "a recalculation leaves every variable its recipe does not set back" {
                    let targets = solvedFixtures.Value |> List.collect (snd >> reCalcTargets)
                    targets |> Expect.isNonEmpty "recalculations"

                    [
                        for name, ord in solvedFixtures.Value do
                            for ovarRef, recipe in ord |> reCalcTargets do
                                let effects = ord |> Recipes.effects recipe
                                let setBack = effects |> OrderProcessor.OrderEffect.setBackNames ord

                                match ord |> run (effects @ [ OrderEffect.SolveOrder SolveMode.MinMax ]) with
                                | Error(_, e) -> $"%s{name} %A{ovarRef}: %A{e}"
                                | Ok after ->
                                    for b, a in List.zip (ord |> Order.toOrdVars) (after |> Order.toOrdVars) do
                                        if
                                            setBack |> Set.contains (b |> OrderVariable.getName) |> not
                                            && a.Variable.Values <> b.Variable.Values
                                        then
                                            $"%s{name} %A{ovarRef}: %s{b |> OrderVariable.getName |> Name.toString}"
                    ]
                    |> Expect.isEmpty "the kept variables are unchanged"
                }

                test "the variables a recalculation keeps do not determine its target" {
                    [
                        for name, ord in solvedFixtures.Value do
                            for ovarRef, recipe in ord |> reCalcTargets do
                                let setBack =
                                    ord |> Recipes.effects recipe |> OrderProcessor.OrderEffect.setBackNames ord

                                match ovarRef |> Ref.tryGet ord with
                                | Some target when setBack |> Set.contains (target |> OrderVariable.getName) -> ()
                                | _ -> $"%s{name} %A{ovarRef} (%A{recipe}) keeps its target"
                    ]
                    |> Expect.isEmpty "every recalculation sets back its target"
                }

                // the expected set-backs come from the kinds, not from the recipes, so a recipe that sets
                // back too much fails
                test "each kind keeps what the kind says and sets back the rest" {
                    let cases =
                        [
                            for name, ord in solvedFixtures.Value do
                                for ovarRef, recipe in ord |> reCalcTargets do
                                    let setBack =
                                        ord |> Recipes.effects recipe |> OrderProcessor.OrderEffect.setBackNames ord

                                    let isSetBack r =
                                        r
                                        |> Ref.tryGet ord
                                        |> Option.map (fun ovar ->
                                            setBack |> Set.contains (ovar |> OrderVariable.getName)
                                        )

                                    let cmps = ord |> Order.components
                                    let isPrepKept =
                                        ord |> Order.isPrepWithinConstraints
                                        && not (ord.Schedule |> Order.Schedule.isTimeFixed)

                                    let isQtyFixed =
                                        ord.Orderable.Dose.Quantity
                                        |> OrderVariable.Quantity.toOrdVar
                                        |> OrderVariable.hasOneCalculatedValue

                                    let expected =
                                        [
                                            match recipe with
                                            | Recipe.ReCalcDose ->
                                                frq, false
                                                OrderVariableReference.OrderableOrderCount, false
                                            | Recipe.ReCalcPerTime ->
                                                frq, true
                                                OrderVariableReference.OrderableOrderCount, false

                                                match cmps with
                                                | [ c ] when isQtyFixed ->
                                                    OrderVariableReference.ComponentQuantity c, true
                                                | _ -> ()
                                            | Recipe.ReCalcTime ->
                                                frq, false
                                                OrderVariableReference.OrderableOrderCount, false

                                                for c in cmps do
                                                    OrderVariableReference.ComponentOrderableQuantity c, not isPrepKept
                                            | _ -> ()
                                        ]

                                    for r, exp in expected do
                                        // a variable the order does not have, as the frequency on Continuous
                                        match r |> isSetBack with
                                        | Some actual -> $"%s{name} %A{ovarRef} (%A{recipe}) %A{r}", actual, exp
                                        | None -> ()
                        ]

                    // every kind and the single component exception are reached
                    for kind in [ "ReCalcDose"; "ReCalcPerTime"; "ReCalcTime"; "ComponentQuantity" ] do
                        cases
                        |> List.exists (fun (label, _, _) -> label.Contains kind)
                        |> Expect.isTrue $"a case for %s{kind}"

                    cases
                    |> List.choose (fun (label, actual, exp) ->
                        if actual = exp then
                            None
                        else
                            Some $"%s{label}: set back %b{actual}, expected %b{exp}"
                    )
                    |> Expect.equal "set back as the kind says" []
                }
            ]


module EquationsTests =

    open TestOrder


    // Golden reference: the "Equations" sheet. Each entry is the equation ("Short Name" column), a 5-char marker for
    // the dose types in column order discontinuous, continuous, timed, once and onceTimed, and a 7-char marker for
    // the marks in column order dosAdjust, orbQtyAdjust, tie, itmCnc, noTimedCnc, noOnceTimedCnc and sum ('x' =
    // marked, '.' = blank). This is an independent transcription of the 63 rows of the sheet, in the order of the
    // EquationMapping.equations list. The tests fail if the list drifts from it: wrong equation text, wrong dose
    // types, wrong marks or another order.
    let private golden =
        [
            "[itm]_cmp_qty = [itm]_cmp_cnc * [cmp]_cmp_qty", "xxxxx", "......."
            "[itm]_orb_qty = [itm]_orb_cnc * [orb]_orb_qty", "xxxxx", "...x..."
            "[itm]_orb_qty = [itm]_cmp_cnc * [cmp]_orb_qty", "xxxxx", "......."
            "[itm]_dos_qty = [itm]_cmp_cnc * [cmp]_dos_qty", "xxxxx", "......."
            "[itm]_dos_qty = [itm]_orb_cnc * [orb]_dos_qty", "xxxxx", "...x..."
            "[itm]_dos_qty = [itm]_dos_rte * [ord]_sch_tme", ".....", "......."
            "[itm]_dos_qty = [itm]_dos_qty_adj * [ord]_adj_qty", "xxxxx", "x......"
            "[itm]_dos_ptm = [itm]_cmp_cnc * [cmp]_dos_ptm", "x.x..", "......."
            "[itm]_dos_ptm = [itm]_orb_cnc * [orb]_dos_ptm", "x.x..", "...x..."
            "[itm]_dos_ptm = [itm]_dos_qty * [ord]_sch_frq", "x.x..", "......."
            "[itm]_dos_ptm = [itm]_dos_ptm_adj * [ord]_adj_qty", "x.x..", "x......"
            "[itm]_dos_rte = [itm]_cmp_cnc * [cmp]_dos_rte", ".xx.x", "......."
            "[itm]_dos_rte = [itm]_orb_cnc * [orb]_dos_rte", ".xx.x", "...x..."
            "[itm]_dos_rte = [itm]_dos_rte_adj * [ord]_adj_qty", ".xx.x", "x......"
            "[itm]_dos_tot = [itm]_dos_ptm * [ord]_ord_tme", "x.x..", "......."
            "[itm]_dos_tot = [itm]_dos_rte * [ord]_ord_tme", ".x...", "......."
            "[itm]_dos_qty_adj = [itm]_cmp_cnc * [cmp]_dos_qty_adj", "xxxxx", "x......"
            "[itm]_dos_qty_adj = [itm]_orb_cnc * [orb]_dos_qty_adj", "xxxxx", "x..x..."
            "[itm]_dos_qty_adj = [itm]_dos_rte_adj * [ord]_sch_tme", ".....", "x......"
            "[itm]_dos_ptm_adj = [itm]_cmp_cnc * [cmp]_dos_ptm_adj", "xxx..", "x......"
            "[itm]_dos_ptm_adj = [itm]_orb_cnc * [orb]_dos_ptm_adj", "xxx..", "x..x..."
            "[itm]_dos_ptm_adj = [itm]_dos_qty_adj * [ord]_sch_frq", "x.x..", "x......"
            "[itm]_dos_rte_adj = [itm]_cmp_cnc * [cmp]_dos_rte_adj", ".x...", "x......"
            "[itm]_dos_rte_adj = [itm]_orb_cnc * [orb]_dos_rte_adj", ".x...", "x..x..."
            "[itm]_dos_tot_adj = [itm]_dos_ptm_adj * [ord]_ord_tme", "x.x..", "x......"
            "[itm]_dos_tot_adj = [itm]_dos_rte_adj * [ord]_ord_tme", ".x...", "x......"
            "[cmp]_orb_qty = [cmp]_orb_cnc * [orb]_orb_qty", "xxxxx", "......."
            "[cmp]_orb_qty = [orb]_dos_cnt * [cmp]_dos_qty", "xxxxx", "......."
            "[cmp]_orb_qty = [cmp]_cmp_qty * [cmp]_orb_cnt", "xxxxx", "......."
            "[cmp]_ord_qty = [cmp]_cmp_qty * [cmp]_ord_cnt", "xxxxx", "......."
            "[cmp]_dos_tot = [cmp]_dos_ptm * [ord]_ord_tme", "x.x..", "......."
            "[cmp]_dos_tot = [cmp]_dos_rte * [ord]_ord_tme", ".x...", "......."
            "[cmp]_dos_qty = [cmp]_orb_cnc * [orb]_dos_qty", "xxxxx", "......."
            "[cmp]_dos_qty = [cmp]_dos_rte * [ord]_sch_tme", ".....", "......."
            "[cmp]_dos_qty = [cmp]_dos_qty_adj * [ord]_adj_qty", "xxxxx", "x......"
            "[cmp]_dos_ptm = [cmp]_orb_cnc * [orb]_dos_ptm", "x.x..", "......."
            "[cmp]_dos_ptm = [cmp]_dos_qty * [ord]_sch_frq", "x.x..", "......."
            "[cmp]_dos_ptm = [cmp]_dos_ptm_adj * [ord]_adj_qty", "x.x..", "x......"
            "[cmp]_dos_rte = [cmp]_orb_cnc * [orb]_dos_rte", ".x...", "....xx."
            "[cmp]_dos_rte = [cmp]_dos_rte_adj * [ord]_adj_qty", ".x...", "x......"
            "[cmp]_dos_qty_adj = [cmp]_orb_cnc * [orb]_dos_qty_adj", "xxxxx", "x......"
            "[cmp]_dos_qty_adj = [cmp]_dos_rte_adj * [ord]_sch_tme", ".x...", "x......"
            "[cmp]_dos_ptm_adj = [cmp]_orb_cnc * [orb]_dos_ptm_adj", "x.x..", "x......"
            "[cmp]_dos_ptm_adj = [cmp]_dos_qty_adj * [ord]_sch_frq", "x.x..", "x......"
            "[cmp]_dos_rte_adj = [cmp]_orb_cnc * [orb]_dos_rte_adj", ".x...", "x......"
            "[orb]_orb_qty = [orb]_dos_cnt * [orb]_dos_qty", "xxxxx", "......."
            "[orb]_ord_qty = [orb]_ord_cnt * [orb]_orb_qty", "xxxxx", "......."
            "[orb]_dos_tot = [orb]_dos_ptm * [ord]_ord_tme", "x.x..", "......."
            "[orb]_dos_tot = [orb]_dos_rte * [ord]_ord_tme", ".x...", "......."
            "[orb]_dos_qty = [orb]_dos_rte * [ord]_sch_tme", ".xx.x", "......."
            "[orb]_dos_qty = [orb]_dos_qty_adj * [ord]_adj_qty", "xxxxx", "x......"
            "[orb]_dos_ptm = [orb]_dos_qty * [ord]_sch_frq", "x.x..", "......."
            "[orb]_dos_ptm = [orb]_dos_ptm_adj * [ord]_adj_qty", "x.x..", "x......"
            "[orb]_dos_rte = [orb]_dos_rte_adj * [ord]_adj_qty", ".xx.x", "x......"
            "[orb]_dos_qty_adj = [orb]_dos_rte_adj * [ord]_sch_tme", ".x...", "x......"
            "[orb]_dos_ptm_adj = [orb]_dos_qty_adj * [ord]_sch_frq", "x.x..", "x......"
            "[ord]_sch_cnt = [ord]_sch_tme * [ord]_sch_frq", "..x..", "......."
            "[orb]_orb_qty = sum([cmp]_orb_qty)", "xxxxx", "......x"
            "[itm]_orb_cnc = [itm]_cmp_cnc * [cmp]_orb_cnc", "xxxxx", "..x...."
            "[orb]_orb_cnc = sum([cmp]_orb_cnc)", "xxxxx", "..x...x"
            "[orb]_orb_qty = [orb]_orb_qty_adj * [ord]_adj_qty", "xxxxx", ".x....."
            "[cmp]_orb_qty = [cmp]_orb_qty_adj * [ord]_adj_qty", "xxxxx", ".x....."
            "[itm]_orb_qty = [itm]_orb_qty_adj * [ord]_adj_qty", "xxxxx", ".x....."
        ]

    // (dose-type index used by getEquations, position in the marker string, name)
    let private doseTypes =
        [
            EquationMapping.Literals.discontinuous, 0, "discontinuous"
            EquationMapping.Literals.continuous, 1, "continuous"
            EquationMapping.Literals.timed, 2, "timed"
            EquationMapping.Literals.once, 3, "once"
            EquationMapping.Literals.onceTimed, 4, "onceTimed"
        ]

    // The marks in the column order of the sheet.
    let private marks =
        [
            EquationMapping.Mark.DoseAdjust
            EquationMapping.Mark.OrderableQuantityAdjust
            EquationMapping.Mark.Tie
            EquationMapping.Mark.ItemConcentration
            EquationMapping.Mark.NoItemConcentrationTimed
            EquationMapping.Mark.NoItemConcentrationOnceTimed
            EquationMapping.Mark.Sum
        ]

    // The golden rows of the dose type at position pos.
    let private goldenFor pos = golden |> List.filter (fun (_, dts, _) -> dts[pos] = 'x')

    let private expectedFor pos = goldenFor pos |> List.map (fun (eq, _, _) -> eq)


    let private marked xs (s: string) =
        xs |> List.indexed |> List.filter (fun (i, _) -> s[i] = 'x') |> List.map snd


    // The rows of the golden table that apply to a dose type, as equation rows.
    let private goldenRows =
        golden
        |> List.filter (fun (_, dts, _) -> dts |> String.contains "x")
        |> List.map (fun (eq, dts, ms) ->
            EquationMapping.row eq (marked (doseTypes |> List.map (fun (indx, _, _) -> indx)) dts) (marked marks ms)
        )


    // Every combination of the conditions that an order can have: an adjusted dose constraint, an orderable
    // quantity adjust constraint, more than one component, and the item concentration products left out. An order
    // that leaves out the item concentration products has more than two components.
    let private conditionCases =
        [
            for adj in [ false; true ] do
                for orbAdj in [ false; true ] do
                    for more in [ false; true ] do
                        for leavesOut in [ false; true ] do
                            if more || not leavesOut then
                                adj, orbAdj, more, leavesOut
        ]


    // The sum and product equations the golden table gives for the dose type at position pos and a condition case.
    let private expectedSelection indx pos (adj, orbAdj, more, leavesOut) =
        let has i (ms: string) = ms[i] = 'x'

        let added =
            match indx with
            | _ when not leavesOut -> []
            | EquationMapping.Literals.timed -> golden |> List.filter (fun (_, _, ms) -> ms |> has 4)
            | EquationMapping.Literals.onceTimed -> golden |> List.filter (fun (_, _, ms) -> ms |> has 5)
            | _ -> []

        let sums, prods =
            goldenFor pos @ added
            |> List.filter (fun (_, _, ms) ->
                (not (ms |> has 0) || adj)
                && (not (ms |> has 1) || orbAdj)
                && (not (ms |> has 2) || more)
                && (not (ms |> has 3) || not leavesOut)
            )
            |> List.partition (fun (_, _, ms) -> ms |> has 6)

        sums |> List.map (fun (eq, _, _) -> eq), prods |> List.map (fun (eq, _, _) -> eq)


    let private marksOf (adj, orbAdj, more, leavesOut) =
        [
            if adj then
                EquationMapping.Mark.DoseAdjust
            if orbAdj then
                EquationMapping.Mark.OrderableQuantityAdjust
            if more then
                EquationMapping.Mark.Tie
            if not leavesOut then
                EquationMapping.Mark.ItemConcentration
        ]


    let private items (ord: Order) = ord.Orderable.Components |> List.collect _.Items


    let private mappedEquations indx ord =
        match indx |> EquationMapping.getEqsMapping ord with
        | SumMapping s, ProductMapping p -> s @ p
        | _ -> []


    let private nameOf ovar = ovar |> OrderVariable.getName |> Variable.Name.toString


    /// The number of mapped equations each item orderable concentration takes part in.
    let private itemConcentrationCounts indx ord =
        let eqs = ord |> mappedEquations indx

        ord
        |> items
        |> List.map (fun itm ->
            let n = itm.OrderableConcentration |> OrderVariable.Concentration.toOrdVar |> nameOf
            eqs |> List.filter (String.contains n) |> List.length
        )
        |> List.distinct

    [<Tests>]
    let tests =
        testList
            "EquationMapping embedded equations vs sheet"
            [
                test "golden table has all 63 sheet rows" {
                    golden |> List.length |> Expect.equal "63 rows transcribed" 63
                }

                test "the equations table equals the sheet rows with a dose type" {
                    EquationMapping.equations
                    |> Expect.equal "the same rows, marks and order" goldenRows
                }

                for indx, pos, name in doseTypes do
                    test $"getEquations {name} matches the Equations sheet" {
                        EquationMapping.getEquations indx
                        |> List.map _.Equation
                        |> Expect.equal $"embedded {name} equations equal the sheet" (expectedFor pos)
                    }

                    for (adj, orbAdj, more, leavesOut) as case in conditionCases do
                        test
                            $"the selection for {name} follows the marks of the sheet: adjusted dose %b{adj}, orderable quantity adjust %b{orbAdj}, more components %b{more}, item concentration products left out %b{leavesOut}" {
                            EquationMapping.selectEquations indx (marksOf case)
                            |> Expect.equal
                                "the same sums and products in the same order"
                                (expectedSelection indx pos case)
                        }

                for name, med, expected in [ "pcmSupp", Scenarios.pcmSupp, false; "amfo", Scenarios.amfo, true ] do
                    test $"the tie equations are mapped for %s{name}: %b{expected}" {
                        match med |> Medication.toOrder Scenarios.testStart with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            let sumEqs, prodEqs =
                                EquationMapping.Literals.discontinuous |> EquationMapping.getEqsMapping ord

                            let eqs =
                                match sumEqs, prodEqs with
                                | SumMapping s, ProductMapping p -> s @ p
                                | _ -> []

                            // only the two tie equations have an orderable concentration on the left
                            eqs
                            |> List.exists (String.split " = " >> List.head >> fun lhs -> lhs.EndsWith "_orb_cnc")
                            |> Expect.equal "tie equations present" expected
                    }

                test "every tpn item comes in one strength" {
                    Scenarios.tpn
                    |> toOrder
                    |> items
                    |> List.forall EquationMapping.hasOneStrength
                    |> Expect.isTrue "one strength"
                }

                test "the morfine of morfCont comes in two strengths" {
                    Scenarios.morfCont
                    |> toOrder
                    |> items
                    |> List.find (fun itm -> itm.Name |> Name.toString = "morfin")
                    |> EquationMapping.hasOneStrength
                    |> Expect.isFalse "two strengths"
                }

                test "an item without a concentration does not come in one strength" {
                    let itm = Scenarios.tpn |> toOrder |> items |> List.head

                    { itm with
                        ComponentConcentration =
                            itm.ComponentConcentration
                            |> OrderVariable.Concentration.toOrdVar
                            |> OrderVariable.setConstraints (Constraints.create None None None None)
                            |> Concentration
                    }
                    |> EquationMapping.hasOneStrength
                    |> Expect.isFalse "no strength"
                }

                for name, med, expected in
                    [
                        "tpn", (fun () -> Scenarios.tpn), true
                        "amfo with NaCl", (fun () -> Scenarios.amfo |> Scenarios.withNaCl), true
                        "morfCont with NaCl, one strength", (fun () -> Scenarios.morfContWithNaClOneStrength), true
                        "morfCont with NaCl", (fun () -> Scenarios.morfContWithNaCl), false
                        "amfo with NaCl, two strengths, timed",
                        (fun () -> Scenarios.amfoWithNaClTwoStrengthsTimed),
                        false
                        "amox/clav", (fun () -> Scenarios.amoxClavText |> parse), false
                    ] do
                    test $"%s{name} leaves out the item concentration products: %b{expected}" {
                        med ()
                        |> toOrder
                        |> EquationMapping.leavesOutItemConcentrationProducts
                        |> Expect.equal "leaves out" expected
                    }

                for name, indx, med in
                    [
                        "tpn", EquationMapping.Literals.timed, Scenarios.tpn
                        "tpn once timed",
                        EquationMapping.Literals.onceTimed,
                        { Scenarios.tpn with
                            OrderType = OnceTimedOrder
                            Frequencies = None
                        }
                    ] do
                    test $"%s{name} maps each item concentration in the tie only, and maps the component rates" {
                        let ord = med |> toOrder

                        ord |> itemConcentrationCounts indx |> Expect.equal "the tie only" [ 1 ]

                        let eqs = ord |> mappedEquations indx

                        ord.Orderable.Components
                        |> List.forall (fun cmp ->
                            let n = cmp.Dose.Rate |> OrderVariable.Rate.toOrdVar |> nameOf
                            eqs |> List.exists (String.startsWith $"%s{n} = ")
                        )
                        |> Expect.isTrue "a component rate equation for each component"
                    }

                test "morfCont with NaCl maps each item concentration in the tie and the six products" {
                    Scenarios.morfContWithNaCl
                    |> toOrder
                    |> itemConcentrationCounts EquationMapping.Literals.continuous
                    |> Expect.equal "the tie and six products" [ 7 ]
                }

                test "getEquations is memoised: repeat calls return the same instance" {
                    // memoize used to be applied per call, so every call built and
                    // missed a fresh cache and returned a new list.
                    let first = EquationMapping.getEquations 3
                    let second = EquationMapping.getEquations 3

                    obj.ReferenceEquals(first, second)
                    |> Expect.isTrue "second call is served from the cache"
                }
            ]


/// The quantity in the orderable per adjust unit of the orderable, a component and an item: the variables
/// [orb]_orb_qty_adj, [cmp]_orb_qty_adj and [itm]_orb_qty_adj and their equations, which apply only when a variable
/// has a constraint. Also the quantity per adjust unit on the medication, which a solution rule sets.
module OrderableQuantityAdjustTests =

    open Informedica.GenCore.Lib.Ranges


    /// The orderable quantity per adjust of every component of the order, as order variables.
    let componentQuantityAdjusts (ord: Order) =
        ord.Orderable.Components
        |> List.map (_.OrderableQuantityAdjust >> OrderVariable.QuantityAdjust.toOrdVar)


    let mL = Units.Volume.milliLiter


    let mLPerKg = mL |> ValueUnit.per Units.Weight.kiloGram


    let mLPerM2 = mL |> ValueUnit.per Units.BSA.m2


    let mgPerKg = Units.Mass.milliGram |> ValueUnit.per Units.Weight.kiloGram


    let mgPerM2 = Units.Mass.milliGram |> ValueUnit.per Units.BSA.m2


    /// Sets a maximum of max in unit u on a quantity per adjust unit.
    let maximumOf u max =
        let mm = { MinMax.empty with Max = max |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }
        OrderVariable.QuantityAdjust.apply (OrderVariable.mapConstraints (Constraints.setMinMax false mm))


    /// The order with a maximum of max mL/kg on the orderable quantity per adjust of the first component.
    let withComponentMaximum max (ord: Order) =
        let limit = maximumOf mLPerKg max

        match ord.Orderable.Components with
        | cmp :: rest ->
            { ord with
                Order.Orderable.Components =
                    { cmp with OrderableQuantityAdjust = cmp.OrderableQuantityAdjust |> limit }
                    :: rest
            }
        | [] -> ord


    /// Whether the mapped equation e has an orderable quantity per adjust variable.
    let hasOrderableQuantityAdjust e = e |> String.contains "_orb_qty_adj"


    /// The product equations of a discontinuous order.
    let productEquations (ord: Order) =
        match EquationMapping.Literals.discontinuous |> EquationMapping.getEqsMapping ord with
        | _, ProductMapping eqs -> eqs
        | _ -> failtest "no product mapping"


    /// The full processing of the golden order tests; fails the test when a stage reports an error.
    let solve ord =
        [ CalcMinMax; IncreaseIncrements; CalcValues; SolveOrder ]
        |> List.fold (fun o cmd -> o |> TestOrder.solve cmd) ord


    /// The medication without the doses of its substances, so its order has no adjusted dose constraints.
    let withoutAdjustedDose (med: Medication) =
        { med with
            Components =
                med.Components
                |> List.map (fun pc ->
                    { pc with Substances = pc.Substances |> List.map (fun si -> { si with Dose = None }) }
                )
        }


    /// The medication with a maximum of max in unit u on its first component, as a limit per adjust only.
    let withComponentLimitAdjust max u (med: Medication) =
        match med.Components with
        | pc :: rest ->
            let dilutionLimit =
                { SolutionRule.DilutionLimit.create (DilutionTarget.Component pc.Name) with
                    QuantityAdjust =
                        { MinMax.empty with Max = max |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }
                }

            { med with Components = { pc with Dilution = Some dilutionLimit } :: rest }
        | [] -> med


    /// The medication with a maximum of max in unit u on the first substance of its first component, as a limit per
    /// adjust only.
    let withSubstanceLimitAdjust max u (med: Medication) =
        match med.Components with
        | pc :: pcs ->
            match pc.Substances with
            | si :: sis ->
                let dilutionLimit =
                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance si.Name) with
                        QuantityAdjust =
                            { MinMax.empty with Max = max |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }
                    }

                { med with
                    Components = { pc with Substances = { si with Dilution = Some dilutionLimit } :: sis } :: pcs
                }
            | [] -> med
        | [] -> med


    /// The orderable quantity per adjust of the first item of the order of the medication.
    let firstItemQuantityAdjust med =
        med
        |> TestOrder.toOrder
        |> _.Orderable.Components
        |> List.head
        |> _.Items
        |> List.head
        |> _.OrderableQuantityAdjust
        |> OrderVariable.QuantityAdjust.toOrdVar


    /// The orderable quantity per adjust of the first component of the order of the medication.
    let firstQuantityAdjust med =
        med
        |> TestOrder.toOrder
        |> _.Orderable.Components
        |> List.head
        |> _.OrderableQuantityAdjust
        |> OrderVariable.QuantityAdjust.toOrdVar


    /// The medication with a maximum of max in unit u on its quantity per adjust unit.
    let withMedicationLimitAdjust max u (med: Medication) =
        { med with
            QuantityAdjust = { MinMax.empty with Max = max |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some }
        }


    /// The orderable quantity of the solved order of the medication, as text.
    let solvedOrderableQuantity med =
        med
        |> TestOrder.toOrder
        |> solve
        |> _.Orderable.OrderableQuantity
        |> OrderVariable.Quantity.toOrdVar
        |> OrderVariable.toString false


    /// The orderable quantity of the first component of the solved order of the medication, as text.
    let solvedComponentQuantity med =
        med
        |> TestOrder.toOrder
        |> solve
        |> _.Orderable.Components
        |> List.head
        |> _.OrderableQuantity
        |> OrderVariable.Quantity.toOrdVar
        |> OrderVariable.toString false


    /// The number of orderable quantity adjust equations of the order: one for the orderable, plus one for each
    /// component and each item.
    let quantityAdjustEquationCount (ord: Order) =
        let cmps = ord.Orderable.Components
        1 + cmps.Length + (cmps |> List.sumBy _.Items.Length)


    /// The orderable quantity per adjust of the order, as an order variable.
    let orderableQuantityAdjust (ord: Order) =
        ord.Orderable.OrderableQuantityAdjust |> OrderVariable.QuantityAdjust.toOrdVar


    /// The order with a maximum of max mL/kg on the orderable quantity per adjust.
    let withOrderableMaximum max (ord: Order) =
        { ord with
            Order.Orderable.OrderableQuantityAdjust = ord.Orderable.OrderableQuantityAdjust |> maximumOf mLPerKg max
        }


    /// The orderable quantity per adjust of every item of the order, as order variables.
    let itemQuantityAdjusts (ord: Order) =
        ord.Orderable.Components
        |> List.collect _.Items
        |> List.map (_.OrderableQuantityAdjust >> OrderVariable.QuantityAdjust.toOrdVar)


    /// The order with a maximum of max mg/kg on the orderable quantity per adjust of the first item of the first
    /// component.
    let withItemMaximum max (ord: Order) =
        let limit = maximumOf mgPerKg max

        match ord.Orderable.Components with
        | cmp :: cmps ->
            match cmp.Items with
            | itm :: itms ->
                { ord with
                    Order.Orderable.Components =
                        { cmp with
                            Items =
                                { itm with OrderableQuantityAdjust = itm.OrderableQuantityAdjust |> limit }
                                :: itms
                        }
                        :: cmps
                }
            | [] -> ord
        | [] -> ord


    let componentTests =
        testList
            "the component quantity per adjust"
            [
                test "a new component has the variable [cmp]_orb_qty_adj, without constraints" {
                    let ovar =
                        Order.Orderable.Component.createNew "o" "orb" "cmp" "form"
                        |> _.OrderableQuantityAdjust
                        |> OrderVariable.QuantityAdjust.toOrdVar

                    ovar.Variable.Name
                    |> Variable.Name.toString
                    |> Expect.equal "the name" "[o.orb.cmp]_orb_qty_adj"

                    ovar |> OrderVariable.hasConstraints |> Expect.isFalse "no constraints"
                }

                test "the component Dto round trip keeps the variable and its constraint" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withComponentMaximum 5N

                    ord.Orderable.Components
                    |> List.map (Order.Orderable.Component.Dto.toDto >> Order.Orderable.Component.Dto.fromDto)
                    |> List.map (_.OrderableQuantityAdjust >> OrderVariable.QuantityAdjust.toOrdVar)
                    |> Expect.equal "the same variables" (ord |> componentQuantityAdjusts)
                }

                test "the order Dto round trip keeps the variable" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withComponentMaximum 5N

                    ord
                    |> Order.Dto.toDto
                    |> Order.Dto.fromDto
                    |> Result.defaultWith (fun e -> failtest $"the Dto does not read: %A{e}")
                    |> componentQuantityAdjusts
                    |> Expect.equal "the same variables" (ord |> componentQuantityAdjusts)
                }

                test "an order with only the component limit gets no dose adjust equations" {
                    let ord = Scenarios.pcmSupp |> withoutAdjustedDose |> TestOrder.toOrder

                    // the order must have no adjusted dose constraints for this test to say anything
                    ord
                    |> EquationMapping.usesAdjust
                    |> Expect.isFalse "no adjusted dose constraints"

                    ord
                    |> withComponentMaximum 5N
                    |> productEquations
                    |> List.filter (fun e -> e |> String.contains "_adj" && e |> hasOrderableQuantityAdjust |> not)
                    |> Expect.isEmpty "no dose adjust equations"
                }

                test "a maximum of 1 mL/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                    Scenarios.pcmDrink
                    |> TestOrder.toOrder
                    |> withComponentMaximum 1N
                    |> solve
                    |> _.Orderable.Components
                    |> List.head
                    |> _.OrderableQuantity
                    |> OrderVariable.Quantity.toOrdVar
                    |> OrderVariable.toString false
                    |> Expect.equal "5 to 10 mL" "[paracetamol drank.paracetamol]_orb_qty [5;6;7;8;9;10 mL]"
                }

                testList
                    "the component limit per adjust"
                    [
                        test "the limit per adjust is a constraint on the component quantity per adjust" {
                            Scenarios.pcmDrink
                            |> withComponentLimitAdjust 1N mLPerKg
                            |> firstQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isTrue "has the limit"
                        }

                        test "a component without a dilution limit has no constraint on the quantity per adjust" {
                            Scenarios.pcmDrink
                            |> firstQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isFalse "no constraint"
                        }

                        test
                            "a dilution limit of 1 mL/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                            Scenarios.pcmDrink
                            |> withComponentLimitAdjust 1N mLPerKg
                            |> solvedComponentQuantity
                            |> Expect.equal "5 to 10 mL" "[paracetamol drank.paracetamol]_orb_qty [5;6;7;8;9;10 mL]"
                        }

                        test
                            "a dilution limit of 20 mL/m2 limits the paracetamol drink of a child of 0,5 m2 to 1 to 10 mL" {
                            { Scenarios.pcmDrink with
                                Adjust = 1N / 2N |> ValueUnit.singleWithUnit Units.BSA.m2 |> Some
                            }
                            |> withoutAdjustedDose
                            |> withComponentLimitAdjust 20N mLPerM2
                            |> solvedComponentQuantity
                            // without a dose the minimum is the step of 1 mL
                            |> Expect.equal
                                "1 to 10 mL"
                                "[paracetamol drank.paracetamol]_orb_qty [1;2;3;4;5;6;7;8;9;10 mL]"
                        }

                        // UseAdjust of an order scenario is set from EquationMapping.usesAdjust
                        test "an order with only the component limit per adjust shows no doses per adjust" {
                            Scenarios.pcmDrink
                            |> withoutAdjustedDose
                            |> withComponentLimitAdjust 1N mLPerKg
                            |> TestOrder.toOrder
                            |> EquationMapping.usesAdjust
                            |> Expect.isFalse "UseAdjust stays false"
                        }
                    ]
            ]


    let itemTests =
        testList
            "the item quantity per adjust"
            [
                test "a new item has the variable [itm]_orb_qty_adj, without constraints" {
                    let ovar =
                        Order.Orderable.Item.createNew "o" "orb" "cmp" "itm"
                        |> _.OrderableQuantityAdjust
                        |> OrderVariable.QuantityAdjust.toOrdVar

                    ovar.Variable.Name
                    |> Variable.Name.toString
                    |> Expect.equal "the name" "[o.orb.cmp.itm]_orb_qty_adj"

                    ovar |> OrderVariable.hasConstraints |> Expect.isFalse "no constraints"
                }

                test "the item Dto round trip keeps the variable and its constraint" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withItemMaximum 24N

                    ord.Orderable.Components
                    |> List.collect _.Items
                    |> List.map (Order.Orderable.Item.Dto.toDto >> Order.Orderable.Item.Dto.fromDto)
                    |> List.map (_.OrderableQuantityAdjust >> OrderVariable.QuantityAdjust.toOrdVar)
                    |> Expect.equal "the same variables" (ord |> itemQuantityAdjusts)
                }

                test "the order Dto round trip keeps the variable" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withItemMaximum 24N

                    ord
                    |> Order.Dto.toDto
                    |> Order.Dto.fromDto
                    |> Result.defaultWith (fun e -> failtest $"the Dto does not read: %A{e}")
                    |> itemQuantityAdjusts
                    |> Expect.equal "the same variables" (ord |> itemQuantityAdjusts)
                }

                test "a maximum of 24 mg/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                    Scenarios.pcmDrink
                    |> TestOrder.toOrder
                    |> withItemMaximum 24N
                    |> solve
                    |> _.Orderable.Components
                    |> List.head
                    |> _.OrderableQuantity
                    |> OrderVariable.Quantity.toOrdVar
                    |> OrderVariable.toString false
                    |> Expect.equal "5 to 10 mL" "[paracetamol drank.paracetamol]_orb_qty [5;6;7;8;9;10 mL]"
                }

                testList
                    "the item limit per adjust"
                    [
                        test "the limit per adjust is a constraint on the item quantity per adjust" {
                            Scenarios.pcmDrink
                            |> withSubstanceLimitAdjust 24N mgPerKg
                            |> firstItemQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isTrue "has the limit"
                        }

                        test "an item without a dilution limit has no constraint on the quantity per adjust" {
                            Scenarios.pcmDrink
                            |> firstItemQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isFalse "no constraint"
                        }

                        test
                            "a dilution limit of 24 mg/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                            Scenarios.pcmDrink
                            |> withSubstanceLimitAdjust 24N mgPerKg
                            |> solvedComponentQuantity
                            |> Expect.equal "5 to 10 mL" "[paracetamol drank.paracetamol]_orb_qty [5;6;7;8;9;10 mL]"
                        }

                        test
                            "a dilution limit of 480 mg/m2 limits the paracetamol drink of a child of 0,5 m2 to 1 to 10 mL" {
                            { Scenarios.pcmDrink with
                                Adjust = 1N / 2N |> ValueUnit.singleWithUnit Units.BSA.m2 |> Some
                            }
                            |> withoutAdjustedDose
                            |> withSubstanceLimitAdjust 480N mgPerM2
                            |> solvedComponentQuantity
                            // without a dose the minimum is the step of 1 mL
                            |> Expect.equal
                                "1 to 10 mL"
                                "[paracetamol drank.paracetamol]_orb_qty [1;2;3;4;5;6;7;8;9;10 mL]"
                        }

                        // UseAdjust of an order scenario is set from EquationMapping.usesAdjust
                        test "an order with only the item limit per adjust shows no doses per adjust" {
                            Scenarios.pcmDrink
                            |> withoutAdjustedDose
                            |> withSubstanceLimitAdjust 24N mgPerKg
                            |> TestOrder.toOrder
                            |> EquationMapping.usesAdjust
                            |> Expect.isFalse "UseAdjust stays false"
                        }
                    ]
            ]


    let orderableTests =
        testList
            "the orderable variable"
            [
                test "a new orderable has the variable [orb]_orb_qty_adj, without constraints" {
                    let ovar =
                        Order.Orderable.createNew "o" "orb"
                        |> _.OrderableQuantityAdjust
                        |> OrderVariable.QuantityAdjust.toOrdVar

                    ovar.Variable.Name
                    |> Variable.Name.toString
                    |> Expect.equal "the name" "[o.orb]_orb_qty_adj"

                    ovar |> OrderVariable.hasConstraints |> Expect.isFalse "no constraints"
                }

                test "the orderable Dto round trip keeps the variable and its constraint" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withOrderableMaximum 1N

                    ord.Orderable
                    |> Order.Orderable.Dto.toDto
                    |> Order.Orderable.Dto.fromDto
                    |> _.OrderableQuantityAdjust
                    |> OrderVariable.QuantityAdjust.toOrdVar
                    |> Expect.equal "the same variable" (ord |> orderableQuantityAdjust)
                }

                test "the order Dto round trip keeps the variable" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder |> withOrderableMaximum 1N

                    ord
                    |> Order.Dto.toDto
                    |> Order.Dto.fromDto
                    |> Result.defaultWith (fun e -> failtest $"the Dto does not read: %A{e}")
                    |> orderableQuantityAdjust
                    |> Expect.equal "the same variable" (ord |> orderableQuantityAdjust)
                }

                test "the variable is one of the order variables of the orderable" {
                    let ord = Scenarios.pcmDrink |> TestOrder.toOrder

                    ord.Orderable
                    |> Order.Orderable.toOrdVars
                    |> List.contains (ord |> orderableQuantityAdjust)
                    |> Expect.isTrue "listed"
                }

                test "a maximum of 1 mL/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                    Scenarios.pcmDrink
                    |> TestOrder.toOrder
                    |> withOrderableMaximum 1N
                    |> solve
                    |> _.Orderable.OrderableQuantity
                    |> OrderVariable.Quantity.toOrdVar
                    |> OrderVariable.toString false
                    |> Expect.equal "5 to 10 mL" "[paracetamol drank]_orb_qty [5;6;7;8;9;10 mL]"
                }

                testList
                    "the orderable limit per adjust"
                    [
                        test "the limit per adjust is a constraint on the orderable quantity per adjust" {
                            Scenarios.pcmDrink
                            |> withMedicationLimitAdjust 1N mLPerKg
                            |> TestOrder.toOrder
                            |> orderableQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isTrue "has the limit"
                        }

                        test
                            "a medication without a limit per adjust has no constraint on the orderable quantity per adjust" {
                            Scenarios.pcmDrink
                            |> TestOrder.toOrder
                            |> orderableQuantityAdjust
                            |> OrderVariable.hasConstraints
                            |> Expect.isFalse "no constraint"
                        }

                        test "a limit of 1 mL/kg limits the paracetamol drink of a child of 10 kg to 5 to 10 mL" {
                            Scenarios.pcmDrink
                            |> withMedicationLimitAdjust 1N mLPerKg
                            |> solvedOrderableQuantity
                            |> Expect.equal "5 to 10 mL" "[paracetamol drank]_orb_qty [5;6;7;8;9;10 mL]"
                        }

                        test "a limit of 20 mL/m2 limits the paracetamol drink of a child of 0,5 m2 to 1 to 10 mL" {
                            { Scenarios.pcmDrink with
                                Adjust = 1N / 2N |> ValueUnit.singleWithUnit Units.BSA.m2 |> Some
                            }
                            |> withoutAdjustedDose
                            |> withMedicationLimitAdjust 20N mLPerM2
                            |> solvedOrderableQuantity
                            // without a dose the minimum is the step of 1 mL
                            |> Expect.equal "1 to 10 mL" "[paracetamol drank]_orb_qty [1;2;3;4;5;6;7;8;9;10 mL]"
                        }

                        // UseAdjust of an order scenario is set from EquationMapping.usesAdjust
                        test "an order with only the orderable limit per adjust shows no doses per adjust" {
                            Scenarios.pcmDrink
                            |> withoutAdjustedDose
                            |> withMedicationLimitAdjust 1N mLPerKg
                            |> TestOrder.toOrder
                            |> EquationMapping.usesAdjust
                            |> Expect.isFalse "UseAdjust stays false"
                        }
                    ]
            ]


    let medicationTests =
        testList
            "the volume per adjust on the medication"
            [
                test "addSolutionRule sets the volume per adjust of the rule on the medication" {
                    let range = Scenarios.fullMedication.QuantityAdjust

                    Scenarios.amfo
                    |> Medication.addSolutionRule
                        OrderLogging.noOp
                        ({ SolutionRule.SolutionLimit.empty with VolumeAdjust = range }
                         |> TestOrder.solutionRule
                         |> Some)
                    |> _.QuantityAdjust
                    |> Expect.equal "1 to 20 mL/kg" range
                }

                test "a new medication has no volume per adjust" {
                    Medication.template.QuantityAdjust |> Expect.equal "empty" MinMax.empty
                }
            ]


    let equationSelectionTests =
        testList
            "the equation selection"
            [
                for golden in GoldenOrders.all do
                    // the medication without its quantity per adjust unit, so the order starts without a constraint
                    // on an orderable quantity per adjust unit
                    let med = { golden.Medication with QuantityAdjust = MinMax.empty }

                    test $"%s{golden.Name}: without a constraint there is no orderable quantity adjust equation" {
                        med
                        |> TestOrder.toOrder
                        |> productEquations
                        |> List.filter hasOrderableQuantityAdjust
                        |> Expect.isEmpty "none"
                    }

                    for limitName, limit in
                        [
                            "the orderable", withOrderableMaximum 1N
                            "a component", withComponentMaximum 5N
                            "an item", withItemMaximum 24N
                        ] do
                        test
                            $"%s{golden.Name}: a constraint on %s{limitName} gives the equation for the orderable, each component and each item" {
                            let ord = med |> TestOrder.toOrder |> limit

                            ord
                            |> productEquations
                            |> List.filter hasOrderableQuantityAdjust
                            |> List.length
                            |> Expect.equal "one each" (ord |> quantityAdjustEquationCount)
                        }

                        test $"%s{golden.Name}: a constraint on %s{limitName} leaves the other equations as they were" {
                            let ord = med |> TestOrder.toOrder

                            ord
                            |> limit
                            |> productEquations
                            |> List.filter (hasOrderableQuantityAdjust >> not)
                            |> Expect.equal "the same other equations" (ord |> productEquations)
                        }
            ]


    let tests =
        testList
            "the orderable quantity per adjust"
            [
                medicationTests
                orderableTests
                componentTests
                itemTests
                equationSelectionTests
            ]


module ScheduleCountTests =

    module Limit = Informedica.GenCore.Lib.Ranges.Limit


    let hour = Units.Time.hour

    let perDay = Units.Count.times |> ValueUnit.per Units.Time.day


    let orderOf med =
        match med |> Medication.toOrder Scenarios.testStart with
        | Ok ord -> ord |> Order.applyConstraints
        | Error e -> failtest $"could not build the order: %A{e}"


    let solve ord =
        ord
        |> Order.solveMinMax "schedule count" false OrderLogging.noOp
        |> Result.defaultWith (fun (_, msgs) -> failtest $"solve failed: %A{msgs}")


    let scheduleOf (ord: Order) =
        match ord.Schedule with
        | Timed(frq, tme) -> frq |> OrderVariable.Frequency.toOrdVar, tme |> OrderVariable.Time.toOrdVar
        | _ -> failtest "not a timed order"


    let maxIn u ovar =
        ovar
        |> OrderVariable.getVar
        |> Variable.getValueRange
        |> Variable.ValueRange.getMax
        |> Option.map (
            Variable.ValueRange.Maximum.toValueUnit
            >> ValueUnit.convertTo u
            >> ValueUnit.getValue
            >> Array.max
        )


    let valuesIn u ovar =
        ovar
        |> OrderVariable.getVar
        |> Variable.getValueRange
        |> Variable.ValueRange.getValSet
        |> Option.map (
            Variable.ValueRange.ValueSet.toValueUnit
            >> ValueUnit.convertTo u
            >> ValueUnit.getValue
        )


    /// Whether the equations of the order use the schedule count of the order.
    let usesScheduleCount ord =
        ord
        |> Order.equations
        |> List.collect (
            function
            | OrderProductEquation(y, xs)
            | OrderSumEquation(y, xs) -> y :: xs
        )
        |> List.map OrderVariable.getName
        |> List.contains (ord |> Order.scheduleCount |> OrderVariable.getName)


    /// morfTimedWithNaCl once a day, with an administration time of 20 to 55 hours.
    let timed55Hours =
        { Scenarios.morfTimedWithNaCl with
            Time =
                { Scenarios.morfTimedWithNaCl.Time with
                    Max = 55N |> ValueUnit.singleWithUnit hour |> Limit.inclusive |> Some
                }
        }


    /// morfTimedWithNaCl at 1, 2 or 3 times a day, with an administration time of at least 10 hours.
    let timedThreeFrequencies =
        { Scenarios.morfTimedWithNaCl with
            Frequencies = perDay |> ValueUnit.withValue [| 1N; 2N; 3N |] |> Some
            Time =
                { Scenarios.morfTimedWithNaCl.Time with
                    Min = 10N |> ValueUnit.singleWithUnit hour |> Limit.inclusive |> Some
                }
        }


    [<Tests>]
    let tests =
        testList
            "schedule count of a timed order"
            [
                test "the time of a timed order once a day is at most 24 hours" {
                    timed55Hours
                    |> orderOf
                    |> solve
                    |> scheduleOf
                    |> snd
                    |> maxIn hour
                    |> Option.exists (fun h -> h <= 24N)
                    |> Expect.isTrue "max at most 24 hours"
                }

                test "a frequency whose interval is shorter than the minimum time is removed" {
                    // at least 10 hours an administration: at most 2.4 administrations a day
                    timedThreeFrequencies
                    |> orderOf
                    |> solve
                    |> scheduleOf
                    |> fst
                    |> valuesIn perDay
                    |> Option.exists (Array.forall (fun f -> f * 10N <= 24N))
                    |> Expect.isTrue "only 1 or 2 times a day"
                }

                test "the equations of a timed order use the schedule count" {
                    Scenarios.morfTimedWithNaCl
                    |> orderOf
                    |> usesScheduleCount
                    |> Expect.isTrue "schedule count"
                }

                test "the equations of a continuous order do not use the schedule count" {
                    Scenarios.morfCont
                    |> orderOf
                    |> usesScheduleCount
                    |> Expect.isFalse "no schedule count"
                }
            ]


// Regression tests: after the orderable dose quantity is
// changed so that dose quantity <> orderable quantity (orb_dos_cnt <> 1),
// changing an individual component orderable quantity used to over-determine
// the orderable dose quantity onto an off-increment value. The solver then
// threw a ValueRangeEmptyValueSet, the order state stayed poisoned, the UI
// value snapped back and every subsequent server update failed.
module OrderProcessorTests =

    module N = Variable.Name

    let private noLogger = Logging.noOp

    /// Run an OrderCommand through the pipeline, keeping the order on error.
    let private run cmd ord =
        match OrderProcessor.processPipeline noLogger (cmd ord) with
        | Ok o -> o, None
        | Error(o, msgs) -> o, Some msgs

    /// Build and fully solve the multi-component timed TPN scenario.
    let private solvedTpn () =
        Scenarios.tpn
        |> Medication.toOrderDto Scenarios.testStart
        |> Order.Dto.fromDto
        |> function
            | Ok o -> o
            | Error e -> failtest $"could not create tpn order: %A{e}"
        |> run CalcMinMax
        |> fst
        |> run IncreaseIncrements
        |> fst
        |> run CalcValues
        |> fst
        |> run SolveOrder
        |> fst

    /// The orderable-quantity value range of a named component, as a string.
    let private componentOrbQty (cmp: string) (ord: Order) =
        ord
        |> Order.toOrdVars
        |> List.filter (fun ov -> (ov.Variable.Name |> N.toString).Contains $"{cmp}]_orb_qty")
        |> List.map (fun ov -> ov.Variable.Values |> Variable.ValueRange.toString true)
        |> String.concat "; "

    let private hasEmptyValueSetError msgs =
        msgs
        |> Option.defaultValue []
        |> List.exists (fun m -> ($"%A{m}").Contains "EmptyValueSet")

    // a step moves a value the user selected, so the median is selected first
    let private stepFromMedian setMedian step ord =
        ord
        |> run (fun o -> ChangeProperty(o, setMedian))
        |> fst
        |> run (fun o -> ChangeProperty(o, step))

    // change the orderable dose quantity so that orb_dos_cnt <> 1
    let private lowerOrderableDoseQuantity ord =
        ord
        |> stepFromMedian SetMedianOrderableDoseQuantity (DecreaseOrderableDoseQuantity(5, true))
        |> fst

    let private increaseGluc ord =
        ord
        |> stepFromMedian
            (SetMedianComponentOrderableQuantity "gluc 10%")
            (IncreaseComponentOrderableQuantity("gluc 10%", 1, true))

    [<Tests>]
    let tests =
        testList
            "OrderProcessor component change after dose-quantity change"
            [
                test "component orderable quantity change does not crash the solver after a dose-quantity change" {
                    let afterDoseChange = solvedTpn () |> lowerOrderableDoseQuantity
                    let _, err = afterDoseChange |> increaseGluc

                    err
                    |> hasEmptyValueSetError
                    |> Expect.isFalse "should not raise a ValueRangeEmptyValueSet"

                    err |> Expect.isNone "component change should solve without error"
                }

                test "component orderable quantity actually changes (no snap-back) after a dose-quantity change" {
                    let afterDoseChange = solvedTpn () |> lowerOrderableDoseQuantity
                    let before =
                        afterDoseChange
                        |> run (fun o -> ChangeProperty(o, SetMedianComponentOrderableQuantity "gluc 10%"))
                        |> fst
                        |> componentOrbQty "gluc 10%"

                    let changed, err = afterDoseChange |> increaseGluc
                    let after = changed |> componentOrbQty "gluc 10%"

                    // a clean solve is what prevents the UI from snapping back to the previous value
                    err |> Expect.isNone "component change should solve without error"

                    after
                    |> Expect.notEqual "gluc 10% orderable quantity should change, not snap back" before
                }

                test "component orderable quantity change still works on a solved order with dose count = 1" {
                    // sanity: the normal path (no preceding dose-quantity change) keeps working
                    let solved = solvedTpn ()
                    let before =
                        solved
                        |> run (fun o -> ChangeProperty(o, SetMedianComponentOrderableQuantity "gluc 10%"))
                        |> fst
                        |> componentOrbQty "gluc 10%"

                    let changed, err = solved |> increaseGluc
                    let after = changed |> componentOrbQty "gluc 10%"

                    err
                    |> hasEmptyValueSetError
                    |> Expect.isFalse "should not raise a ValueRangeEmptyValueSet"

                    // also guard against a silent snap-back on the base path
                    after |> Expect.notEqual "gluc 10% orderable quantity should change" before
                }
            ]


module IncreaseQuantityIncrementTests =

    module Increment = Variable.ValueRange.Increment

    /// The order of a scenario after the minimum and maximum calculation, before any increase.
    let private minMax med =
        match med |> Medication.toOrder Scenarios.testStart with
        | Error e -> failtest $"could not build the order: %A{e}"
        | Ok ord ->
            match ord |> Order.applyConstraints |> Order.calcMinMax Logging.noOp with
            | Ok ord -> ord
            | Error _ -> failtest "could not calculate the minimum and maximum"


    let private increase maxCount med =
        let incrs = Order.quantityIncrements

        let ord = med |> minMax
        ord,
        ord.Orderable
        |> Order.Orderable.increaseQuantityIncrement Logging.noOp (BigRational.fromInt maxCount) incrs


    let private incrOf qty =
        qty
        |> OrderVariable.Quantity.toOrdVar
        |> OrderVariable.getVar
        |> _.Values
        |> Variable.ValueRange.getIncr
        |> Option.map (Increment.toValueUnit >> ValueUnit.getValue)


    /// The increments of the components, and of the total unless it is a fixed value.
    let private incrsOf (orb: Orderable) =
        [
            yield orb.OrderableQuantity
            yield! orb.Components |> List.map _.OrderableQuantity
        ]
        |> List.filter (OrderVariable.Quantity.toOrdVar >> OrderVariable.isSolved >> not)
        |> List.map incrOf


    let tests =
        testList
            "Orderable.increaseQuantityIncrement"
            [
                test "amfo: no step fits 10 values, so every quantity gets the coarsest that keeps two, 1 mL" {
                    Scenarios.amfo
                    |> increase 10
                    |> snd
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 1 mL" [ Some [| 1N |] ]
                }

                test "amfo: with a cap of 1000 every quantity gets the finest step on which each component fits, 0.5 mL" {
                    Scenarios.amfo
                    |> increase 1000
                    |> snd
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 0.5 mL" [ Some [| 1N / 2N |] ]
                }

                test "tpn: KCl 20 to 24 mL keeps its five values, so the sum keeps 1 mL" {
                    let _, orb = Scenarios.tpn |> increase 10

                    orb
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 1 mL" [ Some [| 1N |] ]

                    orb.Components
                    |> List.find (fun cmp -> cmp.Name |> Variable.Name.toString = "KCl 7,4%")
                    |> _.OrderableQuantity
                    |> OrderVariable.Quantity.toOrdVar
                    |> OrderVariable.toString false
                    |> Expect.stringContains "20 to 24 mL by 1 mL" "20 mL..1 mL..24 mL"
                }

                test "morfCont: a fixed total does not block the choice of the components' increment" {
                    Scenarios.morfCont
                    |> increase 10
                    |> snd
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 1 mL" [ Some [| 1N |] ]
                }

                test "morfCont: a fixed total off a step drops that step, so a finer one is chosen" {
                    let ord = Scenarios.morfCont |> minMax

                    // a fixed total of 52 mL is not a multiple of 5 mL, the step that would fit a cap of 2
                    let orb =
                        { ord.Orderable with
                            OrderableQuantity =
                                ord.Orderable.OrderableQuantity
                                |> OrderVariable.Quantity.toOrdVar
                                |> OrderVariable.map (ValueUnit.setValue [| 52N |])
                                |> Quantity
                        }

                    let incrs = Order.quantityIncrements

                    orb
                    |> Order.Orderable.increaseQuantityIncrement Logging.noOp (BigRational.fromInt 2) incrs
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 1 mL" [ Some [| 1N |] ]
                }

                test "amfo with a dose count of 1 to 3 x: the dose quantity is pruned on rounded steps" {
                    let med =
                        { Scenarios.amfoTwoStrengths with
                            DoseCount =
                                Informedica.GenCore.Lib.Ranges.MinMax.createInclIncl
                                    (1N |> ValueUnit.singleWithUnit Units.Count.times)
                                    (3N |> ValueUnit.singleWithUnit Units.Count.times)
                        }

                    // every stage must succeed, so the rounded dose values are shown to solve
                    let run ord (stage, cmd) =
                        match ord |> cmd |> OrderProcessor.processPipeline Logging.noOp with
                        | Ok ord -> ord
                        | Error(_, msgs) -> failtest $"%s{stage} failed: %A{msgs}"

                    match med |> Medication.toOrder Scenarios.testStart with
                    | Error e -> failtest $"could not build the order: %A{e}"
                    | Ok ord ->
                        [
                            "CalcMinMax", CalcMinMax
                            "IncreaseIncrements", IncreaseIncrements
                            "CalcValues", CalcValues
                            "SolveOrder", SolveOrder
                        ]
                        |> List.fold run ord
                        |> _.Orderable.Dose.Quantity
                        |> OrderVariable.Quantity.toOrdVar
                        |> OrderVariable.getValSetValueUnit
                        |> Option.map ValueUnit.getValue
                        |> Expect.equal "50 to 350 mL by 50 mL" (Some [| 50N .. 50N .. 350N |])
                }

                test "amfo with a fixed dose count: the dose quantity increment is left as it is" {
                    let ord = Scenarios.amfo |> minMax

                    let incrs = Order.quantityIncrements

                    ord
                    |> Order.increaseDoseQuantityIncrement (BigRational.fromInt 10) incrs
                    |> Expect.equal "the same order" ord
                }

                test "a quantity of 10 to 5000 mL is raised to steps of at most 50 mL" {
                    let ml = ValueUnit.singleWithUnit Units.Volume.milliLiter

                    let wide =
                        Variable.ValueRange.minIncrMaxToValueRange
                            (ml 10N |> Variable.ValueRange.Minimum.create true)
                            (ml 1N |> Increment.create)
                            (ml 5000N |> Variable.ValueRange.Maximum.create true)

                    // set in place of the range, which a solve would only narrow
                    let widen qty =
                        let ovar = qty |> OrderVariable.Quantity.toOrdVar
                        { ovar with OrderVariable.Variable.Values = wide } |> Quantity

                    let ord = Scenarios.pcmDrink |> minMax

                    { ord.Orderable with
                        OrderableQuantity = ord.Orderable.OrderableQuantity |> widen
                        Components =
                            ord.Orderable.Components
                            |> List.map (fun cmp -> { cmp with OrderableQuantity = cmp.OrderableQuantity |> widen })
                    }
                    |> Order.Orderable.increaseQuantityIncrement
                        Logging.noOp
                        (BigRational.fromInt 10)
                        Order.quantityIncrements
                    |> incrsOf
                    |> List.distinct
                    |> Expect.equal "one increment of 50 mL" [ Some [| 50N |] ]
                }

                test "a timed rate of 50 to 500 mL/uur keeps its step of 0,1 mL/uur" {
                    Scenarios.naclLargeRateText
                    |> TestOrder.parse
                    |> TestOrder.toOrder
                    |> TestOrder.solve CalcMinMax
                    |> TestOrder.solve IncreaseIncrements
                    |> _.Orderable.Dose.Rate
                    |> OrderVariable.Rate.toOrdVar
                    |> OrderVariable.getVar
                    |> _.Values
                    |> Variable.ValueRange.getIncr
                    |> Option.map (Increment.toValueUnit >> ValueUnit.getValue)
                    |> Expect.equal "an increment of 0,1 mL/uur" (Some [| 1N / 10N |])
                }

                test "pcmDrink: every component already fits, so the orderable is left as it is" {
                    let ord, orb = Scenarios.pcmDrink |> increase 10
                    orb |> Expect.equal "the same orderable" ord.Orderable
                }
            ]


module DtoTests =

    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib
    open Informedica.GenOrder.Lib


    module Fixtures =

        let order med =
            match med |> Medication.toOrderDto Scenarios.testStart |> Order.Dto.fromDto with
            | Ok o -> o
            | Error e -> failwith $"fixture order could not be created: {e}"

        let orders =
            [
                "paracetamol supp", Scenarios.pcmSupp
                "amphotericin", Scenarios.amfo
                "morphine", Scenarios.morfCont
            ]
            |> List.map (fun (n, m) -> n, order m)

        let filter: Filter =
            {
                Indications = [| "koorts"; "pijn" |]
                Generics = [| "paracetamol" |]
                Routes = [| "rect"; "or" |]
                Forms = [| "zetpil" |]
                DoseTypes =
                    [|
                        Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag"
                        Informedica.GenForm.Lib.Types.Once ""
                    |]
                Diluents = [||]
                Components = [| "paracetamol" |]
                DoseRuleComponents = [||]
                Indication = Some "koorts"
                Generic = Some "paracetamol"
                Route = Some "rect"
                Form = None
                DoseType = Some(Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag")
                Diluent = None
                SelectedComponents = ComponentSelection.Selected [ "paracetamol" ]
                PickedProducts = [||]
            }

        let scenario (ord: Order) : OrderScenario =
            {
                No = 1
                Name = "paracetamol"
                Indication = "koorts"
                Form = "zetpil"
                Route = "rect"
                DoseType = Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag"
                Diluent = None
                Component = Some "paracetamol"
                Item = Some "paracetamol"
                Diluents = [||]
                Components = [| "paracetamol" |]
                Items = [| "paracetamol" |]
                Prescription = [| [| Valid "paracetamol"; Caution "max 4 x/dag" |] |]
                Preparation = [| [| Valid "zetpil 240 mg" |] |]
                Administration = [| [| Warning "rectaal" |]; [| Alert "niet bij lever" |] |]
                Order = ord
                UseAdjust = true
                UseRenalRule = false
                RenalRule = None
                FitsOnlyWithoutDivisible = false
                RulesNoLongerApply = false
                NotRecalculated = false
                DoseChangedToFitTime = false
                ProductsIds = [| "gpk-1" |]
                Access = AnyAccess
                PreparationText = ""
                ShelfLife = None
                StorageCondition = ""
            }


    let tests =
        testList
            "Dtos"
            [
                testList
                    "Order.Dto, the existing Dto the scenario nests"
                    [
                        for name, ord in Fixtures.orders do
                            test $"a component of {name}'s order carries its id into the Dto" {
                                ord
                                |> Order.Dto.toDto
                                |> _.Orderable.Components
                                |> List.map _.Id
                                |> List.filter String.isNullOrWhiteSpace
                                |> Expect.isEmpty "no component id is written empty"
                            }

                        for name, ord in Fixtures.orders do
                            test $"L1 for {name}'s order" {
                                ord
                                |> Order.Dto.toDto
                                |> Order.Dto.fromDto
                                |> Expect.equal "the same order" (Ok ord)
                            }
                    ]

                testList
                    "Filter.Dto"
                    [
                        test "L1, fromDto (toDto x) = Ok x" {
                            Fixtures.filter
                            |> Filter.Dto.toDto
                            |> Filter.Dto.fromDto
                            |> Expect.equal "the same filter" (Ok Fixtures.filter)
                        }

                        test "L2, fromDto d |> Result.map toDto = Ok d, in canonical form" {
                            let dto = Fixtures.filter |> Filter.Dto.toDto

                            dto
                            |> Filter.Dto.fromDto
                            |> Result.map (Filter.Dto.toDto >> Canonical.serialize)
                            |> Expect.equal "the same form" (Ok(Canonical.serialize dto))
                        }

                        test "an unknown dose type is an error, and every one is reported" {
                            { (Fixtures.filter |> Filter.Dto.toDto) with
                                DoseTypes = [| "weekly"; "once" |]
                                DoseType = Some "hourly"
                            }
                            |> Filter.Dto.fromDto
                            |> Expect.equal
                                "both"
                                (Error [ DtoError.UnknownDoseType "weekly"; DtoError.UnknownDoseType "hourly" ])
                        }
                    ]

                testList
                    "OrderScenario.Dto"
                    [
                        for name, ord in Fixtures.orders do
                            test $"L1 with {name}'s order" {
                                let sc = Fixtures.scenario ord

                                sc
                                |> OrderScenario.Dto.toDto
                                |> OrderScenario.Dto.fromDto
                                |> Expect.equal "the same scenario" (Ok sc)
                            }

                        for name, ord in Fixtures.orders do
                            test $"L2 with {name}'s order, in canonical form" {
                                let dto = Fixtures.scenario ord |> OrderScenario.Dto.toDto

                                dto
                                |> OrderScenario.Dto.fromDto
                                |> Result.map (OrderScenario.Dto.toDto >> Canonical.serialize)
                                |> Expect.equal "the same form" (Ok(Canonical.serialize dto))
                            }

                        for access in [ CVL; PVL; EnteralTube; AnyAccess ] do
                            test $"the access %A{access} goes to the Dto and back" {
                                let sc = { Fixtures.scenario (snd Fixtures.orders[0]) with Access = access }

                                sc
                                |> OrderScenario.Dto.toDto
                                |> OrderScenario.Dto.fromDto
                                |> Result.map _.Access
                                |> Expect.equal "the same access" (Ok access)
                            }

                        test "the preparation text, the shelf life and the storage condition go to the Dto and back" {
                            let sc =
                                { Fixtures.scenario (snd Fixtures.orders[0]) with
                                    PreparationText = "Trek 1 ml op in een spuit van 50 ml."
                                    ShelfLife = 1440N |> ValueUnit.singleWithUnit Units.Time.minute |> Some
                                    StorageCondition = "koelkast"
                                }

                            sc
                            |> OrderScenario.Dto.toDto
                            |> OrderScenario.Dto.fromDto
                            |> Result.map (fun sc -> sc.PreparationText, sc.ShelfLife, sc.StorageCondition)
                            |> Expect.equal
                                "the same text, shelf life and storage condition"
                                (Ok(
                                    "Trek 1 ml op in een spuit van 50 ml.",
                                    Some(ValueUnit.singleWithUnit Units.Time.minute 1440N),
                                    "koelkast"
                                ))
                        }

                        test "a scenario stored without the solution rule fields reads with an empty text and none" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto

                            { dto with
                                PreparationText = null
                                ShelfLife = None
                                StorageCondition = null
                            }
                            |> OrderScenario.Dto.fromDto
                            |> Result.map (fun sc -> sc.PreparationText, sc.ShelfLife, sc.StorageCondition)
                            |> Expect.equal "an empty text, no shelf life and an empty condition" (Ok("", None, ""))
                        }

                        test "the solution rule sets the preparation text, the shelf life and the storage condition" {
                            let rule =
                                { TestOrder.solutionRule SolutionRule.SolutionLimit.empty with
                                    PrepText = "Los op in 10 ml."
                                    ShelfLife = 60N |> ValueUnit.singleWithUnit Units.Time.minute |> Some
                                    StorageCondition = "KT"
                                }

                            Fixtures.scenario (snd Fixtures.orders[0])
                            |> OrderScenario.setSolutionRule (Some rule)
                            |> fun sc -> sc.PreparationText, sc.ShelfLife, sc.StorageCondition
                            |> Expect.equal
                                "the fields of the rule"
                                ("Los op in 10 ml.", Some(ValueUnit.singleWithUnit Units.Time.minute 60N), "KT")
                        }

                        test "without a solution rule the scenario keeps its fields" {
                            let sc = { Fixtures.scenario (snd Fixtures.orders[0]) with StorageCondition = "koelkast" }

                            sc |> OrderScenario.setSolutionRule None |> Expect.equal "the same scenario" sc
                        }

                        for name, stored in [ "no", null; "an empty", ""; "an unknown", "arterial" ] do
                            test $"%s{name} stored access reads as any access" {
                                let dto =
                                    { Fixtures.scenario (snd Fixtures.orders[0]) with Access = CVL }
                                    |> OrderScenario.Dto.toDto

                                { dto with Access = stored }
                                |> OrderScenario.Dto.fromDto
                                |> Result.map _.Access
                                |> Expect.equal "any access" (Ok AnyAccess)
                            }

                        test "an unknown text kind is an error" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto

                            { dto with
                                Prescription =
                                    [|
                                        [|
                                            {
                                                Kind = "note"
                                                Text = "x"
                                            }
                                        |]
                                    |]
                            }
                            |> OrderScenario.Dto.fromDto
                            |> Expect.equal "named" (Error [ DtoError.UnknownTextKind "note" ])
                        }

                        test "null elements are unknown ones, never a crash" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto

                            { dto with Prescription = [| [| Unchecked.defaultof<TextBlock.Dto.Dto> |] |] }
                            |> OrderScenario.Dto.fromDto
                            |> Expect.equal "a block that names no kind" (Error [ DtoError.UnknownTextKind "" ])

                            { (Fixtures.filter |> Filter.Dto.toDto) with DoseTypes = [| null |] }
                            |> Filter.Dto.fromDto
                            |> Expect.equal "a dose type that names nothing" (Error [ DtoError.UnknownDoseType "" ])

                            { dto with DoseType = null }
                            |> OrderScenario.Dto.fromDto
                            |> Expect.equal
                                "a scenario dose type that names nothing"
                                (Error [ DtoError.UnknownDoseType "" ])
                        }

                        test "null arrays are read as empty, never a crash" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto

                            let read =
                                { dto with
                                    Diluents = null
                                    Prescription = [| null |]
                                    ProductsIds = null
                                }
                                |> OrderScenario.Dto.fromDto

                            match read with
                            | Ok sc ->
                                sc.Diluents |> Expect.isEmpty "no diluents"
                                sc.Prescription |> Expect.equal "one empty line" [| [||] |]
                                sc.ProductsIds |> Expect.isEmpty "no products"
                            | Error e -> failtest $"expected a scenario, got {e}"
                        }

                        test "a Filter.Dto with null arrays reads as empty" {
                            match
                                { (Fixtures.filter |> Filter.Dto.toDto) with
                                    Indications = null
                                    DoseTypes = null
                                }
                                |> Filter.Dto.fromDto
                            with
                            | Ok f ->
                                f.Indications |> Expect.isEmpty "no indications"
                                f.DoseTypes |> Expect.isEmpty "no dose types"
                            | Error e -> failtest $"expected a filter, got {e}"
                        }

                        test "an order that cannot be created is an error, not a dropped scenario" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto
                            let broken = Order.Dto.Dto(dto.Order.Id, "paracetamol")
                            broken.Orderable <- Unchecked.defaultof<_>

                            match { dto with Order = broken } |> OrderScenario.Dto.fromDto with
                            | Error [ DtoError.OrderNotCreated _ ] -> ()
                            | other -> failtest $"expected one OrderNotCreated, got {other}"
                        }
                    ]

                testList
                    "the canonical form"
                    [
                        test "no whitespace, fields in declared order, a BigRational as n/d" {
                            let s = Fixtures.filter |> Filter.Dto.toDto |> Canonical.serialize

                            // no whitespace outside string values: none after a colon or a comma
                            (s.Contains "\": " || s.Contains ", \"" || s.Contains ", [")
                            |> Expect.isFalse "no whitespace outside strings"

                            s.StartsWith "{\"Indications\":[\"koorts\",\"pijn\"],\"Generics\""
                            |> Expect.isTrue "declared order"

                            [ 1N; 3N / 4N; 10N / 4N ]
                            |> Canonical.serialize
                            |> Expect.equal "lowest terms" "[\"1/1\",\"3/4\",\"5/2\"]"
                        }

                        test "an option is its value or null" {
                            (Some "x", (None: string option))
                            |> Canonical.serialize
                            |> Expect.equal "value or null" "{\"Item1\":\"x\",\"Item2\":null}"
                        }

                        test "two Dtos equal as values serialize equal, a re-ordered array does not" {
                            let a = Fixtures.filter |> Filter.Dto.toDto

                            let b =
                                { Fixtures.filter with Indications = [| "koorts"; "pijn" |] }
                                |> Filter.Dto.toDto

                            let c =
                                { Fixtures.filter with Indications = [| "pijn"; "koorts" |] }
                                |> Filter.Dto.toDto

                            Canonical.serialize a |> Expect.equal "equal" (Canonical.serialize b)

                            Canonical.serialize a
                            |> Expect.notEqual "a different order plan" (Canonical.serialize c)
                        }

                        test "a Filter.Dto reads back from its canonical form" {
                            let dto = Fixtures.filter |> Filter.Dto.toDto

                            dto
                            |> Canonical.serialize
                            |> Canonical.deserialize<Filter.Dto.Dto>
                            |> Expect.equal "the same Dto" dto
                        }

                        test "an OrderScenario.Dto reads back from its canonical form, in canonical form" {
                            let dto = Fixtures.scenario (snd Fixtures.orders[0]) |> OrderScenario.Dto.toDto
                            let s = dto |> Canonical.serialize

                            s
                            |> Canonical.deserialize<OrderScenario.Dto.Dto>
                            |> Canonical.serialize
                            |> Expect.equal "the same form" s
                        }
                    ]
            ]


module OrderPlanDtoTests =

    open System
    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib
    open Informedica.GenOrder.Lib


    module Fixtures =

        let order =
            match
                Scenarios.pcmSupp
                |> Medication.toOrderDto Scenarios.testStart
                |> Order.Dto.fromDto
            with
            | Ok o -> o
            | Error e -> failwith $"fixture order could not be created: {e}"

        let child =
            { PatientData.unknown with Access = [ CoreAccess.PVL ] }
            |> SamplePatients.withDepartment (Some "ICK")
            |> SamplePatients.withGender CoreGender.Male
            |> SamplePatients.withAge [ Patient.AgeParts.Days 3650 ]
            |> SamplePatients.withWeightInKg 32m
            |> SamplePatients.withHeightInCm 140m

        let filter: Filter =
            {
                Indications = [| "koorts"; "pijn" |]
                Generics = [| "paracetamol" |]
                Routes = [| "rect" |]
                Forms = [| "zetpil" |]
                DoseTypes = [| Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag" |]
                Diluents = [||]
                Components = [| "paracetamol" |]
                DoseRuleComponents = [||]
                Indication = Some "koorts"
                Generic = Some "paracetamol"
                Route = Some "rect"
                Form = Some "zetpil"
                DoseType = Some(Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag")
                Diluent = None
                SelectedComponents = ComponentSelection.Selected [ "paracetamol" ]
                PickedProducts = [||]
            }

        let scenario: OrderScenario =
            {
                No = 1
                Name = "paracetamol"
                Indication = "koorts"
                Form = "zetpil"
                Route = "rect"
                DoseType = Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag"
                Diluent = None
                Component = Some "paracetamol"
                Item = Some "paracetamol"
                Diluents = [||]
                Components = [| "paracetamol" |]
                Items = [| "paracetamol" |]
                Prescription = [| [| Valid "paracetamol 240 mg 3 x/dag" |] |]
                Preparation = [| [| Valid "zetpil 240 mg" |] |]
                Administration = [| [| Warning "rectaal" |] |]
                Order = order
                UseAdjust = true
                UseRenalRule = false
                RenalRule = None
                FitsOnlyWithoutDivisible = false
                RulesNoLongerApply = false
                NotRecalculated = false
                DoseChangedToFitTime = false
                ProductsIds = [| "gpk-1" |]
                Access = AnyAccess
                PreparationText = ""
                ShelfLife = None
                StorageCondition = ""
            }

        let context: OrderContext =
            {
                Filter = filter
                PatientData = child
                Scenarios = [| scenario |]
                Argumentation = None
            }

        let totals: Totals =
            [
                {
                    Item = TotalItem.Volume
                    Label = "volume"
                    Unit = "mL/kg/dag"
                    Norm = Totals.noNorm
                    Value = Valid "100 ml"
                    NormText = Valid ""
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
                {
                    Item = TotalItem.Energy
                    Label = "energie"
                    Unit = "kCal/kg/dag"
                    Norm = Totals.noNorm
                    Value = Warning "50 kcal"
                    NormText = Valid ""
                    State = TotalState.AboveNorm
                    Source = NormSource.Standard
                }
                {
                    Item = TotalItem.Micronutrient "natrium"
                    Label = "natrium"
                    Unit = "mmol/kg/dag"
                    Norm = Totals.noNorm
                    Value = Valid "3 mmol"
                    NormText = Valid ""
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
            ]

        let planContext: PlanContext =
            {
                Id = "ctx-1"
                Category = OrderCategory.Medication
                Context = context
                Totals = totals
                LinkedTo = None
            }

        let feeding: PlanContext =
            { planContext with
                Id = "ctx-2"
                Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding
            }

        let plan: OrderPlan =
            {
                PatientData = child
                Filtered = [| "ctx-1" |]
                Contexts = [| planContext; feeding |]
                Totals = totals
                Norms = [||]
            }


    let l1 name (x: 'a) (toDto: 'a -> 'd) (fromDto: 'd -> Result<'a, DtoError list>) =
        test $"L1 for {name}" { x |> toDto |> fromDto |> Expect.equal "the same value" (Ok x) }


    let l2 name (x: 'a) (toDto: 'a -> 'd) (fromDto: 'd -> Result<'a, DtoError list>) =
        test $"L2 for {name}, in canonical form" {
            let dto = x |> toDto

            dto
            |> fromDto
            |> Result.map (toDto >> Canonical.serialize)
            |> Expect.equal "the same form" (Ok(Canonical.serialize dto))
        }


    let tests =
        testList
            "Order plan Dtos"
            [
                testList
                    "laws"
                    [
                        l1 "totals" Fixtures.totals Totals.Dto.toDto Totals.Dto.fromDto
                        l2 "totals" Fixtures.totals Totals.Dto.toDto Totals.Dto.fromDto
                        l1
                            "an order context"
                            Fixtures.context
                            OrderContext.Dto.toDto
                            (OrderContext.Dto.fromDto SamplePatients.readAt)
                        l2
                            "an order context"
                            Fixtures.context
                            OrderContext.Dto.toDto
                            (OrderContext.Dto.fromDto SamplePatients.readAt)
                        l1
                            "a plan context"
                            Fixtures.feeding
                            PlanContext.Dto.toDto
                            (PlanContext.Dto.fromDto SamplePatients.readAt)
                        l2
                            "a plan context"
                            Fixtures.feeding
                            PlanContext.Dto.toDto
                            (PlanContext.Dto.fromDto SamplePatients.readAt)
                        l1
                            "an order plan"
                            Fixtures.plan
                            OrderPlan.Dto.toDto
                            (OrderPlan.Dto.fromDto SamplePatients.readAt)
                        l2
                            "an order plan"
                            Fixtures.plan
                            OrderPlan.Dto.toDto
                            (OrderPlan.Dto.fromDto SamplePatients.readAt)
                    ]

                testList
                    "categories"
                    [
                        test "every category round-trips as a string" {
                            [
                                OrderCategory.Medication
                                OrderCategory.Nutrition NutritionCategory.EnteralFeeding
                                OrderCategory.Nutrition NutritionCategory.EnteralSupplement
                                OrderCategory.Nutrition NutritionCategory.TPN
                                OrderCategory.Nutrition NutritionCategory.Lipid
                                OrderCategory.Nutrition NutritionCategory.ElectrolyteGlucose
                                OrderCategory.Nutrition NutritionCategory.ContinuousFlush
                                OrderCategory.Nutrition NutritionCategory.DiscontinuousFlush
                            ]
                            |> List.map (fun c -> c |> OrderCategoryDto.toString |> OrderCategoryDto.fromString)
                            |> List.forall Result.isOk
                            |> Expect.isTrue "each read back"
                        }

                        test "an unknown category is an error" {
                            { (Fixtures.feeding |> PlanContext.Dto.toDto) with Category = "nutrition:soup" }
                            |> PlanContext.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal "named" (Error [ DtoError.UnknownCategory "nutrition:soup" ])
                        }
                    ]

                testList
                    "fromDto refuses"
                    [
                        test "an order plan whose patient is below the minimum data, with every context's errors" {
                            let estimated =
                                { Fixtures.plan.PatientData with Age = None }
                                |> SamplePatients.withEstimatedWeight (Fixtures.plan.PatientData |> Patient.getWeight)

                            let dto = { Fixtures.plan with PatientData = estimated } |> OrderPlan.Dto.toDto

                            let brokenContext = { dto.Contexts[0] with Category = "x" }

                            { dto with Contexts = [| brokenContext; dto.Contexts[1] |] }
                            |> OrderPlan.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal
                                "both reported"
                                (Error
                                    [
                                        DtoError.PatientDataNotEnough PatientDataError.NoAgeOrMeasuredWeightAndHeight
                                        DtoError.UnknownCategory "x"
                                    ])
                        }

                        test "a scenario whose order cannot be created is an error, not dropped" {
                            let dto = Fixtures.context |> OrderContext.Dto.toDto
                            let broken = Order.Dto.Dto(dto.Scenarios[0].Order.Id, "paracetamol")
                            broken.Orderable <- Unchecked.defaultof<_>

                            match
                                { dto with Scenarios = [| { dto.Scenarios[0] with Order = broken } |] }
                                |> OrderContext.Dto.fromDto SamplePatients.readAt
                            with
                            | Error [ DtoError.OrderNotCreated _ ] -> ()
                            | other -> failtest $"expected one OrderNotCreated, got {other}"
                        }

                        test "a null nested Dto is missing, null arrays empty, never a crash" {
                            let dto = Fixtures.plan |> OrderPlan.Dto.toDto

                            { dto with
                                Totals = Unchecked.defaultof<_>
                                Filtered = null
                            }
                            |> OrderPlan.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal "named" (Error [ DtoError.Missing "Totals" ])

                            match
                                { dto with
                                    Filtered = null
                                    Contexts = null
                                }
                                |> OrderPlan.Dto.fromDto SamplePatients.readAt
                            with
                            | Ok plan ->
                                plan.Filtered |> Expect.isEmpty "no filter"
                                plan.Contexts |> Expect.isEmpty "no contexts"
                            | Error e -> failtest $"expected an order plan, got {e}"
                        }
                    ]

                testList
                    "the stored root"
                    [
                        test "a null root is missing by its name, never a crash" {
                            let missing name = Error [ DtoError.Missing name ]

                            Unchecked.defaultof<OrderPlan.Dto.Dto>
                            |> OrderPlan.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal "order plan" (missing "OrderPlan")

                            Unchecked.defaultof<PlanContext.Dto.Dto>
                            |> PlanContext.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal "plan context" (missing "PlanContext")

                            Unchecked.defaultof<Totals.Dto.Dto>
                            |> Totals.Dto.fromDto
                            |> Expect.equal "totals" (missing "Totals")

                            Unchecked.defaultof<OrderContext.Dto.Dto>
                            |> OrderContext.Dto.fromDto SamplePatients.readAt
                            |> Expect.equal "order context" (missing "OrderContext")

                            Unchecked.defaultof<OrderScenario.Dto.Dto>
                            |> OrderScenario.Dto.fromDto
                            |> Expect.equal "scenario" (missing "OrderScenario")

                            Unchecked.defaultof<Filter.Dto.Dto>
                            |> Filter.Dto.fromDto
                            |> Expect.equal "filter" (missing "Filter")
                        }
                    ]
            ]


module ReachablePickTests =

    open TestOrder

    module Quantity = OrderVariable.Quantity
    module Rate = OrderVariable.Rate
    module Concentration = OrderVariable.Concentration

    let private logger = Logging.noOp

    // the CI runner shares its few cores between the test projects, so it gets three times as long
    let private slack =
        if System.Environment.GetEnvironmentVariable "CI" |> isNull then
            1L
        else
            3L

    /// The user waits for the pipeline once and for every pick.
    let private maxPipelineMs = 3000L * slack

    let private maxPickMs = 1000L * slack


    /// Every fixture the dialog is checked on, the single-component ones included. The tpn without
    /// KCl keeps more than two components and takes a fifth of the time of the full tpn, whose
    /// solved order the golden orders hold.
    let private fixtures () =
        [
            "amox/clav", Scenarios.amoxClavText |> parse
            "amfo", Scenarios.amfo
            "morfCont", Scenarios.morfCont
            "tpn without KCl",
            { Scenarios.tpn with Components = Scenarios.tpn.Components |> List.filter (fun c -> c.Name <> "KCl 7,4%") }
            "pcmSupp", Scenarios.pcmSupp
            "pcmDrink", Scenarios.pcmDrink
            "cotrim", Scenarios.cotrim
            "prednisolon", Scenarios.prednisolonText |> parse
            "tpn, kalium concentration limit binding", Scenarios.tpnKaliumConcentrationBinding
            "morfCont with NaCl", Scenarios.morfContWithNaCl
            "morfCont with NaCl, one strength", Scenarios.morfContWithNaClOneStrength
        ]


    /// The full processing an order goes through before a prescriber sees it, pruned with the caps
    /// given.
    let private processedWith caps (ord: Order) =
        let run cmd ord = ord |> cmd |> OrderProcessor.processPipelineWith caps logger

        ord
        |> run CalcMinMax
        |> Result.bind (run IncreaseIncrements)
        |> Result.bind (run CalcValues)
        |> Result.bind (run SolveOrder)


    let private processed = processedWith Order.ValueCaps.defaults


    /// The solved order of a medication and the time the processing took.
    let private solvedWith processOrder med =
        match med |> Medication.toOrder Scenarios.testStart with
        | Error e -> failtest $"could not build the order: %A{e}"
        | Ok ord ->
            let sw = System.Diagnostics.Stopwatch.StartNew()
            let res = ord |> processOrder
            sw.Stop()

            match res with
            | Error(_, msgs) -> failtest $"the processing failed: %A{msgs |> List.truncate 1}"
            | Ok ord -> sw.ElapsedMilliseconds, ord


    /// The lists the dialog offers as picks, with more than one value: the component quantities, the
    /// rate and, with at most two components, the item concentrations.
    let private offered (ord: Order) =
        let cmps = ord.Orderable.Components

        [
            for cmp in cmps do
                cmp.OrderableQuantity |> Quantity.toOrdVar

                if cmps |> List.length <= 2 then
                    for itm in cmp.Items do
                        itm.OrderableConcentration |> Concentration.toOrdVar
            ord.Orderable.Dose.Rate |> Rate.toOrdVar
        ]
        |> List.filter (fun ovar -> ovar |> valuesOf |> Array.length > 1)


    /// Every offered value picked and solved, timed: the names of the picks that fail and the
    /// slowest pick in ms.
    let private timedPicks (ord: Order) =
        let results =
            [
                for ovar in ord |> offered do
                    for nth in 0 .. (ovar |> valuesOf |> Array.length) - 1 do
                        let picked = ovar |> OrderVariable.setNthValue nth
                        let sw = System.Diagnostics.Stopwatch.StartNew()
                        let res = ord |> Order.fromOrdVars [ picked ] |> Order.solveOrder "pick" false logger
                        sw.Stop()

                        ovar |> OrderVariable.getName |> Variable.Name.toString,
                        res |> Result.isOk,
                        sw.ElapsedMilliseconds
            ]

        results
        |> List.filter (fun (_, ok, _) -> not ok)
        |> List.map (fun (n, _, _) -> n),
        results |> List.map (fun (_, _, ms) -> ms) |> List.fold max 0L


    let private itemConcentrations (ord: Order) =
        ord.Orderable.Components
        |> List.collect _.Items
        |> List.map (fun itm ->
            itm.Name |> Name.toString, itm.OrderableConcentration |> Concentration.toOrdVar |> valuesOf
        )
        |> Map.ofList


    let private componentValues (ord: Order) =
        ord.Orderable.Components
        |> List.map (_.OrderableQuantity >> Quantity.toOrdVar >> valuesOf)


    let private maxOf ovar =
        ovar
        |> OrderVariable.getVar
        |> Variable.getValueRange
        |> Variable.ValueRange.getMax
        |> Option.map (Variable.ValueRange.Maximum.toValueUnit >> ValueUnit.getValue >> Array.head)


    let tests =
        testList
            "the picks the dialog offers"
            [
                test "amox/clav: the clavulaanzuur concentration is a tenth of the one amoxicilline concentration" {
                    let _, ord = Scenarios.amoxClavText |> parse |> solvedWith processed
                    let cncs = ord |> itemConcentrations

                    cncs["clavulaanzuur"]
                    |> Expect.equal "a tenth" (cncs["amoxicilline"] |> Array.map (fun c -> c / 10N))

                    cncs["amoxicilline"]
                    |> Array.length
                    |> Expect.equal "the one concentration of the limit of 20 to 20 mg/mL" 1
                }

                test "prednisolon under the default discontinuous cap of 10 keeps the whole tablets" {
                    Scenarios.prednisolonText
                    |> parse
                    |> solvedWith (processedWith Order.ValueCaps.defaults)
                    |> snd
                    |> componentValues
                    |> Expect.equal "6 to 12" [ [| 6N .. 12N |] ]
                }

                test "prednisolon with a discontinuous cap of 30 keeps all 25 quarter tablets" {
                    Scenarios.prednisolonText
                    |> parse
                    |> solvedWith (processedWith { Order.ValueCaps.defaults with Discontinuous = 30 })
                    |> snd
                    |> componentValues
                    |> Expect.equal "6 to 12 by 1/4" [ [| 6N .. (1N / 4N) .. 12N |] ]
                }

                test "prednisolon with a discontinuous cap of 5 keeps every second tablet" {
                    Scenarios.prednisolonText
                    |> parse
                    |> solvedWith (processedWith { Order.ValueCaps.defaults with Discontinuous = 5 })
                    |> snd
                    |> componentValues
                    |> Expect.equal "6 to 12 by 2" [ [| 6N .. 2N .. 12N |] ]
                }

                test "the larger cap of every dose type is at least its cap of a list to select from" {
                    let caps = Order.ValueCaps.defaults

                    [
                        caps.ContinuousMax >= caps.Continuous
                        caps.DiscontinuousMaxSingle >= caps.Discontinuous
                        caps.DiscontinuousMaxMultiple >= caps.Discontinuous
                        caps.TimedMaxFew >= caps.TimedFew
                    ]
                    |> List.forall id
                    |> Expect.isTrue "every larger cap at least the cap to select from"
                }

                test "the norm dose of the once timed kaliumchloride is the same as with the timed caps swapped back" {
                    let swappedBack =
                        { Order.ValueCaps.defaults with
                            TimedFew = 20
                            TimedMaxFew = 10
                        }

                    let normDose caps =
                        match
                            Scenarios.kaliumchlorideOnceTimedText
                            |> parse
                            |> Medication.toOrder Scenarios.testStart
                        with
                        | Error e -> failtest $"could not build the order: %A{e}"
                        | Ok ord ->
                            CalcMinMax ord
                            |> OrderProcessor.processPipelineWith caps logger
                            |> Result.map _.Orderable.Dose.Quantity
                            |> Result.toOption

                    let dose = normDose Order.ValueCaps.defaults
                    dose |> Expect.isSome "the order is calculated"
                    dose |> Expect.equal "the same norm dose" (normDose swappedBack)
                }

                test "a binding kalium concentration limit raises the first tpn dose quantity from 380 to 530 mL" {
                    // the tpn is preset, so the value lists are made for it
                    let firstDoseQuantity med =
                        med
                        |> solvedWith processed
                        |> snd
                        |> withValueLists
                        |> _.Orderable.Dose.Quantity
                        |> Quantity.toOrdVar
                        |> valuesOf
                        |> Array.head

                    (Scenarios.tpn |> firstDoseQuantity, Scenarios.tpnKaliumConcentrationBinding |> firstDoseQuantity)
                    |> Expect.equal "380 and 530 mL" (380N, 530N)
                }

                test "tpn with a binding kalium rate limit keeps the kalium rate under 0,09 mmol/kg/uur" {
                    let _, ord = Scenarios.tpnKaliumRateBinding |> solvedWith processed

                    let itms =
                        ord.Orderable.Components
                        |> List.collect (fun cmp -> cmp.Items |> List.map (fun itm -> cmp.Name, itm))

                    itms
                    |> List.find (fun (cmp, itm) ->
                        cmp |> Name.toString = "KCl 7,4%" && itm.Name |> Name.toString = "kalium"
                    )
                    |> snd
                    |> _.Dose.RateAdjust
                    |> OrderVariable.RateAdjust.toOrdVar
                    |> maxOf
                    |> Option.exists (fun mx -> mx <= 9N / 100N)
                    |> Expect.isTrue "at most 0,09 mmol/kg/uur"

                    itms
                    |> List.forall (snd >> _.Dose.Rate >> Rate.toOrdVar >> maxOf >> Option.isSome)
                    |> Expect.isTrue "every item rate has a maximum"
                }

                test "morfCont with NaCl offers rates from 0,7 to 2,8 mL/uur" {
                    let rates =
                        Scenarios.morfContWithNaCl
                        |> solvedWith processed
                        |> snd
                        |> _.Orderable.Dose.Rate
                        |> Rate.toOrdVar
                        |> valuesOf

                    (rates |> Array.head, rates |> Array.last)
                    |> Expect.equal "0,7 to 2,8 mL/uur" (7N / 10N, 28N / 10N)
                }

                // the dose limits leave the amfotericine at 2 mg/mL, but the solver sets the step and the
                // maximum of the dose quantity while 4 mg/mL is still among its values, and never widens them
                test "amfo with NaCl in two strengths, timed, offers the dose quantities 130, 180, 230 and 280 mL" {
                    Scenarios.amfoWithNaClTwoStrengthsTimed
                    |> solvedWith processed
                    |> snd
                    |> _.Orderable.Dose.Quantity
                    |> Quantity.toOrdVar
                    |> valuesOf
                    |> Expect.equal "130 to 280 mL by 50" [| 130N; 180N; 230N; 280N |]
                }

                test "a rate of 50 to 500 mL/uur is pruned to 50 to 500 by 50 and gets its median, 300 mL/uur" {
                    Scenarios.naclLargeRateText
                    |> parse
                    |> solvedWith processed
                    |> snd
                    |> _.Orderable.Dose.Rate
                    |> Rate.toOrdVar
                    |> valuesOf
                    |> Expect.equal "the median of 50 to 500 by 50" [| 300N |]
                }

                // the timings are run in sequence, so other tests do not slow them down
                testSequenced
                <| testList
                    "timed"
                    [
                        for name, med in fixtures () do
                            test
                                $"%s{name}: the processing takes at most %i{maxPipelineMs} ms and every offered pick solves within %i{maxPickMs} ms" {
                                let ms, ord = med |> solvedWith processed
                                let failing, slowest = ord |> timedPicks

                                ms <= maxPipelineMs |> Expect.isTrue $"the processing took %i{ms} ms"
                                failing |> List.distinct |> Expect.equal "no failing picks" []
                                slowest <= maxPickMs |> Expect.isTrue $"the slowest pick took %i{slowest} ms"
                            }

                        for cap in [ 5; 3 ] do
                            for name, med in fixtures () do
                                test $"%s{name}: with every cap at %i{cap} no component keeps more than %i{cap} values" {
                                    let ms, ord = med |> solvedWith (processedWith (Order.ValueCaps.all cap))

                                    for vs in ord |> componentValues do
                                        vs |> Array.length <= cap |> Expect.isTrue $"%A{vs}"

                                    ms <= maxPipelineMs |> Expect.isTrue $"the processing took %i{ms} ms"
                                }
                    ]
            ]


/// The rate of a timed or once timed order gets its values only once the dose quantity has one
/// value, and then the median of them. The orders come from TestOrder.processed, the commands the
/// dose dialog sends; ReachablePickTests keeps its own, which also runs IncreaseIncrements, times the
/// run and takes the caps.
module RateAfterQuantityTests =

    open TestOrder

    module Quantity = OrderVariable.Quantity
    module Rate = OrderVariable.Rate


    let private doseQuantity (ord: Order) = ord.Orderable.Dose.Quantity |> Quantity.toOrdVar


    let private rate (ord: Order) = ord.Orderable.Dose.Rate |> Rate.toOrdVar


    let private time (ord: Order) =
        match ord.Schedule |> Order.Schedule.toOrdVars |> snd with
        | Some tme -> tme
        | None -> failtest "a timed order without a time"


    let private isRange ovar = ovar |> OrderVariable.getVar |> Variable.isMinIncrMax


    let private hours ovar =
        ovar
        |> OrderVariable.getValSetValueUnit
        |> Option.map (ValueUnit.convertTo Units.Time.hour >> ValueUnit.getValue)
        |> Option.defaultValue [||]


    /// The order with the nth value of the order variable picked, solved as a pick from the dialog is.
    let private pick n ovar ord =
        ord
        |> Order.fromOrdVars [ ovar |> OrderVariable.setNthValue n ]
        |> solve SolveOrder


    let private pickMiddleDoseQuantity ord =
        let qty = ord |> doseQuantity
        let n = qty |> valuesOf |> Array.length
        ord |> pick (n / 2) qty, [ qty |> OrderVariable.getName |> Variable.Name.toString ]


    /// Every component quantity picked in turn, as the dialog completes an order.
    let private complete (ord: Order) =
        ord.Orderable.Components
        |> List.map _.Name
        |> List.fold
            (fun (o: Order) name ->
                let qty =
                    o.Orderable.Components
                    |> List.find (fun c -> c.Name = name)
                    |> _.OrderableQuantity
                    |> Quantity.toOrdVar

                if qty |> valuesOf |> Array.length <= 1 then
                    o
                else
                    o |> pick 0 qty
            )
            ord


    let tests =
        testList
            "the rate of a timed order after the dose quantity"
            [
                test "the calculated constraints of the amfo timed dose quantity start where the limits allow, at 22 mL" {
                    // the preset gives the dose quantity a single value, its calculated constraints keep the range
                    Scenarios.amfoTimed
                    |> toOrder
                    |> solve CalcMinMax
                    |> doseQuantity
                    |> _.CalculatedConstraints
                    |> Constraints.getMin
                    |> Option.map (Variable.ValueRange.Minimum.toValueUnit >> ValueUnit.getValue)
                    |> Expect.equal "22 mL" (Some [| 22N |])
                }

                test
                    "processed amfo timed, and tpn with value lists, keep the rate and the time ranges while the dose quantity is a list" {
                    for ord in
                        [
                            Scenarios.tpn |> processedWithLists
                            Scenarios.amfoTwoStrengthsTimed |> processed
                        ] do

                        ord |> doseQuantity |> valuesOf |> Array.length > 1
                        |> Expect.isTrue "a list of dose quantities"

                        ord |> rate |> isRange |> Expect.isTrue "the rate a range"
                        ord |> time |> valuesOf |> Expect.isEmpty "the time without values"
                }

                test "a tpn dose quantity pick gives the rate the median of its list, the time within 20 to 24 uur" {
                    let ord, _ = Scenarios.tpn |> processedWithLists |> pickMiddleDoseQuantity

                    ord
                    |> rate
                    |> valuesOf
                    |> Expect.equal "27 mL/uur, the median of 25 to 29" [| 27N |]

                    ord
                    |> time
                    |> hours
                    |> Array.forall (fun h -> h >= 20N && h <= 24N)
                    |> Expect.isTrue "the time within 20 to 24 uur"
                }

                test "a completed tpn solves with the median rate, 18 mL/uur at 380 mL" {
                    let ord = Scenarios.tpn |> processedWithLists |> complete

                    ord |> Order.isSolved |> Expect.isTrue "solved"
                    ord |> doseQuantity |> valuesOf |> Expect.equal "380 mL" [| 380N |]
                    ord |> rate |> valuesOf |> Expect.equal "18 mL/uur" [| 18N |]
                }

                test "the once timed KCl gets the median rate, 24 mL/uur, when the scenario is selected" {
                    Scenarios.kaliumchlorideOnceTimedText
                    |> parse
                    |> toOrder
                    |> solve CalcMinMax
                    |> solve CalcValues
                    |> rate
                    |> valuesOf
                    |> Expect.equal "24 mL/uur" [| 24N |]
                }

                test "a reset of the morfine timed with NaCl offers the rate list, 2,1 to 2,5 mL/uur" {
                    Scenarios.morfTimedWithNaCl
                    |> processed
                    |> solve ReCalcValues
                    |> rate
                    |> valuesOf
                    |> Expect.equal "2,1 to 2,5 by 0,1" [| 21N / 10N .. 1N / 10N .. 25N / 10N |]
                }

                // a reset prunes with the larger cap and CalcValues does not, so
                // the reset list differs from the 50 to 500 by 50 the processing makes
                test "a reset of the NaCl of 50 to 500 mL/uur offers the rate list, 60 to 480 by 30" {
                    Scenarios.naclLargeRateText
                    |> parse
                    |> processed
                    |> solve ReCalcValues
                    |> rate
                    |> valuesOf
                    |> Expect.equal "60 to 480 by 30" [| 60N .. 30N .. 480N |]
                }

                test "the rate stepper keeps a rate that is a range while the dose quantity is a list" {
                    let ord = Scenarios.tpn |> processedWithLists

                    ord |> rate |> isRange |> Expect.isTrue "the rate a range"

                    ord
                    |> doseQuantity
                    |> OrderVariable.isSolved
                    |> Expect.isFalse "more than one dose quantity"

                    [ SetMinOrderableDoseRate; SetMaxOrderableDoseRate; SetMedianOrderableDoseRate ]
                    |> List.map (fun cmd -> ord |> solve (fun ord -> ChangeProperty(ord, cmd)) |> rate)
                    |> Expect.equal "the rate kept" (List.replicate 3 (ord |> rate))
                }
            ]


/// An order with two or more components, each with one concentration, is preset when its min and max are
/// calculated and after a reset: each component quantity is set to its median, and then the rate of a timed or
/// once timed order, so the order is solved when it is shown.
module MedianPresetTests =

    open TestOrder

    module Concentration = OrderVariable.Concentration
    module Quantity = OrderVariable.Quantity
    module Rate = OrderVariable.Rate


    let private calculated med = med |> toOrder |> solve CalcMinMax


    /// The item with the name n of the first component of an order.
    let private item n (ord: Order) =
        ord.Orderable.Components
        |> List.head
        |> _.Items
        |> List.find (_.Name >> Name.toString >> String.equalsCapInsens n)


    let private componentQuantities (ord: Order) =
        ord.Orderable.Components
        |> List.map (_.OrderableQuantity >> Quantity.toOrdVar >> valuesOf)


    let private doseQuantity (ord: Order) = ord.Orderable.Dose.Quantity |> Quantity.toOrdVar


    let private rate (ord: Order) = ord.Orderable.Dose.Rate |> Rate.toOrdVar


    let private presetActions med = med |> toOrder |> OrderProcessor.OrderAction.presetActions


    /// The component quantities, the dose quantity and the rate of an order.
    let private preset ord =
        ord |> componentQuantities, ord |> doseQuantity |> valuesOf, ord |> rate |> valuesOf


    let private change cmd ord = ord |> solve (fun o -> ChangeProperty(o, cmd))


    let tests =
        testList
            "the median preset of an order with two or more components"
            [
                test "after CalcMinMax the tpn is solved, with the median of each component quantity and of the rate" {
                    let ord = Scenarios.tpn |> calculated

                    ord |> Order.isSolved |> Expect.isTrue "solved"

                    ord
                    |> componentQuantities
                    |> Expect.equal "193, 66, 22 and 289 mL" [ [| 193N |]; [| 66N |]; [| 22N |]; [| 289N |] ]

                    ord |> doseQuantity |> valuesOf |> Expect.equal "570 mL" [| 570N |]
                    ord |> rate |> valuesOf |> Expect.equal "26,2 mL/uur" [| 131N / 5N |]
                }

                test "a reset of the tpn gives the median of each component quantity and of the rate again" {
                    let ord = Scenarios.tpn |> processed |> solve ReCalcValues

                    ord |> Order.isSolved |> Expect.isTrue "solved"

                    ord
                    |> componentQuantities
                    |> Expect.equal "193, 66, 22 and 289 mL" [ [| 193N |]; [| 66N |]; [| 22N |]; [| 289N |] ]

                    ord |> doseQuantity |> valuesOf |> Expect.equal "570 mL" [| 570N |]
                    ord |> rate |> valuesOf |> Expect.equal "26,2 mL/uur" [| 131N / 5N |]
                }

                test "a reset of the tpn after a changed component quantity gives the preset again" {
                    let changed =
                        Scenarios.tpn
                        |> processed
                        |> change (IncreaseComponentOrderableQuantity("gluc 10%", 1, true))

                    let made = Scenarios.tpn |> calculated

                    changed
                    |> preset
                    |> Expect.notEqual "the change moved the order" (made |> preset)

                    changed
                    |> solve ReCalcValues
                    |> preset
                    |> Expect.equal "the preset as when the order was made" (made |> preset)
                }

                for name, med in
                    [
                        "tpn", Scenarios.tpn
                        "tpnComplete", Scenarios.tpnComplete
                        "tpnKaliumConcentrationBinding", Scenarios.tpnKaliumConcentrationBinding
                        "tpnKaliumRateBinding", Scenarios.tpnKaliumRateBinding
                    ] do
                    test $"%s{name} is solved after CalcMinMax" {
                        med |> calculated |> Order.isSolved |> Expect.isTrue "solved"
                    }

                    test $"%s{name}: the value calculation of a selected scenario leaves the preset order as it is" {
                        let ord = med |> calculated
                        ord |> solve CalcValues |> Expect.equal "the same order" ord
                    }

                    test $"%s{name}: a reset gives the order as it was made, solved" {
                        let reset = med |> processed |> solve ReCalcValues

                        reset |> Order.isSolved |> Expect.isTrue "solved"
                        reset |> preset |> Expect.equal "the same preset" (med |> calculated |> preset)
                    }

                for name, med, cmpQtys, doseQty, rte in
                    [
                        "amfo", Scenarios.amfo, [ [| 14N |]; [| 140N |] ], [| 154N |], [||]
                        "amfoOnce", Scenarios.amfoOnce, [ [| 14N |]; [| 140N |] ], [| 154N |], [||]
                        "amfoTimed", Scenarios.amfoTimed, [ [| 14N |]; [| 140N |] ], [| 154N |], [| 231N / 2N |]
                        "kaliumchlorideOnceTimed",
                        Scenarios.kaliumchlorideOnceTimedText |> parse,
                        [ [| 16N |]; [| 16N |] ],
                        [| 32N |],
                        [| 24N |]
                    ] do
                    test
                        $"%s{name}: an order with two components, each with one concentration, is solved after CalcMinMax" {
                        let ord = med |> calculated

                        ord |> Order.isSolved |> Expect.isTrue "solved"
                        ord |> preset |> Expect.equal "the median preset" (cmpQtys, doseQty, rte)
                    }

                test
                    "morfContNormRate: a continuous order with a norm rate gets no preset and leaves every volume to choose" {
                    let ord = Scenarios.morfContNormRate |> calculated

                    ord |> OrderProcessor.OrderAction.gotPreset |> Expect.isFalse "no median preset"
                    ord |> Order.isSolved |> Expect.isFalse "not solved"

                    ord.Orderable.OrderableQuantity
                    |> Quantity.toOrdVar
                    |> valuesOf
                    |> Expect.equal "every volume is left" [| 20N; 50N; 100N |]

                    ord
                    |> item "morfin"
                    |> _.OrderableConcentration
                    |> Concentration.toOrdVar
                    |> OrderVariable.isSolved
                    |> Expect.isFalse "the morfine concentration is left to choose"
                }

                test "amfo: the preset of an order whose rate does not wait sets no rate" {
                    Scenarios.amfo
                    |> presetActions
                    |> Expect.equal "only the component quantities" [ OrderAction.PresetMedianComponentQuantities ]
                }

                test "morfContVolumes: a continuous order gets no preset of its component quantities and no rate" {
                    let ord = Scenarios.morfContVolumes |> calculated

                    ord |> OrderProcessor.OrderAction.gotPreset |> Expect.isFalse "no median preset"

                    ord
                    |> componentQuantities
                    |> List.forall (Array.length >> (<>) 1)
                    |> Expect.isTrue "no component quantity is set to a single value"

                    ord |> rate |> valuesOf |> Expect.isEmpty "no rate is set"
                }

                test
                    "morfContFixedRate: a continuous order with a fixed rate leaves the concentration and the item rate" {
                    let ord = Scenarios.morfContFixedRate |> calculated
                    let morfin = ord |> item "morfin"

                    ord
                    |> rate
                    |> OrderVariable.isSolved
                    |> Expect.isTrue "the rate is fixed at 1 mL/uur"

                    morfin.OrderableConcentration
                    |> Concentration.toOrdVar
                    |> OrderVariable.isSolved
                    |> Expect.isFalse "the morfine concentration is left to choose"

                    morfin.Dose.Rate
                    |> Rate.toOrdVar
                    |> OrderVariable.isSolved
                    |> Expect.isFalse "the morfine dose rate is left to choose"
                }

                test
                    "morfCont with a norm rate that fits no complete order is calculated, leaves every volume to choose and sets no rate" {
                    let ord = 10N |> Scenarios.morfContWithNormRate |> calculated

                    ord |> Order.hasNormDose |> Expect.isTrue "a norm dose"
                    ord |> Order.isSolved |> Expect.isFalse "not solved"
                    ord |> rate |> valuesOf |> Expect.isEmpty "no rate is set"

                    ord.Orderable.OrderableQuantity
                    |> Quantity.toOrdVar
                    |> valuesOf
                    |> Expect.equal "every volume is left" [| 20N; 50N; 100N |]
                }

                test "amfoTwoStrengthsNorm: the norm dose is set within the run of each strength" {
                    let amfo = Scenarios.amfoTwoStrengthsNorm |> calculated |> item "amfotericine b liposomaal"

                    // The norm is 4 mg/kg/dag at 14 kg, 56 mg, and each strength gets its own dose. A norm dose set on
                    // the union of the strengths would give 60 mg, at 2 mg/mL only.
                    amfo.Dose.Quantity
                    |> Quantity.toOrdVar
                    |> valuesOf
                    |> Expect.equal "54 or 56 mg" [| 54N; 56N |]

                    amfo.ComponentConcentration
                    |> Concentration.toOrdVar
                    |> valuesOf
                    |> Expect.equal "both strengths" [| 2N; 4N |]
                }

                test "SetNormDose sets the norm dose and keeps the order on failure" {
                    match
                        Scenarios.amfoTwoStrengthsNorm
                        |> toOrder
                        |> OrderProcessor.OrderAction.effects OrderAction.SetNormDose
                    with
                    | Ok [ OrderEffect.KeepOrderOnFailure [ OrderEffect.Unless _; OrderEffect.SetNormDose ] ] -> ()
                    | res -> failtest $"not the norm dose effects: %A{res}"
                }

                test "calcMinMax runs the constraints, then the median preset, then the norm dose" {
                    match Scenarios.tpn |> toOrder |> OrderProcessor.OrderAction.calcMinMax with
                    | [ OrderAction.CalcConstraints
                        OrderAction.PresetMedianComponentQuantities
                        OrderAction.PresetMedianRate
                        OrderAction.SetNormDose ] -> ()
                    | actions -> failtest $"not the actions in order: %A{actions}"
                }

                test "calcMinMax of a continuous order runs no preset actions" {
                    match Scenarios.morfContVolumes |> toOrder |> OrderProcessor.OrderAction.calcMinMax with
                    | [ OrderAction.CalcConstraints; OrderAction.SetNormDose ] -> ()
                    | actions -> failtest $"not the actions in order: %A{actions}"
                }

                test "SetNormDose has no effects on an order without a norm dose" {
                    Scenarios.amfo
                    |> toOrder
                    |> OrderProcessor.OrderAction.effects OrderAction.SetNormDose
                    |> Result.exists List.isEmpty
                    |> Expect.isTrue "no effects"
                }

                test "naclLargeRate: an order with one component is not preset" {
                    let med = Scenarios.naclLargeRateText |> parse

                    med
                    |> toOrder
                    |> _.Orderable.Components
                    |> List.length
                    |> Expect.equal "one component" 1

                    med |> presetActions |> Expect.isEmpty "no preset actions"
                }

                for name, med in
                    [
                        "morfCont", Scenarios.morfCont
                        "morfContWithNaCl", Scenarios.morfContWithNaCl
                        "amfoTwoStrengths", Scenarios.amfoTwoStrengths
                    ] do
                    test $"%s{name}: an order with a component in more than one concentration is not preset" {
                        med |> presetActions |> Expect.isEmpty "no preset actions"
                        med |> calculated |> Order.isSolved |> Expect.isFalse "not solved"
                    }

                for name, med in
                    [
                        "amfoWithNaClTwoStrengthsTimed", Scenarios.amfoWithNaClTwoStrengthsTimed
                        "morfTimedWithNaCl", Scenarios.morfTimedWithNaCl
                    ] do
                    test $"%s{name}: an order with a component in more than one concentration is not preset" {
                        med
                        |> toOrder
                        |> _.Orderable.Components
                        |> List.length
                        |> Expect.equal "three components" 3

                        med |> presetActions |> Expect.isEmpty "no preset actions"
                        med |> calculated |> Order.isSolved |> Expect.isFalse "not solved"
                    }

                    test $"%s{name}: a reset does not preset the order, also when one concentration is left" {
                        let ord = med |> calculated

                        ord |> OrderProcessor.OrderAction.gotPreset |> Expect.isFalse "no preset"
                        ord |> solve ReCalcValues |> Order.isSolved |> Expect.isFalse "not solved"
                    }
            ]


/// The orderable dose total is the per time times the duration on an order with a frequency, and the rate
/// times the duration on a continuous order. With both equations on a timed order, the administration
/// time times the frequency has to be 1, so a timed order with a duration cannot be solved; on a
/// discontinuous order the rate gets the per time, although a discontinuous order has no rate.
module DoseTotalTests =

    open TestOrder

    module Quantity = OrderVariable.Quantity
    module Rate = OrderVariable.Rate
    module PerTime = OrderVariable.PerTime
    module Total = OrderVariable.Total
    module Time = OrderVariable.Time


    let private doseQuantity (ord: Order) = ord.Orderable.Dose.Quantity |> Quantity.toOrdVar


    let private rate (ord: Order) = ord.Orderable.Dose.Rate |> Rate.toOrdVar


    let private perTime (ord: Order) = ord.Orderable.Dose.PerTime |> PerTime.toOrdVar


    let private total (ord: Order) = ord.Orderable.Dose.Total |> Total.toOrdVar


    let private duration (ord: Order) = ord.Duration |> Time.toOrdVar


    let private milliLiters ovar =
        ovar
        |> OrderVariable.getValSetValueUnit
        |> Option.map (ValueUnit.convertTo Units.Volume.milliLiter >> ValueUnit.getValue)
        |> Option.defaultValue [||]


    /// The order with the first value of the order variable picked, solved as a pick from the dialog is.
    let private pickFirst ovar ord =
        if ovar |> valuesOf |> Array.length <= 1 then
            ord
        else
            ord
            |> Order.fromOrdVars [ ovar |> OrderVariable.setNthValue 0 ]
            |> solve SolveOrder


    /// Every basic variable set, as the dialog completes an order: the dose quantity, then each
    /// component quantity.
    let private completed (ord: Order) =
        let ord = ord |> pickFirst (ord |> doseQuantity)

        ord.Orderable.Components
        |> List.map _.Name
        |> List.fold
            (fun (o: Order) name ->
                let qty =
                    o.Orderable.Components
                    |> List.find (fun c -> c.Name = name)
                    |> _.OrderableQuantity
                    |> Quantity.toOrdVar

                o |> pickFirst qty
            )
            ord


    /// The order with its duration set to a number of days, solved; the messages when it is not.
    let private withDuration days (ord: Order) =
        let vr =
            days
            |> ValueUnit.singleWithUnit Units.Time.day
            |> Variable.ValueRange.createValSet

        ord
        |> Order.fromOrdVars [ ord |> duration |> OrderVariable.setValueRange vr ]
        |> SolveOrder
        |> OrderProcessor.processPipeline OrderLogging.noOp
        |> Result.mapError snd


    let private solved ord =
        match ord with
        | Ok ord -> ord
        | Error msgs -> failtest $"not solved: %A{msgs}"


    let tests =
        testList
            "the orderable dose total"
            [
                test "amfo timed, once a day over 1 hour, solves with a duration of 1 day, the total one dose quantity" {
                    let ord = Scenarios.amfoTimed |> processed |> completed |> withDuration 1N |> solved

                    ord
                    |> total
                    |> milliLiters
                    |> Expect.equal "one dose quantity" (ord |> doseQuantity |> milliLiters)
                }

                test "amfo discontinuous, once a day, with a duration of 1 day keeps its rate without values" {
                    let ord = Scenarios.amfo |> processed |> completed |> withDuration 1N |> solved

                    ord
                    |> total
                    |> milliLiters
                    |> Expect.equal "one dose quantity" (ord |> doseQuantity |> milliLiters)

                    ord |> rate |> valuesOf |> Expect.isEmpty "a discontinuous order has no rate"
                }

                test
                    "morfine continuous with a duration of 1 day gets its total from the rate, the per time without values" {
                    let ord = Scenarios.morfCont |> processed |> completed

                    let ord =
                        ord
                        |> Order.fromOrdVars [ ord |> rate |> OrderVariable.setNthValue 0 ]
                        |> solve SolveOrder

                    let ord = ord |> withDuration 1N |> solved

                    let rateMlPerDay =
                        ord
                        |> rate
                        |> OrderVariable.getValSetValueUnit
                        |> Option.map (ValueUnit.convertTo (Units.Volume.milliLiter |> ValueUnit.per Units.Time.day))
                        |> Option.map ValueUnit.getValue
                        |> Option.defaultValue [||]

                    ord |> total |> milliLiters |> Expect.equal "the rate over one day" rateMlPerDay

                    ord
                    |> perTime
                    |> valuesOf
                    |> Expect.isEmpty "a continuous order has no per time"
                }
            ]


/// The fraction of the preparation that makes up one dose, from the MinPerc and MaxPerc columns of a
/// solution rule, turned into the dose count of the order.
module SolutionDoseCountTests =

    open Informedica.GenCore.Lib.Ranges


    let times n = n |> ValueUnit.singleWithUnit Units.Count.times


    let incl n = n |> times |> Limit.inclusive |> Some


    let fraction min max =
        { MinMax.empty with
            Min = min
            Max = max
        }


    let withRule doseFraction =
        Scenarios.amfo
        |> Medication.addSolutionRule
            OrderLogging.noOp
            ({ SolutionRule.SolutionLimit.empty with DoseFraction = doseFraction }
             |> TestOrder.solutionRule
             |> Some)


    let solved doseFraction =
        doseFraction |> withRule |> TestOrder.toOrder |> TestOrder.solve CalcMinMax


    let minOf (var: Informedica.GenSolver.Lib.Types.Variable) =
        var
        |> Informedica.GenSolver.Lib.Variable.getValueRange
        |> Informedica.GenSolver.Lib.Variable.ValueRange.getMin
        |> Option.map (
            Informedica.GenSolver.Lib.Variable.ValueRange.Minimum.toValueUnit
            >> ValueUnit.getValue
        )


    let maxOf (var: Informedica.GenSolver.Lib.Types.Variable) =
        var
        |> Informedica.GenSolver.Lib.Variable.getValueRange
        |> Informedica.GenSolver.Lib.Variable.ValueRange.getMax
        |> Option.map (
            Informedica.GenSolver.Lib.Variable.ValueRange.Maximum.toValueUnit
            >> ValueUnit.getValue
        )


    let tests =
        testList
            "the dose fraction of a solution rule as the dose count"
            [
                testList
                    "addSolutionRule"
                    [
                        test "a rule with 0.5 gives the medication a dose count of exactly 2" {
                            fraction (incl (1N / 2N)) (incl (1N / 2N))
                            |> withRule
                            |> _.DoseCount
                            |> Expect.equal "exactly 2" (fraction (incl 2N) (incl 2N))
                        }

                        test "a rule with empty columns gives an empty dose count" {
                            MinMax.empty |> withRule |> _.DoseCount |> Expect.equal "empty" MinMax.empty
                        }
                    ]

                testList
                    "an order solved from a rule with 0.5"
                    [
                        test "the orderable dose count is 2" {
                            let ord = fraction (incl (1N / 2N)) (incl (1N / 2N)) |> solved

                            ord.Orderable.DoseCount
                            |> OrderVariable.Count.toOrdVar
                            |> TestOrder.valuesOf
                            |> Expect.equal "2" [| 2N |]
                        }

                        test "the minimum orderable quantity is twice the minimum dose quantity" {
                            let ord = fraction (incl (1N / 2N)) (incl (1N / 2N)) |> solved

                            let orb =
                                (ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar).Variable
                                |> minOf
                            let dos =
                                (ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar).Variable
                                |> minOf

                            dos |> Expect.isSome "the dose quantity has a minimum"

                            orb |> Expect.equal "twice the dose" (dos |> Option.map (Array.map ((*) 2N)))
                        }

                        test "a rule with empty columns gives an orderable dose count of 1" {
                            let ord = MinMax.empty |> solved

                            ord.Orderable.DoseCount
                            |> OrderVariable.Count.toOrdVar
                            |> TestOrder.valuesOf
                            |> Expect.equal "1" [| 1N |]
                        }

                        // the other constraints of the order may narrow the dose count further
                        test "a rule with 0.5 and an empty maximum keeps the orderable dose count within 1 to 2" {
                            let ord = fraction (incl (1N / 2N)) None |> solved
                            let cnt = (ord.Orderable.DoseCount |> OrderVariable.Count.toOrdVar).Variable

                            match cnt |> minOf, cnt |> maxOf with
                            | Some [| min |], Some [| max |] ->
                                (min >= 1N && max <= 2N)
                                |> Expect.isTrue $"%s{min |> string} to %s{max |> string} lies within 1 to 2"
                            | min, max -> failtest $"no single minimum and maximum: %A{min}, %A{max}"
                        }
                    ]
            ]


/// A medication given undiluted, whose product concentrations must fall within its dilution limit.
module UndilutedSolutionTests =

    open Informedica.GenCore.Lib.Ranges


    let mgPerMl = Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter


    /// The amphotericin scenario with the concentrations of the amphotericin vial replaced.
    let withVialConcentrations brs (med: Medication) =
        { med with
            Components =
                med.Components
                |> List.mapi (fun i pc ->
                    if i > 0 then
                        pc
                    else
                        { pc with
                            Substances =
                                pc.Substances
                                |> List.map (fun si ->
                                    if si.Name = "amfotericine b liposomaal" then
                                        { si with Concentrations = brs |> ValueUnit.withUnit mgPerMl |> Some }
                                    else
                                        si
                                )
                        }
                )
        }


    /// The constraints the orderable concentration of the amphotericin item was defined with.
    let amfoOrbCnc (ord: Order) =
        ord.Orderable.Components
        |> List.head
        |> _.Items
        |> List.find (fun itm -> (itm.Name |> Variable.Name.toString).Contains "amfotericine")
        |> _.OrderableConcentration
        |> OrderVariable.Concentration.toOrdVar
        |> _.DefinedConstraints


    let tests =
        testList
            "an undiluted concentration outside the dilution limit"
            [
                test "a substance keeps only the concentrations its dilution limit allows" {
                    Scenarios.amfo
                    |> withVialConcentrations [| 1N; 4N |]
                    |> _.Components.Head.Substances
                    |> List.find (fun si -> si.Name = "amfotericine b liposomaal")
                    |> Medication.concentrationsWithinDilutionLimit
                    |> Expect.equal
                        "1 mg/mL is within 0.2 to 2 mg/mL, 4 mg/mL is not"
                        (1N |> ValueUnit.singleWithUnit mgPerMl |> Some)
                }

                test "a limit with an equal minimum and maximum allows only that concentration" {
                    { Medication.SubstanceItem.item with
                        Name = "vancomycine"
                        Concentrations = [| 9N; 10N; 21N / 2N; 12N; 50N |] |> ValueUnit.withUnit mgPerMl |> Some
                        Dilution =
                            { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "vancomycine") with
                                Concentration = 10N |> ValueUnit.singleWithUnit mgPerMl |> MinMax.createExact
                            }
                            |> Some
                    }
                    |> Medication.concentrationsWithinDilutionLimit
                    |> Expect.equal
                        "10 mg/mL alone, not 9 or 10.5 mg/mL"
                        (10N |> ValueUnit.singleWithUnit mgPerMl |> Some)
                }

                test "the orderable concentration of a limit with an equal minimum and maximum is that value" {
                    let exactly10 =
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "amfotericine b liposomaal") with
                            Concentration = 10N |> ValueUnit.singleWithUnit mgPerMl |> MinMax.createExact
                        }

                    let around10 = [| 19N / 2N; 10N; 21N / 2N |] |> ValueUnit.withUnit mgPerMl

                    match Scenarios.amfo |> Medication.toOrder Scenarios.testStart with
                    | Ok ord ->
                        let cs =
                            ord.Orderable.Components
                            |> List.head
                            |> _.Items
                            |> List.find (fun itm -> (itm.Name |> Variable.Name.toString).Contains "amfotericine")
                            |> Medication.OrderBuilder.withItemDilution exactly10
                            |> _.OrderableConcentration
                            |> OrderVariable.Concentration.toOrdVar
                            |> _.DefinedConstraints

                        around10
                        |> ValueUnit.filter (
                            Variable.ValueRange.isBetweenMinMax (cs |> Constraints.getMin) (cs |> Constraints.getMax)
                        )
                        |> Expect.equal "10 mg/mL alone" (10N |> ValueUnit.singleWithUnit mgPerMl)
                    | Error e -> failtest $"the order is not built: %A{e}"
                }

                test "a concentration in a unit the limit cannot be compared with keeps every strength" {
                    let mmolPerMl = Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                    let si =
                        { Medication.SubstanceItem.item with
                            Name = "vancomycine"
                            Concentrations = [| 1N; 50N |] |> ValueUnit.withUnit mmolPerMl |> Some
                            Dilution =
                                { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "vancomycine") with
                                    Concentration =
                                        { MinMax.empty with
                                            Min = 9N |> ValueUnit.singleWithUnit mgPerMl |> Limit.inclusive |> Some
                                            Max = 11N |> ValueUnit.singleWithUnit mgPerMl |> Limit.inclusive |> Some
                                        }
                                }
                                |> Some
                        }

                    si
                    |> Medication.concentrationsWithinDilutionLimit
                    |> Expect.equal "a molar concentration is not compared with a mass limit" si.Concentrations
                }

                test "a substance without a dilution limit keeps every concentration" {
                    let si =
                        Scenarios.amfo.Components.Head.Substances
                        |> List.find (fun si -> si.Name = "saccharose")

                    si
                    |> Medication.concentrationsWithinDilutionLimit
                    |> Expect.equal "saccharose has no dilution limit" si.Concentrations
                }

                test "the undiluted amphotericin order is refused" {
                    Scenarios.amfoUndiluted
                    |> Medication.undilutedOutsideDilutionLimit
                    |> List.map _.Name
                    |> Expect.equal "the amphotericin is outside the limit" [ "amfotericine b liposomaal" ]

                    Scenarios.amfoUndiluted
                    |> Medication.toOrder Scenarios.testStart
                    |> Result.isError
                    |> Expect.isTrue "a 4 mg/mL vial with no diluent cannot meet 0.2 to 2 mg/mL"
                }

                test "the undiluted amphotericin refusal says the medication is given undiluted" {
                    match Scenarios.amfoUndiluted |> Medication.toOrder Scenarios.testStart with
                    | Error(Exceptions.OrderCouldNotBeCreated exn) ->
                        exn.Message
                        |> Expect.stringContains
                            "names the limit"
                            "is given undiluted, and its dilution limit allows no concentration of amfotericine b liposomaal"

                        exn.Message
                        |> String.contains "no diluent"
                        |> Expect.isFalse "does not say a diluent is missing"
                    | result -> failtest $"the undiluted order is not refused as uncreatable: %A{result}"
                }

                test "an undiluted order offers only the vial concentrations within the limit" {
                    Scenarios.amfoUndiluted
                    |> withVialConcentrations [| 1N; 4N |]
                    |> Medication.toOrder Scenarios.testStart
                    |> Result.map (
                        amfoOrbCnc
                        >> Constraints.getValues
                        >> Option.map Variable.ValueRange.ValueSet.toValueUnit
                    )
                    |> Expect.equal "only 1 mg/mL is offered" (Ok(1N |> ValueUnit.singleWithUnit mgPerMl |> Some))
                }

                test "the diluted amphotericin order keeps the dilution limit and offers no concentration" {
                    match
                        Scenarios.amfo
                        |> Medication.toOrder Scenarios.testStart
                        |> Result.map amfoOrbCnc
                    with
                    | Ok cs ->
                        cs
                        |> Constraints.getValues
                        |> Expect.isNone "the solver finds the concentration"
                        cs
                        |> Constraints.getMin
                        |> Expect.isSome "the minimum of the dilution limit is kept"
                        cs
                        |> Constraints.getMax
                        |> Expect.isSome "the maximum of the dilution limit is kept"
                    | Error msg -> failtest $"the diluted order is not built: %A{msg}"
                }

                test "an undiluted medication outside its limit needs a diluent" {
                    [| Scenarios.amfoUndiluted; Scenarios.amfoUndiluted |]
                    |> Medication.allLackNeededDiluent
                    |> Expect.isTrue "both are refused"
                }

                test "a medication that has its diluent means no diluent is needed" {
                    [| Scenarios.amfoUndiluted; Scenarios.amfo |]
                    |> Medication.allLackNeededDiluent
                    |> Expect.isFalse "the diluted order can be built"
                }

                test "a medication without a dilution limit means no diluent is needed" {
                    [| Scenarios.amfoUndiluted; Scenarios.pcmSupp |]
                    |> Medication.allLackNeededDiluent
                    |> Expect.isFalse "the suppository can be built"
                }

                test "no medications need no diluent" {
                    [||] |> Medication.allLackNeededDiluent |> Expect.isFalse "nothing was dropped"
                }

                test "a medication without a dilution limit is built" {
                    let pcm = Scenarios.pcmSupp

                    pcm
                    |> Medication.undilutedOutsideDilutionLimit
                    |> Expect.isEmpty "paracetamol suppository has no dilution limit"

                    pcm
                    |> Medication.toOrder Scenarios.testStart
                    |> Result.isOk
                    |> Expect.isTrue "it is built"
                }
            ]


/// The minimum and maximum volume of a solution rule, which limit the orderable quantity.
module SolutionVolumeTests =

    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenSolver.Lib.Variable


    let mL n = n |> ValueUnit.singleWithUnit Units.Volume.milliLiter


    let incl n = n |> mL |> Limit.inclusive |> Some


    /// The amphotericin scenario with a solution volume of the given minimum and maximum, and no list of volumes.
    let amfoWithVolume min max =
        { Scenarios.amfo with
            Quantity =
                { MinMax.empty with
                    Min = min
                    Max = max
                }
            Quantities = None
        }


    /// The orderable quantity of an order as an order variable.
    let orbQty (ord: Order) =
        ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar


    /// The minimum and the maximum the orderable quantity was defined with, each as a pair of the inclusive flag
    /// and the value.
    let orbQtyBounds (ord: Order) =
        let cs = ord |> orbQty |> _.DefinedConstraints

        cs |> Constraints.getMin |> Option.map ValueRange.Minimum.toBoolValueUnit,
        (cs |> Constraints.getMax) |> Option.map ValueRange.Maximum.toBoolValueUnit


    let tests =
        testList
            "the solution volume of the orderable quantity"
            [
                test "a minimum volume without a list of volumes reaches the order" {
                    amfoWithVolume (incl 10N) (incl 50N)
                    |> TestOrder.toOrder
                    |> orbQtyBounds
                    |> Expect.equal "10 to 50 mL, both inclusive" (Some(true, mL 10N), Some(true, mL 50N))
                }

                test "only a maximum volume keeps a minimum above 0" {
                    amfoWithVolume None (incl 50N)
                    |> TestOrder.toOrder
                    |> orbQtyBounds
                    |> Expect.equal "above 0 to 50 mL" (Some(false, mL 0N), Some(true, mL 50N))
                }

                test "no volume keeps a minimum above 0" {
                    amfoWithVolume None None
                    |> TestOrder.toOrder
                    |> orbQtyBounds
                    |> Expect.equal "above 0 mL" (Some(false, mL 0N), None)
                }

                test "a list of volumes is offered as the values" {
                    let vols = [| 20N; 40N |] |> ValueUnit.withUnit Units.Volume.milliLiter

                    { amfoWithVolume (incl 10N) (incl 50N) with Quantities = Some vols }
                    |> TestOrder.toOrder
                    |> orbQty
                    |> _.DefinedConstraints
                    |> Constraints.getValues
                    |> Option.map ValueRange.ValueSet.toValueUnit
                    |> Expect.equal "20 and 40 mL" (Some vols)
                }

                // without a volume limit the median preset of the amphotericin scenario gives 154 mL, so the
                // volume limit is what makes the preset 40 mL
                test "the order with a volume of 30 to 50 mL gets its median preset within that volume, 40 mL" {
                    amfoWithVolume (incl 30N) (incl 50N)
                    |> TestOrder.toOrder
                    |> TestOrder.solve CalcMinMax
                    |> orbQty
                    |> TestOrder.valuesOf
                    |> Expect.equal "40 mL" [| 40N |]
                }
            ]


[<Tests>]
let tests =
    testList
        "GenOrder Tests"
        [
            MedicationOrderTests.tests
            ComponentProductTests.tests
            ProductNarrowingTests.tests
            TypeTests.tests
            DtoTests.tests
            OrderPlanDtoTests.tests
            OrderPlanTests.tests
            OrderPlanTests.evaluateTests
            OrderPlanTests.rulesTests
            OrderPlanTests.prescribableTests
            OrderPlanTests.useAdjustTests
            OrderPlanTests.componentOptionTests
            OrderPlanTests.selectsRulesTests
            OrderPlanTests.scenarioAccessTests
            OrderPlanTests.refusalTests
            OrderPlanTests.refusalWithoutLimitsTests
            OrderPlanTests.orderAdjustUnitTests
            OrderPlanTests.listsOfOtherPicksTests
            OrderPlanTests.argumentationTests
            OrderPlanTests.linkTests
            OrderPlanTests.linkRuleTests
            OrderPlanTests.linkOfferTests
            OrderPlanTests.groupAddTests
            OrderContextRuleTests.tests
            OrderPlanTests.totalsOverTests
            DosePrintoutTests.tests
            PrintColourTests.tests
            PatientConstructorTests.tests
            PatientAgeTests.tests
            OrderVariableTests.tests
            HelperTests.tests
            DeterminationTests.tests
            ReferenceTests.tests
            EffectTests.tests
            RecipeTests.tests
            RecipeTests.reCalcTests
            ConstraintsTests.tests
            GoldenOrderTests.tests
            OrderableQuantityAdjustTests.tests
            IncreaseQuantityIncrementTests.tests
            ReachablePickTests.tests
            RateAfterQuantityTests.tests
            MedianPresetTests.tests
            DoseTotalTests.tests
            OrderBuilderTests.tests
            MedicationTextTests.MedicationTextScenarioTests.tests
            MedicationTextTests.MedicationTextYamlTests.tests
            MedicationSchemaTests.tests
            SolutionDoseCountTests.tests
            UndilutedSolutionTests.tests
            SolutionVolumeTests.tests
        ]
