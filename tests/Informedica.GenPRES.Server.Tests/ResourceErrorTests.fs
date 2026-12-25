module Informedica.GenPRES.Server.Tests.ResourceErrorTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Models
open Informedica.Logging.Lib
open Informedica.GenForm.Lib
open Informedica.GenForm.Lib.Resources
open Informedica.GenPRES.Server.Tests.TestProviders

module ResourceReload = ServerApi.Adapters.ResourceReload

let private errMsg s : Message =
    ErrorMsg(MessageContent.create MessageKind.LoadFailed [] s, None)

/// Stub registry: every resource resolves to a typed empty value. The typed
/// empties matter — the boxed value's runtime type must match the key's `'T`
/// for the engine's downcast to succeed.
let private okRegistry: ResourceRegistry =
    Map
        [
            Keys.unitMappings.Name, ofResult (fun () -> Ok([||]: UnitMapping[]))
            Keys.routeMappings.Name, ofResult (fun () -> Ok([||]: RouteMapping[]))
            Keys.validForms.Name, ofResult (fun () -> Ok([||]: string[]))
            Keys.formRoutes.Name, ofResult (fun () -> Ok([||]: FormRoute[]))
            Keys.formularyProducts.Name, ofResult (fun () -> Ok([||]: FormularyProduct[]))
            Keys.genPresProducts.Name, ofResult (fun () -> Ok([||]: Informedica.ZIndex.Lib.Types.GenPresProduct[]))
            Keys.reconstitution.Name, ofResult (fun () -> Ok([||]: Reconstitution[]))
            Keys.parenteralMeds.Name, ofResult (fun () -> Ok([||]: ProductComponent[]))
            Keys.enteralFeeding.Name, ofResult (fun () -> Ok([||]: ProductComponent[]))
            Keys.doseRuleData.Name, ofResult (fun () -> Ok([||]: DoseRuleData[]))
            Keys.solutionRuleData.Name, ofResult (fun () -> Ok([||]: SolutionRuleData[]))
            Keys.renalRuleData.Name, ofResult (fun () -> Ok([||]: RenalRuleData[]))
            Keys.totalsData.Name, ofResult (fun () -> Ok([||]: TotalsData[]))
            Keys.products.Name, ofResult (fun () -> Ok([||]: ProductComponent[]))
            Keys.doseRules.Name, ofResult (fun () -> Ok([||]: DoseRule[]))
            Keys.solutionRules.Name, ofResult (fun () -> Ok([||]: SolutionRule[]))
            Keys.renalRules.Name, ofResult (fun () -> Ok([||]: RenalRule[]))
            Keys.gStandProvider.Name, derive (fun r -> Check.gStandProvider (r.Get Keys.routeMappings))
        ]

let errorPropagationTests =
    testList
        "loadAllResourcesWithRegistry error propagation"
        [

            test "leaf loader (unitMappings) returns Error propagates" {
                okRegistry
                |> Map.add Keys.unitMappings.Name (fun _ -> Error [ errMsg "unit mapping failed" ])
                |> loadAllResourcesWithRegistry
                |> Result.isError
                |> Expect.isTrue "should be Error"
            }

            test "dependent loader (formRoutes) returns Error propagates" {
                okRegistry
                |> Map.add Keys.formRoutes.Name (fun _ -> Error [ errMsg "form routes failed" ])
                |> loadAllResourcesWithRegistry
                |> Result.isError
                |> Expect.isTrue "should be Error"
            }

            test "derived loader (renalRules) returns Error propagates" {
                okRegistry
                |> Map.add Keys.renalRules.Name (fun _ -> Error [ errMsg "renal rules failed" ])
                |> loadAllResourcesWithRegistry
                |> Result.isError
                |> Expect.isTrue "should be Error"
            }

            test "loader throws exception is caught and returned as Error" {
                let result =
                    okRegistry
                    |> Map.add Keys.unitMappings.Name (fun _ -> invalidOp "unexpected crash")
                    |> loadAllResourcesWithRegistry

                result |> Result.isError |> Expect.isTrue "should be Error"

                match result with
                | Error msgs ->
                    msgs
                    |> List.exists (fun m ->
                        match m with
                        | ErrorMsg(c, _) -> c.Kind = MessageKind.LoadFailed && c.Subject = [ "resources" ]
                        | _ -> false
                    )
                    |> Expect.isTrue "should contain a message that the resources failed to load"
                | Ok _ -> failtest "expected Error"
            }
        ]


let successPathTests =
    testList
        "loadAllResourcesWithRegistry success path"
        [

            test "all loaders succeed returns Ok with IsLoaded = true" {
                let result = okRegistry |> loadAllResourcesWithRegistry

                result |> Result.isOk |> Expect.isTrue "should be Ok"

                match result with
                | Ok loaded ->
                    loaded.State.IsLoaded |> Expect.isTrue "IsLoaded should be true"

                    loaded.State.Messages |> Expect.equal "Messages should be empty" [||]
                | Error _ -> failtest "expected Ok"
            }
        ]


