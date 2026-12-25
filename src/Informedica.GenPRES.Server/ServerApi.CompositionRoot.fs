namespace ServerApi


/// Builds the server api for one request from the settings, the server environment and the cookies of the request.
module CompositionRoot =

    open Informedica.GenPRES.Shared.Api
    open Informedica.GenPRES.Shared.Types


    /// Builds the server api for one request. The env is built once per host, the cookies once per request. The
    /// settings get the departments and the locations as loaded at the time of the request. The function localization
    /// is called by getLocalization only. It returns None when the server has no uploaded localization and reads none
    /// from a share.
    let compose
        localization
        (settings: string[] -> string[] -> ServerSettings)
        (env: AppEnv)
        (cookie: SessionCookie)
        (stateCookie: LaunchStateCookie)
        (enrolment: EnrolmentCookie)
        : IServerApi
        =
        {
            // The computing functions run through Compute.bound: logging, the session check, the
            // loaded-resources check and the exception as an Error.
            processOrderContext =
                Compute.bound
                    env
                    cookie
                    OrderContextCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (OrderContextCommand.processCmd env)

            processFormulary =
                Compute.bound
                    env
                    cookie
                    FormularyCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (FormularyCommand.processCmd env)

            processParenteralia =
                Compute.bound
                    env
                    cookie
                    ParenteraliaCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (ParenteraliaCommand.processCmd env)

            processPatientData =
                Compute.bound
                    env
                    cookie
                    PatientDataCommand.toString
                    PatientDataCommand.gate
                    (PatientDataCommand.processCmd env)

            // The order plan, including nutrition.
            processOrderPlan =
                Compute.boundWith
                    OrderPlanFailure.Failed
                    env
                    cookie
                    OrderPlanCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (OrderPlanCommand.processCmd env)

            // Calculates the totals of the requested orders without changing the plan.
            processTotals =
                Compute.bound
                    env
                    cookie
                    TotalsQuery.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (OrderPlanCommand.processTotals env)

            // Calculates the totals of an order context over every scenario without evaluating it.
            processContextTotals =
                Compute.bound
                    env
                    cookie
                    ContextTotalsQuery.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (OrderContextCommand.processTotals env)

            // The check depends on the command: the medication names do not need the loaded resources.
            processInteraction =
                Compute.bound
                    env
                    cookie
                    InteractionCommand.toString
                    InteractionCommand.gate
                    (InteractionCommand.processCmd env)

            processLaunch =
                Compute.logged env "launch" LaunchCommand.toString (LaunchCommand.processCmd env cookie stateCookie)

            processSession =
                Compute.logged env "session" SessionCommand.toString (SessionCommand.processCmd env cookie enrolment)

            processSigning = Compute.logged env "signing" SigningCommand.toString (SigningCommand.processCmd env cookie)

            processPharmacy =
                Compute.logged env "pharmacy" PharmacyCommand.toString (PharmacyCommand.processCmd env cookie)

            // Admin commands read no session cookie, return no notice and run before the resources are loaded.
            processAdmin = Compute.logged env "admin" AdminCommand.toString (AdminCommand.processCmd env)

            getSettings =
                fun () ->
                    async {
                        Logging.ServerLogging.Info "Processing settings"
                        |> Informedica.Logging.Lib.Logging.logInfo env.logger

                        // Reads the departments and the locations on every request, so a reload shows on the next
                        // request.
                        return settings (env.departments ()) (env.locations ())
                    }

            getLocalization = fun () -> async { return localization () }

            getEmergencyList =
                Compute.bound
                    env
                    cookie
                    EmergencyListCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (EmergencyListCommand.processCmd env)

            getContinuousList =
                Compute.bound
                    env
                    cookie
                    ContinuousListCommand.toString
                    (fun _ -> Gate.RequiresLoaded)
                    (ContinuousListCommand.processCmd env)

            testApi = fun () -> async { return "Hello world!" }
        }


/// Creates the server api implementation for one request through the composition root.
[<AutoOpen>]
module ApiImpl =

    /// Creates the IServerApi implementation for one request using the composition root.
    let createServerApi
        localization
        (settings: string[] -> string[] -> Informedica.GenPRES.Shared.Api.ServerSettings)
        (env: AppEnv)
        (cookie: SessionCookie)
        (stateCookie: LaunchStateCookie)
        (enrolment: EnrolmentCookie)
        : Informedica.GenPRES.Shared.Api.IServerApi
        =
        CompositionRoot.compose localization settings env cookie stateCookie enrolment
