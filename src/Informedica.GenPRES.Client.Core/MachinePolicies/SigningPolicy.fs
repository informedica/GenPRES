namespace Informedica.GenPRES.Client.Core.MachinePolicies

/// Decides what the signing dialog says and offers, from the session and the signing phase, with texts that the caller
/// translates.
module SigningPolicy =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open SessionMachine
    open SigningMachine

    module OrderScenario = Informedica.GenPRES.Shared.Models.OrderScenario


    /// The English of the signing terms, used when the sheet has no row for a term. Other terms
    /// fall back to the session gate's English.
    let english (term: Terms) : string =
        match term with
        | Terms.``Signing Sign`` -> "Sign"
        | Terms.``Signing Plan Behind`` ->
            "These orders are not calculated on the patient data shown, because the recalculation failed. Try again to continue."
        | Terms.``Signing Plan Behind Retry`` -> "Try again"
        | Terms.``Plan Context Locked`` -> "Calculated with other patient data; this order cannot be changed"
        | Terms.``Plan Context Group Locked`` ->
            "Another order of its group was calculated with other patient data; this order cannot be changed"
        | Terms.``Signing Not Recalculated`` -> "{0}: not calculated on the current patient data."
        | Terms.``Signing Dialog Title`` -> "Sign the order plan"
        | Terms.``Signing Dialog Text`` ->
            "The list shows the orders changed since the last signed version. Your PIN signs the whole order plan; or cancel and edit."
        | Terms.``Signing Pin`` -> "PIN"
        | Terms.``Signing Cancel`` -> "Cancel"
        | Terms.``Signing Proceed`` -> "Continue"
        | Terms.``Signing Signed`` -> "Version {0} was signed by {1}."
        | Terms.``Signing Data Changed`` ->
            "The EHR's data differ from the data the session opened on. Taking the EHR's data ends this signature: the orders follow the new data, and you sign again. Keeping the plan's data signs the plan as shown."
        | Terms.``Signing Take Ehr Data`` -> "Take the EHR's data"
        | Terms.``Signing Keep Plan Data`` -> "Keep the plan's data"
        | Terms.``Signing Notice Ehr`` -> "EHR"
        | Terms.``Signing Ehr Moved On`` -> "You are signing for {0}. This patient is no longer active in the EHR."
        | Terms.``Signing Ehr Moved On Unnamed`` -> "This patient is no longer active in the EHR."
        | Terms.``Signing Data Unverified`` ->
            "The patient data could not be verified. Continue to sign over the plan's data, or cancel."
        | Terms.``Signing Refusal No Session`` -> "There is no session to sign in. Open GenPRES again from MainEHR."
        | Terms.``Signing Refusal No Patient`` -> "The plan is not over this session's patient."
        | Terms.``Signing Refusal Not Prescriber`` -> "Only a Prescriber can sign."
        | Terms.``Signing Refusal Blocked`` ->
            "{0} signed a newer version at {1}. Open the patient again to continue from it."
        | Terms.``Signing Refusal Stale Token`` -> "The session is not current. Reload the page."
        | Terms.``Signing Refusal Challenge Mismatch`` -> "The plan changed since it was shown. Sign again."
        | Terms.``Signing Refusal Challenge Expired`` -> "The signature took too long. Sign again."
        | Terms.``Signing Refusal Pin Wrong`` -> "The PIN is not right. {0} tries left."
        | Terms.``Signing Refusal Pin Limit`` ->
            "The PIN was entered wrong three times. Your session was ended and signing is locked for a while."
        | Terms.``Signing Refusal Locked`` -> "Signing is locked until {0}."
        | Terms.``Signing Refusal Store Failed`` -> "The version could not be stored. Nothing changed; sign again."
        | Terms.``Signing Refusal Plan Unreadable`` -> "The plan could not be read. Reload the page and sign again."
        | Terms.``Signing Send Failed`` -> "The signature could not be sent. Try again."
        | Terms.``Signing New`` -> "New"
        | Terms.``Signing Changed`` -> "Changed"
        | Terms.``Signing Removed`` -> "Removed"
        | Terms.``Signing No Changes`` -> "No order changed since the last signed version."
        | _ -> SessionGatePolicy.english term


    /// The sentence for a refusal, with its numbers and names filled in.
    let refusalSentence (tr: Terms -> string) (refusal: SigningRefusal) =
        match refusal with
        | SigningRefusal.NoSession -> tr Terms.``Signing Refusal No Session``
        | SigningRefusal.NoPatient -> tr Terms.``Signing Refusal No Patient``
        | SigningRefusal.NotPrescriber -> tr Terms.``Signing Refusal Not Prescriber``
        | SigningRefusal.Blocked head ->
            tr Terms.``Signing Refusal Blocked``
            |> TermText.fill [ head.By.DisplayName; TextFormat.time head.SignedAt ]
        | SigningRefusal.StaleToken -> tr Terms.``Signing Refusal Stale Token``
        | SigningRefusal.ChallengeMismatch -> tr Terms.``Signing Refusal Challenge Mismatch``
        | SigningRefusal.ChallengeExpired -> tr Terms.``Signing Refusal Challenge Expired``
        | SigningRefusal.PinWrong left -> tr Terms.``Signing Refusal Pin Wrong`` |> TermText.fill [ string left ]
        | SigningRefusal.PinLimit -> tr Terms.``Signing Refusal Pin Limit``
        | SigningRefusal.Locked until -> tr Terms.``Signing Refusal Locked`` |> TermText.fill [ TextFormat.time until ]
        | SigningRefusal.StoreFailed -> tr Terms.``Signing Refusal Store Failed``
        | SigningRefusal.PlanUnreadable -> tr Terms.``Signing Refusal Plan Unreadable``


    /// The sentence once a version is signed.
    let signedSentence (tr: Terms -> string) (signed: SignedOrderPlan) =
        tr Terms.``Signing Signed``
        |> TermText.fill [ string signed.Head.No; signed.Head.By.DisplayName ]


    /// The sentence when a newer version exists: who signed it, and when.
    let newerPlanSentence (tr: Terms -> string) (head: OrderPlanHead) =
        tr Terms.``Session Newer Version``
        |> TermText.fill [ head.By.DisplayName; TextFormat.time head.SignedAt ]


    /// The warning before the PIN, with the name of the patient being signed for if there is one.
    let ehrMovedOnSentence (tr: Terms -> string) (who: PatientIdentity option) =
        match who with
        | Some who -> tr Terms.``Signing Ehr Moved On`` |> TermText.fill [ who.Name ]
        | None -> tr Terms.``Signing Ehr Moved On Unnamed``


    /// Returns the warning before the PIN that names the plan orders not calculated on the current patient
    /// data; None when all orders are calculated on it.
    let notRecalculatedSentence (tr: Terms -> string) (plan: OrderPlan) =
        match
            Informedica.GenPRES.Shared.Models.OrderPlan.orders plan
            |> Array.filter (OrderScenario.hasNotice ScenarioNotice.NotRecalculated)
            |> Array.map _.Name
        with
        | [||] -> None
        | names ->
            tr Terms.``Signing Not Recalculated``
            |> TermText.fill [ names |> String.concat ", " ]
            |> Some


    /// The sentence when a version is opened.
    let versionOpenedSentence (tr: Terms -> string) (head: OrderPlanHead) =
        tr Terms.``Session Version Opened``
        |> TermText.fill [ string head.No; head.By.DisplayName ]


    /// One line of the data notice: the plan value beside the EHR value.
    type NoticeRow =
        {
            Label: Terms
            Plan: string
            Ehr: string
        }


    /// Returns the lines of the data notice, one for every field that differs. The age and the adult mark
    /// are left out, because the EHR has neither. An unverified notice has no lines.
    let noticeRows (tr: Terms -> string) (patient: PatientData) (notice: DataNotice) =
        let text value show = value |> Option.map show |> Option.defaultValue "-"

        let row label held ehr show =
            if held = ehr then
                None
            else
                Some
                    {
                        Label = label
                        Plan = text held show
                        Ehr = text ehr show
                    }

        let height (c: int<cm>) = $"%i{int c} cm"

        // A measured value, else the estimate. Whether it is measured counts as a difference, because
        // taking the EHR data can turn an estimate into a measurement of the same value.
        let measure measured estimated =
            measured
            |> Option.map (fun v -> v, true)
            |> Option.orElse (estimated |> Option.map (fun v -> v, false))

        let labelled show (value, measured) =
            if measured then
                show value
            else
                $"%s{show value} (%s{tr Terms.``Patient Estimated``})"

        let gestAge (g: AgeWeeksDays) =
            $"%i{int g.Weeks} %s{tr Terms.``Patient Age weeks``} %i{int g.Days} %s{tr Terms.``Patient Age days``}"

        let gender =
            function
            | Male -> tr Terms.``Patient Male``
            | Female -> tr Terms.``Patient Female``
            | UnknownGender -> tr Terms.``Patient Unknown Gender``

        let access =
            function
            | [] -> "-"
            | devices ->
                devices
                |> List.map (PatientText.accessText (tr Terms.``Patient Enteral Tube``))
                |> String.concat ", "

        match notice.PatientData with
        | None -> []
        | Some ehr ->
            [
                row
                    Terms.``Patient Weight``
                    (measure patient.Weight.Measured patient.Weight.Estimated)
                    (measure ehr.Weight.Measured ehr.Weight.Estimated)
                    (labelled PatientText.weightText)
                row
                    Terms.``Patient Length``
                    (measure patient.Height.Measured patient.Height.Estimated)
                    (measure ehr.Height.Measured ehr.Height.Estimated)
                    (labelled height)
                row
                    Terms.``Patient GA Age``
                    (patient.GestationalAge |> Models.GestationalAge.value)
                    (ehr.GestationalAge |> Models.GestationalAge.value)
                    gestAge
                row Terms.``Patient Gender`` (Some patient.Gender) (Some ehr.Gender) gender
                row Terms.``Patient Access`` (Some(List.sort patient.Access)) (Some(List.sort ehr.Access)) access
                row
                    Terms.``Patient Renal Function``
                    patient.RenalFunction
                    ehr.RenalFunction
                    (RenalFunctionText.term >> tr)
                row Terms.``Patient Department`` patient.Department ehr.Department id
            ]
            |> List.choose id


    /// The sentence of the data notice: the EHR's data differ, or could not be verified.
    let noticeSentence (tr: Terms -> string) (notice: DataNotice) =
        match notice.PatientData with
        | Some _ -> tr Terms.``Signing Data Changed``
        | None -> tr Terms.``Signing Data Unverified``


    /// The error for a PIN that is not four to six digits, checked before anything is sent.
    let pinError (tr: Terms -> string) (pin: string) =
        if TextFormat.digits 4 6 pin then
            None
        else
            Some(tr Terms.``Session Enrolment Pin Format``)


    /// Whether the plan can be signed: an open session with a patient, a user with the Prescriber
    /// role, and a plan with at least one order or with differences from the version last opened
    /// or signed. The differences of a plan whose orders were all removed are those removals.
    let canSign (session: SessionView) differences (plan: OrderPlan) =
        match session with
        | SessionView.Open opened ->
            (opened.User |> Option.map _.Role) = Some UserRole.Prescriber
            && opened.PatientContext.IsSome
            && ((Informedica.GenPRES.Shared.Models.OrderPlan.orders plan).Length > 0
                || differences |> Array.isEmpty |> not)
        | _ -> false


    /// Whether a signature is under way, from the sign until it is answered or cancelled. The order
    /// plan takes no change meanwhile.
    let underWay (signing: SigningView) =
        match signing with
        | SigningView.Idle -> false
        | SigningView.RequestingChallenge
        | SigningView.DataChanged _
        | SigningView.AskingPin _
        | SigningView.Submitting _ -> true


    /// Whether the signing dialog is open: for as long as a signature is under way.
    let dialogOpen (signing: SigningView) = underWay signing