let cachedProviderErrorStateTests =
    testList
        "CachedResourceProvider error state"
        [

            test "loader returns Error, logs through the injected Logger instead of the console" {
                // Closes the MCP-host stdout-pollution gap (#416 Step 3 finding, run
                // 2026-09-16): a load failure must reach the caller's Logger, not
                // ConsoleWriter, or bytes land on stdout before the JSON-RPC transport
                // opens.
                let events = ResizeArray<Event>()

                let logger: Logger =
                    {
                        Log = events.Add
                        Enabled = fun _ -> true
                    }

                let provider = CachedResourceProvider(logger, (fun () -> Error [ errMsg "load failed" ]), None)

                (provider :> IResourceProvider).GetResourceInfo() |> ignore

                events
                |> Seq.exists (fun e ->
                    match e.Level, e.Message with
                    | Level.Error, (:? Message as ErrorMsg(c, _)) -> c.Detail.Contains "load failed"
                    | _ -> false
                )
                |> Expect.isTrue "the load failure should be logged as an Error event"
            }

            test "loader returns Error, GetResourceInfo shows IsLoaded = false" {
                let provider = CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "load failed" ]), None)

                let info = (provider :> IResourceProvider).GetResourceInfo()

                info.IsLoaded |> Expect.isFalse "IsLoaded should be false"

                info.Messages |> Array.isEmpty |> Expect.isFalse "Messages should not be empty"
            }

            test "all resource getters return empty arrays when loader failed" {
                let provider = CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "load failed" ]), None)

                (provider :> IResourceProvider).GetUnitMappings()
                |> Expect.equal "UnitMappings should be empty" [||]

                (provider :> IResourceProvider).GetDoseRules()
                |> Expect.equal "DoseRules should be empty" [||]

                (provider :> IResourceProvider).GetProducts()
                |> Expect.equal "Products should be empty" [||]

                (provider :> IResourceProvider).GetRenalRules()
                |> Expect.equal "RenalRules should be empty" [||]
            }

            test "the prescription rules are empty when loader failed" {
                let provider =
                    CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "load failed" ]), None)
                    :> IResourceProvider

                Api.filterPrescriptionRules provider Filter.doseFilter
                |> Expect.equal "filtered rules should be empty" (Ok [||])

                Api.getPrescriptionRules provider PatientData.unknown
                |> Expect.equal "patient rules should be empty" (Ok [||])
            }

            test "getNKFLinkProvider serves FTK-only links instead of throwing when loader failed" {
                // Nothing is registered on a failed load, so `Get` would raise
                // KeyNotFoundException; a decorative link must not fail a request.
                let provider = CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "load failed" ]), None)

                let getLink = Informedica.GenForm.Lib.Api.getNKFLinkProvider (provider :> IResourceProvider)

                let label = GenericLabel.fromShorthand "paracetamol"

                getLink (Source.identified "FTK") "ORAAL" label
                |> Expect.isSome "FTK link is built from the generic name alone"

                getLink (Source.identified "NKF") "ORAAL" label
                |> Expect.isNone "NKF link needs the index, which did not load"
            }

            test "getNKFLinkProvider degrades when the key is unresolved on a loaded provider" {
                // The state a reload race leaves behind: IsLoaded says yes, the resolved
                // map has no nkfLinkProvider. An IsLoaded guard would not catch this.
                let provider =
                    CachedResourceProvider(Logging.noOp, (fun () -> loadAllResourcesWithRegistry okRegistry), None)

                (provider :> IResourceProvider).GetResourceInfo().IsLoaded
                |> Expect.isTrue "precondition: provider is loaded"

                let getLink = Informedica.GenForm.Lib.Api.getNKFLinkProvider (provider :> IResourceProvider)

                getLink (Source.identified "FTK") "ORAAL" (GenericLabel.fromShorthand "paracetamol")
                |> Expect.isSome "FTK link served instead of KeyNotFoundException"
            }
        ]


