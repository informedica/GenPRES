module Informedica.GenPRES.Client.Core.Tests.MachinePolicies.BusyTests

open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.MachinePolicies
open Informedica.GenPRES.Client.Core.Tests.StateMachines
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Api
open Loads
open SessionMachine
open SigningMachine
open OrderPlanMachine
open OrderContextMachine
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures
open OrderPlanFixtures

module Lanes = Informedica.GenPRES.Client.Core.Lanes


let allPages =
    [
        Page.Page.LifeSupport
        Page.Page.ContinuousMeds
        Page.Page.Prescribe
        Page.Page.Nutrition
        Page.Page.OrderPlan
        Page.Page.Formulary
        Page.Page.Parenteralia
        Page.Page.Interactions
        Page.Page.Settings
        Page.Page.Help
    ]


let allLoads =
    [
        Load.Settings
        Load.Localization
        Load.EmergencyList
        Load.ContinuousList
        Load.Formulary
        Load.Parenteralia
        Load.Interactions
        Load.DrugNames
        Load.Totals
        Load.WorkbenchTotals
        Load.PartTotals
        Load.LogFiles
        Load.LogAnalysis
        Load.ResourceFiles
        Load.Reload
    ]


/// The pages a request disables, in the order of allPages.
let disabled request =
    allPages |> List.filter (fun p -> [ request ] |> BusyPolicy.page p)


/// Nothing out in any lane: the lanes each test changes one lane of.
let idleLanes = { Lanes.initial (Some draft) with OrderPlan = shown }


/// Nothing out in any lane but the loads.
let idle loads = Lanes.out false idleLanes loads


