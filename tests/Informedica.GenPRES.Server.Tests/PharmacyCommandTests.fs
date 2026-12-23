/// The preview and the send of the pharmacy documents through the pharmacy command of the API.
module Informedica.GenPRES.Server.Tests.PharmacyCommandTests

open System
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.Logging.Lib
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Api
open Informedica.GenOrder.Lib.Types
open ServerApi
open PharmacyDocumentTests
open Informedica.GenPRES.Server.Tests.TestHelpers
open Informedica.GenPRES.Server.Tests.PreparationProtocolPdfTests
open Informedica.GenPRES.Server.Tests.PharmacySendingTests

module Formulary = Informedica.GenPRES.Shared.Models.Formulary
module StubAdapters = StubAdapterTests.StubAdapters
module CorePatient = Informedica.GenCore.Lib.Patients.Patient
module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData


let user = AgeOnRequestTests.prescriber


/// The token of the tab that has the session.
let token = Some(OpenedToken "opened-1")


/// The EHR reading of the session: the patient of the cases in the bed of the cases.
let ehrPatient =
    { CorePatient.create (Some ProtocolCases.identity) CorePatientData.unknown with Bed = Some ProtocolCases.bed }


/// The answer of the session port for an open session of the user, None for an anonymous session, on the head.
let foundFor user head =
    SessionLookup.Found
        {
            User = user
            PatientId = Some ProtocolCases.identity.Id
            EhrPatient = Some ehrPatient
            OpenedToken = token
            KeyThumbprint = None
            Head = head
            Act = SessionAct.Signed
        }


/// The answer of the session port for an open session of the prescriber on the head.
let foundWith head = foundFor (Some user) head


/// The answer of the session port for a session that shows the version of the identified patient.
let showing version =
    StoredVersion.Readable(version, Some ProtocolCases.identity)
    |> Some
    |> foundWith


/// 17 September 2026 at 15:50:44 UTC, the print time of the cases in UTC.
let utcNow = DateTime(2026, 9, 17, 15, 50, 44)


/// Makes an environment with a new outbox, a new record of sends and the answer of the session port.
let envOf lookup =
    let outbox = StubPharmacy.make ()

    outbox,
    { StubAdapters.makeEnv
          (StubAdapters.formularyAlwaysOk Formulary.empty)
          (StubAdapters.orderContextAlwaysOk StubAdapterTests.emptyCtx) with
        session = { StubAdapters.sessionNone with find = fun _ -> async { return lookup } }
        pharmacy = outbox.port
        solutionRules = fun _ -> PicuCases.rulesC
        productLabel = ProtocolCases.productLabel
        utcNow = fun () -> utcNow
        localTime = LocalDate.localTime (LocalDate.defaultZone ())
    }


/// Runs the command for a browser with the session id in its cookie, or without a cookie for None. The command starts
/// on this thread, so it needs no free thread of the pool. Raises a TimeoutException when the command never ends.
let runWith id env cmd =
    let answer =
        cmd
        |> PharmacyCommand.processCmd env (StubAdapterTests.BoundTests.cookieOf id)
        |> Async.StartImmediateAsTask

    answer.WaitAsync(hangLimit).GetAwaiter().GetResult()


/// Runs the command for the browser with the session cookie.
let run env cmd = runWith (Some "s-1") env cmd


let preview set = PharmacyCommand.Preview("plan-3", set, token)

let send set = PharmacyCommand.Send("plan-3", set, false, token)

let sendAgain set = PharmacyCommand.Send("plan-3", set, true, token)


/// The record of a send by the user at the time of the environment.
let recordOf set =
    {
        Set = set
        SentBy = user.DisplayName
        SentAt = utcNow
    }


/// Checks that a preview and a send are both refused with the refusal, and that nothing is sent or recorded.
let refusesBoth refusal set (outbox: StubPharmacy.Outbox, env) =
    [ preview set; send set ]
    |> List.map (run env)
    |> Expect.equal "both refused" (refusal |> PharmacyResponse.Refused |> List.replicate 2)

    outbox.sent () |> Expect.isEmpty "nothing sent"

    env.pharmacySends.sendsOf "plan-3"
    |> Async.RunSynchronously
    |> Expect.isEmpty "nothing recorded"


