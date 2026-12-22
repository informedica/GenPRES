module Informedica.GenPRES.Client.Core.Tests.StateMachines.PharmacyMachineTests

open Informedica.GenPRES.Client.Core.StateMachines
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open PharmacyMachine
open PharmacyFixtures


[<Tests>]
let tests =
    testList
        "PharmacyState.transition"
        [
            test "Open opens the dialog without a chosen set, only when it is closed" {
                transition (PharmacyMsg.Open head) PharmacyState.Closed
                |> Expect.equal "opened" (opened PharmacyPhase.Choosing, [])

                for state in sending :: PharmacyState.SendingAfterSessionEnd "r-1" :: idleStates do
                    transition (PharmacyMsg.Open { head with Id = "other" }) state
                    |> Expect.equal $"%A{state}" (state, [])
            }

            test "Choose asks for the documents of the set, from every state without a send under way" {
                for state in idleStates do
                    transition (PharmacyMsg.Choose(PharmacySet.Picu, "r-2")) state
                    |> Expect.equal
                        $"%A{state}"
                        (opened (PharmacyPhase.Making(PharmacySet.Picu, "r-2")),
                         [ PharmacyEffect.CallPreview("plan-2", PharmacySet.Picu, "r-2") ])
            }

            test "the answer to the preview shows the first document with the earlier sends" {
                transition (PharmacyMsg.Answered("r-1", Ok(PharmacyResponse.Preview(files, [| sentBefore |])))) making
                |> Expect.equal "made" (made PharmacySending.NotSent, [])
            }

            test "a refused preview shows the refusal and a failed preview is logged" {
                transition (PharmacyMsg.Answered("r-1", refused PharmacyRefusal.NoWeight)) making
                |> Expect.equal
                    "refused"
                    (opened (PharmacyPhase.NotMade(PharmacySet.Nicu, PharmacyRefusal.NoWeight)), [])

                transition (PharmacyMsg.Answered("r-1", Error "down")) making
                |> Expect.equal
                    "failed"
                    (opened (PharmacyPhase.MakingFailed PharmacySet.Nicu), [ PharmacyEffect.LogError "down" ])

                transition (PharmacyMsg.Answered("r-1", Ok PharmacyResponse.Sent)) making
                |> Expect.equal "not an answer to a preview" (opened (PharmacyPhase.MakingFailed PharmacySet.Nicu), [])
            }

            test "an answer to another request changes nothing" {
                for state in
                    PharmacyState.Closed
                    :: sending
                    :: PharmacyState.SendingAfterSessionEnd "r-1"
                    :: idleStates do
                    for answer in
                        [
                            Ok PharmacyResponse.Sent
                            Ok(PharmacyResponse.Preview(files, [||]))
                            Error "down"
                        ] do
                        transition (PharmacyMsg.Answered("r-old", answer)) state
                        |> Expect.equal $"%A{state} %A{answer}" (state, [])
            }

            test "Show shows a document that exists, also during a send" {
                for sending in [ PharmacySending.NotSent; PharmacySending.Sending "r-1" ] do
                    transition (PharmacyMsg.Show 1) (made sending)
                    |> Expect.equal "second" (opened (PharmacyPhase.Made({ documents with Shown = 1 }, sending)), [])

                    for index in [ -1; 2 ] do
                        transition (PharmacyMsg.Show index) (made sending)
                        |> Expect.equal $"%i{index}" (made sending, [])
            }

            test "only the send that answers the question is confirmed" {
                for before, confirmed in
                    [
                        PharmacySending.NotSent, false
                        PharmacySending.AskingConfirmation [| sentBefore |], true
                        PharmacySending.Refused(PharmacyRefusal.NotSent "down"), false
                        PharmacySending.OutcomeUnknown, false
                    ] do
                    transition (PharmacyMsg.Send "r-1") (made before)
                    |> Expect.equal
                        $"%A{before}"
                        (sending, [ PharmacyEffect.CallSend("plan-2", PharmacySet.Nicu, confirmed, "r-1") ])
            }

            test "nothing is sent without documents on screen, or when they were just sent" {
                for state in PharmacyState.Closed :: made PharmacySending.Sent :: statesWithoutDocuments do
                    transition (PharmacyMsg.Send "r-2") state
                    |> Expect.equal $"%A{state}" (state, [])
            }

            test "the answer to a send shows how it ended" {
                for answer, expected, effects in
                    [
                        Ok PharmacyResponse.Sent, PharmacySending.Sent, []
                        refused (PharmacyRefusal.AlreadySent [| sentBefore |]),
                        PharmacySending.AskingConfirmation [| sentBefore |],
                        []
                        refused (PharmacyRefusal.NotSent "down"),
                        PharmacySending.Refused(PharmacyRefusal.NotSent "down"),
                        []
                        Error "lost", PharmacySending.OutcomeUnknown, [ PharmacyEffect.LogError "lost" ]
                        // not an answer to a send, so it is never shown as sent
                        Ok(PharmacyResponse.Preview(files, [||])), PharmacySending.OutcomeUnknown, []
                    ] do
                    transition (PharmacyMsg.Answered("r-1", answer)) sending
                    |> Expect.equal $"%A{answer}" (made expected, effects)
            }

            test "during a send the dialog stays open and takes no other choice or send" {
                for msg in
                    [
                        PharmacyMsg.Close
                        PharmacyMsg.Choose(PharmacySet.Picu, "r-2")
                        PharmacyMsg.Send "r-2"
                    ] do
                    transition msg sending |> Expect.equal $"%A{msg}" (sending, [])
            }

            test "Close and the end of the session close the dialog" {
                for state in idleStates do
                    for msg in [ PharmacyMsg.Close; PharmacyMsg.SessionEnded ] do
                        transition msg state
                        |> Expect.equal $"%A{msg} %A{state}" (PharmacyState.Closed, [])
            }

            test "the user is told how a send ended after the session ended" {
                let ended, effects = transition PharmacyMsg.SessionEnded sending
                (ended, effects)
                |> Expect.equal "waits" (PharmacyState.SendingAfterSessionEnd "r-1", [])

                transition PharmacyMsg.SessionEnded ended
                |> Expect.equal "still waits" (ended, [])

                transition (PharmacyMsg.Answered("r-1", Ok PharmacyResponse.Sent)) ended
                |> Expect.equal "sent" (PharmacyState.Closed, [ PharmacyEffect.TellOutcome PharmacySending.Sent ])

                // the dialog is closed, so the user is not asked for a confirmation
                let alreadySent = PharmacyRefusal.AlreadySent [| sentBefore |]

                transition (PharmacyMsg.Answered("r-1", refused alreadySent)) ended
                |> Expect.equal
                    "sent before"
                    (PharmacyState.Closed, [ PharmacyEffect.TellOutcome(PharmacySending.Refused alreadySent) ])

                transition (PharmacyMsg.Answered("r-1", Error "lost")) ended
                |> Expect.equal
                    "unknown"
                    (PharmacyState.Closed,
                     [
                         PharmacyEffect.TellOutcome PharmacySending.OutcomeUnknown
                         PharmacyEffect.LogError "lost"
                     ])
            }
        ]
