/// The helpers the tests of the server share: the session callback composed from the members the server calls, the
/// mappers that build a version of the record, and the count of the options of an order context.
module Informedica.GenPRES.Server.Tests.TestHelpers

open System
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
open ServerApi
// Opened last, so an unqualified case name refers to the contract case.
open Informedica.GenPRES.Shared.Types

module ModelTotals = Informedica.GenPRES.Shared.Models.Totals


/// The time after which a test stops waiting for work that never ends. It only keeps a fault from blocking the test
/// run: a slow machine or a busy thread pool must not reach it, so it is far longer than any work of a test.
let hangLimit = TimeSpan.FromMinutes 5.


/// The session machine members the tests compose from the members the server calls.
module Session =

    /// The Session functions over the ports: each runs the reads the session port runs before it, at once, and then
    /// the function on the values read.
    module Ports =

        let ehrOf (ehrPatients: EhrPatientPort) (keys: Session.ReadKeys option) =
            keys
            |> Option.bind (fun k -> ehrPatients.read k.PatientId |> Async.RunSynchronously)

        let standingOf standing (keys: Session.ReadKeys option) =
            keys |> Option.bind (fun k -> standing k.Identity |> Async.RunSynchronously)


        /// Handles the callback from the identity provider: redeems the code, asks the registry and reads the EHR
        /// patient of an active launch, then runs redeem and openAfterRedeem on one state.
        let callback now newId newCode codeMac redeemCode standing (ehrPatients: EhrPatientPort) send state cb =
            let identity, fresh, ehr =
                match Session.checkCallback now state cb with
                | Session.CallbackCheck.Redeem(record, Some code) ->
                    let identity = redeemCode code |> Async.RunSynchronously
                    let fresh = identity |> Option.bind (standing >> Async.RunSynchronously)

                    let ehr =
                        match fresh with
                        | Some s when s |> Session.isActive record.PatientId ->
                            ehrPatients.read record.PatientId |> Async.RunSynchronously
                        | _ -> None

                    identity, fresh, ehr
                | _ -> None, None, None

            match Session.redeem now identity fresh state cb with
            | Session.Redeemed.Answered(state, result, writes) -> state, result, writes
            | Session.Redeemed.Identified(record, identity, standing) ->
                Session.openAfterRedeem now newId newCode codeMac ehr send (record, identity, standing) state


        /// Sets the PIN of an enrolment with the standing and the EHR patient of the enrolment.
        let supplyPin now newId newSalt codeMac standing ehrPatients send attempt code pin state =
            let keys = Session.enrolmentKeys now attempt state

            Session.supplyPin
                now
                newId
                newSalt
                codeMac
                (keys |> standingOf standing)
                (keys |> ehrOf ehrPatients)
                send
                attempt
                code
                pin
                state


        /// Refreshes a session with the EHR patient of the session.
        let refresh now newId ehrPatients sid state =
            Session.refresh now newId (Session.sessionKeys sid state |> ehrOf ehrPatients) sid state


        /// Issues a challenge with the EHR patient and the standing of the session.
        let challenge now newId digest (ehrPatients: EhrPatientPort) standing sid request state =
            let keys = Session.sessionKeys sid state

            Session.challenge
                now
                newId
                digest
                ehrPatients.patientData
                (keys |> ehrOf ehrPatients)
                (keys |> standingOf standing)
                sid
                request
                state


        /// Commits a signature with the standing of the session.
        let commit zone now newId digest standing send sid signature state =
            let fresh = Session.sessionKeys sid state |> standingOf standing
            Session.commit zone now newId digest fresh send sid signature state


/// The session mappers the tests use to build a version of the record.
module SessionMapper =

    /// Maps a user to the signer of a version; the role is not stored, because only a prescriber signs.
    let signer (user: UserContext) : Signer =
        {
            UserId = user.UserId
            DisplayName = user.DisplayName
        }


    /// Maps a signed order plan to a version on the date today, or returns the errors of an invalid order plan.
    let ofSigned today (signed: SignedOrderPlan) : Result<OrderPlanVersion, Types.DtoError list> =
        ({
            PatientData = signed.PatientData |> Patient.ofModel
            Filtered = [||]
            Contexts = signed.OrderContexts |> Array.map OrderContextMapper.ofModel
            Totals = ModelTotals.empty |> OrderContextMapper.totals
            Norms = signed.Norms |> Array.map OrderContextMapper.norm
        }
        : OrderPlan.Dto.Dto)
        |> OrderPlan.Dto.fromDto today
        |> Result.map (fun plan ->
            {
                Id = signed.Head.Id
                No = signed.Head.No
                PatientId = signed.PatientId
                Base = signed.Base
                SignedBy = signed.Head.By |> signer
                SignedAt = signed.Head.SignedAt
                Plan = plan
                Verified = signed.Verified
                EhrPatient = None
            }
        )


/// The options of an order context the tests count.
module Ctx =

    open Informedica.GenPRES.Shared.Models.OrderContext


    /// What a user picks from: a filter field, the diluents, the components, the scenarios, or the values of an
    /// order variable.
    [<RequireQualifiedAccess>]
    type Options =
        | Filter of FilterField
        | Diluents
        | Components
        | Scenarios
        | Variable of Target


    /// Returns the number of options. For a variable it is 0 when the variable has no values or the context does
    /// not have exactly one scenario.
    let count options (ctx: OrderContext) =
        match options with
        | Options.Filter Indication -> ctx.Filter.Indications.Length
        | Options.Filter Generic -> ctx.Filter.Generics.Length
        | Options.Filter Route -> ctx.Filter.Routes.Length
        | Options.Filter Form -> ctx.Filter.Forms.Length
        | Options.Filter DoseType -> ctx.Filter.DoseTypes.Length
        | Options.Diluents -> ctx.Filter.Diluents.Length
        | Options.Components -> ctx.Filter.Components.Length
        | Options.Scenarios -> ctx.Scenarios.Length
        | Options.Variable target ->
            match ctx.Scenarios with
            | [| sc |] ->
                sc.Order
                |> Target.tryGet target
                |> Option.map (values >> Array.length)
                |> Option.defaultValue 0
            | _ -> 0