[<Tests>]
let pharmacyCommandTests =
    testList
        "PharmacyCommand.processCmd"
        [
            test "a preview returns the documents of the set and sends nothing" {
                let outbox, env = nicuVersion.Value |> showing |> envOf

                match preview PharmacySet.Nicu |> run env with
                | PharmacyResponse.Preview(pdfs, earlier) ->
                    pdfs
                    |> Array.map (fun pdf -> pdf.FileName, pdf.Content |> readPdf |> fst)
                    |> Expect.equal
                        "the files with their titles"
                        [|
                            "werkbrief.pdf", "Werkbrief 1234567"
                            "vtgm-1.pdf", "VTGM alprostadil 1234567"
                            "vtgm-2.pdf", "VTGM adrenaline 1234567"
                        |]

                    earlier |> Expect.isEmpty "no earlier sends"
                | other -> failtest $"expected a preview, got %A{other}"

                outbox.sent () |> Expect.isEmpty "nothing sent"
            }

            for name, set, documentSet, version in
                [
                    "NICU", PharmacySet.Nicu, PharmacyDocumentSet.Nicu, nicuVersion
                    "PICU", PharmacySet.Picu, PharmacyDocumentSet.Picu, picuVersion
                ] do
                test $"the %s{name} documents are the same in a preview and a send, with both times in hospital time" {
                    let outbox, env = version.Value |> showing |> envOf

                    let expected =
                        { version.Value with SignedAt = ProtocolCases.signedAt.AddHours 2.0 }
                        |> sentPages documentSet

                    match preview set |> run env with
                    | PharmacyResponse.Preview(pdfs, _) ->
                        pdfs
                        |> Array.toList
                        |> List.map (_.Content >> readPdf >> snd)
                        |> (=) expected
                        |> Expect.isTrue "the pages of the preview"
                    | other -> failtest $"expected a preview, got %A{other}"

                    send set |> run env |> Expect.equal "sent" PharmacyResponse.Sent

                    outbox.sent ()
                    |> List.collect _.Files
                    |> List.map (_.Content >> readPdf >> snd)
                    |> (=) expected
                    |> Expect.isTrue "the pages that are sent"
                }

            for name, ehr in
                [
                    "without an EHR reading", None
                    "with an EHR reading without a bed", Some { ehrPatient with Bed = None }
                ] do
                test $"a session %s{name} gives documents without a bed" {
                    let lookup =
                        match picuVersion.Value |> showing with
                        | SessionLookup.Found session -> SessionLookup.Found { session with EhrPatient = ehr }
                        | other -> other

                    let expected =
                        { picuVersion.Value with SignedAt = ProtocolCases.signedAt.AddHours 2.0 }
                        |> PharmacySending.filesOf
                            ProtocolCases.productLabel
                            PicuCases.rulesC
                            ProtocolCases.printedAt
                            ProtocolCases.identity
                            ""
                            PharmacyDocumentSet.Picu
                        |> Result.map (List.map (_.Content >> readPdf >> snd))

                    match preview PharmacySet.Picu |> run (lookup |> envOf |> snd) with
                    | PharmacyResponse.Preview(pdfs, _) ->
                        pdfs
                        |> Array.toList
                        |> List.map (_.Content >> readPdf >> snd)
                        |> Ok
                        |> (=) expected
                        |> Expect.isTrue "the pages of the preview"
                    | other -> failtest $"expected a preview, got %A{other}"
                }

            test "the solution rules are those of the patient of the version" {
                let mutable asked = []
                let _, env = picuVersion.Value |> showing |> envOf

                let env =
                    { env with
                        solutionRules =
                            fun pat ->
                                asked <- pat :: asked
                                PicuCases.rulesC
                    }

                preview PharmacySet.Picu |> run env |> ignore
                asked |> Expect.equal "the patient data" [ picuVersion.Value.Plan.PatientData ]
            }

            test "a send delivers a single message and is recorded with the user and the time in UTC" {
                let outbox, env = picuVersion.Value |> showing |> envOf

                send PharmacySet.Picu |> run env |> Expect.equal "sent" PharmacyResponse.Sent

                outbox.sent ()
                |> List.map _.Subject
                |> Expect.equal "the message" [ "GenPRES PICU TPN, versie 3" ]

                env.pharmacySends.sendsOf "plan-3"
                |> Async.RunSynchronously
                |> Expect.equal
                    "the record"
                    [
                        {
                            VersionId = "plan-3"
                            DocumentSet = PharmacyDocumentSet.Picu
                            SentBy =
                                {
                                    UserId = user.UserId
                                    DisplayName = user.DisplayName
                                }
                            SentAt = utcNow
                        }
                    ]
            }

            test "a Reader may send, and the send is recorded with the name of the Reader" {
                let reader =
                    { user with
                        DisplayName = "Reader"
                        Role = UserRole.Reader
                    }

                let outbox, env =
                    StoredVersion.Readable(picuVersion.Value, Some ProtocolCases.identity)
                    |> Some
                    |> foundFor (Some reader)
                    |> envOf

                send PharmacySet.Picu |> run env |> Expect.equal "sent" PharmacyResponse.Sent
                outbox.sent () |> Expect.hasLength "one message" 1

                env.pharmacySends.sendsOf "plan-3"
                |> Async.RunSynchronously
                |> List.map _.SentBy.DisplayName
                |> Expect.equal "the Reader" [ "Reader" ]
            }

            test "a second send of the same set is refused with the earlier send until it is confirmed" {
                let outbox, env = picuVersion.Value |> showing |> envOf

                [ send; send; sendAgain ]
                |> List.map (fun cmd -> cmd PharmacySet.Picu |> run env)
                |> Expect.equal
                    "sent, refused, sent"
                    [
                        PharmacyResponse.Sent
                        [| recordOf PharmacySet.Picu |]
                        |> PharmacyRefusal.AlreadySent
                        |> PharmacyResponse.Refused
                        PharmacyResponse.Sent
                    ]

                outbox.sent () |> Expect.hasLength "two messages" 2
            }

            testTask "of two sends of the same set at the same time, one is sent and the other is refused" {
                // An id of its own, so that no other test uses the same lock.
                let id = "plan-overlap"
                let outbox, env = { picuVersion.Value with Id = id } |> showing |> envOf
                let accept = TaskCompletionSource TaskCreationOptions.RunContinuationsAsynchronously

                let env =
                    { env with
                        pharmacy =
                            {
                                deliver =
                                    fun message ->
                                        async {
                                            do! accept.Task |> Async.AwaitTask
                                            return! outbox.port.deliver message
                                        }
                            }
                    }

                // Runs on this thread until the send has to wait, for the pharmacy or for the other send.
                let start () =
                    PharmacyCommand.Send(id, PharmacySet.Picu, false, token)
                    |> PharmacyCommand.processCmd env (StubAdapterTests.BoundTests.cookieOf (Some "s-1"))
                    |> Async.StartImmediateAsTask

                let first = start ()
                let second = start ()
                accept.SetResult()

                let! (answers: PharmacyResponse[]) = (Task.WhenAll [| first; second |]).WaitAsync hangLimit

                answers
                |> Expect.equal
                    "sent, refused"
                    [|
                        PharmacyResponse.Sent
                        [| recordOf PharmacySet.Picu |]
                        |> PharmacyRefusal.AlreadySent
                        |> PharmacyResponse.Refused
                    |]

                outbox.sent () |> Expect.hasLength "one message" 1
            }

            test "a send can follow a send that raised an exception" {
                let id = "plan-raised"
                let outbox, env = { picuVersion.Value with Id = id } |> showing |> envOf

                let sendWith env =
                    PharmacyCommand.Send(id, PharmacySet.Picu, false, token) |> run env

                let failing =
                    { env with
                        pharmacy = { deliver = fun _ -> async { return raise (InvalidOperationException "no route") } }
                    }

                (fun () -> sendWith failing |> ignore)
                |> Expect.throwsT<InvalidOperationException> "raised"

                sendWith env |> Expect.equal "sent" PharmacyResponse.Sent
                outbox.sent () |> Expect.hasLength "one message" 1
            }

            test "a send of the other set needs no confirmation, and a preview shows the sends of both sets" {
                let _, env = nicuVersion.Value |> showing |> envOf

                [ PharmacySet.Nicu; PharmacySet.Picu ]
                |> List.map (send >> run env)
                |> Expect.equal "both sent" [ PharmacyResponse.Sent; PharmacyResponse.Sent ]

                match preview PharmacySet.Nicu |> run env with
                | PharmacyResponse.Preview(_, earlier) ->
                    earlier
                    |> Expect.equal "both sends" [| recordOf PharmacySet.Nicu; recordOf PharmacySet.Picu |]
                | other -> failtest $"expected a preview, got %A{other}"
            }

            test "a send that the pharmacy does not accept is refused with the reason and not recorded" {
                let _, env = picuVersion.Value |> showing |> envOf
                let env = { env with pharmacy = Adapters.pharmacyDisabled }

                send PharmacySet.Picu
                |> run env
                |> Expect.equal
                    "refused"
                    ("this server has no route to the pharmacy"
                     |> PharmacyRefusal.NotSent
                     |> PharmacyResponse.Refused)

                env.pharmacySends.sendsOf "plan-3"
                |> Async.RunSynchronously
                |> Expect.isEmpty "nothing recorded"
            }

            test "a send that cannot be recorded is answered as sent, and a warning is logged" {
                let warnings = ResizeArray()
                let outbox, env = picuVersion.Value |> showing |> envOf

                let env =
                    { env with
                        logger =
                            {
                                Log = fun event -> warnings.Add(event.Level, $"%A{event.Message}")
                                Enabled = fun _ -> true
                            }
                        pharmacySends =
                            { env.pharmacySends with
                                record = fun _ -> async { return raise (TimeoutException "the store is down") }
                            }
                    }

                send PharmacySet.Picu |> run env |> Expect.equal "sent" PharmacyResponse.Sent
                outbox.sent () |> Expect.hasLength "one message" 1

                match warnings |> Seq.toList with
                | [ (level, message) ] ->
                    level |> Expect.equal "a warning" Level.Warning
                    message |> Expect.stringContains "the version" "plan-3"
                    message |> Expect.stringContains "the reason" "the store is down"
                | other -> failtest $"expected one warning, got %A{other}"
            }

            test "nothing is shown or sent while the rules are not loaded" {
                let outbox, env = picuVersion.Value |> showing |> envOf

                (outbox, { env with requireLoaded = fun () -> Some [| "not loaded" |] })
                |> refusesBoth PharmacyRefusal.NotLoaded PharmacySet.Picu
            }

            test "nothing is shown or sent without the cookie of a session" {
                let outbox, env = picuVersion.Value |> showing |> envOf

                [ preview PharmacySet.Picu; send PharmacySet.Picu ]
                |> List.map (runWith None env)
                |> Expect.equal
                    "both refused"
                    (PharmacyRefusal.NoSignedVersion |> PharmacyResponse.Refused |> List.replicate 2)

                outbox.sent () |> Expect.isEmpty "nothing sent"
            }

            let unreadable =
                StoredVersion.Unreadable
                    {
                        Id = "plan-3"
                        No = 3
                        PatientId = ProtocolCases.identity.Id
                        Base = None
                        SignedBy = picuVersion.Value.SignedBy
                        SignedAt = ProtocolCases.signedAt
                        Identity = Some ProtocolCases.identity
                        Reason = "newer structure"
                    }

            for name, lookup in
                [
                    "without an open session", SessionLookup.NotFound
                    "for an ended session", SessionLookup.Ended SessionEnding.Idle
                    "for an anonymous session",
                    StoredVersion.Readable(picuVersion.Value, Some ProtocolCases.identity)
                    |> Some
                    |> foundFor None
                    "for a session without a signed version", foundWith None
                    "for a signed version that cannot be read", foundWith (Some unreadable)
                ] do
                test $"nothing is shown or sent %s{name}" {
                    envOf lookup |> refusesBoth PharmacyRefusal.NoSignedVersion PharmacySet.Picu
                }

            let signed = picuVersion.Value |> showing

            for name, lookup, opened in
                [
                    "with the token of another tab", signed, Some(OpenedToken "opened-0")
                    "without a token", signed, None
                    "when another tab has a session without a signed version",
                    foundWith None,
                    Some(OpenedToken "opened-0")
                ] do
                test $"nothing is shown or sent for a tab %s{name}" {
                    let outbox, env = envOf lookup

                    [
                        PharmacyCommand.Preview("plan-3", PharmacySet.Picu, opened)
                        PharmacyCommand.Send("plan-3", PharmacySet.Picu, true, opened)
                    ]
                    |> List.map (run env)
                    |> Expect.equal
                        "both refused"
                        (PharmacyRefusal.InactiveTab |> PharmacyResponse.Refused |> List.replicate 2)

                    outbox.sent () |> Expect.isEmpty "nothing sent"
                }

            test "another version than the session shows is refused" {
                { picuVersion.Value with Id = "plan-4" }
                |> showing
                |> envOf
                |> refusesBoth PharmacyRefusal.NotTheShownVersion PharmacySet.Picu
            }

            test "a version of a patient without an identity is refused" {
                StoredVersion.Readable(picuVersion.Value, None)
                |> Some
                |> foundWith
                |> envOf
                |> refusesBoth PharmacyRefusal.NoPatientIdentity PharmacySet.Picu
            }

            test "a version without an order for the set is refused" {
                versionOf [ (OrderCategory.Medication, solvedInfusion.Value) ]
                |> showing
                |> envOf
                |> refusesBoth PharmacyRefusal.NoOrders PharmacySet.Picu
            }
        ]


