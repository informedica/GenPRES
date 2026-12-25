namespace ServerApi

open System
open Informedica.GenPRES.Shared.Types


/// Makes the server environment with the ports for the formulary, the order context, the order plan, the interactions,
/// the admin functions and the session.
module Adapters =

    open Informedica.GenForm.Lib
    open Informedica.Utils.Lib.BCL
    // Opened after the contract model, so the order context and order plan ports, which take domain values, read
    // unqualified.
    open Informedica.GenOrder.Lib
    open Informedica.DataServices.Lib

    module ConsoleWriter = Informedica.Utils.Lib.ConsoleWriter.NewLineTime
    module GenPresProduct = Informedica.ZIndex.Lib.GenPresProduct


    let private interactionJsonCache =
        lazy
            (let path =
                System.IO.Path.Combine(Informedica.Utils.Lib.AppPath.interactionsDir (), "Data.JSON")
                |> System.IO.Path.GetFullPath

             if System.IO.File.Exists(path) then
                 System.IO.File.ReadAllText(path) |> Some
             else
                 None)


    let loadInteractionJson () = interactionJsonCache.Value


    /// Runs an interaction query on the cached interaction data. A missing cache is an incomplete deployment, so the
    /// query fails instead of reporting no interactions.
    let private withInteractionJson f =
        async {
            match loadInteractionJson () with
            | None ->
                return
                    Error
                        [|
                            "Interaction data is unavailable: data/cache/interactions/Data.JSON was not found. Interaction screening cannot run until it is restored."
                        |]
            | Some json ->
                try
                    return Ok(f json)
                with ex ->
                    return Error [| ex.Message |]
        }


    let toSharedDrugInteraction
        (di: Informedica.GenInteract.Lib.DrugInteraction)
        : Informedica.GenPRES.Shared.Types.DrugInteraction
        =
        {
            Name = di.Name
            Drug1 = di.Drug1
            Drug2 = di.Drug2
        }


    let private makeFormularyPort logger today (provider: Resources.IResourceProvider) : FormularyPort =
        {
            getFormulary = fun form -> async { return form |> FormularyService.get (today ()) provider }

            getParenteralia = fun par -> async { return par |> ParenteraliaService.get (today ()) logger provider }
        }


    /// Reloads the resources of the server.
    module ResourceReload =

        /// Loads the resources of a cached provider again and logs the messages of the load. A failed load returns
        /// normally and leaves the provider unloaded. Raises an ArgumentException for a provider without a cache.
        let reload logger (provider: Resources.IResourceProvider) =
            match provider with
            | :? Resources.CachedResourceProvider as cached ->
                cached.ReloadCache()
                provider |> Api.logLoadMessages logger
            | _ -> invalidArg (nameof provider) "The resource provider has no cache to reload"


    /// Maps an order plan error to its message and logs a warning for each unknown category in the rule set rows.
    module RuleSets =

        // the server messages and the logging functions, for the warning about the rule set rows
        open Logging
        open Informedica.Logging.Lib


        /// Maps an order plan error in a result to its message.
        let refused r = r |> Result.mapError (OrderPlanMapper.words >> Array.singleton)


        /// Returns the warning for a category name whose rows are left out of the rule sets.
        let unknownCategoryWarning name =
            ServerLogging.Warning $"RuleSets: %s{name} is not a rule set category, its rows are left out"


        /// Logs a warning for every category in the rule set rows of a loaded provider that is not a rule set
        /// category. Logs nothing for a provider that did not load.
        let warnUnknownCategories logger (provider: Resources.IResourceProvider) =
            if provider.GetResourceInfo().IsLoaded then
                provider.Get Resources.Keys.ruleSetRows
                |> RuleSet.unknownCategories
                |> Array.iter (unknownCategoryWarning >> Logging.logWarning logger)


    /// Makes the order context port. A nutrition context is narrowed to the rule set of its category, and an
    /// evaluated one is also settled to it. The evaluation leaves out orders that need a main order unless the
    /// context as sent selects them, as a linked offer does; linked offers are evaluated over all dose rules.
    /// The totals of the evaluated context and of the linked offers are checked against the standard norms, as
    /// neither is part of an order plan yet.
    let private makeOrderContextPort
        logger
        (provider: Resources.IResourceProvider)
        (now: unit -> DateTime)
        : OrderContextPort
        =
        {
            evaluate =
                fun cmd pc ->
                    async {
                        return
                            PlanContext.ruleSetOf provider pc.Context.PatientData (pc |> PlanContext.nutritionCategory)
                            |> RuleSets.refused
                            |> Result.bind (fun (_, set) ->
                                pc
                                |> OrderContextService.evaluateSettled
                                    (now ())
                                    logger
                                    (provider |> OrderContext.withDoseRulesOf pc.Context)
                                    [||]
                                    set
                                    cmd
                            )
                    }
            linkedOrders =
                fun pc ->
                    async {
                        let start = now ()

                        let evaluate set pc =
                            pc
                            |> OrderContextService.evaluateSettled
                                start
                                logger
                                provider
                                [||]
                                set
                                OrderContext.UpdateOrderContext

                        return
                            pc
                            |> OrderPlan.linkedOffers
                                (provider.GetRouteMappings())
                                (provider.Get Resources.Keys.linkRules)
                                (Api.getRuleSets provider pc.Context.PatientData)
                                evaluate
                            |> Ok
                    }
            totals =
                fun pc norms ->
                    async {
                        return
                            pc.Context
                            |> OrderContext.contextTotals
                                (provider.GetRouteMappings())
                                (provider.GetFormRoutes())
                                (provider.GetTotals())
                                norms
                            |> Ok
                    }
            volumeCorrection =
                fun pc others norms ->
                    async {
                        return
                            pc
                            |> OrderPlan.volumeCorrection
                                (provider.GetRouteMappings())
                                (provider.GetFormRoutes())
                                (provider.GetTotals())
                                norms
                                others
                            |> Ok
                    }
        }


    /// Makes the order plan port: evaluates the contexts of the plan through the order context service, calculates
    /// the totals from the provider data, and reads the rule sets on every call, so a reload of the sheet
    /// is seen.
    let private makeOrderPlanPort
        logger
        (provider: Resources.IResourceProvider)
        (newId: unit -> string)
        (now: unit -> DateTime)
        : OrderPlanPort
        =
        let recalc plan =
            plan
            |> OrderPlan.recalculate (provider.GetRouteMappings()) (provider.GetFormRoutes()) (provider.GetTotals())

        {
            recalculate = fun plan -> async { return plan |> recalc |> Ok }
            followPatientData =
                fun plan -> async { return plan |> OrderPlan.followPatientData logger provider |> recalc |> Ok }
            evaluateContext =
                fun plan contextId cmd pc ->
                    async {
                        let category =
                            plan.Contexts
                            |> Array.tryFind (fun c -> c.Id = contextId)
                            |> Option.bind PlanContext.nutritionCategory

                        // A refusal of the rules becomes the refusal case, so the client can say why in its language.
                        return
                            PlanContext.ruleSetOf provider pc.Context.PatientData category
                            |> RuleSets.refused
                            |> Result.mapError OrderPlanFailure.Failed
                            |> Result.bind (fun (sets, set) ->
                                pc
                                |> OrderContextService.evaluateSettled (now ()) logger provider plan.Norms set cmd
                                |> Result.mapError OrderPlanFailure.Failed
                                |> Result.bind (
                                    OrderContext.ofOutcome
                                    >> Result.mapError (OrderContextService.refusalToModel >> OrderPlanFailure.Refused)
                                )
                                |> Result.bind (fun evaluated ->
                                    plan
                                    |> OrderPlan.updateContext sets contextId evaluated
                                    |> RuleSets.refused
                                    |> Result.mapError OrderPlanFailure.Failed
                                )
                            )
                            |> Result.map recalc
                    }
            addOrderContexts =
                fun plan pc linked ->
                    async {
                        return
                            plan
                            |> OrderPlan.addOrderContexts
                                newId
                                (provider.GetRouteMappings())
                                (provider.Get Resources.Keys.linkRules)
                                pc
                                linked
                            |> RuleSets.refused
                            |> Result.map recalc
                    }
            removeOrderContexts =
                fun plan ids -> async { return plan |> OrderPlan.removeOrderContexts ids |> recalc |> Ok }
            openWith =
                fun pat contexts norms ->
                    async { return { OrderPlan.create pat contexts with Norms = norms } |> recalc |> Ok }
            totals =
                fun pat contexts norms ->
                    async {
                        let over f =
                            contexts
                            |> f
                                (provider.GetRouteMappings())
                                (provider.GetFormRoutes())
                                (provider.GetTotals())
                                norms
                                pat

                        return Ok(over OrderPlan.totalsOver, over OrderPlan.remainingVolumeOver)
                    }
        }


    /// The session port of a server that does not launch: every Launch is refused as
    /// invalid and no session is ever found. Used in production until the scope switch (#580)
    /// decides what a production server exposes.
    let sessionDisabled: SessionPort =
        {
            present = fun _ -> async { return LaunchResult.Refused LaunchRefusal.LaunchInvalid }
            callback =
                fun _ ->
                    async {
                        return
                            CallbackResult.Refused(
                                LaunchRefusal.LaunchInvalid,
                                Session.refusedUrl LaunchRefusal.LaunchInvalid
                            )
                    }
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


    /// The pharmacy port of a server without a route to the pharmacy: every message is refused. Used in production
    /// until the mail adapter (#2697) exists.
    let pharmacyDisabled: PharmacyPort =
        { deliver = fun _ -> async { return Error "this server has no route to the pharmacy" } }


    /// The messages of a provider that did not load; None when it did.
    let private notLoaded (provider: Resources.IResourceProvider) =
        let info = provider.GetResourceInfo()

        if info.IsLoaded then
            None
        else
            info.Messages |> Array.map (fun msg -> FormLogging.formatMessage msg) |> Some


    /// Returns the patient data resources of the provider; None when the provider is not loaded or the normal-value
    /// rows did not parse.
    let patientDataResourcesOf (provider: Resources.IResourceProvider) () =
        match notLoaded provider with
        | None -> provider |> Api.getPatientDataResources
        | Some _ -> None


    /// Returns the solution rules of the provider that apply to the patient.
    let solutionRulesOf provider pat =
        Api.getSolutionRules provider
        |> Api.filterSolutionRules provider { Filter.solutionFilter with PatientData = pat }


    /// Returns the G-Standaard label of the product with the GPK. None when the text is not a GPK of the G-Standaard,
    /// such as the id of a product that only the hospital has.
    let productLabel gpk =
        gpk
        |> Int32.tryParse
        |> Option.bind (fun id ->
            id
            |> GenPresProduct.findByGPK
            |> Array.collect _.GenericProducts
            |> Array.tryFind (_.Id >> (=) id)
        )
        |> Option.map _.Label


    /// Prepares the session store before anything is hosted: applies the migrations and, on a demo server, seeds
    /// the demo credentials. Returns an error instead of raising, so a store that cannot be written stops the start
    /// with a message and an exit code. Does nothing when there is no store setting.
    let prepareStore demo (store: SqlSchema.Database option) =
        match store with
        | None -> Ok()
        | Some db ->
            try
                let db = db |> SqlDatabase.rooted (Informedica.Utils.Lib.AppPath.rootPath ())

                SqlSchema.apply db |> ignore

                // The session functions read credentials from the rows, so the demo logins need them in the store;
                // without them no prescriber could sign and nothing would say why. Production never gets them.
                if demo then
                    match
                        SqlSessions.seed
                            db
                            DateTime.UtcNow
                            (StubCredentials.seed System.Security.Cryptography.RandomNumberGenerator.GetBytes)
                    with
                    | Session.StoreOutcome.Written -> Ok()
                    | outcome -> Error $"the session store could not be seeded with the demo credentials: %A{outcome}"
                else
                    Ok()
            with e ->
                Error $"the session store could not be prepared: %s{e.Message}"


    /// Makes the server environment. patientData is the source of the hospital patient data provider with its
    /// mapping; None reads the stub EHR patients. userRegistry is the source of the user registry with the mapping;
    /// None uses the registry of the stub directory. store is the database of the session store: when set, the
    /// sessions, the order plan versions and the sends to the pharmacy are kept in that database; when unset, in
    /// memory.
    let makeAppEnvWithSources
        (patientData: (PatientDataSource * Mapping.Settings) option)
        (userRegistry: (PatientDataSource * Mapping.Settings) option)
        (demo: bool)
        (defaultLocation: string option)
        (store: SqlSchema.Database option)
        (zone: TimeZoneInfo)
        (sessionIdle: TimeSpan)
        (launchKey: LaunchSeal.Key)
        (directory: StubDirectory.Directory)
        (mail: MailPort)
        (provider: Resources.IResourceProvider)
        : AppEnv
        =
        let requestLogger = Logging.getLogger Logging.RequestLogger
        let orderLogger = Logging.getLogger Logging.OrderLogger
        let orderPlanLogger = Logging.getLogger Logging.OrderPlanLogger
        let parenteraliaLogger = Logging.getLogger Logging.ParenteraliaLogger
        let today () = DateTime.UtcNow |> LocalDate.ofUtc zone

        let store =
            store
            |> Option.map (SqlDatabase.rooted (Informedica.Utils.Lib.AppPath.rootPath ()))

        {
            formulary = makeFormularyPort parenteraliaLogger today provider
            orderContext = makeOrderContextPort orderLogger provider (fun () -> DateTime.UtcNow)
            orderPlan =
                makeOrderPlanPort
                    orderPlanLogger
                    provider
                    (fun () -> Guid.NewGuid().ToString())
                    (fun () -> DateTime.UtcNow)
            demo = demo
            interaction =
                {
                    checkInteractions =
                        fun drugs ->
                            withInteractionJson (fun json ->
                                Informedica.GenInteract.Lib.Api.checkInteractions json drugs
                                |> List.map toSharedDrugInteraction
                            )

                    getDrugNames =
                        fun () -> withInteractionJson (fun json -> Informedica.GenInteract.Lib.Api.getDrugNames json)
                }
            admin =
                {
                    // A blank or whitespace setting counts as no secret.
                    secret =
                        fun () ->
                            Informedica.Utils.Lib.Env.getItem "GENPRES_PASSWORD"
                            |> Option.filter String.notEmpty
                    demo = demo
                    now = fun () -> DateTimeOffset.UtcNow
                    listLogFiles =
                        fun () ->
                            async {
                                try
                                    return Ok(LogAnalyzer.listLogFiles ())
                                with ex ->
                                    return Error [| ex.Message |]
                            }
                    analyzeLogFile = fun fileName -> async { return LogAnalyzer.analyzeFile fileName }
                    // ResourceReload.reload returns normally when the load fails, so the provider is asked whether
                    // it is loaded. If it is not, its messages are returned as the error.
                    reloadResources =
                        fun () ->
                            async {
                                try
                                    ResourceReload.reload orderLogger provider
                                    RuleSets.warnUnknownCategories orderLogger provider

                                    return
                                        match notLoaded provider with
                                        | None -> Ok()
                                        | Some msgs -> Error msgs
                                with ex ->
                                    return Error [| ex.Message |]
                            }
                }
            requireLoaded = fun () -> notLoaded provider
            patientDataResources = patientDataResourcesOf provider
            today = today
            pharmacy = pharmacyDisabled
            // In the database when store is set, otherwise in memory for as long as this AppEnv lives.
            pharmacySends =
                match store with
                | None -> MemoryPharmacySends.make ()
                | Some db -> SqlPharmacySends.make db
            solutionRules = solutionRulesOf provider
            productLabel = productLabel
            utcNow = fun () -> DateTime.UtcNow
            localTime = LocalDate.localTime zone
            departments = fun () -> provider.GetDepartments()
            locations = fun () -> provider.GetLocations()
            // The evaluations of both lists log to the order logger, as the order context port does.
            emergencyList =
                fun pat ->
                    Api.getRuleSets provider pat
                    |> StandardOrder.emergencyList DateTime.UtcNow orderLogger provider pat
            standardInfusions =
                fun pat ->
                    Api.getRuleSets provider pat
                    |> StandardOrder.standardInfusions DateTime.UtcNow orderLogger provider pat
            defaultLocation = defaultLocation
            // The session port over the database when store is set, otherwise in memory. In memory, the sessions
            // and the record live as long as this AppEnv.
            session =
                // Reports a failing store and a mail that could not be sent.
                let warn msg = ConsoleWriter.writeWarningMessage $"session: %s{msg}"

                let makeSessionPort =
                    match store with
                    | None -> StubDatabase.makeSessionPort warn zone
                    | Some db -> SqlSessions.makeSessionPort warn db zone (fun () -> DateTime.UtcNow)

                makeSessionPort
                    sessionIdle
                    (fun () -> DateTime.UtcNow)
                    PublicKey.randomId
                    // The confirmation code and the salt come from the CSPRNG; the code MAC uses the launch key.
                    (Session.newCode System.Security.Cryptography.RandomNumberGenerator.GetInt32)
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes
                    (Session.codeMac launchKey)
                    (fun launch -> LaunchSeal.verify DateTime.UtcNow launchKey launch)
                    directory.idp
                    // The users of the hospital source when it is configured, else the stub registry. The source
                    // keeps the local time of the hospital.
                    (match userRegistry with
                     | Some(source, mapping) ->
                         let warn msg = ConsoleWriter.writeWarningMessage $"user registry: %s{msg}"

                         let now () = DateTime.UtcNow |> LocalDate.localTime zone

                         UserRegistryAdapter.port
                             warn
                             (UserRegistryAdapter.activePatientFrom warn mapping source now)
                             mapping
                             source
                     | None -> directory.registry)
                    // The EHR data, completed by GenCORE with the loaded resources: from the hospital patient data
                    // provider when it is configured, else the stub, whose test patients are measured on the local
                    // date.
                    ((match patientData with
                      | Some(source, mapping) ->
                          PatientDataAdapter.portAt
                              (fun msg -> ConsoleWriter.writeWarningMessage $"patient data: %s{msg}")
                              mapping
                              source
                              today
                      | None -> StubEhrPatient.portAt today)
                     |> Patient.completing today (patientDataResourcesOf provider))
                    // the resources GenCORE estimates a signed version again with when its age changed
                    (patientDataResourcesOf provider)
                    mail
                    // the credential store, seeded per stub login
                    (Session.initialState (
                        StubCredentials.seed System.Security.Cryptography.RandomNumberGenerator.GetBytes
                    ))
            logger = requestLogger
        }
