/// The client as one transition: use cases played through it, as the lanes' tests play theirs.
module Informedica.GenPRES.Client.Core.Tests.ClientTests

open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.MachinePolicies
open Informedica.GenPRES.Client.Core.Tests.StateMachines
open Informedica.GenPRES.Client.Core.Tests.MachinePolicies
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Shared.Api
open Informedica.GenPRES.Client.Core.Lanes
open PatientMachine
open SessionMachine
open SigningMachine
open OrderPlanMachine
open OrderContextMachine
open LoaderMachine
open AdminMachine
open ShellMachine
open CarryOverMachine
open PharmacyMachine
open NutritionPartPolicy
open Informedica.GenPRES.Client.Core.Client
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures

module Lanes = Informedica.GenPRES.Client.Core.Lanes
module Client = Informedica.GenPRES.Client.Core.Client
module CompletedOrderPolicyTests = Informedica.GenPRES.Client.Core.Tests.Policies.CompletedOrderPolicyTests
module PharmacyLane = Informedica.GenPRES.Client.Core.Tests.LanesTests.PharmacyLaneFixtures
module PreparationGate = Informedica.GenPRES.Client.Core.Tests.LanesTests.PreparationGateFixtures


/// Messages played one after another over the state, with fresh request ids; the state, the effects
/// and the steps of the last.
let play msgs state =
    let newId = LanesTests.counter ()
    msgs
    |> List.fold (fun (state, _, _) msg -> state |> transition newId msg) (state, [], [])


/// The state after a page load of this url.
let loaded url = initial url |> pageLoad (LanesTests.counter ()) [ "p" ] url


let stateOf (state, _, _) = state


/// The state after the Formulary page was chosen: the formulary load is pending.
let formularyLoading () =
    initial Url.none |> play [ ClientMsg.PageChosen Page.Page.Formulary ] |> stateOf


let answered reply =
    Ok
        {
            Response = reply
            Notice = None
        }


let landed landing = ClientMsg.Loader(LoaderMsg.Landed landing)


/// Every load the page load asks for, landed.
let everyLoad =
    [
        landed (Landing.Settings(Ok(ShellMachineTests.settings Informedica.GenPRES.Shared.Localization.Dutch)))
        landed (Landing.Localization(Ok [||]))
        landed (Landing.Formulary(None, answered Formulary.empty))
        landed (Landing.Parenteralia(None, answered Parenteralia.empty))
    ]


let hasStep check (_, _, steps) = steps |> List.exists check


let hasEffect check (_, effects, _) = effects |> List.exists check


let seededFrom source =
    hasStep (
        function
        | ClientStep.Lanes(LanesStep.Workbench(OrderContextMsg.SeedFilter(seed, _), _, _)) -> seed.Source = source
        | _ -> false
    )


/// A Session open for a patient the EHR identified, with a plan that has a new order.
let unsignedState =
    { initial Url.none with
        Lanes =
            { Lanes.initial (Some draft) with
                Session = SessionState.opened SessionPatientPolicyTests.identified None
                OrderPlan = OrderPlanState.settled patient one None |> OrderPlanState.withOpened [||]
            }
    }


