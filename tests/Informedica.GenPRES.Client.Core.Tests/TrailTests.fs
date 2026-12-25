module Informedica.GenPRES.Client.Core.Tests.TrailTests

open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.Policies
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.Tests.StateMachines
open System
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Shared.Api
open SessionMachine
open SigningMachine
open OrderPlanMachine
open OrderContextMachine
open PharmacyMachine

module Lanes = Informedica.GenPRES.Client.Core.Lanes
module Client = Informedica.GenPRES.Client.Core.Client
module Trail = Informedica.GenPRES.Client.Core.Trail
module Fixtures = Informedica.GenPRES.Client.Core.Tests.OrderFixtures


let at = DateTime(2026, 9, 30, 10, 41, 7, 311)

/// A patient of 3 years and 14 kg.
let pat =
    { PatientData.empty with
        Age =
            Some
                {
                    Years = 3<year>
                    Months = 0<month>
                    Weeks = 0<week>
                    Days = 0<day>
                }
        Weight = { PatientData.empty.Weight with Measured = Some 14000<gram> }
    }

let ctx = OrderContext.empty

let ctxPicked =
    { ctx with
        Id = "ctx-1"
        Filter =
            { ctx.Filter with
                Indication = Some "pain"
                Generic = Some "paracetamol"
                Route = Some "oral"
            }
    }

let identity: PatientIdentity =
    {
        Name = "Jan Jansen"
        BirthYear = 2023
        BirthMonth = 5
        BirthDay = 17
    }

/// Every value that identifies a person or opens a door, which no line may show.
let secrets =
    [
        "Jan Jansen"
        "2023"
        "1234"
        "code-987"
        "secret-token"
        "Dr. Bakker"
        "j***@hospital.nl"
    ]


