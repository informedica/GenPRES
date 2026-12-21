namespace Informedica.GenPRES.Browser.Tests


/// The trail suite: what the trail of the machine steps shows for a page load and a patient edit.
module TrailTests =


    open System.Text.RegularExpressions
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    /// The loads a page load starts, as the trail names them: the start-up loads and the medication names.
    let pageLoads = Browser.startupLoads @ [ "DrugNames" ]


    /// Returns the machine that made a trail line, the word after the step number and the time, such as Loader.
    let machineOf (line: string) =
        match line.Split(' ') with
        | parts when parts.Length > 2 -> parts[2]
        | _ -> ""


    /// The machines of the lanes, as the trail names them.
    let lanes = [ "Session"; "Patient"; "OrderContext"; "OrderPlan" ]


    /// Returns the index of the first trail line that holds the text, or None.
    let indexOf (text: string) (lines: string list) = lines |> List.tryFindIndex (fun l -> l.Contains text)


    let pageLoad =
        testList
            "Page load"
            [
                // The trail records nothing before the settings have landed, so the first line is the settings landing;
                // a load that landed before it is listed as loaded in that line.
                testTask "the trail shows a Loader line for each start-up load, from the settings landing on" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient Browser.noPatientRoute
                                do! page |> Browser.waitUntilLoaded pageLoads
                                let! lines = page |> Browser.trailLines
                                let first = lines |> Array.tryHead |> Expect.wantSome "the trail has lines"
                                let loadedFirst = first |> Browser.loadedIn

                                let missing =
                                    pageLoads
                                    |> List.filter (fun load ->
                                        not (loadedFirst |> List.contains load)
                                        && not (
                                            lines |> Array.exists (fun l -> l.Contains $"Loader Landed %s{load} ")
                                        )
                                    )

                                first |> Browser.stepNo |> Expect.equal "the trail starts at the first step" 1

                                first
                                |> Expect.stringContains
                                    "the first line is the settings landing"
                                    "Loader Landed Settings"

                                missing |> Expect.isEmpty "every start-up load has a Loader line"
                            }
                        )
                }

                testTask "the trail of a page load shows every step in one sequence, the loads included" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                let! lines = page |> Browser.trailLines
                                let numbers = lines |> Array.map Browser.stepNo |> List.ofArray
                                let machines = lines |> Array.map machineOf |> Array.distinct |> Set.ofArray

                                numbers
                                |> Expect.equal "the steps are numbered one after another from 1" [ 1 .. lines.Length ]

                                [ "Loader"; "Shell" ]
                                |> List.filter (machines.Contains >> not)
                                |> Expect.isEmpty "the loader and the shell share the sequence"

                                // A lane step that comes before the settings have landed is not recorded, so any one
                                // lane machine shows that the lanes share the sequence.
                                lanes
                                |> List.exists machines.Contains
                                |> Expect.isTrue "the machines of the lanes share the sequence"

                                lines
                                |> Array.filter (fun l -> l.Contains "Loader Landed ")
                                |> Expect.isNonEmpty "the landings of the loads are in the sequence"
                            }
                        )
                }
            ]


    /// The former names of SetPatientData and PatientDataChanged in the trail.
    let oldNames = Regex @"\bSetPatient\b|\bPatientChanged\b"


    let patientEdit =
        testList
            "Patient edit"
            [
                testTask "a patient edit's trail reads SetPatientData and then PatientDataChanged in both lanes" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient (Browser.patientRoute "pr")
                                do! page |> Ui.openPatientPanel
                                let! step = page |> Browser.lastStep
                                do! page |> Ui.pickWeight "23"
                                do! page |> Browser.waitForTrailLineSince "OrderPlan PatientDataChanged" step
                                do! page |> Browser.waitUntilReady
                                let! lines = page |> Browser.linesSince step

                                let setData =
                                    lines
                                    |> List.tryFindIndex (fun l ->
                                        l.Contains " Patient " && l.Contains "-> SetPatientData "
                                    )

                                let workbench = lines |> indexOf "OrderContext PatientDataChanged"
                                let plan = lines |> indexOf "OrderPlan PatientDataChanged"

                                let setData = setData |> Expect.wantSome "the patient machine sets the patient data"
                                let workbench =
                                    workbench |> Expect.wantSome "the workbench is told of the patient data"
                                let plan = plan |> Expect.wantSome "the order plan is told of the patient data"

                                (setData < workbench && setData < plan)
                                |> Expect.isTrue "the patient data are set before the lanes are told"

                                lines
                                |> List.filter oldNames.IsMatch
                                |> Expect.isEmpty "no line reads SetPatient or PatientChanged"
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Trail" [ pageLoad; patientEdit ]