[<Tests>]
let tests =
    testList
        "Client"
        [
            test "a draft with only a weight is the current patient, so the summary shows it" {
                let weightOnly =
                    { PatientData.empty with Weight = { PatientData.empty.Weight with Measured = Some 12000<gram> } }

                let state, _, _ = loaded { Url.none with Patient = Some weightOnly }

                state |> Client.currentPatient |> Expect.equal "the draft" (Some weightOnly)
            }

            test "the current patient is the draft until the server answers, then the patient it answered" {
                let state, effects, _ = loaded { Url.none with Patient = Some draft }

                let request =
                    effects
                    |> List.pick (
                        function
                        | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(_, r))) -> Some r
                        | _ -> None
                    )

                let answer =
                    { draft with
                        Weight =
                            { draft.Weight with
                                EstimatedP3 = Some 25000<gram>
                                Estimated = Some 32000<gram>
                                EstimatedP97 = Some 45000<gram>
                            }
                    }

                let answeredState =
                    state
                    |> play [ ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Answered(request, Ok answer))) ]
                    |> stateOf

                (state |> Client.currentPatient, answeredState |> Client.currentPatient)
                |> Expect.equal "the draft, then the answer with its estimate" (Some draft, Some answer)
            }

            testList
                "the page load"
                [
                    test "a url patient leaves the Session, is sent, and the loads are asked for" {
                        let result = loaded { Url.none with Patient = Some draft }

                        result
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(p, _))) -> p = draft
                            | _ -> false
                        )
                        |> Expect.isTrue "the patient sent"

                        result
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Session SessionEffect.CallResume) -> true
                            | _ -> false
                        )
                        |> Expect.isFalse "no resume"

                        result
                        |> hasEffect ((=) (ClientEffect.Loader LoaderEffect.FetchSettings))
                        |> Expect.isTrue "the settings asked for"
                    }

                    test "without a patient the Session is resumed" {
                        loaded Url.none
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Session SessionEffect.CallResume) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "resumed"
                    }

                    test "the start-up ends once the Session, every load and the patient options have answered" {
                        let loads =
                            loaded Url.none
                            |> stateOf
                            |> play (
                                ClientMsg.Lanes(LanesMsg.Session(SessionMsg.Resumed(Ok ResumeResult.NotFound)))
                                :: everyLoad
                            )

                        // without patient data the patient panel asks for the options
                        let request =
                            (stateOf loads).Lanes.Patient
                            |> PatientState.inFlightRequest
                            |> Option.defaultWith (fun () -> failtest "no request for the options")

                        let state =
                            loads
                            |> stateOf
                            |> play
                                [
                                    ClientMsg.Lanes(
                                        LanesMsg.Patient(
                                            PatientMsg.Answered(
                                                request,
                                                Ok Informedica.GenPRES.Shared.Models.PatientData.empty
                                            )
                                        )
                                    )
                                ]

                        state
                        |> hasStep (
                            function
                            | ClientStep.Shell(ShellMsg.StartupEnded, _, _) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "ended at the last landing"

                        (stateOf state |> startup, (stateOf state).Shell.Language.Current)
                        |> Expect.equal
                            "started, the settings' language"
                            (StartupPolicy.Startup.Started, Informedica.GenPRES.Shared.Localization.Dutch)
                    }
                ]

            testList
                "the pages and the workbench"
                [
                    test "a formulary change seeds the workbench, and the workbench's answer syncs the page" {
                        let state =
                            { initial Url.none with
                                Lanes =
                                    { Lanes.initial (Some draft) with
                                        OrderContext =
                                            OrderContextState.evaluated
                                                patient
                                                (OrderContextState.emptyMedication patient)
                                    }
                            }
                            |> play
                                [
                                    ClientMsg.Loader(LoaderMsg.PatientSet(Some patient))
                                    landed (
                                        Landing.Formulary(
                                            None,
                                            answered { Formulary.empty with PatientData = Some patient }
                                        )
                                    )
                                    landed (
                                        Landing.Parenteralia(
                                            None,
                                            answered { Parenteralia.empty with PatientData = Some patient }
                                        )
                                    )
                                ]
                            |> stateOf

                        let form = { Formulary.empty with Generic = Some "paracetamol" }

                        state
                        |> play [ ClientMsg.Loader(LoaderMsg.FormularyChanged form) ]
                        |> fun seeded ->
                            seeded |> seededFrom SeedSource.Formulary |> Expect.isTrue "seeded"

                            // the workbench answers the seed with its filter, which the formulary page follows
                            let _, effects, _ = seeded

                            let request =
                                effects
                                |> List.pick (
                                    function
                                    | ClientEffect.Lanes(LanesEffect.Workbench(OrderContextEffect.CallContext(_, r))) ->
                                        Some r
                                    | _ -> None
                                )

                            let ctx =
                                { OrderContextState.emptyMedication patient with
                                    Filter =
                                        { OrderContext.empty.Filter with
                                            Generic = Some "paracetamol"
                                            Indication = Some "pijn"
                                        }
                                }

                            stateOf seeded
                            |> play
                                [
                                    landed (
                                        Landing.Formulary(
                                            None,
                                            answered { Formulary.empty with PatientData = Some patient }
                                        )
                                    )
                                    ClientMsg.Lanes(
                                        LanesMsg.Workbench(
                                            OrderContextMsg.Answered(
                                                request,
                                                Ok(OrderContextResponse.Evaluated(ctx, [||]))
                                            )
                                        )
                                    )
                                ]
                            |> hasEffect (
                                function
                                | ClientEffect.Loader(LoaderEffect.FetchFormulary f) -> f.Indication = Some "pijn"
                                | _ -> false
                            )
                            |> Expect.isTrue "the page asked for the workbench's filter"
                    }

                    test "a reload without a patient asks for both pages" {
                        initial Url.none
                        |> play
                            [
                                ClientMsg.Admin(AdminMsg.Landed(Landing.Reload(Ok AdminResponse.ResourcesReloaded)))
                            ]
                        |> fun (_, effects, _) ->
                            effects
                            |> List.choose (
                                function
                                | ClientEffect.Loader(LoaderEffect.FetchFormulary _) -> Some "formulary"
                                | ClientEffect.Loader(LoaderEffect.FetchParenteralia _) -> Some "parenteralia"
                                | _ -> None
                            )
                        |> Expect.equal "both pages" [ "formulary"; "parenteralia" ]
                    }

                    test "a reload with a patient seeds the workbench again" {
                        initial Url.none
                        |> play
                            [
                                ClientMsg.Loader(LoaderMsg.PatientSet(Some patient))
                                ClientMsg.Admin(AdminMsg.Landed(Landing.Reload(Ok AdminResponse.ResourcesReloaded)))
                            ]
                        |> seededFrom SeedSource.Reload
                        |> Expect.isTrue "seeded again"
                    }
                ]

            testList
                "a page switch"
                [
                    test "is made when no request is pending" {
                        let state = initial Url.none

                        state |> busyAny |> Expect.isFalse "no request is pending"

                        (state |> play [ ClientMsg.PageChosen Page.Page.Formulary ] |> stateOf).Shell.Page
                        |> Expect.equal "shown" Page.Page.Formulary
                    }

                    test "starts a request for the Formulary page" {
                        formularyLoading () |> busyAny |> Expect.isTrue "pending"
                    }

                    test "is refused while a request is pending" {
                        (formularyLoading () |> play [ ClientMsg.PageChosen Page.Page.Help ] |> stateOf).Shell.Page
                        |> Expect.equal "not switched" Page.Page.Formulary
                    }

                    test "that is refused is recorded as dropped" {
                        let chosen = ClientMsg.PageChosen Page.Page.Help
                        let _, _, steps = formularyLoading () |> play [ chosen ]

                        steps |> Expect.equal "dropped" [ ClientStep.Dropped chosen ]
                    }

                    test "that does not come from the menu is made while a request is pending" {
                        let state = formularyLoading ()
                        let moved = ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.OrderPlan)

                        state |> busyAny |> Expect.isTrue "a request is pending"

                        (state |> play [ moved ] |> stateOf).Shell.Page
                        |> Expect.equal "moved" Page.Page.OrderPlan
                    }
                ]

            testList
                "the url"
                [
                    test "a url patient over a launched Session is asked about, and yes starts over on it" {
                        let launched =
                            { initial Url.none with
                                Lanes =
                                    { Lanes.initial None with
                                        Session = SessionState.opened SessionPatientPolicyTests.identified None
                                    }
                            }

                        let url = Url.parse [ "patient"; "?wks=1&dys=3" ]
                        let asked =
                            launched
                            |> play [ ClientMsg.UrlChanged([ "patient"; "?wks=1&dys=3" ], url) ]
                            |> stateOf

                        UrlPolicy.UrlState.asked asked.Shell.Url
                        |> Expect.equal "asked" (Some [ "patient"; "?wks=1&dys=3" ])

                        let result = asked |> play [ ClientMsg.Shell ShellMsg.LeftForUrl ]

                        result
                        |> hasStep (
                            function
                            | ClientStep.Lanes(LanesStep.StartedOver _) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "started over"

                        (stateOf result).Shell.Url
                        |> Expect.equal "shown" (UrlPolicy.UrlState.Shown [ "patient"; "?wks=1&dys=3" ])
                    }

                    test "yes without a question changes nothing" {
                        let state = initial Url.none

                        let after, effects, _ = state |> play [ ClientMsg.Shell ShellMsg.LeftForUrl ]

                        (after, effects) |> Expect.equal "unchanged" (state, [])
                    }
                ]

            testList
                "a failure the server tells"
                [
                    let told effect =
                        initial Url.none
                        |> Client.route (LanesTests.counter ()) (ClientEffect.Lanes effect)

                    let alerted alert = [ ClientMsg.Shell(ShellMsg.AlertRaised alert) ]

                    test "a patient change tells the first error the server gave" {
                        told (LanesEffect.Patient(PatientEffect.TellError [| "a"; "b" |]))
                        |> Expect.equal "the first" (alerted (Alert.Alert.PatientChangeFailed(Some "a")))
                    }

                    test "a patient change tells no error text when the server gave none" {
                        told (LanesEffect.Patient(PatientEffect.TellError [||]))
                        |> Expect.equal "none" (alerted (Alert.Alert.PatientChangeFailed None))
                    }

                    test "the workbench tells the first error the server gave" {
                        told (LanesEffect.Workbench(OrderContextEffect.TellError [| "a"; "b" |]))
                        |> Expect.equal "the first" (alerted (Alert.Alert.WorkbenchFailed(Some "a")))
                    }

                    test "the workbench tells no error text when the server gave none" {
                        told (LanesEffect.Workbench(OrderContextEffect.TellError [||]))
                        |> Expect.equal "none" (alerted (Alert.Alert.WorkbenchFailed None))
                    }
                ]

            testList
                "the error banner"
                [
                    test "a failed formulary load raises the banner, and its next landing clears it" {
                        let failed =
                            initial Url.none
                            |> play
                                [
                                    ClientMsg.Loader(LoaderMsg.Start Loads.Load.Formulary)
                                    landed (Landing.Formulary(None, Error [| "down" |]))
                                ]
                            |> stateOf

                        failed.Shell.ServerError |> Expect.isSome "raised"

                        let cleared =
                            failed
                            |> play
                                [
                                    ClientMsg.Loader(LoaderMsg.Start Loads.Load.Formulary)
                                    landed (Landing.Formulary(None, answered Formulary.empty))
                                ]
                            |> stateOf

                        cleared.Shell.ServerError |> Expect.isNone "cleared"
                    }

                    test "the plan's answer clears the banner its failure raised" {
                        let sent = OrderPlanCommand.FilterRows(one.Filtered, one)

                        let state =
                            { initial Url.none with
                                Lanes =
                                    { Lanes.initial (Some draft) with
                                        OrderPlan = OrderPlanState.changing patient one None sent "r-1"
                                    }
                            }
                            |> play
                                [
                                    ClientMsg.Shell(
                                        ShellMsg.ServerErrorRaised(
                                            ServerErrorPolicy.ErrorSource.OrderPlan,
                                            [| "down" |]
                                        )
                                    )
                                    ClientMsg.Lanes(LanesMsg.Plan(OrderPlanMsg.Answered("r-1", Ok one)))
                                ]
                            |> stateOf

                        state.Shell.ServerError |> Expect.isNone "cleared"
                    }
                ]

            testList
                "the admin"
                [
                    test "a logout leaves the settings page" {
                        let state =
                            { initial Url.none with Admin = { AdminState.initial with IsAuthenticated = true } }
                            |> play [ ClientMsg.PageChosen Page.Page.Settings ]
                            |> stateOf

                        state.Shell.Page |> Expect.equal "shown" Page.Page.Settings

                        (state |> play [ ClientMsg.Admin AdminMsg.Logout ] |> stateOf).Shell.Page
                        |> Expect.equal "left" Page.Page.LifeSupport
                    }

                    test "the settings page is refused to a user not logged in" {
                        (initial Url.none |> play [ ClientMsg.PageChosen Page.Page.Settings ] |> stateOf).Shell.Page
                        |> Expect.equal "refused" Page.Page.LifeSupport
                    }
                ]

            testList
                "what the page reads"
                [
                    testList
                        "the disclaimer shows for anonymous use only"
                        [
                            for name, session, expected in
                                [
                                    "anonymous", SessionState.anonymous, true
                                    "resuming", SessionState.resuming, false
                                    "launched", SessionState.opened SessionPatientPolicyTests.identified None, false
                                    "refused", SessionState.refused LaunchRefusal.NoBrowserIdentity, false
                                ] do
                                test name {
                                    let state = initial Url.none

                                    { state with Lanes = { state.Lanes with Session = session } }
                                    |> showDisclaimer
                                    |> Expect.equal "shown" expected
                                }
                        ]

                    test "the disclaimer accepted no longer shows" {
                        initial Url.none
                        |> play [ ClientMsg.Shell ShellMsg.DisclaimerAccepted ]
                        |> stateOf
                        |> showDisclaimer
                        |> Expect.isFalse "accepted"
                    }

                    testList
                        "the url question asks for a launch when its url carries one"
                        [
                            for name, url, expected in
                                [
                                    "a launch", Some [ "session"; "?launch=abc" ], true
                                    "a patient", Some [ "patient"; "?wks=1&dys=3" ], false
                                    "no question", None, false
                                ] do
                                test name {
                                    let state = initial Url.none

                                    let shown = UrlPolicy.UrlState.Shown []

                                    let asked =
                                        match url with
                                        | Some sl -> shown |> UrlPolicy.UrlState.ask sl (Url.parse sl)
                                        | None -> shown

                                    { state with Shell = { state.Shell with Url = asked } }
                                    |> asksLaunch
                                    |> Expect.equal "asks for a launch" expected
                                }
                        ]
                ]

            testList
                "close session"
                [
                    test "without unsigned work, Close session closes at once" {
                        initial Url.none
                        |> Client.closeSession
                        |> Expect.equal "close" SessionMsg.CloseSession
                    }

                    test "with unsigned work, Close session asks" {
                        let changed =
                            { initial Url.none with
                                Lanes =
                                    { Lanes.initial (Some draft) with
                                        Session = SessionState.opened SessionMachineTests.full None
                                        OrderPlan =
                                            OrderPlanState.settled patient one None
                                            |> OrderPlanState.withWork PlanWorkPolicy.PlanWork.Changed
                                    }
                            }

                        changed |> Client.unsignedWork |> Expect.isTrue "the fixture has unsigned work"
                        changed |> Client.closeSession |> Expect.equal "ask" SessionMsg.AskClose
                    }
                ]

            testList
                "the patient and the signature"
                [
                    test "a panel edit with an unsigned order reaches the patient" {
                        unsignedState
                        |> play [ ClientMsg.PanelEdited(PatientDataEdit.SetYears(Some 5), "p-1") ]
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(_, _, "p-1"))) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "sent"
                    }

                    test "a new patient clears everything first, then sends the edit for the data shown" {
                        let _, effects, _ =
                            initial Url.none
                            |> play [ ClientMsg.NewPatient(PatientDataEdit.SetYears(Some 5), "p-1") ]

                        let cleared =
                            effects
                            |> List.findIndex (
                                function
                                | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.SetPatientData None)) -> true
                                | _ -> false
                            )

                        let sent =
                            effects
                            |> List.findIndex (
                                function
                                | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(_, _, "p-1"))) -> true
                                | _ -> false
                            )

                        cleared < sent |> Expect.isTrue "the clear before the call"
                    }

                    test "a new patient clears without a call, then sends only the edit" {
                        let _, effects, _ =
                            initial Url.none
                            |> play [ ClientMsg.NewPatient(PatientDataEdit.SetYears(Some 5), "p-1") ]

                        effects
                        |> List.choose (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(_, request))) ->
                                Some request
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(_, _, request))) ->
                                Some request
                            | _ -> None
                        )
                        |> Expect.equal "the edit only" [ "p-1" ]
                    }

                    test "a new patient withdraws the warnings and asks no page for no patient" {
                        let result =
                            initial Url.none
                            |> play [ ClientMsg.NewPatient(PatientDataEdit.SetYears(Some 5), "p-1") ]

                        result
                        |> hasEffect (
                            function
                            | ClientEffect.Loader LoaderEffect.WithdrawInteractionsFound -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "the warnings of the previous patient go"

                        result
                        |> hasEffect (
                            function
                            | ClientEffect.Loader(LoaderEffect.FetchFormulary _)
                            | ClientEffect.Loader(LoaderEffect.FetchParenteralia _) -> true
                            | _ -> false
                        )
                        |> Expect.isFalse "only the patient goes out"
                    }

                    test "the warning follows the challenge, with the identity of the Session" {
                        let signingWith moved =
                            { unsignedState with
                                Lanes =
                                    { unsignedState.Lanes with
                                        Signing =
                                            SigningState.requesting one None "r-1"
                                            |> SigningState.transition (
                                                SigningMsg.ChallengeAnswered(
                                                    "r-1",
                                                    Ok(SigningResponse.ChallengeIssued("c-1", moved))
                                                )
                                            )
                                            |> fst
                                    }
                            }

                        signingWith true |> Client.ehrMovedOn |> Expect.isTrue "told"
                        signingWith false |> Client.ehrMovedOn |> Expect.isFalse "nothing to tell"
                        unsignedState |> Client.signedFor |> Expect.isSome "the name"
                        initial Url.none |> Client.signedFor |> Expect.isNone "no identity"
                    }

                    test "a new patient is dropped once the patient is identified" {
                        let confirmed = ClientMsg.NewPatient(PatientDataEdit.SetYears(Some 5), "p-1")

                        unsignedState
                        |> play [ confirmed ]
                        |> Expect.equal "the orders stay" (unsignedState, [], [ ClientStep.Dropped confirmed ])
                    }

                    test "the panel asks over the session, the plan and the workbench of the state" {
                        let anonymous =
                            { unsignedState with
                                Lanes = { unsignedState.Lanes with Session = Lanes.initial None |> _.Session }
                            }

                        anonymous |> Client.asksNewPatient |> Expect.isTrue "orders, and no identity"
                        unsignedState |> Client.asksNewPatient |> Expect.isFalse "identified"
                        initial Url.none |> Client.asksNewPatient |> Expect.isFalse "nothing to lose"
                    }

                    test "an anonymous edit with nothing to lose takes the ordinary path" {
                        let state = initial Url.none

                        state |> Client.asksNewPatient |> Expect.isFalse "no question"

                        state
                        |> play [ ClientMsg.PanelEdited(PatientDataEdit.SetYears(Some 5), "p-1") ]
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.SetPatientData None)) -> true
                            | _ -> false
                        )
                        |> Expect.isFalse "nothing is cleared"
                    }

                    test "a panel edit is sent as an edit with the patient data the panel shows" {
                        initial Url.none
                        |> play [ ClientMsg.PanelEdited(PatientDataEdit.SetYears(Some 5), "p-1") ]
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(PatientDataEdit.SetYears(Some 5),
                                                                                            _,
                                                                                            "p-1"))) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "sent"
                    }

                    test "a panel reset clears the patient data and asks with empty patient data for the options" {
                        let _, effects, _ = initial Url.none |> play [ ClientMsg.PanelCleared "p-1" ]

                        effects
                        |> List.exists (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.SetPatientData None)) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "cleared"

                        effects
                        |> List.exists (
                            function
                            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(p, "p-1"))) ->
                                p = Informedica.GenPRES.Shared.Models.PatientData.empty
                            | _ -> false
                        )
                        |> Expect.isTrue "asked"
                    }

                    test "a signature answered is said on the snackbar and told to the plan" {
                        let result =
                            unsignedState
                            |> play
                                [
                                    ClientMsg.Sign(one, "s-1")
                                    ClientMsg.Lanes(LanesMsg.Signing(SigningFixtures.issued "s-1"))
                                    ClientMsg.Lanes(LanesMsg.Signing(SigningMsg.ConfirmPin("1234", "k-1")))
                                    ClientMsg.Lanes(LanesMsg.Signing(SigningFixtures.submitted "k-1"))
                                ]

                        (stateOf result).Shell.Snackbar
                        |> Expect.equal "said" (Some(Alert.Alert.OrderPlanSigned SigningFixtures.signed))

                        result
                        |> hasStep (
                            function
                            | ClientStep.Lanes(LanesStep.Plan(OrderPlanMsg.Signed, _, _)) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "the plan told"
                    }

                    test "a signature takes the plan's differences" {
                        let differences = unsignedState.Lanes.OrderPlan |> OrderPlanState.differences one

                        unsignedState
                        |> play [ ClientMsg.Sign(one, "s-1") ]
                        |> hasStep (
                            function
                            | ClientStep.Lanes(LanesStep.Signing(SigningMsg.Sign(_, d, "s-1"), _, _)) -> d = differences
                            | _ -> false
                        )
                        |> Expect.isTrue "the differences"
                    }

                    test "taking the EHR's data with an unsigned order reads the EHR again and removes nothing" {
                        let notice =
                            {
                                PatientData = Some patient
                                Token = "d-1"
                            }

                        let effects =
                            { unsignedState with
                                Lanes = { unsignedState.Lanes with Signing = SigningState.noticed one notice }
                            }
                            |> play [ ClientMsg.TakeEhrData ]

                        effects
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Session(SessionEffect.CallRefreshPatient _)) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "read again"

                        effects
                        |> hasEffect (
                            function
                            | ClientEffect.Lanes(LanesEffect.Plan(OrderPlanEffect.CallPlan _)) -> true
                            | _ -> false
                        )
                        |> Expect.isFalse "the plan is left alone until the data come back"
                    }
                ]
        ]


