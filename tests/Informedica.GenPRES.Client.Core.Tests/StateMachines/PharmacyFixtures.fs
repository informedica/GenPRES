/// The pharmacy dialog states the machine and policy tests share.
module Informedica.GenPRES.Client.Core.Tests.StateMachines.PharmacyFixtures

open Informedica.GenPRES.Client.Core.StateMachines
open System
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open PharmacyMachine


let user =
    {
        UserId = "u"
        DisplayName = "Stub Prescriber"
        Role = UserRole.Prescriber
    }

let head =
    {
        Id = "plan-2"
        No = 2
        By = user
        SignedAt = DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc)
    }

let sentBefore =
    {
        Set = PharmacySet.Nicu
        SentBy = "Stub Reader"
        SentAt = DateTime(2026, 12, 22, 13, 5, 0, DateTimeKind.Utc)
    }

let files =
    [| "werkbrief.pdf"; "vtgm-1.pdf" |]
    |> Array.map (fun name ->
        {
            PharmacyPdf.FileName = name
            Content = [| 1uy |]
        }
    )

let documents =
    {
        Set = PharmacySet.Nicu
        Files = files
        Shown = 0
        Earlier = [| sentBefore |]
    }

let opened phase = PharmacyState.Open(head, phase)
let made sending = PharmacyPhase.Made(documents, sending) |> opened
let making = PharmacyPhase.Making(PharmacySet.Nicu, "r-1") |> opened
let sending = PharmacySending.Sending "r-1" |> made
let asking = PharmacySending.AskingConfirmation [| sentBefore |] |> made
let transition = PharmacyState.transition
let refused refusal = Ok(PharmacyResponse.Refused refusal)

/// The states of the open dialog without documents on screen.
let statesWithoutDocuments =
    [
        opened PharmacyPhase.Choosing
        making
        PharmacyPhase.NotMade(PharmacySet.Nicu, PharmacyRefusal.NoOrders) |> opened
        PharmacyPhase.MakingFailed PharmacySet.Nicu |> opened
    ]

/// Every kind of state without a send under way in the open dialog.
let idleStates =
    statesWithoutDocuments
    @ [
        made PharmacySending.NotSent
        asking
        made PharmacySending.Sent
        PharmacyRefusal.NotSent "down" |> PharmacySending.Refused |> made
        made PharmacySending.OutcomeUnknown
    ]