[<Tests>]
let tests =
    testList
        "Busy"
        [
            test "nothing out: nothing is busy" {
                let out = idle []

                out |> Expect.isEmpty "no request"
                out |> BusyPolicy.any |> Expect.isFalse "the menu is free"

                for p in allPages do
                    out |> BusyPolicy.page p |> Expect.isFalse $"%A{p} is free"
            }

            test "each lane with a request out is a request" {
                let workbench = OrderContextState.opening patient "w-1"
                let plan = recalculating one None "p-1" (OrderPlanCommand.FilterRows([||], one))
                let signing = SigningState.requesting one None "s-1"

                Lanes.out false { idleLanes with Patient = patientChanging } []
                |> Expect.equal "the patient" [ Request.Patient ]

                Lanes.out false { idleLanes with OrderContext = workbench } []
                |> Expect.equal "the workbench" [ Request.Workbench ]

                Lanes.out false { idleLanes with OrderPlan = plan } []
                |> Expect.equal "the plan" [ Request.Plan ]

                Lanes.out false { idleLanes with Session = SessionState.resuming } []
                |> Expect.equal "the Session" [ Request.Session ]

                Lanes.out false { idleLanes with Signing = signing } []
                |> Expect.equal "the signature" [ Request.Signature ]

                let refreshing =
                    SessionState.opened SessionMachineTests.full None
                    |> SessionState.transition SessionMsg.RefreshPatient
                    |> fst

                Lanes.out false { idleLanes with Session = refreshing } []
                |> Expect.equal "a refresh" [ Request.Session ]
            }

            test "a signature is a request in each of its phases, and disables every page" {
                let noticed =
                    SigningState.noticed
                        SigningFixtures.plan
                        {
                            PatientData = None
                            Token = "d-1"
                        }

                for name, signing in
                    [
                        "requesting", SigningFixtures.requesting
                        "noticed", noticed
                        "challenged", SigningFixtures.challenged
                        "submitting", SigningFixtures.submitting
                    ] do
                    let out = Lanes.out false { idleLanes with Signing = signing } []

                    out |> Expect.equal name [ Request.Signature ]
                    out |> BusyPolicy.any |> Expect.isTrue $"%s{name}: the menu waits"

                    for p in allPages do
                        out |> BusyPolicy.page p |> Expect.isTrue $"%s{name}: %A{p}"
            }

            test "a send to the pharmacy is a request only while the dialog is open, and disables no page" {
                let out pharmacy = Lanes.out false { idleLanes with Pharmacy = pharmacy } []

                out PharmacyFixtures.sending |> Expect.equal "the send" [ Request.PharmacySend ]
                Request.PharmacySend |> disabled |> Expect.isEmpty "every page is free"

                for state in
                    PharmacyMachine.PharmacyState.Closed
                    :: PharmacyMachine.PharmacyState.SendingAfterSessionEnd "r-1"
                    :: PharmacyFixtures.idleStates do
                    out state |> Expect.isEmpty $"no request: %A{state}"
            }

            test "a workbench or a plan request disables the page that would send the next command or change" {
                let workbench =
                    Lanes.out false { idleLanes with OrderContext = OrderContextState.opening patient "w-1" } []

                workbench
                |> BusyPolicy.page Page.Page.Prescribe
                |> Expect.isTrue "the Prescribe page"

                let plan =
                    Lanes.out
                        false
                        { idleLanes with
                            OrderPlan = recalculating one None "p-1" (OrderPlanCommand.FilterRows([||], one))
                        }
                        []

                plan
                |> BusyPolicy.page Page.Page.OrderPlan
                |> Expect.isTrue "the OrderPlan page"
                plan
                |> BusyPolicy.page Page.Page.Nutrition
                |> Expect.isFalse "the Nutrition page, whose other slots go on"
            }

            test "a patient change disables the pages of both order machines" {
                let out = Lanes.out false { idleLanes with Patient = patientChanging } []

                for p in [ Page.Page.Prescribe; Page.Page.OrderPlan; Page.Page.Nutrition ] do
                    out |> BusyPolicy.page p |> Expect.isTrue $"%A{p}"
            }

            test "a field counting step clicks disables only the Order Plan page" {
                let out = Lanes.out true idleLanes []

                out |> Expect.equal "the count" [ Request.Counting ]
                out |> BusyPolicy.any |> Expect.isTrue "the menu and the title bar wait"

                for p in allPages do
                    out |> BusyPolicy.page p |> Expect.equal $"%A{p}" (p = Page.Page.OrderPlan)
            }

            test "anyButCount is false when nothing is pending and for a count alone" {
                [] |> BusyPolicy.anyButCount |> Expect.isFalse "nothing pending"
                [ Request.Counting ] |> BusyPolicy.anyButCount |> Expect.isFalse "a count alone"
            }

            test "anyButCount is true for a plan request, alone or with a count" {
                [ Request.Plan ] |> BusyPolicy.anyButCount |> Expect.isTrue "a plan request"

                [ Request.Counting; Request.Plan ]
                |> BusyPolicy.anyButCount
                |> Expect.isTrue "a count with a plan request"
            }

            test "anyButCount is false for a count with the totals load, which does not disable the menu" {
                [ Request.Counting; Request.Load Load.Totals ]
                |> BusyPolicy.anyButCount
                |> Expect.isFalse "a count with the totals load"
            }

            test "the prescribe of the completed orders waits for a slot, a plan request or a patient change" {
                for request in [ Request.Slots; Request.Plan; Request.Patient ] do
                    [ request ]
                    |> BusyPolicy.prescribeCompletedWaits
                    |> Expect.isTrue $"%A{request}"
            }

            test "a count alone does not make the prescribe of the completed orders wait" {
                [ Request.Counting ]
                |> BusyPolicy.prescribeCompletedWaits
                |> Expect.isFalse "a count alone"
            }

            test "a count with a plan request makes the prescribe of the completed orders wait" {
                [ Request.Counting; Request.Plan ]
                |> BusyPolicy.prescribeCompletedWaits
                |> Expect.isTrue "a count with a plan request"
            }

            test "the prescribe of the completed orders does not wait for the totals or a list" {
                for load in [ Load.Totals; Load.PartTotals; Load.EmergencyList; Load.Formulary ] do
                    [ Request.Load load ]
                    |> BusyPolicy.prescribeCompletedWaits
                    |> Expect.isFalse $"%A{load}"

                [] |> BusyPolicy.prescribeCompletedWaits |> Expect.isFalse "nothing out"
            }

            test "every load out is a request" {
                for load in allLoads do
                    idle [ load ] |> Expect.equal $"%A{load}" [ Request.Load load ]
            }

            test "every request holds the menu, the drug names, the totals and the two list loads excepted" {
                let requests =
                    [
                        Request.Patient
                        Request.Workbench
                        Request.Plan
                        Request.Session
                        Request.Signature
                        Request.PharmacySend
                        Request.Counting
                    ]
                    @ (allLoads |> List.map Request.Load)

                for request in requests do
                    [ request ]
                    |> BusyPolicy.any
                    |> Expect.equal
                        $"%A{request}"
                        (request <> Request.Load Load.DrugNames
                         && request <> Request.Load Load.Totals
                         && request <> Request.Load Load.WorkbenchTotals
                         && request <> Request.Load Load.PartTotals
                         && request <> Request.Load Load.EmergencyList
                         && request <> Request.Load Load.ContinuousList)
            }

            test "the patient, the Session, the signature, the settings and the localization disable every page" {
                for request in
                    [
                        Request.Patient
                        Request.Session
                        Request.Signature
                        Request.Load Load.Settings
                        Request.Load Load.Localization
                    ] do
                    request |> disabled |> Expect.equal $"%A{request}" allPages
            }

            test "a workbench request disables the pages that show the workbench, and Settings for a reload" {
                Request.Workbench
                |> disabled
                |> Expect.equal
                    "workbench pages"
                    [
                        Page.Page.LifeSupport
                        Page.Page.ContinuousMeds
                        Page.Page.Prescribe
                        Page.Page.Formulary
                        Page.Page.Parenteralia
                        Page.Page.Settings
                    ]
            }

            test "a plan request disables the pages that show the plan, not the nutrition page" {
                Request.Plan
                |> disabled
                |> Expect.equal "plan pages" [ Page.Page.OrderPlan; Page.Page.Interactions ]
            }

            test "a page's own load disables that page; the formulary and parenteralia loads Settings as well" {
                [
                    Load.EmergencyList, [ Page.Page.LifeSupport ]
                    Load.ContinuousList, [ Page.Page.ContinuousMeds ]
                    Load.Formulary, [ Page.Page.Formulary; Page.Page.Settings ]
                    Load.Parenteralia, [ Page.Page.Parenteralia; Page.Page.Settings ]
                    Load.Interactions, [ Page.Page.Interactions ]
                    Load.DrugNames, [ Page.Page.Interactions ]
                    Load.Totals, []
                    Load.WorkbenchTotals, []
                    Load.PartTotals, []
                    Load.LogFiles, [ Page.Page.Settings ]
                    Load.LogAnalysis, [ Page.Page.Settings ]
                    Load.ResourceFiles, [ Page.Page.Settings ]
                    Load.Reload, [ Page.Page.Settings ]
                ]
                |> List.iter (fun (load, pages) -> Request.Load load |> disabled |> Expect.equal $"%A{load}" pages)
            }

            test "the drug names disable the Page.Page.Interactions page and hold nothing else" {
                let out = idle [ Load.DrugNames ]

                out |> BusyPolicy.any |> Expect.isFalse "the menu is free"

                for p in allPages do
                    out |> BusyPolicy.page p |> Expect.equal $"%A{p}" (p = Page.Page.Interactions)
            }

            testList
                "busy layer"
                [
                    test "nothing out: no page shows the busy layer" {
                        for p in allPages do
                            [] |> BusyPolicy.busyLayer p |> Expect.isFalse $"%A{p} shows no busy layer"
                    }

                    test "a slot request disables the Nutrition page without its busy layer" {
                        let out = [ Request.Slots ]

                        out
                        |> BusyPolicy.page Page.Page.Nutrition
                        |> Expect.isTrue "the Nutrition page is disabled"

                        out
                        |> BusyPolicy.busyLayer Page.Page.Nutrition
                        |> Expect.isFalse "the Nutrition page shows no busy layer"
                    }

                    test "a slot request and a patient request: the Nutrition page shows the busy layer" {
                        [ Request.Slots; Request.Patient ]
                        |> BusyPolicy.busyLayer Page.Page.Nutrition
                        |> Expect.isTrue "the patient request shows the busy layer"
                    }

                    test "a workbench request: the Prescribe page shows the busy layer" {
                        [ Request.Workbench ]
                        |> BusyPolicy.busyLayer Page.Page.Prescribe
                        |> Expect.isTrue "the Prescribe page shows the busy layer"
                    }

                    test "a request that does not disable a page shows no busy layer on that page" {
                        [ Request.Workbench ]
                        |> BusyPolicy.busyLayer Page.Page.Nutrition
                        |> Expect.isFalse "the Nutrition page shows no busy layer"
                    }

                    test "without a slot request the busy layer shows exactly when the page is disabled" {
                        let requests =
                            [
                                Request.Counting
                                Request.Patient
                                Request.Workbench
                                Request.Plan
                                Request.PlanBehind
                                Request.Session
                                Request.Signature
                                Request.Load Load.Settings
                                Request.Load Load.Formulary
                                Request.Load Load.Totals
                            ]

                        for request in requests do
                            for p in allPages do
                                [ request ]
                                |> BusyPolicy.busyLayer p
                                |> Expect.equal $"%A{request} on %A{p}" ([ request ] |> BusyPolicy.page p)
                    }

                    test "a closed section with a slot loading shows the busy layer over its summary" {
                        [ false; true ]
                        |> BusyPolicy.summaryBusyLayer false
                        |> Expect.isTrue "the summary shows the busy layer"
                    }

                    test "a closed section without a slot loading shows no busy layer over its summary" {
                        [ false; false ]
                        |> BusyPolicy.summaryBusyLayer false
                        |> Expect.isFalse "the summary shows no busy layer"
                    }

                    test "an open section with a slot loading leaves the busy layer to the slot" {
                        [ true ]
                        |> BusyPolicy.summaryBusyLayer true
                        |> Expect.isFalse "the summary shows no busy layer"
                    }

                    test "a closed section without slots shows no busy layer over its summary" {
                        []
                        |> BusyPolicy.summaryBusyLayer false
                        |> Expect.isFalse "the summary shows no busy layer"
                    }
                ]
        ]
