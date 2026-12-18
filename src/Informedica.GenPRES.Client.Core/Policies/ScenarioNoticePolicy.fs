namespace Informedica.GenPRES.Client.Core.Policies


/// Turns the notices on an order scenario into translated text, a warning or a caution, and adds them below its
/// prescription.
module ScenarioNoticePolicy =

    open Informedica.GenPRES.Client.Core.Models

    open Informedica.GenPRES.Shared.Types


    /// The English of the notice terms, used when the sheet has no row for a term or has not loaded. Any
    /// other term shows its name.
    let english (term: Terms) =
        match term with
        | Terms.``Prescribe Notice Not recalculated`` ->
            "This order was not calculated on the current patient data. Review the order and remove it if it does not fit."
        | Terms.``Prescribe Notice Rules no longer apply`` ->
            "The rules no longer apply to this order: review the order or make a new one"
        | Terms.``Prescribe Notice Dose changed to fit time`` ->
            "The dose was changed to keep the time within its limits: review the dose"
        | Terms.``Prescribe Notice Not preparable`` ->
            "The dose cannot be prepared with the divisibility of the product: a check by the pharmacy or a second validation is needed"
        | Terms.``Prescribe Notice No preparation`` -> "No preparation"
        | Terms.``Prescribe Notice Choose preparation`` ->
            "Choose the preparation first: the volume or the strength of each component. Then the order can be prescribed."
        | term -> $"{term}"


    /// Returns the notices on a scenario as text blocks, translated with tr: a caution for an order without a
    /// preparation, a warning for any other notice.
    let notices tr (sc: OrderScenario) =
        sc.Notices
        |> List.map (fun notice ->
            match notice with
            | ScenarioNotice.NotRecalculated -> Warning [| Normal(Terms.``Prescribe Notice Not recalculated`` |> tr) |]
            | ScenarioNotice.RulesNoLongerApply ->
                Warning [| Normal(Terms.``Prescribe Notice Rules no longer apply`` |> tr) |]
            | ScenarioNotice.DoseChangedToFitTime ->
                Warning [| Normal(Terms.``Prescribe Notice Dose changed to fit time`` |> tr) |]
            | ScenarioNotice.NotPreparable -> Warning [| Normal(Terms.``Prescribe Notice Not preparable`` |> tr) |]
            | ScenarioNotice.NoPreparation -> Caution [| Normal(Terms.``Prescribe Notice No preparation`` |> tr) |]
        )
        |> List.toArray


    /// Returns the term of the notice that asks to choose the preparation, when the dose quantity of the order has a
    /// single value, no item of a continuous order has a dose rate that still has to be chosen and the preparation is
    /// not solved, else None. While the dose quantity or the dose rate of an item still has to be chosen, the dose is
    /// chosen first, and choosing it can solve the preparation.
    let preparationNotice (ord: Order) =
        if
            ord.Orderable.Dose.Quantity |> OrderDisplay.OrderVariable.isSolved
            && ord |> OrderDisplay.hasItemDoseRateToChoose |> not
            && ord |> OrderDisplay.isPreparationSolved |> not
        then
            Some Terms.``Prescribe Notice Choose preparation``
        else
            None


    /// Returns the prescription text of a scenario with its notices below it, one notice per line.
    let prescription tr (sc: OrderScenario) =
        sc |> notices tr |> Array.map Array.singleton |> Array.append sc.Prescription
