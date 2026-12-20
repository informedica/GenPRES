namespace Informedica.GenPRES.Browser.Tests


module Tests =


    open System
    open System.Collections.Concurrent
    open System.Text.Json
    open Expecto
    open Expecto.Flip
    open Microsoft.Playwright


    let smoke =
        testList
            "Smoke"
            [

                // Opening the client already waits until the session gate is gone and no part is disabled.
                testTask "a page load ends with the gate gone and trail lines present" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient"
                                let! trail = page |> Browser.trail

                                trail
                                |> Expect.wantSome "the client records a trail: start the server with GENPRES_LOG set"
                                |> fun t -> t.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                |> Expect.isNonEmpty "the trail has lines"
                            }
                        )
                }
            ]


    let hold =
        testList
            "Hold"
            [

                testTask "a held formulary load disables every part until it is released" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let pending = page |> Api.pending
                                do! page |> Browser.openClient "/patient?yrs=5&wgt=20000&pag=fm"

                                // Another patient by url loads the Formulary page again.
                                let! h = page |> Api.hold "processFormulary"
                                let! _ = page.GotoAsync(Browser.clientUrl "/patient?yrs=6&wgt=22000&pag=fm")
                                do! h.Arrived.WaitAsync(TimeSpan.FromSeconds 30.)

                                // Any request without an answer disables the title bar, the side menu and the patient
                                // panel. The parts are therefore read when the held load is the only such request.
                                do!
                                    Browser.waitFor
                                        (fun () ->
                                            $"the held formulary load is not the only pending request: %A{pending ()}"
                                        )
                                        (fun () -> pending () = [ "processFormulary" ])

                                let! disabledWhileHeld = page |> Browser.disabledParts
                                h.Release()

                                do! page |> Browser.waitUntilReady
                                let! disabledAfter = page |> Browser.disabledParts

                                disabledWhileHeld
                                |> Expect.equal "every part is disabled while the load is held" Part.all

                                disabledAfter |> Expect.isEmpty "no part is disabled after the release"
                            }
                        )
                }
            ]


    /// Returns the step number of a trail line, which starts with # and the number, or 0 for a line without one.
    let stepNo (line: string) =
        match Int32.TryParse(line.TrimStart('#').Split(' ')[0]) with
        | true, n -> n
        | false, _ -> 0


    let failAndCount =
        testList
            "Fail and count"
            [

                testTask "each start-up load is asked once" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                let settings = page |> Api.count "getSettings"
                                let localization = page |> Api.count "getLocalization"
                                let formulary = page |> Api.count "processFormulary"
                                let parenteralia = page |> Api.count "processParenteralia"
                                // The drug names are the only interaction request of a page load.
                                let drugNames = page |> Api.count "processInteraction"
                                do! page |> Browser.openClient "/patient"
                                // Waiting for an idle network also counts a load asked again after the client is ready.
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle

                                settings () |> Expect.equal "the settings are asked once" 1
                                localization () |> Expect.equal "the localization is asked once" 1
                                formulary () |> Expect.equal "the formulary is asked once" 1
                                parenteralia () |> Expect.equal "the parenteralia are asked once" 1
                                drugNames () |> Expect.equal "the drug names are asked once" 1
                            }
                        )
                }

                testTask "a failed formulary load shows in the trail and the next load clears the error" {
                    do!
                        Browser.withPage (fun page ->
                            task {
                                do! page |> Browser.openClient "/patient?yrs=5&wgt=20000&pag=fm"
                                let! before = page |> Browser.trail

                                let before =
                                    before
                                    |> Expect.wantSome
                                        "the client records a trail: start the server with GENPRES_LOG set"

                                // The trail keeps only its newest lines, so the lines after the url change are found by
                                // their step number and not by their place.
                                let last = before.Split '\n' |> Array.last |> stepNo
                                let formulary = page |> Api.count "processFormulary"
                                do! page |> Api.fail 1 "processFormulary"

                                // Another patient by url loads the Formulary page twice: the first load fails.
                                let! _ = page.GotoAsync(Browser.clientUrl "/patient?yrs=6&wgt=22000&pag=fm")

                                // The trail lines after the url change hold a failed formulary landing, then a cleared
                                // error.
                                let script =
                                    $"""() => {{
                                    const lines = window.genpresTrail().split('\n').filter(l => (parseInt(l.slice(1)) || 0) > %i{last});
                                    const failed = lines.findIndex(l => l.includes('Landed Formulary') && l.includes('Error'));
                                    return failed >= 0 && lines.slice(failed).some(l => l.includes('ServerErrorCleared Formulary'));
                                }}"""

                                try
                                    let! _ = page.WaitForFunctionAsync script
                                    ()
                                with :? TimeoutException ->
                                    let! t = page |> Browser.trail

                                    let lines =
                                        t
                                        |> Option.defaultValue ""
                                        |> fun t -> t.Split '\n'
                                        |> Array.filter (fun l -> stepNo l > last && l.Contains "Formulary")
                                        |> String.concat "\n"

                                    failtest
                                        $"no failed formulary landing followed by a cleared error; the formulary lines:\n%s{lines}"

                                // Waiting for an idle network also counts a load asked after the cleared error.
                                do! page.WaitForLoadStateAsync LoadState.NetworkIdle
                                formulary ()
                                |> Expect.equal "one failed formulary load and one that is asked again" 2
                            }
                        )
                }
            ]


    /// Whether a JSON value holds, at any depth, a property Age that is not null.
    let rec hasAge (e: JsonElement) =
        match e.ValueKind with
        | JsonValueKind.Object ->
            e.EnumerateObject()
            |> Seq.exists (fun p -> (p.Name = "Age" && p.Value.ValueKind <> JsonValueKind.Null) || hasAge p.Value)
        | JsonValueKind.Array -> e.EnumerateArray() |> Seq.exists hasAge
        | _ -> false


    /// Returns whether a request body for a patient carries the session token, or None when the request is not
    /// for a patient. A request is for a patient when its command holds patient data with an age.
    let patientRequest (body: string) =
        use doc = JsonDocument.Parse body
        let request = doc.RootElement[0]

        match request.TryGetProperty "Opened", request.TryGetProperty "Command" with
        | (true, opened), (true, command) when hasAge command -> Some(opened.ValueKind <> JsonValueKind.Null)
        | _ -> None


    let launch =
        testList
            "Launch"
            [

                testTask "a launch as prescriber opens the client in a session" {
                    do!
                        Browser.withContext (fun ctx ->
                            task {
                                // The start-up loads are made when the page loads, before the session opens, so they
                                // have no token and no patient. Every request made for the patient of the launch comes
                                // after the session opened, so it must carry the token. A request body is an array with
                                // a request whose Opened field holds the token, or null without one.
                                let sent = ConcurrentQueue<string * bool>()

                                ctx.Request.Add(fun r ->
                                    match r.Url |> Api.methodOf, r.PostData with
                                    | Some m, body when not (isNull body) && body.StartsWith "[{" ->
                                        body |> patientRequest |> Option.iter (fun t -> sent.Enqueue(m, t))
                                    | _ -> ()
                                )

                                let! app = ctx |> Launch.launch "prescriber"
                                do! app.WaitForLoadStateAsync LoadState.NetworkIdle

                                app.Url |> Expect.stringContains "the address is the session route" "#/session"

                                let requests = sent |> List.ofSeq
                                requests |> Expect.isNonEmpty "requests for the patient go out"

                                requests
                                |> List.filter (snd >> not)
                                |> List.map fst
                                |> Expect.equal "no request for the patient goes without the session token" []
                            }
                        )
                }
            ]


    [<Tests>]
    let tests = testList "Browser" [ smoke; hold; failAndCount; launch ]