[<Tests>]
let toRefusalTests =
    testList
        "PharmacyCommand.toRefusal"
        [
            test "each reason why a document cannot be made keeps its generics and its value" {
                [
                    PharmacyDocumentError.NoOrders PharmacyDocumentKind.Tpn
                    PharmacyDocumentError.IncompleteOrders [| "adrenaline"; "morfine" |]
                    PharmacyDocumentError.MissingValue("adrenaline", DocumentValue.Rate)
                    PharmacyDocumentError.NoWeight
                ]
                |> List.map PharmacyCommand.toRefusal
                |> Expect.equal
                    "the refusals"
                    [
                        PharmacyRefusal.NoOrders
                        PharmacyRefusal.IncompleteOrders [| "adrenaline"; "morfine" |]
                        PharmacyRefusal.MissingValue("adrenaline", PharmacyValue.Rate)
                        PharmacyRefusal.NoWeight
                    ]
            }

            test "each value has the case with the same name" {
                [
                    DocumentValue.Component
                    DocumentValue.Substance
                    DocumentValue.Volume
                    DocumentValue.Rate
                    DocumentValue.VolumePerDay
                    DocumentValue.ProductVolume
                    DocumentValue.ComponentVolume
                    DocumentValue.SubstanceQuantity
                    DocumentValue.ProductConcentration
                    DocumentValue.Dose
                ]
                |> List.filter (fun value -> $"%A{value}" <> $"%A{value |> PharmacyCommand.toValue}")
                |> Expect.isEmpty "no other name"
            }
        ]


