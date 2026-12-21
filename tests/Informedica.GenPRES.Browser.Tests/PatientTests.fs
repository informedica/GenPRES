namespace Informedica.GenPRES.Browser.Tests


/// The patient suite: what the patient panel shows while the patient data are calculated on the server.
module PatientTests =


    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// Returns the years field of the patient panel.
    let yearsField (page: IPage) = page |> Ui.patientField "patient-years" |> Ui.field


    /// Returns the text the years field of the patient panel shows. The panel must be open.
    let shownYears (page: IPage) = page |> yearsField |> Ui.shownText


    /// Returns the text the weight and the length fields of the patient panel show. The panel must be open.
    let shownMeasures (page: IPage) =
        task {
            let! weight = page |> Ui.shownWeight
            let! length = page |> Ui.patientField "patient-length" |> Ui.field |> Ui.shownText
            return weight, length
        }


    [<Tests>]
    let tests =
        testList
            "Patient"
            [
                // A panel edit goes to the server, which applies it and estimates the weight and the length from the
                // age. The panel shows the answer, so until then it shows the patient data from before the edit.
                testTask "the patient panel shows the edit and the estimates once the patient data have answered" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                // Without a patient the panel is open.
                                do! page |> Browser.openClient Browser.noPatientRoute
                                let! yearsBefore = page |> shownYears
                                let! h = page |> Api.hold "processPatientData"
                                do! page |> Ui.pick (page |> yearsField) "6"
                                do! pending |> Api.waitUntilHeld "processPatientData" h
                                let! yearsWhileHeld = page |> shownYears
                                let! whileHeld = page |> shownMeasures
                                h.Release()
                                do! page |> Browser.waitUntilReady
                                let! yearsAfter = page |> shownYears
                                let! after = page |> shownMeasures
                                let! summary = page.Locator("#patient-details").InnerTextAsync()

                                let estimated (weight: string, length: string) =
                                    weight.Contains "estimated", length.Contains "estimated"

                                yearsWhileHeld
                                |> Expect.equal "the age shows as before the edit until the answer" yearsBefore

                                yearsAfter |> Expect.stringContains "the age shows after the answer" "6"

                                whileHeld
                                |> estimated
                                |> Expect.equal
                                    "no estimate shows while the patient data are calculated"
                                    (false, false)

                                after
                                |> estimated
                                |> Expect.equal "the estimated weight and length show after the answer" (true, true)

                                summary |> Expect.stringContains "the summary shows the age" "6 years"
                                summary |> Expect.stringContains "the summary shows the estimates" "estimated"
                            }
                        )
                }
            ]