let cachingBehaviorTests =
    testList
        "CachedResourceProvider caching behavior"
        [

            test "after error, second call does NOT re-invoke loader" {
                let mutable callCount = 0

                let provider =
                    CachedResourceProvider(
                        Logging.noOp,
                        (fun () ->
                            callCount <- callCount + 1
                            Error [ errMsg "load failed" ]
                        ),
                        None
                    )

                (provider :> IResourceProvider).GetResourceInfo() |> ignore

                callCount |> Expect.equal "loader should be called once" 1

                (provider :> IResourceProvider).GetResourceInfo() |> ignore

                callCount |> Expect.equal "loader should still be called once" 1
            }

            test "ReloadCache re-invokes loader" {
                let mutable callCount = 0

                let provider =
                    CachedResourceProvider(
                        Logging.noOp,
                        (fun () ->
                            callCount <- callCount + 1
                            Error [ errMsg "load failed" ]
                        ),
                        None
                    )

                (provider :> IResourceProvider).GetResourceInfo() |> ignore

                callCount |> Expect.equal "loader called once after first access" 1

                provider.ReloadCache()

                callCount |> Expect.equal "loader called twice after ReloadCache" 2
            }

            test "loader fails first then succeeds, after ReloadCache IsLoaded = true" {
                let mutable callCount = 0

                let provider =
                    CachedResourceProvider(
                        Logging.noOp,
                        (fun () ->
                            callCount <- callCount + 1

                            if callCount = 1 then
                                Error [ errMsg "first attempt failed" ]
                            else
                                okRegistry |> loadAllResourcesWithRegistry
                        ),
                        None
                    )

                let info1 = (provider :> IResourceProvider).GetResourceInfo()

                info1.IsLoaded |> Expect.isFalse "should not be loaded after first attempt"

                provider.ReloadCache()

                let info2 = (provider :> IResourceProvider).GetResourceInfo()

                info2.IsLoaded |> Expect.isTrue "should be loaded after ReloadCache"
            }
        ]


/// The gate lives in Compute.bound, so the guard is tested through it, over a cookie that
/// names no Session.
let noCookie: ServerApi.SessionCookie =
    {
        read = fun () -> None
        write = ignore
        delete = ignore
    }


let processCmdGuardTests =
    testList
        "Compute.bound IsLoaded guard"
        [

            test "processFormulary returns Error when provider IsLoaded = false" {
                let provider =
                    CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "resources unavailable" ]), None)

                let env = Adapters.makeAppEnv provider

                let result =
                    ServerApi.Compute.bound
                        env
                        noCookie
                        ServerApi.FormularyCommand.toString
                        (fun _ -> ServerApi.Gate.RequiresLoaded)
                        (ServerApi.FormularyCommand.processCmd env)
                        {
                            Opened = None
                            Command = Formulary.empty
                        }
                    |> Async.RunSynchronously

                result
                |> Result.isError
                |> Expect.isTrue "should return Error for processFormulary when not loaded"
            }

            test "processParenteralia returns Error when provider IsLoaded = false" {
                let provider =
                    CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "resources unavailable" ]), None)

                let env = Adapters.makeAppEnv provider

                let result =
                    ServerApi.Compute.bound
                        env
                        noCookie
                        ServerApi.ParenteraliaCommand.toString
                        (fun _ -> ServerApi.Gate.RequiresLoaded)
                        (ServerApi.ParenteraliaCommand.processCmd env)
                        {
                            Opened = None
                            Command = Parenteralia.empty
                        }
                    |> Async.RunSynchronously

                result
                |> Result.isError
                |> Expect.isTrue "should return Error for processParenteralia when not loaded"
            }
        ]


/// The admin reload over a provider whose loader fails: the reload records the failed state
/// and returns normally, so the port must ask the provider and answer its messages.
let adminReloadTests =
    testList
        "admin reload over a failing provider"
        [
            test "a reload that leaves the provider unloaded answers its messages, not success" {
                let provider = CachedResourceProvider(Logging.noOp, (fun () -> Error [ errMsg "load failed" ]), None)

                let env = Adapters.makeAppEnv provider

                match env.admin.reloadResources () |> Async.RunSynchronously with
                | Error msgs ->
                    msgs
                    |> Array.exists (fun m -> m.Contains "load failed")
                    |> Expect.isTrue "the loader's message"
                | Ok() -> failtest "expected Error"

                env.requireLoaded () |> Expect.isSome "still not loaded"
            }

            test "a reload runs the loader again" {
                let mutable loads = 0

                let load () =
                    loads <- loads + 1
                    Error [ errMsg "load failed" ]

                let provider = CachedResourceProvider(Logging.noOp, load, None)
                (provider :> IResourceProvider).GetResourceInfo() |> ignore

                let env = Adapters.makeAppEnv provider
                env.admin.reloadResources () |> Async.RunSynchronously |> ignore

                loads |> Expect.equal "the first load and the reload" 2
            }

            test "a reload logs the messages of the load" {
                let logged = ResizeArray<Message list>()

                let logger =
                    Logging.create (fun event ->
                        match event.Message with
                        | :? FormLogging.LoadMessages as FormLogging.LoadMessages msgs -> logged.Add msgs
                        | _ -> ()
                    )

                let msg = errMsg "load failed"

                CachedResourceProvider(Logging.noOp, (fun () -> Error [ msg ]), None)
                |> ResourceReload.reload logger

                logged
                |> List.ofSeq
                |> Expect.equal "one event with the message of the load" [ [ msg ] ]
            }
        ]


[<Tests>]
let tests =
    testList
        "Resource Error Handling Tests"
        [
            errorPropagationTests
            successPathTests
            cachedProviderErrorStateTests
            cachingBehaviorTests
            processCmdGuardTests
            adminReloadTests
        ]
