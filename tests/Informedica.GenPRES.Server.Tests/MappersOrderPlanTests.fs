/// The order plan and session mappers: an order plan to the domain's Dto and back, a signed
/// order plan as the record's version and back, a data notice's patient, the opened session.
module Informedica.GenPRES.Server.Tests.MappersOrderPlanTests

open System
open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
// after Expecto, whose FocusState has a Normal case too
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.TestTotals


open Informedica.GenPRES.Server.Tests.TestDates


module GenOrderTypes = Informedica.GenOrder.Lib.Types


let order: Order =
    Scenarios.pcmSupp
    |> Medication.toOrderDto Scenarios.testStart
    |> Mappers.Order.mapFromOrderToShared [| "paracetamol" |]


let scenario name : OrderScenario =
    Informedica.GenPRES.Shared.Models.OrderScenario.create
        "koorts"
        name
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
        order
        true
        false
        None
        false
        // the notice the server works out from the fixture order
        [ ScenarioNotice.NotPreparable ]
        [| "gpk-1" |]
        None


let context id category name : OrderContext =
    { Informedica.GenPRES.Shared.Models.OrderContext.empty with
        Id = id
        Category = category
        DemoVersion = false
        Filter = { Informedica.GenPRES.Shared.Models.OrderContext.filter with Generic = Some name }
        PatientData = StubEhrPatient.contractPatient
        Scenarios = [| scenario name |]
        Totals =
            { Informedica.GenPRES.Shared.Models.Totals.empty with
                Volume =
                    Some
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = noNorm
                            Value = Valid [| Normal "10 ml" |]
                            NormText = Valid [||]
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        }
            }
    }


let plan: OrderPlan =
    {
        PatientData = StubEhrPatient.contractPatient
        Filtered = [| "c-1" |]
        OrderContexts =
            [|
                context "c-1" OrderCategory.Medication "paracetamol"
                context "c-2" (OrderCategory.Nutrition NutritionCategory.TPN) "glucose"
            |]
        Totals =
            { Informedica.GenPRES.Shared.Models.Totals.empty with
                Energy =
                    Some
                        {
                            Item = TotalItem.Energy
                            Label = "energie"
                            Unit = "kCal/kg/dag"
                            Norm = noNorm
                            Value = Valid [| Bold "50 kcal" |]
                            NormText = Valid [||]
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        }
            }
        Norms =
            [|
                {
                    Name = "volume"
                    Min = Some 60.5m
                    Max = Some 80m
                }
            |]
    }


let prescriber: UserContext =
    {
        UserId = "u-1"
        DisplayName = "Stub Prescriber"
        Role = UserRole.Prescriber
    }


let signed: SignedOrderPlan =
    {
        Head =
            {
                Id = "plan-2"
                No = 2
                By = prescriber
                SignedAt = DateTime(2026, 9, 17, 9, 30, 0, DateTimeKind.Utc)
            }
        PatientId = "stub-patient"
        Base = Some "plan-1"
        OrderContexts = plan.OrderContexts
        Norms = plan.Norms
        PatientData = StubEhrPatient.contractPatient
        PatientIdentity = None
        Verified = true
    }


