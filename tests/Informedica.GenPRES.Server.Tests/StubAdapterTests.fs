module Informedica.GenPRES.Server.Tests.StubAdapterTests

open System
open System.Threading
open System.Threading.Tasks
open Expecto
open Expecto.Flip
open Informedica.GenForm.Lib
open Informedica.GenPRES.Shared
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open ServerApi
open Informedica.GenPRES.Server.Tests.TestHelpers


module GenOrderTotals = Informedica.GenOrder.Lib.Totals

/// Stub adapters for isolated application-layer testing.
/// No IResourceProvider, no network, no data loading.
/// The machine's members as the tests below read them: the answer without the writes the
/// member also returns now. What each member writes is tested in `SessionWritesTests.fs`.
module Machine =

    let private answered (state, answer, _: ServerApi.Session.Persist list) = state, answer

    let present now newId verify authorizeUrl state launch =
        ServerApi.Session.present now newId verify authorizeUrl state launch |> answered

    let callback now newId newCode codeMac redeem standing ehrPatients send state cb =
        Session.Ports.callback now newId newCode codeMac redeem standing ehrPatients send state cb
        |> answered

    let supplyPin now newId newSalt codeMac standing ehrPatients send attempt code pin state =
        Session.Ports.supplyPin now newId newSalt codeMac standing ehrPatients send attempt code pin state
        |> answered

    let find now id state = ServerApi.Session.find now id state |> answered

    let close now id state = ServerApi.Session.close now id state |> fst

    let touch now sid state = ServerApi.Session.touch now sid state |> fst

    let seen now sid opened state = ServerApi.Session.seen now sid opened state |> answered

    let openVersion now newId sid id state = ServerApi.Session.openVersion now newId sid id state |> answered

    let challenge now newId digest ehrPatients sid request state =
        Session.Ports.challenge now newId digest ehrPatients (fun _ -> async.Return None) sid request state
        |> answered


open Informedica.GenPRES.Server.Tests.TestDates


module StubAdapters =

    let private notStubbed _ = raise (System.NotImplementedException "not stubbed")


    /// The stub EHR read on the day the stub patient is 3650 days old whatever the clock, so that the
    /// ten-year reading the fixtures state is the reading at every date the suites run at.
    let ehrPatients: EhrPatientPort = StubEhrPatient.portAt (fun () -> StubEhrPatient.measuredOn)


    /// An EHR that has nothing for any id.
    let noPatientData: EhrPatientPort = { ehrPatients with read = fun _ -> async.Return None }


    let formularyAlwaysOk (returnForm: Formulary) : FormularyPort =
        {
            getFormulary = fun _ -> async { return Ok returnForm }
            getParenteralia = fun _ -> async { return Ok Parenteralia.empty }
        }


    let formularyAlwaysFails (msgs: string[]) : FormularyPort =
        {
            getFormulary = fun _ -> async { return Error msgs }
            getParenteralia = fun _ -> async { return Error msgs }
        }


    /// The context a stub port answers, from the contract model the test states it in: the
    /// plan context the mapper makes of it, so that the port is typed on the domain and the
    /// tests keep stating the contract model.
    let portContext (ctx: OrderContext) =
        ctx
        |> OrderContextService.parse readAt
        |> Result.defaultWith (fun e -> failtest $"no plan context: %A{e}")


    /// The plan a stub port answers, from the contract model the test states it in; the
    /// counterpart of `portContext` for the order plan port.
    let portPlan (plan: OrderPlan) =
        plan
        |> OrderPlanCommand.parsePlan readAt
        |> Result.defaultWith (fun e -> failtest $"no order plan: %A{e}")


    let orderContextAlwaysOk (returnCtx: OrderContext) : OrderContextPort =
        {
            evaluate = fun _ _ -> async { return Ok(Informedica.GenOrder.Lib.Types.Evaluated(portContext returnCtx)) }
            linkedOrders = fun _ -> async { return Ok [||] }
            totals = fun _ _ -> async { return Ok GenOrderTotals.empty }
            volumeCorrection = fun _ _ _ -> async { return Ok None }
        }


    let orderContextAlwaysFails (msgs: string[]) : OrderContextPort =
        {
            evaluate = fun _ _ -> async { return Error msgs }
            linkedOrders = fun _ -> async { return Error msgs }
            totals = fun _ _ -> async { return Error msgs }
            volumeCorrection = fun _ _ _ -> async { return Error msgs }
        }


    let planAlwaysOk (returnPlan: OrderPlan) : OrderPlanPort =
        let answer = portPlan returnPlan

        {
            recalculate = fun _ -> async { return Ok answer }
            followPatientData = fun _ -> async { return Ok answer }
            evaluateContext = fun _ _ _ _ -> async { return Ok answer }
            addOrderContexts = fun _ _ _ -> async { return Ok answer }
            removeOrderContexts = fun _ _ -> async { return Ok answer }
            openWith = fun _ _ _ -> async { return Ok answer }
            totals = fun _ _ _ -> async { return Ok(GenOrderTotals.empty, None) }
        }


    /// The token a Session stands on now.
    let tokenOf (port: SessionPort) sid =
        async {
            match! port.find sid with
            | SessionLookup.Found opened -> return opened.OpenedToken
            | other -> return failtest $"expected the Session, got %A{other}"
        }


    /// A session port that opens nothing and knows nothing.
    let sessionNone: SessionPort =
        {
            present = fun _ -> async { return LaunchResult.Refused LaunchRefusal.LaunchInvalid }
            callback =
                fun _ ->
                    async { return CallbackResult.Refused(LaunchRefusal.LaunchInvalid, "/#/session?refused=invalid") }
            find = fun _ -> async { return SessionLookup.NotFound }
            patientData = fun _ -> None
            close = fun _ -> async { return () }
            closeTab = fun _ _ -> async { return OnOwnToken.Done() }
            findEnrolment = fun _ -> async { return None }
            supplyPin = fun _ _ _ -> async { return SupplyPinResult.Refused PinRefusal.AttemptExpired }
            dropEnrolment = fun _ -> async { return () }
            challenge = fun _ _ -> async { return SigningOutcome.Refused SigningRefusal.NoSession }
            submit = fun _ _ -> async { return SigningOutcome.Refused SigningRefusal.NoSession }
            seen = fun _ _ -> async { return None }
            openVersion = fun _ _ _ -> async { return OnOwnToken.Done None }
            refresh = fun _ _ -> async { return OnOwnToken.Done None }
            checkTab = fun _ _ -> async { return OnOwnToken.Done() }
        }


    /// An admin port without a secret: every password and every token is refused.
    let adminNone: AdminPort =
        {
            secret = fun () -> None
            demo = true
            now = fun () -> DateTimeOffset.UtcNow
            listLogFiles = fun () -> async { return Ok [||] }
            analyzeLogFile = fun _ -> async { return Ok "" }
            reloadResources = fun () -> async { return Ok() }
        }


    let makeEnv (formulary: FormularyPort) (orderContext: OrderContextPort) : AppEnv =
        {
            formulary = formulary
            orderContext = orderContext
            // the stub platform's patient: a plan without one is no plan to the port
            orderPlan = planAlwaysOk (OrderPlan.create StubEhrPatient.contractPatient [||])
            interaction =
                {
                    checkInteractions = fun _ -> async { return Ok [] }
                    getDrugNames = fun () -> async { return Ok [] }
                }
            admin = adminNone
            requireLoaded = fun () -> None
            departments = fun () -> Informedica.GenForm.Lib.Resources.distinctNames []
            locations = fun () -> [||]
            // no default location
            defaultLocation = None
            emergencyList = fun _ -> [||], [||]
            standardInfusions = fun _ -> [||], [||]
            // no resources: a patient is completed with them only where a test gives them
            patientDataResources = fun () -> None
            today = fun () -> readAt
            pharmacy = Adapters.pharmacyDisabled
            pharmacySends = MemoryPharmacySends.make ()
            solutionRules = fun _ -> [||]
            productLabel = fun _ -> None
            utcNow = fun () -> readAt
            localTime = id
            // the tests run as the demo server does
            session = sessionNone
            demo = true
            logger = Informedica.Logging.Lib.Logging.noOp
        }


    let makeEnvNotLoaded (msgs: string[]) : AppEnv =
        {
            formulary = formularyAlwaysFails [| "not loaded" |]
            orderContext = orderContextAlwaysFails [| "not loaded" |]
            orderPlan =
                {
                    recalculate = fun _ -> async { return Error [| "not loaded" |] }
                    followPatientData = fun _ -> async { return Error [| "not loaded" |] }
                    evaluateContext = fun _ _ _ _ -> async { return Error(OrderPlanFailure.Failed [| "not loaded" |]) }
                    addOrderContexts = fun _ _ _ -> async { return Error [| "not loaded" |] }
                    removeOrderContexts = fun _ _ -> async { return Error [| "not loaded" |] }
                    openWith = fun _ _ _ -> async { return Error [| "not loaded" |] }
                    totals = fun _ _ _ -> async { return Error [| "not loaded" |] }
                }
            interaction =
                {
                    checkInteractions = fun _ -> async { return Error [| "not loaded" |] }
                    getDrugNames = fun () -> async { return Error [| "not loaded" |] }
                }
            admin = adminNone
            requireLoaded = fun () -> Some msgs
            departments = fun () -> Informedica.GenForm.Lib.Resources.distinctNames []
            locations = fun () -> [||]
            // no default location
            defaultLocation = None
            emergencyList = fun _ -> [||], [||]
            standardInfusions = fun _ -> [||], [||]
            patientDataResources = fun () -> None
            today = fun () -> readAt
            pharmacy = Adapters.pharmacyDisabled
            pharmacySends = MemoryPharmacySends.make ()
            solutionRules = fun _ -> [||]
            productLabel = fun _ -> None
            utcNow = fun () -> readAt
            localTime = id
            // the tests run as the demo server does
            session = sessionNone
            demo = true
            logger = Informedica.Logging.Lib.Logging.noOp
        }


open StubAdapters

/// The stub's patient, since the dispatchers refuse a context or a plan whose data is none.
let patient = StubEhrPatient.contractPatient

let emptyCtx = { Models.OrderContext.empty with PatientData = patient }

let emptyPlan = OrderPlan.create patient [||]


let commandRoutingTests =
    testList
        "Stub adapter command routing"
        [

            testAsync "processFormulary dispatches to formulary.getFormulary, typed" {
                let returnForm = { Formulary.empty with Markdown = "stubbed" }

                let env = makeEnv (formularyAlwaysOk returnForm) (orderContextAlwaysOk emptyCtx)

                let! result = FormularyCommand.processCmd env Formulary.empty

                match result with
                | Ok f -> f.Markdown |> Expect.equal "should return stubbed formulary" "stubbed"
                | Error errs -> failtest $"expected Ok, got {errs}"
            }

            testAsync "processParenteralia dispatches to formulary.getParenteralia, typed" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let! result = ParenteraliaCommand.processCmd env Parenteralia.empty

                match result with
                | Ok _ -> ()
                | Error errs -> failtest $"expected Ok, got {errs}"
            }

            testAsync "processOrderContext dispatches to orderContext.evaluate, typed" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let! result =
                    OrderContextCommand.processViewCmd
                        env
                        (Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         emptyCtx)

                match result with
                | Ok _ -> ()
                | Error errs -> failtest $"expected Ok, got {errs}"
            }
        ]


let errorPropagationTests =
    testList
        "Stub adapter error propagation"
        [

            testAsync "processFormulary propagates port error" {
                let env = makeEnv (formularyAlwaysFails [| "test error" |]) (orderContextAlwaysOk emptyCtx)

                let! result = FormularyCommand.processCmd env Formulary.empty

                match result with
                | Error msgs -> msgs |> Expect.equal "should propagate error messages" [| "test error" |]
                | Ok _ -> failtest "expected Error, got Ok"
            }

            testAsync "processOrderContext propagates port error" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysFails [| "ctx error" |])

                let! result =
                    OrderContextCommand.processViewCmd
                        env
                        (Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         emptyCtx)

                match result with
                | Error msgs -> msgs |> Expect.equal "should propagate order context error" [| "ctx error" |]
                | Ok _ -> failtest "expected Error, got Ok"
            }
        ]


/// The gate is Compute.bound's, so the guard is tested through it, over a cookie that names
/// no Session.
let requireLoadedTests =
    let noCookie: SessionCookie =
        {
            read = fun () -> None
            write = ignore
            delete = ignore
        }

    let bound env cmd =
        Compute.bound
            env
            noCookie
            Api.OrderViewCommand.toString
            (fun _ -> Gate.RequiresLoaded)
            (OrderContextCommand.processViewCmd env)
            {
                Opened = None
                Command = cmd
            }

    testList
        "Compute.bound requireLoaded guard"
        [

            testAsync "requireLoaded returns Error when not loaded" {
                let env = makeEnvNotLoaded [| "not ready" |]

                let! result =
                    bound
                        env
                        (Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         emptyCtx)

                match result with
                | Error msgs -> msgs |> Expect.equal "should return requireLoaded error" [| "not ready" |]
                | Ok _ -> failtest "expected Error from requireLoaded, got Ok"
            }

            testAsync "requireLoaded passes when loaded" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let! result =
                    bound
                        env
                        (Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         emptyCtx)

                match result with
                | Ok _ -> ()
                | Error msgs -> failtest $"expected Ok, got Error {msgs}"
            }
        ]


