namespace Informedica.GenForm.Lib


/// Creates a dose limit, tests the target and the limits of a dose limit, reads a norm dose and prints dose ranges.
module DoseLimit =

    open Informedica.Utils.Lib.BCL
    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenUnits.Lib


    let create tar aun dun qty qta ptm pta rte rta : DoseLimit =

        {
            DoseLimitTarget = tar
            AdjustUnit = aun
            DoseUnit = dun
            Quantity = qty
            QuantityAdjust = qta
            PerTime = ptm
            PerTimeAdjust = pta
            Rate = rte
            RateAdjust = rta
        }


    /// A dose limit without a target, units or limits.
    let limit =
        {
            DoseLimitTarget = NoLimitTarget
            AdjustUnit = None
            DoseUnit = NoUnit
            Quantity = MinMax.empty
            QuantityAdjust = MinMax.empty
            PerTime = MinMax.empty
            PerTimeAdjust = MinMax.empty
            Rate = MinMax.empty
            RateAdjust = MinMax.empty
        }


    let hasNoLimits (dl: DoseLimit) =
        { limit with
            DoseLimitTarget = dl.DoseLimitTarget
            AdjustUnit = dl.AdjustUnit
            DoseUnit = dl.DoseUnit
        }
            =
            dl


    let isSubstanceLimit (dl: DoseLimit) = dl.DoseLimitTarget |> LimitTarget.isSubstanceTarget


    let isComponentLimit (dl: DoseLimit) = dl.DoseLimitTarget |> LimitTarget.isComponentTarget


    /// Returns true when a dose limit doses in applications: in the unit dosis or in a count unit such as x.
    let dosesInApplications (dl: DoseLimit) =
        dl.DoseUnit |> Units.eqsUnit (Units.General.general "dosis")
        || dl.DoseUnit |> ValueUnit.Group.eqsGroup Units.Count.times


    let getNormDose minMax =
        match minMax.Min, minMax.Max with
        | Some minLimit, Some maxLimit ->
            if minLimit |> Limit.eq maxLimit then
                minLimit |> Limit.getValueUnit |> Some
            else
                None
        | _ -> None


    let isNormDose = getNormDose >> Option.isSome


    /// The factor a norm dose is multiplied by for the minimum of the range an order of it can take.
    let normMinFactor = 9N / 10N |> ValueUnit.singleWithUnit Units.Count.times


    /// The factor a norm dose is multiplied by for the maximum of the range an order of it can take.
    let normMaxFactor = 11N / 10N |> ValueUnit.singleWithUnit Units.Count.times


    /// <summary>Formats a dose range as text in Dutch, followed by a suffix.</summary>
    /// <param name="perDose">The text after the range, such as "/dosis"; may be empty.</param>
    /// <param name="minMax">The range to format.</param>
    /// <returns>
    /// An empty string for an empty range; the single value when min equals max;
    /// otherwise the range, such as "10 - 20 mg/dosis", or a single limit, such as "max 20 mg/dosis".
    /// </returns>
    let printMinMaxDose perDose (minMax: MinMax) =
        let vuToStr = Utils.ValueUnit.toString 3
        let mmToStr = Utils.MinMax.toString "min " "min " "max " "max "

        let toStr mm =
            if mm = MinMax.empty then
                ""
            else
                mm |> mmToStr |> (fun s -> $"{s}{perDose}")

        if minMax |> isNormDose then
            minMax.Min
            |> Option.map (fun minLim -> minLim |> Limit.getValueUnit |> (fun vu -> $"{vu |> vuToStr}{perDose}"))
            |> Option.defaultValue ""

        else
            minMax |> toStr
        |> String.trim


    /// Returns the six ranges of a dose limit, each named after the limit target and the kind of range.
    /// Uses the fallback name when the target has no name.
    let ranges fallback (dl: DoseLimit) =
        let target =
            match dl.DoseLimitTarget |> LimitTarget.toString with
            | s when s |> String.notEmpty -> s
            | _ -> fallback

        [
            "quantity", dl.Quantity
            "quantity adjust", dl.QuantityAdjust
            "per time", dl.PerTime
            "per time adjust", dl.PerTimeAdjust
            "rate", dl.Rate
            "rate adjust", dl.RateAdjust
        ]
        |> List.map (fun (name, mm) -> $"%s{target} %s{name}", mm)
