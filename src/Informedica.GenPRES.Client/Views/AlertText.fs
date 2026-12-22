namespace Views


/// Returns the localized text of an alert and the severity name the snackbar uses for the alert.
module AlertText =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Helpers
    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.MachinePolicies

    open Informedica.GenPRES.Shared


    /// Returns the text of an alert. The terms function gives the localized text of a term, or the given
    /// default when the term has no translation.
    let text (terms: string -> Terms -> string) alert =
        // a term of the signing or the pharmacy vocabulary falls back to the English its policy gives
        let signing term = terms (SigningPolicy.english term) term
        let pharmacy term = terms (PharmacyPolicy.english term) term
        let alertTerm term = terms (Alert.english term) term

        match alert with
        | Alert.Alert.DrugNamesNotLoaded -> alertTerm Terms.``Alert Interaction Names Not Loaded``
        | Alert.Alert.InteractionsFound n -> alertTerm Terms.``Alert Interactions Found`` |> TermText.fill [ string n ]
        | Alert.Alert.InvalidPassword -> alertTerm Terms.``Invalid password``
        | Alert.Alert.CloseFailed -> alertTerm Terms.``Alert Close Failed``
        | Alert.Alert.PinNotSent -> alertTerm Terms.``Alert Pin Not Sent``
        | Alert.Alert.RequestFailed -> alertTerm Terms.``Alert Request Failed``
        | Alert.Alert.NoPatientForMedication -> terms "Enter patient data" Terms.``Patient enter patient data``
        | Alert.Alert.LaunchNotOpened ->
            let text =
                "The launch from the EHR was not opened: a signature is under way. "
                + "Open the patient again from the EHR."

            terms text Terms.``Url Launch Signing``
        | Alert.Alert.PatientChangeFailed reason
        | Alert.Alert.WorkbenchFailed reason ->
            reason
            |> Option.defaultWith (fun () -> alertTerm Terms.``Alert Something Went Wrong``)
        | Alert.Alert.SigningSendFailed -> signing Terms.``Signing Send Failed``
        | Alert.Alert.OrderPlanSigned signed -> SigningPolicy.signedSentence signing signed
        | Alert.Alert.SigningRefused refusal -> SigningPolicy.refusalSentence signing refusal
        | Alert.Alert.SignedPlanOpened head -> SigningPolicy.versionOpenedSentence signing head
        | Alert.Alert.NewerSignedPlan head -> SigningPolicy.newerPlanSentence signing head
        | Alert.Alert.PatientRefreshFailed -> signing Terms.``Session Refresh Failed``
        | Alert.Alert.ChangeNotApplied refusal ->
            let term = OrderContextRefusalPolicy.bodyTerm refusal

            terms (OrderContextRefusalPolicy.english term) term
        | Alert.Alert.PatientDataChanged summary ->
            terms PatientDataSummaryPolicy.english Terms.``Patient Data Changed``
            |> PatientDataSummaryPolicy.sentence summary
        | Alert.Alert.PharmacySent -> pharmacy Terms.``Pharmacy Sent``
        | Alert.Alert.PharmacyRefused refusal -> PharmacyPolicy.refusalSentence pharmacy refusal
        | Alert.Alert.PharmacyOutcomeUnknown -> pharmacy Terms.``Pharmacy Outcome Unknown``


    /// The severity as the snackbar names it.
    let severity alert =
        match Alert.severity alert with
        | Alert.Severity.Error -> "error"
        | Alert.Severity.Warning -> "warning"
        | Alert.Severity.Success -> "success"
