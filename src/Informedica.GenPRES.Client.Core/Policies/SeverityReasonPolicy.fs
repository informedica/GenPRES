namespace Informedica.GenPRES.Client.Core.Policies

/// Decides why the rules mark a value, from the bounds the rules define and the values of the order variable, and
/// builds the mark of one or of several order variables.
module SeverityReasonPolicy =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Shared.Types


    /// A bound a value crossed.
    type Bound =
        {
            /// The bound value, in the unit of the values.
            Value: decimal
            /// The unit of the bound and the values.
            Unit: string
            /// Whether a value on the bound is still allowed.
            Inclusive: bool
        }


    /// Why a value is marked.
    [<RequireQualifiedAccess>]
    type Reason =
        /// The highest value is above the maximum.
        | AboveMax of Bound
        /// The lowest value is below the minimum.
        | BelowMin of Bound
        /// Marked by the server for a reason the bounds do not show, such as a value that is not a
        /// multiple of the increment.
        | Outside


    /// The severity of a value and, for a value outside the rules, the reason as text.
    type Mark =
        {
            /// Normal for a value within the rules.
            Severity: Severity
            /// None when there is no reason to show.
            Reason: string option
        }


    let private bound inclusive (vu: ValueUnit) (pick: (string * decimal)[] -> decimal) =
        match vu.Value with
        | [||] -> None
        | values ->
            Some
                {
                    Value = values |> pick
                    Unit = vu.Unit
                    Inclusive = inclusive
                }


    let private highest (values: (string * decimal)[]) = values |> Array.maxBy snd |> snd
    let private lowest (values: (string * decimal)[]) = values |> Array.minBy snd |> snd


    /// Why the values fall outside the defined constraints, or None when there are no values, no
    /// bound in the values' unit, or the values are within both bounds. The maximum is checked
    /// first, so values beyond both bounds are reported as above the maximum.
    let ofConstraints (defined: Variable) (var: Variable) =
        match var.Vals with
        | None -> None
        | Some vals when vals.Value |> Array.isEmpty -> None
        | Some vals ->
            let sameUnit (b: ValueUnit) = b.Unit = vals.Unit

            let max =
                defined.Max
                |> Option.filter sameUnit
                |> Option.bind (fun m -> bound defined.MaxIncl m lowest)

            let min =
                defined.Min
                |> Option.filter sameUnit
                |> Option.bind (fun m -> bound defined.MinIncl m highest)

            let top = vals.Value |> highest
            let bottom = vals.Value |> lowest

            let above (b: Bound) = if b.Inclusive then top > b.Value else top >= b.Value
            let below (b: Bound) = if b.Inclusive then bottom < b.Value else bottom <= b.Value

            match max, min with
            | Some b, _ when above b -> Some(Reason.AboveMax b)
            | _, Some b when below b -> Some(Reason.BelowMin b)
            | _ -> None


    /// Why the order variable is marked: from its constraints when they explain it, else Outside.
    /// None when it is not marked.
    let ofOrderVariable (ovar: OrderVariable) =
        match ovar.Level with
        | IsNormal -> None
        | IsCaution
        | IsWarning
        | IsAlert ->
            ofConstraints ovar.DefinedConstraints ovar.Variable
            |> Option.orElse (Some Reason.Outside)


    /// Describes the bound a value crosses, in the unit of the bound, as a number in the language lang with 3
    /// significant digits. An inclusive bound reads "max 15 mg" or "min 2 mg", an exclusive bound "< 15 mg" or
    /// "> 2 mg". Returns None when the value is outside the rules without a known bound.
    let reasonText lang (reason: Reason) =
        let show (b: Bound) = $"%s{b.Value |> NumberText.ofDecimal lang 3} %s{b.Unit}"

        match reason with
        | Reason.AboveMax b when b.Inclusive -> Some $"max %s{show b}"
        | Reason.AboveMax b -> Some $"< %s{show b}"
        | Reason.BelowMin b when b.Inclusive -> Some $"min %s{show b}"
        | Reason.BelowMin b -> Some $"> %s{show b}"
        | Reason.Outside -> None


    /// Builds the mark of an order variable: the severity of its level and the bound its values cross, in the language
    /// lang.
    let markOf lang (ovar: OrderVariable) =
        {
            Severity = ovar.Level |> Severity.ofLevel
            Reason = ovar |> ofOrderVariable |> Option.bind (reasonText lang)
        }


    /// Joins the marks of several order variables into one mark, in the language lang: the highest severity, and the
    /// reasons, each after the name that goes with its order variable. A marked order variable without a reason gives
    /// only its name.
    let markOfAll lang (ovars: (string option * OrderVariable)[]) =
        let marks = ovars |> Array.map (fun (name, ovar) -> name, ovar |> markOf lang)

        let reasons =
            marks
            |> Array.choose (fun (name, mark) ->
                match name, mark.Reason with
                | Some name, Some reason -> Some $"%s{name}: %s{reason}"
                | Some name, None when mark.Severity |> Severity.isRaised -> Some name
                | _, reason -> reason
            )
            |> Array.distinct

        {
            Severity = marks |> Array.map (snd >> _.Severity) |> Severity.highest
            Reason =
                if reasons |> Array.isEmpty then
                    None
                else
                    reasons |> String.concat ", " |> Some
        }