module SessionStubTests =

    open Informedica.GenPRES.Shared.Api


    let lifetime = TimeSpan.FromMinutes 2.0

    let t0 = DateTime(2026, 9, 9, 12, 0, 0, DateTimeKind.Utc)

    /// The date of the clock. The patients of these tests are read on this date.
    let today0 = t0.Date

    let keyA = PublicKey "key-A"
    let keyB = PublicKey "key-B"

    /// A deterministic salt source for the tests.
    let salts (n: int) = Array.init n byte

    /// The state a stub host starts from: the seeded credentials.
    let seeded = Session.initialState (StubCredentials.seed salts)


    /// A paracetamol suppository order from the test scenarios as the contract model carries
    /// it, in a scenario whose order id is the one given: what the domain parses when a plan
    /// is signed, and what the duplicate check tells apart.
    let scenarioWithOrder (id: string) : OrderScenario =
        let order =
            Scenarios.pcmSupp
            |> Informedica.GenOrder.Lib.Medication.toOrderDto Scenarios.testStart
            |> Mappers.Order.mapFromOrderToShared [| "paracetamol" |]

        Informedica.GenPRES.Shared.Models.OrderScenario.create
            "koorts"
            "paracetamol"
            "zetpil"
            "rect"
            (Discontinuous "3-4 x/dag")
            None
            (Some "paracetamol")
            (Some "paracetamol")
            [||]
            [| "paracetamol" |]
            [| "paracetamol" |]
            [| [| Valid [| Normal "paracetamol "; Bold "240 mg" |] |] |]
            [||]
            [||]
            { order with Id = id }
            true
            false
            None
            false
            []
            [||]
            None


    /// A plan over the scenarios given, each in a context of its own, as the plan holds its
    /// orders since the version stores the contexts.
    let planOf pat (scenarios: OrderScenario[]) =
        scenarios
        |> Array.mapi (fun i sc ->
            { OrderContext.empty with
                Id = $"c-{i}"
                PatientData = pat
                Scenarios = [| sc |]
            }
        )
        |> OrderPlan.create pat


    /// The contract model's plan parsed into the domain, as the signing handler does it.
    let parsed (plan: OrderPlan) =
        plan
        |> OrderPlanCommand.parsePlan today0
        |> Result.defaultWith (fun e -> failtest $"no plan: %A{e}")


    /// The contract model's patient parsed into the domain, as the adapters do it.
    let parsePatient (p: PatientData) =
        p
        |> Patient.parse today0
        |> Result.defaultWith (fun e -> failtest $"no patient: %A{e}")


    /// The patient data the stub EHR gives for the stub patient.
    let ehrPatient =
        StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient"
        |> StubAdapters.ehrPatients.patientData


    /// A signed order plan as the record holds it: parsed at load.
    let versionOfSigned (v: SignedOrderPlan) =
        v
        |> SessionMapper.ofSigned today0
        |> Result.defaultWith (fun e -> failtest $"no version: %A{e}")


    /// A signed version as the record holds it: the one literal of the type in these tests,
    /// so that the shape the store keeps changes here alone.
    let versionOf
        (id: string)
        (no: int)
        (by: UserContext)
        (at: DateTime)
        (patientId: string)
        (baseId: string option)
        (contexts: OrderContext[])
        (pat: PatientData)
        (verified: bool)
        : SignedOrderPlan
        =
        {
            Head =
                {
                    Id = id
                    No = no
                    By = by
                    SignedAt = at
                }
            PatientId = patientId
            Base = baseId
            OrderContexts = contexts
            Norms = [||]
            PatientData = pat
            PatientIdentity = None
            Verified = verified
        }


    /// The version `plan-<no>` of a patient, over `plan-<no-1>` after the first, holding no
    /// contexts, signed on the patient data given at the time given, verified.
    let signedAt (patientId: string) (pat: PatientData) (by: UserContext) (no: int) (at: DateTime) =
        versionOf $"plan-{no}" no by at patientId (if no > 1 then Some $"plan-{no - 1}" else None) [||] pat true


    /// A patient's versions as the store keeps them, newest first: parsed at load.
    let storedOf (versions: SignedOrderPlan list) =
        versions |> List.map (fun v -> StoredVersion.Readable(versionOfSigned v, None))


    /// The records of the store: each patient's versions, newest first.
    let recordsOf (entries: (string * SignedOrderPlan list) list) =
        entries
        |> List.map (fun (pid, versions) -> pid, storedOf versions)
        |> Map.ofList


    /// The readable versions the store holds for a patient; none for a patient it has no
    /// record of.
    let versionsOf (patientId: string) (state: Session.State) =
        state.Records
        |> Map.tryFind patientId
        |> Option.defaultValue []
        |> List.choose (fun v ->
            match v with
            | StoredVersion.Readable(v, _) -> Some v
            | StoredVersion.Unreadable _ -> None
        )


    /// The EHR data the stub would have read for the id, with the ward the contract model names,
    /// so that a fixture stated as a contract patient has the EHR data its projection came from.
    let ehrOf (pid: string) (p: PatientData) : Informedica.GenCore.Lib.Patients.Patient =
        let ehr = StubEhrPatient.patient StubEhrPatient.measuredOn pid

        { ehr with
            Data =
                { ehr.Data with
                    Department =
                        p.Department
                        |> Option.map Informedica.GenCore.Lib.Patients.Department.pediatricICU
                        |> Option.defaultValue Informedica.GenCore.Lib.Patients.Department.unknown
                }
        }


    /// A signing challenge as the store holds it: over the digest of the plan of the patient
    /// data and the contexts given, issued over the EHR data the reading came from.
    let challengeOf
        (nonce: string)
        (pat: PatientData)
        (contexts: OrderContext[])
        (reading: PatientData option)
        (expiry: DateTime)
        : Session.Challenge
        =
        {
            Nonce = nonce
            Digest = OrderPlan.create pat contexts |> parsed |> StubDatabase.digest
            EhrPatient = reading |> Option.map (ehrOf "stub-patient")
            Expiry = expiry
        }


    /// A data notice as the store holds it, told over the EHR data the data came from.
    let noticeOf (nonce: string) (data: PatientData option) (expiry: DateTime) : Session.Notice =
        {
            Nonce = nonce
            EhrPatient = data |> Option.map (ehrOf "stub-patient")
            PatientData = data |> Option.map parsePatient
            Expiry = expiry
        }


    /// A Session as the store holds it after an open: the user, the patient and the data shown
    /// for it, the token minted for the id, the version it opened with, seen at t0.
    let sessionOf
        (sid: string)
        (user: UserContext option)
        (patient: (string * PatientData option) option)
        (openedWith: string option)
        : Session.SessionRecord
        =
        {
            Opened =
                {
                    User = user
                    PatientId = patient |> Option.map fst
                    // what the stub would have read at the open: none for no-data
                    EhrPatient =
                        patient
                        |> Option.bind (fun (pid, p) ->
                            if pid = "no-data" then
                                None
                            else
                                p |> Option.map (ehrOf pid)
                        )
                    OpenedToken = Some(OpenedToken $"opened-{sid}")
                    KeyThumbprint = Some "t"
                    Head = None
                    Act = SessionAct.Opened
                }
            Login = user |> Option.map _.UserId
            OpenedWith = openedWith
            OpenedAt = t0
            Seen = t0
        }


    /// The seal key of the tests, and another one.
    let sealKey = LaunchSeal.Key(Array.init LaunchSeal.keyLength byte)

    let otherSealKey = LaunchSeal.Key(Array.init LaunchSeal.keyLength (fun i -> byte (i + 1)))


    /// A Launch sealed under the test key for the stub patient, valid for the lifetime from t0.
    let mintFor nonce pid =
        LaunchSeal.mint
            sealKey
            {
                PatientId = pid
                Nonce = nonce
                Expiry = t0 + lifetime
            }

    let launch1 = mintFor "n-1" "stub-patient"
    let launch2 = mintFor "n-2" "p-2"


    let codeMac = Session.codeMac sealKey


    /// Confirmation codes are numbered, so that a test can name the one that was mailed.
    let codes () =
        let n = ref 0

        fun () ->
            n.Value <- n.Value + 1
            $"%06d{n.Value}"


    /// A port over a store made by `newStore`, with a settable clock, a counting id source, the
    /// seal check bound to the clock, a stub directory of its own and the given outbox.
    let makePortWith (newStore: unit -> StubDatabase.SessionStore) (outbox: StubMail.Outbox) =
        let clock = ref t0
        let count = ref 0

        let directory = StubDirectory.make (fun () -> clock.Value) (fun () -> $"code-{Guid.NewGuid()}")

        let port =
            StubDatabase.makeSessionPortWith
                (newStore ())
                ignore
                TimeZoneInfo.Utc
                Session.defaultIdleLifetime
                (fun () -> clock.Value)
                (fun () ->
                    count.Value <- count.Value + 1
                    $"session-{count.Value}"
                )
                (codes ())
                salts
                codeMac
                (fun launch -> LaunchSeal.verify clock.Value sealKey launch)
                directory.idp
                directory.registry
                StubAdapters.ehrPatients
                (fun () -> None)
                outbox.port
                seeded

        port, clock, directory


    let makePort () =
        makePortWith (fun () -> StubDatabase.inMemory) (StubMail.make ())


    let thumbprintTests =
        testList
            "PublicKey.thumbprint"
            [
                test "RFC 7638 section 3.1 example" {
                    // members deliberately out of order and with whitespace: the thumbprint
                    // covers the required members only, in lexicographic order, unpadded
                    let jwk =
                        """{
                          "kty": "RSA",
                          "n": "0vx7agoebGcQSuuPiLJXZptN9nndrQmbXEps2aiAFbWhM78LhWx4cbbfAAtVT86zwu1RK7aPFFxuhDR1L6tSoc_BJECPebWKRXjBZCiFV4n3oknjhMstn64tZ_2W-5JsGY4Hc5n9yBXArwl93lqt7_RN5w6Cf0h4QyQ5v-65YGjQR0_FDW2QvzqY368QQMicAtaSqzs8KJZgnYb9c7d0zgdAZHzu6qMQvRL5hajrn1n91CbOpbISD08qNLyrdkt-bFTWhAI4vMQFh6WeZu0fM4lFd2NcRwr3XPksINHaQ-G_xBniIqbw0Ls1jF44-csFCur-kEgU8awapJzKnqDKgw",
                          "e": "AQAB",
                          "alg": "RS256",
                          "kid": "2011-04-29"
                        }"""

                    PublicKey jwk
                    |> PublicKey.thumbprint
                    |> Expect.equal "should match the RFC example" "NzbLsXh8uDCcd-6MNwXF4W_7noWXFZAfHkxZsRGC9Xs"
                }

                test "EC key: only crv, kty, x, y count" {
                    let a = PublicKey """{"kty":"EC","crv":"P-256","x":"X","y":"Y","kid":"one"}"""
                    let b = PublicKey """{"y":"Y","x":"X","crv":"P-256","kty":"EC","use":"sig"}"""

                    PublicKey.thumbprint a
                    |> Expect.equal "should ignore order and extra members" (PublicKey.thumbprint b)
                }

                test "text that is not a JWK still gets a stable thumbprint" {
                    PublicKey.thumbprint keyA
                    |> Expect.equal "should be deterministic" (PublicKey.thumbprint keyA)

                    PublicKey.thumbprint keyA
                    |> Expect.notEqual "should differ per key" (PublicKey.thumbprint keyB)
                }
            ]


    /// The hop over the stubs: the session machine, launch, enrolment and credentials, run against the stub adapters.
    module SessionTests =

        let verifyAt (now: DateTime) = LaunchSeal.verify now sealKey
        let launch1 = mintFor "n-1" "patient-1"


        let counter prefix =
            let n = ref 0

            fun () ->
                n.Value <- n.Value + 1
                $"{prefix}-{n.Value}"


        /// A fresh directory and id sources per test.
        let fixture () =
            let ids = counter "id"
            let directory = StubDirectory.make (fun () -> t0) (counter "code")
            ids, directory


        /// Presents, then plays the stub IdP for `choice`, and returns the callback the browser brings.
        let hop (ids: unit -> string) (directory: StubDirectory.Directory) state launch key choice =
            let state, result = Machine.present t0 ids (verifyAt t0) directory.idp.authorizeUrl state (launch, key)

            match result with
            | LaunchResult.RedirectTo(_, st) ->
                let cb =
                    if choice = "none" then
                        {
                            State = st
                            StateCookie = Some st
                            Code = None
                            Error = Some "no-identity"
                        }
                    else
                        {
                            State = st
                            StateCookie = Some st
                            Code = Some(directory.issue choice "patient-1")
                            Error = None
                        }

                state, cb
            | other -> failtest $"expected RedirectTo, got {other}"


        /// The callback at t0 with a throwaway outbox: for the tests that never suspend.
        let run (ids: unit -> string) (directory: StubDirectory.Directory) state cb =
            Machine.callback
                t0
                ids
                (codes ())
                codeMac
                directory.idp.redeem
                directory.registry.standing
                StubAdapters.ehrPatients
                (StubMail.make ()).port.send
                state
                cb


        let presentTests =
            testList
                "Machine.present"
                [
                    test "a sealed Launch is recorded under its nonce and sent to the IdentityProvider" {
                        let ids, d = fixture ()

                        let state, result =
                            Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl seeded (launch1, keyA)

                        match result with
                        | LaunchResult.RedirectTo(url, st) ->
                            url |> Expect.equal "authorize url carries the state" $"/authorize?state={st}"
                            let record = state.Launches["n-1"]
                            record.State |> Expect.equal "same state in the record" st
                            record.PatientId |> Expect.equal "patient" "patient-1"
                            record.Outcome |> Expect.isNone "no outcome yet"
                        | other -> failtest $"expected RedirectTo, got {other}"
                    }

                    test "the same key while the hop is open gets the same redirect (Rule 2, retry)" {
                        let ids, d = fixture ()

                        let state, first =
                            Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl seeded (launch1, keyA)

                        let state2, again =
                            Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl state (launch1, keyA)

                        again |> Expect.equal "same redirect" first
                        state2 |> Expect.equal "same state" state
                    }

                    test "another key is spent" {
                        let ids, d = fixture ()

                        let state, _ = Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl seeded (launch1, keyA)

                        let _, other = Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl state (launch1, keyB)

                        other |> Expect.equal "spent" (LaunchResult.Refused LaunchRefusal.LaunchSpent)
                    }

                    test "after the hop opened, the same key gets the opened Session (Rule 2)" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"
                        let state, opened = run ids d state cb

                        let _, again = Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl state (launch1, keyA)

                        match opened, again with
                        | CallbackResult.Opened(id, _), LaunchResult.Opened(id', session) ->
                            id' |> Expect.equal "same session" id

                            session.User
                            |> Option.map _.DisplayName
                            |> Expect.equal "user" (Some "Prescriber A")
                        | other -> failtest $"expected Opened twice, got {other}"
                    }

                    test "not sealed, or expired: refused and nothing recorded" {
                        let ids, d = fixture ()

                        let _, invalid =
                            Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl seeded (Launch "junk", keyA)

                        invalid
                        |> Expect.equal "invalid" (LaunchResult.Refused LaunchRefusal.LaunchInvalid)

                        let late = t0 + lifetime + TimeSpan.FromSeconds 1.0

                        let state, expired =
                            Machine.present late ids (verifyAt late) d.idp.authorizeUrl seeded (launch1, keyA)

                        expired
                        |> Expect.equal "expired" (LaunchResult.Refused LaunchRefusal.LaunchExpired)

                        state.Launches |> Map.isEmpty |> Expect.isTrue "nothing recorded"
                    }
                ]


        let callbackTests =
            testList
                "Machine.callback"
                [
                    test "prescriber: the Session opens for the Launch's Patient, the outcome is recorded" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, url) ->
                            url |> Expect.equal "to the app" "/#/session"
                            let record = state.Sessions[id]
                            record.Login |> Expect.equal "login" (Some "prescriber")

                            record.Opened.User
                            |> Option.map _.Role
                            |> Expect.equal "role" (Some UserRole.Prescriber)

                            record.Opened.PatientId |> Expect.equal "patient" (Some "patient-1")

                            record.Opened.KeyThumbprint
                            |> Expect.equal "thumbprint" (Some(PublicKey.thumbprint keyA))

                            record.OpenedWith |> Expect.isNone "opened from nothing (Rule 19)"
                            record.Opened.Head |> Expect.isNone "no version to load"
                            state.Launches["n-1"].Outcome |> Expect.isSome "outcome appended"
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "prescriber over a record: the Session opens with the newest version as its head (Rule 19)" {
                        let ids, d = fixture ()

                        let signedAs userId no =
                            signedAt
                                "patient-1"
                                StubEhrPatient.contractPatient
                                {
                                    UserId = userId
                                    DisplayName = userId
                                    Role = UserRole.Prescriber
                                }
                                no
                                t0

                        let record =
                            { seeded with
                                Records =
                                    recordsOf
                                        [
                                            "patient-1", [ signedAs "prescriber-b" 2; signedAs "prescriber" 1 ]
                                            "patient-2", [ signedAs "prescriber" 1 ]
                                        ]
                            }

                        Session.headOf "patient-1" record
                        |> Option.map StoredVersion.id
                        |> Expect.equal "newest first" (Some "plan-2")

                        Session.headOf "patient-3" record |> Expect.isNone "no record"

                        let state, cb = hop ids d record launch1 keyA "prescriber"
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            state.Sessions[id].OpenedWith |> Expect.equal "the head at open" (Some "plan-2")

                            state.Sessions[id].Opened.Head
                            |> Expect.equal
                                "the version itself, for the cart"
                                (Some(StoredVersion.Readable(versionOfSigned (signedAs "prescriber-b" 2), None)))
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test
                        "prescriber over a record whose newest version cannot be read: opened from nothing, told the record moved on" {
                        let ids, d = fixture ()

                        let readable =
                            signedAt
                                "patient-1"
                                StubEhrPatient.contractPatient
                                {
                                    UserId = "prescriber"
                                    DisplayName = "prescriber"
                                    Role = UserRole.Prescriber
                                }
                                1
                                t0

                        let unreadable =
                            StoredVersion.Unreadable
                                {
                                    Id = "plan-2"
                                    No = 2
                                    PatientId = "patient-1"
                                    Base = Some "plan-1"
                                    SignedBy =
                                        {
                                            UserId = "prescriber-b"
                                            DisplayName = "prescriber-b"
                                        }
                                    SignedAt = t0
                                    Identity = None
                                    Reason = "json_version 9 is newer than this release knows"
                                }

                        let record =
                            { seeded with Records = Map.ofList [ ("patient-1", unreadable :: storedOf [ readable ]) ] }

                        let state, cb = hop ids d record launch1 keyA "prescriber"
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            let r = state.Sessions[id]

                            r.Opened.Head
                            |> Expect.equal "held, so that it is told it cannot be shown" (Some unreadable)

                            r.OpenedWith |> Expect.isNone "not opened with a version it cannot show"

                            state
                            |> Machine.seen t0 id r.Opened.OpenedToken
                            |> snd
                            |> Expect.equal
                                "told the record moved on"
                                (Some(RecordNotice.NewerVersion(StoredVersion.head unreadable)))
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "no-data over a record: the Session opens on the patient the head was signed on" {
                        let ids, d = fixture ()
                        let entered = { StubEhrPatient.contractPatient with Department = Some "ICU" }

                        let signed =
                            versionOf
                                "plan-1"
                                1
                                {
                                    UserId = "prescriber"
                                    DisplayName = "prescriber"
                                    Role = UserRole.Prescriber
                                }
                                t0
                                "no-data"
                                None
                                [||]
                                entered
                                false

                        let record = { seeded with Records = recordsOf [ ("no-data", [ signed ]) ] }

                        let launch = mintFor "n-nd" "no-data"
                        let state, cb = hop ids d record launch keyA "prescriber"
                        let cb = { cb with Code = Some(d.issue "prescriber" "no-data") }
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            let o = state.Sessions[id].Opened
                            o.PatientId |> Expect.equal "patient id" (Some "no-data")
                            o
                            |> Session.sessionPatientData t0 (fun () -> None) StubEhrPatient.port
                            |> Expect.equal "the signed patient" (Some(parsePatient entered))

                            o.Head
                            |> Expect.equal "the version" (Some(StoredVersion.Readable(versionOfSigned signed, None)))
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "a reading wins over the patient the head was signed on (Concept 2)" {
                        let ids, d = fixture ()
                        let entered = { StubEhrPatient.contractPatient with Department = Some "ICU" }

                        let signed =
                            versionOf
                                "plan-1"
                                1
                                {
                                    UserId = "prescriber"
                                    DisplayName = "prescriber"
                                    Role = UserRole.Prescriber
                                }
                                t0
                                "patient-1"
                                None
                                [||]
                                entered
                                true

                        let record = { seeded with Records = recordsOf [ ("patient-1", [ signed ]) ] }

                        let state, cb = hop ids d record launch1 keyA "prescriber"
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            state.Sessions[id].Opened
                            |> Session.sessionPatientData t0 (fun () -> None) StubAdapters.ehrPatients
                            |> Expect.equal "the platform's" (Some ehrPatient)
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "reader: opens without a PIN (ext 5c)" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "reader"
                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            state.Sessions[id].Opened.User
                            |> Option.map _.Role
                            |> Expect.equal "role" (Some UserRole.Reader)
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    testList
                        "refusals, each recorded and each with its word"
                        [
                            for choice, refusal in
                                [
                                    "none", LaunchRefusal.NoBrowserIdentity
                                    "unknown", LaunchRefusal.NoRole
                                    "prescriber-other-patient", LaunchRefusal.WrongActivePatient
                                ] do
                                test choice {
                                    let ids, d = fixture ()
                                    let state, cb = hop ids d seeded launch1 keyA choice
                                    let state, result = run ids d state cb

                                    result
                                    |> Expect.equal
                                        "refused"
                                        (CallbackResult.Refused(
                                            refusal,
                                            $"/#/session?refused={Session.refusalWord refusal}"
                                        ))

                                    state.Sessions |> Map.isEmpty |> Expect.isTrue "no session (Rule 7)"

                                    state.Launches["n-1"].Outcome
                                    |> Expect.equal "recorded" (Some(LaunchResult.Refused refusal))
                                }
                        ]

                    test "a callback reload gets the same answer without a second redeem (Rule 45)" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"
                        let state, first = run ids d state cb
                        // the code was consumed by the first redeem; the replay must not need it
                        let state2, again = run ids d state cb
                        again |> Expect.equal "same answer" first
                        state2 |> Expect.equal "same state" state
                    }

                    test "a state cookie that does not match is invalid, and nothing is redeemed" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"

                        for cookie in [ None; Some "other" ] do
                            let state2, result = run ids d state { cb with StateCookie = cookie }

                            result
                            |> Expect.equal
                                $"cookie {cookie}"
                                (CallbackResult.Refused(LaunchRefusal.LaunchInvalid, "/#/session?refused=invalid"))

                            state2.Launches["n-1"].Outcome |> Expect.isNone "hop still open"
                    }

                    test "an unknown state is invalid" {
                        let ids, d = fixture ()

                        let _, result =
                            run
                                ids
                                d
                                seeded
                                {
                                    State = "nope"
                                    StateCookie = Some "nope"
                                    Code = Some "c"
                                    Error = None
                                }

                        result
                        |> Expect.equal
                            "invalid"
                            (CallbackResult.Refused(LaunchRefusal.LaunchInvalid, "/#/session?refused=invalid"))
                    }

                    test "a code that does not redeem is no browser identity" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"
                        let _, result = run ids d state { cb with Code = Some "forged" }

                        result
                        |> Expect.equal
                            "no identity"
                            (CallbackResult.Refused(LaunchRefusal.NoBrowserIdentity, "/#/session?refused=no-identity"))
                    }

                    test "after the lifetime the callback is invalid: the record is gone (Rule 29)" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d seeded launch1 keyA "prescriber"
                        let late = t0 + lifetime + TimeSpan.FromSeconds 1.0

                        let state2, result =
                            Machine.callback
                                late
                                ids
                                (codes ())
                                codeMac
                                d.idp.redeem
                                d.registry.standing
                                StubAdapters.ehrPatients
                                (StubMail.make ()).port.send
                                state
                                cb

                        result
                        |> Expect.equal
                            "invalid"
                            (CallbackResult.Refused(LaunchRefusal.LaunchInvalid, "/#/session?refused=invalid"))

                        state2.Launches |> Map.isEmpty |> Expect.isTrue "dropped"
                    }

                    test "no patient data (ext 6a): the Session opens with the PatientId and no patient data" {
                        let ids, d = fixture ()
                        let launch = mintFor "n-nd" "no-data"

                        let state, result =
                            Machine.present t0 ids (verifyAt t0) d.idp.authorizeUrl seeded (launch, keyA)

                        let st =
                            match result with
                            | LaunchResult.RedirectTo(_, st) -> st
                            | other -> failtest $"{other}"

                        let cb =
                            {
                                State = st
                                StateCookie = Some st
                                Code = Some(d.issue "prescriber" "no-data")
                                Error = None
                            }

                        let state, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened(id, _) ->
                            let o = state.Sessions[id].Opened
                            o.PatientId |> Expect.equal "patient id" (Some "no-data")
                            o
                            |> Session.sessionPatientData t0 (fun () -> None) StubEhrPatient.port
                            |> Expect.equal "no patient data" None
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "a second launch of the same login closes the first Session and marks it (Rule 8)" {
                        let ids, d = fixture ()
                        let state, cb1 = hop ids d seeded launch1 keyA "prescriber"
                        let state, first = run ids d state cb1
                        let state, cb2 = hop ids d state (mintFor "n-2" "patient-1") keyB "prescriber"
                        let state, second = run ids d state cb2

                        match first, second with
                        | CallbackResult.Opened(id1, _), CallbackResult.Opened(id2, _) ->
                            state.Sessions |> Map.containsKey id1 |> Expect.isFalse "first closed"
                            state.Sessions |> Map.containsKey id2 |> Expect.isTrue "second open"

                            state.Endings
                            |> Map.tryFind id1
                            |> Option.map fst
                            |> Expect.equal "marked" (Some SessionEnding.SupersededByLaunch)
                        | other -> failtest $"expected two Opened, got {other}"
                    }

                    test "a callback reload after a newer launch of the same login does not hand back the dead Session" {
                        let ids, d = fixture ()
                        let state, cb1 = hop ids d seeded launch1 keyA "prescriber"
                        let state, _ = run ids d state cb1
                        let state, cb2 = hop ids d state (mintFor "n-2" "patient-1") keyB "prescriber"
                        let state, _ = run ids d state cb2
                        let state2, again = run ids d state cb1
                        again |> Expect.equal "superseded" (CallbackResult.Superseded "/#/session")
                        state2 |> Expect.equal "unchanged" state
                    }

                    test
                        "the ended Session is told at every lookup that still carries the cookie, until its lifetime (Rule 11)" {
                        let ids, d = fixture ()
                        let state, cb1 = hop ids d seeded launch1 keyA "prescriber"
                        let state, first = run ids d state cb1
                        let state, cb2 = hop ids d state (mintFor "n-2" "patient-1") keyB "prescriber"
                        let state, _ = run ids d state cb2

                        let id1 =
                            match first with
                            | CallbackResult.Opened(id, _) -> id
                            | other -> failtest $"{other}"

                        let state, told = Machine.find t0 id1 state

                        told
                        |> Expect.equal "told" (SessionLookup.Ended SessionEnding.SupersededByLaunch)

                        // the answer was lost, or the tab comes back much later: the cookie came
                        // again, so is the ending
                        let _, again = Machine.find t0 id1 state

                        again
                        |> Expect.equal "told again" (SessionLookup.Ended SessionEnding.SupersededByLaunch)
                    }

                    test "two logins keep two Sessions" {
                        let ids, d = fixture ()
                        let state, cb1 = hop ids d seeded launch1 keyA "prescriber"
                        let state, _ = run ids d state cb1
                        let state, cb2 = hop ids d state (mintFor "n-2" "patient-1") keyB "reader"
                        let state, _ = run ids d state cb2
                        state.Sessions |> Map.count |> Expect.equal "two" 2
                        state.Endings |> Map.isEmpty |> Expect.isTrue "none ended"
                    }
                ]


        let mail subject =
            {
                To = "user@stub.example"
                Subject = subject
                Body = ""
            }


        /// A mail send that throws for the subject and keeps the other mails in sent.
        let failingFor subject =
            let sent = ResizeArray<Mail>()

            let send (m: Mail) =
                if m.Subject = subject then
                    raise (InvalidOperationException "the mail service is down")
                else
                    sent.Add m

            send, sent


        let portTests =
            testList
                "makeSessionPort"
                [
                    testAsync "present, callback, find, close over the port" {
                        let ids, d = fixture ()

                        let port =
                            StubDatabase.makeSessionPort
                                ignore
                                TimeZoneInfo.Utc
                                Session.defaultIdleLifetime
                                (fun () -> t0)
                                ids
                                (codes ())
                                salts
                                codeMac
                                (verifyAt t0)
                                d.idp
                                d.registry
                                StubAdapters.ehrPatients
                                (fun () -> None)
                                (StubMail.make ()).port
                                seeded

                        let! redirect = port.present (launch1, keyA)

                        let st =
                            match redirect with
                            | LaunchResult.RedirectTo(_, st) -> st
                            | other -> failtest $"{other}"

                        let! opened =
                            port.callback
                                {
                                    State = st
                                    StateCookie = Some st
                                    Code = Some(d.issue "prescriber" "patient-1")
                                    Error = None
                                }

                        match opened with
                        | CallbackResult.Opened(id, _) ->
                            match! port.find id with
                            | SessionLookup.Found session ->
                                session.User |> Option.map _.UserId |> Expect.equal "found" (Some "prescriber")
                            | other -> failtest $"expected Found, got {other}"

                            do! port.close id
                            let! gone = port.find id
                            gone |> Expect.equal "closed" SessionLookup.NotFound
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    testAsync "a launch that expires while the code is redeemed still opens" {
                        let ids, d = fixture ()
                        let clock = ref t0

                        // The identity provider answers after the launch has expired.
                        let idp =
                            { d.idp with
                                redeem =
                                    fun code ->
                                        async {
                                            clock.Value <- t0 + lifetime + TimeSpan.FromSeconds 1.0
                                            return! d.idp.redeem code
                                        }
                            }

                        let port =
                            StubDatabase.makeSessionPort
                                ignore
                                TimeZoneInfo.Utc
                                Session.defaultIdleLifetime
                                (fun () -> clock.Value)
                                ids
                                (codes ())
                                salts
                                codeMac
                                (verifyAt t0)
                                idp
                                d.registry
                                StubAdapters.ehrPatients
                                (fun () -> None)
                                (StubMail.make ()).port
                                seeded

                        let! redirect = port.present (launch1, keyA)

                        let st =
                            match redirect with
                            | LaunchResult.RedirectTo(_, st) -> st
                            | other -> failtest $"{other}"

                        let! opened =
                            port.callback
                                {
                                    State = st
                                    StateCookie = Some st
                                    Code = Some(d.issue "prescriber" "patient-1")
                                    Error = None
                                }

                        match opened with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    testAsync "a callback sent again while the first one reads opens the same session for both" {
                        let ids, d = fixture ()
                        let redeemed = ref 0
                        let release = TaskCompletionSource()

                        // The first redeem takes the code and then waits; a second redeem of the code gets no
                        // identity and answers at once.
                        let idp =
                            { d.idp with
                                redeem =
                                    fun code ->
                                        async {
                                            let! identity = d.idp.redeem code
                                            Interlocked.Increment(&redeemed.contents) |> ignore

                                            if identity.IsSome then
                                                do! release.Task |> Async.AwaitTask

                                            return identity
                                        }
                            }

                        let port =
                            StubDatabase.makeSessionPort
                                ignore
                                TimeZoneInfo.Utc
                                Session.defaultIdleLifetime
                                (fun () -> t0)
                                ids
                                (codes ())
                                salts
                                codeMac
                                (verifyAt t0)
                                idp
                                d.registry
                                StubAdapters.ehrPatients
                                (fun () -> None)
                                (StubMail.make ()).port
                                seeded

                        let! redirect = port.present (launch1, keyA)

                        let st =
                            match redirect with
                            | LaunchResult.RedirectTo(_, st) -> st
                            | other -> failtest $"{other}"

                        let cb =
                            {
                                State = st
                                StateCookie = Some st
                                Code = Some(d.issue "prescriber" "patient-1")
                                Error = None
                            }

                        // Each callback runs on this thread until it has to wait, so both are under way before the
                        // release. Without the sharing, the second callback redeems the code again.
                        let first = port.callback cb |> Async.StartImmediateAsTask
                        let second = port.callback cb |> Async.StartImmediateAsTask
                        release.SetResult()

                        let! first = first |> Async.AwaitTask
                        let! second = second |> Async.AwaitTask

                        redeemed.Value |> Expect.equal "the code is redeemed once" 1

                        match first, second with
                        | CallbackResult.Opened(a, _), CallbackResult.Opened(b, _) ->
                            b |> Expect.equal "the same session" a
                        | other -> failtest $"expected Opened twice, got %A{other}"
                    }

                    test "a mail that throws is reported with its subject and the other mails still go out" {
                        let warnings = ResizeArray<string>()
                        let send, sent = failingFor "code"

                        [ mail "code"; mail "pin set" ] |> StubDatabase.sendMails warnings.Add send

                        sent
                        |> List.ofSeq
                        |> List.map _.Subject
                        |> Expect.equal "the other mail" [ "pin set" ]

                        warnings
                        |> List.ofSeq
                        |> Expect.equal
                            "the subject and the error"
                            [ "the mail \"code\" was not sent: the mail service is down" ]
                    }

                    test "the warning about a mail does not name the address" {
                        let warnings = ResizeArray<string>()
                        let send, _ = failingFor "code"

                        [ mail "code" ] |> StubDatabase.sendMails warnings.Add send

                        warnings
                        |> Seq.exists _.Contains("user@stub.example")
                        |> Expect.isFalse "no address"
                    }

                    testAsync "a mail adapter that throws aborts neither enrolment nor setting the PIN" {
                        let ids, d = fixture ()
                        let warnings = ResizeArray<string>()

                        let port =
                            StubDatabase.makeSessionPort
                                warnings.Add
                                TimeZoneInfo.Utc
                                Session.defaultIdleLifetime
                                (fun () -> t0)
                                ids
                                (codes ())
                                salts
                                codeMac
                                (verifyAt t0)
                                d.idp
                                d.registry
                                StubAdapters.ehrPatients
                                (fun () -> None)
                                { send = fun _ -> raise (InvalidOperationException "the mail service is down") }
                                seeded

                        let! redirect = port.present (launch1, keyA)

                        let st =
                            match redirect with
                            | LaunchResult.RedirectTo(_, st) -> st
                            | other -> failtest $"{other}"

                        let! enrolling =
                            port.callback
                                {
                                    State = st
                                    StateCookie = Some st
                                    Code = Some(d.issue "no-pin" "patient-1")
                                    Error = None
                                }

                        match enrolling with
                        | CallbackResult.Enrolling(attempt, _, _) ->
                            // the first code of codes ()
                            match! port.supplyPin attempt "000001" "1234" with
                            | SupplyPinResult.Opened _ -> ()
                            | other -> failtest $"expected Opened, got {other}"
                        | other -> failtest $"expected Enrolling, got {other}"

                        warnings |> Seq.length |> Expect.equal "the code mail and the PIN set mail" 2
                    }
                ]


        let identityCookieTests =
            testList
                "StubLaunch identity cookie"
                [
                    test "round trip, with characters the cookie cannot carry" {
                        StubLaunch.identityCookie "prescriber" "p 1;2"
                        |> Some
                        |> StubLaunch.parseIdentityCookie
                        |> Expect.equal "same" (Some("prescriber", "p 1;2"))
                    }

                    test "an unknown choice, garbage or nothing is None" {
                        for v in [ Some "hacker.p"; Some "prescriber"; Some ""; None ] do
                            StubLaunch.parseIdentityCookie v |> Expect.isNone $"{v}"
                    }
                ]


        let directoryTests =
            testList
                "StubDirectory"
                [
                    test "past the lifetime a code does not redeem, and the next issue prunes it" {
                        let clock = ref t0
                        let d = StubDirectory.make (fun () -> clock.Value) (counter "code")
                        let stale = d.issue "prescriber" "p"
                        clock.Value <- t0 + StubDirectory.codeLifetime + TimeSpan.FromSeconds 1.0
                        d.idp.redeem stale |> Async.RunSynchronously |> Expect.isNone "stale"
                        let fresh = d.issue "reader" "p"
                        d.idp.redeem fresh
                        |> Async.RunSynchronously
                        |> Option.map _.Login
                        |> Expect.equal "fresh" (Some "reader")
                    }

                    test "a code redeems once" {
                        let d = StubDirectory.make (fun () -> t0) (counter "code")
                        let code = d.issue "prescriber" "p"

                        d.idp.redeem code
                        |> Async.RunSynchronously
                        |> Option.map _.Login
                        |> Expect.equal "first" (Some "prescriber")

                        d.idp.redeem code |> Async.RunSynchronously |> Expect.isNone "second"
                    }

                    test "every choice but none has an identity; unknown has no standing" {
                        let d = StubDirectory.make (fun () -> t0) (counter "code")

                        for choice in StubDirectory.choices |> List.filter ((<>) "none") do
                            let identity = d.idp.redeem (d.issue choice "p") |> Async.RunSynchronously |> Option.get
                            identity.Login |> Expect.equal "login" choice

                            match choice, d.registry.standing identity |> Async.RunSynchronously with
                            | "unknown", None -> ()
                            | "unknown", Some _ -> failtest "unknown has standing"
                            | _, None -> failtest $"{choice} has no standing"
                            | _, Some _ -> ()
                    }
                ]


        let pinHashTests =
            testList
                "PinHash"
                [
                    test "the PIN it was made from verifies" {
                        PinHash.make salts "1234" |> PinHash.verify "1234" |> Expect.isTrue "verifies"
                    }

                    test "another PIN does not" {
                        let hash = PinHash.make salts "1234"
                        hash |> PinHash.verify "1235" |> Expect.isFalse "wrong PIN"
                        hash |> PinHash.verify "" |> Expect.isFalse "empty PIN"
                    }

                    test "the same PIN under another salt is another hash" {
                        let a = PinHash.make salts "1234"
                        let b = PinHash.make (fun n -> Array.init n (fun i -> byte (i + 1))) "1234"
                        a.Hash |> Expect.notEqual "different hashes" b.Hash
                        b |> PinHash.verify "1234" |> Expect.isTrue "still verifies"
                    }

                    test "the hash is never the PIN, and has the declared lengths" {
                        let hash = PinHash.make salts "1234"
                        hash.Salt.Length |> Expect.equal "salt" PinHash.saltLength
                        hash.Hash.Length |> Expect.equal "hash" PinHash.hashLength
                        Text.Encoding.UTF8.GetString hash.Hash |> Expect.notEqual "not the PIN" "1234"
                    }
                ]


        let credentialTests =
            let minutes (n: float) = TimeSpan.FromMinutes n
            let withPin = Credential.withPin salts "1234"

            /// Wrong entries in a row, each a minute after the last; the credential and the
            /// time of the next entry.
            let wrong (n: int) (start: DateTime) (credential: Credential) =
                [ 1..n ]
                |> List.fold
                    (fun (c, at) _ -> Credential.verify at "0000" c |> snd, at + minutes 1.0)
                    (credential, start)

            testList
                "Credential"
                [
                    test "an empty credential has no PIN set (Rule 24)" {
                        Credential.empty |> Credential.pinSet |> Expect.isFalse "no PIN"
                        Credential.empty.LockedUntil |> Expect.isNone "no lock"
                    }

                    test "withPin sets the PIN, a count of zero and no lock (Rules 28, 37)" {
                        let c = Credential.withPin salts "1234"
                        c |> Credential.pinSet |> Expect.isTrue "set"
                        c.WrongCount |> Expect.equal "zero" 0
                        c.LockedUntil |> Expect.isNone "no lock"

                        let locked, _ = wrong 4 t0 withPin
                        locked.WrongCount |> Expect.equal "(four wrong entries)" 4
                        let reset = Credential.withPin salts "2468"
                        reset.WrongCount |> Expect.equal "a new PIN zeroes the count" 0
                        reset.LockedUntil |> Expect.isNone "and clears the lock"

                        c.PinHash
                        |> Option.map (PinHash.verify "1234")
                        |> Expect.equal "verifies" (Some true)
                    }

                    test "the stub seed: the signing Prescribers have the stub PIN, no-pin has none" {
                        let seed = StubCredentials.seed salts

                        for login in [ "prescriber"; "prescriber-b"; "prescriber-other-patient" ] do
                            seed[login] |> Credential.pinSet |> Expect.isTrue $"{login} set"

                            seed[login].PinHash
                            |> Option.map (PinHash.verify StubCredentials.stubPin)
                            |> Expect.equal $"{login} verifies" (Some true)

                        seed["no-pin"] |> Credential.pinSet |> Expect.isFalse "no-pin unset"
                        seed |> Map.containsKey "reader" |> Expect.isFalse "a Reader has no credential"
                    }

                    test "the delay is one minute at the limit and doubles with each further entry (Rule 28)" {
                        Credential.lockFor 0 |> Expect.equal "below the limit: the base" (minutes 1.0)
                        Credential.lockFor 3 |> Expect.equal "at the limit" (minutes 1.0)
                        Credential.lockFor 4 |> Expect.equal "one past" (minutes 2.0)
                        Credential.lockFor 5 |> Expect.equal "two past" (minutes 4.0)

                        Credential.lockFor 13
                        |> Expect.equal "ten past: just under the cap" (minutes 1024.0)

                        Credential.lockFor 14 |> Expect.equal "capped at a day" Credential.lockMax

                        Credential.lockFor Int32.MaxValue
                        |> Expect.equal "no overflow" Credential.lockMax

                        let _, c = Credential.verify t0 "0000" { withPin with WrongCount = Int32.MaxValue - 1 }

                        c.LockedUntil |> Expect.equal "a day from now" (Some(t0 + Credential.lockMax))
                    }

                    test "a right PIN is accepted, zeroes the count and clears the lock" {
                        let twoWrong, at = wrong 2 t0 withPin
                        twoWrong.WrongCount |> Expect.equal "two" 2
                        twoWrong.LockedUntil |> Expect.isNone "not locked yet"
                        twoWrong |> Credential.attemptsLeft |> Expect.equal "one left" 1

                        let ok, after = Credential.verify at "1234" twoWrong
                        ok |> Expect.isTrue "accepted"
                        after.WrongCount |> Expect.equal "zeroed" 0
                        after.LockedUntil |> Expect.isNone "no lock"
                    }

                    test "the third wrong PIN locks for a minute; a right PIN inside it is refused and counts nothing" {
                        let limit, at = wrong 3 t0 withPin
                        limit.WrongCount |> Expect.equal "three" 3
                        limit.LockedUntil |> Expect.equal "a minute from the third entry" (Some at)

                        limit
                        |> Credential.isLocked (at - minutes 0.5)
                        |> Expect.isTrue "locked inside the minute"

                        limit |> Credential.attemptsLeft |> Expect.equal "none left" 0

                        let ok, same = Credential.verify (at - minutes 0.5) "1234" limit
                        ok |> Expect.isFalse "refused while locked"
                        same |> Expect.equal "unchanged" limit

                        let ok, after = Credential.verify at "1234" limit
                        ok |> Expect.isTrue "accepted once the minute passed"
                        after.WrongCount |> Expect.equal "zeroed" 0
                    }

                    test "a wrong PIN while locked counts, and pushes the delay out and doubles it" {
                        let limit, at = wrong 3 t0 withPin
                        let inside = at - minutes 0.5

                        let ok, fourth = Credential.verify inside "0000" limit
                        ok |> Expect.isFalse "refused"
                        fourth.WrongCount |> Expect.equal "four" 4

                        fourth.LockedUntil
                        |> Expect.equal "two minutes from this entry" (Some(inside + minutes 2.0))

                        let _, fifth = Credential.verify inside "0000" fourth
                        fifth.LockedUntil |> Expect.equal "four minutes" (Some(inside + minutes 4.0))
                    }

                    test "a credential without a PIN accepts nothing and counts the entry" {
                        let ok, after = Credential.verify t0 "1234" Credential.empty
                        ok |> Expect.isFalse "no PIN"
                        after.WrongCount |> Expect.equal "counted" 1
                    }

                    test "credentialOf answers the empty credential for a person the store does not know" {
                        Session.credentialOf "nobody" seeded |> Expect.equal "empty" Credential.empty
                        Session.credentialOf "no-pin" seeded |> Expect.equal "seeded" Credential.empty

                        Session.credentialOf "prescriber" seeded
                        |> Credential.pinSet
                        |> Expect.isTrue "seeded with PIN"
                    }
                ]


        let standingTests =
            testList
                "StubDirectory.standing"
                [
                    test "the registry answers the mail address and no longer the PIN" {
                        let _, d = fixture ()
                        let identity =
                            d.issue "prescriber" "patient-1"
                            |> d.idp.redeem
                            |> Async.RunSynchronously
                            |> Option.get

                        match d.registry.standing identity |> Async.RunSynchronously with
                        | Some standing ->
                            standing.MailAddress |> Expect.equal "address" "prescriber@stub.example"
                            standing.ActivePatientId |> Expect.equal "active" (Some "patient-1")
                            standing.User.Role |> Expect.equal "role" UserRole.Prescriber
                        | None -> failtest "expected a standing"
                    }

                    test "no-pin is a Prescriber with the launch's patient active" {
                        let _, d = fixture ()
                        let identity =
                            d.issue "no-pin" "patient-1"
                            |> d.idp.redeem
                            |> Async.RunSynchronously
                            |> Option.get
                        let standing = d.registry.standing identity |> Async.RunSynchronously |> Option.get
                        standing.User.Role |> Expect.equal "role" UserRole.Prescriber
                        standing.ActivePatientId |> Expect.equal "active" (Some "patient-1")
                    }
                ]


        let credentialStoreTests =
            testList
                "Machine.callback over the credential store"
                [
                    test "a Prescriber the store does not know at all has no PIN either, and suspends" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d Session.emptyState launch1 keyA "prescriber"
                        let _, result = run ids d state cb

                        match result with
                        | CallbackResult.Enrolling _ -> ()
                        | other -> failtest $"expected Enrolling, got {other}"
                    }

                    test "a Reader is never asked for a PIN (Rule 26)" {
                        let ids, d = fixture ()
                        let state, cb = hop ids d Session.emptyState launch1 keyA "reader"
                        let _, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "a PIN set in the store lets the next launch open" {
                        let ids, d = fixture ()

                        let state =
                            { seeded with
                                Credentials = seeded.Credentials |> Map.add "no-pin" (Credential.withPin salts "2468")
                            }

                        let state, cb = hop ids d state launch1 keyA "no-pin"
                        let _, result = run ids d state cb

                        match result with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }
                ]


        let mailTests =
            testList
                "StubMail"
                [
                    test "the outbox lists what was sent, newest first" {
                        let outbox = StubMail.make ()
                        outbox.sent () |> Expect.isEmpty "nothing yet"

                        outbox.port.send
                            {
                                To = "a@stub.example"
                                Subject = "first"
                                Body = "1"
                            }

                        outbox.port.send
                            {
                                To = "b@stub.example"
                                Subject = "second"
                                Body = "2"
                            }

                        outbox.sent ()
                        |> List.map _.Subject
                        |> Expect.equal "newest first" [ "second"; "first" ]
                    }

                    test "the page shows every mail, HTML-encoded, and says when there is none" {
                        StubMail.page [] |> Expect.stringContains "empty" "No mail sent yet"

                        let page =
                            StubMail.page
                                [
                                    {
                                        To = "a@stub.example"
                                        Subject = "Your code <b>"
                                        Body = "code 123456\n& more"
                                    }
                                ]

                        page |> Expect.stringContains "subject encoded" "Your code &lt;b&gt;"
                        page |> Expect.stringContains "body encoded" "code 123456\n&amp; more"
                        page |> Expect.stringContains "address" "a@stub.example"
                        page.Contains "<script" |> Expect.isFalse "no script"
                    }
                ]


        type Fixture =
            {
                ids: unit -> string
                d: StubDirectory.Directory
                outbox: StubMail.Outbox
                newCode: unit -> string
            }


        let enrolFixture () =
            {
                ids = counter "id"
                d = StubDirectory.make (fun () -> t0) (counter "code")
                outbox = StubMail.make ()
                newCode = codes ()
            }


        let hopE (f: Fixture) state launch key choice =
            let state, result = Machine.present t0 f.ids (verifyAt t0) f.d.idp.authorizeUrl state (launch, key)

            match result with
            | LaunchResult.RedirectTo(_, st) ->
                state,
                {
                    State = st
                    StateCookie = Some st
                    Code = Some(f.d.issue choice "patient-1")
                    Error = None
                }
            | other -> failtest $"expected RedirectTo, got {other}"


        let runAt now (f: Fixture) state cb =
            Machine.callback
                now
                f.ids
                f.newCode
                codeMac
                f.d.idp.redeem
                f.d.registry.standing
                StubAdapters.ehrPatients
                f.outbox.port.send
                state
                cb


        let runE f state cb = runAt t0 f state cb


        /// Launches `choice` and expects the suspension; returns the state and the attempt.
        let suspendVia (f: Fixture) state launch key choice =
            let state, cb = hopE f state launch key choice
            let state, result = runE f state cb

            match result with
            | CallbackResult.Enrolling(attempt, redirect, until) ->
                redirect |> Expect.equal "to the app" "/#/session"
                until |> Expect.equal "until the code expires" (t0 + Session.codeLifetime)
                state, attempt
            | other -> failtest $"expected Enrolling, got {other}"


        let supplyAt now (f: Fixture) state attempt code pin =
            Machine.supplyPin
                now
                f.ids
                salts
                codeMac
                f.d.registry.standing
                StubAdapters.ehrPatients
                f.outbox.port.send
                attempt
                code
                pin
                state


        let supply f state attempt code pin = supplyAt t0 f state attempt code pin


        /// The code the newest confirmation mail carries, from its body.
        let mailedCode (f: Fixture) =
            let body = (f.outbox.sent () |> List.find (fun m -> m.Subject.Contains "confirmation code")).Body

            let i = body.IndexOf "code is " + 8
            body.Substring(i, 6)


        let helperTests =
            testList
                "helpers"
                [
                    test "a PIN is four to six digits" {
                        for ok in [ "1234"; "12345"; "123456"; "0000" ] do
                            Pin.isValid ok |> Expect.isTrue ok

                        for bad in [ "123"; "1234567"; "12a4"; ""; "12 34"; "١٢٣٤" ] do
                            Pin.isValid bad |> Expect.isFalse bad
                    }

                    test "the mail hint keeps the first letter and the domain" {
                        MailHint.ofAddress "no-pin@stub.example"
                        |> Expect.equal "hint" "n***@stub.example"

                        MailHint.ofAddress "x" |> Expect.equal "no at" "***"
                    }

                    test "codes are six digits" {
                        Session.newCode (fun _ -> 42) () |> Expect.equal "padded" "000042"
                        Session.newCode (fun _ -> 999_999) () |> Expect.equal "max" "999999"
                    }

                    test "the code mac is keyed" {
                        codeMac "123456"
                        |> Expect.notEqual
                            "another key"
                            (Session.codeMac (LaunchSeal.Key(Array.zeroCreate 32)) "123456")

                        codeMac "123456" |> Expect.equal "deterministic" (codeMac "123456")
                    }
                ]


        let suspendTests =
            testList
                "the launch suspends (uc-02)"
                [
                    test "a Prescriber without a PIN is not refused: an attempt and a code, one mail (Rules 7, 25, 27)" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        state.Sessions |> Map.isEmpty |> Expect.isTrue "no Session yet (Rule 7)"
                        let e = state.Enrolments[attempt]
                        e.UserId |> Expect.equal "person" "no-pin"
                        e.PatientId |> Expect.equal "patient" "patient-1"
                        e.PublicKey |> Expect.equal "the browser's key" keyA

                        state.Codes["no-pin"].Expiry
                        |> Expect.equal "code lifetime" (t0 + Session.codeLifetime)

                        state.Launches["n-1"].Outcome
                        |> Expect.equal "recorded" (Some(LaunchResult.Enrolling attempt))

                        match f.outbox.sent () with
                        | [ mail ] ->
                            mail.To |> Expect.equal "the registry's address" "no-pin@stub.example"
                            mail.Body |> Expect.stringContains "the code" (mailedCode f)
                            mail.Body |> Expect.stringContains "the lifetime" "15 minutes"
                        | other -> failtest $"expected one mail, got {other.Length}"
                    }

                    test "a Prescriber with a PIN, a Reader, an unknown login: as before" {
                        let f = enrolFixture ()
                        let state, cb = hopE f seeded launch1 keyA "prescriber"
                        let state, opened = runE f state cb

                        match opened with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"

                        let state, cb = hopE f state (mintFor "n-2" "patient-1") keyB "reader"
                        let state, opened = runE f state cb

                        match opened with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"

                        let state, cb = hopE f state (mintFor "n-3" "patient-1") keyB "unknown"
                        let _, refused = runE f state cb

                        refused
                        |> Expect.equal
                            "no role"
                            (CallbackResult.Refused(LaunchRefusal.NoRole, "/#/session?refused=no-role"))

                        f.outbox.sent () |> Expect.isEmpty "no mail for any of them"
                    }

                    test
                        "a second launch while the code stands gets its own attempt and no second mail (Rule 37, ext 2a)" {
                        let f = enrolFixture ()
                        let state, a1 = suspendVia f seeded launch1 keyA "no-pin"
                        let state, a2 = suspendVia f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        a2 |> Expect.notEqual "another attempt" a1
                        state.Enrolments[a1].PublicKey |> Expect.equal "first keeps its key" keyA
                        state.Enrolments[a2].PublicKey |> Expect.equal "second has its own" keyB
                        state.Codes |> Map.count |> Expect.equal "one code" 1
                        f.outbox.sent () |> List.length |> Expect.equal "one mail" 1
                    }

                    test "a callback reload while the attempt stands is answered with it again (Rule 45)" {
                        let f = enrolFixture ()
                        let state, cb = hopE f seeded launch1 keyA "no-pin"
                        let state, first = runE f state cb
                        let state2, again = runE f state cb
                        again |> Expect.equal "same answer" first
                        state2 |> Expect.equal "same state" state
                        f.outbox.sent () |> List.length |> Expect.equal "still one mail" 1
                    }

                    test "a callback reload after the attempt is gone asks for a relaunch" {
                        let f = enrolFixture ()
                        let state, cb = hopE f seeded launch1 keyA "no-pin"
                        let state, first = runE f state cb

                        let attempt =
                            match first with
                            | CallbackResult.Enrolling(a, _, _) -> a
                            | other -> failtest $"{other}"

                        // within the Launch lifetime, the attempt dropped: enrolment, relaunch
                        let state, _ = Session.dropEnrolment t0 attempt state
                        let _, relaunch = runE f state cb

                        relaunch
                        |> Expect.equal
                            "enrolment"
                            (CallbackResult.Refused(LaunchRefusal.EnrolmentRequired, "/#/session?refused=enrolment"))
                        // after the code's lifetime the LaunchRecord is long gone too: invalid
                        let late = t0 + Session.codeLifetime + TimeSpan.FromSeconds 1.0
                        let _, gone = runAt late f state cb

                        gone
                        |> Expect.equal
                            "invalid"
                            (CallbackResult.Refused(LaunchRefusal.LaunchInvalid, "/#/session?refused=invalid"))
                    }

                    test "a retry of the presentation after the suspension is sent to the app" {
                        let f = enrolFixture ()
                        let state, _ = suspendVia f seeded launch1 keyA "no-pin"

                        let _, again = Machine.present t0 f.ids (verifyAt t0) f.d.idp.authorizeUrl state (launch1, keyA)

                        match again with
                        | LaunchResult.Enrolling _ -> ()
                        | other -> failtest $"expected Enrolling, got {other}"
                    }
                ]


        let findTests =
            testList
                "findEnrolment"
                [
                    test "a standing attempt tells whom and the hinted address" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let _, pending = Session.findEnrolment t0 attempt state

                        pending
                        |> Expect.equal
                            "pending"
                            (Some
                                {
                                    DisplayName = "Stub Prescriber (no PIN)"
                                    MailHint = "n***@stub.example"
                                })
                    }

                    test "an unknown attempt is nothing" {
                        let _, pending = Session.findEnrolment t0 "nope" seeded
                        pending |> Expect.isNone "nothing"
                    }

                    test "after the code's lifetime the attempt is gone with it" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let late = t0 + Session.codeLifetime + TimeSpan.FromSeconds 1.0
                        let state, pending = Session.findEnrolment late attempt state
                        pending |> Expect.isNone "gone"
                        state.Codes |> Map.isEmpty |> Expect.isTrue "code dropped"
                        state.Enrolments |> Map.isEmpty |> Expect.isTrue "attempt dropped"
                    }
                ]


        let supplyTests =
            testList
                "supplyPin"
                [
                    test
                        "the right code and a PIN: set with a count of zero, both dropped, told, and open on the attempt's key (Rules 37, 40, 28, 27)" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let code = mailedCode f
                        let state, result = supply f state attempt code "2468"

                        match result with
                        | SupplyPinResult.Opened(id, session) ->
                            session.User |> Option.map _.UserId |> Expect.equal "user" (Some "no-pin")

                            session.User
                            |> Option.map _.Role
                            |> Expect.equal "role" (Some UserRole.Prescriber)

                            session.PatientId |> Expect.equal "patient" (Some "patient-1")

                            session.KeyThumbprint
                            |> Expect.equal "the attempt's key" (Some(PublicKey.thumbprint keyA))

                            state.Sessions |> Map.containsKey id |> Expect.isTrue "open"
                        | other -> failtest $"expected Opened, got {other}"

                        let credential = state.Credentials["no-pin"]

                        credential.PinHash
                        |> Option.map (PinHash.verify "2468")
                        |> Expect.equal "the PIN" (Some true)

                        credential.WrongCount |> Expect.equal "zero" 0
                        state.Codes |> Map.isEmpty |> Expect.isTrue "code dropped"
                        state.Enrolments |> Map.isEmpty |> Expect.isTrue "attempt dropped"

                        match f.outbox.sent () with
                        | [ second; first ] ->
                            first.Subject |> Expect.stringContains "first" "confirmation code"
                            second.Subject |> Expect.stringContains "second" "PIN was set"
                            second.To |> Expect.equal "the registry's address, fresh" "no-pin@stub.example"
                        | other -> failtest $"expected two mails, got {other.Length}"
                    }

                    test "the next launch of that person opens directly" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let state, _ = supply f state attempt (mailedCode f) "2468"
                        let state, cb = hopE f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        let _, result = runE f state cb

                        match result with
                        | CallbackResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "two attempts on one code: whichever supplies opens on its own key, and the other is gone" {
                        let f = enrolFixture ()
                        let state, a1 = suspendVia f seeded launch1 keyA "no-pin"
                        let state, a2 = suspendVia f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        let state, result = supply f state a2 (mailedCode f) "2468"

                        match result with
                        | SupplyPinResult.Opened(_, session) ->
                            session.KeyThumbprint
                            |> Expect.equal "the second browser's key" (Some(PublicKey.thumbprint keyB))
                        | other -> failtest $"expected Opened, got {other}"

                        let _, first = supply f state a1 (mailedCode f) "2468"

                        first
                        |> Expect.equal "the first attempt is gone" (SupplyPinResult.Refused PinRefusal.AttemptExpired)
                    }

                    test "a wrong code counts; the third voids the code for every attempt (ext 2b)" {
                        let f = enrolFixture ()
                        let state, a1 = suspendVia f seeded launch1 keyA "no-pin"
                        let state, a2 = suspendVia f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        let state, r1 = supply f state a1 "000000" "2468"
                        r1 |> Expect.equal "two left" (SupplyPinResult.Refused(PinRefusal.WrongCode 2))
                        let state, r2 = supply f state a2 "000000" "2468"

                        r2
                        |> Expect.equal
                            "one left, counted across attempts"
                            (SupplyPinResult.Refused(PinRefusal.WrongCode 1))

                        let state, r3 = supply f state a1 "000000" "2468"
                        r3 |> Expect.equal "void" (SupplyPinResult.Refused PinRefusal.CodeVoid)
                        state.Codes |> Map.isEmpty |> Expect.isTrue "code dropped"
                        state.Enrolments |> Map.isEmpty |> Expect.isTrue "both attempts dropped"
                        state.Credentials["no-pin"] |> Credential.pinSet |> Expect.isFalse "no PIN set"
                        let _, r4 = supply f state a2 (mailedCode f) "2468"

                        r4
                        |> Expect.equal
                            "even the right code is too late"
                            (SupplyPinResult.Refused PinRefusal.AttemptExpired)

                        f.outbox.sent () |> List.length |> Expect.equal "no second mail" 1
                    }

                    test "a fresh launch after a void code mails a fresh one" {
                        let f = enrolFixture ()
                        let state, a1 = suspendVia f seeded launch1 keyA "no-pin"
                        let state, _ = supply f state a1 "000000" "2468"
                        let state, _ = supply f state a1 "000000" "2468"
                        let state, _ = supply f state a1 "000000" "2468"
                        let state, a2 = suspendVia f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        f.outbox.sent () |> List.length |> Expect.equal "two mails" 2
                        let _, result = supply f state a2 (mailedCode f) "2468"

                        match result with
                        | SupplyPinResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "a PIN without the format spends no try" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let state, result = supply f state attempt (mailedCode f) "12"
                        result |> Expect.equal "format" (SupplyPinResult.Refused PinRefusal.PinFormat)
                        state.Codes["no-pin"].Tries |> Expect.equal "no try spent" 0
                        let _, ok = supply f state attempt (mailedCode f) "1234"

                        match ok with
                        | SupplyPinResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "an expired code is refused and dropped with its attempts" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let code = mailedCode f
                        let late = t0 + Session.codeLifetime + TimeSpan.FromSeconds 1.0
                        let state, result = supplyAt late f state attempt code "2468"

                        result
                        |> Expect.equal "expired" (SupplyPinResult.Refused PinRefusal.AttemptExpired)

                        state.Codes |> Map.isEmpty |> Expect.isTrue "code dropped"
                        state.Enrolments |> Map.isEmpty |> Expect.isTrue "attempt dropped"
                        state.Credentials["no-pin"] |> Credential.pinSet |> Expect.isFalse "no PIN set"
                    }

                    test "an unknown attempt is expired" {
                        let _, result = supply (enrolFixture ()) seeded "nope" "123456" "2468"

                        result
                        |> Expect.equal "expired" (SupplyPinResult.Refused PinRefusal.AttemptExpired)
                    }

                    test
                        "the registry is asked again at the supply: the Role is re-taken, another active Patient sets the PIN but opens nothing (Rule 6)" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let code = mailedCode f

                        let moved identity =
                            async {
                                let! standing = f.d.registry.standing identity
                                return
                                    standing
                                    |> Option.map (fun s -> { s with ActivePatientId = Some "other-patient" })
                            }

                        let state, result =
                            Machine.supplyPin
                                t0
                                f.ids
                                salts
                                codeMac
                                moved
                                StubAdapters.ehrPatients
                                f.outbox.port.send
                                attempt
                                code
                                "2468"
                                state

                        result
                        |> Expect.equal "no Session" (SupplyPinResult.Refused PinRefusal.WrongActivePatient)

                        state.Sessions |> Map.isEmpty |> Expect.isTrue "nothing opened"

                        state.Credentials["no-pin"]
                        |> Credential.pinSet
                        |> Expect.isTrue "the PIN is set (Rule 37)"

                        state.Codes |> Map.isEmpty |> Expect.isTrue "code dropped"
                        f.outbox.sent () |> List.length |> Expect.equal "told" 2

                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"

                        let reader identity =
                            async {
                                let! standing = f.d.registry.standing identity
                                return
                                    standing
                                    |> Option.map (fun s -> { s with User = { s.User with Role = UserRole.Reader } })
                            }

                        let _, result =
                            Machine.supplyPin
                                t0
                                f.ids
                                salts
                                codeMac
                                reader
                                StubAdapters.ehrPatients
                                f.outbox.port.send
                                attempt
                                (mailedCode f)
                                "2468"
                                state

                        match result with
                        | SupplyPinResult.Opened(_, session) ->
                            session.User
                            |> Option.map _.Role
                            |> Expect.equal "the fresh Role" (Some UserRole.Reader)
                        | other -> failtest $"expected Opened, got {other}"
                    }

                    test "the PIN-set mail falls back on the code's address when the registry cannot answer" {
                        let f = enrolFixture ()
                        let state, attempt = suspendVia f seeded launch1 keyA "no-pin"
                        let code = mailedCode f

                        let _, result =
                            Machine.supplyPin
                                t0
                                f.ids
                                salts
                                codeMac
                                (fun _ -> async.Return None)
                                StubAdapters.ehrPatients
                                f.outbox.port.send
                                attempt
                                code
                                "2468"
                                state

                        match result with
                        | SupplyPinResult.Opened _ -> ()
                        | other -> failtest $"expected Opened, got {other}"

                        (f.outbox.sent () |> List.head).To
                        |> Expect.equal "the code's address" "no-pin@stub.example"
                    }

                    test "the open closes the person's other Sessions (Rule 8)" {
                        let f = enrolFixture ()
                        // a PIN set by an earlier enrolment, then a Session, then a launch that... cannot
                        // suspend any more. So: enrol in one browser while another Session of the same
                        // person, opened before the PIN existed, cannot exist. The close of the
                        // person's other Sessions still
                        // runs in the same act; exercise it with a seeded prescriber turned no-pin.
                        let state =
                            { seeded with Credentials = seeded.Credentials |> Map.add "prescriber" Credential.empty }

                        let state, a = suspendVia f state launch1 keyA "prescriber"
                        let state, _ = supply f state a (mailedCode f) "2468"
                        let state, cb = hopE f state (mintFor "n-2" "patient-1") keyB "prescriber"
                        let state, second = runE f state cb

                        match second with
                        | CallbackResult.Opened(id2, _) ->
                            state.Sessions |> Map.count |> Expect.equal "one Session" 1
                            state.Sessions |> Map.containsKey id2 |> Expect.isTrue "the newer"
                            state.Endings |> Map.count |> Expect.equal "the older marked" 1
                        | other -> failtest $"expected Opened, got {other}"
                    }
                ]


        let dropTests =
            testList
                "dropEnrolment"
                [
                    test "the last attempt takes the code along; another attempt keeps it" {
                        let f = enrolFixture ()
                        let state, a1 = suspendVia f seeded launch1 keyA "no-pin"
                        let state, a2 = suspendVia f state (mintFor "n-2" "patient-1") keyB "no-pin"
                        let state, first = Session.dropEnrolment t0 a1 state
                        state.Codes |> Map.containsKey "no-pin" |> Expect.isTrue "code stands for a2"

                        first
                        |> Expect.equal
                            "the attempt given up, and nothing of the code"
                            [ Session.DropEnrolmentWrite(a1, t0) ]

                        // the code the last attempt spends is named by its mac, so a newer one
                        // another server mailed meanwhile is not the one that goes
                        let mac = state.Codes["no-pin"].CodeMac
                        let state, last = Session.dropEnrolment t0 a2 state
                        state.Codes |> Map.isEmpty |> Expect.isTrue "code gone with the last attempt"

                        last
                        |> Expect.equal
                            "the last attempt spends the code and drops them all"
                            [
                                Session.DropEnrolmentWrite(a2, t0)
                                Session.SpendCode("no-pin", mac, t0)
                                Session.DropEnrolmentsOf("no-pin", t0)
                            ]

                        Session.dropEnrolment t0 "nope" state
                        |> Expect.equal "unknown is nothing" (state, [])
                    }
                ]


        let seenTests =
            let t1 = t0.AddMinutes 5.0

            let prescriber =
                {
                    UserId = "prescriber"
                    DisplayName = "Stub Prescriber"
                    Role = UserRole.Prescriber
                }

            let other =
                { prescriber with
                    UserId = "prescriber-b"
                    DisplayName = "Stub Prescriber B"
                }

            let signedBy (user: UserContext) no (at: DateTime) =
                signedAt "pat-1" StubEhrPatient.contractPatient user no at

            let session
                (user: UserContext option)
                (patientId: string option)
                (sid: string)
                (openedWith: string option)
                =
                sessionOf sid user (patientId |> Option.map (fun pid -> pid, None)) openedWith

            let withSession (record: Session.SessionRecord) sid (state: Session.State) =
                { state with Sessions = state.Sessions |> Map.add sid record }

            let withRecord patientId (versions: SignedOrderPlan list) (state: Session.State) =
                { state with Records = state.Records |> Map.add patientId (storedOf versions) }

            let own sid = Some(OpenedToken $"opened-{sid}")

            let movedOn =
                Session.emptyState
                |> withRecord "pat-1" [ signedBy other 2 t1; signedBy prescriber 1 t0 ]
                |> withSession (session (Some prescriber) (Some "pat-1") "s-1" (Some "plan-1")) "s-1"

            testList
                "Machine.seen"
                [
                    test "an unknown Session with no ending: nothing to say, nothing touched" {
                        let state, notice = Session.emptyState |> Machine.seen t1 "s-1" (own "s-1")
                        notice |> Expect.isNone "no notice"
                        state |> Expect.equal "unchanged" Session.emptyState
                    }

                    test "an unknown Session with an ending recorded: the ending (Rule 11)" {
                        let state =
                            { Session.emptyState with
                                Endings = Map.ofList [ ("s-1", (SessionEnding.SupersededByLaunch, t0)) ]
                            }

                        let _, notice = state |> Machine.seen t1 "s-1" (own "s-1")

                        notice
                        |> Expect.equal "ended" (Some(RecordNotice.Ended SessionEnding.SupersededByLaunch))
                    }

                    test "a Session is touched by every seen request, with or without a token (Rule 9)" {
                        let state =
                            Session.emptyState
                            |> withSession (session (Some prescriber) (Some "pat-1") "s-1" None) "s-1"

                        let state, _ = state |> Machine.seen t1 "s-1" None
                        state.Sessions["s-1"].Seen |> Expect.equal "seen now" t1

                        let state, _ = state |> Machine.seen (t1.AddMinutes 1.0) "s-1" (own "s-1")
                        state.Sessions["s-1"].Seen |> Expect.equal "seen again" (t1.AddMinutes 1.0)
                    }

                    test "touching an unknown Session changes nothing" {
                        Session.emptyState
                        |> Machine.touch t1 "s-9"
                        |> Expect.equal "unchanged" Session.emptyState
                    }

                    test "the Session's own token, no head or the head it opened with: nothing to say" {
                        let fromNothing =
                            Session.emptyState
                            |> withSession (session (Some prescriber) (Some "pat-1") "s-1" None) "s-1"

                        fromNothing
                        |> Machine.seen t1 "s-1" (own "s-1")
                        |> snd
                        |> Expect.isNone "no head"

                        let onHead =
                            Session.emptyState
                            |> withRecord "pat-1" [ signedBy prescriber 1 t0 ]
                            |> withSession (session (Some prescriber) (Some "pat-1") "s-1" (Some "plan-1")) "s-1"

                        onHead
                        |> Machine.seen t1 "s-1" (own "s-1")
                        |> snd
                        |> Expect.isNone "on the head"
                    }

                    test "the Session's own token, a newer head: whose and when, nothing opened (Rules 21, 22)" {
                        let state, notice = movedOn |> Machine.seen t1 "s-1" (own "s-1")

                        notice
                        |> Expect.equal "newer version" (Some(RecordNotice.NewerVersion (signedBy other 2 t1).Head))

                        state.Sessions["s-1"].OpenedWith
                        |> Expect.equal "Rule 20 stays the guard" (Some "plan-1")
                    }

                    test "a Session opened from nothing, a first version signed elsewhere: a notice" {
                        Session.emptyState
                        |> withRecord "pat-1" [ signedBy other 1 t1 ]
                        |> withSession (session (Some prescriber) (Some "pat-1") "s-1" None) "s-1"
                        |> Machine.seen t1 "s-1" (own "s-1")
                        |> snd
                        |> Expect.isSome "newer version"
                    }

                    test "a token that is not the Session's is told so, none has nothing to say, still touched" {
                        let state, notice = movedOn |> Machine.seen t1 "s-1" (own "s-2")
                        notice
                        |> Expect.equal "foreign token" (Some(RecordNotice.Ended SessionEnding.InactiveTab))
                        state.Sessions["s-1"].Seen |> Expect.equal "seen" t1

                        movedOn |> Machine.seen t1 "s-1" None |> snd |> Expect.isNone "no token"
                    }

                    test "an anonymous Session, or one without a Patient: nothing to say" {
                        let state =
                            Session.emptyState
                            |> withRecord "pat-1" [ signedBy other 2 t1 ]
                            |> withSession (session None (Some "pat-1") "s-a" None) "s-a"
                            |> withSession (session (Some prescriber) None "s-n" None) "s-n"

                        state |> Machine.seen t1 "s-a" (own "s-a") |> snd |> Expect.isNone "anonymous"
                        state |> Machine.seen t1 "s-n" (own "s-n") |> snd |> Expect.isNone "no patient"
                    }

                    test "the notice is stateless: the same request says it again" {
                        let state, first = movedOn |> Machine.seen t1 "s-1" (own "s-1")
                        let _, second = state |> Machine.seen (t1.AddMinutes 1.0) "s-1" (own "s-1")
                        second |> Expect.equal "again" first
                    }

                    test "find touches the Session too; close does not need to (Rule 9)" {
                        let state =
                            Session.emptyState
                            |> withSession (session (Some prescriber) (Some "pat-1") "s-1" None) "s-1"

                        let state, found = state |> Machine.find t1 "s-1"

                        (match found with
                         | SessionLookup.Found _ -> true
                         | _ -> false)
                        |> Expect.isTrue "found"

                        state.Sessions["s-1"].Seen |> Expect.equal "seen at find" t1
                    }
                ]


        let openVersionTests =
            let t1 = t0.AddMinutes 5.0

            let prescriber =
                {
                    UserId = "prescriber"
                    DisplayName = "Stub Prescriber"
                    Role = UserRole.Prescriber
                }

            let other =
                { prescriber with
                    UserId = "prescriber-b"
                    DisplayName = "Stub Prescriber B"
                }

            let signedBy (user: UserContext) no = signedAt "pat-1" StubEhrPatient.contractPatient user no t0

            let session
                (user: UserContext option)
                (patientId: string option)
                (sid: string)
                (openedWith: string option)
                =
                sessionOf sid user (patientId |> Option.map (fun pid -> pid, None)) openedWith

            let challenged sid =
                challengeOf
                    $"c-{sid}"
                    StubEhrPatient.contractPatient
                    [||]
                    (Some StubEhrPatient.contractPatient)
                    (t0.AddMinutes 2.0)

            // A opened on plan-1; B signed plan-2 meanwhile; A has a challenge and a notice standing
            let movedOn =
                { Session.emptyState with
                    Sessions = Map.ofList [ ("s-1", session (Some prescriber) (Some "pat-1") "s-1" (Some "plan-1")) ]
                    Records = recordsOf [ ("pat-1", [ signedBy other 2; signedBy prescriber 1 ]) ]
                    Challenges = Map.ofList [ ("s-1", challenged "s-1") ]
                    Notices = Map.ofList [ ("s-1", noticeOf "n" None (t0.AddMinutes 2.0)) ]
                }

            let openAt sid id state = Machine.openVersion t1 (counter "id") sid id state

            testList
                "Machine.openVersion"
                [
                    test "no Session: nothing to open" {
                        Session.emptyState |> openAt "s-9" "plan-2" |> snd |> Expect.equal "none" None
                    }

                    test "an anonymous Session, or one without a Patient: nothing to open (Rule 13)" {
                        let state =
                            { movedOn with
                                Sessions =
                                    Map.ofList
                                        [
                                            "s-a", session None (Some "pat-1") "s-a" None
                                            "s-n", session (Some prescriber) None "s-n" None
                                        ]
                            }

                        state |> openAt "s-a" "plan-2" |> snd |> Expect.equal "anonymous" None

                        state |> openAt "s-n" "plan-2" |> snd |> Expect.equal "no patient" None
                    }

                    test "an id the record does not hold: nothing opens, the Session as it is, token kept" {
                        let state, answer = movedOn |> openAt "s-1" "plan-9"

                        answer |> Expect.equal "as it is" (Some movedOn.Sessions["s-1"].Opened)

                        state.Sessions["s-1"].OpenedWith |> Expect.equal "unchanged" (Some "plan-1")
                        state.Challenges |> Map.containsKey "s-1" |> Expect.isTrue "challenge kept"
                        state.Sessions["s-1"].Seen |> Expect.equal "touched" t1
                    }

                    test "the version already open: the token stands, the version is answered" {
                        let state, answer = movedOn |> openAt "s-1" "plan-1"

                        match answer with
                        | Some opened ->
                            opened.OpenedToken |> Expect.equal "kept" (Some(OpenedToken "opened-s-1"))

                            opened.Head
                            |> Expect.equal
                                "the version"
                                (Some(StoredVersion.Readable(versionOfSigned (signedBy prescriber 1), None)))
                        | other -> failtest $"expected the Session, got {other}"

                        state.Challenges |> Map.containsKey "s-1" |> Expect.isTrue "challenge kept"
                    }

                    test "the head: opened, the token re-minted, the challenge and notice dropped (Rules 19, 34)" {
                        let state, answer = movedOn |> openAt "s-1" "plan-2"

                        match answer with
                        | Some opened ->
                            opened.OpenedToken |> Expect.equal "re-minted" (Some(OpenedToken "opened-id-1"))

                            opened.Head
                            |> Expect.equal
                                "B's version"
                                (Some(StoredVersion.Readable(versionOfSigned (signedBy other 2), None)))
                        | other -> failtest $"expected the Session, got {other}"

                        state.Sessions["s-1"].OpenedWith
                        |> Expect.equal "opened with the head" (Some "plan-2")

                        state.Sessions["s-1"].Opened.OpenedToken
                        |> Expect.equal "held" (Some(OpenedToken "opened-id-1"))

                        state.Challenges |> Expect.isEmpty "challenge dropped"
                        state.Notices |> Expect.isEmpty "notice dropped"

                        Session.blockedBy state.Sessions["s-1"] "pat-1" state
                        |> Expect.isNone "Rule 20 no longer blocks"

                        // the notice is gone with it
                        state
                        |> Machine.seen t1 "s-1" (Some(OpenedToken "opened-id-1"))
                        |> snd
                        |> Expect.isNone "no notice"
                    }

                    test "an older version: opened, still blocked by the head (Rules 18, 20)" {
                        let three =
                            { movedOn with
                                Records =
                                    recordsOf
                                        [
                                            ("pat-1", [ signedBy prescriber 3; signedBy other 2; signedBy prescriber 1 ])
                                        ]
                            }

                        let state, answer = three |> openAt "s-1" "plan-2"

                        match answer with
                        | Some opened ->
                            opened.Head
                            |> Expect.equal
                                "plan-2"
                                (Some(StoredVersion.Readable(versionOfSigned (signedBy other 2), None)))
                        | other -> failtest $"expected the Session, got {other}"

                        Session.blockedBy state.Sessions["s-1"] "pat-1" state
                        |> Option.map _.Id
                        |> Expect.equal "the head still blocks" (Some "plan-3")

                        state
                        |> Machine.seen t1 "s-1" state.Sessions["s-1"].Opened.OpenedToken
                        |> snd
                        |> Expect.isSome "and the notice says so again (Rule 21)"
                    }
                ]


        let challengeTests =
            let minutes (n: float) = TimeSpan.FromMinutes n
            let seconds (n: float) = TimeSpan.FromSeconds n
            let stubPatient = StubEhrPatient.contractPatient
            let otherData = { stubPatient with Department = Some "ICU" }
            let token sid = OpenedToken $"opened-{sid}"

            let userOf id role : UserContext =
                {
                    UserId = id
                    DisplayName = id
                    Role = role
                }

            let prescriber = userOf "prescriber" UserRole.Prescriber
            let other = userOf "prescriber-b" UserRole.Prescriber
            let reader = userOf "reader" UserRole.Reader

            /// A Session as the store holds it after an open.
            let session sid (user: UserContext option) (patient: (string * PatientData) option) openedWith =
                sid, sessionOf sid user (patient |> Option.map (fun (pid, data) -> pid, Some data)) openedWith

            let signedBy (user: UserContext) no (at: DateTime) = signedAt "stub-patient" stubPatient user no at

            let stateOf sessions records =
                { seeded with
                    Sessions = Map.ofList sessions
                    Records = recordsOf records
                }

            let plan = OrderPlan.create stubPatient [||]

            let opened = session "s-1" (Some prescriber) (Some("stub-patient", stubPatient)) None

            let ask now nonces state sid (plan, opened) =
                Machine.challenge
                    now
                    nonces
                    StubDatabase.digest
                    StubAdapters.ehrPatients
                    sid
                    (parsed plan, opened, None)
                    state

            let askWith notice now nonces state sid (plan, opened) =
                Machine.challenge
                    now
                    nonces
                    StubDatabase.digest
                    StubAdapters.ehrPatients
                    sid
                    (parsed plan, opened, Some notice)
                    state

            testList
                "Machine.challenge"
                [
                    test
                        "refuses: no Session, the anonymous Session, no Patient; the plan's own data is the User's (Rules 33, 44)" {
                        stateOf [] [] |> ask t0 (counter "n") <| "s-9" <| (plan, token "s-9")
                        |> snd
                        |> Expect.equal "no session" (SigningOutcome.Refused SigningRefusal.NoSession)

                        stateOf [ session "s-1" None None None ] [] |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "nobody to sign as" (SigningOutcome.Refused SigningRefusal.NotPrescriber)

                        stateOf [ session "s-1" (Some prescriber) None None ] [] |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "no patient" (SigningOutcome.Refused SigningRefusal.NoPatient)

                        // the data the User entered or saw is what the plan carries; the Patient is the Session's
                        stateOf [ opened ] [] |> ask t0 (counter "n")
                        <| "s-1"
                        <| (OrderPlan.create otherData [||], token "s-1")
                        |> snd
                        |> Expect.equal "entered data: issued" (SigningOutcome.ChallengeIssued("n-1", false))
                    }

                    test "a context that followed the data, with the patient of its rules, gets a challenge" {
                        let contextOn (data: PatientData) id =
                            { OrderContext.empty with
                                Id = id
                                PatientData = data
                                Scenarios = [| scenarioWithOrder $"o-{id}" |]
                            }

                        stateOf [ opened ] [] |> ask t0 (counter "n")
                        <| "s-1"
                        <| (OrderPlan.create stubPatient [| contextOn stubPatient "c-1"; contextOn otherData "c-2" |],
                            token "s-1")
                        |> snd
                        |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-1", false))
                    }

                    test "a Session opened on the signed patient, no reading: told unverified as before (Rule 44)" {
                        let state, answer =
                            stateOf [ session "s-1" (Some prescriber) (Some("no-data", otherData)) None ] []
                            |> ask t0 (counter "n")
                            <| "s-1"
                            <| (OrderPlan.create otherData [||], token "s-1")

                        answer
                        |> Expect.equal "unverified: told" (SigningOutcome.DataNotice("n-1", None))

                        state.Challenges |> Expect.isEmpty "no challenge yet"
                    }

                    test
                        "no reading at the reread (the adapter answers none for a reading that is no patient): told unverified" {
                        let state, answer =
                            Machine.challenge
                                t0
                                (counter "n")
                                StubDatabase.digest
                                StubAdapters.noPatientData
                                "s-1"
                                (parsed plan, token "s-1", None)
                                (stateOf [ opened ] [])

                        answer
                        |> Expect.equal "unverified: told" (SigningOutcome.DataNotice("n-1", None))

                        state.Challenges |> Expect.isEmpty "no challenge yet"
                    }

                    test
                        "a challenge on a later day than the open, the EHR unchanged: issued, only the calculated ages differ" {
                        // the Session opened at t0; the challenge reads the EHR again, with the ages of that read
                        let sid, record = session "s-1" (Some prescriber) (Some("stub-patient", stubPatient)) None

                        let ehr = StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient"

                        let record = { record with Opened = { record.Opened with EhrPatient = Some ehr } }

                        let state, answer =
                            Machine.challenge
                                (t0.AddDays 1.0)
                                (counter "n")
                                StubDatabase.digest
                                StubEhrPatient.port
                                sid
                                (parsed plan, token "s-1", None)
                                (stateOf [ (sid, record) ] [])

                        answer
                        |> Expect.equal "issued, not a notice" (SigningOutcome.ChallengeIssued("n-1", false))

                        Session.Reads.sameData state.Challenges[sid].EhrPatient (Some ehr)
                        |> Expect.isTrue "the same EHR data apart from the calculated ages"
                    }

                    test
                        "a challenge after the patient moved to another bed: issued on the new reading, without a notice" {
                        let sid, record = session "s-1" (Some prescriber) (Some("stub-patient", stubPatient)) None
                        let ehr = StubEhrPatient.patient t0 "stub-patient"
                        let moved = { ehr with Bed = Some "NEO 2" }

                        let opened = { record.Opened with EhrPatient = Some { ehr with Bed = Some "NEO 1" } }

                        let state, answer =
                            Machine.challenge
                                t0
                                (counter "n")
                                StubDatabase.digest
                                { StubEhrPatient.port with read = fun _ -> async { return Some moved } }
                                sid
                                (parsed plan, token "s-1", None)
                                (stateOf [ (sid, { record with Opened = opened }) ] [])

                        answer
                        |> Expect.equal "issued, not a notice" (SigningOutcome.ChallengeIssued("n-1", false))

                        state.Challenges[sid].EhrPatient
                        |> Option.bind _.Bed
                        |> Expect.equal "the new bed" (Some "NEO 2")
                    }

                    test "refuses a Reader (Rule 26) before the token is looked at, and a stale token (Rule 34)" {
                        stateOf [ session "s-1" (Some reader) (Some("stub-patient", stubPatient)) None ] []
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "stale")
                        |> snd
                        |> Expect.equal "not a prescriber" (SigningOutcome.Refused SigningRefusal.NotPrescriber)

                        stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (plan, token "s-2")
                        |> snd
                        |> Expect.equal "stale" (SigningOutcome.Refused SigningRefusal.StaleToken)
                    }

                    test
                        "changed or unreadable data is a notice, not a refusal (Rule 44), after the token and before the block" {
                        let state, answer =
                            stateOf [ session "s-1" (Some prescriber) (Some("stub-patient", otherData)) None ] []
                            |> ask t0 (counter "n")
                            <| "s-1"
                            <| (OrderPlan.create otherData [||], token "s-1")

                        answer
                        |> Expect.equal "changed: told" (SigningOutcome.DataNotice("n-1", Some ehrPatient))

                        state.Challenges |> Expect.isEmpty "no challenge yet"

                        state.Notices["s-1"]
                        |> Expect.equal
                            "stored"
                            {
                                Nonce = "n-1"
                                EhrPatient = Some(StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient")
                                PatientData = Some ehrPatient
                                Expiry = t0 + minutes 2.0
                            }

                        stateOf [ session "s-1" (Some prescriber) (Some("no-data", stubPatient)) None ] []
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "unreadable: unverified" (SigningOutcome.DataNotice("n-1", None))

                        stateOf
                            [ session "s-1" (Some prescriber) (Some("no-data", stubPatient)) None ]
                            [ ("no-data", [ signedBy other 1 t0 ]) ]
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "before the block" (SigningOutcome.DataNotice("n-1", None))

                        stateOf [ session "s-1" (Some prescriber) (Some("no-data", stubPatient)) None ] []
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "stale")
                        |> snd
                        |> Expect.equal "after the token" (SigningOutcome.Refused SigningRefusal.StaleToken)
                    }

                    test "a notice drops the Session's earlier challenge: it was over the data before the change" {
                        let nonces = counter "n"

                        let state, issued = stateOf [ opened ] [] |> ask t0 nonces <| "s-1" <| (plan, token "s-1")

                        issued |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-1", false))

                        // the platform's reading changes under the challenge
                        let changed =
                            { state with
                                Sessions =
                                    state.Sessions
                                    |> Map.add
                                        "s-1"
                                        (snd (session "s-1" (Some prescriber) (Some("stub-patient", otherData)) None))
                            }

                        let state, told =
                            ask (t0 + seconds 30.0) nonces changed "s-1" (OrderPlan.create otherData [||], token "s-1")

                        told |> Expect.equal "told" (SigningOutcome.DataNotice("n-2", Some ehrPatient))

                        state.Challenges |> Expect.isEmpty "the earlier challenge is gone"
                    }

                    test
                        "an accepted notice: the challenge over the data as it stands, unverified when unreadable (Rule 44)" {
                        let nonces = counter "n"
                        let changed = session "s-1" (Some prescriber) (Some("stub-patient", otherData)) None

                        let state, _ =
                            stateOf [ changed ] [] |> ask t0 nonces
                            <| "s-1"
                            <| (OrderPlan.create otherData [||], token "s-1")

                        let state, answer = askWith "n-1" (t0 + seconds 5.0) nonces state "s-1" (plan, token "s-1")

                        answer |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-2", false))

                        state.Challenges["s-1"].EhrPatient
                        |> Expect.equal
                            "the platform's reading"
                            (Some(StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient"))

                        state.Challenges["s-1"].Digest
                        |> Expect.equal "over the data told" (StubDatabase.digest (parsed plan))

                        state.Notices |> Expect.isEmpty "the notice is spent"

                        let unreadable = session "s-2" (Some prescriber) (Some("no-data", stubPatient)) None

                        let state, _ = stateOf [ unreadable ] [] |> ask t0 nonces <| "s-2" <| (plan, token "s-2")

                        let state, answer = askWith "n-3" (t0 + seconds 5.0) nonces state "s-2" (plan, token "s-2")

                        answer
                        |> Expect.equal "issued unverified" (SigningOutcome.ChallengeIssued("n-4", false))

                        state.Challenges["s-2"].EhrPatient |> Expect.isNone "unverified"
                    }

                    test "an accepted notice after the patient moved to another bed: issued on the new reading" {
                        let nonces = counter "n"

                        let ask notice bed state =
                            let ehr = StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient"

                            Machine.challenge
                                t0
                                nonces
                                StubDatabase.digest
                                { StubEhrPatient.port with
                                    read = fun _ -> async { return Some { ehr with Bed = Some bed } }
                                }
                                "s-1"
                                (parsed plan, token "s-1", notice)
                                state

                        let state, told =
                            stateOf [ session "s-1" (Some prescriber) (Some("stub-patient", otherData)) None ] []
                            |> ask None "NEO 1"

                        told
                        |> Expect.equal "told of the other data" (SigningOutcome.DataNotice("n-1", Some ehrPatient))

                        let state, answer = state |> ask (Some "n-1") "NEO 2"

                        answer
                        |> Expect.equal "issued, not a second notice" (SigningOutcome.ChallengeIssued("n-2", false))

                        state.Challenges["s-1"].EhrPatient
                        |> Option.bind _.Bed
                        |> Expect.equal "the new bed" (Some "NEO 2")
                    }

                    test "a wrong, spent, expired or unfitting notice token is a fresh notice, never a refusal" {
                        let nonces = counter "n"
                        let changed = session "s-1" (Some prescriber) (Some("stub-patient", otherData)) None

                        let state, _ = stateOf [ changed ] [] |> ask t0 nonces <| "s-1" <| (plan, token "s-1")

                        askWith "n-9" (t0 + seconds 5.0) nonces state "s-1" (plan, token "s-1")
                        |> snd
                        |> Expect.equal "wrong" (SigningOutcome.DataNotice("n-2", Some ehrPatient))

                        askWith "n-1" (t0 + minutes 3.0) nonces state "s-1" (plan, token "s-1")
                        |> snd
                        |> Expect.equal "expired" (SigningOutcome.DataNotice("n-3", Some ehrPatient))

                        let spent, _ = askWith "n-1" (t0 + seconds 5.0) nonces state "s-1" (plan, token "s-1")

                        askWith "n-1" (t0 + seconds 10.0) nonces spent "s-1" (plan, token "s-1")
                        |> snd
                        |> Expect.equal "spent" (SigningOutcome.DataNotice("n-5", Some ehrPatient))

                        // a notice told over another read than the EHR's now does not fit
                        let other =
                            { state with
                                Notices =
                                    state.Notices
                                    |> Map.add
                                        "s-1"
                                        { state.Notices["s-1"] with
                                            EhrPatient = None
                                            PatientData = None
                                        }
                            }

                        askWith "n-1" (t0 + seconds 5.0) nonces other "s-1" (plan, token "s-1")
                        |> snd
                        |> Expect.equal "unfitting" (SigningOutcome.DataNotice("n-6", Some ehrPatient))
                    }

                    test "the same order twice in the plan gets no challenge (Concept 10)" {
                        let twice = planOf stubPatient [| scenarioWithOrder "o-1"; scenarioWithOrder "o-1" |]

                        let state, answer =
                            stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (twice, token "s-1")

                        answer
                        |> Expect.equal "mismatch" (SigningOutcome.Refused SigningRefusal.ChallengeMismatch)

                        state.Challenges |> Expect.isEmpty "nothing stored"

                        let once = planOf stubPatient [| scenarioWithOrder "o-1"; scenarioWithOrder "o-2" |]

                        stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (once, token "s-1")
                        |> snd
                        |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-1", false))
                    }

                    test "a plan holding a nutrition context's order is challenged with that order" {
                        let tpn =
                            { OrderContext.empty with
                                Id = "c-1"
                                Category = OrderCategory.Nutrition NutritionCategory.TPN
                                PatientData = stubPatient
                            }

                        let drug = planOf stubPatient [| scenarioWithOrder "o-drug" |]

                        let plan =
                            { drug with
                                OrderContexts =
                                    Array.append
                                        drug.OrderContexts
                                        [| { tpn with Scenarios = [| scenarioWithOrder "o-tpn" |] } |]
                            }

                        let state, answer =
                            stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (plan, token "s-1")

                        answer |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-1", false))

                        // the digest is over the plan with both orders: another plan does not fit it
                        state.Challenges["s-1"].Digest
                        |> Expect.equal
                            "the drug and the tpn order under the challenge"
                            (StubDatabase.digest (parsed plan))

                        state.Challenges["s-1"].Digest
                        |> Expect.notEqual "not the drug alone" (StubDatabase.digest (parsed drug))
                    }

                    test "refuses when the record moved on (Rule 20): whose version, and when" {
                        let byOther = signedBy other 1 (t0 - minutes 5.0)

                        stateOf [ opened ] [ ("stub-patient", [ byOther ]) ] |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal
                            "opened from nothing"
                            (SigningOutcome.Refused(SigningRefusal.Blocked byOther.Head))

                        let v2 = signedBy other 2 (t0 - minutes 1.0)

                        stateOf
                            [
                                session "s-1" (Some prescriber) (Some("stub-patient", stubPatient)) (Some "plan-1")
                            ]
                            [ ("stub-patient", [ v2; signedBy prescriber 1 (t0 - minutes 5.0) ]) ]
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "opened with v1" (SigningOutcome.Refused(SigningRefusal.Blocked v2.Head))

                        stateOf
                            [
                                session "s-1" (Some prescriber) (Some("stub-patient", stubPatient)) (Some "plan-1")
                            ]
                            [ ("stub-patient", [ signedBy other 1 (t0 - minutes 5.0) ]) ]
                        |> ask t0 (counter "n")
                        <| "s-1"
                        <| (plan, token "s-1")
                        |> snd
                        |> Expect.equal "opened with the head" (SigningOutcome.ChallengeIssued("n-1", false))
                    }

                    test
                        "a refusal stores nothing; an issue stores the challenge over this plan for two minutes (Rules 43, 44)" {
                        let refused, _ = stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (plan, token "s-2")

                        refused.Challenges |> Expect.isEmpty "nothing stored"

                        let state, answer =
                            stateOf [ opened ] [] |> ask t0 (counter "n") <| "s-1" <| (plan, token "s-1")

                        answer |> Expect.equal "issued" (SigningOutcome.ChallengeIssued("n-1", false))

                        state.Challenges["s-1"]
                        |> Expect.equal
                            "stored"
                            {
                                Nonce = "n-1"
                                Digest = StubDatabase.digest (parsed plan)
                                EhrPatient = Some(StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient")
                                Expiry = t0 + minutes 2.0
                            }
                    }

                    test
                        "a second request replaces the Session's challenge, another Session has its own, and both go after two minutes" {
                        let nonces = counter "n"
                        let s2 = session "s-2" (Some other) (Some("stub-patient", stubPatient)) None

                        let state, _ = stateOf [ opened; s2 ] [] |> ask t0 nonces <| "s-1" <| (plan, token "s-1")

                        let state, again = ask (t0 + seconds 10.0) nonces state "s-1" (plan, token "s-1")
                        let state, theirs = ask (t0 + seconds 20.0) nonces state "s-2" (plan, token "s-2")

                        again |> Expect.equal "replaced" (SigningOutcome.ChallengeIssued("n-2", false))
                        theirs
                        |> Expect.equal "their own" (SigningOutcome.ChallengeIssued("n-3", false))
                        state.Challenges |> Map.count |> Expect.equal "one per Session" 2

                        let state, _ = ask (t0 + seconds 10.0 + minutes 2.0) nonces state "s-2" (plan, token "s-2")

                        state.Challenges
                        |> Map.containsKey "s-1"
                        |> Expect.isTrue "s-1 still there at two minutes"

                        let state, _ = ask (t0 + seconds 11.0 + minutes 2.0) nonces state "s-2" (plan, token "s-2")

                        state.Challenges |> Map.containsKey "s-1" |> Expect.isFalse "gone after"
                    }
                ]


        let commitTests =
            let minutes (n: float) = TimeSpan.FromMinutes n
            let seconds (n: float) = TimeSpan.FromSeconds n
            let stubPatient = StubEhrPatient.contractPatient
            let otherData = { stubPatient with Department = Some "ICU" }
            let token sid = OpenedToken $"opened-{sid}"
            let plan = OrderPlan.create stubPatient [||]

            let userOf id role : UserContext =
                {
                    UserId = id
                    DisplayName = id
                    Role = role
                }

            let prescriber = userOf "prescriber" UserRole.Prescriber
            let other = userOf "prescriber-b" UserRole.Prescriber

            let session sid (user: UserContext) patientId openedWith =
                sid, sessionOf sid (Some user) (Some(patientId, Some stubPatient)) openedWith

            let signedBy (user: UserContext) no (at: DateTime) = signedAt "stub-patient" stubPatient user no at

            let challenged sid (at: DateTime) =
                sid, challengeOf $"c-{sid}" stubPatient [||] (Some stubPatient) (at + Session.challengeLifetime)

            /// The registry as the stub has it, for the logins these tests use; `demoted` is a
            /// Prescriber whose Role was withdrawn since the launch.
            let registry (identity: BrowserIdentity) =
                let standing role =
                    Some
                        {
                            User =
                                {
                                    UserId = identity.Login
                                    DisplayName = identity.DisplayName
                                    Role = role
                                }
                            ActivePatientId = Some "stub-patient"
                            MailAddress = $"{identity.Login}@stub.example"
                        }

                match identity.Login with
                | "prescriber"
                | "prescriber-b" -> standing UserRole.Prescriber
                | "demoted" -> standing UserRole.Reader
                | _ -> None

            let outbox () =
                let sent = ref []
                (fun (m: Mail) -> sent.Value <- m :: sent.Value), sent

            let stateOf sessions records challenges =
                { seeded with
                    Sessions = Map.ofList sessions
                    Records = recordsOf records
                    Challenges = Map.ofList challenges
                }

            let submission sid pin key : Signature =
                {
                    Plan = parsed plan
                    Opened = token sid
                    Challenge = $"c-{sid}"
                    Pin = pin
                    IdemKey = key
                }

            /// The commit through the adapter's write phase, the in-memory store's write.
            let submitAt now ids send state sid (s: Signature) =
                StubDatabase.submitWith
                    StubDatabase.persistNothing
                    (fun st ->
                        Session.Ports.commit
                            TimeZoneInfo.Utc
                            now
                            ids
                            StubDatabase.digest
                            (registry >> async.Return)
                            send
                            sid
                            s
                            st
                    )
                    state

            let submit state sid s = submitAt t0 (counter "id") ignore state sid s

            let opened = session "s-1" prescriber "stub-patient" None
            let ready = stateOf [ opened ] [] [ challenged "s-1" t0 ]

            testList
                "Session.commit"
                [
                    test
                        "commits the version: head, base, by and patient from the Session, the plan from the challenge (Rules 33, 34, 42, 45)" {
                        let ids = counter "id"

                        let state, answer = submitAt t0 ids ignore ready "s-1" (submission "s-1" "1234" "k-1")

                        match answer with
                        | SigningOutcome.Submitted(version, _, fresh, _) ->
                            version.Id |> Expect.equal "id" "id-1"
                            version.No |> Expect.equal "the first" 1
                            version.SignedBy.UserId |> Expect.equal "by" prescriber.UserId
                            version.SignedAt |> Expect.equal "at" t0
                            version.Plan |> Expect.equal "the plan as signed" (parsed plan)
                            version.PatientId |> Expect.equal "the Session's patient" "stub-patient"
                            version.Base |> Expect.isNone "from nothing"
                            version.Verified |> Expect.isTrue "the challenge's reading"
                            fresh |> Expect.equal "re-minted" (OpenedToken "opened-id-2")
                            state |> versionsOf "stub-patient" |> Expect.equal "appended" [ version ]
                            state.Challenges |> Expect.isEmpty "spent"
                            state.Sessions["s-1"].OpenedWith |> Expect.equal "the new head" (Some "id-1")
                            state.Sessions["s-1"].Opened.OpenedToken |> Expect.equal "held" (Some fresh)

                            // the version names the patient the Session is for
                            state.Sessions["s-1"].Opened.Head
                            |> Expect.equal
                                "a resume opens on the version just signed, with the Session's identity"
                                (Some(
                                    StoredVersion.Readable(
                                        version,
                                        StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient" |> _.Identity
                                    )
                                ))

                            state.Sessions["s-1"].Opened
                            |> Session.sessionPatientData t0 (fun () -> None) StubEhrPatient.port
                            |> Expect.equal
                                "the Session's patient is the one signed, at the age of the sign"
                                (Some(
                                    version.Plan.PatientData
                                    |> Session.atBirthDate
                                        t0
                                        (StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient" |> _.Identity)
                                ))

                            state.Answered[("s-1", "k-1")] |> fst |> Expect.equal "remembered" answer
                        | other -> failtest $"expected Submitted, got {other}"

                        // a second version over the first, on a new challenge and the re-minted token
                        let state = { state with Challenges = Map.ofList [ challenged "s-1" (t0 + minutes 1.0) ] }

                        let again =
                            { submission "s-1" "1234" "k-2" with
                                Opened = state.Sessions["s-1"].Opened.OpenedToken.Value
                            }

                        match submitAt (t0 + minutes 1.0) ids ignore state "s-1" again |> snd with
                        | SigningOutcome.Submitted(version, _, _, _) ->
                            version.No |> Expect.equal "second" 2
                            version.Base |> Expect.equal "over the first" (Some "id-1")
                        | other -> failtest $"expected Submitted, got {other}"

                        // the old token is stale once re-minted
                        let state = { state with Challenges = Map.ofList [ challenged "s-1" t0 ] }

                        submitAt t0 ids ignore state "s-1" (submission "s-1" "1234" "k-3")
                        |> snd
                        |> Expect.equal "stale" (SigningOutcome.Refused SigningRefusal.StaleToken)
                    }

                    test
                        "the same key again: the same answer, nothing twice; a refusal too, without counting; another Session's key finds nothing (Rule 45)" {
                        let ids = counter "id"

                        let state, first = submitAt t0 ids ignore ready "s-1" (submission "s-1" "1234" "k-1")

                        let state, again =
                            submitAt (t0 + seconds 5.0) ids ignore state "s-1" (submission "s-1" "1234" "k-1")

                        again |> Expect.equal "the first answer" first

                        state
                        |> versionsOf "stub-patient"
                        |> List.length
                        |> Expect.equal "one version" 1

                        let state, wrong = submit ready "s-1" (submission "s-1" "0000" "k-1")

                        wrong
                        |> Expect.equal "wrong" (SigningOutcome.Refused(SigningRefusal.PinWrong 2))

                        let state, wrongAgain = submit state "s-1" (submission "s-1" "0000" "k-1")
                        wrongAgain |> Expect.equal "the same" wrong

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "counted once" 1

                        let s2 = session "s-2" other "stub-patient" None
                        let state = { state with Sessions = state.Sessions |> Map.add (fst s2) (snd s2) }

                        submit state "s-2" { submission "s-2" "1234" "k-1" with Challenge = "none" }
                        |> snd
                        |> Expect.equal "their own ladder" (SigningOutcome.Refused SigningRefusal.ChallengeExpired)
                    }

                    test
                        "refuses: no Session; the Role withdrawn or the registry silent (Rule 38); a stale token; the block (Rule 20), with the PIN never looked at" {
                        submit ready "s-9" (submission "s-9" "1234" "k")
                        |> snd
                        |> Expect.equal "no session" (SigningOutcome.Refused SigningRefusal.NoSession)

                        let demoted = session "s-1" (userOf "demoted" UserRole.Prescriber) "stub-patient" None

                        let state, answer =
                            submit (stateOf [ demoted ] [] [ challenged "s-1" t0 ]) "s-1" (submission "s-1" "1234" "k")

                        answer
                        |> Expect.equal "not a prescriber" (SigningOutcome.Refused SigningRefusal.NotPrescriber)

                        state.Records |> Expect.isEmpty "nothing committed"

                        let unknown = session "s-1" (userOf "gone" UserRole.Prescriber) "stub-patient" None

                        submit (stateOf [ unknown ] [] [ challenged "s-1" t0 ]) "s-1" (submission "s-1" "1234" "k")
                        |> snd
                        |> Expect.equal "fails closed" (SigningOutcome.Refused SigningRefusal.NotPrescriber)

                        let byOther = signedBy other 1 t0

                        let moved = stateOf [ opened ] [ ("stub-patient", [ byOther ]) ] [ challenged "s-1" t0 ]

                        submit moved "s-1" { submission "s-1" "1234" "k" with Opened = OpenedToken "old" }
                        |> snd
                        |> Expect.equal "stale before the head" (SigningOutcome.Refused SigningRefusal.StaleToken)

                        let state, answer = submit moved "s-1" (submission "s-1" "0000" "k")

                        answer
                        |> Expect.equal "blocked" (SigningOutcome.Refused(SigningRefusal.Blocked byOther.Head))

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "not counted" 0

                        state.Challenges
                        |> Map.containsKey "s-1"
                        |> Expect.isTrue "the challenge stands"
                    }

                    test
                        "the same order twice in the plan is a mismatch at the commit too (Concept 10), the PIN never looked at" {
                        let twice = [| scenarioWithOrder "o-1"; scenarioWithOrder "o-1" |]

                        let planted =
                            { snd (challenged "s-1" t0) with
                                Digest = StubDatabase.digest (parsed (planOf stubPatient twice))
                            }

                        let state, answer =
                            submit
                                (stateOf [ opened ] [] [ ("s-1", planted) ])
                                "s-1"
                                { submission "s-1" "0000" "k" with Plan = parsed (planOf stubPatient twice) }

                        answer
                        |> Expect.equal "mismatch" (SigningOutcome.Refused SigningRefusal.ChallengeMismatch)

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "not counted" 0

                        let once = [| scenarioWithOrder "o-1"; scenarioWithOrder "o-2" |]

                        // a context per order, as the plan holds them since they are what is signed
                        let contexts =
                            once
                            |> Array.mapi (fun i sc ->
                                { OrderContext.empty with
                                    Id = $"c-{i}"
                                    PatientData = stubPatient
                                    Scenarios = [| sc |]
                                }
                            )

                        let plan = OrderPlan.create stubPatient contexts

                        let planted = { planted with Digest = StubDatabase.digest (parsed plan) }

                        match
                            submit
                                (stateOf [ opened ] [] [ ("s-1", planted) ])
                                "s-1"
                                { submission "s-1" "1234" "k" with Plan = parsed plan }
                            |> snd
                        with
                        | SigningOutcome.Submitted(version, _, _, _) ->
                            version.Plan.Contexts
                            |> Array.map _.Id
                            |> Expect.equal "the version holds the two contexts" (contexts |> Array.map _.Id)
                        | other -> failtest $"expected Submitted, got {other}"
                    }

                    test "a context changed since the challenge is a mismatch, the PIN never looked at" {
                        let once = [| scenarioWithOrder "o-1" |]

                        let context stepped =
                            { OrderContext.empty with
                                Id = "c-1"
                                PatientData = stubPatient
                                OrderContext.Filter.Generic = Some stepped
                                Scenarios = once
                            }

                        let planted =
                            { snd (challenged "s-1" t0) with
                                Digest =
                                    StubDatabase.digest (
                                        parsed (OrderPlan.create stubPatient [| context "as challenged" |])
                                    )
                            }

                        let plan = OrderPlan.create stubPatient [| context "stepped since" |]

                        let state, answer =
                            submit
                                (stateOf [ opened ] [] [ ("s-1", planted) ])
                                "s-1"
                                { submission "s-1" "1234" "k" with Plan = parsed plan }

                        answer
                        |> Expect.equal "mismatch" (SigningOutcome.Refused SigningRefusal.ChallengeMismatch)

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "not counted" 0
                    }

                    test
                        "unverified, without EHR data: the Session's patient becomes the data signed, so a resume shows it" {
                        let sid, unverified = challenged "s-1" t0

                        let ready =
                            stateOf
                                [ session "s-1" prescriber "no-data" None ]
                                []
                                [
                                    (sid,
                                     { unverified with
                                         Digest = StubDatabase.digest (parsed (OrderPlan.create otherData [||]))
                                         EhrPatient = None
                                     })
                                ]

                        let state, answer =
                            submit
                                ready
                                "s-1"
                                { submission "s-1" "1234" "k-1" with Plan = parsed (OrderPlan.create otherData [||]) }

                        match answer with
                        | SigningOutcome.Submitted(version, _, _, _) ->
                            version.Plan.PatientData
                            |> Expect.equal "the data signed" (parsePatient otherData)
                            version.Verified |> Expect.isFalse "no reading"

                            state.Sessions["s-1"].Opened.PatientId
                            |> Expect.equal "the Session's patient, for the resume" (Some "no-data")

                            state.Sessions["s-1"].Opened
                            |> Session.sessionPatientData t0 (fun () -> None) StubEhrPatient.port
                            |> Expect.equal "the data signed, for the resume" (Some(parsePatient otherData))
                        | other -> failtest $"expected Submitted, got {other}"
                    }

                    test "a changed reading taken at the notice: the Session's patient and bed are the ones signed" {
                        let sid, over = challenged "s-1" t0

                        let reading = { ehrOf "stub-patient" otherData with Bed = Some "NEO 2" }

                        let ready =
                            stateOf
                                [ opened ]
                                []
                                [
                                    (sid,
                                     { over with
                                         Digest = StubDatabase.digest (parsed (OrderPlan.create otherData [||]))
                                         EhrPatient = Some reading
                                     })
                                ]

                        let state, answer =
                            submit
                                ready
                                "s-1"
                                { submission "s-1" "1234" "k-1" with Plan = parsed (OrderPlan.create otherData [||]) }

                        match answer with
                        | SigningOutcome.Submitted(version, _, _, _) ->
                            version.Verified |> Expect.isTrue "the reading"

                            state.Sessions["s-1"].Opened
                            |> Session.sessionPatientData t0 (fun () -> None) StubEhrPatient.port
                            |> Option.bind PatientData.department
                            |> Expect.equal "the data signed, not the data opened on" otherData.Department

                            state.Sessions["s-1"].Opened.EhrPatient
                            |> Option.bind _.Bed
                            |> Expect.equal "the bed at the signing" (Some "NEO 2")
                        | other -> failtest $"expected Submitted, got {other}"
                    }

                    test
                        "refuses on the challenge: none, expired, another nonce, another plan (Rule 43), with the PIN never looked at" {
                        submit (stateOf [ opened ] [] []) "s-1" (submission "s-1" "1234" "k")
                        |> snd
                        |> Expect.equal "none" (SigningOutcome.Refused SigningRefusal.ChallengeExpired)

                        submitAt (t0 + minutes 3.0) (counter "id") ignore ready "s-1" (submission "s-1" "1234" "k")
                        |> snd
                        |> Expect.equal "expired" (SigningOutcome.Refused SigningRefusal.ChallengeExpired)

                        submit ready "s-1" { submission "s-1" "1234" "k" with Challenge = "c-other" }
                        |> snd
                        |> Expect.equal "another nonce" (SigningOutcome.Refused SigningRefusal.ChallengeMismatch)

                        let state, answer =
                            submit
                                ready
                                "s-1"
                                { submission "s-1" "0000" "k" with Plan = parsed (OrderPlan.create otherData [||]) }

                        answer
                        |> Expect.equal "another plan" (SigningOutcome.Refused SigningRefusal.ChallengeMismatch)

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "not counted" 0
                    }

                    test
                        "a wrong PIN counts and keeps the challenge; the third ends the Session, locks and mails (Rules 10, 27, 28)" {
                        let send, sent = outbox ()

                        let state, first = submitAt t0 (counter "id") send ready "s-1" (submission "s-1" "0000" "k-1")

                        first
                        |> Expect.equal "two left" (SigningOutcome.Refused(SigningRefusal.PinWrong 2))

                        state.Challenges
                        |> Map.containsKey "s-1"
                        |> Expect.isTrue "the challenge stands"

                        match
                            submitAt t0 (counter "id") send state "s-1" (submission "s-1" "1234" "k-2")
                            |> snd
                        with
                        | SigningOutcome.Submitted _ -> ()
                        | other -> failtest $"expected Submitted on the same challenge, got {other}"

                        let state, second =
                            submitAt (t0 + seconds 10.0) (counter "id") send state "s-1" (submission "s-1" "0000" "k-2")

                        second
                        |> Expect.equal "one left" (SigningOutcome.Refused(SigningRefusal.PinWrong 1))

                        let state, third =
                            submitAt (t0 + seconds 20.0) (counter "id") send state "s-1" (submission "s-1" "0000" "k-3")

                        third
                        |> Expect.equal "the limit" (SigningOutcome.Refused SigningRefusal.PinLimit)

                        state.Sessions |> Map.containsKey "s-1" |> Expect.isFalse "the Session is gone"

                        state.Endings
                        |> Map.tryFind "s-1"
                        |> Option.map fst
                        |> Expect.equal "marked" (Some SessionEnding.WrongPinLimit)

                        state.Challenges |> Expect.isEmpty "the challenge is gone"
                        let c = Session.credentialOf "prescriber" state
                        c.WrongCount |> Expect.equal "three" 3
                        c.LockedUntil |> Expect.equal "a minute" (Some(t0 + seconds 20.0 + minutes 1.0))
                        sent.Value |> List.length |> Expect.equal "one mail" 1

                        sent.Value.Head.To
                        |> Expect.equal "to the registry's address" "prescriber@stub.example"

                        sent.Value.Head.Subject |> Expect.equal "subject" "GenPRES: signing is locked"
                    }

                    test
                        "after a relaunch: a right PIN while locked is refused without counting, a wrong one pushes the lock out, and after the lock it signs" {
                        let send, _ = outbox ()

                        let locked, _ =
                            [ "k-1"; "k-2"; "k-3" ]
                            |> List.fold
                                (fun (s, at) k ->
                                    submitAt at (counter "id") send s "s-1" (submission "s-1" "0000" k) |> fst,
                                    at + seconds 10.0
                                )
                                (ready, t0)

                        let until = (Session.credentialOf "prescriber" locked).LockedUntil.Value
                        let s2 = session "s-2" prescriber "stub-patient" None

                        let relaunched =
                            { locked with
                                Sessions = Map.ofList [ s2 ]
                                Challenges = Map.ofList [ challenged "s-2" until ]
                            }

                        let inside = until - seconds 30.0

                        let state, answer =
                            submitAt inside (counter "id") send relaunched "s-2" (submission "s-2" "1234" "k-4")

                        answer
                        |> Expect.equal "locked" (SigningOutcome.Refused(SigningRefusal.Locked until))

                        (Session.credentialOf "prescriber" state).WrongCount
                        |> Expect.equal "not counted" 3

                        state.Sessions
                        |> Map.containsKey "s-2"
                        |> Expect.isTrue "this Session did nothing wrong"

                        let state, pushed =
                            submitAt inside (counter "id") send state "s-2" (submission "s-2" "0000" "k-5")

                        pushed
                        |> Expect.equal
                            "locked longer"
                            (SigningOutcome.Refused(SigningRefusal.Locked(inside + minutes 2.0)))

                        (Session.credentialOf "prescriber" state).WrongCount |> Expect.equal "counted" 4

                        let later = inside + minutes 2.0
                        let state = { state with Challenges = Map.ofList [ challenged "s-2" later ] }

                        match submitAt later (counter "id") send state "s-2" (submission "s-2" "1234" "k-6") with
                        | state, SigningOutcome.Submitted _ ->
                            (Session.credentialOf "prescriber" state).WrongCount |> Expect.equal "zeroed" 0
                        | _, other -> failtest $"expected Submitted, got {other}"
                    }
                ]


        let tests =
            testList
                "Session"
                [
                    presentTests
                    callbackTests
                    portTests
                    directoryTests
                    identityCookieTests
                    pinHashTests
                    credentialTests
                    standingTests
                    credentialStoreTests
                    mailTests
                    helperTests
                    suspendTests
                    findTests
                    supplyTests
                    dropTests
                    seenTests
                    openVersionTests
                    challengeTests
                    commitTests
                ]


    /// An in-memory cookie: what the browser would hold after the response.
    let memoryCookie (initial: string option) =
        let value = ref initial

        {
            SessionCookie.read = fun () -> value.Value
            write = fun id -> value.Value <- Some id
            delete = fun () -> value.Value <- None
        },
        value


    /// An in-memory state cookie: what the browser would hold after the redirect.
    let memoryStateCookie (initial: string option) =
        let value = ref initial

        {
            LaunchStateCookie.read = fun state -> value.Value |> Option.filter ((=) state)
            write = fun state -> value.Value <- Some state
        },
        value


    /// An in-memory enrolment cookie: the attempt the browser would hold, and until when.
    let memoryEnrolmentCookie (initial: string option) =
        let value = ref initial
        let until = ref None

        {
            EnrolmentCookie.read = fun () -> value.Value
            write =
                fun attempt u ->
                    value.Value <- Some attempt
                    until.Value <- Some u
            delete = fun () -> value.Value <- None
        },
        value,
        until


    /// A browser that holds no attempt.
    let noEnrolment () =
        let cookie, _, _ = memoryEnrolmentCookie None
        cookie


    /// The stub env with a fresh session port over a store of `newStore`, its own stub directory
    /// and outbox.
    let envWithStubMail newStore () =
        let outbox = StubMail.make ()
        let port, _, directory = makePortWith newStore outbox

        directory,
        outbox,

        { makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk OrderContext.empty) with
            session = port
            today = fun () -> today0
        }


    let envWithStub newStore () =
        let directory, _, env = envWithStubMail newStore ()
        directory, env


    /// Runs the whole hop for `choice`: present, the stub IdentityProvider, the callback.
    /// Returns the redirect the callback answered with.
    /// The whole hop for `choice`, the stub IdentityProvider issuing its code for `patientId`
    /// (the launch page's PatientId, which the Launch must name too).
    let openViaFor
        (patientId: string)
        (directory: StubDirectory.Directory)
        env
        (cookie: SessionCookie)
        (stateCookie: LaunchStateCookie)
        (enrolment: EnrolmentCookie)
        launch
        key
        choice
        =
        async {
            let! outcome = LaunchCommand.processCmd env cookie stateCookie (LaunchCommand.PresentLaunch(launch, key))

            match outcome with
            | LaunchOutcome.RedirectTo url ->
                let state = url.Substring(url.IndexOf "state=" + 6) |> Uri.UnescapeDataString

                let cb: Callback =
                    if choice = "none" then
                        {
                            State = state
                            StateCookie = None
                            Code = None
                            Error = Some "no-identity"
                        }
                    else
                        {
                            State = state
                            StateCookie = None
                            Code = Some(directory.issue choice patientId)
                            Error = None
                        }

                return! LaunchCommand.processCallback env cookie stateCookie enrolment cb
            | other -> return failtest $"expected RedirectTo, got {other}"
        }


    /// The whole hop for the stub patient.
    let openVia directory env cookie stateCookie enrolment launch key choice =
        openViaFor "stub-patient" directory env cookie stateCookie enrolment launch key choice


    /// A fresh sealed Launch under `nonce` for the stub patient.
    let present nonce key =
        LaunchCommand.PresentLaunch(mintFor $"n-{nonce}" "stub-patient", key)


    let sealTests =
        let claims: LaunchSeal.Claims =
            {
                PatientId = "p-1"
                Nonce = "n-1"
                Expiry = t0 + lifetime
            }

        testList
            "LaunchSeal"
            [
                test "a minted Launch verifies to its claims" {
                    LaunchSeal.mint sealKey claims
                    |> LaunchSeal.verify t0 sealKey
                    |> Expect.equal "claims" (Ok claims)
                }

                test "the token has two base64url parts and no padding" {
                    let (Launch text) = LaunchSeal.mint sealKey claims
                    let parts = text.Split('.')
                    parts.Length |> Expect.equal "two parts" 2

                    for p in parts do
                        (p.Contains "=" || p.Contains "+" || p.Contains "/")
                        |> Expect.isFalse "no padding, no + or /"
                }

                test "another key does not verify" {
                    LaunchSeal.mint sealKey claims
                    |> LaunchSeal.verify t0 otherSealKey
                    |> Expect.equal "invalid" (Error LaunchRefusal.LaunchInvalid)
                }

                test "a payload swapped under a signature does not verify" {
                    let (Launch text) = LaunchSeal.mint sealKey claims
                    let signature = text.Split('.')[1]

                    let (Launch other) = LaunchSeal.mint sealKey { claims with PatientId = "p-2" }
                    let payload = other.Split('.')[0]

                    Launch $"{payload}.{signature}"
                    |> LaunchSeal.verify t0 sealKey
                    |> Expect.equal "invalid" (Error LaunchRefusal.LaunchInvalid)
                }

                test "garbage, empty, null and one-part texts are invalid" {
                    for text in [ "garbage"; ""; null; "a.b.c"; "!!.??"; "eyJ9.abc" ] do
                        Launch text
                        |> LaunchSeal.verify t0 sealKey
                        |> Expect.equal $"'{text}'" (Error LaunchRefusal.LaunchInvalid)
                }

                test "past the expiry the Launch is expired, not invalid" {
                    LaunchSeal.mint sealKey claims
                    |> LaunchSeal.verify (t0 + lifetime + TimeSpan.FromSeconds 1.0) sealKey
                    |> Expect.equal "expired" (Error LaunchRefusal.LaunchExpired)
                }

                test "empty claims are invalid even under the right seal" {
                    LaunchSeal.mint sealKey { claims with PatientId = "" }
                    |> LaunchSeal.verify t0 sealKey
                    |> Expect.equal "invalid" (Error LaunchRefusal.LaunchInvalid)
                }
            ]


    let stubLaunchTests =
        testList
            "StubLaunch"
            [
                test "mint gives a Launch that verifies to the posted PatientId, one lifetime long" {
                    StubLaunch.mint t0 (fun () -> "nonce-x") sealKey "p-9"
                    |> LaunchSeal.verify t0 sealKey
                    |> Expect.equal
                        "claims"
                        (Ok
                            {
                                LaunchSeal.PatientId = "p-9"
                                LaunchSeal.Nonce = "nonce-x"
                                LaunchSeal.Expiry = t0 + StubLaunch.lifetime
                            })
                }

                test "a blank PatientId falls back to the stub patient" {
                    StubLaunch.mint t0 (fun () -> "n") sealKey "  "
                    |> LaunchSeal.verify t0 sealKey
                    |> Result.map _.PatientId
                    |> Expect.equal "the stub patient" (Ok "123456")
                }

                test "the launch url is the hash form with the token escaped" {
                    StubLaunch.launchUrl (Launch "a.b")
                    |> Expect.equal "url" "/#/session?launch=a.b"

                    StubLaunch.launchUrl (Launch "a+b/c=")
                    |> Expect.equal "escaped" "/#/session?launch=a%2Bb%2Fc%3D"
                }

                test "the page offers every identity choice and names the no-data patient" {
                    for c in StubDirectory.choices do
                        StubLaunch.page.Contains $"name=\"identity\" value=\"{c}\"" |> Expect.isTrue c

                    StubLaunch.page.Contains "no-data" |> Expect.isTrue "no-data hint"
                }

                test "the page has no inline script and posts to its own path" {
                    StubLaunch.page.Contains "<script" |> Expect.isFalse "no script"

                    StubLaunch.page.Contains $"action=\"{StubLaunch.path}\""
                    |> Expect.isTrue "posts to itself"

                    StubLaunch.page.Contains "name=\"pid\"" |> Expect.isTrue "pid field"
                }
            ]


    let compositionTests (newStore: unit -> StubDatabase.SessionStore) =
        testList
            "processLaunch, processCallback and processSession"
            [
                testAsync
                    "getSettings answers the settings the host composed with, no departments or locations before a load" {
                    let settings =
                        {
                            ServerSettings.Language = Informedica.GenPRES.Shared.Localization.French
                            IsDemo = false
                            Departments = [||]
                            Locations = [||]
                            DefaultLocation = None
                            Help = Map.empty
                        }

                    let withNames departments locations =
                        { settings with
                            Departments = departments |> Array.map Some
                            Locations = locations
                        }

                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api = CompositionRoot.compose (fun () -> None) withNames env cookie stateCookie (noEnrolment ())
                    let! answer = api.getSettings ()

                    answer
                    |> Expect.equal "the rest as composed, no departments or locations" settings
                }

                testAsync
                    "getSettings carries the departments and the locations once the resources are loaded, the rest as composed" {
                    let settings =
                        {
                            ServerSettings.Language = Informedica.GenPRES.Shared.Localization.French
                            IsDemo = false
                            Departments = [||]
                            Locations = [||]
                            DefaultLocation = None
                            Help = Map.empty
                        }

                    let withNames departments locations =
                        { settings with
                            Departments = departments |> Array.map Some
                            Locations = locations
                        }

                    let _, env = envWithStub newStore ()

                    let env =
                        { env with
                            departments = fun () -> [| "ICC"; "ICK"; "NEO" |]
                            locations = fun () -> [| "AMC"; "UMCU" |]
                        }

                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api = CompositionRoot.compose (fun () -> None) withNames env cookie stateCookie (noEnrolment ())
                    let! answer = api.getSettings ()

                    answer
                    |> Expect.equal
                        "the names overlaid"
                        { settings with
                            Departments = [| Some "ICC"; Some "ICK"; Some "NEO" |]
                            Locations = [| "AMC"; "UMCU" |]
                        }
                }

                testAsync "getLocalization answers the rows the host composed with" {
                    let rows = [| [| "Term"; "English" |]; [| "Hello"; "Hello" |] |]
                    let settings _ _ = Unchecked.defaultof<ServerSettings>
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api =
                        CompositionRoot.compose (fun () -> Some rows) settings env cookie stateCookie (noEnrolment ())
                    let! answer = api.getLocalization ()

                    answer |> Expect.equal "the rows" (Some rows)
                }

                testAsync "the localization is read at each getLocalization call and not by getSettings" {
                    let mutable reads = 0

                    let localization () =
                        reads <- reads + 1
                        None

                    let settings _ _ = Unchecked.defaultof<ServerSettings>
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let api = CompositionRoot.compose localization settings env cookie stateCookie (noEnrolment ())

                    let! _ = api.getSettings ()
                    reads |> Expect.equal "not read" 0

                    let! _ = api.getLocalization ()
                    let! _ = api.getLocalization ()
                    reads |> Expect.equal "read at each call" 2
                }

                testAsync "getLocalization answers None when the host composed without a localization" {
                    let settings _ _ = Unchecked.defaultof<ServerSettings>
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api = CompositionRoot.compose (fun () -> None) settings env cookie stateCookie (noEnrolment ())
                    let! answer = api.getLocalization ()

                    answer |> Expect.isNone "no localization"
                }

                testAsync
                    "PresentLaunch: a sealed Launch answers RedirectTo and writes the state cookie, not the session cookie" {
                    let _, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, heldState = memoryStateCookie None

                    match! LaunchCommand.processCmd env cookie stateCookie (present "1" keyA) with
                    | LaunchOutcome.RedirectTo url ->
                        url |> Expect.stringStarts "to the IdentityProvider" "/authorize?state="
                        heldState.Value |> Expect.isSome "state cookie written"
                        url |> Expect.stringContains "the same state" heldState.Value.Value
                        held.Value |> Expect.isNone "no session cookie yet"
                    | other -> failtest $"expected RedirectTo, got {other}"
                }

                testAsync "PresentLaunch: a refusal writes no cookie" {
                    let _, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, heldState = memoryStateCookie None

                    let! outcome =
                        LaunchCommand.processCmd
                            env
                            cookie
                            stateCookie
                            (LaunchCommand.PresentLaunch(Launch "not-a-launch", keyA))

                    outcome
                    |> Expect.equal "refused" (LaunchOutcome.Refused LaunchRefusal.LaunchInvalid)

                    held.Value |> Expect.isNone "no session cookie"
                    heldState.Value |> Expect.isNone "no state cookie"
                }

                testAsync "processCallback: Opened writes the session id to the cookie and sends the browser to the app" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! redirect =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    redirect |> Expect.equal "to the app" "/#/session"
                    held.Value |> Expect.isSome "cookie holds the id"

                    match! env.session.find held.Value.Value with
                    | SessionLookup.Found session ->
                        session.User
                        |> Option.map _.UserId
                        |> Expect.equal "the opened session" (Some "prescriber")
                    | other -> failtest $"expected Found, got {other}"
                }

                testAsync "processCallback: a refusal writes no session cookie and names the reason in the url" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! redirect =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "unknown"

                    redirect |> Expect.equal "refused" "/#/session?refused=no-role"
                    held.Value |> Expect.isNone "no cookie"
                }

                testAsync "processCallback: without the state cookie the callback is invalid" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, heldState = memoryStateCookie None

                    let! outcome = LaunchCommand.processCmd env cookie stateCookie (present "1" keyA)

                    let state =
                        match outcome with
                        | LaunchOutcome.RedirectTo url -> url.Substring(url.IndexOf "state=" + 6)
                        | other -> failtest $"{other}"

                    // another browser: it has no state cookie
                    let noCookie, _ = memoryStateCookie None

                    let! redirect =
                        LaunchCommand.processCallback
                            env
                            cookie
                            noCookie
                            (noEnrolment ())
                            {
                                State = state
                                StateCookie = None
                                Code = Some(directory.issue "prescriber" "stub-patient")
                                Error = None
                            }

                    redirect |> Expect.equal "invalid" "/#/session?refused=invalid"
                    held.Value |> Expect.isNone "no cookie"
                    heldState.Value |> Expect.isSome "the first browser's state cookie is untouched"
                }

                testAsync
                    "processCallback: a reload after a newer launch of the same login keeps the newer session's cookie" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! outcome =
                        LaunchCommand.processCmd
                            env
                            cookie
                            stateCookie
                            (LaunchCommand.PresentLaunch(mintFor "n-1" "stub-patient", keyA))

                    let state1 =
                        match outcome with
                        | LaunchOutcome.RedirectTo url -> url.Substring(url.IndexOf "state=" + 6)
                        | other -> failtest $"{other}"

                    let cb1: Callback =
                        {
                            State = state1
                            StateCookie = None
                            Code = Some(directory.issue "prescriber" "stub-patient")
                            Error = None
                        }

                    let! _ = LaunchCommand.processCallback env cookie stateCookie (noEnrolment ()) cb1
                    let first = held.Value.Value

                    // the same login launches again in another tab: the first Session is replaced
                    let stateCookie2, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie2
                            (noEnrolment ())
                            (mintFor "n-2" "stub-patient")
                            keyB
                            "prescriber"

                    let second = held.Value.Value
                    second |> Expect.notEqual "a newer session" first

                    // the first tab reloads its callback
                    let! redirect = LaunchCommand.processCallback env cookie stateCookie (noEnrolment ()) cb1
                    redirect |> Expect.equal "to the app" "/#/session"
                    held.Value |> Expect.equal "the newer cookie stays" (Some second)
                }

                testAsync "GetSession: no cookie is None" {
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let! response = SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession
                    response |> Expect.equal "none" (SessionResponse.SessionResp None)
                }

                testAsync "GetSession: the cookie of an opened session finds it, without the id" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let later, _ = memoryCookie held.Value

                    match! SessionCommand.processCmd env later (noEnrolment ()) SessionCommand.GetSession with
                    | SessionResponse.SessionResp(Some session) ->
                        session.User
                        |> Option.map _.DisplayName
                        |> Expect.equal "user" (Some "Prescriber A")
                    | other -> failtest $"expected the session, got {other}"
                }

                testAsync
                    "GetSession: after a newer launch of the same login the ending is told until the client closes to acknowledge (Rule 11)" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let first = held.Value.Value

                    let stateCookie2, _ = memoryStateCookie None
                    let other, _ = memoryCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            other
                            stateCookie2
                            (noEnrolment ())
                            (mintFor "n-2" "stub-patient")
                            keyB
                            "prescriber"

                    // the first browser still holds its cookie
                    let firstBrowser, heldFirst = memoryCookie (Some first)

                    let! told = SessionCommand.processCmd env firstBrowser (noEnrolment ()) SessionCommand.GetSession

                    told
                    |> Expect.equal "told" (SessionResponse.SessionEnded SessionEnding.SupersededByLaunch)

                    heldFirst.Value |> Expect.equal "cookie kept until acknowledged" (Some first)

                    // the answer was lost: the browser asks again and is told again
                    let! second = SessionCommand.processCmd env firstBrowser (noEnrolment ()) SessionCommand.GetSession

                    second
                    |> Expect.equal "told again" (SessionResponse.SessionEnded SessionEnding.SupersededByLaunch)

                    // the client acknowledges with a close: cookie deleted, ending dropped
                    let! closed =
                        SessionCommand.processCmd env firstBrowser (noEnrolment ()) (SessionCommand.CloseSession None)

                    closed |> Expect.equal "closed" SessionResponse.SessionClosed
                    heldFirst.Value |> Expect.isNone "cookie deleted"

                    let stale, _ = memoryCookie (Some first)
                    let! third = SessionCommand.processCmd env stale (noEnrolment ()) SessionCommand.GetSession
                    third |> Expect.equal "nothing left to tell" (SessionResponse.SessionResp None)
                }

                testAsync "GetSession: a cookie for an unknown session is None" {
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie (Some "stale")
                    let! response = SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession
                    response |> Expect.equal "none" (SessionResponse.SessionResp None)
                }

                testAsync "CloseSession: closes the session and deletes the cookie" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let id = held.Value.Value
                    let! token = tokenOf env.session id

                    let! response =
                        SessionCommand.processCmd env cookie (noEnrolment ()) (SessionCommand.CloseSession token)

                    response |> Expect.equal "closed" SessionResponse.SessionClosed
                    held.Value |> Expect.isNone "cookie deleted"
                    let! found = env.session.find id
                    found |> Expect.equal "session gone" SessionLookup.NotFound
                }

                testAsync "CloseSession without a cookie still deletes (idempotent)" {
                    let _, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None

                    let! response =
                        SessionCommand.processCmd env cookie (noEnrolment ()) (SessionCommand.CloseSession None)

                    response |> Expect.equal "closed" SessionResponse.SessionClosed
                    held.Value |> Expect.isNone "still none"
                }

                testAsync "CloseSession deletes the cookie even when the port's close throws" {
                    let _, env = envWithStub newStore ()

                    let env =
                        { env with
                            session =
                                { env.session with
                                    closeTab = fun _ _ -> async { return raise (InvalidOperationException "boom") }
                                }
                        }

                    let cookie, held = memoryCookie (Some "session-1")

                    let! result =
                        SessionCommand.processCmd env cookie (noEnrolment ()) (SessionCommand.CloseSession None)
                        |> Async.Catch

                    match result with
                    | Choice2Of2 _ -> held.Value |> Expect.isNone "cookie deleted before the exception propagated"
                    | Choice1Of2 _ -> failtest "expected the exception to propagate"
                }

                testAsync "sessionDisabled refuses every launch and callback as invalid and finds nothing" {
                    let _, env = envWithStub newStore ()
                    let env = { env with session = Adapters.sessionDisabled }
                    let cookie, held = memoryCookie (Some "any")
                    let stateCookie, _ = memoryStateCookie (Some "st")

                    let! outcome = LaunchCommand.processCmd env cookie stateCookie (present "1" keyA)

                    outcome
                    |> Expect.equal "invalid" (LaunchOutcome.Refused LaunchRefusal.LaunchInvalid)

                    let! redirect =
                        LaunchCommand.processCallback
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            {
                                State = "st"
                                StateCookie = None
                                Code = Some "c"
                                Error = None
                            }

                    redirect |> Expect.equal "invalid" "/#/session?refused=invalid"
                    held.Value |> Expect.equal "cookie untouched" (Some "any")

                    let! response = SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession
                    response |> Expect.equal "nothing" (SessionResponse.SessionResp None)
                }
            ]


    /// The code the newest confirmation mail in the outbox carries.
    let mailedCode (outbox: StubMail.Outbox) =
        let body = (outbox.sent () |> List.find (fun m -> m.Subject.Contains "confirmation code")).Body

        let i = body.IndexOf "code is " + 8
        body.Substring(i, 6)


    let enrolmentCompositionTests (newStore: unit -> StubDatabase.SessionStore) =
        testList
            "processCallback and processSession while enrolling (UC-2)"
            [
                testAsync
                    "no-pin: the callback sets the enrolment cookie, GetSession tells the pending enrolment, SupplyPin opens and swaps the cookies" {
                    let directory, outbox, env = envWithStubMail newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let enrolment, attempt, until = memoryEnrolmentCookie None

                    let! redirect =
                        openVia directory env cookie stateCookie enrolment (mintFor "n-1" "stub-patient") keyA "no-pin"

                    redirect |> Expect.equal "to the app" "/#/session"
                    held.Value |> Expect.isNone "no session cookie"
                    attempt.Value |> Expect.isSome "enrolment cookie"

                    until.Value
                    |> Expect.equal "until the code expires" (Some(t0 + Session.codeLifetime))

                    let! pending = SessionCommand.processCmd env cookie enrolment SessionCommand.GetSession

                    pending
                    |> Expect.equal
                        "pending"
                        (SessionResponse.EnrolmentPending
                            {
                                DisplayName = "Stub Prescriber (no PIN)"
                                MailHint = "n***@stub.example"
                            })

                    let! wrong =
                        SessionCommand.processCmd env cookie enrolment (SessionCommand.SupplyPin("000000", "2468"))

                    wrong
                    |> Expect.equal "wrong code" (SessionResponse.PinRefused(PinRefusal.WrongCode 2))

                    attempt.Value |> Expect.isSome "cookie kept"

                    let! opened =
                        SessionCommand.processCmd
                            env
                            cookie
                            enrolment
                            (SessionCommand.SupplyPin(mailedCode outbox, "2468"))

                    match opened with
                    | SessionResponse.SessionResp(Some session) ->
                        session.User |> Option.map _.UserId |> Expect.equal "user" (Some "no-pin")
                    | other -> failtest $"expected SessionResp, got {other}"

                    held.Value |> Expect.isSome "session cookie set"
                    attempt.Value |> Expect.isNone "enrolment cookie deleted"
                    outbox.sent () |> List.length |> Expect.equal "two mails" 2

                    let! found = SessionCommand.processCmd env cookie enrolment SessionCommand.GetSession

                    match found with
                    | SessionResponse.SessionResp(Some _) -> ()
                    | other -> failtest $"expected the Session, got {other}"
                }

                testAsync "a void code deletes the enrolment cookie; a gone attempt at GetSession does too" {
                    let directory, _, env = envWithStubMail newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let enrolment, attempt, _ = memoryEnrolmentCookie None

                    let! _ =
                        openVia directory env cookie stateCookie enrolment (mintFor "n-1" "stub-patient") keyA "no-pin"

                    for _ in 1..2 do
                        let! _ =
                            SessionCommand.processCmd env cookie enrolment (SessionCommand.SupplyPin("000000", "2468"))

                        ()

                    let! void' =
                        SessionCommand.processCmd env cookie enrolment (SessionCommand.SupplyPin("000000", "2468"))

                    void' |> Expect.equal "void" (SessionResponse.PinRefused PinRefusal.CodeVoid)
                    attempt.Value |> Expect.isNone "cookie deleted"

                    let stale, attemptRef, _ = memoryEnrolmentCookie (Some "gone")
                    let! nothing = SessionCommand.processCmd env cookie stale SessionCommand.GetSession
                    nothing |> Expect.equal "nothing" (SessionResponse.SessionResp None)
                    attemptRef.Value |> Expect.isNone "stale cookie deleted"
                }

                testAsync
                    "SupplyPin without an enrolment cookie is expired; CloseSession while enrolling drops the attempt" {
                    let directory, _, env = envWithStubMail newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! expired =
                        SessionCommand.processCmd
                            env
                            cookie
                            (noEnrolment ())
                            (SessionCommand.SupplyPin("123456", "2468"))

                    expired
                    |> Expect.equal "expired" (SessionResponse.PinRefused PinRefusal.AttemptExpired)

                    let enrolment, attempt, _ = memoryEnrolmentCookie None

                    let! _ =
                        openVia directory env cookie stateCookie enrolment (mintFor "n-1" "stub-patient") keyA "no-pin"

                    let held = attempt.Value
                    let! closed = SessionCommand.processCmd env cookie enrolment (SessionCommand.CloseSession None)
                    closed |> Expect.equal "closed" SessionResponse.SessionClosed
                    attempt.Value |> Expect.isNone "cookie deleted"
                    let stale, _, _ = memoryEnrolmentCookie held
                    let! nothing = SessionCommand.processCmd env cookie stale SessionCommand.GetSession
                    nothing |> Expect.equal "the attempt is gone" (SessionResponse.SessionResp None)
                }

                testAsync "the Session wins over a stale enrolment cookie" {
                    let directory, _, env = envWithStubMail newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let enrolment, _, _ = memoryEnrolmentCookie (Some "stale")

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            enrolment
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! found = SessionCommand.processCmd env cookie enrolment SessionCommand.GetSession

                    match found with
                    | SessionResponse.SessionResp(Some _) -> ()
                    | other -> failtest $"expected the Session, got {other}"
                }

                testAsync "an enrolling callback replaces the Session this browser still held" {
                    let directory, _, env = envWithStubMail newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let enrolment, attempt, _ = memoryEnrolmentCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            enrolment
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let old = held.Value
                    old |> Expect.isSome "a Session"

                    let! _ =
                        openVia directory env cookie stateCookie enrolment (mintFor "n-2" "stub-patient") keyB "no-pin"

                    held.Value |> Expect.isNone "session cookie gone"
                    attempt.Value |> Expect.isSome "enrolment cookie"
                    let! pending = SessionCommand.processCmd env cookie enrolment SessionCommand.GetSession

                    match pending with
                    | SessionResponse.EnrolmentPending _ -> ()
                    | other -> failtest $"expected EnrolmentPending, got {other}"

                    let! gone = env.session.find old.Value
                    gone |> Expect.equal "the old Session is closed" SessionLookup.NotFound
                }

                testAsync "the disabled port refuses to enrol" {
                    let cookie, _ = memoryCookie None
                    let enrolment, attempt, _ = memoryEnrolmentCookie (Some "any")

                    let env = { snd (envWithStub newStore ()) with session = Adapters.sessionDisabled }

                    let! refused =
                        SessionCommand.processCmd env cookie enrolment (SessionCommand.SupplyPin("123456", "2468"))

                    refused
                    |> Expect.equal "expired" (SessionResponse.PinRefused PinRefusal.AttemptExpired)

                    attempt.Value |> Expect.isNone "cookie deleted"
                }
            ]


    let signingCompositionTests (newStore: unit -> StubDatabase.SessionStore) =
        /// The Session the cookie names, as the client holds it.
        let sessionOf env cookie =
            async {
                match! SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession with
                | SessionResponse.SessionResp(Some opened) -> return opened
                | other -> return failtest $"expected an open Session, got {other}"
            }

        let challengeOver (opened: SessionOpened) =
            // the plan carries the Session's data, or, without any, data entered by hand
            let patient =
                opened.PatientContext
                |> Option.bind _.PatientData
                |> Option.defaultValue StubEhrPatient.contractPatient

            SigningCommand.RequestSignChallenge(OrderPlan.create patient [||], opened.OpenedToken.Value, None)

        testList
            "processSigning"
            [
                testAsync "without a cookie: refused, the port never asked" {
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None

                    let! answer =
                        SigningCommand.processCmd
                            env
                            cookie
                            (SigningCommand.RequestSignChallenge(OrderPlan.create patient [||], OpenedToken "x", None))

                    answer
                    |> Expect.equal "no session" (SigningResponse.Refused SigningRefusal.NoSession)
                }

                testAsync
                    "a Prescriber's Session: the challenge is issued over the plan as shown; the cookie is untouched" {
                    let directory, env = envWithStub newStore ()
                    let cookie, held = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie
                    let! answer = SigningCommand.processCmd env cookie (challengeOver opened)

                    match answer with
                    | SigningResponse.ChallengeIssued(nonce, _) -> nonce |> Expect.isNotEmpty "a nonce"
                    | other -> failtest $"expected ChallengeIssued, got {other}"

                    held.Value |> Expect.isSome "cookie kept"

                    let! stale =
                        SigningCommand.processCmd
                            env
                            cookie
                            (SigningCommand.RequestSignChallenge(
                                OrderPlan.create patient [||],
                                OpenedToken "stale",
                                None
                            ))

                    stale
                    |> Expect.equal "stale token" (SigningResponse.Refused SigningRefusal.StaleToken)
                }

                testAsync "a Prescriber over the no-data patient: a notice, then the challenge, unverified" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openViaFor
                            "no-data"
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "no-data")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie

                    match! SigningCommand.processCmd env cookie (challengeOver opened) with
                    | SigningResponse.DataNotice notice ->
                        notice.PatientData |> Expect.isNone "unreadable"

                        let accepted =
                            SigningCommand.RequestSignChallenge(
                                OrderPlan.create patient [||],
                                opened.OpenedToken.Value,
                                Some notice.Token
                            )

                        match! SigningCommand.processCmd env cookie accepted with
                        | SigningResponse.ChallengeIssued(nonce, _) -> nonce |> Expect.isNotEmpty "issued"
                        | other -> failtest $"expected ChallengeIssued, got {other}"
                    | other -> failtest $"expected DataNotice, got {other}"
                }

                testAsync "Submit: a challenge made before midnight is signed after midnight" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie

                    // the plan of a patient with a weight and a height
                    let plan = OrderPlan.create StubEhrPatient.contractPatient [||]

                    let! challenge =
                        async {
                            match!
                                SigningCommand.processCmd
                                    env
                                    cookie
                                    (SigningCommand.RequestSignChallenge(plan, opened.OpenedToken.Value, None))
                            with
                            | SigningResponse.ChallengeIssued(nonce, _) -> return nonce
                            | other -> return failtest $"expected ChallengeIssued, got {other}"
                        }

                    let nextDay = { env with today = fun () -> (env.today ()).AddDays 1. }

                    let submission: Submission =
                        {
                            Plan = plan
                            Opened = opened.OpenedToken.Value
                            Challenge = challenge
                            Pin = StubCredentials.stubPin
                            IdemKey = "k-1"
                        }

                    match! SigningCommand.processCmd nextDay cookie (SigningCommand.Submit submission) with
                    | SigningResponse.Submitted(signed, _, _) -> signed.Head.No |> Expect.equal "the first version" 1
                    | other -> failtest $"expected Submitted, got {other}"
                }

                testAsync
                    "Submit: the signature through the real hop; three wrong PINs end the Session and GetSession says so" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie

                    let! challenge =
                        async {
                            match! SigningCommand.processCmd env cookie (challengeOver opened) with
                            | SigningResponse.ChallengeIssued(nonce, _) -> return nonce
                            | other -> return failtest $"expected ChallengeIssued, got {other}"
                        }

                    let submission pin key : Submission =
                        {
                            Plan = OrderPlan.create StubEhrPatient.contractPatient [||]
                            Opened = opened.OpenedToken.Value
                            Challenge = challenge
                            Pin = pin
                            IdemKey = key
                        }

                    match! SigningCommand.processCmd env cookie (SigningCommand.Submit(submission "0000" "k-1")) with
                    | SigningResponse.Refused(SigningRefusal.PinWrong 2) -> ()
                    | other -> failtest $"expected PinWrong 2, got {other}"

                    match!
                        SigningCommand.processCmd
                            env
                            cookie
                            (SigningCommand.Submit(submission StubCredentials.stubPin "k-2"))
                    with
                    | SigningResponse.Submitted(signed, fresh, _) ->
                        signed.Head.No |> Expect.equal "the first version" 1
                        signed.Head.By.UserId |> Expect.equal "by the Session's user" "prescriber"
                        fresh |> Expect.notEqual "re-minted" opened.OpenedToken.Value
                    | other -> failtest $"expected Submitted, got {other}"

                    // the ending: three wrong PINs on a fresh challenge and the re-minted token
                    let! opened = sessionOf env cookie

                    let! challenge =
                        async {
                            match! SigningCommand.processCmd env cookie (challengeOver opened) with
                            | SigningResponse.ChallengeIssued(nonce, _) -> return nonce
                            | other -> return failtest $"expected ChallengeIssued, got {other}"
                        }

                    let wrong key =
                        SigningCommand.Submit
                            { submission "0000" key with
                                Plan =
                                    OrderPlan.create
                                        (opened.PatientContext
                                         |> Option.bind _.PatientData
                                         |> Option.defaultValue StubEhrPatient.contractPatient)
                                        [||]
                                Opened = opened.OpenedToken.Value
                                Challenge = challenge
                            }

                    let! _ = SigningCommand.processCmd env cookie (wrong "k-3")
                    let! _ = SigningCommand.processCmd env cookie (wrong "k-4")
                    let! third = SigningCommand.processCmd env cookie (wrong "k-5")

                    third
                    |> Expect.equal "the limit" (SigningResponse.Refused SigningRefusal.PinLimit)

                    let! told = SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession

                    told
                    |> Expect.equal "told once" (SessionResponse.SessionEnded SessionEnding.WrongPinLimit)
                }

                testAsync "two browsers on one patient: B signs, A is blocked with B's head (Rule 20)" {
                    let directory, env = envWithStub newStore ()
                    let cookieA, _ = memoryCookie None
                    let cookieB, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookieA
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-a" "stub-patient")
                            keyA
                            "prescriber"

                    let! _ =
                        openVia
                            directory
                            env
                            cookieB
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-b" "stub-patient")
                            keyB
                            "prescriber-b"

                    let! openedA = sessionOf env cookieA
                    let! openedB = sessionOf env cookieB

                    openedB.User
                    |> Option.map _.DisplayName
                    |> Expect.equal "B" (Some "Prescriber B")

                    let challenge cookie opened =
                        async {
                            match! SigningCommand.processCmd env cookie (challengeOver opened) with
                            | SigningResponse.ChallengeIssued(nonce, _) -> return nonce
                            | other -> return failtest $"expected ChallengeIssued, got {other}"
                        }

                    let! forA = challenge cookieA openedA
                    let! forB = challenge cookieB openedB

                    let submission (opened: SessionOpened) nonce key : Submission =
                        {
                            Plan = OrderPlan.create StubEhrPatient.contractPatient [||]
                            Opened = opened.OpenedToken.Value
                            Challenge = nonce
                            Pin = StubCredentials.stubPin
                            IdemKey = key
                        }

                    let! head =
                        async {
                            match!
                                SigningCommand.processCmd
                                    env
                                    cookieB
                                    (SigningCommand.Submit(submission openedB forB "k-b"))
                            with
                            | SigningResponse.Submitted(signed, _, _) -> return signed.Head
                            | other -> return failtest $"expected Submitted, got {other}"
                        }

                    head.By.UserId |> Expect.equal "B signed" "prescriber-b"

                    let! answer =
                        SigningCommand.processCmd env cookieA (SigningCommand.Submit(submission openedA forA "k-a"))

                    answer
                    |> Expect.equal "A blocked by B" (SigningResponse.Refused(SigningRefusal.Blocked head))
                }

                testAsync "a Reader's Session is refused" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "reader"

                    let! opened = sessionOf env cookie
                    let! answer = SigningCommand.processCmd env cookie (challengeOver opened)

                    answer
                    |> Expect.equal "not a prescriber" (SigningResponse.Refused SigningRefusal.NotPrescriber)
                }

                testAsync "the production port refuses whatever the cookie says" {
                    let _, env = envWithStub newStore ()
                    let env = { env with session = Adapters.sessionDisabled }
                    let cookie, _ = memoryCookie (Some "s-1")

                    let! answer =
                        SigningCommand.processCmd
                            env
                            cookie
                            (SigningCommand.RequestSignChallenge(
                                OrderPlan.create patient [||],
                                OpenedToken "opened-s-1",
                                None
                            ))

                    answer
                    |> Expect.equal "refused" (SigningResponse.Refused SigningRefusal.NoSession)
                }

                test "the log never sees the plan" {
                    SigningCommand.RequestSignChallenge(OrderPlan.create patient [||], OpenedToken "x", None)
                    |> SigningCommand.toString
                    |> Expect.equal "name only" "RequestSignChallenge"
                }
            ]


    /// A computing member over the cookie: the request computes as before, and
    /// the reply carries what the Session is told.
    let computeCompositionTests (newStore: unit -> StubDatabase.SessionStore) =
        let settings =
            {
                ServerSettings.Language = Informedica.GenPRES.Shared.Localization.Dutch
                IsDemo = true
                Departments = [||]
                Locations = [||]
                DefaultLocation = None
                Help = Map.empty
            }

        let request opened : Request<Formulary> =
            {
                Opened = opened
                Command = Formulary.empty
            }

        let sessionOf env cookie =
            async {
                match! SessionCommand.processCmd env cookie (noEnrolment ()) SessionCommand.GetSession with
                | SessionResponse.SessionResp(Some opened) -> return opened
                | other -> return failtest $"expected an open Session, got {other}"
            }

        testList
            "a computing member in a Session"
            [
                testAsync "without a cookie: computed as before, nothing told (UC-7)" {
                    let _, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())

                    match! api.processFormulary (request None) with
                    | Ok reply ->
                        reply.Notice |> Expect.isNone "nothing told"

                        reply.Response |> Expect.equal "computed" Formulary.empty
                    | Error errs -> failtest $"expected Ok, got {errs}"
                }

                testAsync "an open Session with its own token and no head: computed, nothing told" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie
                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())

                    match! api.processFormulary (request opened.OpenedToken) with
                    | Ok reply -> reply.Notice |> Expect.isNone "nothing told"
                    | Error errs -> failtest $"expected Ok, got {errs}"
                }

                testAsync "a Session superseded by a newer launch: computed, and the ending told (Rule 11)" {
                    let directory, env = envWithStub newStore ()
                    let cookieA, _ = memoryCookie None
                    let cookieB, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None

                    let! _ =
                        openVia
                            directory
                            env
                            cookieA
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! openedA = sessionOf env cookieA

                    let! _ =
                        openVia
                            directory
                            env
                            cookieB
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-2" "stub-patient")
                            keyB
                            "prescriber"

                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookieA
                            stateCookie
                            (noEnrolment ())

                    match! api.processFormulary (request openedA.OpenedToken) with
                    | Ok reply ->
                        reply.Notice
                        |> Expect.equal "ended" (Some(RecordNotice.Ended SessionEnding.SupersededByLaunch))

                        reply.Response |> Expect.equal "still computed" Formulary.empty
                    | Error errs -> failtest $"expected Ok, got {errs}"
                }

                testAsync "OpenVersion without a cookie: no Session; with one and an unknown id: the Session as it is" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())

                    let! before = api.processSession (SessionCommand.OpenVersion("plan-1", None))
                    before |> Expect.equal "no session" (SessionResponse.SessionResp None)

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie
                    let! answer = api.processSession (SessionCommand.OpenVersion("plan-1", opened.OpenedToken))
                    answer |> Expect.equal "as it is" (SessionResponse.SessionResp(Some opened))
                }

                testAsync "CheckToken without a cookie or with the own token: current; with another token: another tab" {
                    let directory, env = envWithStub newStore ()
                    let cookie, _ = memoryCookie None
                    let stateCookie, _ = memoryStateCookie None
                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())

                    let! before = api.processSession (SessionCommand.CheckToken None)
                    before |> Expect.equal "no cookie" SessionResponse.TokenCurrent

                    let! _ =
                        openVia
                            directory
                            env
                            cookie
                            stateCookie
                            (noEnrolment ())
                            (mintFor "n-1" "stub-patient")
                            keyA
                            "prescriber"

                    let! opened = sessionOf env cookie
                    let! own = api.processSession (SessionCommand.CheckToken opened.OpenedToken)
                    own |> Expect.equal "own token" SessionResponse.TokenCurrent

                    let! other = api.processSession (SessionCommand.CheckToken(Some(OpenedToken "opened-OLD-TAB")))
                    other |> Expect.equal "another token" SessionResponse.InactiveTab
                }
            ]


    /// The in-memory store, one per port.
    let inMemory () = StubDatabase.inMemory


    /// The four composition suites over the store `newStore` makes, a fresh one per port.
    let compositionSuites name (newStore: unit -> StubDatabase.SessionStore) =
        testList
            name
            [
                compositionTests newStore
                enrolmentCompositionTests newStore
                signingCompositionTests newStore
                computeCompositionTests newStore
            ]


    let tests =
        testList
            "Session"
            [
                thumbprintTests
                sealTests
                SessionTests.tests
                stubLaunchTests
                compositionTests inMemory
                enrolmentCompositionTests inMemory
                signingCompositionTests inMemory
                computeCompositionTests inMemory
            ]


