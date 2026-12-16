/// The totals the scenarios contribute, as they are today. The totals are what the intake
/// panel shows and what a nutrition order plan is judged on, so a change here is a change in
/// a dose. Regenerate them only deliberately, and say in the commit what moved and why.
///
/// The reference intake rows come from a Google sheet in production. These tests carry their
/// own, so they need no sheet and no GENPRES_URL_ID.
module TotalsGolden

open MathNet.Numerics
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
open Informedica.GenOrder.Lib.Types

open Expecto
open Expecto.Flip


/// The reference intake rows the totals are computed against: one per total a scenario can
/// contribute to, with no age or weight bounds, so that every row applies to every scenario.
module Reference =


    let row name item unt : Types.Data.TotalsData =
        {
            Name = name
            Item = item
            Label = name
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinGestAge = None
            MaxGestAge = None
            Unit = Some unt
            Adj = Some Units.Weight.kiloGram
            TimeUnit = Some Units.Time.day
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
        }


    /// A row's name is what getTotals looks the total up by, and those names are Dutch:
    /// the Chloride field reads "chloor", the Carbohydrate field "koolhydraat". A row named
    /// anything else matches no item and leaves its field empty, which is a test that holds
    /// nothing rather than a test that fails. The name of a micronutrient row is also the name
    /// of the substance its total adds up.
    let all =
        [|
            row "volume" TotalItem.Volume Units.Volume.milliLiter
            row "energie" TotalItem.Energy Units.Energy.kiloCalorie
            row "eiwit" TotalItem.Protein Units.Mass.gram
            row "koolhydraat" TotalItem.Carbohydrate Units.Mass.gram
            row "natrium" (TotalItem.Micronutrient "natrium") Units.Molar.milliMole
            row "kalium" (TotalItem.Micronutrient "kalium") Units.Molar.milliMole
            row "chloor" (TotalItem.Micronutrient "chloor") Units.Molar.milliMole
            row "calcium" (TotalItem.Micronutrient "calcium") Units.Molar.milliMole
            row "fosfaat" (TotalItem.Micronutrient "fosfaat") Units.Molar.milliMole
            row "magnesium" (TotalItem.Micronutrient "magnesium") Units.Molar.milliMole
        |]


    /// The weight the totals are adjusted to. Without a weight there are no totals at all,
    /// so this is what makes the numbers below exist.
    let weight = ValueUnit.singleWithUnit Units.Weight.kiloGram 15N


/// A scenario, and the totals it contributed when they were recorded. A macronutrient total that
/// no order holds is 0; any other field that is not named contributed nothing.
type GoldenTotals =
    {
        /// The name the scenario has in Scenarios
        Name: string
        /// The Medication the order is built from
        Medication: Medication
        /// The totals, by the name of the field that holds each
        Totals: (string * string) list
    }


/// Every scenario the totals are recorded for.
let all: GoldenTotals list =
    [
        {
            Name = "pcmSupp"
            Medication = Scenarios.pcmSupp
            Totals =
                [
                    "Volume", "#0# mL||/kg||/dag||"
                    "Energy", "#0# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0# g||/kg||/dag||"
                ]
        }
        {
            Name = "amfo"
            Medication = Scenarios.amfo
            Totals =
                [
                    "Volume", "#1,5# - #23# mL||/kg||/dag||"
                    "Energy", "#0,29# - #8,6# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0,073# - #2,2# g||/kg||/dag||"
                ]
        }
        {
            Name = "morfCont"
            Medication = Scenarios.morfCont
            Totals =
                [
                    "Volume", "#1,1# - #4,5# mL||/kg||/dag||"
                    "Energy", "#0,36# - #1,8# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0,09# - #0,44# g||/kg||/dag||"
                ]
        }
        {
            Name = "pcmDrink"
            Medication = Scenarios.pcmDrink
            Totals =
                [
                    "Volume", "#1,8# - #2,4# mL||/kg||/dag||"
                    "Energy", "#0# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0# g||/kg||/dag||"
                ]
        }
        {
            Name = "cotrim"
            Medication = Scenarios.cotrim
            Totals =
                [
                    "Volume", "#0,93# mL||/kg||/dag||"
                    "Energy", "#0# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0# g||/kg||/dag||"
                ]
        }
        {
            Name = "tpn"
            Medication = Scenarios.tpn
            Totals =
                [
                    "Volume", "#38# mL||/kg||/dag||"
                    "Energy", "#0# kCal||/kg||/dag||"
                    "Protein", "#1# g||/kg||/dag||"
                    "Carbohydrate", "#1,9# g||/kg||/dag||"
                    "Sodium", "#2,3# mmol||/kg||/dag||"
                    "Potassium", "#1,7# mmol||/kg||/dag||"
                ]
        }
        {
            Name = "tpnComplete"
            Medication = Scenarios.tpnComplete
            Totals =
                [
                    "Volume", "#38# mL||/kg||/dag||"
                    "Energy", "#12# kCal||/kg||/dag||"
                    "Protein", "#1# g||/kg||/dag||"
                    "Carbohydrate", "#1,9# g||/kg||/dag||"
                    "Sodium", "#2,3# mmol||/kg||/dag||"
                    "Potassium", "#1,7# mmol||/kg||/dag||"
                    "Chloride", "#4,6# mmol||/kg||/dag||"
                    "Calcium", "#0,39# mmol||/kg||/dag||"
                    "Phosphate", "#0,26# mmol||/kg||/dag||"
                    "Magnesium", "#0,13# mmol||/kg||/dag||"
                ]
        }
        {
            Name = "fullMedication"
            Medication = Scenarios.fullMedication
            Totals =
                [
                    "Volume", "#0,53# - #1,3# mL||/kg||/dag||"
                    "Energy", "#0# kCal||/kg||/dag||"
                    "Protein", "#0# g||/kg||/dag||"
                    "Carbohydrate", "#0# g||/kg||/dag||"
                    "Sodium", "#0,066# - #0,16# mmol||/kg||/dag||"
                ]
        }
    ]