/// A real case: a plan with paracetamol, and a feeding slot narrowed to Nutrilon Nenatal 1 that offers the
/// supplement Nutrilon Nenatal BMF pdr, as the LinkRules sheet links it.
module TotalsQueryFixtures =

    let feeding =
        { context "" "Nutrilon Nenatal 1" with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding
            Scenarios = [| scenario "o-feeding" "Nutrilon Nenatal 1" |]
        }

    let bmf =
        { context "" "Nutrilon Nenatal BMF pdr" with
            Category = OrderCategory.Nutrition NutritionCategory.EnteralSupplement
            Scenarios = [| scenario "o-bmf" "Nutrilon Nenatal BMF pdr" |]
        }

    /// A feeding with two orders, not yet narrowed.
    let twoFeedings =
        { feeding with
            Scenarios =
                [|
                    scenario "o-feeding" "Nutrilon Nenatal 1"
                    scenario "o-other" "Nutrilon Nenatal 1"
                |]
        }


    let answeredWith cmd (main: OrderContext) offers =
        OrderContextState.changing patient cmd main main "r-0"
        |> OrderContextState.transition (
            OrderContextMsg.Answered("r-0", Ok(OrderContextResponse.Evaluated(main, offers)))
        )
        |> fst


    /// The feeding slot narrowed, BMF offered and off.
    let feedingSlot = answeredWith (OrderViewCommand.SelectNthOrderScenario 0) feeding [| bmf |]


    /// The client with the plan of paracetamol and the slot s-1.
    let withSlot slot =
        { initial Url.none with
            Lanes =
                { Lanes.initial (Some draft) with
                    OrderPlan = OrderPlanState.settled patient one None
                    Slots = [ ("s-1", slot) ]
                }
        }


    /// The totals queries the step sent: the order ids of each query, none for the empty one.
    let queries msg state =
        let _, _, steps = state |> transition (LanesTests.counter ()) msg

        steps
        |> List.choose (
            function
            | ClientStep.Loader(LoaderMsg.QueryTotals query, _, _) ->
                Some(
                    query
                    |> Option.map (fun q -> q.OrderContexts |> Array.map (fun c -> c.Scenarios[0].Order.Id))
                )
            | _ -> None
        )


open TotalsQueryFixtures


/// The client state with the page shown and the patient from the last server answer.
let withPageAndPatient page patient =
    let state = initial Url.none

    { state with
        Shell = { state.Shell with Page = page }
        Loader = { state.Loader with Patient = patient }
    }


/// The emergency list requests among the effects of a transition.
let listFetches (_, effects, _) =
    effects
    |> List.choose (
        function
        | ClientEffect.Loader(LoaderEffect.FetchEmergencyList(_, pat)) -> Some pat
        | _ -> None
    )


/// The message of a finished resource reload.
let reloaded = ClientMsg.Admin(AdminMsg.Landed(Landing.Reload(Ok AdminResponse.ResourcesReloaded)))


/// A row of the emergency list with an order with a solved preparation, so the row can be checked.
let adrenalineRow =
    { Intervention.emptyIntervention with OrderContext = Some(context "c-1" "adrenaline" |> PreparationGate.solved) }


/// The client on the life support page with the emergency list loaded for the patient with an age. The list
/// has one row.
let emergencyListLoaded () =
    withPageAndPatient Page.Page.LifeSupport None
    |> play
        [
            ClientMsg.Loader(LoaderMsg.PatientSet(Some draft))
            landed (Landing.EmergencyList(1, None, answered [| adrenalineRow |]))
        ]
    |> stateOf


/// The patient with an age of eleven years.
let older = { draft with Age = Some { ten with Age.Years = 11<year> } }