/// `processAdmin`: the password buys a token, the token opens the log and the reload; never
/// behind `requireLoaded`.
module AdminTests =

    open Informedica.GenPRES.Shared.Api

    let secret = Some "a-sixteen-char-secret!"
    let t0 = DateTimeOffset(2026, 9, 12, 12, 0, 0, TimeSpan.Zero)

    /// An admin port over a fixed secret and clock that counts its reloads.
    let adminPort (secret: string option) (now: DateTimeOffset) =
        let reloads = ref 0

        reloads,
        {
            secret = fun () -> secret
            demo = true
            now = fun () -> now
            listLogFiles =
                fun () ->
                    async {
                        return
                            Ok
                                [|
                                    {
                                        FileName = "server.log"
                                        SizeBytes = 12L
                                        LastModifiedAt = "2026-09-12"
                                    }
                                |]
                    }
            analyzeLogFile = fun name -> async { return Ok $"report of %s{name}" }
            reloadResources =
                fun () ->
                    async {
                        reloads.Value <- reloads.Value + 1
                        return Ok()
                    }
        }


    let envWith admin =
        { makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx) with admin = admin }


    let run env cmd = AdminCommand.processCmd env cmd |> Async.RunSynchronously


    let tokenOf (env: AppEnv) =
        match run env (AdminCommand.ValidatePassword (env.admin.secret ()).Value) with
        | Ok(AdminResponse.PasswordValidated(true, token)) -> token
        | other -> failtest $"expected a token, got {other}"


    /// The same payload under a different signature.
    let forge (token: string) =
        match token.Split '.' with
        | [| payload; signature |] ->
            let bytes = Convert.FromBase64String signature
            bytes[0] <- bytes[0] ^^^ 1uy
            $"%s{payload}.%s{Convert.ToBase64String bytes}"
        | _ -> failtest "not a token"


    let tests =
        testList
            "processAdmin"
            [
                test "the server's password buys a token that verifies" {
                    let _, admin = adminPort secret t0
                    let token = tokenOf (envWith admin)
                    token |> Expect.isNotEmpty "a token"
                    AdminCommand.validateToken true secret t0 token |> Expect.isTrue "verifies"
                }

                test "a wrong password: not valid, no token" {
                    let _, admin = adminPort secret t0

                    run (envWith admin) (AdminCommand.ValidatePassword "wrong")
                    |> Expect.equal "refused" (Ok(AdminResponse.PasswordValidated(false, "")))
                }

                test "no password on the server: nothing is valid, not even an empty one" {
                    for none in [ None; Some ""; Some "   " ] do
                        let _, admin = adminPort none t0

                        run (envWith admin) (AdminCommand.ValidatePassword "")
                        |> Expect.equal "refused" (Ok(AdminResponse.PasswordValidated(false, "")))

                        AdminCommand.generateToken true none t0 |> Expect.equal "no token" ""
                        AdminCommand.validateToken true none t0 ""
                        |> Expect.isFalse "empty never verifies"
                }

                test "a valid token lists, analyzes and reloads" {
                    let reloads, admin = adminPort secret t0
                    let env = envWith admin
                    let token = tokenOf env

                    match run env (AdminCommand.ListLogFiles token) with
                    | Ok(AdminResponse.LogFilesListed files) -> files.Length |> Expect.equal "one file" 1
                    | other -> failtest $"expected the files, got {other}"

                    run env (AdminCommand.AnalyzeLogFile(token, "server.log"))
                    |> Expect.equal "the report" (Ok(AdminResponse.LogFileAnalyzed "report of server.log"))

                    run env (AdminCommand.ReloadResources token)
                    |> Expect.equal "reloaded" (Ok AdminResponse.ResourcesReloaded)

                    reloads.Value |> Expect.equal "the port reloaded once" 1
                }

                test "a forged, an expired, a malformed and an empty token are refused, and nothing reloads" {
                    let reloads, admin = adminPort secret t0
                    let env = envWith admin
                    let token = tokenOf env
                    let later = t0.Add(AdminCommand.tokenLifetime).AddSeconds 1.0
                    let _, expiredAdmin = adminPort secret later

                    for env, token in
                        [
                            env, forge token
                            envWith expiredAdmin, token
                            env, "not.a.token"
                            env, "abc"
                            env, ""
                        ] do
                        run env (AdminCommand.ReloadResources token)
                        |> Expect.equal "refused" (Error [| "Invalid token" |])

                        run env (AdminCommand.ListLogFiles token)
                        |> Expect.equal "refused" (Error [| "Invalid token" |])

                        run env (AdminCommand.AnalyzeLogFile(token, "server.log"))
                        |> Expect.equal "refused" (Error [| "Invalid token" |])

                    reloads.Value |> Expect.equal "nothing reloaded" 0
                }

                test "a token lives an hour" {
                    let _, admin = adminPort secret t0
                    let token = tokenOf (envWith admin)

                    AdminCommand.validateToken true secret (t0.Add AdminCommand.tokenLifetime) token
                    |> Expect.isTrue "at the hour"

                    AdminCommand.validateToken true secret (t0.Add(AdminCommand.tokenLifetime).AddSeconds 1.0) token
                    |> Expect.isFalse "past it"
                }

                test "a token of another secret is refused" {
                    let _, other = adminPort (Some "another-secret-of-16!") t0
                    let _, admin = adminPort secret t0

                    run (envWith admin) (AdminCommand.ReloadResources(tokenOf (envWith other)))
                    |> Expect.equal "refused" (Error [| "Invalid token" |])
                }

                test "a token of a demo server is refused by a production server with the same password" {
                    let reloads, demo = adminPort secret t0
                    let production = { demo with demo = false }

                    run (envWith production) (AdminCommand.ReloadResources(tokenOf (envWith demo)))
                    |> Expect.equal "refused" (Error [| "Invalid token" |])

                    reloads.Value |> Expect.equal "nothing reloaded" 0
                }

                test "a token of a production server is refused by a demo server with the same password" {
                    let reloads, demo = adminPort secret t0
                    let production = { demo with demo = false }

                    run (envWith demo) (AdminCommand.ReloadResources(tokenOf (envWith production)))
                    |> Expect.equal "refused" (Error [| "Invalid token" |])

                    reloads.Value |> Expect.equal "nothing reloaded" 0
                }

                test "a token verifies only under the mode it was signed in" {
                    for signedDemo, checkedDemo, exp in
                        [ true, true, true; false, false, true; true, false, false; false, true, false ] do
                        AdminCommand.generateToken signedDemo secret t0
                        |> AdminCommand.validateToken checkedDemo secret t0
                        |> Expect.equal $"signed demo=%b{signedDemo}, checked demo=%b{checkedDemo}" exp
                }

                test "a failing reload answers the port's error" {
                    let _, admin = adminPort secret t0
                    let token = tokenOf (envWith admin)

                    let failing =
                        { admin with reloadResources = fun () -> async { return Error [| "sheet unreachable" |] } }

                    run (envWith failing) (AdminCommand.ReloadResources token)
                    |> Expect.equal "the error" (Error [| "sheet unreachable" |])
                }

                test "the reload is not behind requireLoaded: a failed load can be retried" {
                    let reloads, admin = adminPort secret t0
                    let notLoaded = { makeEnvNotLoaded [| "sheet unreachable" |] with admin = admin }
                    let token = tokenOf notLoaded

                    run notLoaded (AdminCommand.ReloadResources token)
                    |> Expect.equal "reloaded" (Ok AdminResponse.ResourcesReloaded)

                    reloads.Value |> Expect.equal "the port reloaded once" 1
                }

                test "the log line never names the password or the token" {
                    let _, admin = adminPort secret t0
                    let token = tokenOf (envWith admin)

                    [
                        AdminCommand.ValidatePassword secret.Value
                        AdminCommand.ListLogFiles token
                        AdminCommand.AnalyzeLogFile(token, "server.log")
                        AdminCommand.ReloadResources token
                    ]
                    |> List.map AdminCommand.toString
                    |> List.iter (fun line ->
                        line.Contains secret.Value |> Expect.isFalse "no password"
                        line.Contains token |> Expect.isFalse "no token"
                    )
                }

                testAsync "through the api: the same answers, no cookie read" {
                    let _, admin = adminPort secret t0
                    let env = envWith admin
                    let cookie, _ = SessionStubTests.memoryCookie None
                    let stateCookie, _ = SessionStubTests.memoryStateCookie None

                    let settings =
                        {
                            ServerSettings.Language = Informedica.GenPRES.Shared.Localization.Dutch
                            IsDemo = true
                            Departments = [||]
                            Locations = [||]
                            DefaultLocation = None
                            Help = Map.empty
                        }

                    let api =
                        CompositionRoot.compose
                            (fun () -> None)
                            (fun _ _ -> settings)
                            env
                            cookie
                            stateCookie
                            (SessionStubTests.noEnrolment ())

                    match! api.processAdmin (AdminCommand.ValidatePassword secret.Value) with
                    | Ok(AdminResponse.PasswordValidated(true, token)) ->
                        let! reloaded = api.processAdmin (AdminCommand.ReloadResources token)
                        reloaded |> Expect.equal "reloaded" (Ok AdminResponse.ResourcesReloaded)
                    | other -> failtest $"expected a token, got {other}"
                }
            ]


