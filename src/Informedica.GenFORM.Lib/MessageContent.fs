namespace Informedica.GenForm.Lib


/// Creates the content of a formulary message and gives the header of its kind and its text.
[<RequireQualifiedAccess>]
module MessageContent =

    open Informedica.Utils.Lib.BCL


    /// Returns the header of the group of messages of a kind.
    let header kind =
        match kind with
        | MessageKind.NoDoseType -> "Dose rules without a dose type"
        | MessageKind.MissingScheduleValue -> "Dose rules without a schedule value their dose type needs"
        | MessageKind.DuplicateDoseRuleRow -> "Dose rule rows with differing dose limits, the first row is used"
        | MessageKind.AdultWithAge -> "Adult dose rules with an age, the age range is used"
        | MessageKind.UnusedDoseTypeColumns -> "Dose rules with values their dose type does not use, they are ignored"
        | MessageKind.AdjustUnitWithoutValue -> "Dose rules with an adjust unit but no value per that unit"
        | MessageKind.PatientValuesOutOfLimits -> "Dose rules with patient values outside the limits for a patient"
        | MessageKind.DoseRuleLeftOut -> "Dose rules left out"
        | MessageKind.MinimumAboveMaximum -> "Dose rules with a minimum above the maximum"
        | MessageKind.FixedAdministrationTime ->
            "Dose rules with an administration time whose minimum equals the maximum"
        | MessageKind.FormRouteLeftOut -> "Form routes left out, with their dose rules"
        | MessageKind.NoDivisible -> "Products without Divisible"
        | MessageKind.ComponentWithoutDivisible -> "Components with products without Divisible, other products have one"
        | MessageKind.DivisibleDiffers -> "Components with products in a volume unit that differ in Divisible"
        | MessageKind.TotalsRowLeftOut -> "Totals rows left out"
        | MessageKind.TotalsRowKindNotItem -> "Totals rows whose IsNutr, IsMicr or IsExc does not match the Item"
        | MessageKind.DuplicateSolutionRuleRow ->
            "Solution rule rows with differing dilution limits, the first row is used"
        | MessageKind.MultipleDilutionLimits ->
            "Solution rules with more than one dilution limit, an order takes the first"
        | MessageKind.DoseFractionWithoutLimit ->
            "Solution rules with a maximum dose fraction without a minimum and no maximum volume"
        | MessageKind.NoProductForDiluents -> "Solution rules whose diluents match no parenteral product"
        | MessageKind.DiluentRowWithoutDiluent -> "Solution rules with a diluent row but no diluent"
        | MessageKind.AdjustValueWithoutAdjustUnit ->
            "Solution rules with a value per adjust without an adjust unit, the limit is left out"
        | MessageKind.SolutionRuleAdjustUnitsDiffer -> "Solution rules whose rows give different adjust units"
        | MessageKind.SolutionRuleSourceTextsDiffer -> "Solution rules whose rows give different source texts"
        | MessageKind.SolutionRuleLeftOut -> "Solution rules left out, with the dose rules of their generic"
        | MessageKind.SolutionRuleAdjustUnitMismatch ->
            "Solution rules with another adjust unit than the dose rule, the solution rule does not apply"
        | MessageKind.DoseOutsidePreparation -> "Doses and preparations that meet for no dose count"
        | MessageKind.NoComponentLimits ->
            "Dose rules without limits that no solution rule limits for every component, left out"
        | MessageKind.OverlappingSolutionRules -> "Solution rules that both apply to one dose rule and one patient"
        | MessageKind.DiluentIsComponent -> "Diluents that are also a component of a dose rule"
        | MessageKind.DiluentNotMarked -> "Diluents not marked IsDiluent in the Formulary"
        | MessageKind.TradeProductNotOfGpk -> "Solution rules with HPKs that are not trade products of their GPKs"
        | MessageKind.UnknownCompatibility -> "CombY or NonCombY names the Formulary does not have"
        | MessageKind.UndilutedNoStrength ->
            "Solution rules given undiluted whose concentration limit allows no strength of their products"
        | MessageKind.InvalidDoseReduction -> "Texts that are not a valid dose reduction"
        | MessageKind.RenalRuleLeftOut -> "Renal rules left out, with the dose rules of their generic"
        | MessageKind.RenalAdjustMismatch -> "Renal rules with a per kg or per m2 bound in another measurement"
        | MessageKind.RenalMaximumAboveDose -> "Renal rules with a higher maximum than the dose rule"
        | MessageKind.RuleSetMultipleLabels -> "Rule set categories with more than one label"
        | MessageKind.RuleSetUnknownIndication -> "Rule set indications no dose rule has"
        | MessageKind.RuleSetUnknownGeneric -> "Rule set generics no dose rule has under the indication"
        | MessageKind.RuleSetOtherLabel -> "Rule set generics the dose rules offer under another label"
        | MessageKind.RuleSetNoProduct -> "Rule set components without a product on their route"
        | MessageKind.LinkRuleNoMatch -> "Link rule sides that match no dose rule"
        | MessageKind.LinkRuleOtherLabel -> "Link rule sides the dose rules offer under another label"
        | MessageKind.LinkRuleAmbiguous -> "Required linked sides that match more than one dose"
        | MessageKind.NormalValues -> "Normal values"
        | MessageKind.CalculationWeightsAndHeights -> "Calculation weights and heights"
        | MessageKind.EGFRBands -> "eGFR bands"
        | MessageKind.DataNotRead -> "Data not read"
        | MessageKind.LoadFailed -> "Loads that failed"
        | MessageKind.CyclicResource -> "Resources that depend on themselves"
        | MessageKind.UnregisteredResource -> "Resources not registered"
        | MessageKind.InvalidLinkRule -> "Link rule rows that cannot be parsed"
        | MessageKind.UnknownUnit -> "Units that cannot be mapped"
        | MessageKind.ResourceNotLoaded -> "Resources not loaded, the fallback is used"
        | MessageKind.NoPrescriptionRules -> "Filters without prescription rules"
        | MessageKind.NoDoseRules -> "Filters without dose rules"
        | MessageKind.InvalidChange -> "Changes that cannot be applied"


    /// Creates the content of a message of a kind for a subject, with a detail that may be empty.
    let create kind subject detail =
        {
            Kind = kind
            Subject = subject
            Detail = detail
        }


    /// Returns the content of a message as one line: the header of its kind, the subject fields and the detail. A blank
    /// subject field or a blank detail is left out.
    let toText content =
        let subject = content.Subject |> List.filter (String.isNullOrWhiteSpace >> not)

        [
            content.Kind |> header
            if subject |> List.isEmpty |> not then
                subject |> String.concat ", "
            if content.Detail |> String.isNullOrWhiteSpace |> not then
                content.Detail
        ]
        |> String.concat ": "
