module Informedica.GenPRES.Client.Core.Tests.MachinePolicies.PharmacyPolicyTests

open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Helpers
open Informedica.GenPRES.Client.Core.StateMachines
open Informedica.GenPRES.Client.Core.MachinePolicies
open Informedica.GenPRES.Client.Core.Tests.StateMachines.PharmacyFixtures
open Microsoft.FSharp.Reflection
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open SessionMachine
open PharmacyMachine


/// A translator that shows which term was asked for.
let named (term: Terms) = $"<{term}>"
let english = PharmacyPolicy.english
let phaseOf state =
    match state with
    | PharmacyState.Open(_, phase) -> phase
    | _ -> failtest "the dialog is not open"

let sentLine =
    $"NICU: Werkbrief and VTGM, sent by Stub Reader on %s{TextFormat.dateTime sentBefore.SentAt}"


[<Tests>]
let tests =
    testList
        "PharmacyPolicy"
        [
            test "every pharmacy term has an English text" {
                for case in FSharpType.GetUnionCases typeof<Terms> do
                    if case.Name.StartsWith "Pharmacy " then
                        FSharpValue.MakeUnion(case, [||])
                        |> unbox<Terms>
                        |> english
                        |> Expect.notEqual case.Name case.Name
            }

            test "the term of a value has the name of the value" {
                for case in FSharpType.GetUnionCases typeof<PharmacyValue> do
                    let term =
                        FSharpValue.MakeUnion(case, [||])
                        |> unbox<PharmacyValue>
                        |> PharmacyPolicy.valueTerm

                    $"{term}".Replace(" ", "")
                    |> Expect.equal case.Name $"PharmacyValue%s{case.Name}"
            }

            test "a refusal without details has a sentence of its own" {
                for refusal, term in
                    [
                        PharmacyRefusal.NotLoaded, Terms.``Pharmacy Refusal Not Loaded``
                        PharmacyRefusal.NoSignedVersion, Terms.``Pharmacy Refusal No Signed Version``
                        PharmacyRefusal.NotTheShownVersion, Terms.``Pharmacy Refusal Not Shown Version``
                        PharmacyRefusal.NoPatientIdentity, Terms.``Pharmacy Refusal No Patient Identity``
                        PharmacyRefusal.NoWeight, Terms.``Pharmacy Refusal No Weight``
                        PharmacyRefusal.NoOrders, Terms.``Pharmacy Refusal No Orders``
                    ] do
                    refusal
                    |> PharmacyPolicy.refusalSentence named
                    |> Expect.equal $"%A{refusal}" (named term)
            }

            test "a refusal names the orders, the value, the earlier sends or the reason" {
                for refusal, expected in
                    [
                        PharmacyRefusal.IncompleteOrders [| "morfine"; "dopamine" |],
                        "These orders are not complete: morfine, dopamine."
                        PharmacyRefusal.MissingValue("morfine", PharmacyValue.Rate),
                        "The order morfine has no single value for: rate."
                        PharmacyRefusal.AlreadySent [| sentBefore |], $"These documents were sent before: %s{sentLine}."
                        PharmacyRefusal.NotSent "no connection", "The documents were not sent: no connection"
                        PharmacyRefusal.InactiveTab, "Another tab took this session over. Continue in that tab."
                    ] do
                    refusal
                    |> PharmacyPolicy.refusalSentence english
                    |> Expect.equal $"%A{refusal}" expected
            }

            test "the title names the version and the signer" {
                head
                |> PharmacyPolicy.title english
                |> Expect.equal "title" "Send to the pharmacy: version 2, signed by Stub Prescriber"
            }

            test "the warning about unsigned changes shows only when there are differences" {
                head
                |> PharmacyPolicy.unsignedChanges named [||]
                |> Expect.isNone "no differences"

                head
                |> PharmacyPolicy.unsignedChanges english [| () |]
                |> Option.exists (fun s -> s.Contains "Only signed version 2 is sent")
                |> Expect.isTrue "names the version"
            }

            test "the status follows the phase" {
                let made sending = PharmacyPhase.Made(documents, sending)

                for phase, expected in
                    [
                        PharmacyPhase.Choosing, Some(PharmacyPolicy.Status.Info "Choose the documents to show.")
                        PharmacyPhase.Making(PharmacySet.Nicu, "r-1"),
                        Some(PharmacyPolicy.Status.Info "The documents are being made.")
                        PharmacyPhase.NotMade(PharmacySet.Nicu, PharmacyRefusal.NoWeight),
                        Some(PharmacyPolicy.Status.Error "The patient has no weight.")
                        PharmacyPhase.MakingFailed PharmacySet.Nicu,
                        Some(PharmacyPolicy.Status.Error "The documents could not be made. Try again.")
                        made PharmacySending.NotSent, None
                        made (PharmacySending.Sending "r-1"),
                        Some(PharmacyPolicy.Status.Info "The documents are being sent.")
                        made (PharmacySending.AskingConfirmation [| sentBefore |]),
                        Some(
                            PharmacyPolicy.Status.Warning
                                $"These documents were sent before: %s{sentLine}. Send them again?"
                        )
                        made PharmacySending.Sent,
                        Some(PharmacyPolicy.Status.Success "The documents were sent to the pharmacy.")
                        made (PharmacySending.Refused(PharmacyRefusal.NotSent "down")),
                        Some(PharmacyPolicy.Status.Error "The documents were not sent: down")
                        made PharmacySending.OutcomeUnknown,
                        Some(PharmacyPolicy.Status.Error(english Terms.``Pharmacy Send Failed``))
                    ] do
                    phase |> PharmacyPolicy.status english |> Expect.equal $"%A{phase}" expected
            }

            test "the send button shows exactly when the machine sends" {
                for state in sending :: idleStates do
                    let _, effects = transition (PharmacyMsg.Send "r-9") state

                    phaseOf state
                    |> PharmacyPolicy.sendTerm
                    |> Option.isSome
                    |> Expect.equal $"%A{state}" (effects |> List.isEmpty |> not)

                phaseOf asking
                |> PharmacyPolicy.sendTerm
                |> Expect.equal "again" (Some Terms.``Pharmacy Send Again``)
            }

            test "the chosen set and a send under way are read from the phase" {
                for state in sending :: idleStates do
                    let phase = phaseOf state

                    let set =
                        match phase with
                        | PharmacyPhase.Choosing -> None
                        | _ -> Some PharmacySet.Nicu

                    phase |> PharmacyPolicy.chosenSet |> Expect.equal $"set of %A{phase}" set

                    phase
                    |> PharmacyPolicy.isSending
                    |> Expect.equal $"sending of %A{phase}" (state = sending)
            }

            test "the dialog opens for the signed version of the open session" {
                let session =
                    {
                        User = Some user
                        PatientContext = None
                        OpenedToken = Some(OpenedToken "t")
                        KeyThumbprint = None
                        Head =
                            Some
                                {
                                    Head = head
                                    PatientId = "p"
                                    Base = None
                                    OrderContexts = [||]
                                    Norms = [||]
                                    PatientData = Informedica.GenPRES.Shared.Models.PatientData.empty
                                    PatientIdentity = None
                                    Verified = true
                                }
                    }

                let versionToOpen = PharmacyPolicy.versionToOpen

                // the dialog opens, makes the documents of a set, sends them and closes; the version stays the same,
                // so that the page with the button does not change
                let states =
                    [
                        PharmacyMsg.Open head
                        PharmacyMsg.Choose(PharmacySet.Nicu, "r-1")
                        PharmacyMsg.Answered("r-1", Ok(PharmacyResponse.Preview(files, [| sentBefore |])))
                        PharmacyMsg.Send "r-2"
                        PharmacyMsg.Answered("r-2", Ok PharmacyResponse.Sent)
                        PharmacyMsg.Close
                    ]
                    |> List.scan (fun state msg -> state |> transition msg |> fst) PharmacyState.Closed

                states
                |> List.distinct
                |> List.length
                |> Expect.equal "every message changes the state" 6

                for state in states do
                    state
                    |> versionToOpen (SessionView.Open session)
                    |> Expect.equal $"%A{state}" (Some head)

                versionToOpen (SessionView.Open { session with Head = None }) PharmacyState.Closed
                |> Expect.isNone "nothing signed"

                versionToOpen (SessionView.Open session) (PharmacyState.SendingAfterSessionEnd "r-1")
                |> Expect.isNone "an earlier send still runs"

                versionToOpen (SessionView.Ended SessionEnding.InactiveTab) PharmacyState.Closed
                |> Expect.isNone "no session"
            }

            test "only an inactive tab gives a notice for the session" {
                refused PharmacyRefusal.InactiveTab
                |> PharmacyPolicy.notice
                |> Expect.equal "ended" (Some(RecordNotice.Ended SessionEnding.InactiveTab))

                for answer in [ refused PharmacyRefusal.NoOrders; Ok PharmacyResponse.Sent; Error "down" ] do
                    answer |> PharmacyPolicy.notice |> Expect.isNone $"%A{answer}"
            }
        ]
