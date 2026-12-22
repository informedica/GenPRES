namespace Informedica.GenOrder.Lib

// The values of the VTGM protocol of a continuous medication order.

open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib


/// The values only the VTGM protocol prints: the unit of the quantity, the dose limits and the product names. VTGM
/// is short for voor toediening gereed maken: the instructions to prepare a continuous medication order for
/// administration.
[<RequireQualifiedAccess>]
module Vtgm =

    module VariableName = Informedica.GenSolver.Lib.Variable.Name
    module Minimum = Informedica.GenSolver.Lib.Variable.ValueRange.Minimum
    module Maximum = Informedica.GenSolver.Lib.Variable.ValueRange.Maximum


    /// Returns the unit of a value unit as Dutch short text; for a combined unit such as mg/mL, the part before the
    /// slash. An empty string when the text of the value unit has no unit.
    let firstUnitOf vu =
        vu
        |> ValueUnit.toStringDecimalDutchShortWithPrec 3
        |> fun s -> s.Split(' ', 2)
        |> Array.tryItem 1
        |> Option.map (fun u -> u.Split('/')[0])
        |> Option.defaultValue ""


    /// Writes the dose limits of the constraints as "min - max unit", "vanaf min unit" or "tot max unit"; an empty
    /// string without limits. With both limits, the minimum is written in the unit of the maximum.
    let adviceOf cs =
        let text = PharmacyDocument.valueUnitText
        let valueOnly = text >> fun s -> s.Split(' ', 2)[0]

        match
            cs |> Constraints.getMin |> Option.map Minimum.toValueUnit,
            cs |> Constraints.getMax |> Option.map Maximum.toValueUnit
        with
        | Some min, Some max ->
            // The minimum and the maximum can be set from different limits, so in different units.
            let min = min |> ValueUnit.convertTo (max |> ValueUnit.getUnit)
            $"%s{valueOnly min} - %s{text max}"
        | Some min, None -> $"vanaf %s{text min}"
        | None, Some max -> $"tot %s{text max}"
        | None, None -> ""


    /// Returns the G-Standaard name of the product of a component: the labels of the products that apply to the
    /// component, joined by " / " when more than one applies. Without a label, the component name and form.
    let productNameOf productLabel (cmp: Component) =
        cmp
        |> Order.Orderable.Component.productsThatApply
        |> List.choose (_.Id >> productLabel)
        |> List.distinct
        |> function
            | [] -> $"%s{cmp.Name |> VariableName.toString} %s{cmp.Form}"
            | labels -> labels |> String.concat " / "