[<Tests>]
let appEnvTests =
    let envWith rules =
        TestProviders.SolutionRulesProvider(rules, [||])
        |> TestProviders.Adapters.makeAppEnv

    testList
        "AppEnv for the pharmacy commands"
        [
            test "the solution rules are filtered for the patient" {
                let forLocation location =
                    { PicuCases.rulesC[0] with PatientCategory.Location = Some location }

                let env = [| forLocation "UMCU"; forLocation "PMC" |] |> envWith

                { LetterCases.ofWeight 10m with Location = Some "PMC" }
                |> env.solutionRules
                |> Array.map _.PatientCategory.Location
                |> Expect.equal "the rule of the location" [| Some "PMC" |]
            }

            test "the label of a product is the G-Standaard label of its GPK" {
                [ "86"; "0"; "paracetamol"; "" ]
                |> List.map (envWith [||]).productLabel
                |> Expect.equal "the label" [ Some "PILOCARP 10MG/ML OOGDR HCL"; None; None; None ]
            }

            test "the local time is the time in the hospital time zone, in summer and in winter" {
                [ DateTime(2026, 9, 17, 15, 50, 44); DateTime(2026, 12, 22, 23, 30, 0) ]
                |> List.map (envWith [||]).localTime
                |> Expect.equal
                    "two hours and one hour later"
                    [ DateTime(2026, 9, 17, 17, 50, 44); DateTime(2026, 12, 23, 0, 30, 0) ]
            }
        ]