[<Tests>]
let tests =
    testList
        "the order plan and session mappers"
        [
            test "L3: an order plan to the Dto and back is the identity, the demo flag the server's" {
                plan
                |> OrderPlanMapper.ofModel
                |> OrderPlanMapper.toModel false
                |> Expect.equal "the same plan" plan

                (plan |> OrderPlanMapper.ofModel |> OrderPlanMapper.toModel true).OrderContexts
                |> Array.forall _.DemoVersion
                |> Expect.isTrue "demo on every context"
            }

            test "the plan's Dto carries the categories as strings and parses" {
                let dto = plan |> OrderPlanMapper.ofModel

                dto.Contexts
                |> Array.map _.Category
                |> Expect.equal "category strings" [| "medication"; "nutrition:tpn" |]

                match dto |> OrderPlan.Dto.fromDto readAt with
                | Ok p ->
                    p.Filtered |> Expect.equal "the filter" [| "c-1" |]
                    p.Contexts |> Array.map _.Id |> Expect.equal "the contexts" [| "c-1"; "c-2" |]
                    p.Totals.Energy
                    |> Expect.equal
                        "the totals"
                        (Some
                            {
                                Item = GenOrderTypes.TotalItem.Energy
                                Label = "energie"
                                Unit = "kCal/kg/dag"
                                Norm = Totals.noNorm
                                Value = GenOrderTypes.Valid "#50 kcal#"
                                NormText = GenOrderTypes.Valid ""
                                State = GenOrderTypes.TotalState.WithinNorm
                                Source = GenOrderTypes.NormSource.Standard
                            })

                    p.Norms
                    |> Array.map (fun n -> n.Name, n.Min, n.Max)
                    |> Expect.equal "the norms exact" [| "volume", Some(121N / 2N), Some 80N |]
                | Error e -> failtest $"no order plan: %A{e}"
            }

            test "every nutrition category both ways" {
                for c in
                    [
                        NutritionCategory.EnteralFeeding
                        NutritionCategory.EnteralSupplement
                        NutritionCategory.TPN
                        NutritionCategory.Lipid
                        NutritionCategory.ElectrolyteGlucose
                        NutritionCategory.ContinuousFlush
                        NutritionCategory.DiscontinuousFlush
                    ] do
                    OrderCategory.Nutrition c
                    |> OrderContextMapper.Category.toDomain
                    |> OrderContextMapper.Category.ofDomain
                    |> Expect.equal $"{c}" (OrderCategory.Nutrition c)
            }

            test "L3: a signed order plan to the version and back, on what the version records" {
                signed
                |> SessionMapper.ofSigned readAt
                |> Result.map (SessionMapper.toSigned false None)
                |> Expect.equal "the same signed plan" (Ok signed)
            }

            test "outside L3: the signer's role is not recorded, a Reader comes back a Prescriber" {
                let byReader =
                    { signed with Head = { signed.Head with By = { prescriber with Role = UserRole.Reader } } }

                byReader
                |> SessionMapper.ofSigned readAt
                |> Result.map (SessionMapper.toSigned false None >> _.Head.By.Role)
                |> Expect.equal "only a Prescriber signs" (Ok UserRole.Prescriber)
            }

            test "the version of a signed order plan holds what the wire carries" {
                match signed |> SessionMapper.ofSigned readAt with
                | Ok v ->
                    v.Id |> Expect.equal "id" "plan-2"
                    v.No |> Expect.equal "no" 2
                    v.Base |> Expect.equal "base" (Some "plan-1")
                    v.SignedBy.DisplayName |> Expect.equal "signer" "Stub Prescriber"
                    v.Verified |> Expect.isTrue "verified"
                    v.Plan.Contexts.Length |> Expect.equal "the contexts" 2
                    v.Plan.Filtered |> Expect.isEmpty "no filter on the wire"
                    v.Plan.Totals |> Expect.equal "no totals on the wire" Totals.empty
                | Error e -> failtest $"no version: %A{e}"
            }

            test "a data notice's patient goes through the patient mapper, none stays none" {
                let n =
                    {
                        PatientData = Some StubEhrPatient.contractPatient
                        Token = "t-1"
                    }

                let data = StubEhrPatient.contractPatient |> ServerApi.Patient.ofModel |> Some
                SessionMapper.notice "t-1" data |> Expect.equal "the same notice" n

                SessionMapper.notice "t-1" None
                |> Expect.equal "none stays none" { n with PatientData = None }
            }

            test
                "what the client keeps of an open Session: the head the signed plan it knows, none when it cannot be read" {
                let version =
                    signed
                    |> SessionMapper.ofSigned readAt
                    |> Result.defaultWith (fun e -> failtest $"no version: %A{e}")

                let stored: OpenedSession =
                    {
                        User = Some prescriber
                        PatientId = Some "stub-patient"
                        EhrPatient = None
                        OpenedToken = Some(OpenedToken "opened-1")
                        KeyThumbprint = Some "thumb"
                        Head = Some(StoredVersion.Readable(version, None))
                        Act = SessionAct.Opened
                    }

                let shown _ =
                    StubEhrPatient.contractPatient
                    |> Patient.parse readAt
                    |> Result.defaultWith (fun e -> failtest $"no patient: %A{e}")
                    |> Some

                let opened = SessionMapper.toOpened false None shown stored

                opened.User |> Expect.equal "user" (Some prescriber)

                opened.PatientContext
                |> Expect.equal
                    "patient"
                    (Some
                        {
                            PatientId = "stub-patient"
                            PatientIdentity = None
                            PatientData = Some StubEhrPatient.contractPatient
                        })

                let identified =
                    { stored with EhrPatient = Some(StubEhrPatient.patient StubEhrPatient.measuredOn "stub-patient") }
                    |> SessionMapper.toOpened false None shown

                identified.PatientContext
                |> Option.bind _.PatientIdentity
                |> Expect.equal
                    "the identity, the birthdate as three integers"
                    (Some(
                        {
                            Name = StubEhrPatient.name
                            BirthYear = 2016
                            BirthMonth = 3
                            BirthDay = 15
                        }
                        : PatientIdentity
                    ))

                opened.OpenedToken |> Expect.equal "token" (Some(OpenedToken "opened-1"))
                opened.KeyThumbprint |> Expect.equal "thumbprint" (Some "thumb")

                opened.Head
                |> Expect.equal "head" (Some(version |> SessionMapper.toSigned false None))

                let unreadable =
                    StoredVersion.Unreadable
                        {
                            Id = "plan-2"
                            No = 2
                            PatientId = "stub-patient"
                            Base = Some signed.Head.Id
                            SignedBy =
                                {
                                    UserId = "b"
                                    DisplayName = "B"
                                }
                            SignedAt = signed.Head.SignedAt
                            Identity = None
                            Reason = "json_version 9 is newer than this release knows"
                        }

                (SessionMapper.toOpened false None shown { stored with Head = Some unreadable }).Head
                |> Expect.isNone "an unreadable head cannot be shown"

                SessionMapper.toOpened
                    false
                    None
                    shown
                    { stored with
                        User = None
                        PatientId = None
                        Head = None
                    }
                |> Expect.equal
                    "anonymous, from nothing"
                    {
                        User = None
                        PatientContext = None
                        OpenedToken = Some(OpenedToken "opened-1")
                        KeyThumbprint = Some "thumb"
                        Head = None
                    }
            }
        ]
