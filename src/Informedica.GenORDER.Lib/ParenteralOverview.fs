namespace Informedica.GenOrder.Lib

// The parenteral overview of the parenteral orders of a patient.

open System
open FsToolkit.ErrorHandling
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib


/// Makes the parenteral overview of an order plan: a single page with the flushes, the parenteral solutions, the
/// lipids and the continuous medication. The pharmacy calls the print a werkbrief.
[<RequireQualifiedAccess>]
module ParenteralOverview =

    module VariableName = Informedica.GenSolver.Lib.Variable.Name


    /// A component of a parenteral solution on the overview.
    type OverviewComponent =
        {
            /// The name of the component, such as "glucose 10%".
            Name: string
            /// The volume of the component in the prepared solution, in mL, rounded to 2 decimals.
            Volume: decimal
        }


    /// A parenteral solution on the overview: a TPN, an electrolyte and glucose solution or lipids.
    type OverviewSolution =
        {
            /// The generic of the order.
            Name: string
            /// The rate in mL per hour, rounded up to 1 decimal.
            Rate: decimal
            /// The components in the order of the preparation.
            Components: OverviewComponent list
            /// The volume of the prepared solution, in mL, rounded to 2 decimals.
            Total: decimal
            /// The volume the patient gets in 24 hours, in mL, rounded to 2 decimals.
            PerDay: decimal
        }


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
            Solutions: OverviewSolution list
            /// The lipids.
            Lipids: OverviewSolution list
            /// The preparation protocol of each continuous medication order.
            Medication: PreparationProtocol.ProtocolDocument list
        }


    /// The unit mL per day.
    let mLPerDay = PharmacyDocument.mL |> ValueUnit.per Units.Time.day


    /// Returns the single value of a rate in mL per hour, rounded up to 1 decimal; None when the rate has no single
    /// value.
    let rateRoundedUp rate =
        let step = (1N / 10N) |> ValueUnit.singleWithUnit PharmacyDocument.mLPerHour

        rate
        |> OrderVariable.Rate.toOrdVar
        |> PharmacyDocument.singleValue
        |> Option.map (
            ValueUnit.convertTo PharmacyDocument.mLPerHour
            >> ValueUnit.minInclMultipleOf step
        )
        |> Option.bind PharmacyDocument.decimalOf


    /// Returns the single value of a quantity in mL, rounded to 2 decimals; None when the quantity has no single
    /// value.
    let volumeOf quantity =
        quantity
        |> OrderVariable.Quantity.toOrdVar
        |> PharmacyDocument.decimalIn PharmacyDocument.mL


    /// Makes the solution of a solved parenteral order. Refused with MissingValue for the first value the order
    /// lacks.
    let solutionOf (sc: OrderScenario) =
        let orb = sc.Order.Orderable
        let require what = PharmacyDocument.require sc.Name what

        result {
            let! total = orb.OrderableQuantity |> volumeOf |> require DocumentValue.Volume
            let! rate = orb.Dose.Rate |> rateRoundedUp |> require DocumentValue.Rate

            // Only a continuous order runs all day, so only its rate gives the volume of 24 hours.
            let! perDay =
                if sc.Order.Schedule |> Order.Schedule.isContinuous then
                    orb.Dose.Rate
                    |> OrderVariable.Rate.toOrdVar
                    |> PharmacyDocument.decimalIn mLPerDay
                else
                    orb.Dose.PerTime
                    |> OrderVariable.PerTime.toOrdVar
                    |> PharmacyDocument.decimalIn mLPerDay
                |> require DocumentValue.VolumePerDay

            let! components =
                orb.Components
                |> List.traverseResultM (fun cmp ->
                    cmp.OrderableQuantity
                    |> volumeOf
                    |> require DocumentValue.ComponentVolume
                    |> Result.map (fun volume ->
                        {
                            Name = cmp.Name |> VariableName.toString
                            Volume = volume
                        }
                    )
                )

            return
                {
                    Name = sc.Name
                    Rate = rate
                    Components = components
                    Total = total
                    PerDay = perDay
                }
        }


    /// Makes the flush of a solved flush order in the category, with the rate for a continuous flush only. Refused
    /// with MissingValue for the first value the order lacks.
    let flushOf category (sc: OrderScenario) =
        let orb = sc.Order.Orderable
        let require what = PharmacyDocument.require sc.Name what

        result {
            let! volume = orb.OrderableQuantity |> volumeOf |> require DocumentValue.Volume

            let! rate =
                match category with
                | OrderCategory.Nutrition NutritionCategory.ContinuousFlush ->
                    orb.Dose.Rate |> rateRoundedUp |> require DocumentValue.Rate |> Result.map Some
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
    let create productLabel printedAt identity versionNo prescriber signedAt (plan: OrderPlan) =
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
                |> List.traverseResultM (snd >> solutionOf)

            let! lipids =
                [ OrderCategory.Nutrition NutritionCategory.Lipid ]
                |> inCategories
                |> List.traverseResultM (snd >> solutionOf)

            let! medication =
                [ OrderCategory.Medication ]
                |> inCategories
                |> List.traverseResultM (
                    snd
                    >> PreparationProtocol.ofScenario
                        productLabel
                        printedAt
                        identity
                        plan.PatientData
                        versionNo
                        prescriber
                        signedAt
                )

            return
                {
                    Identity = identity
                    PatientData = plan.PatientData
                    Bed = ""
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