[<Tests>]
let emergencyListTests =
    testList
        "the emergency list"
        [
            test "is calculated for a patient with an age" {
                withPageAndPatient Page.Page.LifeSupport (Some draft)
                |> emergencyListPatient
                |> Expect.equal "the patient" (Some draft)
            }

            test "is calculated for a patient marked as an adult" {
                let adult = { PatientData.empty with AdultMark = AdultMark.MarkableAdult true }

                withPageAndPatient Page.Page.LifeSupport (Some adult)
                |> emergencyListPatient
                |> Expect.equal "the patient" (Some adult)
            }

            test "is calculated for a patient with a measured weight and height" {
                let measured =
                    { PatientData.empty with
                        Weight = { PatientData.empty.Weight with Measured = Some 10000<gram> }
                        Height = { PatientData.empty.Height with Measured = Some 80<cm> }
                    }

                withPageAndPatient Page.Page.LifeSupport (Some measured)
                |> emergencyListPatient
                |> Expect.equal "the patient" (Some measured)
            }

            test "is not calculated for a patient with a weight but without an age and a height" {
                let weighed =
                    { PatientData.empty with Weight = { PatientData.empty.Weight with Measured = Some 10000<gram> } }

                withPageAndPatient Page.Page.LifeSupport (Some weighed)
                |> emergencyListPatient
                |> Expect.isNone "no patient data"
            }

            test "is not calculated for a patient without data" {
                withPageAndPatient Page.Page.LifeSupport (Some PatientData.empty)
                |> emergencyListPatient
                |> Expect.isNone "no patient data"
            }

            test "is not calculated without a patient" {
                withPageAndPatient Page.Page.LifeSupport None
                |> emergencyListPatient
                |> Expect.isNone "no patient data"
            }

            test "a patient answer on the list page requests the list" {
                withPageAndPatient Page.Page.LifeSupport None
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some draft)) ]
                |> listFetches
                |> Expect.equal "requested" [ draft ]
            }

            test "a patient answer on another page requests nothing" {
                withPageAndPatient Page.Page.Prescribe None
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some draft)) ]
                |> listFetches
                |> Expect.isEmpty "nothing"
            }

            test "the same patient answer again requests nothing" {
                emergencyListLoaded ()
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some draft)) ]
                |> listFetches
                |> Expect.isEmpty "nothing"
            }

            test "a patient data update on the list page requests the list" {
                emergencyListLoaded ()
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some older)) ]
                |> listFetches
                |> Expect.equal "requested" [ older ]
            }

            test "patient data that are not enough to calculate with empty the rows" {
                emergencyListLoaded ()
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some PatientData.empty)) ]
                |> stateOf
                |> _.Loader.EmergencyList
                |> Expect.equal "emptied" HasNotStartedYet
            }

            test "a patient data update on another page empties the rows without a request" {
                let state, effects, steps =
                    emergencyListLoaded ()
                    |> play
                        [
                            ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                            ClientMsg.Loader(LoaderMsg.PatientSet(Some older))
                        ]

                state.Loader.EmergencyList |> Expect.equal "emptied" HasNotStartedYet
                (state, effects, steps) |> listFetches |> Expect.isEmpty "nothing requested"
            }

            test "moving to the list page with an empty list requests the list" {
                withPageAndPatient Page.Page.Prescribe (Some draft)
                |> play [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport) ]
                |> listFetches
                |> Expect.equal "requested" [ draft ]
            }

            test "moving to the list page after a patient data update elsewhere requests the list" {
                emergencyListLoaded ()
                |> play
                    [
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some older))
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport)
                    ]
                |> listFetches
                |> Expect.equal "requested" [ older ]
            }

            test "leaving the list page keeps the rows" {
                emergencyListLoaded ()
                |> play [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe) ]
                |> stateOf
                |> _.Loader.EmergencyList
                |> Expect.equal "the rows" (Resolved [| adrenalineRow |])
            }

            test "moving to the list page again for the same patient data requests nothing" {
                emergencyListLoaded ()
                |> play
                    [
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport)
                    ]
                |> listFetches
                |> Expect.isEmpty "nothing"
            }

            test "leaving the list page and coming back keeps the checked rows" {
                emergencyListLoaded ()
                |> play
                    [
                        ClientMsg.Loader(LoaderMsg.CheckEmergencyListRows [| 1 |])
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport)
                    ]
                |> stateOf
                |> _.Loader.EmergencyListChecked
                |> Expect.equal "still checked" [| 1 |]
            }

            test "an answer that lands after leaving the list page is shown" {
                withPageAndPatient Page.Page.LifeSupport None
                |> play
                    [
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some draft))
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        landed (Landing.EmergencyList(1, None, answered [||]))
                    ]
                |> stateOf
                |> _.Loader.EmergencyList
                |> Expect.equal "the rows" (Resolved [||])
            }

            test "a failed request does not request the list again by itself" {
                withPageAndPatient Page.Page.LifeSupport None
                |> play
                    [
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some draft))
                        landed (Landing.EmergencyList(1, None, Error [| "down" |]))
                    ]
                |> listFetches
                |> Expect.isEmpty "nothing"
            }

            test "moving to the list page after a failed request requests the list again" {
                withPageAndPatient Page.Page.LifeSupport None
                |> play
                    [
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some draft))
                        landed (Landing.EmergencyList(1, None, Error [| "down" |]))
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport)
                    ]
                |> listFetches
                |> Expect.equal "requested again" [ draft ]
            }

            test "a resource reload on the list page requests the list again" {
                emergencyListLoaded ()
                |> play [ reloaded ]
                |> listFetches
                |> Expect.equal "requested again" [ draft ]
            }

            test "a resource reload on another page empties the rows without a request" {
                let state, effects, steps =
                    emergencyListLoaded ()
                    |> play [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe); reloaded ]

                state.Loader.EmergencyList |> Expect.equal "emptied" HasNotStartedYet
                (state, effects, steps) |> listFetches |> Expect.isEmpty "nothing requested"
            }

            test "moving to the list page after a resource reload elsewhere requests the list" {
                emergencyListLoaded ()
                |> play
                    [
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        reloaded
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.LifeSupport)
                    ]
                |> listFetches
                |> Expect.equal "requested" [ draft ]
            }
        ]


/// The patient with an age of ten years and the Location UMCU.
let located = { draft with Location = Some "UMCU" }


/// The continuous medication list requests among the effects of a transition.
let continuousFetches (_, effects, _) =
    effects
    |> List.choose (
        function
        | ClientEffect.Loader(LoaderEffect.FetchContinuousList(_, pat)) -> Some pat
        | _ -> None
    )


/// The client on the continuous medication page with the list loaded for the patient with a Location.
let continuousListLoaded () =
    withPageAndPatient Page.Page.ContinuousMeds None
    |> play
        [
            ClientMsg.Loader(LoaderMsg.PatientSet(Some located))
            landed (Landing.ContinuousList(1, None, answered [||]))
        ]
    |> stateOf


[<Tests>]
let continuousListTests =
    testList
        "the continuous medication list"
        [
            test "is calculated for a patient with a Location and an age" {
                withPageAndPatient Page.Page.ContinuousMeds (Some located)
                |> continuousListPatient
                |> Expect.equal "the patient" (Some located)
            }

            test "is not calculated for a patient without a Location" {
                withPageAndPatient Page.Page.ContinuousMeds (Some draft)
                |> continuousListPatient
                |> Expect.isNone "no patient data"
            }

            test "is not calculated for a patient with a Location but without data the server can calculate with" {
                withPageAndPatient Page.Page.ContinuousMeds (Some { PatientData.empty with Location = Some "UMCU" })
                |> continuousListPatient
                |> Expect.isNone "no patient data"
            }

            test "is not calculated without a patient" {
                withPageAndPatient Page.Page.ContinuousMeds None
                |> continuousListPatient
                |> Expect.isNone "no patient data"
            }

            test "a patient answer on the list page requests the list" {
                withPageAndPatient Page.Page.ContinuousMeds None
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some located)) ]
                |> continuousFetches
                |> Expect.equal "requested" [ located ]
            }

            test "a patient answer on another page requests nothing" {
                withPageAndPatient Page.Page.Prescribe None
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some located)) ]
                |> continuousFetches
                |> Expect.isEmpty "nothing"
            }

            test "the same patient answer again requests nothing" {
                continuousListLoaded ()
                |> play [ ClientMsg.Loader(LoaderMsg.PatientSet(Some located)) ]
                |> continuousFetches
                |> Expect.isEmpty "nothing"
            }

            test "a patient data update on another page empties the rows without a request" {
                let state, effects, steps =
                    continuousListLoaded ()
                    |> play
                        [
                            ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                            ClientMsg.Loader(LoaderMsg.PatientSet(Some { located with Age = older.Age }))
                        ]

                state.Loader.ContinuousList |> Expect.equal "emptied" HasNotStartedYet
                (state, effects, steps)
                |> continuousFetches
                |> Expect.isEmpty "nothing requested"
            }

            test "moving to the list page with an empty list requests the list" {
                withPageAndPatient Page.Page.Prescribe (Some located)
                |> play [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.ContinuousMeds) ]
                |> continuousFetches
                |> Expect.equal "requested" [ located ]
            }

            test "moving to the list page again for the same patient data requests nothing" {
                continuousListLoaded ()
                |> play
                    [
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.ContinuousMeds)
                    ]
                |> continuousFetches
                |> Expect.isEmpty "nothing"
            }

            test "moving to the list page after a failed request requests the list again" {
                withPageAndPatient Page.Page.ContinuousMeds None
                |> play
                    [
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some located))
                        landed (Landing.ContinuousList(1, None, Error [| "down" |]))
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe)
                        ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.ContinuousMeds)
                    ]
                |> continuousFetches
                |> Expect.equal "requested again" [ located ]
            }

            test "a resource reload on the list page requests the list again" {
                continuousListLoaded ()
                |> play [ reloaded ]
                |> continuousFetches
                |> Expect.equal "requested again" [ located ]
            }

            test "a resource reload on another page empties the rows without a request" {
                let state, effects, steps =
                    continuousListLoaded ()
                    |> play [ ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe); reloaded ]

                state.Loader.ContinuousList |> Expect.equal "emptied" HasNotStartedYet
                (state, effects, steps)
                |> continuousFetches
                |> Expect.isEmpty "nothing requested"
            }
        ]


[<Tests>]
let emergencyListRowTests =
    testList
        "a row chosen on the emergency list"
        [
            test "moves to the prescribe page and puts the order context of the row in the workbench" {
                let row = { OrderContext.empty with OrderContext.Filter.Generic = Some "adrenaline" }

                let chosen =
                    { initial Url.none with Lanes = Lanes.initial (Some draft) }
                    |> play [ ClientMsg.EmergencyListRowChosen row ]

                chosen
                |> hasStep (
                    function
                    | ClientStep.Shell(ShellMsg.MovedToPage Page.Page.Prescribe, _, _) -> true
                    | _ -> false
                )
                |> Expect.isTrue "moved to the prescribe page"

                chosen
                |> hasStep (
                    function
                    | ClientStep.Lanes(LanesStep.Workbench(OrderContextMsg.Chosen ctx, _, _)) -> ctx = row
                    | _ -> false
                )
                |> Expect.isTrue "the workbench got the order context of the row"
            }
        ]


[<Tests>]
let emergencyListCheckedTests =
    let adrenaline = { OrderContext.empty with OrderContext.Filter.Generic = Some "adrenaline" }
    let atropine = { OrderContext.empty with OrderContext.Filter.Generic = Some "atropine" }

    // A calculated row without an order context, then two medication rows.
    let rows =
        [|
            Intervention.emptyIntervention
            { Intervention.emptyIntervention with OrderContext = Some adrenaline }
            { Intervention.emptyIntervention with OrderContext = Some atropine }
        |]

    let withChecked rows numbers =
        { initial Url.none with
            Loader =
                { LoaderState.initial with
                    EmergencyList = rows
                    EmergencyListChecked = numbers
                }
        }

    testList
        "the checked rows of the emergency list"
        [
            test "give their order contexts; a calculated row gives none" {
                withChecked (Resolved rows) [| 1; 3 |]
                |> emergencyListCheckedContexts
                |> Expect.equal "the atropine context" [| atropine |]
            }

            test "give no contexts without rows" {
                withChecked HasNotStartedYet [| 2 |]
                |> emergencyListCheckedContexts
                |> Expect.isEmpty "none"
            }
        ]