/// `Compute.bound`: what every computing member goes through.
module BoundTests =

    open Informedica.GenPRES.Shared.Api
    open Newtonsoft.Json
    open Fable.Remoting.Json

    let cookieOf (id: string option) : SessionCookie =
        {
            read = fun () -> id
            write = ignore
            delete = ignore
        }

    /// A stub env: the formulary answers, the Session's answer given, loaded or not.
    let envWith (loaded: bool) (told: RecordNotice option) =
        let env =
            makeEnv (formularyAlwaysOk { Formulary.empty with Markdown = "stubbed" }) (orderContextAlwaysOk emptyCtx)

        { env with
            requireLoaded = (fun () -> if loaded then None else Some [| "not loaded" |])
            session = { env.session with seen = fun _ _ -> async { return told } }
        }

    let run env cookie handler cmd =
        Compute.bound
            env
            cookie
            OrderViewCommand.toString
            (fun _ -> Gate.RequiresLoaded)
            handler
            {
                Opened = None
                Command = cmd
            }
        |> Async.RunSynchronously

    let formulary =
        (Api.OrderViewCommand.SeedFilter(
            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
            None,
            None,
            None,
            None,
            None
         ),
         emptyCtx)

    let runInteraction env cookie cmd =
        Compute.bound
            env
            cookie
            InteractionCommand.toString
            InteractionCommand.gate
            (InteractionCommand.processCmd env)
            {
                Opened = None
                Command = cmd
            }
        |> Async.RunSynchronously

    let converters = [| FableJsonConverter() :> JsonConverter |]

    let toJson (v: 'a) = JsonConvert.SerializeObject(v, converters)

    let ofJson<'a> (json: string) = JsonConvert.DeserializeObject<'a>(json, converters)

    let tests =
        testList
            "Compute.bound"
            [
                test "without a cookie: computed, nothing told" {
                    let env = envWith true (Some(RecordNotice.Ended SessionEnding.SupersededByLaunch))

                    match run env (cookieOf None) (OrderContextCommand.processViewCmd env) formulary with
                    | Ok reply ->
                        reply.Notice |> Expect.isNone "nothing told without a cookie"

                        reply.Response
                        |> Expect.equal
                            "computed"
                            (Informedica.GenPRES.Shared.Types.OrderContextResponse.Evaluated(emptyCtx, [||]))
                    | Error errs -> failtest $"expected Ok, got {errs}"
                }

                test "with a cookie: what the Session is told rides on the reply, still computed" {
                    let env = envWith true (Some(RecordNotice.Ended SessionEnding.SupersededByLaunch))

                    match run env (cookieOf (Some "s-1")) (OrderContextCommand.processViewCmd env) formulary with
                    | Ok reply ->
                        reply.Notice
                        |> Expect.equal "the ending" (Some(RecordNotice.Ended SessionEnding.SupersededByLaunch))

                        reply.Response
                        |> Expect.equal
                            "computed"
                            (Informedica.GenPRES.Shared.Types.OrderContextResponse.Evaluated(emptyCtx, [||]))
                    | Error errs -> failtest $"expected Ok, got {errs}"
                }

                test "a command that needs the formulary is refused while it is not loaded" {
                    let env = envWith false None

                    run env (cookieOf None) (OrderContextCommand.processViewCmd env) formulary
                    |> Expect.equal "refused with the messages" (Error [| "not loaded" |])
                }

                test "an open command runs while the formulary is not loaded" {
                    let env = envWith false None

                    match runInteraction env (cookieOf None) InteractionCommand.GetDrugNames with
                    | Ok reply ->
                        reply.Response
                        |> Expect.equal "the names" (InteractionResponse.DrugNamesLoaded [||])
                    | Error errs -> failtest $"expected Ok, got {errs}"

                    InteractionCommand.gate InteractionCommand.GetDrugNames
                    |> Expect.equal "open" Gate.Open

                    InteractionCommand.gate (InteractionCommand.CheckInteractions [])
                    |> Expect.equal "gated" Gate.RequiresLoaded
                }

                test "an open command never asks the provider whether it is loaded" {
                    let asked = ref 0

                    let env =
                        { envWith true None with
                            requireLoaded =
                                fun () ->
                                    asked.Value <- asked.Value + 1
                                    None
                        }

                    runInteraction env (cookieOf None) InteractionCommand.GetDrugNames
                    |> Result.isOk
                    |> Expect.isTrue "computed"

                    asked.Value |> Expect.equal "never asked: asking may load" 0

                    run env (cookieOf None) (OrderContextCommand.processViewCmd env) formulary
                    |> Result.isOk
                    |> Expect.isTrue "computed"

                    asked.Value |> Expect.equal "asked once for a gated command" 1
                }

                test "a throwing handler answers an Error with its message" {
                    let env = envWith true None
                    let throwing _ = async { return invalidOp "boom" }

                    run env (cookieOf None) throwing formulary
                    |> Expect.equal "the message" (Error [| "boom" |])
                }

                test "logged: the answer passes through" {
                    Compute.logged
                        (envWith true None)
                        "admin"
                        AdminCommand.toString
                        (fun _ -> async { return 42 })
                        (AdminCommand.ValidatePassword "x")
                    |> Async.RunSynchronously
                    |> Expect.equal "through" 42
                }

                test "the generic envelope round-trips through the server's JSON converter" {
                    let request: Request<Formulary> =
                        {
                            Opened = Some(OpenedToken "opened-1")
                            Command = { Formulary.empty with Generics = [| "paracetamol" |] }
                        }

                    request
                    |> toJson
                    |> ofJson<Request<Formulary>>
                    |> Expect.equal "the request" request

                    let reply: Result<Reply<Formulary>, string[]> =
                        Ok
                            {
                                Response = { Formulary.empty with Generics = [| "paracetamol" |] }
                                Notice = Some(RecordNotice.Ended SessionEnding.SupersededByLaunch)
                            }

                    reply
                    |> toJson
                    |> ofJson<Result<Reply<Formulary>, string[]>>
                    |> Expect.equal "the reply" reply

                    let refused: Result<Reply<Formulary>, string[]> = Error [| "not loaded" |]

                    refused
                    |> toJson
                    |> ofJson<Result<Reply<Formulary>, string[]>>
                    |> Expect.equal "an error" refused
                }
            ]


/// The one plan: what its contexts contribute, and the member over the port. The rules live in
/// GenORDER now, with their tests.
module PlanTests =

    open Informedica.GenPRES.Shared.Api

    let scenarioWithOrder = SessionStubTests.scenarioWithOrder

    let context id category (scenarios: OrderScenario[]) =
        { OrderContext.empty with
            Id = id
            Category = OrderCategory.Nutrition category
            Scenarios = scenarios
        }

    let plan contexts = OrderPlan.create Models.PatientData.empty contexts

    let ids (p: OrderPlan) = OrderPlan.orders p |> Array.map _.Order.Id

    let drugContext id orderId =
        { OrderContext.empty with
            Id = id
            Scenarios = [| scenarioWithOrder orderId |]
        }

    let tests =
        testList
            "the one plan"
            [
                test "the orders of the plan are what its narrowed contexts contribute, in context order" {
                    let drug = drugContext "c-d" "o-d"

                    let wide =
                        context "c-w" NutritionCategory.TPN [| scenarioWithOrder "o-1"; scenarioWithOrder "o-2" |]

                    let lipid = context "c-l" NutritionCategory.Lipid [| scenarioWithOrder "o-l" |]

                    plan [| drug; wide; lipid |]
                    |> ids
                    |> Expect.equal "the drug and the lipid; the wide one nothing" [| "o-d"; "o-l" |]
                }

                testAsync "processOrderPlan dispatches each case to the plan port" {
                    let answered = ref []

                    let answering name p =
                        async {
                            answered.Value <- name :: answered.Value
                            return Ok p
                        }

                    let port: OrderPlanPort =
                        {
                            recalculate = answering "recalculate"
                            followPatientData = answering "followPatientData"
                            evaluateContext = fun p _ _ _ -> answering "evaluateContext" p
                            addOrderContexts = fun p _ _ -> answering "addOrderContexts" p
                            removeOrderContexts = fun p _ -> answering "removeOrderContexts" p
                            openWith =
                                fun pat cs _ -> answering "openWith" (Informedica.GenOrder.Lib.OrderPlan.create pat cs)
                            totals = fun _ _ _ -> async { return Ok(GenOrderTotals.empty, None) }
                        }

                    let env =
                        { makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx) with
                            orderPlan = port
                        }

                    let p = emptyPlan
                    let! _ = OrderPlanCommand.processCmd env (OrderPlanCommand.FilterRows(p.Filtered, p))

                    let! _ =
                        OrderPlanCommand.processCmd
                            env
                            (OrderPlanCommand.EvaluateContext(
                                p,
                                "c-1",
                                Api.OrderViewCommand.SeedFilter(
                                    Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                                    None,
                                    None,
                                    None,
                                    None,
                                    None
                                ),
                                emptyCtx
                            ))

                    let! _ = OrderPlanCommand.processCmd env (OrderPlanCommand.AddOrderContext(p, emptyCtx, [||]))

                    let! _ =
                        OrderPlanCommand.processCmd
                            env
                            (OrderPlanCommand.AddOrderContexts(p, [| (emptyCtx, [||]); (emptyCtx, [||]) |]))

                    let! _ = OrderPlanCommand.processCmd env (OrderPlanCommand.RemoveOrderContexts(p, [| "c-1" |]))
                    let! _ = OrderPlanCommand.processCmd env (OrderPlanCommand.Open(patient, [||], [||]))

                    answered.Value
                    |> List.rev
                    |> Expect.equal
                        "each to its port, the contexts of AddOrderContexts one after the other"
                        [
                            "recalculate"
                            "evaluateContext"
                            "addOrderContexts"
                            "addOrderContexts"
                            "addOrderContexts"
                            "removeOrderContexts"
                            "openWith"
                        ]
                }

                testAsync "AddOrderContexts stops at the first refused context and returns the refusal" {
                    let added = ref 0

                    let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                    // the second context is refused
                    let add p _ linked =
                        async {
                            added.Value <- added.Value + 1

                            match added.Value, linked with
                            | 2, _ -> return Error [| "refused" |]
                            | _, [||] -> return Ok p
                            | _ -> return Error [| "linked orders sent" |]
                        }

                    let env = { env with orderPlan = { env.orderPlan with addOrderContexts = add } }

                    let! result =
                        OrderPlanCommand.processCmd
                            env
                            (OrderPlanCommand.AddOrderContexts(
                                emptyPlan,
                                [| (emptyCtx, [||]); (emptyCtx, [||]); (emptyCtx, [||]) |]
                            ))

                    result
                    |> Expect.equal "the refusal" (Error(OrderPlanFailure.Failed [| "refused" |]))
                    added.Value |> Expect.equal "the third context is not sent" 2
                }

                testAsync "AddOrderContexts sends each context with its own linked orders" {
                    let sent = ResizeArray()

                    let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                    let env =
                        { env with
                            orderPlan =
                                { env.orderPlan with
                                    addOrderContexts =
                                        fun p ctx linked ->
                                            async {
                                                sent.Add(ctx.Id, linked |> Array.map _.Id)
                                                return Ok p
                                            }
                                }
                        }
                    let linked = { emptyCtx with Id = "l-1" }

                    let! result =
                        OrderPlanCommand.processCmd
                            env
                            (OrderPlanCommand.AddOrderContexts(
                                emptyPlan,
                                [|
                                    ({ emptyCtx with Id = "s-1" }, [| linked |])
                                    ({ emptyCtx with Id = "s-2" }, [||])
                                |]
                            ))

                    result |> Result.isOk |> Expect.isTrue "added"

                    sent
                    |> Seq.toList
                    |> Expect.equal "s-1 with l-1, s-2 alone" [ ("s-1", [| "l-1" |]); ("s-2", [||]) ]
                }

                test "the log names the command, never the plan" {
                    let p = OrderPlan.empty

                    OrderPlanCommand.toString (
                        OrderPlanCommand.EvaluateContext(
                            p,
                            "c-1",
                            Api.OrderViewCommand.ResetOrderScenario,
                            OrderContext.empty
                        )
                    )
                    |> Expect.equal "the command, not the context" "EvaluateContext ResetOrderScenario"

                    OrderPlanCommand.toString (OrderPlanCommand.AddOrderContext(p, OrderContext.empty, [||]))
                    |> Expect.equal "never the workbench" "AddOrderContext"

                    OrderPlanCommand.toString (OrderPlanCommand.AddOrderContexts(p, [| OrderContext.empty, [||] |]))
                    |> Expect.equal "the count, never the contexts" "AddOrderContexts 1"

                    OrderPlanCommand.toString (OrderPlanCommand.RemoveOrderContexts(p, [| "c-1"; "c-2" |]))
                    |> Expect.equal "the count" "RemoveOrderContexts 2"

                    OrderPlanCommand.toString (
                        OrderPlanCommand.Open(Models.PatientData.empty, [| OrderContext.empty |], [||])
                    )
                    |> Expect.equal "the count, never the contexts" "Open 1"
                }
            ]


