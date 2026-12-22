namespace Informedica.GenOrder.Lib

// The orders and the values of a pharmacy document.

open System
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib


/// Selects the orders of a pharmacy document from an order plan, and formats the values the documents print.
[<RequireQualifiedAccess>]
module PharmacyDocument =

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


    /// Formats a date with the number of the month, such as 17-9-2026.
    let labelDate (d: DateTime) = $"%i{d.Day}-%i{d.Month}-%i{d.Year}"


    /// Returns whether the order of the scenario in the plan context belongs on a document of the kind: a
    /// continuous medication order, or a TPN order.
    let isOfKind kind (pc: PlanContext) (sc: OrderScenario) =
        match kind, pc.Category with
        | PharmacyDocumentKind.ContinuousMedication, OrderCategory.Medication ->
            sc.Order.Schedule |> Order.Schedule.isContinuous
        | PharmacyDocumentKind.Tpn, OrderCategory.Nutrition NutritionCategory.TPN -> true
        | _ -> false


    /// Returns the scenarios of the orders of the kind in the plan. Refused with NoOrders when the plan has no order
    /// of the kind, and with IncompleteOrders when one of the orders is not solved.
    let scenariosOf kind (plan: OrderPlan) =
        let scenarios =
            plan.Contexts
            |> Array.choose (fun pc -> pc |> PlanContext.contribution |> Option.map (fun sc -> pc, sc))
            |> Array.filter (fun (pc, sc) -> isOfKind kind pc sc)
            |> Array.map snd

        let incomplete = scenarios |> Array.filter (_.Order >> Order.isSolved >> not) |> Array.map _.Name

        if scenarios |> Array.isEmpty then
            kind |> PharmacyDocumentError.NoOrders |> Error
        elif incomplete |> Array.isEmpty |> not then
            incomplete |> PharmacyDocumentError.IncompleteOrders |> Error
        else
            scenarios |> Ok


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