[<Tests>]
let prescribedRowsTests =
    let solved = context "c-1" "adrenaline" |> PreparationGate.solved

    // The client with a row of both lists checked, with or without an order plan to prescribe to.
    let withChecked plan =
        let state = initial Url.none

        { state with
            Lanes = { Lanes.initial (Some draft) with OrderPlan = plan }
            Loader =
                { state.Loader with
                    EmergencyListChecked = [| 1 |]
                    ContinuousListChecked = [| 1 |]
                }
        }

    let checkedRows state =
        state.Loader.EmergencyListChecked, state.Loader.ContinuousListChecked

    testList
        "the checked rows after a prescribe from a list"
        [
            test "are cleared in both lists when the order plan request is sent" {
                withChecked (OrderPlanState.settled patient one None)
                |> play [ ClientMsg.Lanes(LanesMsg.PrescribeContexts([| solved |], "r-1")) ]
                |> stateOf
                |> checkedRows
                |> Expect.equal "cleared" ([||], [||])
            }

            test "stay checked when no order plan request is sent" {
                withChecked OrderPlanState.noPatientData
                |> play [ ClientMsg.Lanes(LanesMsg.PrescribeContexts([| solved |], "r-1")) ]
                |> stateOf
                |> checkedRows
                |> Expect.equal "still checked" ([| 1 |], [| 1 |])
            }
        ]


[<Tests>]
let listUncheckableTests =
    let solved = context "c-1" "adrenaline" |> PreparationGate.solved
    let notSolved = context "c-2" "atropine" |> PreparationGate.notSolved

    // A calculated row without an order context, a row with a solved preparation, and a row without.
    let rows =
        [|
            Intervention.emptyIntervention
            { Intervention.emptyIntervention with OrderContext = Some solved }
            { Intervention.emptyIntervention with OrderContext = Some notSolved }
        |]

    let withRows rows =
        { initial Url.none with
            Loader =
                { LoaderState.initial with
                    EmergencyList = rows
                    ContinuousList = rows
                }
        }

    testList
        "the list rows that cannot be checked"
        [
            test "the emergency list row whose preparation is not solved" {
                withRows (Resolved rows)
                |> Client.emergencyListUncheckable
                |> Expect.equal "row 3" [| 3 |]
            }

            test "the continuous list row whose preparation is not solved" {
                withRows (Resolved rows)
                |> Client.continuousListUncheckable
                |> Expect.equal "row 3" [| 3 |]
            }

            test "none without rows" {
                withRows HasNotStartedYet
                |> Client.emergencyListUncheckable
                |> Expect.isEmpty "none"
            }
        ]


[<Tests>]
let continuousListRowTests =
    let morfine = { OrderContext.empty with OrderContext.Filter.Generic = Some "morfine" }
    let midazolam = { OrderContext.empty with OrderContext.Filter.Generic = Some "midazolam" }

    let rows =
        [|
            { Intervention.emptyIntervention with OrderContext = Some morfine }
            { Intervention.emptyIntervention with OrderContext = Some midazolam }
        |]

    let withChecked rows numbers =
        { initial Url.none with
            Loader =
                { LoaderState.initial with
                    ContinuousList = rows
                    ContinuousListChecked = numbers
                }
        }

    testList
        "the rows of the continuous list"
        [
            test "a chosen row moves to the prescribe page and puts its order context in the workbench" {
                let chosen =
                    { initial Url.none with Lanes = Lanes.initial (Some draft) }
                    |> play [ ClientMsg.ContinuousListRowChosen morfine ]

                chosen
                |> hasStep (
                    function
                    | ClientStep.Shell(ShellMsg.MovedToPage Page.Page.Prescribe, _, _) -> true
                    | _ -> false
                )
                |> Expect.isTrue "moved to the prescribe page"

                chosen
                |> hasStep (
                    function
                    | ClientStep.Lanes(LanesStep.Workbench(OrderContextMsg.Chosen ctx, _, _)) -> ctx = morfine
                    | _ -> false
                )
                |> Expect.isTrue "the workbench got the order context of the row"
            }

            test "the row with a number, from 1, gives its order context" {
                continuousListRowContext (withChecked (Resolved rows) [||]) 2
                |> Expect.equal "the midazolam context" (Some midazolam)
            }

            test "a number without a row gives no context" {
                continuousListRowContext (withChecked (Resolved rows) [||]) 3
                |> Expect.isNone "none"
            }

            test "the checked rows give their order contexts" {
                withChecked (Resolved rows) [| 2; 1 |]
                |> continuousListCheckedContexts
                |> Expect.equal "midazolam, morfine" [| midazolam; morfine |]
            }

            test "the checked rows give no contexts without rows" {
                withChecked HasNotStartedYet [| 1 |]
                |> continuousListCheckedContexts
                |> Expect.isEmpty "none"
            }
        ]


[<Tests>]
let totalsQueryTests =
    testList
        "the totals query the client sends"
        [
            test "a feeding narrowed in a slot asks for the totals of the plan and the feeding" {
                let narrowing = answeredWith (OrderViewCommand.ClearAllFilterProperty) twoFeedings [||]

                withSlot narrowing
                |> queries (
                    ClientMsg.Lanes(
                        LanesMsg.Slot("s-1", OrderContextMsg.Command(OrderViewCommand.SelectNthOrderScenario 0, "r-1"))
                    )
                )
                |> Expect.equal "nothing while the request is out" []

                let sent =
                    withSlot narrowing
                    |> transition
                        (LanesTests.counter ())
                        (ClientMsg.Lanes(
                            LanesMsg.Slot(
                                "s-1",
                                OrderContextMsg.Command(OrderViewCommand.SelectNthOrderScenario 0, "r-1")
                            )
                        ))
                    |> fun (state, _, _) -> state

                sent
                |> queries (
                    ClientMsg.Lanes(
                        LanesMsg.Slot(
                            "s-1",
                            OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(feeding, [||])))
                        )
                    )
                )
                |> Expect.equal "paracetamol and the feeding" [ Some [| "o-c-1"; "o-feeding" |] ]
            }

            test "BMF turned on asks again with BMF, and turned off again without it" {
                let on =
                    withSlot feedingSlot
                    |> transition
                        (LanesTests.counter ())
                        (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOn 0)))
                    |> fun (state, _, _) -> state

                withSlot feedingSlot
                |> queries (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOn 0)))
                |> Expect.equal "with BMF" [ Some [| "o-c-1"; "o-feeding"; "o-bmf" |] ]

                on
                |> queries (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOff 0)))
                |> Expect.equal "without BMF" [ Some [| "o-c-1"; "o-feeding" |] ]
            }

            test "a step that changes no counted order asks nothing" {
                withSlot feedingSlot
                |> queries (ClientMsg.Lanes(LanesMsg.Workbench(OrderContextMsg.SelectScenario None)))
                |> Expect.equal "no query" []
            }

            test "without a narrowed slot nothing is asked" {
                withSlot (answeredWith OrderViewCommand.ClearAllFilterProperty twoFeedings [||])
                |> queries (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOff 0)))
                |> Expect.equal "no query" []
            }

            test "another patient removes the slot and sends the query of the order plan alone" {
                withSlot feedingSlot
                |> queries (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.PatientDataChanged(None, "r-1"))))
                |> Expect.equal "the order of the order plan" [ Some [| "o-c-1" |] ]
            }
        ]


/// The feeding slot of TotalsQueryFixtures, a TPN slot and the ataluren slot with its evening dose offer.
module SlotViewFixtures =

    module LinkedOffers = OrderContextMachineTests.LinkedOfferFixtures
    module OfferCommands = OrderContextMachineTests.OfferCommandFixtures


    /// The ataluren slot with its evening dose offer turned on and no request out.
    let eveningSlot = LinkedOffers.eveningOn

    /// The ataluren slot with a dose step on its evening dose offer out as r-2.
    let eveningOfferOut = OfferCommands.eveningStepped |> fst

    /// The context with every scenario solved, so that a slot with it is completed.
    let solve = CompletedOrderPolicyTests.solve

    let tpn =
        { context "" "TPN" with
            Category = OrderCategory.Nutrition NutritionCategory.TPN
            Scenarios = [| scenario "o-tpn" "TPN" |]
        }

    let narrowed main offers =
        answeredWith (OrderViewCommand.SelectNthOrderScenario 0) main offers

    /// The client with the plan of paracetamol and the slots given.
    let withSlots slots =
        { withSlot feedingSlot with Lanes = { (withSlot feedingSlot).Lanes with Slots = slots } }

    let after msg state =
        let state, _, _ = state |> transition (LanesTests.counter ()) msg
        state

    /// A command sent to the slot with this id, which leaves a request out for the slot.
    let slotCommand slotId =
        ClientMsg.Lanes(LanesMsg.Slot(slotId, OrderContextMsg.Command(OrderViewCommand.ClearAllFilterProperty, "r-1")))


open SlotViewFixtures