[<Tests>]
let tests =
    testList
        "Trail"
        [
            test "a step is one line with its number, time, machine, message, effects and state" {
                let state, effects =
                    OrderContextState.noPatientData
                    |> OrderContextState.transition (OrderContextMsg.PatientDataChanged(Some pat, "r-1"))

                Trail.orderContext 12 at (OrderContextMsg.PatientDataChanged(Some pat, "r-1")) (state, effects)
                |> Trail.format
                |> Expect.equal
                    "the line"
                    "#12 10:41:07.311 OrderContext PatientDataChanged patient 3.0 y 14.0 kg no height gender unknown r-1 -> CallContext ClearAllFilterProperty workbench r-1 | Changing workbench awaits r-1"
            }

            test "a seed shows its source and how many choices, never their text" {
                let seed: FilterSeed.FilterSeed =
                    {
                        Source = SeedSource.Url
                        Indication = Some "Milde pijn"
                        Generic = Some "paracetamol"
                        Route = Some "oraal"
                        Form = None
                        DoseType = None
                    }

                let settled = OrderContextState.evaluated pat (OrderContextState.emptyMedication pat)
                let msg = OrderContextMsg.SeedFilter(seed, "r-1")

                Trail.orderContext 3 at msg (settled |> OrderContextState.transition msg)
                |> Trail.format
                |> Expect.equal
                    "the line"
                    "#3 10:41:07.311 OrderContext SeedFilter url 3 choices r-1 -> CallContext SeedFilter url 3 choices workbench r-1 | Changing workbench awaits r-1"
            }

            test "a step without effects says none" {
                Trail.format
                    {
                        No = 1
                        At = at
                        Machine = "Signing"
                        Msg = "Cancel"
                        Effects = []
                        State = "Idle"
                    }
                |> Expect.equal "none" "#1 10:41:07.311 Signing Cancel -> none | Idle"
            }

            test "a context shows its id, its picks and its scenarios" {
                ctxPicked
                |> Trail.Part.context
                |> Expect.equal "the context" "ctx-1 pain/paracetamol/oral 0 scenarios"
            }

            test "a patient shows what tells two patients apart, an estimate marked as such" {
                { pat with
                    Weight =
                        { pat.Weight with
                            Measured = None
                            Estimated = Some 15500<gram>
                        }
                    Height = { pat.Height with Measured = Some 98<cm> }
                    Gender = Female
                    Department = Some "ICK"
                    Location = Some "bed 12"
                }
                |> Trail.Part.patient
                |> Expect.equal "the patient" "patient 3.0 y est 15.5 kg 98 cm female"
            }

            test "a seed message shows its source and how many choices, never their text" {
                let seed: FilterSeed.FilterSeed =
                    {
                        Source = SeedSource.Formulary
                        Indication = None
                        Generic = Some "Jan Jansen"
                        Route = None
                        Form = None
                        DoseType = None
                    }

                OrderContextMsg.SeedFilter(seed, "r-4")
                |> Trail.OrderContext.msg
                |> Expect.equal "the count" "SeedFilter formulary 1 choices r-4"
            }

            test "a linked order offer turned on or off names its index, a command on it the command too" {
                OrderContextMsg.TurnOfferOn 0
                |> Trail.OrderContext.msg
                |> Expect.equal "on" "TurnOfferOn 0"

                OrderContextMsg.TurnOfferOff 1
                |> Trail.OrderContext.msg
                |> Expect.equal "off" "TurnOfferOff 1"

                OrderContextMsg.OfferCommand(1, OrderViewCommand.SetMedianOrderableDoseQuantityProperty, "request-1")
                |> Trail.OrderContext.msg
                |> Expect.stringStarts "the command" "OfferCommand 1 "
            }

            test "a chosen order context and a chosen emergency list row show the context, as a context is described" {
                let ctx = { OrderContext.empty with OrderContext.Filter.Generic = Some "adrenaline" }

                OrderContextMsg.Chosen ctx
                |> Trail.OrderContext.msg
                |> Expect.equal "the context" $"Chosen %s{Trail.Part.context ctx}"

                Client.ClientMsg.EmergencyListRowChosen ctx
                |> Trail.Client.msg
                |> Expect.equal "the context" $"EmergencyListRowChosen %s{Trail.Part.context ctx}"
            }

            test "the trail counts the checked rows and the contexts added" {
                LoaderMachine.LoaderMsg.CheckEmergencyListRows [| 1; 2 |]
                |> Trail.Loader.msg
                |> Expect.equal "the rows" "CheckEmergencyListRows 2"

                OrderPlanChange.AddMany [| OrderContext.empty, [||] |]
                |> Trail.Part.change
                |> Expect.equal "the contexts" "AddMany 1"
            }

            test "the trail names the workbench totals query, its fetch and its landing with their number" {
                let query: ContextTotalsQuery =
                    {
                        OrderContext = OrderContext.empty
                        Norms = [||]
                    }

                LoaderMachine.LoaderMsg.QueryWorkbenchTotals(Some query)
                |> Trail.Loader.msg
                |> Expect.equal "the query" "QueryWorkbenchTotals ContextTotalsQuery"

                LoaderMachine.LoaderMsg.QueryWorkbenchTotals None
                |> Trail.Loader.msg
                |> Expect.equal "the empty query" "QueryWorkbenchTotals none"

                LoaderMachine.LoaderEffect.FetchWorkbenchTotals(3, query)
                |> Trail.Loader.effect
                |> Expect.equal "the fetch" "FetchWorkbenchTotals 3 ContextTotalsQuery"

                LoaderMachine.LoaderMsg.Landed(LoaderMachine.Landing.WorkbenchTotals(3, None, Error [| "down" |]))
                |> Trail.Loader.msg
                |> Expect.stringStarts "the landing" "Landed WorkbenchTotals 3 no token"
            }

            test "the trail counts the checked continuous list rows and shows a chosen row as its context" {
                LoaderMachine.LoaderMsg.CheckContinuousListRows [| 1; 2 |]
                |> Trail.Loader.msg
                |> Expect.equal "the rows" "CheckContinuousListRows 2"

                let ctx = { OrderContext.empty with OrderContext.Filter.Generic = Some "morfine" }

                Client.ClientMsg.ContinuousListRowChosen ctx
                |> Trail.Client.msg
                |> Expect.equal "the context" $"ContinuousListRowChosen %s{Trail.Part.context ctx}"
            }

            test "a plan command that adds order contexts shows how many, never the contexts" {
                let plan = Informedica.GenPRES.Shared.Models.OrderPlan.create PatientData.empty [||]

                OrderPlanCommand.AddOrderContexts(plan, [| (OrderContext.empty, [||]); (OrderContext.empty, [||]) |])
                |> Trail.Part.planCommand Trail.Part.context
                |> Expect.equal "the count" "AddOrderContexts 2"
            }

            test "a line never breaks, whatever text a step carries" {
                Trail.format
                    {
                        No = 1
                        At = at
                        Machine = "OrderContext"
                        Msg = "Argue\r\nsecond line"
                        Effects = [ "Tell\tError" ]
                        State = "Settled\nworkbench"
                    }
                |> Expect.equal
                    "one line"
                    "#1 10:41:07.311 OrderContext Argue  second line -> Tell Error | Settled workbench"
            }

            test "an id shows its first 8 characters" {
                [ "9bab44df-d8a3-4439-9392-42cac1f1dd92"; "r-1"; "" ]
                |> List.map Trail.Part.shortId
                |> Expect.equal "short ids" [ "9bab44df"; "r-1"; "" ]
            }

            test "a dose type without a name shows its kind alone" {
                [ Continuous " "; Continuous ""; Once "stat" ]
                |> List.map Trail.Part.doseType
                |> Expect.equal "the dose types" [ "continuous"; "continuous"; "once stat" ]
            }

            test "a recalculation shows the request it awaits and the state it keeps" {
                OrderContextState.evaluated pat ctxPicked
                |> OrderContextState.transition (
                    OrderContextMsg.Command(OrderViewCommand.ReCalcScheduleProperty ScheduleProperty.Time, "r-9")
                )
                |> fst
                |> Trail.OrderContext.state
                |> Expect.equal "awaits and recalculating" "Changing ctx-1 awaits r-9 recalculating"
            }

            test "a plan evaluation shows the context in a message, and its id once in an effect" {
                let cmd =
                    OrderPlanCommand.EvaluateContext(
                        OrderPlan.empty,
                        "ctx-1",
                        OrderViewCommand.ResetOrderScenario,
                        ctxPicked
                    )

                [
                    Trail.OrderPlan.msg (
                        OrderPlanMsg.Change(
                            OrderPlanChange.OrderDialogCommand("ctx-1", OrderViewCommand.ResetOrderScenario),
                            "r-3"
                        )
                    )
                    Trail.OrderPlan.effect (OrderPlanEffect.CallPlan(cmd, "r-3"))
                ]
                |> Expect.equal
                    "the lines"
                    [
                        "Change OrderDialogCommand ctx-1 ResetOrderScenario r-3"
                        "CallPlan EvaluateContext ctx-1 ResetOrderScenario r-3"
                    ]
            }

            test "a page's change to the plan reads by what it wants" {
                [
                    Trail.OrderPlan.msg (OrderPlanMsg.Change(OrderPlanChange.Add(ctxPicked, [||]), "r-1"))
                    Trail.OrderPlan.msg (OrderPlanMsg.Change(OrderPlanChange.Remove [| "c-1"; "c-2" |], "r-3"))
                ]
                |> Expect.equal
                    "the lines"
                    [
                        "Change Add ctx-1 pain/paracetamol/oral 0 scenarios 0 linked r-1"
                        "Change Remove 2 r-3"
                    ]
            }

            test "a norm set or reset reads by the name of its total" {
                [ OrderPlanChange.SetNorm Fixtures.volume; OrderPlanChange.ResetNorm "energie" ]
                |> List.map Trail.Part.change
                |> Expect.equal "the names" [ "SetNorm volume"; "ResetNorm energie" ]
            }

            test "a lanes step reads as the step of its machine" {
                Trail.lanes 7 at (Lanes.LanesStep.Signing(SigningMsg.SessionEnded, SigningState.idle, []))
                |> Trail.format
                |> Expect.equal "the line" "#7 10:41:07.311 Signing SessionEnded -> none | Idle"

                let session = SessionState.anonymous

                Trail.lanes 3 at (Lanes.LanesStep.Session(SessionMsg.Resume, session, []))
                |> Expect.equal "the session's step" (Trail.session 3 at SessionMsg.Resume (session, []))
            }

            test "a slot taken out reads as its removal" {
                Trail.lanes 3 at (Lanes.LanesStep.SlotRemoved "s-1")
                |> Trail.format
                |> Expect.equal "the line" "#3 10:41:07.311 Slot s-1 Removed -> none | gone"
            }

            test "the trail keeps the newest lines, oldest first" {
                [ "a"; "b"; "c" ]
                |> List.fold (fun lines line -> Trail.append 2 line lines) []
                |> Expect.equal "the newest two" [ "b"; "c" ]
            }

            testList
                "no line shows an identity, a PIN, a code, a token or a free text"
                [
                    let token = Some(OpenedToken "secret-token")

                    let signed =
                        { SessionMachineTests.signedVersion with
                            PatientData = pat
                            PatientIdentity = Some identity
                        }

                    let user: UserContext =
                        {
                            UserId = "u-1"
                            DisplayName = "Dr. Bakker"
                            Role = UserRole.Prescriber
                        }

                    let opened: SessionOpened =
                        {
                            User = Some user
                            PatientContext =
                                Some
                                    {
                                        PatientId = "1234"
                                        PatientIdentity = Some identity
                                        PatientData = Some pat
                                    }
                            OpenedToken = token
                            KeyThumbprint = Some "thumb"
                            Head = None
                        }

                    let lines =
                        [
                            Trail.Session.msg (SessionMsg.SupplyPin("code-987", "1234"))
                            Trail.Session.msg (
                                SessionMsg.SignatureRenewedToken(OpenedToken "secret-token", pat, signed)
                            )
                            Trail.Session.msg (SessionMsg.PinAnswered(Ok(PinOutcome.Opened opened)))
                            Trail.Session.effect (SessionEffect.CallSupplyPin("code-987", "1234"))
                            Trail.Session.view (
                                SessionView.Enrolling(
                                    {
                                        DisplayName = "Jan Jansen"
                                        MailHint = "j***@hospital.nl"
                                    },
                                    None
                                )
                            )
                            Trail.Signing.msg (SigningMsg.ConfirmPin("1234", "key-1"))
                            Trail.Signing.effect (
                                SigningEffect.CallSubmit(OrderPlan.empty, "secret-token", "1234", "key-1")
                            )
                            Trail.Signing.effect (
                                SigningEffect.RenewSessionToken(OpenedToken "secret-token", pat, signed)
                            )
                            Trail.OrderContext.msg (
                                OrderContextMsg.Command(
                                    OrderViewCommand.SetArgumentationProperty "Jan Jansen weighs more",
                                    "r-1"
                                )
                            )
                            Trail.OrderPlan.msg (
                                OrderPlanMsg.Change(
                                    OrderPlanChange.OrderDialogCommand(
                                        "ctx-1",
                                        OrderViewCommand.SetArgumentationProperty "Jan Jansen weighs more"
                                    ),
                                    "r-1"
                                )
                            )
                        ]

                    for line in lines do
                        test line {
                            for secret in secrets do
                                line.Contains secret |> Expect.isFalse $"no %s{secret}"
                        }
                ]

            test "a load reads by its name, an answer by its size, never an error text" {
                let state, effects =
                    LoaderMachine.LoaderState.initial
                    |> LoaderMachine.transition (LoaderMachine.LoaderMsg.Start Loads.Load.Localization)

                Trail.loader 1 at (LoaderMachine.LoaderMsg.Start Loads.Load.Localization) (state, effects)
                |> Trail.format
                |> Expect.equal
                    "the start"
                    "#1 10:41:07.311 Loader Start Localization -> FetchLocalization | out Localization"

                let landed =
                    LoaderMachine.LoaderMsg.Landed(LoaderMachine.Landing.Localization(Error "connection refused"))

                Trail.loader 2 at landed (state |> LoaderMachine.transition landed)
                |> Trail.format
                |> Expect.equal
                    "the failure"
                    "#2 10:41:07.311 Loader Landed Localization Error -> none | failed Localization"

                LoaderMachine.Landing.Localization(Ok [||])
                |> Trail.Loader.landing
                |> Expect.equal "an answer" "Localization Ok 0 rows"
                LoaderMachine.LoaderState.initial
                |> Trail.Loader.state
                |> Expect.equal "nothing asked" "nothing asked"
            }

            test "the server check and the drug names read by what they did, never an error text" {
                let check = LoaderMachine.LoaderMsg.ServerChecked(Error "connection refused")

                let state, effects =
                    LoaderMachine.LoaderState.initial
                    |> LoaderMachine.transition LoaderMachine.LoaderMsg.CheckServer
                    |> fst
                    |> LoaderMachine.transition check

                Trail.loader 1 at check (state, effects)
                |> Trail.format
                |> Expect.equal
                    "the failed check"
                    "#1 10:41:07.311 Loader ServerChecked Error -> RequestFailed Server, CheckServerLater 5s | server down"

                let failed = LoaderMachine.LoaderMsg.Landed(LoaderMachine.Landing.DrugNames(None, Error [| "down" |]))

                let state, effects =
                    state
                    |> LoaderMachine.transition (LoaderMachine.LoaderMsg.Start Loads.Load.DrugNames)
                    |> fst
                    |> LoaderMachine.transition failed

                Trail.loader 2 at failed (state, effects)
                |> Trail.format
                |> Expect.equal
                    "the failed names"
                    "#2 10:41:07.311 Loader Landed DrugNames no token Error -> AskAgainLater DrugNames 3s | drug names failed 1; server down"

                LoaderMachine.LoaderEffect.Alert Alert.Alert.DrugNamesNotLoaded
                |> Trail.Loader.effect
                |> Expect.equal "the alert" "Alert DrugNamesNotLoaded"
            }

            test "the pages read by how many choices they hold, never their text" {
                let shown = LoaderMachine.LoaderMsg.PageShown Page.Page.Parenteralia

                Trail.loader 1 at shown (LoaderMachine.LoaderState.initial |> LoaderMachine.transition shown)
                |> Trail.format
                |> Expect.equal
                    "the page shown"
                    "#1 10:41:07.311 Loader PageShown Parenteralia -> FetchDrugNames, FetchParenteralia 0 choices | out Parenteralia, DrugNames"

                LoaderMachine.LoaderEffect.SeedWorkbench
                    {
                        Source = SeedSource.Formulary
                        Indication = None
                        Generic = Some "paracetamol"
                        Route = Some "oraal"
                        Form = None
                        DoseType = None
                    }
                |> Trail.Loader.effect
                |> Expect.equal "the seed" "SeedWorkbench formulary 2 choices"
            }

            test "the interactions read by their check and counts, never the drug names" {
                let check = LoaderMachine.LoaderMsg.CheckInteractions [ "a"; "b" ]

                Trail.loader 1 at check (LoaderMachine.LoaderState.initial |> LoaderMachine.transition check)
                |> Trail.format
                |> Expect.equal
                    "the check"
                    "#1 10:41:07.311 Loader CheckInteractions 2 drugs -> FetchInteractions check 1 2 drugs | out Interactions; interaction check 1"

                LoaderMachine.Landing.Interactions(1, None, Error [| "down" |])
                |> Trail.Loader.landing
                |> Expect.equal "the failure" "Interactions check 1 no token Error"

                LoaderMachine.LoaderEffect.Alert(Alert.Alert.InteractionsFound 3)
                |> Trail.Loader.effect
                |> Expect.equal "the alert" "Alert InteractionsFound 3"
            }

            test "the admin read by what it did, never the password, the token or an error text" {
                let login = AdminMachine.AdminMsg.Login "secret"

                Trail.admin 1 at login (AdminMachine.AdminState.initial |> AdminMachine.transition login)
                |> Trail.format
                |> Expect.equal
                    "the login"
                    "#1 10:41:07.311 Admin Login -> ValidatePassword attempt 1 | logged out; attempt 1"

                AdminMachine.Landing.LogFiles(Error [| "Invalid token" |])
                |> Trail.Admin.landing
                |> Expect.equal "the failure" "LogFiles Error"

                AdminMachine.AdminEffect.FetchLogFiles "token"
                |> Trail.Admin.effect
                |> Expect.equal "the call" "FetchLogFiles"
            }

            test "an upload reads by the name of the file, never the token, a warning or an error text" {
                let file: AdminMachine.PickedFile =
                    {
                        Name = "GenPRES rules.xlsx"
                        SizeBytes = 1L
                        Content = null
                    }

                AdminMachine.AdminEffect.Upload(1, "token", ResourceFileKind.Rules, file)
                |> Trail.Admin.effect
                |> Expect.equal "the call" "Upload attempt 1 rules GenPRES rules.xlsx"

                AdminMachine.Landing.Upload(1, file, Ok [| "rows are hidden" |])
                |> Trail.Admin.landing
                |> Expect.equal "the warning" "Upload attempt 1 GenPRES rules.xlsx Ok 1 warnings"

                AdminMachine.Landing.Upload(1, file, Error [| "incomplete" |])
                |> Trail.Admin.landing
                |> Expect.equal "the refusal" "Upload attempt 1 GenPRES rules.xlsx Error"
            }

            test "the lanes' alerts and the plan's answer read by their case" {
                SessionEffect.Alert(
                    Alert.Alert.PatientDataChanged
                        {
                            Orders = 5
                            Marked = 2
                        }
                )
                |> Trail.Session.effect
                |> Expect.equal "the summary, counts only" "Alert PatientDataChanged 5 orders 2 marked"

                SessionEffect.Alert Alert.Alert.CloseFailed
                |> Trail.Session.effect
                |> Expect.equal "the session's alert" "Alert CloseFailed"

                OrderPlanEffect.TellPatientDataChanged
                    {
                        Orders = 5
                        Marked = 2
                    }
                |> Trail.OrderPlan.effect
                |> Expect.equal "the summary, counts only" "TellPatientDataChanged 5 orders 2 marked"

                LoaderMachine.LoaderMsg.PatientExpected
                |> Trail.Loader.msg
                |> Expect.equal "the loader told" "PatientExpected"

                OrderPlanEffect.PatientDataNotFollowed
                |> Trail.OrderPlan.effect
                |> Expect.equal "the plan did not follow" "PatientDataNotFollowed"

                PatientMachine.PatientMsg.PlanNotFollowed
                |> Trail.Patient.msg
                |> Expect.equal "the patient machine told so" "PlanNotFollowed"

                OrderPlanEffect.TellAnswered
                |> Trail.OrderPlan.effect
                |> Expect.equal "the plan's answer" "TellAnswered"

                OrderPlanEffect.OrderAdded None
                |> Trail.OrderPlan.effect
                |> Expect.equal "the order prescribed landed" "OrderAdded"

                OrderContextEffect.TellNotApplied OrderContextRefusal.NoAdjustedDose
                |> Trail.OrderContext.effect
                |> Expect.equal "the change not applied, with its reason" "TellNotApplied NoAdjustedDose"

                OrderContextEffect.TellNotApplied OrderContextRefusal.NoDoseFitsTime
                |> Trail.OrderContext.effect
                |> Expect.equal "the rate step not applied, with its reason" "TellNotApplied NoDoseFitsTime"

                Alert.Alert.ChangeNotApplied OrderContextRefusal.NotSolved
                |> Trail.Part.alert
                |> Expect.equal "the alert, with its reason" "ChangeNotApplied NotSolved"

                OrderContextRefusal.MeasurementMissing
                |> Trail.Part.contextRefusal
                |> Expect.equal "the missing measurement" "MeasurementMissing"
            }

            test "the patient data given again shows the change and nothing out" {
                let landed =
                    PatientMachineTests.Fixtures.changing "r-1"
                    |> PatientMachine.PatientState.transition (
                        PatientMachine.PatientMsg.Answered("r-1", Ok PatientMachineTests.Fixtures.answered)
                    )
                    |> fst

                let again = PatientMachine.PatientMsg.Changed(Some PatientMachineTests.Fixtures.answered, "r-2")

                Trail.patient 1 at again (landed |> PatientMachine.PatientState.transition again)
                |> Trail.format
                |> Expect.equal
                    "the line"
                    "#1 10:41:07.311 Patient Changed patient 10.0 y est 32.0 kg est 140 cm gender unknown r-2 -> none | patient 10.0 y est 32.0 kg est 140 cm gender unknown"
            }

            test "the shell read by its page and what shows over it, never a url's patient" {
                let chosen = ShellMachine.ShellMsg.PageChosen(Page.Page.Formulary, false)

                Trail.shell 1 at chosen (ShellMachine.ShellState.initial |> ShellMachine.transition chosen)
                |> Trail.format
                |> Expect.equal
                    "the page chosen"
                    "#1 10:41:07.311 Shell PageChosen Formulary logged out -> PageShown Formulary | Formulary; Nederlands; disclaimer"

                ShellMachine.ShellMsg.ServerErrorRaised(ServerErrorPolicy.ErrorSource.OrderPlan, [| "down" |])
                |> Trail.Shell.msg
                |> Expect.equal "the failure" "ServerErrorRaised OrderPlan"
            }

            test "a dropped client message says so, never the patient data" {
                Client.ClientStep.Dropped(Client.ClientMsg.PanelCleared "p-1")
                |> Trail.client 1 at
                |> Trail.format
                |> Expect.equal "the line" "#1 10:41:07.311 Client PanelCleared p-1 dropped -> none | unchanged"
            }

            test "a client step is the line of the part that took it" {
                let chosen = ShellMachine.ShellMsg.PageChosen(Page.Page.Formulary, false)
                let shell, effects = ShellMachine.ShellState.initial |> ShellMachine.transition chosen

                Trail.client 1 at (Client.ClientStep.Shell(chosen, shell, effects))
                |> Expect.equal "the shell's line" (Trail.shell 1 at chosen (shell, effects))
            }

            test "a url change read by what it carries, never its values or its token" {
                let url =
                    { Url.none with
                        Page = Some Page.Page.Prescribe
                        Patient = Some Informedica.GenPRES.Shared.Models.PatientData.empty
                        Launch = Some(Url.LaunchUrl.Launch(Launch "secret"))
                    }

                let check: ShellMachine.UrlCheck =
                    {
                        SigningUnderWay = false
                        Out = []
                        UnsignedWork = true
                        Launched = false
                    }

                ShellMachine.ShellMsg.UrlChanged([ "session"; "?launch=secret" ], url, check)
                |> Trail.Shell.msg
                |> Expect.equal "the change" "UrlChanged page Prescribe language none patient launch (unsigned work)"
            }

            test "every machine names itself" {
                let plan = OrderPlanState.noPatientData
                let signing = SigningState.idle
                let session = SessionState.anonymous

                [
                    Trail.orderPlan 1 at OrderPlanMsg.RestoreField (plan, []) |> _.Machine
                    Trail.signing 2 at SigningMsg.Cancel (signing, []) |> _.Machine
                    Trail.session 3 at SessionMsg.Resume (session, []) |> _.Machine
                ]
                |> Expect.equal "the machines" [ "OrderPlan"; "Signing"; "Session" ]
            }
        ]


