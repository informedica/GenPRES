/// A cream dosed in applications, a count unit such as x or the unit dosis: the component gets no substances and no
/// dose limit in applications, and its order solves.
module ApplicationDoseTests

open System
open Informedica.Utils.Lib.BCL
open Expecto
open Expecto.Flip

open Informedica.GenCore.Lib.Ranges
open Informedica.GenForm.Lib
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib


type FormProduct = Informedica.GenForm.Lib.Types.ProductComponent
type FormSubstance = Informedica.GenForm.Lib.Types.SubstanceItem


/// Creams of 1 g at 10 mg/g with a dose in applications, in mg or in g.
module Fixture =

    let logger = OrderLogging.noOp

    let g = Units.Mass.gram
    let mg = Units.Mass.milliGram
    let times = Units.Count.times
    let dosis = "dosis" |> Units.General.general


    /// A cream of 1 g with the substance at 10 mg/g.
    let cream generic : FormProduct =
        {
            GPK = "88102"
            ATC = ""
            MainGroup = ""
            SubGroup = ""
            Generic = generic
            TallMan = ""
            Synonyms = [||]
            ProductLabels = []
            Label = generic
            Form = "creme"
            Routes = [| "CUTAAN" |]
            FormQuantities = 1N |> ValueUnit.singleWithUnit g
            FormUnit = g
            RequiresReconstitution = false
            Reconstitution = [||]
            Predilution = None
            Divisible = None
            Substances =
                [|
                    ({
                        Name = generic
                        Concentration = 10N |> ValueUnit.singleWithUnit (mg |> ValueUnit.per g) |> Some
                        MolarConcentration = None
                    }
                    : FormSubstance)
                |]
            TradeProducts = []
        }


    /// A dose limit of exactly 1 in the unit on the target.
    let oneOf target u =
        { DoseLimit.limit with
            DoseLimitTarget = target
            DoseUnit = u
            Quantity = 1N |> ValueUnit.singleWithUnit u |> MinMax.createExact
        }


    /// The component limit of the cream with the component limit and the substance limits.
    let componentLimit generic limit substanceLimits : Types.ComponentLimit =
        {
            Name = generic
            ProductIds = [||]
            Limit = limit
            Products = [| cream generic |]
            SubstanceLimits = substanceLimits
        }


    let terbinafine =
        componentLimit "terbinafine" None [| oneOf (SubstanceLimitTarget "terbinafine") times |]


    let triamcinolon =
        componentLimit "triamcinolonacetonide" (oneOf (ComponentLimitTarget "triamcinolonacetonide") times |> Some) [||]


    let inDosis =
        componentLimit "cromoglicinezuur" (oneOf (ComponentLimitTarget "cromoglicinezuur") dosis |> Some) [||]


    let inMg = componentLimit "terbinafine" None [| oneOf (SubstanceLimitTarget "terbinafine") mg |]


    /// The component product createComponents makes of the component limit.
    let create lim =
        [| lim |] |> Medication.createComponents logger |> List.exactlyOne


    /// A medication of the component, 1 or 2 times a day, one dose of the preparation.
    let medication (pc: Types.ProductComponent) =
        { Medication.template with
            Id = "2317"
            Name = pc.Name
            Route = "CUTAAN"
            OrderType = DiscontinuousOrder
            Frequencies =
                [| 1N; 2N |]
                |> ValueUnit.withUnit (times |> ValueUnit.per Units.Time.day)
                |> Some
            DoseCount = 1N |> ValueUnit.singleWithUnit times |> MinMax.createExact
            Components = [ pc ]
        }


    /// Runs the min-max, the values and the solve on the order of the medication. Returns the error of the first
    /// step that fails, or the text of the exception it raises.
    let solve med =
        let step name cmd ord =
            try
                ord
                |> cmd
                |> OrderProcessor.processPipeline logger
                |> Result.mapError (fun (_, msgs) -> $"%s{name}: %A{msgs}")
            with e ->
                Error $"%s{name}: %s{e.Message}"

        med
        |> Medication.toOrder (DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc))
        |> Result.mapError (fun e -> $"%A{e}")
        |> Result.bind (step "minmax" CalcMinMax)
        |> Result.bind (step "values" CalcValues)
        |> Result.bind (step "solve" SolveOrder)


open Fixture


[<Tests>]
let tests =
    testList
        "a dose in applications"
        [
            test "a substance dose in x leaves out the substances" {
                create terbinafine |> _.Substances |> Expect.isEmpty "no substances"
            }

            test "a substance dose in x leaves the products without strengths" {
                create terbinafine
                |> _.Products
                |> List.collect _.Strengths
                |> Expect.isEmpty "no strengths"
            }

            test "a substance dose in x keeps the product of the component" {
                create terbinafine
                |> _.Products
                |> List.map _.Id
                |> Expect.equal "the cream" [ "88102" ]
            }

            test "a component dose in x is left out with the substances" {
                let pc = create triamcinolon
                pc.Dose |> Expect.isNone "no dose limit"
                pc.Substances |> Expect.isEmpty "no substances"
            }

            test "a component dose in dosis is left out with the substances" {
                let pc = create inDosis
                pc.Dose |> Expect.isNone "no dose limit"
                pc.Substances |> Expect.isEmpty "no substances"
            }

            test "a component dose in g stays when a substance doses in x" {
                let pc =
                    { terbinafine with Limit = oneOf (ComponentLimitTarget "terbinafine") g |> Some }
                    |> create

                pc.Dose |> Option.map _.DoseUnit |> Expect.equal "the g limit" (Some g)
                pc.Substances |> Expect.isEmpty "no substances"
            }

            test "a substance dose in mg keeps the substance and its dose" {
                let pc = create inMg
                pc.Substances |> List.map _.Name |> Expect.equal "terbinafine" [ "terbinafine" ]
                pc.Substances |> List.exactlyOne |> _.Dose |> Expect.isSome "the mg limit"
            }

            test "the order of a substance dose in x solves" {
                create terbinafine
                |> medication
                |> solve
                |> Result.map ignore
                |> Expect.isOk "solves"
            }

            test "the order of a component dose in x solves" {
                create triamcinolon
                |> medication
                |> solve
                |> Result.map ignore
                |> Expect.isOk "solves"
            }

            test "the order of a component dose in dosis solves" {
                create inDosis
                |> medication
                |> solve
                |> Result.map ignore
                |> Expect.isOk "solves"
            }

            test "the medication text of a dose in x reads back" {
                let med = create terbinafine |> medication

                med
                |> MedicationText.toString
                |> MedicationText.fromString
                |> Expect.equal "the same" (Ok med)
            }
        ]