[<Tests>]
let slotViewTests =
    testList
        "the slots as the nutrition page shows them"
        [
            test "a feeding narrowed to one order shows its offer, with BMF turned off" {
                withSlots [ ("s-1", narrowed feeding [| bmf |]) ]
                |> Client.slots
                |> List.map (fun s -> s.Id, s.Offers.Length, s.Prescribing)
                |> Expect.equal "the feeding, one offer" [ ("s-1", 1, false) ]
            }

            test "the completed slot waits for the add, the slot not completed does not" {
                let state =
                    withSlots [ "s-1", narrowed (solve feeding) [||]; "s-2", narrowed tpn [||] ]
                    |> after (ClientMsg.Lanes(LanesMsg.PrescribeCompleted "r-1"))

                state
                |> Client.slots
                |> List.map (fun s -> s.Id, s.Prescribing)
                |> Expect.equal "the feeding waits" [ "s-1", true; "s-2", false ]

                state
                |> Client.busyPage Page.Page.Nutrition
                |> Expect.isFalse "the nutrition page stays open"

                state
                |> Client.busyPage Page.Page.OrderPlan
                |> Expect.isTrue "the order plan page waits"
            }

            test "a request out for a slot still holds the nutrition page" {
                withSlots [ ("s-1", narrowed feeding [||]) ]
                |> after (
                    ClientMsg.Lanes(
                        LanesMsg.Slot("s-1", OrderContextMsg.Command(OrderViewCommand.ClearAllFilterProperty, "r-1"))
                    )
                )
                |> Client.busyPage Page.Page.Nutrition
                |> Expect.isTrue "the page waits"
            }

            test "a slot without a request out is not loading" {
                withSlots [ ("s-1", eveningSlot) ]
                |> Client.slots
                |> List.map (fun s -> s.Id, s.Loading)
                |> Expect.equal "s-1 is not loading" [ ("s-1", false) ]
            }

            test "a slot with a request for its context out is loading" {
                withSlots [ ("s-1", eveningSlot) ]
                |> after (slotCommand "s-1")
                |> Client.slots
                |> List.map (fun s -> s.Id, s.Loading)
                |> Expect.equal "s-1 is loading" [ ("s-1", true) ]
            }

            test "a slot with a request for an offer out is loading, and the Nutrition page shows no busy layer" {
                let state = withSlots [ ("s-1", eveningOfferOut) ]

                // the view does not show the offer request as a change of the context
                match eveningOfferOut |> OrderContextState.view with
                | OrderContextView.Changing _ -> failtest "the view shows a change of the context"
                | _ -> ()

                state
                |> Client.slots
                |> List.map (fun s -> s.Id, s.Loading)
                |> Expect.equal "s-1 is loading" [ ("s-1", true) ]

                state
                |> Client.busyPage Page.Page.Nutrition
                |> Expect.isTrue "the Nutrition page is disabled"

                state
                |> Client.busyLayerPage Page.Page.Nutrition
                |> Expect.isFalse "the Nutrition page leaves the busy layer to the slot"
            }

            test "the totals query sends the plan, the feeding and BMF turned on" {
                withSlots [ ("s-1", narrowed feeding [| bmf |]) ]
                |> after (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOn 0)))
                |> Client.totalsQuery
                |> Option.map (fun q -> q.OrderContexts |> Array.map _.Scenarios[0].Order.Id)
                |> Expect.equal "paracetamol, the feeding, BMF" (Some [| "o-c-1"; "o-feeding"; "o-bmf" |])
            }

            test "the totals query gives a slot its slot id and links its offers turned on to the slot" {
                withSlots [ ("s-1", narrowed feeding [| bmf |]) ]
                |> after (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOn 0)))
                |> Client.totalsQuery
                // the first context is the paracetamol of the order plan, which keeps its own id and link
                |> Option.map (fun q ->
                    q.OrderContexts
                    |> Array.tail
                    |> Array.map (fun c -> c.Scenarios[0].Order.Id, c.Id, c.LinkedTo)
                )
                |> Expect.equal
                    "the feeding as s-1, BMF linked to s-1"
                    (Some [| ("o-feeding", "s-1", None); ("o-bmf", "", Some "s-1") |])
            }

            test "the percentage of a linked order comes from the combined totals the server answered" {
                let reply: Reply<TotalsAnswer> =
                    {
                        Response =
                            {
                                Totals = Totals.empty
                                RemainingVolume = None
                                FeedingPercentages =
                                    [|
                                        {
                                            OrderId = "o-bmf"
                                            Percentage = 4.4m
                                        }
                                    |]
                            }
                        Notice = None
                    }
                let slots = withSlots [ ("s-1", narrowed feeding [| bmf |]) ]

                slots
                |> Client.nutritionFeedingPercentage "o-bmf"
                |> Expect.isNone "no percentage before the answer"

                let asked =
                    slots
                    |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery slots)))
                let number = asked.Loader.TotalsQueryNumber

                let landed =
                    asked
                    |> after (ClientMsg.Loader(LoaderMsg.Landed(Landing.Totals(number, None, Ok reply))))

                landed
                |> Client.nutritionFeedingPercentage "o-bmf"
                |> Expect.equal "the percentage of BMF" (Some 4.4m)

                landed
                |> Client.nutritionFeedingPercentage "o-feeding"
                |> Expect.isNone "no percentage for the feeding"
            }

            test "without a narrowed slot the nutrition page shows the plan's own totals" {
                let state =
                    withSlots
                        [
                            ("s-1", answeredWith OrderViewCommand.ClearAllFilterProperty twoFeedings [||])
                        ]

                state
                |> Client.nutritionTotals
                |> Expect.equal "the plan's" (state.Lanes.OrderPlan |> OrderPlanState.plan |> Option.map _.Totals)
            }

            test "the combined totals once the server answered them, still shown while they are asked again" {
                let combined =
                    [
                        {
                            Item = TotalItem.Energy
                            Label = "energie"
                            Unit = "kCal/kg/dag"
                            Norm = noNorm
                            Value = Valid [| TextItem.Normal "120 kcal" |]
                            NormText = Valid [||]
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        }
                    ]
                let remaining: TotalNorm = { noNorm with Min = Some 20m }

                let reply: Reply<TotalsAnswer> =
                    {
                        Response =
                            {
                                Totals = combined
                                RemainingVolume = Some remaining
                                FeedingPercentages = [||]
                            }
                        Notice = None
                    }
                let slots = withSlots [ ("s-1", narrowed feeding [||]) ]

                slots
                |> Client.nutritionRemainingVolume
                |> Expect.isNone "no remaining volume before the answer"

                let asked =
                    slots
                    |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery slots)))
                let number = asked.Loader.TotalsQueryNumber

                let landed =
                    asked
                    |> after (ClientMsg.Loader(LoaderMsg.Landed(Landing.Totals(number, None, Ok reply))))

                landed
                |> Client.nutritionTotals
                |> Expect.equal "the combined totals" (Some combined)

                landed
                |> Client.nutritionRemainingVolume
                |> Expect.equal "the remaining volume of the answer" (Some remaining)

                landed
                |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery landed)))
                |> Client.nutritionTotals
                |> Expect.equal "still shown while asked again" (Some combined)
            }

            test "the totals are pending while they are asked, the first time and again" {
                let slots = withSlots [ ("s-1", narrowed feeding [||]) ]

                let reply: Reply<TotalsAnswer> =
                    {
                        Response =
                            {
                                Totals = Totals.empty
                                RemainingVolume = None
                                FeedingPercentages = [||]
                            }
                        Notice = None
                    }

                let asked =
                    slots
                    |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery slots)))

                let landed =
                    asked
                    |> after (
                        ClientMsg.Loader(
                            LoaderMsg.Landed(Landing.Totals(asked.Loader.TotalsQueryNumber, None, Ok reply))
                        )
                    )

                let askedAgain =
                    landed
                    |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery landed)))

                [ slots; asked; landed; askedAgain ]
                |> List.map Client.nutritionTotalsPending
                |> Expect.equal "not asked, asked, answered, asked again" [ false; true; false; true ]
            }

            testList
                "the parenteral nutrition orders a volume correction changes"
                [
                    // the TPN with two orders, not yet narrowed
                    let twoTpn = { tpn with Scenarios = [| scenario "o-tpn-1" "TPN"; scenario "o-tpn-2" "TPN" |] }

                    test "the TPN narrowed to one order, not the feeding" {
                        withSlots [ "s-1", narrowed feeding [||]; "s-2", narrowed tpn [||] ]
                        |> Client.parenteralNutritionOrders
                        |> List.map (fun (slotId, ord) -> slotId, ord.Id)
                        |> Expect.equal "the TPN" [ ("s-2", "o-tpn") ]
                    }

                    test "a TPN with two orders is not chosen" {
                        withSlots [ ("s-2", answeredWith OrderViewCommand.ClearAllFilterProperty twoTpn [||]) ]
                        |> Client.parenteralNutritionOrders
                        |> Expect.isEmpty "no order"
                    }

                    test "a TPN being prescribed is not chosen" {
                        withSlots [ ("s-2", narrowed (solve tpn) [||]) ]
                        |> after (ClientMsg.Lanes(LanesMsg.PrescribeCompleted "r-1"))
                        |> Client.parenteralNutritionOrders
                        |> Expect.isEmpty "no order"
                    }

                    test "a TPN that waits for an answer is not settled, so it is not chosen" {
                        withSlots [ ("s-2", narrowed tpn [||]) ]
                        |> after (slotCommand "s-2")
                        |> Client.parenteralNutritionOrders
                        |> Expect.isEmpty "no order"
                    }
                ]

            testList
                "a volume correction waits"
                [
                    let settled = withSlots [ ("s-2", narrowed tpn [||]) ]

                    test "no request: the correction does not wait" {
                        settled |> Client.volumeCorrectionWaits |> Expect.isFalse "free"
                    }

                    test "the totals are being asked" {
                        settled
                        |> after (ClientMsg.Loader(LoaderMsg.QueryTotals(Client.totalsQuery settled)))
                        |> Client.volumeCorrectionWaits
                        |> Expect.isTrue "waits"
                    }

                    test "a request of a slot runs" {
                        settled
                        |> after (slotCommand "s-2")
                        |> Client.volumeCorrectionWaits
                        |> Expect.isTrue "waits"
                    }

                    test "a count alone is left to the view" {
                        settled
                        |> after (ClientMsg.Shell(ShellMsg.CountingChanged true))
                        |> Client.volumeCorrectionWaits
                        |> Expect.isFalse "the view waits"
                    }

                    test "a request of a slot during a count still makes the correction wait" {
                        settled
                        |> after (ClientMsg.Shell(ShellMsg.CountingChanged true))
                        |> after (slotCommand "s-2")
                        |> Client.volumeCorrectionWaits
                        |> Expect.isTrue "waits"
                    }

                    test "a request of the order plan runs" {
                        withSlots [ ("s-2", narrowed (solve tpn) [||]) ]
                        |> after (ClientMsg.Lanes(LanesMsg.PrescribeCompleted "r-1"))
                        |> Client.volumeCorrectionWaits
                        |> Expect.isTrue "waits"
                    }
                ]
        ]


/// A client with paracetamol in the workbench and a plan of one order, for the workbench totals query.
module WorkbenchTotalsFixtures =

    /// The paracetamol context of the workbench.
    let paracetamol = context "w-1" "paracetamol"


    /// The client on the page, with the context in the workbench and the plan of one order with the norms.
    let withWorkbenchOn page norms =
        let state = initial Url.none

        { state with
            Shell = { state.Shell with Page = page }
            Lanes =
                { Lanes.initial (Some draft) with
                    OrderContext = OrderContextState.evaluated patient paracetamol
                    OrderPlan = OrderPlanState.settled patient { one with Norms = norms } None
                }
        }


    /// Another patient with a weight and a height, so the workbench starts for the answered patient data.
    let measuredOther =
        { otherDraft with
            Weight = { otherDraft.Weight with Measured = Some 30000<gram> }
            Height = { otherDraft.Height with Measured = Some 130<cm> }
        }


    let workbenchQuery: ContextTotalsQuery =
        {
            OrderContext = paracetamol
            Norms = [| volume |]
        }


    /// The workbench totals queries the message makes the client ask the loader.
    let workbenchQueries msg state =
        let _, _, steps = state |> transition (LanesTests.counter ()) msg

        steps
        |> List.choose (
            function
            | ClientStep.Loader(LoaderMsg.QueryWorkbenchTotals query, _, _) -> Some query
            | _ -> None
        )


