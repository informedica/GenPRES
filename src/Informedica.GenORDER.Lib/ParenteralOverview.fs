namespace Informedica.GenOrder.Lib

// The parenteral overview of the parenteral orders of a patient.

open System
open FsToolkit.ErrorHandling


/// Makes the parenteral overview of an order plan: a single page with the flushes, the parenteral solutions, the
/// lipids and the continuous medication. The pharmacy calls the print a werkbrief.
[<RequireQualifiedAccess>]
module ParenteralOverview =

    module VariableName = Informedica.GenSolver.Lib.Variable.Name


    /// A flush on the parenteral overview.
    type OverviewFlush =
        {
            /// The names of the components, joined by " + ".
            Name: string
            /// The rate in mL per hour, rounded up to 1 decimal; None for a discontinuous flush.
            Rate: decimal option
            /// The volume of the prepared flush, in mL, rounded to 2 decimals.
            Volume: decimal
        }


    /// The content of a NICU parenteral overview.
    type OverviewDocument =
        {
            /// The patient of the order plan.
            Identity: PharmacyDocument.PatientIdentity
            /// The patient data the order plan is calculated with.
            PatientData: PatientData
            /// The bed of the patient; an empty string without a bed.
            Bed: string
            /// The name of the prescriber who signed the version of the order plan.
            Prescriber: string
            /// The time the document is made.
            PrintedAt: DateTime
            /// The number of the signed version of the order plan.
            VersionNo: int
            /// The time the prescriber signed the version of the order plan.
            SignedAt: DateTime
            /// The total fluid intake in 24 hours, in mL: the solutions, the lipids and the continuous medication,
            /// without the flushes.
            TotalVolume: decimal
            /// The continuous and the discontinuous flushes.
            Flushes: OverviewFlush list
            /// The TPN and the electrolyte and glucose solutions.
            Solutions: PharmacyDocument.ParenteralSolution list
            /// The lipids.
            Lipids: PharmacyDocument.ParenteralSolution list
            /// The preparation protocol of each continuous medication order.
            Medication: PreparationProtocol.ProtocolDocument list
        }


    /// Makes the flush of a solved flush order in the category, with the rate for a continuous flush only. Refused
    /// with MissingValue for the first value the order lacks.
    let flushOf category (sc: OrderScenario) =
        let orb = sc.Order.Orderable
        let require what = PharmacyDocument.require sc.Name what

        result {
            let! volume =
                orb.OrderableQuantity
                |> PharmacyDocument.volumeOf
                |> require DocumentValue.Volume

            let! rate =
                match category with
                | OrderCategory.Nutrition NutritionCategory.ContinuousFlush ->
                    orb.Dose.Rate
                    |> PharmacyDocument.rateRoundedUp
                    |> require DocumentValue.Rate
                    |> Result.map Some
                | _ -> Ok None

            return
                {
                    Name =
                        orb.Components
                        |> List.map (_.Name >> VariableName.toString)
                        |> String.concat " + "
                    Rate = rate
                    Volume = volume
                }
        }


    /// Makes the parenteral overview of an order plan at the time printedAt, for the patient with the identity and the
    /// version with the number versionNo, signed by the prescriber at signedAt. The productLabel lookup gives the
    /// G-Standaard name of a product by its GPK. Refused with NoOrders for a plan without an order for the parenteral
    /// overview, with IncompleteOrders for an order that is not solved, and with MissingValue for an order without a
    /// value the overview needs.
    /// The bed is an empty string when it is not known.
    let create productLabel printedAt identity bed versionNo prescriber signedAt (plan: OrderPlan) =
        result {
            let! orders =
                plan
                |> PharmacyDocument.ordersOf PharmacyDocumentKind.ParenteralOverview
                |> Result.map Array.toList

            let inCategories categories =
                orders
                |> List.filter (fun (category, _) -> categories |> List.contains category)

            let! flushes =
                [ NutritionCategory.ContinuousFlush; NutritionCategory.DiscontinuousFlush ]
                |> List.map OrderCategory.Nutrition
                |> inCategories
                |> List.traverseResultM (fun (category, sc) -> flushOf category sc)

            let! solutions =
                [ NutritionCategory.TPN; NutritionCategory.ElectrolyteGlucose ]
                |> List.map OrderCategory.Nutrition
                |> inCategories
                |> List.traverseResultM (snd >> PharmacyDocument.solutionOf)

            let! lipids =
                [ OrderCategory.Nutrition NutritionCategory.Lipid ]
                |> inCategories
                |> List.traverseResultM (snd >> PharmacyDocument.solutionOf)

            let! medication =
                [ OrderCategory.Medication ]
                |> inCategories
                |> List.traverseResultM (
                    snd
                    >> PreparationProtocol.ofScenario
                        productLabel
                        printedAt
                        identity
                        bed
                        plan.PatientData
                        versionNo
                        prescriber
                        signedAt
                )

            return
                {
                    Identity = identity
                    PatientData = plan.PatientData
                    Bed = bed
                    Prescriber = prescriber
                    PrintedAt = printedAt
                    VersionNo = versionNo
                    SignedAt = signedAt
                    TotalVolume =
                        (solutions @ lipids |> List.sumBy _.PerDay)
                        + (medication |> List.sumBy (fun doc -> 24m * doc.Rate))
                    Flushes = flushes
                    Solutions = solutions
                    Lipids = lipids
                    Medication = medication
                }
        }