/// A draft becomes a patient at the ingress, or the request is refused before any port is asked.
let ingressTests =
    let ten = { PatientData.Age.ageZero with Age.Years = 10<year> }

    let estimated (dto: PatientData) =
        { dto with
            PatientData.Weight.Estimated = Some 32000<gram>
            PatientData.Height.Estimated = Some 140<cm>
        }

    let refusedAs (msg: string) (result: Result<'a, string[]>) =
        result |> Result.mapError Array.toList |> Expect.equal "refused" (Error [ msg ])


    /// Expects an order plan command refused with the single message.
    let planRefusedAs (msg: string) (result: Result<'a, OrderPlanFailure>) =
        result |> Expect.equal "refused" (Error(OrderPlanFailure.Failed [| msg |]))

    testList
        "the ingress"
        [
            test "the blank draft is refused as no patient" {
                PatientData.empty |> Patient.patient |> refusedAs Patient.noPatient
            }

            test "an age of a child without an estimate is refused, the weight named" {
                { PatientData.empty with Age = Some ten }
                |> Patient.patient
                |> refusedAs Patient.noWeight
            }

            test "an age with the estimate, or a measured weight and height, is a patient" {
                { PatientData.empty with Age = Some ten }
                |> estimated
                |> Patient.patient
                |> Result.isOk
                |> Expect.isTrue "estimated"

                { PatientData.empty with
                    PatientData.Weight.Measured = Some 32000<gram>
                    PatientData.Height.Measured = Some 140<cm>
                }
                |> Patient.patient
                |> Result.isOk
                |> Expect.isTrue "measured"
            }

            test "no data is no patient and no refusal; data that is none is refused" {
                None |> Patient.patientOption |> Expect.equal "none" (Ok None)
                Some PatientData.empty |> Patient.patientOption |> refusedAs Patient.noPatient
            }

            testAsync "the order context is refused over a draft, its port never asked" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysFails [| "asked" |])

                let! result =
                    OrderContextCommand.processViewCmd
                        env
                        (Api.OrderViewCommand.SeedFilter(
                            Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                            None,
                            None,
                            None,
                            None,
                            None
                         ),
                         Models.OrderContext.empty)

                result |> refusedAs Patient.noPatient
            }

            testAsync "every plan command is refused over a draft, and an open over one" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let draft = OrderPlan.empty

                let! recalculated =
                    OrderPlanCommand.processCmd env (Api.OrderPlanCommand.FilterRows(draft.Filtered, draft))
                recalculated |> planRefusedAs Patient.noPatient

                let! evaluated =
                    OrderPlanCommand.processCmd
                        env
                        (Api.OrderPlanCommand.EvaluateContext(
                            emptyPlan,
                            "c-1",
                            Api.OrderViewCommand.SeedFilter(
                                Informedica.GenPRES.Shared.Types.SeedSource.Reload,
                                None,
                                None,
                                None,
                                None,
                                None
                            ),
                            Models.OrderContext.empty
                        ))

                evaluated |> planRefusedAs Patient.noPatient

                let! added =
                    OrderPlanCommand.processCmd env (Api.OrderPlanCommand.AddOrderContext(draft, emptyCtx, [||]))

                added |> planRefusedAs Patient.noPatient

                let! removed =
                    OrderPlanCommand.processCmd env (Api.OrderPlanCommand.RemoveOrderContexts(draft, [| "c-1" |]))

                removed |> planRefusedAs Patient.noPatient

                let! opened = OrderPlanCommand.processCmd env (Api.OrderPlanCommand.Open(PatientData.empty, [||], [||]))
                opened |> planRefusedAs Patient.noPatient
            }

            testAsync "a plan is refused over a context whose data is none, on an open, a change and a challenge" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let draft = Models.OrderContext.empty
                let carrying = OrderPlan.create patient [| draft |]

                let! opened = OrderPlanCommand.processCmd env (Api.OrderPlanCommand.Open(patient, [| draft |], [||]))
                opened |> planRefusedAs Patient.noPatient

                let! recalculated =
                    OrderPlanCommand.processCmd env (Api.OrderPlanCommand.FilterRows(carrying.Filtered, carrying))
                recalculated |> planRefusedAs Patient.noPatient

                let cookie: SessionCookie =
                    {
                        read = fun () -> Some "s-1"
                        write = ignore
                        delete = ignore
                    }

                let! challenged =
                    SigningCommand.processCmd
                        env
                        cookie
                        (Api.SigningCommand.RequestSignChallenge(carrying, OpenedToken "t", None))

                challenged
                |> Expect.equal "nothing to sign for" (SigningResponse.Refused SigningRefusal.NoPatient)
            }

            testAsync "a challenge over a plan whose data is none is refused: nothing to sign for" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let cookie: SessionCookie =
                    {
                        read = fun () -> Some "s-1"
                        write = ignore
                        delete = ignore
                    }

                let! result =
                    SigningCommand.processCmd
                        env
                        cookie
                        (Api.SigningCommand.RequestSignChallenge(OrderPlan.empty, OpenedToken "t", None))

                result
                |> Expect.equal "no patient" (SigningResponse.Refused SigningRefusal.NoPatient)
            }

            testAsync "the formulary runs without a patient and is refused over a draft" {
                let env = makeEnv (formularyAlwaysOk Formulary.empty) (orderContextAlwaysOk emptyCtx)

                let! unfiltered = FormularyCommand.processCmd env Formulary.empty
                unfiltered |> Result.isOk |> Expect.isTrue "unfiltered"

                let! refused =
                    FormularyCommand.processCmd env { Formulary.empty with PatientData = Some PatientData.empty }

                refused |> refusedAs Patient.noPatient
            }
        ]