open WorkbenchTotalsFixtures


[<Tests>]
let workbenchTotalsQueryTests =
    testList
        "the workbench totals query the client derives"
        [
            test "on the Prescribe page the query holds the workbench context and the norms of the order plan" {
                withWorkbenchOn Page.Page.Prescribe [| volume |]
                |> Client.workbenchTotalsQuery
                |> Expect.equal "the context with the volume norm" (Some workbenchQuery)
            }

            test "an order plan without norms gives a query without norms" {
                withWorkbenchOn Page.Page.Prescribe [||]
                |> Client.workbenchTotalsQuery
                |> Option.map _.Norms
                |> Expect.equal "no norms" (Some [||])
            }

            test "without an order plan the query holds no norms" {
                let state = withWorkbenchOn Page.Page.Prescribe [| volume |]

                { state with Lanes = { state.Lanes with OrderPlan = OrderPlanState.noPatientData } }
                |> Client.workbenchTotalsQuery
                |> Option.map _.Norms
                |> Expect.equal "no norms" (Some [||])
            }

            test "on another page there is no query" {
                for page in [ Page.Page.OrderPlan; Page.Page.Nutrition; Page.Page.Formulary ] do
                    withWorkbenchOn page [| volume |]
                    |> Client.workbenchTotalsQuery
                    |> Expect.isNone $"no query on %A{page}"
            }

            test "without a workbench context there is no query" {
                let state = withWorkbenchOn Page.Page.Prescribe [| volume |]

                { state with Lanes = { state.Lanes with OrderContext = OrderContextState.noPatientData } }
                |> Client.workbenchTotalsQuery
                |> Expect.isNone "no query"
            }

            test "a norm that is set or reset asks the query again, the same query is not asked again" {
                let without = withWorkbenchOn Page.Page.Prescribe [||]
                let set = withWorkbenchOn Page.Page.Prescribe [| volume |]

                Client.workbenchTotalsFollow without set
                |> Expect.equal
                    "asked with the norm"
                    [ ClientMsg.Loader(LoaderMsg.QueryWorkbenchTotals(Some workbenchQuery)) ]

                Client.workbenchTotalsFollow set without
                |> Expect.equal
                    "asked without the norm"
                    [
                        ClientMsg.Loader(LoaderMsg.QueryWorkbenchTotals(Some { workbenchQuery with Norms = [||] }))
                    ]

                Client.workbenchTotalsFollow set set |> Expect.isEmpty "not asked again"
            }

            test "coming to the Prescribe page asks the query, and leaving it clears the totals" {
                let onPlan = withWorkbenchOn Page.Page.OrderPlan [| volume |]

                onPlan
                |> workbenchQueries (ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.Prescribe))
                |> Expect.equal "asked" [ Some workbenchQuery ]

                withWorkbenchOn Page.Page.Prescribe [| volume |]
                |> workbenchQueries (ClientMsg.Shell(ShellMsg.MovedToPage Page.Page.OrderPlan))
                |> Expect.equal "cleared" [ None ]
            }

            test "a cleared patient clears the totals, and the next patient is asked for without the norms" {
                let withNorm = withWorkbenchOn Page.Page.Prescribe [| volume |]
                let clear = ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Changed(None, "r-1")))

                withNorm |> workbenchQueries clear |> Expect.equal "cleared" [ None ]

                let opening =
                    withNorm
                    |> after clear
                    |> after (ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Changed(Some measuredOther, "r-2"))))

                opening
                |> workbenchQueries (
                    ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Answered("r-2", Ok(measuredOther |> asPatient))))
                )
                |> List.map (Option.map _.Norms)
                |> Expect.equal "asked without norms" [ Some [||] ]
            }

            test "the workbench totals are the totals the server answered, also while they are asked again" {
                let state = withWorkbenchOn Page.Page.Prescribe [| volume |]
                let reply: Reply<Totals> =
                    {
                        Response = Totals.empty
                        Notice = None
                    }

                state |> Client.workbenchTotals |> Expect.isNone "not asked"

                let asked =
                    state
                    |> after (ClientMsg.Loader(LoaderMsg.QueryWorkbenchTotals(Some workbenchQuery)))

                asked |> Client.workbenchTotals |> Expect.isNone "first asked"

                let landed =
                    asked
                    |> after (
                        ClientMsg.Loader(
                            LoaderMsg.Landed(
                                Landing.WorkbenchTotals(asked.Loader.WorkbenchTotalsQueryNumber, None, Ok reply)
                            )
                        )
                    )

                landed |> Client.workbenchTotals |> Expect.equal "loaded" (Some Totals.empty)

                landed
                |> after (ClientMsg.Loader(LoaderMsg.QueryWorkbenchTotals(Some workbenchQuery)))
                |> Client.workbenchTotals
                |> Expect.equal "still shown while asked again" (Some Totals.empty)
            }
        ]


/// The real link rule of ataluren on the workbench: the morning and midday dose offers the evening dose.
module WorkbenchOfferFixtures =

    open OrderContextMachineTests.LinkedOfferFixtures
    open OrderContextMachineTests.OfferCommandFixtures


    /// The client with the workbench given.
    let withWorkbench workbench =
        let state = initial Url.none
        { state with Lanes = { state.Lanes with OrderContext = workbench } }


    let offered = withWorkbench atalurenOffered
    let eveningTurnedOn = withWorkbench eveningOn
    let eveningOfTwoTurnedOn = withWorkbench eveningOfTwoOn


open WorkbenchOfferFixtures


[<Tests>]
let workbenchOfferTests =
    testList
        "the offers on the workbench"
        [
            test "ataluren narrowed to its morning and midday dose offers the evening dose, off" {
                offered
                |> Client.workbenchOffers
                |> Array.map (fun o -> o.Context.Scenarios |> Array.map _.Order.Id, o.Switch)
                |> Expect.equal "the evening dose" [| [| "o-avond" |], OfferSwitch.Off |]
            }

            test "ataluren with the evening dose off or on, narrowed, can be prescribed" {
                offered |> Client.workbenchPrescribable "o-main" |> Expect.isTrue "off"
                eveningTurnedOn |> Client.workbenchPrescribable "o-main" |> Expect.isTrue "on"
            }

            test "the evening dose turned on with two sachets keeps ataluren from being prescribed" {
                eveningOfTwoTurnedOn
                |> Client.workbenchPrescribable "o-main"
                |> Expect.isFalse "not narrowed"
            }
        ]


[<Tests>]
let hospitalTests =
    let newId () = "r-1"

    let withHospital hospital =
        let state = initial Url.none

        { state with
            Lanes = Lanes.initial (Some draft)
            Shell = { state.Shell with Hospital = hospital }
        }

    let call pat =
        ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(pat, "r-1")))

    let edit pat =
        ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(PatientDataEdit.SetGender Male, pat, "r-1")))

    let sentLocations (_, effects, _) =
        effects
        |> List.choose (
            function
            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallPatient(pat, _)))
            | ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.CallEdit(_, pat, _))) -> Some pat.Location
            | _ -> None
        )

    testList
        "the hospital as the Location of the patient"
        [
            test "the hospitals are not there before the settings land" {
                initial Url.none
                |> Client.hospitals
                |> Expect.equal "not started" HasNotStartedYet
            }

            test "the hospitals are the locations of the server settings" {
                let state = initial Url.none

                let settings =
                    { ShellMachineTests.settings Informedica.GenPRES.Shared.Localization.Dutch with
                        Locations = [| "AMC"; "UMCU" |]
                    }

                { state with Loader = { state.Loader with Settings = Resolved settings } }
                |> Client.hospitals
                |> Expect.equal "AMC, UMCU" (Resolved [| "AMC"; "UMCU" |])
            }

            test "a patient call sends the chosen hospital as the Location" {
                call draft
                |> Client.withHospital (Some "AMC")
                |> Expect.equal "AMC" (call { draft with Location = Some "AMC" })
            }

            test "an edit sends the chosen hospital as the Location of the patient data" {
                edit { draft with Location = Some "UMCU" }
                |> Client.withHospital (Some "AMC")
                |> Expect.equal "AMC" (edit { draft with Location = Some "AMC" })
            }

            test "without a hospital chosen, the call goes as it is, so the server default applies" {
                call draft |> Client.withHospital None |> Expect.equal "as it is" (call draft)
            }

            test "an effect that is no patient call goes as it is" {
                let other = ClientEffect.Shell(ShellEffect.HospitalShown "AMC")
                other |> Client.withHospital (Some "AMC") |> Expect.equal "as it is" other
            }

            test "a panel edit and whole patient data are sent with the chosen hospital" {
                withHospital (Some "AMC")
                |> play [ ClientMsg.PanelEdited(PatientDataEdit.SetGender Male, "r-1") ]
                |> sentLocations
                |> Expect.equal "the edit" [ Some "AMC" ]

                withHospital (Some "AMC")
                |> play [ ClientMsg.Lanes(LanesMsg.Patient(PatientMsg.Changed(Some draft, "r-1"))) ]
                |> sentLocations
                |> Expect.equal "the patient data" [ Some "AMC" ]
            }

            test "without a hospital chosen, the patient data go without a Location" {
                withHospital None
                |> play [ ClientMsg.PanelEdited(PatientDataEdit.SetGender Male, "r-1") ]
                |> sentLocations
                |> Expect.equal "none" [ None ]
            }

            test "a patient answer sends no edit after it and sets its hospital" {
                withHospital (Some "AMC")
                |> route
                    newId
                    (ClientEffect.Lanes(
                        LanesEffect.Patient(PatientEffect.SetPatientData(Some { patient with Location = Some "UMCU" }))
                    ))
                |> Expect.equal
                    "the filters, the pages and the hospital"
                    [
                        ClientMsg.Shell ShellMsg.ListFiltersCleared
                        ClientMsg.Loader(LoaderMsg.PatientSet(Some { patient with Location = Some "UMCU" }))
                        ClientMsg.Shell(ShellMsg.PatientHospitalLanded "UMCU")
                    ]
            }

            test "no patient data leaves the hospital" {
                withHospital (Some "AMC")
                |> route newId (ClientEffect.Lanes(LanesEffect.Patient(PatientEffect.SetPatientData None)))
                |> Expect.equal
                    "the filters and the pages only"
                    [
                        ClientMsg.Shell ShellMsg.ListFiltersCleared
                        ClientMsg.Loader(LoaderMsg.PatientSet None)
                    ]
            }

            test "a hospital chosen sends one edit with that hospital" {
                withHospital (Some "UMCU")
                |> play [ ClientMsg.Shell(ShellMsg.HospitalChosen "AMC") ]
                |> sentLocations
                |> Expect.equal "AMC" [ Some "AMC" ]
            }

            test "a hospital chosen without a patient sends nothing" {
                initial Url.none
                |> route newId (ClientEffect.Shell(ShellEffect.HospitalShown "AMC"))
                |> Expect.isEmpty "nothing"
            }
        ]