[<Tests>]
let offerCountTests =
    test "an answer reads with the number of offers it carries" {
        OrderContextResponse.Evaluated(ctx, [| ctxPicked |])
        |> Trail.OrderContext.response
        |> fun line -> line.EndsWith " 1 offers"
        |> Expect.isTrue "one offer"
    }


[<Tests>]
let exampleTests =
    test "a patient, an answer, a pick and a refusal read as four lines" {
        [
            OrderContextMsg.PatientDataChanged(Some pat, "r-1")
            OrderContextMsg.Answered("r-1", Ok(OrderContextResponse.Evaluated(ctx, [||])))
            OrderContextMsg.Command(OrderViewCommand.SetNthFilterProperty(OrderContext.Generic, 0), "r-2")
            OrderContextMsg.Answered("r-2", Ok(OrderContextResponse.Refused(ctxPicked, OrderContextRefusal.NoProducts)))
        ]
        |> List.mapFold
            (fun (no, state) msg ->
                let state', effects = OrderContextState.transition msg state
                let line =
                    Trail.orderContext no (at.AddSeconds(float no)) msg (state', effects)
                    |> Trail.format
                line, (no + 1, state')
            )
            (1, OrderContextState.noPatientData)
        |> fst
        |> Expect.equal
            "the lines"
            [
                "#1 10:41:08.311 OrderContext PatientDataChanged patient 3.0 y 14.0 kg no height gender unknown r-1 -> CallContext ClearAllFilterProperty workbench r-1 | Changing workbench awaits r-1"
                "#2 10:41:09.311 OrderContext Answered r-1 Ok Evaluated workbench no picks 0 scenarios 0 offers -> SyncPages | Settled workbench"
                "#3 10:41:10.311 OrderContext Command SetNthFilterProperty Generic nth=0 r-2 -> CallContext SetNthFilterProperty Generic nth=0 workbench r-2 | Changing workbench awaits r-2"
                "#4 10:41:11.311 OrderContext Answered r-2 Ok Refused ctx-1 pain/paracetamol/oral 0 scenarios NoProducts -> SyncPages | Refused ctx-1 NoProducts"
            ]
    }


/// A scenario on the line: the plan fixtures' scenario with its component.
module ScenarioLine =

    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures

    let one = { scenario "order-0001-abcd" "paracetamol" with Component = Some "paracetamol" }

    let ctxOne =
        { OrderContext.empty with
            Id = "ctx-1"
            Filter = { OrderContext.empty.Filter with Generic = Some "paracetamol" }
            Scenarios = [| one |]
        }


    [<Tests>]
    let tests =
        testList
            "Trail scenario"
            [
                test "a scenario shows its order id and its component" {
                    Trail.Part.scenario one
                    |> Expect.equal "the scenario" "order-00 cmp paracetamol"
                }

                test "a scenario without a component says none" {
                    { one with Component = None }
                    |> Trail.Part.scenario
                    |> Expect.equal "none" "order-00 cmp none"
                }

                test "a context with one scenario shows it" {
                    Trail.Part.context ctxOne
                    |> Expect.equal "the context" "ctx-1 paracetamol 1 scenario order-00 cmp paracetamol"
                }

                test "a context with several scenarios shows their count" {
                    { ctxOne with Scenarios = [| one; one |] }
                    |> Trail.Part.context
                    |> Expect.equal "the count" "ctx-1 paracetamol 2 scenarios"
                }

                test "a context without scenarios reads as before" {
                    { ctxOne with Scenarios = [||] }
                    |> Trail.Part.context
                    |> Expect.equal "as before" "ctx-1 paracetamol 0 scenarios"
                }

                test "a scenario's texts never show" {
                    { one with Prescription = [| [| TextBlock.Valid [| TextItem.Normal "Jan Jansen" |] |] |] }
                    |> Trail.Part.scenario
                    |> _.Contains("Jan Jansen")
                    |> Expect.isFalse "no text"
                }
            ]


[<Tests>]
let pharmacyTests =
    testList
        "Trail pharmacy"
        [
            test "a preview, a refused send and its confirmation read as lines" {
                [
                    PharmacyMsg.Open PharmacyFixtures.head
                    PharmacyMsg.Choose(PharmacySet.Nicu, "r-1")
                    PharmacyMsg.Answered(
                        "r-1",
                        Ok(PharmacyResponse.Preview(PharmacyFixtures.files, [| PharmacyFixtures.sentBefore |]))
                    )
                    PharmacyMsg.Show 1
                    PharmacyMsg.Send "r-2"
                    PharmacyMsg.Answered(
                        "r-2",
                        PharmacyFixtures.refused (PharmacyRefusal.AlreadySent [| PharmacyFixtures.sentBefore |])
                    )
                    PharmacyMsg.Send "r-3"
                    PharmacyMsg.SessionEnded
                    PharmacyMsg.Answered("r-3", Error "down")
                ]
                |> List.mapFold
                    (fun state msg ->
                        let next, effects = PharmacyState.transition msg state

                        Lanes.LanesStep.Pharmacy(msg, next, effects) |> Trail.lanes 1 at |> Trail.format, next
                    )
                    PharmacyState.Closed
                |> fst
                |> List.map (fun line -> line.Replace("#1 10:41:07.311 Pharmacy ", ""))
                |> Expect.equal
                    "the lines"
                    [
                        "Open v2 -> none | Open v2 Choosing"
                        "Choose Nicu r-1 -> CallPreview plan-2 Nicu r-1 | Open v2 Making Nicu r-1"
                        "Answered r-1 Ok Preview 2 documents 1 earlier -> none | Open v2 Made Nicu 2 documents shown 0 NotSent"
                        "Show 1 -> none | Open v2 Made Nicu 2 documents shown 1 NotSent"
                        "Send r-2 -> CallSend plan-2 Nicu r-2 | Open v2 Made Nicu 2 documents shown 1 Sending r-2"
                        "Answered r-2 Ok Refused AlreadySent 1 earlier -> none | Open v2 Made Nicu 2 documents shown 1 AskingConfirmation 1 earlier"
                        "Send r-3 -> CallSend plan-2 Nicu confirmed r-3 | Open v2 Made Nicu 2 documents shown 1 Sending r-3"
                        "SessionEnded -> none | SendingAfterSessionEnd r-3"
                        "Answered r-3 Error -> TellOutcome OutcomeUnknown, LogError | Closed"
                    ]
            }

            test "no line shows a user, the content of a document or an error text" {
                let record = { PharmacyFixtures.sentBefore with SentBy = "Dr. Bakker" }
                let earlier = PharmacyRefusal.AlreadySent [| record |]
                let notSent = PharmacyRefusal.NotSent "Dr. Bakker"

                let head = { PharmacyFixtures.head with By = { PharmacyFixtures.user with DisplayName = "Dr. Bakker" } }

                let files =
                    [|
                        {
                            PharmacyPdf.FileName = "Dr. Bakker.pdf"
                            Content = [| 77uy |]
                        }
                    |]

                let documents =
                    {
                        Set = PharmacySet.Picu
                        Files = files
                        Shown = 0
                        Earlier = [| record |]
                    }

                [
                    Trail.Pharmacy.msg (PharmacyMsg.Open head)
                    Trail.Pharmacy.msg (PharmacyMsg.Answered("r-1", Ok(PharmacyResponse.Preview(files, [| record |]))))
                    Trail.Pharmacy.msg (PharmacyMsg.Answered("r-1", Error "Dr. Bakker"))
                    Trail.Pharmacy.effect (PharmacyEffect.LogError "Dr. Bakker")
                    Trail.Pharmacy.effect (PharmacyEffect.TellOutcome(PharmacySending.Refused notSent))
                    Trail.Pharmacy.state (PharmacyState.Open(head, PharmacyPhase.NotMade(PharmacySet.Picu, notSent)))
                    Trail.Pharmacy.state (
                        PharmacyState.Open(
                            head,
                            PharmacyPhase.Made(documents, PharmacySending.AskingConfirmation [| record |])
                        )
                    )
                    Trail.Part.alert (Alert.Alert.PharmacyRefused earlier)
                    Trail.Part.alert (Alert.Alert.PharmacyRefused notSent)
                ]
                |> List.filter (fun line -> line.Contains "Bakker" || line.Contains "77")
                |> Expect.isEmpty "no such line"
            }

            test "every phase, outcome and alert has its own description" {
                let documents = { PharmacyFixtures.documents with Set = PharmacySet.Picu }
                let made sending = PharmacyPhase.Made(documents, sending) |> Trail.Pharmacy.phase

                [
                    Trail.Pharmacy.msg PharmacyMsg.Close
                    PharmacyPhase.NotMade(PharmacySet.Picu, PharmacyRefusal.NoOrders)
                    |> Trail.Pharmacy.phase
                    PharmacyPhase.MakingFailed PharmacySet.Picu |> Trail.Pharmacy.phase
                    made PharmacySending.Sent
                    PharmacyRefusal.NoOrders |> PharmacySending.Refused |> made
                    made PharmacySending.OutcomeUnknown
                    Trail.Part.alert Alert.Alert.PharmacySent
                    Trail.Part.alert (Alert.Alert.PharmacyRefused PharmacyRefusal.NoOrders)
                    Trail.Part.alert Alert.Alert.PharmacyOutcomeUnknown
                ]
                |> Expect.equal
                    "the descriptions"
                    [
                        "Close"
                        "NotMade Picu NoOrders"
                        "MakingFailed Picu"
                        "Made Picu 2 documents shown 0 Sent"
                        "Made Picu 2 documents shown 0 Refused NoOrders"
                        "Made Picu 2 documents shown 0 OutcomeUnknown"
                        "PharmacySent"
                        "PharmacyRefused NoOrders"
                        "PharmacyOutcomeUnknown"
                    ]
            }

            test "every refusal has its own description" {
                let refusals =
                    [
                        PharmacyRefusal.NotLoaded
                        PharmacyRefusal.InactiveTab
                        PharmacyRefusal.NoSignedVersion
                        PharmacyRefusal.NotTheShownVersion
                        PharmacyRefusal.NoPatientIdentity
                        PharmacyRefusal.NoWeight
                        PharmacyRefusal.NoOrders
                        PharmacyRefusal.IncompleteOrders [| "a"; "b" |]
                        PharmacyRefusal.MissingValue("morfine", PharmacyValue.Rate)
                        PharmacyRefusal.AlreadySent [| PharmacyFixtures.sentBefore |]
                        PharmacyRefusal.NotSent "down"
                    ]

                refusals
                |> List.map Trail.Part.pharmacyRefusal
                |> Expect.equal
                    "the descriptions"
                    [
                        "NotLoaded"
                        "InactiveTab"
                        "NoSignedVersion"
                        "NotTheShownVersion"
                        "NoPatientIdentity"
                        "NoWeight"
                        "NoOrders"
                        "IncompleteOrders 2"
                        "MissingValue morfine"
                        "AlreadySent 1 earlier"
                        "NotSent"
                    ]
            }
        ]
