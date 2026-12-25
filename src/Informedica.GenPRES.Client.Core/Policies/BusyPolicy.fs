namespace Informedica.GenPRES.Client.Core.Policies

/// Decides whether the pending requests disable a page, whether a disabled page shows the busy layer, whether the
/// pending requests disable the menu, the title bar and the patient panel, and whether the prescribe of the completed
/// nutrition orders waits.
module BusyPolicy =

    open Informedica.GenPRES.Client.Core.Helpers
    open Page
    open Loads


    /// Whether the request can change anything on the page.
    let changes request page =
        match request, page with
        | Request.Patient, _
        | Request.PlanBehind, _
        | Request.Session, _
        | Request.Signature, _
        | Request.Load Load.Settings, _
        | Request.Load Load.Localization, _ -> true
        // The cell field of the Order Plan is in a popper that does not cover the page, so the page waits for
        // the count. The order dialog covers the Prescribe page, and the other fields of the Nutrition page
        // wait for the count themselves.
        | Request.Counting, Page.OrderPlan -> true
        | Request.Counting, _ -> false
        | Request.Workbench, (Page.Prescribe | Page.LifeSupport | Page.ContinuousMeds)
        | Request.Workbench, (Page.Formulary | Page.Parenteralia)
        // A plan request does not disable the Nutrition page: only the prescribed slot waits for it.
        | Request.Plan, (Page.OrderPlan | Page.Interactions) -> true
        | Request.Slots, Page.Nutrition -> true
        // The Settings page waits for the requests a reload starts: the workbench request, or the
        // formulary and parenteralia loads when there is no patient.
        | Request.Workbench, Page.Settings
        | Request.Load(Load.Formulary | Load.Parenteralia), Page.Settings -> true
        | Request.Load Load.EmergencyList, Page.LifeSupport
        | Request.Load Load.ContinuousList, Page.ContinuousMeds
        | Request.Load Load.Formulary, Page.Formulary
        | Request.Load Load.Parenteralia, Page.Parenteralia
        | Request.Load Load.Interactions, Page.Interactions
        | Request.Load Load.DrugNames, Page.Interactions
        | Request.Load(Load.LogFiles | Load.LogAnalysis | Load.ResourceFiles | Load.Reload), Page.Settings -> true
        | _ -> false


    /// Whether a pending request disables the menu, the title bar and the patient panel. Every request
    /// does, except the medication names, the three totals loads and the two list loads, which start without a user
    /// action.
    let any out =
        out
        |> List.exists (fun request ->
            match request with
            | Request.Load Load.DrugNames
            | Request.Load Load.Totals
            | Request.Load Load.WorkbenchTotals
            | Request.Load Load.PartTotals
            | Request.Load Load.EmergencyList
            | Request.Load Load.ContinuousList -> false
            | _ -> true
        )


    /// Whether a pending request other than a count of step clicks disables the menu, the title bar and the patient
    /// panel.
    let anyButCount out =
        out |> List.filter (fun request -> request <> Request.Counting) |> any


    /// Whether the page is disabled because a pending request can change it.
    let page p out = out |> List.exists (fun request -> changes request p)


    /// Whether the page shows the busy layer: while a request other than a slot request disables the page.
    /// A slot request shows the busy layer over its own slot.
    let busyLayer p out =
        out
        |> List.exists (fun request -> request <> Request.Slots && changes request p)


    /// Whether the summary of a section shows the busy layer: while the section is closed and one of its slots
    /// loads. A slot in a closed section cannot show its own busy layer.
    let summaryBusyLayer isOpen slotsLoading = not isOpen && slotsLoading |> List.contains true


    /// Whether the prescribe of the completed nutrition orders waits: while a request that disables the Nutrition page
    /// or a plan request is pending. The prescribe sits outside the disabled page, and a pending slot request would
    /// leave the slot with the values from before that request. The view waits for a count of step clicks itself.
    let prescribeCompletedWaits out =
        out |> page Page.Page.Nutrition || out |> List.contains Request.Plan
