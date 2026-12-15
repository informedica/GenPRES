namespace ServerApi

open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
// Opened last, so an unqualified case name refers to the contract case.
open Informedica.GenPRES.Shared.Types


/// Maps an order plan of the contract to the order plan Dto of GenORDER and back, and returns the message for an order
/// plan error.
module OrderPlanMapper =

    module GenOrderTypes = Informedica.GenOrder.Lib.Types


    /// Maps an order plan to the Dto.
    let ofModel (plan: OrderPlan) : OrderPlan.Dto.Dto =
        {
            PatientData = plan.PatientData |> Patient.ofModel
            Filtered = plan.Filtered
            Contexts = plan.OrderContexts |> Array.map OrderContextMapper.ofModel
            Totals = plan.Totals |> OrderContextMapper.totals
            Norms = plan.Norms |> Array.map OrderContextMapper.norm
        }


    /// Maps an order plan Dto to an order plan with the demo flag of the server.
    let toModel (demo: bool) (dto: OrderPlan.Dto.Dto) : OrderPlan =
        {
            PatientData = dto.PatientData |> Patient.toModel
            Filtered = dto.Filtered
            OrderContexts = dto.Contexts |> Array.map (OrderContextMapper.toModel demo)
            Totals = dto.Totals |> OrderContextMapper.totalsBack
            Norms = dto.Norms |> Array.map OrderContextMapper.normBack
        }


    /// Maps an order plan of GenORDER to the contract with the demo flag, with the dose change notices that the Dto
    /// does not carry.
    let ofDomain demo (plan: GenOrderTypes.OrderPlan) =
        let model = plan |> OrderPlan.Dto.toDto |> toModel demo

        { model with
            OrderContexts =
                Array.map2
                    (fun (pc: GenOrderTypes.PlanContext) ctx ->
                        ctx |> OrderContextMapper.addDoseChange pc.Context.Scenarios
                    )
                    plan.Contexts
                    model.OrderContexts
        }


    /// Returns the message for an order plan error.
    let rec words =
        function
        | OrderPlanError.NoSuchContext id -> $"The plan holds no context %s{id}"
        | OrderPlanError.NotNarrowed n -> $"Choose one order first: %i{n} candidates remain"
        | OrderPlanError.OrderHeld _ -> "The plan already holds this order"
        | OrderPlanError.NoRuleSet category ->
            $"RuleSets: no rule set for %s{RuleSetKind.Nutrition category |> RuleSet.kindName}"
        | OrderPlanError.BrokenLink e -> e |> OrderContextMapper.linkWords
        | OrderPlanError.OrderRefused(generic, e) -> $"%s{generic}: %s{words e}"


/// Maps signers, signed order plans, patient identities, data notices and opened sessions between the contract and the
/// server.
module SessionMapper =

    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData

    /// Maps a user to the signer of a version. The role is not stored, because only a prescriber
    /// signs.
    let signer (user: UserContext) : Signer =
        {
            UserId = user.UserId
            DisplayName = user.DisplayName
        }


    let signerBack (signer: Signer) : UserContext =
        {
            UserId = signer.UserId
            DisplayName = signer.DisplayName
            Role = UserRole.Prescriber
        }


    /// Maps a signed order plan to a version on the date today. Returns the errors of an invalid
    /// order plan.
    let ofSigned today (signed: SignedOrderPlan) : Result<OrderPlanVersion, Types.DtoError list> =
        ({
            PatientData = signed.PatientData |> Patient.ofModel
            Filtered = [||]
            Contexts = signed.OrderContexts |> Array.map OrderContextMapper.ofModel
            Totals = Informedica.GenPRES.Shared.Models.Totals.empty |> OrderContextMapper.totals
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


    /// Maps a patient identity to the contract: the name and the birth date.
    let identity (id: Informedica.GenCore.Lib.Patients.PatientIdentity) : PatientIdentity =
        {
            Name = id.Name
            BirthYear = int id.BirthDate.Year
            BirthMonth = int id.BirthDate.Month
            BirthDay = int id.BirthDate.Day
        }


    /// Maps a version to a signed order plan with the patient identity.
    let toSigned
        (demo: bool)
        (whom: Informedica.GenCore.Lib.Patients.PatientIdentity option)
        (v: OrderPlanVersion)
        : SignedOrderPlan
        =
        let plan = v.Plan |> OrderPlan.Dto.toDto

        {
            Head =
                {
                    Id = v.Id
                    No = v.No
                    By = v.SignedBy |> signerBack
                    SignedAt = v.SignedAt
                }
            PatientId = v.PatientId
            Base = v.Base
            OrderContexts = plan.Contexts |> Array.map (OrderContextMapper.toModel demo)
            Norms = plan.Norms |> Array.map OrderContextMapper.normBack
            PatientData = plan.PatientData |> Patient.toModel
            PatientIdentity = whom |> Option.map identity
            Verified = v.Verified
        }


    let notice (token: string) (data: CorePatientData.Dto.Dto option) : DataNotice =
        {
            PatientData = data |> Option.map Patient.toModel
            Token = token
        }


    /// Maps an open session to the session the client opens. The patient data gets the options of the resources.
    let toOpened (demo: bool) resources sessionPatientData (opened: OpenedSession) : SessionOpened =
        {
            User = opened.User
            PatientContext =
                opened.PatientId
                |> Option.map (fun id ->
                    {
                        PatientId = id
                        PatientIdentity = opened |> OpenedSession.identity |> Option.map identity
                        PatientData =
                            opened
                            |> sessionPatientData
                            |> Option.map (Patient.ofPatientData >> Patient.withOptions resources)
                    }
                )
            OpenedToken = opened.OpenedToken
            KeyThumbprint = opened.KeyThumbprint
            Head =
                opened.Head
                |> Option.bind (fun head ->
                    match head with
                    | StoredVersion.Readable(v, whom) -> v |> toSigned demo whom |> Some
                    | StoredVersion.Unreadable _ -> None
                )
        }


/// Maps a user of the hospital user registry to the user of a session.
module UserMapper =

    module Users = Informedica.DataServices.Lib.Users
    type Role = Informedica.DataServices.Lib.Role


    /// Maps a registered user to the user of a session: the login of the identity provider as the user id, the full
    /// name from the registry and the role that matches the role in the registry.
    let toUserContext (identity: BrowserIdentity) (user: Users.RegisteredUser) =
        {
            UserId = identity.Login
            DisplayName = user.FullName
            Role =
                match user.Role with
                | Role.Prescriber -> UserRole.Prescriber
                | Role.Reader -> UserRole.Reader
        }