/// The totals over all the recorded scenarios at once, the way an order plan takes them.
let together =
    [
        "Volume", "#82# - #108# mL||/kg||/dag||"
        "Energy", "#12# - #22# kCal||/kg||/dag||"
        "Protein", "#2,1# g||/kg||/dag||"
        "Carbohydrate", "#4# - #6,4# g||/kg||/dag||"
        "Sodium", "#4,7# - #4,8# mmol||/kg||/dag||"
        "Potassium", "#3,4# mmol||/kg||/dag||"
        "Chloride", "#4,6# mmol||/kg||/dag||"
        "Calcium", "#0,39# mmol||/kg||/dag||"
        "Phosphate", "#0,26# mmol||/kg||/dag||"
        "Magnesium", "#0,13# mmol||/kg||/dag||"
    ]


/// The order a scenario reaches the totals path as: built, and run to its bounds.
let order (med: Medication) =
    match med |> Medication.toOrder Scenarios.testStart with
    | Error msg -> failtest $"no order for the scenario: %A{msg}"
    | Ok ord ->
        match OrderProcessor.processPipeline OrderLogging.noOp (CalcMinMax ord) with
        | Ok solved -> solved
        | Error(_, errs) -> failtest $"the scenario does not process: %A{errs}"


/// The totals of the given orders as text, by the name of the field that holds each. A field without
/// a value is left out, so that a total that appears where there was none fails too. Every order counts.
let totalsOf (ords: Order[]) =
    let t =
        ords
        |> Totals.getTotals [||] (Scenarios.totalsFormRoutes ords) Reference.all [||] None (Some Reference.weight) None

    [
        "Volume", t.Volume
        "Energy", t.Energy
        "Protein", t.Protein
        "Carbohydrate", t.Carbohydrate
        "Fat", t.Fat
        "Sodium", t.Sodium
        "Potassium", t.Potassium
        "Chloride", t.Chloride
        "Calcium", t.Calcium
        "Phosphate", t.Phosphate
        "Magnesium", t.Magnesium
        "Iron", t.Iron
        "VitaminD", t.VitaminD
        "Ethanol", t.Ethanol
        "Propyleenglycol", t.Propyleenglycol
        "BenzylAlcohol", t.BenzylAlcohol
        "BoricAcid", t.BoricAcid
    ]
    |> List.choose (fun (n, v) ->
        v
        |> Option.map (fun v ->
            // the value and the norm in one text, as the golden file holds them
            match v.NormText |> Order.Print.unwrap with
            | "" -> n, v.Value |> Order.Print.unwrap
            | norm -> n, $"%s{v.Value |> Order.Print.unwrap} %s{norm}"
        )
    )


[<Tests>]
let tests =
    testList
        "the totals the scenarios contribute"
        [
            for g in all do
                test $"%s{g.Name} contributes the totals it did" {
                    [| g.Medication |> order |]
                    |> totalsOf
                    |> Expect.equal $"the totals of %s{g.Name}" g.Totals
                }

            test "the scenarios together contribute the sum of them" {
                all
                |> List.map (fun g -> g.Medication |> order)
                |> Array.ofList
                |> totalsOf
                |> Expect.equal "the totals over all the scenarios at once" together
            }
        ]