/// The client with the plan of paracetamol and a TPN, and a feeding and a lipid that can be narrowed in a slot.
module PartTotalsFixtures =

    let planTpn = { context "c-tpn" "TPN" with Category = OrderCategory.Nutrition NutritionCategory.TPN }

    let lipid =
        { context "" "Intralipid" with
            Category = OrderCategory.Nutrition NutritionCategory.Lipid
            Scenarios = [| scenario "o-lipid" "Intralipid" |]
        }

    /// The client with the plan of paracetamol and the TPN, and the slots given.
    let withTpnPlan slots =
        { initial Url.none with
            Lanes =
                { Lanes.initial (Some draft) with
                    OrderPlan = OrderPlanState.settled patient (plan [| context "c-1" "paracetamol"; planTpn |]) None
                    Slots = slots
                }
        }

    /// The feeding narrowed in slot s-1, with BMF offered and off.
    let withFeeding = withTpnPlan [ ("s-1", narrowed feeding [| bmf |]) ]

    let ids (query: TotalsQuery option) =
        query
        |> Option.map (fun q -> q.OrderContexts |> Array.map _.Scenarios[0].Order.Id)

    /// The parts that a message queries the totals of, with the order ids of each query.
    let partQueries msg state =
        let _, _, steps = state |> transition (LanesTests.counter ()) msg

        steps
        |> List.choose (
            function
            | ClientStep.Loader(LoaderMsg.QueryPartTotals(part, query), _, _) -> Some(part, ids query)
            | _ -> None
        )


open PartTotalsFixtures


[<Tests>]
let partTotalsTests =
    testList
        "the totals of the parts of the nutrition page"
        [
            test "the enteral part has the feeding of the slot, not the paracetamol and the TPN of the plan" {
                withFeeding
                |> Client.partTotalsQuery NutritionPart.Enteral
                |> ids
                |> Expect.equal "the feeding" (Some [| "o-feeding" |])
            }

            test "the TPN part has the TPN of the plan" {
                withFeeding
                |> Client.partTotalsQuery NutritionPart.TPN
                |> ids
                |> Expect.equal "the TPN" (Some [| "o-c-tpn" |])
            }

            test "the medication part has the paracetamol of the plan, not the TPN and not the feeding" {
                withFeeding
                |> Client.partTotalsQuery NutritionPart.Medication
                |> ids
                |> Expect.equal "the paracetamol" (Some [| "o-c-1" |])
            }

            test "a plan without medication has no medication query" {
                { withFeeding with
                    Lanes =
                        { withFeeding.Lanes with OrderPlan = OrderPlanState.settled patient (plan [| planTpn |]) None }
                }
                |> Client.partTotalsQuery NutritionPart.Medication
                |> Expect.isNone "no query"
            }

            test "a part without orders has no query" {
                withFeeding
                |> Client.partTotalsQuery NutritionPart.Lines
                |> Expect.isNone "no query"
            }

            test "without an order plan no part has a query" {
                { withFeeding with Lanes = { withFeeding.Lanes with OrderPlan = OrderPlanState.noPatientData } }
                |> Client.partTotalsQuery NutritionPart.Enteral
                |> Expect.isNone "no query"
            }

            test "the combined totals query has the plan and then each slot with its linked orders" {
                withTpnPlan [ "s-1", narrowed feeding [||]; "s-2", narrowed lipid [||] ]
                |> Client.totalsQuery
                |> ids
                |> Expect.equal
                    "the plan, the feeding, the lipid"
                    (Some [| "o-c-1"; "o-c-tpn"; "o-feeding"; "o-lipid" |])
            }

            test "turning BMF on queries the enteral part only, with BMF" {
                withFeeding
                |> partQueries (ClientMsg.Lanes(LanesMsg.Slot("s-1", OrderContextMsg.TurnOfferOn 0)))
                |> Expect.equal "the enteral part" [ (NutritionPart.Enteral, Some [| "o-feeding"; "o-bmf" |]) ]
            }

            test "a step that changes no order of a part queries no part" {
                withFeeding
                |> partQueries (ClientMsg.Lanes(LanesMsg.Workbench(OrderContextMsg.SelectScenario None)))
                |> Expect.isEmpty "no query"
            }

            test "the totals of a part once answered, still shown while asked again, none after a failure" {
                let reply: Reply<TotalsAnswer> =
                    {
                        Response =
                            {
                                Totals = Totals.empty
                                RemainingVolume = None
                                FeedingPercentages = [||]
                            }
                        Notice = None
                    }

                let enteral = NutritionPart.Enteral
                let ask state =
                    state
                    |> after (
                        ClientMsg.Loader(LoaderMsg.QueryPartTotals(enteral, Client.partTotalsQuery enteral state))
                    )

                let land result state =
                    let number = state.Loader.PartTotalsQueryNumbers[enteral]
                    state
                    |> after (ClientMsg.Loader(LoaderMsg.Landed(Landing.PartTotals(enteral, number, None, result))))

                let asked = withFeeding |> ask
                let landed = asked |> land (Ok reply)
                let askedAgain = landed |> ask
                let failed = askedAgain |> land (Error [| "down" |])

                [ withFeeding; asked; landed; askedAgain; failed ]
                |> List.map (Client.partTotals enteral)
                |> Expect.equal
                    "none, none, the totals, the totals, none"
                    [ None; None; Some Totals.empty; Some Totals.empty; None ]
            }
        ]


/// A tab with an open Session and an order plan, after another tab of the same user and patient answered that it
/// holds two orders.
let offeredWith plan =
    { initial Url.none with
        Lanes =
            { Lanes.initial (Some draft) with
                Session = SessionState.opened SessionMachineTests.full None
                OrderPlan = plan
            }
    }
    |> play
        [
            ClientMsg.Lanes(LanesMsg.CarryOver(CarryOverMsg.Started "new"))
            ClientMsg.Lanes(LanesMsg.CarryOver(CarryOverMsg.OwnerOpened LanesTests.tabOwner))
            ClientMsg.Lanes(
                LanesMsg.CarryOver(CarryOverMsg.Received(TabMessage.Holding("old", "new", LanesTests.tabOwner, 2)))
            )
        ]
    |> stateOf


[<Tests>]
let carryOverOfferTests =
    testList
        "the hand-over offer"
        [
            test "shows the count of the other tab while the order plan is as it opened" {
                offeredWith OrderPlanFixtures.shown
                |> Client.carryOverOffer
                |> Expect.equal "two orders" (Some 2)
            }

            test "does not show once the order plan changed" {
                offeredWith (
                    OrderPlanFixtures.shown
                    |> OrderPlanState.withWork PlanWorkPolicy.PlanWork.Changed
                )
                |> Client.carryOverOffer
                |> Expect.isNone "no offer"
            }

            test "does not show without an answer from another tab" {
                { initial Url.none with
                    Lanes = { Lanes.initial (Some draft) with OrderPlan = OrderPlanFixtures.shown }
                }
                |> Client.carryOverOffer
                |> Expect.isNone "no offer"
            }

            test "a closing tab tells its id; a tab that has not started tells nothing" {
                offeredWith OrderPlanFixtures.shown
                |> Client.tabClosedMessage
                |> Expect.equal "the tab id" (Some(TabMessage.Closed "new"))

                initial Url.none |> Client.tabClosedMessage |> Expect.isNone "nothing"
            }
        ]


/// The client with these lanes.
let clientWith lanes = { initial Url.none with Lanes = lanes }


[<Tests>]
let pharmacyTests =
    testList
        "the pharmacy dialog in the client"
        [
            for name, answer, expected in
                [
                    "sent", Ok PharmacyResponse.Sent, Alert.Alert.PharmacySent
                    "refused",
                    PharmacyFixtures.refused PharmacyRefusal.NoOrders,
                    Alert.Alert.PharmacyRefused PharmacyRefusal.NoOrders
                    "lost", Error "down", Alert.Alert.PharmacyOutcomeUnknown
                ] do
                test $"a send that ends after the session ended shows an alert: %s{name}" {
                    let state, _, _ =
                        PharmacyLane.withPharmacy PharmacyFixtures.sending
                        |> clientWith
                        |> play
                            [
                                ClientMsg.Lanes(LanesMsg.Session SessionMsg.CloseSession)
                                ClientMsg.Lanes(LanesMsg.Session SessionMsg.SessionClosed)
                                ClientMsg.Lanes(Lanes.pharmacyAnswer "r-1" None answer)
                            ]

                    Client.snackbar state |> Expect.equal "the alert" (Some expected)
                }

            test "a send that ends in the open dialog shows no alert" {
                let state, _, _ =
                    PharmacyLane.withPharmacy PharmacyFixtures.sending
                    |> clientWith
                    |> play [ ClientMsg.Lanes(Lanes.pharmacyAnswer "r-1" None (Ok PharmacyResponse.Sent)) ]

                Client.snackbar state |> Expect.isNone "no alert"

                Client.pharmacy state
                |> Expect.equal "the dialog says it" (PharmacyFixtures.made PharmacySending.Sent)
            }

            test "a url with only a page is put back during a send, not during a preview" {
                let putBack pharmacy =
                    PharmacyLane.withPharmacy pharmacy
                    |> clientWith
                    |> play [ ClientMsg.UrlChanged([ "formulary" ], Url.parse [ "formulary" ]) ]
                    |> hasEffect (
                        function
                        | ClientEffect.Shell(ShellEffect.PutBackUrl _) -> true
                        | _ -> false
                    )

                putBack PharmacyFixtures.sending |> Expect.isTrue "during a send"
                putBack PharmacyFixtures.making |> Expect.isFalse "during a preview"
            }

            test "the dialog can be opened for the signed version of the open session" {
                let session = { SessionMachineTests.full with Head = Some SessionMachineTests.signedVersion }

                let signed =
                    { PharmacyLane.withPharmacy PharmacyState.Closed with Session = SessionState.opened session None }
                    |> clientWith

                signed
                |> Client.pharmacyVersion
                |> Expect.equal "the version" (Some SessionMachineTests.signedVersion.Head)

                Client.initial Url.none
                |> Client.pharmacyVersion
                |> Expect.isNone "none without a session"
            }
        ]