let anyUserRegistryTests =
    let identity =
        {
            Login = "jjansen"
            DisplayName = "Jan Jansen"
        }

    let prescriber activePatientId =
        Some
            {
                User =
                    {
                        UserId = "jjansen"
                        DisplayName = "Jan Jansen"
                        Role = UserRole.Prescriber
                    }
                ActivePatientId = activePatientId
                MailAddress = "jjansen@stub.example"
            }

    testList
        "StubAnyUserRegistry"
        [
            testAsync "before a launch a login is a prescriber without an active patient" {
                let r = StubAnyUserRegistry.make ()

                let! standing = r.registry.standing identity
                standing |> Expect.equal "a prescriber, no patient" (prescriber None)
            }

            testAsync "after a launch a login is a prescriber with the patient of the launch" {
                let r = StubAnyUserRegistry.make ()
                r.launched "pid-1"

                let! standing = r.registry.standing identity
                standing |> Expect.equal "the patient of the launch" (prescriber (Some "pid-1"))
            }

            testAsync "the active patient is the patient of the latest launch" {
                let r = StubAnyUserRegistry.make ()
                r.launched "pid-1"
                r.launched "pid-2"

                let! standing = r.registry.standing identity
                standing |> Expect.equal "the latest patient" (prescriber (Some "pid-2"))
            }
        ]


[<Tests>]
let tests =
    testList
        "Stub Adapter Tests"
        [
            commandRoutingTests
            errorPropagationTests
            ingressTests
            requireLoadedTests
            SessionStubTests.tests
            AdminTests.tests
            BoundTests.tests
            PlanTests.tests
            anyUserRegistryTests
        ]
