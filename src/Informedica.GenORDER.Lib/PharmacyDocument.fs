namespace Informedica.GenOrder.Lib

// The orders and the values of a pharmacy document.

open System
open FsToolkit.ErrorHandling
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib


/// Selects the orders of a pharmacy document from an order plan, and formats the values the documents print.
[<RequireQualifiedAccess>]
module PharmacyDocument =

    module VariableName = Informedica.GenSolver.Lib.Variable.Name


    /// The id, the name and the birth date of an identified patient, from GenCORE.
    type PatientIdentity = Informedica.GenCore.Lib.Patients.PatientIdentity


    /// A component of a parenteral solution.
    type SolutionComponent =
        {
            /// The name of the component, such as "glucose 10%".
            Name: string
            /// The volume of the component in the prepared solution, in mL, rounded to 2 decimals.
            Volume: decimal
        }


    /// A parenteral solution: a TPN, an electrolyte and glucose solution or lipids.
    type ParenteralSolution =
        {
            /// The generic of the order.
            Name: string
            /// The rate in mL per hour, rounded up to 1 decimal.
            Rate: decimal
            /// The components in the order of the preparation.
            Components: SolutionComponent list
            /// The volume of the prepared solution, in mL, rounded to 2 decimals.
            Total: decimal
            /// The volume the patient gets in 24 hours, in mL, rounded to 2 decimals.
            PerDay: decimal
        }


    /// The Dutch culture, with a decimal comma.
    let dutch = Globalization.CultureInfo "nl-NL"


    /// The Dutch short names of the months, January first.
    let months =
        [|
            "jan"
            "feb"
            "mrt"
            "apr"
            "mei"
            "jun"
            "jul"
            "aug"
            "sep"
            "okt"
            "nov"
            "dec"
        |]


    /// Formats a date with the short name of the month, such as 17-sep-2026.
    let headerDate (d: DateTime) = $"%i{d.Day}-%s{months[d.Month - 1]}-%i{d.Year}"


    /// Formats a date with the short name of the month and the year in two digits, such as 17-sep-26.
    let shortDate (d: DateTime) = $"%i{d.Day}-%s{months[d.Month - 1]}-%02i{d.Year % 100}"


    /// Formats a date with the number of the month, such as 17-9-2026.
    let labelDate (d: DateTime) = $"%i{d.Day}-%i{d.Month}-%i{d.Year}"


    /// Returns whether the order of the scenario belongs on a document of the kind. A TPN document has the TPN, the
    /// lipids and the electrolyte and glucose solutions. The parenteral overview has the continuous medication and
    /// all nutrition orders that are not enteral.
    let isOfKind kind (pc: PlanContext) (sc: OrderScenario) =
        match kind, pc.Category with
        | PharmacyDocumentKind.ContinuousMedication, OrderCategory.Medication
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Medication ->
            sc.Order.Schedule |> Order.Schedule.isContinuous
        | PharmacyDocumentKind.Tpn, OrderCategory.Nutrition NutritionCategory.TPN
        | PharmacyDocumentKind.Tpn, OrderCategory.Nutrition NutritionCategory.ElectrolyteGlucose
        | PharmacyDocumentKind.Tpn, OrderCategory.Nutrition NutritionCategory.Lipid
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Nutrition NutritionCategory.TPN
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Nutrition NutritionCategory.ElectrolyteGlucose
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Nutrition NutritionCategory.Lipid
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Nutrition NutritionCategory.ContinuousFlush
        | PharmacyDocumentKind.ParenteralOverview, OrderCategory.Nutrition NutritionCategory.DiscontinuousFlush -> true
        | _ -> false


    /// Returns the orders of the kind in the plan, each as its category and its scenario. Refused with NoOrders when
    /// the plan has no order of the kind, and with IncompleteOrders when one of the orders is not solved.
    let ordersOf kind (plan: OrderPlan) =
        let orders =
            plan.Contexts
            |> Array.choose (fun pc -> pc |> PlanContext.contribution |> Option.map (fun sc -> pc, sc))
            |> Array.filter (fun (pc, sc) -> isOfKind kind pc sc)
            |> Array.map (fun (pc, sc) -> pc.Category, sc)

        let incomplete =
            orders
            |> Array.map snd
            |> Array.filter (_.Order >> Order.isSolved >> not)
            |> Array.map _.Name

        if orders |> Array.isEmpty then
            kind |> PharmacyDocumentError.NoOrders |> Error
        elif incomplete |> Array.isEmpty |> not then
            incomplete |> PharmacyDocumentError.IncompleteOrders |> Error
        else
            orders |> Ok


    /// Returns the scenarios of the orders of the kind in the plan. Gives the same errors as ordersOf.
    let scenariosOf kind plan = plan |> ordersOf kind |> Result.map (Array.map snd)


    /// Returns the value of an option. Returns the error MissingValue for None.
    let require generic what =
        Result.requireSome (PharmacyDocumentError.MissingValue(generic, what))


    /// Returns the value of an order variable when the variable has a single value, otherwise None.
    let singleValue ovar =
        ovar
        |> OrderVariable.getValSetValueUnit
        |> Option.filter ValueUnit.isSingleValue


    /// Returns the value of a value unit with a single value as a decimal, not rounded; None for a value unit
    /// without a value or with more than one value.
    let decimalOf vu =
        match vu |> ValueUnit.getValue with
        | [| v |] -> v |> BigRational.toDecimal |> Some
        | _ -> None


    /// Returns the value of a value unit with a single value as a decimal rounded to 3 significant digits, such as
    /// 0,0125 for 0,01252; None for a value unit without a value or with more than one value.
    let toDecimal vu = vu |> decimalOf |> Option.map (Decimal.fixPrecision 3)


    /// The unit mL.
    let mL = Units.Volume.milliLiter


    /// The unit mL per hour.
    let mLPerHour = mL |> ValueUnit.per Units.Time.hour


    /// Returns the single value of an order variable in the unit u as a decimal rounded to 2 decimals; None when
    /// the variable has no single value.
    let decimalIn u ovar =
        ovar
        |> singleValue
        |> Option.bind (ValueUnit.convertTo u >> decimalOf)
        |> Option.map (fun d -> Math.Round(d, 2, MidpointRounding.AwayFromZero))


    /// Writes a value unit as Dutch text with at least 3 significant digits and a lower case ml, such as
    /// "1,23 mg/ml".
    let valueUnitText vu =
        vu
        |> ValueUnit.toStringDecimalDutchShortWithPrec 3
        |> fun s -> s.Replace("mL", "ml")


    /// Returns the single value of an order variable as Dutch text with at least 3 significant digits and a lower
    /// case ml; None when the variable has no single value.
    let textOf ovar = ovar |> singleValue |> Option.map valueUnitText


    /// The unit mL per day.
    let mLPerDay = mL |> ValueUnit.per Units.Time.day


    /// Returns the single value of a rate in mL per hour, rounded up to 1 decimal; None when the rate has no single
    /// value.
    let rateRoundedUp rate =
        let step = (1N / 10N) |> ValueUnit.singleWithUnit mLPerHour

        rate
        |> OrderVariable.Rate.toOrdVar
        |> singleValue
        |> Option.map (ValueUnit.convertTo mLPerHour >> ValueUnit.minInclMultipleOf step)
        |> Option.bind decimalOf


    /// Returns the single value of a quantity in mL, rounded to 2 decimals; None when the quantity has no single
    /// value.
    let volumeOf quantity = quantity |> OrderVariable.Quantity.toOrdVar |> decimalIn mL


    /// Makes the solution of a solved parenteral order. Refused with MissingValue for the first value the order
    /// lacks.
    let solutionOf (sc: OrderScenario) =
        let orb = sc.Order.Orderable
        let require what = require sc.Name what

        result {
            let! total = orb.OrderableQuantity |> volumeOf |> require DocumentValue.Volume
            let! rate = orb.Dose.Rate |> rateRoundedUp |> require DocumentValue.Rate

            // Only a continuous order runs all day, so only its rate gives the volume of 24 hours.
            let! perDay =
                if sc.Order.Schedule |> Order.Schedule.isContinuous then
                    orb.Dose.Rate |> OrderVariable.Rate.toOrdVar |> decimalIn mLPerDay
                else
                    orb.Dose.PerTime |> OrderVariable.PerTime.toOrdVar |> decimalIn mLPerDay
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
