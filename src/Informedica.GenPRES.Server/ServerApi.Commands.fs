namespace ServerApi


/// Handles a formulary request and returns the formulary, or the messages for invalid patient data.
module FormularyCommand =

    open Informedica.GenPRES.Shared.Types

    /// Returns a short name for the log instead of the whole request.
    let toString (_: Formulary) = "Formulary"


    /// Returns the formulary. Returns the messages for invalid patient data. Without patient data
    /// the formulary is not filtered on a patient.
    let processCmd (env: AppEnv) (form: Formulary) =
        match Patient.patientOption form.PatientData with
        | Ok _ -> env.formulary.getFormulary form
        | Error errs -> async { return Error errs }


/// Handles a parenteralia request through the formulary port.
module ParenteraliaCommand =

    open Informedica.GenPRES.Shared.Types

    let toString (_: Parenteralia) = "Parenteralia"


    let processCmd (env: AppEnv) (par: Parenteralia) = env.formulary.getParenteralia par


/// Handles patient data edited on the panel and answers with the completed patient data.
module PatientDataCommand =

    open Informedica.GenPRES.Shared.Api


    /// Refuses patient data while the server loads, because GenCORE needs the resources to complete
    /// it.
    let gate (cmd: PatientDataCommand) =
        match cmd with
        | PatientDataCommand.ChangePatientData _
        | PatientDataCommand.EditPatientData _ -> Gate.RequiresLoaded


    /// Completes the patient data through GenCORE with the resources. A patient without a Location gets the
    /// default location first. For an edit command, GenCORE applies the edit first. Returns the GenCORE messages
    /// when a value is invalid.
    let processCmd (env: AppEnv) (cmd: PatientDataCommand) =
        async {
            match cmd with
            | PatientDataCommand.ChangePatientData pat ->
                return
                    pat
                    |> Patient.withDefaultLocation env.defaultLocation
                    |> Patient.complete (env.today ()) (env.patientDataResources ())
            | PatientDataCommand.EditPatientData(edit, pat) ->
                return
                    pat
                    |> Patient.withDefaultLocation env.defaultLocation
                    |> Patient.edit (env.today ()) (env.patientDataResources ()) edit
        }


/// Handles the interaction commands: returns the drug names, or the interactions between the given drugs.
module InteractionCommand =

    open Informedica.GenPRES.Shared.Api


    /// Returns which commands need the loaded resources: only the interaction check.
    let gate =
        function
        | InteractionCommand.GetDrugNames -> Gate.Open
        | InteractionCommand.CheckInteractions _ -> Gate.RequiresLoaded


    let processCmd (env: AppEnv) (cmd: InteractionCommand) =
        match cmd with
        | InteractionCommand.GetDrugNames ->
            async {
                let! result = env.interaction.getDrugNames ()
                return result |> Result.map (List.toArray >> InteractionResponse.DrugNamesLoaded)
            }
        | InteractionCommand.CheckInteractions drugs ->
            async {
                let! result = env.interaction.checkInteractions drugs
                return result |> Result.map (List.toArray >> InteractionResponse.InteractionsChecked)
            }


/// Handles a command on an order plan and a totals query, after checking the patient data and parsing the plan.
module OrderPlanCommand =

    open FsToolkit.ErrorHandling
    open Informedica.GenOrder.Lib
    // Opened last, so an unqualified case name refers to the contract case.
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api

    module SharedOrderContext = Informedica.GenPRES.Shared.Models.OrderContext
    module GenOrderPlan = Informedica.GenOrder.Lib.OrderPlan

    /// Reads an order plan on the date today. Returns the messages for an argumentation that is
    /// too long or an invalid plan.
    let parsePlan today (plan: OrderPlan) : Result<Informedica.GenOrder.Lib.Types.OrderPlan, string[]> =
        plan.OrderContexts
        |> OrderContextService.Argumentation.checkAll
        |> Result.bind (fun () ->
            plan
            |> OrderPlanMapper.ofModel
            |> Informedica.GenOrder.Lib.OrderPlan.Dto.fromDto today
            |> Result.mapError (List.map OrderContextMapper.words >> List.toArray)
        )


    /// Maps the norms to the norms of GenORDER.
    let toNorms norms =
        norms |> Array.map (OrderContextMapper.norm >> Totals.Dto.normFromDto)


    /// Returns the norms when no bound is negative and no minimum lies above its maximum; otherwise the message
    /// that refuses them.
    let validNorms norms =
        if norms |> toNorms |> Array.forall Totals.isValidNorm then
            Ok norms
        else
            Error [| "A norm has a negative bound or a minimum above its maximum" |]


    /// Reads the order contexts. Returns the messages of the first invalid one.
    let parseContexts today (contexts: OrderContext[]) : Result<PlanContext[], string[]> =
        contexts |> Array.traverseResultM (OrderContextService.parse today)


    let private both a b =
        match a, b with
        | Ok a, Ok b -> Ok(a, b)
        | Error e, _
        | _, Error e -> Error e


    /// Runs the port function on a parsed value and maps the result. Returns the parse error.
    let private answerWith map parsed run =
        match parsed with
        | Error e -> async { return Error e }
        | Ok v ->
            async {
                let! result = run v
                return result |> Result.map map
            }


    /// Runs the port function on a parsed value and maps the returned plan to the contract.
    let private answer (env: AppEnv) parsed run = answerWith (OrderPlanMapper.ofDomain env.demo) parsed run


    /// Runs the port function on the plan when every patient of the plan passes the check.
    let overPlan (env: AppEnv) run (plan: OrderPlan) =
        Patient.overAll (Patient.ofPlan plan) (fun () -> answer env (parsePlan (env.today ()) plan) run)


    /// Recalculates the totals of the plan.
    let recalculate (env: AppEnv) (plan: OrderPlan) = plan |> overPlan env env.orderPlan.recalculate


    /// Adds the order contexts to the plan one after the other with add, each with its linked orders. Returns the
    /// first refusal, so that none of the contexts enters the plan.
    let addEach add plan contexts =
        contexts
        |> Array.fold
            (fun added (ctx, linked) ->
                async {
                    match! added with
                    | Ok plan -> return! add plan ctx linked
                    | Error errs -> return Error errs
                }
            )
            (async { return Ok plan })


    /// Evaluates an order view command on the plan context with the id, for the patient data of that context, and
    /// maps the plan to the contract. Returns the refusal of the rules as the refusal case, and the messages of
    /// invalid patient data, an invalid plan or a failed evaluation.
    let evaluateContext (env: AppEnv) today plan contextId ctxCmd (ctx: OrderContext) =
        async {
            match! Patient.overAll (Patient.ofPlan plan @ [ ctx.PatientData ]) (fun () -> async { return Ok() }) with
            | Error errs -> return Error(OrderPlanFailure.Failed errs)
            | Ok() ->
                match both (parsePlan today plan) (OrderContextService.parse today ctx) with
                | Error errs -> return Error(OrderPlanFailure.Failed errs)
                | Ok(p, pc) ->
                    let! result =
                        env.orderPlan.evaluateContext
                            p
                            contextId
                            (OrderContextMapper.Command.toDomain ctx.Category ctxCmd)
                            pc

                    return result |> Result.map (OrderPlanMapper.ofDomain env.demo)
        }


    /// Runs a command on an order plan. Returns the refusal of the rules for an evaluated context, and the messages
    /// of any other failure, such as invalid patient data or an invalid plan.
    let processCmd (env: AppEnv) (cmd: OrderPlanCommand) =
        let today = env.today ()
        let failed run = run |> AsyncResult.mapError OrderPlanFailure.Failed

        match cmd with
        // the server writes the patient and the rows; the client sends the plan as answered
        | OrderPlanCommand.UpdatePatientData(pat, plan) ->
            { plan with PatientData = pat }
            |> overPlan env env.orderPlan.followPatientData
            |> failed
        | OrderPlanCommand.FilterRows(ids, plan) -> recalculate env { plan with Filtered = ids } |> failed
        | OrderPlanCommand.SetNorms(norms, plan) ->
            match norms |> validNorms with
            | Ok norms -> recalculate env { plan with Norms = norms } |> failed
            | Error errs -> async { return Error(OrderPlanFailure.Failed errs) }
        | OrderPlanCommand.EvaluateContext(plan, contextId, ctxCmd, ctx) ->
            match ctxCmd with
            // the argumentation is written by the server on the plan's context, without the domain
            | OrderViewCommand.SetArgumentationProperty text when
                plan.OrderContexts |> Array.exists (fun c -> c.Id = contextId)
                ->
                let ctx = ctx |> SharedOrderContext.Argumentation.write text

                let written (c: OrderContext) =
                    if c.Id = contextId then
                        { c with Argumentation = ctx.Argumentation }
                    else
                        c
                recalculate env { plan with OrderContexts = Array.map written plan.OrderContexts }
                |> failed
            | OrderViewCommand.SetArgumentationProperty _ ->
                async {
                    return
                        Error(
                            OrderPlanFailure.Failed [| OrderPlanMapper.words (OrderPlanError.NoSuchContext contextId) |]
                        )
                }
            | ctxCmd ->
                // a reset clears the argumentation, on the context and on the plan's copy of it, since
                // it puts the order back within the rules
                let plan, ctx =
                    match ctxCmd with
                    | OrderViewCommand.ResetOrderScenario ->
                        let clear (c: OrderContext) =
                            if c.Id = contextId then
                                { c with Argumentation = None }
                            else
                                c

                        { plan with OrderContexts = Array.map clear plan.OrderContexts },
                        { ctx with Argumentation = None }
                    | _ -> plan, ctx

                evaluateContext env today plan contextId ctxCmd ctx
        | OrderPlanCommand.AddOrderContext(plan, ctx, linked) ->
            Patient.overAll
                (Patient.ofPlan plan @ ((ctx :: Array.toList linked) |> List.map _.PatientData))
                (fun () ->
                    answer
                        env
                        (both
                            (parsePlan today plan)
                            (both (OrderContextService.parse today ctx) (parseContexts today linked)))
                        (fun (p, (pc, pcs)) -> env.orderPlan.addOrderContexts p pc pcs)
                )
            |> failed
        | OrderPlanCommand.AddOrderContexts(plan, contexts) ->
            let parseGroup (ctx, linked) =
                both (OrderContextService.parse today ctx) (parseContexts today linked)

            Patient.overAll
                (Patient.ofPlan plan
                 @ (contexts
                    |> Array.toList
                    |> List.collect (fun (ctx, linked) -> ctx :: Array.toList linked)
                    |> List.map _.PatientData))
                (fun () ->
                    answer
                        env
                        (both (parsePlan today plan) (contexts |> Array.traverseResultM parseGroup))
                        (fun (p, pcs) -> pcs |> addEach env.orderPlan.addOrderContexts p)
                )
            |> failed
        | OrderPlanCommand.RemoveOrderContexts(plan, ids) ->
            Patient.overAll
                (Patient.ofPlan plan)
                (fun () -> answer env (parsePlan today plan) (fun p -> env.orderPlan.removeOrderContexts p ids))
            |> failed
        | OrderPlanCommand.Open(pat, contexts, norms) ->
            Patient.overAll
                (pat :: (contexts |> Array.map _.PatientData |> Array.toList))
                (fun () ->
                    answer
                        env
                        (both (Patient.parse today pat) (parseContexts today contexts))
                        (fun (p, pcs) -> env.orderPlan.openWith p pcs (norms |> toNorms))
                )
            |> failed


    /// The totals over the orders of the query and the volume that is left within the volume norm, from the
    /// plan port. The patient of the query and of every context are checked first, as for a plan command.
    let processTotals (env: AppEnv) (query: TotalsQuery) =
        let today = env.today ()

        let toAnswer (pcs, (totals, remaining)) : TotalsAnswer =
            {
                Totals = totals |> Totals.Dto.toDto |> OrderContextMapper.totalsBack
                RemainingVolume = remaining |> Option.map (Totals.Dto.normToDto >> OrderContextMapper.normBack)
                FeedingPercentages =
                    pcs
                    |> GenOrderPlan.feedingPercentagesOver
                    |> Array.map (fun (id, pct) ->
                        {
                            OrderId = id
                            Percentage = pct
                        }
                    )
            }

        Patient.overAll
            (query.PatientData
             :: (query.OrderContexts |> Array.map _.PatientData |> Array.toList))
            (fun () ->
                answerWith
                    toAnswer
                    (both (Patient.parse today query.PatientData) (parseContexts today query.OrderContexts))
                    (fun (pat, pcs) ->
                        env.orderPlan.totals pat pcs (query.Norms |> toNorms)
                        |> AsyncResult.map (fun answer -> pcs, answer)
                    )
            )


/// Handles the admin commands: validates the admin password, issues a one-hour signed token, and requires the token for
/// the log and reload commands.
module AdminCommand =

    open System
    open System.Security.Cryptography
    open System.Text
    open Informedica.GenPRES.Shared.Api
    open Informedica.Utils.Lib.BCL


    let tokenLifetime = TimeSpan.FromHours 1.0


    /// Treats a blank secret as no secret, so an empty password never matches an empty setting.
    let private nonBlank (secret: string option) = secret |> Option.filter String.notEmpty


    /// Compares the password with the secret in constant time. False without a secret.
    /// SECURITY: a length mismatch returns early; that leak is accepted because production
    /// requires at least 16 characters.
    let validatePassword (secret: string option) (password: string) =
        match nonBlank secret with
        | None -> false
        | Some expected ->
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes password, Encoding.UTF8.GetBytes expected)


    /// Returns the signing key for the secret and the server mode, so a demo token never verifies
    /// in production.
    let tokenKey (demo: bool) (secret: string) =
        let mode = if demo then "demo" else "production"
        Encoding.UTF8.GetBytes $"genpres-admin-token:%s{mode}:%s{secret}"


    /// Returns a signed token that expires, in the form base64(expiresAt:nonce).base64(hmac).
    /// Returns an empty string without a secret.
    let generateToken (demo: bool) (secret: string option) (now: DateTimeOffset) =
        match nonBlank secret with
        | None -> ""
        | Some secret ->
            let expiresAt = now.Add(tokenLifetime).ToUnixTimeSeconds()
            let nonce = RandomNumberGenerator.GetBytes 32 |> Convert.ToBase64String
            let payload = Encoding.UTF8.GetBytes $"%d{expiresAt}:%s{nonce}"
            use hmac = new HMACSHA256(tokenKey demo secret)
            let signature = hmac.ComputeHash payload
            $"%s{Convert.ToBase64String payload}.%s{Convert.ToBase64String signature}"


    /// Checks that a token was signed with the secret and the mode, and has not expired.
    let validateToken (demo: bool) (secret: string option) (now: DateTimeOffset) (token: string) =
        match nonBlank secret with
        | None -> false
        | Some secret ->
            if token |> String.isNullOrWhiteSpace then
                false
            else
                match token.Split '.' with
                | [| payload; signature |] ->
                    try
                        let payload = Convert.FromBase64String payload
                        let provided = Convert.FromBase64String signature
                        use hmac = new HMACSHA256(tokenKey demo secret)
                        let expected = hmac.ComputeHash payload

                        CryptographicOperations.FixedTimeEquals(provided, expected)
                        && (
                            match (Encoding.UTF8.GetString payload).Split(':', 2) with
                            | [| expiresAt; _ |] ->
                                match Int64.TryParse expiresAt with
                                | true, expiresAt -> now.ToUnixTimeSeconds() <= expiresAt
                                | false, _ -> false
                            | _ -> false
                        )
                    with _ ->
                        false
                | _ -> false


    /// Runs an admin command. A valid password returns a token; the other commands need the token.
    /// Works before the resources are loaded, so a reload can repair a failed load.
    let processCmd (env: AppEnv) (cmd: AdminCommand) : Async<Result<AdminResponse, string[]>> =
        let admin = env.admin

        let withToken token (run: unit -> Async<Result<AdminResponse, string[]>>) =
            if validateToken admin.demo (admin.secret ()) (admin.now ()) token then
                run ()
            else
                async { return Error [| "Invalid token" |] }

        match cmd with
        | AdminCommand.ValidatePassword password ->
            async {
                let secret = admin.secret ()

                return
                    if validatePassword secret password then
                        Ok(AdminResponse.PasswordValidated(true, generateToken admin.demo secret (admin.now ())))
                    else
                        Ok(AdminResponse.PasswordValidated(false, ""))
            }
        | AdminCommand.ListLogFiles token ->
            withToken
                token
                (fun () ->
                    async {
                        let! files = admin.listLogFiles ()
                        return files |> Result.map AdminResponse.LogFilesListed
                    }
                )
        | AdminCommand.AnalyzeLogFile(token, fileName) ->
            withToken
                token
                (fun () ->
                    async {
                        let! report = admin.analyzeLogFile fileName
                        return report |> Result.map AdminResponse.LogFileAnalyzed
                    }
                )
        | AdminCommand.ReloadResources token ->
            withToken
                token
                (fun () ->
                    async {
                        let! reloaded = admin.reloadResources ()
                        return reloaded |> Result.map (fun () -> AdminResponse.ResourcesReloaded)
                    }
                )


/// Lists the resource files and restores the original files.
module ResourceFileCommand =

    open System
    open System.IO
    open Informedica.GenPRES.Shared.Api
    open ResourceUpload


    /// The calls that list and restore the resource files with the uploads under dir. A call with a token that isAdmin
    /// refuses returns an error. The function loadedRules returns the uploaded workbook at the last load of the
    /// resources. The function logRestored gets the kind of each file that is restored.
    let api dir isDemo isAdmin localTime loadedRules logRestored : IResourceFileApi =
        let withToken token run =
            async {
                if not (isAdmin token) then
                    return Error [| "Invalid token" |]
                else
                    try
                        return Ok(run ())
                    with
                    | :? IOException
                    | :? UnauthorizedAccessException as e -> return Error [| e.Message |]
            }

        {
            listResourceFiles =
                fun token ->
                    withToken
                        token
                        (fun () ->
                            loadedRules ()
                            |> listIn dir isDemo (originalOf File.Exists isDemo)
                            |> Array.map (ResourceFileMapper.toShared localTime)
                        )
            restoreResourceFile =
                fun (token, kind) ->
                    withToken
                        token
                        (fun () ->
                            let kind = kind |> ResourceFileMapper.fromSharedKind
                            kind |> restoreIn dir isDemo
                            kind |> logRestored
                        )
        }


/// Handles a command on an order context: checks the patient data, reads the order context and runs the mapped GenORDER
/// command. Also answers a totals query of an order context with the totals over every scenario, checked against the
/// norms of the query.
module OrderContextCommand =

    open Informedica.GenOrder.Lib
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api

    module SharedOrderContext = Informedica.GenPRES.Shared.Models.OrderContext
    module GenOrderContext = Informedica.GenOrder.Lib.OrderContext

    /// Checks the patient data, reads the order context and runs the domain command on it.
    /// Without a command, returns the order context as read. Returns the messages for invalid
    /// patient data or an invalid order context.
    let evaluated (env: AppEnv) (viewCmd: OrderViewCommand) (ctx: OrderContext) domainCmd =
        Patient.over
            ctx.PatientData
            (fun () ->
                match ctx |> OrderContextService.parse (env.today ()), domainCmd with
                | Error errs, _ -> async { return Error errs }
                | Ok pc, None ->
                    async { return Ok(Evaluated pc) |> Result.map (OrderContextService.toResponse env.demo [||]) }
                | Ok pc, Some cmd ->
                    async {
                        let! answer = env.orderContext.evaluate cmd pc

                        match answer with
                        | Ok(Evaluated e) when viewCmd |> OrderViewCommand.offersLinked ->
                            let! offers = env.orderContext.linkedOrders e

                            // An error in the linked orders gives no linked orders, not an error.
                            return
                                Evaluated e
                                |> OrderContextService.toResponse env.demo (offers |> Result.defaultValue [||])
                                |> Ok
                        | _ -> return answer |> Result.map (OrderContextService.toResponse env.demo [||])
                    }
            )


    /// Calculates the dose quantity of the order of the context that brings the volume of that order and of the
    /// orders of the other contexts within the volume norm, with the side on which the nearest value is taken.
    /// Returns None when the dose needs no correction or cannot be corrected, and the messages for invalid patient
    /// data in any of the contexts, an invalid context or a norm that is not valid.
    let volumeCorrection (env: AppEnv) (ctx: OrderContext) (others: OrderContext[]) norms =
        let today = env.today ()

        Patient.overAll
            (ctx.PatientData :: (others |> Array.map _.PatientData |> Array.toList))
            (fun () ->
                match
                    ctx |> OrderContextService.parse today,
                    others |> OrderPlanCommand.parseContexts today,
                    norms |> OrderPlanCommand.validNorms
                with
                | Ok pc, Ok others, Ok norms ->
                    env.orderContext.volumeCorrection pc others (norms |> OrderPlanCommand.toNorms)
                | Error errs, _, _
                | _, Error errs, _
                | _, _, Error errs -> async { return Error errs }
            )


    /// Maps the command to GenORDER and runs it. The server writes the argumentation itself.
    /// A reset clears the argumentation, because the order is back within the rules. For a dose quantity to the
    /// volume norm the server calculates the dose first and sets the dose quantity to the nearest value; without a
    /// dose the order context is returned as read.
    let processViewCmd (env: AppEnv) (cmd: OrderViewCommand, ctx: OrderContext) =
        let toDomain = OrderContextMapper.Command.toDomain ctx.Category

        match cmd with
        | OrderViewCommand.SetArgumentationProperty text ->
            let ctx = ctx |> SharedOrderContext.Argumentation.write text
            evaluated env cmd ctx None
        | OrderViewCommand.ResetOrderScenario ->
            evaluated env cmd { ctx with Argumentation = None } (Some(toDomain cmd))
        | OrderViewCommand.SetOrderableDoseQuantityToVolumeNorm(others, norms) ->
            async {
                match! volumeCorrection env ctx others norms with
                | Error errs -> return Error errs
                | Ok dose ->
                    return!
                        dose
                        |> Option.map (fun (target, side) ->
                            fun pc -> GenOrderContext.SetOrderableDoseQuantityNearestProperty(pc, target, side)
                        )
                        |> evaluated env cmd ctx
            }
        | cmd -> evaluated env cmd ctx (Some(toDomain cmd))


    /// Runs a command on an order context.
    let processCmd (env: AppEnv) (OrderContextCommand.Command(cmd, ctx)) = processViewCmd env (cmd, ctx)


    /// The totals of the order context of the query, from the order context port. The patient of the context and
    /// the norms are checked first. Returns the messages for an invalid patient, an invalid context or a norm
    /// that is not valid.
    let processTotals (env: AppEnv) (query: ContextTotalsQuery) =
        Patient.over
            query.OrderContext.PatientData
            (fun () ->
                match
                    query.OrderContext |> OrderContextService.parse (env.today ()),
                    query.Norms |> OrderPlanCommand.validNorms
                with
                | Error errs, _
                | _, Error errs -> async { return Error errs }
                | Ok pc, Ok norms ->
                    async {
                        let! answer = env.orderContext.totals pc (norms |> OrderPlanCommand.toNorms)

                        return answer |> Result.map (Totals.Dto.toDto >> OrderContextMapper.totalsBack)
                    }
            )


/// Maps the standard orders of a list to the rows of the list, and a rule that gives no rows to a warning.
module StandardOrderCommand =

    open Logging
    open Informedica.Logging.Lib
    open Informedica.GenPRES.Shared.Types

    module GenOrder = Informedica.GenOrder.Lib.Types
    module PlanContext = Informedica.GenOrder.Lib.PlanContext
    module Intervention = Informedica.GenPRES.Shared.Models.Intervention


    /// Returns the warning that a rule of the list gives no rows, with the name of the list, the indication, the
    /// generic and the reason.
    let warning list standardOrderWarning =
        let text ind gen reason =
            ServerLogging.Warning $"%s{list}: %s{ind}, %s{gen} gives no rows: %s{reason}"

        match standardOrderWarning with
        | GenOrder.StandardOrderWarning.NoScenarios(ind, gen) -> text ind gen "no scenarios and no open choice"
        | GenOrder.StandardOrderWarning.TooManyChoices(ind, gen) -> text ind gen "no scenarios after four choices"
        | GenOrder.StandardOrderWarning.Refused(ind, gen, refusal) -> text ind gen $"refused, %A{refusal}"
        | GenOrder.StandardOrderWarning.Failed(ind, gen, messages) -> text ind gen messages


    /// Maps a standard order to a row of its list, with the order context of the standard order. The texts go in
    /// the text fields the list shows.
    let toIntervention demo (so: GenOrder.StandardOrder) =
        let texts =
            match so.Texts with
            | GenOrder.StandardOrderTexts.Bolus t ->
                { Intervention.emptyIntervention with
                    SubstanceDoseText = t.SubstanceDose
                    InterventionDoseText = t.Preparation
                    Text = t.Advice
                }
            | GenOrder.StandardOrderTexts.Infusion t ->
                { Intervention.emptyIntervention with
                    QuantityUnit = t.Quantity
                    Solution = t.Solution
                    SubstanceDoseText = t.Dose
                    Text = t.Advice
                }

        { texts with
            Category = so.Category
            Name = so.Generic
            OrderContext =
                so.Context
                |> PlanContext.create "" GenOrder.OrderCategory.Medication
                |> OrderContextService.toModel demo
                |> Some
        }


    /// Logs a warning for each rule of the list that gives no rows, and returns a row for each standard order.
    let toRows (env: AppEnv) list (orders, warnings) =
        warnings |> Array.iter (warning list >> Logging.logWarning env.logger)
        orders |> Array.map (toIntervention env.demo)


/// Handles a request for the rows of the emergency list: the calculated interventions followed by the medication rows.
module EmergencyListCommand =

    open Informedica.Utils.Lib.BCL
    open Informedica.GenPRES.Shared.Types

    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData
    module Emergency = Informedica.GenCore.Lib.Calculations.Emergency
    module Intervention = Informedica.GenPRES.Shared.Models.Intervention


    /// Returns the formula of a calculated intervention as the Dutch text of the emergency list.
    let formulaText formula =
        match formula with
        | Emergency.Formula.TubeSizeByWeight -> "< 1 kg: 2.5, 1-3 kg: 3.0"
        | Emergency.Formula.OralTubeLengthByWeight -> "6.632 + 1.822 x ln(kg)"
        | Emergency.Formula.NasalTubeLengthByWeight -> "(45 + 1.15 x √ (gram)) / 10"
        | Emergency.Formula.UmbilicalLineSizeByWeight -> "< 1.5 kg: 3,5 anders 5 "
        | Emergency.Formula.UmbilicalArteryLineLengthUnder1500Gram -> "kg x 4 + 7"
        | Emergency.Formula.UmbilicalArteryLineLengthFrom1500Gram -> "kg x 2.5 + 9.7"
        | Emergency.Formula.UmbilicalVeinLineLengthByWeight -> "kg x 1.5 + 5.5"
        | Emergency.Formula.CuffedTubeSizeByAge -> "3,5 + leeftijd / 4"
        | Emergency.Formula.UncuffedTubeSizeByAge -> "4 + leeftijd / 4"
        | Emergency.Formula.OralTubeLengthByAge -> "12 + leeftijd / 2"
        | Emergency.Formula.NasalTubeLengthByAge -> "15 + leeftijd / 2"
        | Emergency.Formula.DefibrillationByWeight -> "4 joule/kg"
        | Emergency.Formula.CardioversionByWeight -> "2 joule/kg"


    /// Maps a calculated intervention to a row of the emergency list, with the Dutch name, the value as text and
    /// the formula as the advice. A tube size from the age shows with the sizes 0.5 mm below and above it.
    let ofCalculation (calc: Emergency.Calculation) =
        let toStr = Decimal.toStringNumberNLWithoutTrailingZeros
        let withUnit unit value = $"%s{toStr value} %s{unit}"

        let withNeighbours value =
            $"%s{toStr (value - 0.5m)} - %s{toStr value} - %s{toStr (value + 0.5m)}"

        let name, value, text =
            match calc.Intervention with
            | Emergency.Intervention.TubeSize v -> "tube maat", decimal v, toStr
            | Emergency.Intervention.CuffedTubeSize v -> "tube (met cuff) maat", decimal v, withNeighbours
            | Emergency.Intervention.UncuffedTubeSize v -> "tube (zonder cuff) maat", decimal v, withNeighbours
            | Emergency.Intervention.OralTubeLength v -> "tube lengte oraal", decimal v, withUnit "cm"
            | Emergency.Intervention.NasalTubeLength v -> "tube lengte nasaal", decimal v, withUnit "cm"
            | Emergency.Intervention.UmbilicalLineSize v -> "navel lijn maat", decimal v, withUnit "French"
            | Emergency.Intervention.UmbilicalArteryLineLength v ->
                "navel arterie lijn lengte", decimal v, withUnit "cm"
            | Emergency.Intervention.UmbilicalVeinLineLength v -> "navel vene lijn lengte", decimal v, withUnit "cm"
            | Emergency.Intervention.Defibrillation v -> "defibrillatie", decimal v, withUnit "joule"
            | Emergency.Intervention.Cardioversion v -> "cardioversie", decimal v, withUnit "joule"

        { Intervention.emptyIntervention with
            Category = "reanimatie"
            Name = name
            InterventionDose = value |> float |> Some
            SubstanceDoseText = text value
            Text = calc.Formula |> formulaText
        }


    /// Returns a short name for the log instead of the whole request.
    let toString (_: PatientData) = "EmergencyList"


    /// Returns the rows of the emergency list for the patient, the calculated interventions before the medication
    /// rows, and logs a warning for each rule that gives no rows. Returns the messages when the patient data are
    /// invalid.
    let processCmd (env: AppEnv) (pat: PatientData) =
        async {
            match pat |> Patient.toCore (env.today ()) with
            | Error errs -> return Error errs
            | Ok core ->
                let rows = core |> env.emergencyList |> StandardOrderCommand.toRows env "EmergencyList"
                let calculated = core |> CorePatientData.emergencyInterventions |> List.map ofCalculation

                return rows |> Array.append (calculated |> List.toArray) |> Ok
        }


/// Handles a request for the rows of the continuous medication list.
module ContinuousListCommand =

    open Informedica.GenPRES.Shared.Types


    /// Returns a short name for the log instead of the whole request.
    let toString (_: PatientData) = "ContinuousList"


    /// Returns the rows of the continuous medication list for the patient, and logs a warning for each rule that
    /// gives no rows. Returns the messages when the patient data are invalid.
    let processCmd (env: AppEnv) (pat: PatientData) =
        async {
            match pat |> Patient.toCore (env.today ()) with
            | Error errs -> return Error errs
            | Ok core ->
                return
                    core
                    |> env.standardInfusions
                    |> StandardOrderCommand.toRows env "ContinuousList"
                    |> Ok
        }


/// Handles a launch from another system and the callback from the identity provider. A launch writes the session
/// cookie, or the launch state cookie when the launch must first go to the identity provider; the callback reads that
/// cookie back. The callback writes the session cookie, or, when the user must still set a PIN, closes the previous
/// session of the browser, deletes its session cookie and writes the enrolment cookie.
module LaunchCommand =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api


    /// Presents a launch and writes the session id only to the cookie. A server exception is
    /// not caught, so the client gets a 500 and retries.
    let processCmd (env: AppEnv) (cookie: SessionCookie) (stateCookie: LaunchStateCookie) (cmd: LaunchCommand) =
        async {
            match cmd with
            | LaunchCommand.PresentLaunch(launch, key) ->
                match! env.session.present (launch, key) with
                | LaunchResult.Opened(id, opened) ->
                    cookie.write id
                    return
                        LaunchOutcome.Opened(
                            SessionMapper.toOpened env.demo (env.patientDataResources ()) env.session.patientData opened
                        )
                | LaunchResult.RedirectTo(url, state) ->
                    stateCookie.write state
                    return LaunchOutcome.RedirectTo url
                | LaunchResult.Refused refusal -> return LaunchOutcome.Refused refusal
                // A retried launch that waits for a PIN: the next GetSession returns the enrolment.
                | LaunchResult.Enrolling _ -> return LaunchOutcome.RedirectTo Session.openedUrl
        }


    /// Handles the return from the identity provider and returns the redirect. Writes the session
    /// cookie when a session opens, or the enrolment cookie when a PIN is needed.
    let processCallback
        (env: AppEnv)
        (cookie: SessionCookie)
        (stateCookie: LaunchStateCookie)
        (enrolment: EnrolmentCookie)
        (cb: Callback)
        =
        async {
            match! env.session.callback { cb with StateCookie = stateCookie.read cb.State } with
            | CallbackResult.Opened(id, redirect) ->
                cookie.write id
                return redirect
            | CallbackResult.Enrolling(attempt, redirect, until) ->
                // Closes the previous session of this browser; its cookie would hide the enrolment.
                match cookie.read () with
                | Some id -> do! env.session.close id
                | None -> ()

                cookie.delete ()
                enrolment.write attempt until
                return redirect
            | CallbackResult.Refused(_, redirect)
            | CallbackResult.Superseded redirect -> return redirect
        }


/// Handles the session commands for the session and enrolment cookies: get the session, supply a PIN, open a version,
/// refresh and close the session.
module SessionCommand =

    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api


    /// Runs a session command for the session and enrolment cookies. GetSession returns the
    /// session, or else the enrolment, and deletes the cookie of an enrolment that no longer
    /// exists. SupplyPin uses only the enrolment in the cookie. CloseSession deletes both cookies,
    /// also when the close fails, unless another tab owns the session. A failed close is rethrown
    /// after the delete.
    let processCmd (env: AppEnv) (cookie: SessionCookie) (enrolment: EnrolmentCookie) (cmd: SessionCommand) =
        // The resources are read only when an opened session is mapped, so a close does not wait for them.
        let toOpened opened =
            SessionMapper.toOpened env.demo (env.patientDataResources ()) env.session.patientData opened

        let reopened answer =
            match answer with
            | OnOwnToken.Done opened -> SessionResponse.SessionResp(opened |> Option.map toOpened)
            | OnOwnToken.InactiveTab -> SessionResponse.InactiveTab

        async {
            match cmd with
            | SessionCommand.GetSession ->
                let! bySession =
                    async {
                        match cookie.read () with
                        | None -> return None
                        | Some id ->
                            match! env.session.find id with
                            | SessionLookup.Found opened ->
                                return Some(SessionResponse.SessionResp(Some(toOpened opened)))
                            | SessionLookup.NotFound -> return None
                            | SessionLookup.Ended ending -> return Some(SessionResponse.SessionEnded ending)
                    }

                match bySession, enrolment.read () with
                | Some response, _ -> return response
                | None, None -> return SessionResponse.SessionResp None
                | None, Some attempt ->
                    match! env.session.findEnrolment attempt with
                    | Some pending -> return SessionResponse.EnrolmentPending pending
                    | None ->
                        enrolment.delete ()
                        return SessionResponse.SessionResp None
            | SessionCommand.SupplyPin(code, pin) ->
                match enrolment.read () with
                | None -> return SessionResponse.PinRefused PinRefusal.AttemptExpired
                | Some attempt ->
                    match! env.session.supplyPin attempt code pin with
                    | SupplyPinResult.Opened(id, opened) ->
                        enrolment.delete ()
                        cookie.write id
                        return SessionResponse.SessionResp(Some(toOpened opened))
                    | SupplyPinResult.Refused(PinRefusal.CodeVoid as refusal)
                    | SupplyPinResult.Refused(PinRefusal.AttemptExpired as refusal)
                    | SupplyPinResult.Refused(PinRefusal.WrongActivePatient as refusal) ->
                        enrolment.delete ()
                        return SessionResponse.PinRefused refusal
                    | SupplyPinResult.Refused refusal -> return SessionResponse.PinRefused refusal
            // Opens a version in the session of the cookie.
            | SessionCommand.OpenVersion(id, token) ->
                match cookie.read () with
                | None -> return SessionResponse.SessionResp None
                | Some sid ->
                    let! answer = env.session.openVersion sid id token
                    return reopened answer
            // Reads the EHR again and reopens the current version in the session of the cookie.
            | SessionCommand.Refresh token ->
                match cookie.read () with
                | None -> return SessionResponse.SessionResp None
                | Some sid ->
                    let! answer = env.session.refresh sid token
                    return reopened answer
            // Tells an old tab that another tab has the session; changes nothing.
            | SessionCommand.CheckToken token ->
                match cookie.read () with
                | None -> return SessionResponse.TokenCurrent
                | Some sid ->
                    match! env.session.checkTab sid token with
                    | OnOwnToken.InactiveTab -> return SessionResponse.InactiveTab
                    | OnOwnToken.Done() -> return SessionResponse.TokenCurrent
            | SessionCommand.CloseSession token ->
                let clear () =
                    cookie.delete ()
                    enrolment.delete ()

                let! closed =
                    match cookie.read () with
                    | Some id -> env.session.closeTab id token
                    | None -> async { return OnOwnToken.Done() }
                    |> Async.Catch

                match closed with
                // Another tab owns the session.
                | Choice1Of2 OnOwnToken.InactiveTab -> return SessionResponse.InactiveTab
                | Choice1Of2(OnOwnToken.Done()) ->
                    try
                        match enrolment.read () with
                        | Some attempt -> do! env.session.dropEnrolment attempt
                        | None -> ()
                    finally
                        clear ()

                    return SessionResponse.SessionClosed
                | Choice2Of2 ex ->
                    clear ()
                    return raise ex
        }


/// Handles the signing of an order plan, the challenge request and the submission, for the session in the cookie.
module SigningCommand =

    open Informedica.GenOrder.Lib
    // Opened last, so an unqualified case name refers to the contract case.
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api

    /// Maps a signing outcome to the response. The patient data gets the options of the resources.
    let toResponse (demo: bool) resources (outcome: SigningOutcome) =
        match outcome with
        | SigningOutcome.ChallengeIssued(nonce, moved) -> SigningResponse.ChallengeIssued(nonce, moved)
        | SigningOutcome.DataNotice(token, data) ->
            SigningResponse.DataNotice
                {
                    PatientData =
                        data
                        |> Option.map (ServerApi.Patient.ofPatientData >> ServerApi.Patient.withOptions resources)
                    Token = token
                }
        | SigningOutcome.Submitted(version, whom, token, patient) ->
            SigningResponse.Submitted(
                version |> SessionMapper.toSigned demo whom,
                token,
                patient
                |> ServerApi.Patient.ofPatientData
                |> ServerApi.Patient.withOptions resources
            )
        | SigningOutcome.Refused refusal -> SigningResponse.Refused refusal


    /// Runs a signing command for the session in the cookie. Refuses it without a session,
    /// with invalid patient data or with an invalid plan. The plan is not changed, because the
    /// challenge is a digest of it.
    let processCmd (env: AppEnv) (cookie: SessionCookie) (cmd: SigningCommand) =
        async {
            match cookie.read () with
            | None -> return SigningResponse.Refused SigningRefusal.NoSession
            | Some id ->
                let plan =
                    match cmd with
                    | SigningCommand.RequestSignChallenge(plan, _, _) -> plan
                    | SigningCommand.Submit submission -> submission.Plan

                if
                    ServerApi.Patient.ofPlan plan
                    |> List.exists (ServerApi.Patient.patient >> _.IsError)
                then
                    return SigningResponse.Refused SigningRefusal.NoPatient
                else
                    match plan |> OrderPlanCommand.parsePlan (env.today ()) with
                    | Error _ -> return SigningResponse.Refused SigningRefusal.PlanUnreadable
                    | Ok parsed ->
                        match cmd with
                        | SigningCommand.RequestSignChallenge(_, opened, notice) ->
                            let! outcome = env.session.challenge id (parsed, opened, notice)
                            return toResponse env.demo (env.patientDataResources ()) outcome
                        | SigningCommand.Submit submission ->
                            let! outcome =
                                env.session.submit
                                    id
                                    {
                                        Plan = parsed
                                        Opened = submission.Opened
                                        Challenge = submission.Challenge
                                        Pin = submission.Pin
                                        IdemKey = submission.IdemKey
                                    }

                            return toResponse env.demo (env.patientDataResources ()) outcome
        }


/// Handles the preview and the send of the pharmacy documents of the signed version that the session in the cookie
/// shows.
module PharmacyCommand =

    open System.Threading
    open FsToolkit.ErrorHandling
    open Logging
    open Informedica.Utils.Lib
    open Informedica.Logging.Lib
    open Informedica.GenOrder.Lib.Types
    // Opened last, so an unqualified case name refers to the contract case.
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Api


    /// Maps a set of the contract to the document set of the port.
    let toDocumentSet set =
        match set with
        | PharmacySet.Nicu -> PharmacyDocumentSet.Nicu
        | PharmacySet.Picu -> PharmacyDocumentSet.Picu


    /// Maps a document set of the port to the set of the contract.
    let ofDocumentSet set =
        match set with
        | PharmacyDocumentSet.Nicu -> PharmacySet.Nicu
        | PharmacyDocumentSet.Picu -> PharmacySet.Picu


    /// Maps recorded sends to the contract.
    let toRecords sends =
        sends
        |> List.map (fun (send: PharmacySend) ->
            {
                Set = send.DocumentSet |> ofDocumentSet
                SentBy = send.SentBy.DisplayName
                SentAt = send.SentAt
            }
        )
        |> List.toArray


    /// Maps a value that a document prints to the contract.
    let toValue value =
        match value with
        | DocumentValue.Component -> PharmacyValue.Component
        | DocumentValue.Substance -> PharmacyValue.Substance
        | DocumentValue.Volume -> PharmacyValue.Volume
        | DocumentValue.Rate -> PharmacyValue.Rate
        | DocumentValue.VolumePerDay -> PharmacyValue.VolumePerDay
        | DocumentValue.ProductVolume -> PharmacyValue.ProductVolume
        | DocumentValue.ComponentVolume -> PharmacyValue.ComponentVolume
        | DocumentValue.SubstanceQuantity -> PharmacyValue.SubstanceQuantity
        | DocumentValue.ProductConcentration -> PharmacyValue.ProductConcentration
        | DocumentValue.Dose -> PharmacyValue.Dose


    /// Maps the reason why a document cannot be made to the refusal.
    let toRefusal error =
        match error with
        | PharmacyDocumentError.NoOrders _ -> PharmacyRefusal.NoOrders
        | PharmacyDocumentError.IncompleteOrders generics -> PharmacyRefusal.IncompleteOrders generics
        | PharmacyDocumentError.MissingValue(generic, value) -> PharmacyRefusal.MissingValue(generic, value |> toValue)
        | PharmacyDocumentError.NoWeight -> PharmacyRefusal.NoWeight


    /// Returns the user, the patient identity, the bed and the signed version of the session in the cookie. The bed is
    /// the bed of the latest EHR reading of the session, an empty string without a reading or without a bed. Refused
    /// when the token is not the token of the session, when the session does not show the version with the id, or when
    /// the version has no patient identity.
    let shownVersion (env: AppEnv) (cookie: SessionCookie) opened id =
        async {
            match cookie.read () with
            | None -> return Error PharmacyRefusal.NoSignedVersion
            | Some sid ->
                match! env.session.find sid with
                | SessionLookup.Found session when session.OpenedToken <> opened ->
                    return Error PharmacyRefusal.InactiveTab
                | SessionLookup.Found {
                                          User = Some user
                                          EhrPatient = ehr
                                          Head = Some(StoredVersion.Readable(version, identity))
                                      } ->
                    return
                        if version.Id <> id then
                            Error PharmacyRefusal.NotTheShownVersion
                        else
                            let bed = ehr |> Option.bind _.Bed |> Option.defaultValue ""

                            identity
                            |> Option.map (fun identity -> user, identity, bed, version)
                            |> Result.requireSome PharmacyRefusal.NoPatientIdentity
                | _ -> return Error PharmacyRefusal.NoSignedVersion
        }


    /// Records that the user sent the document set of the version. When the send cannot be recorded, a warning is
    /// logged.
    let recordSend (env: AppEnv) (user: UserContext) set versionId =
        async {
            try
                do!
                    env.pharmacySends.record
                        {
                            VersionId = versionId
                            DocumentSet = set
                            SentBy =
                                {
                                    UserId = user.UserId
                                    DisplayName = user.DisplayName
                                }
                            SentAt = env.utcNow ()
                        }
            with e ->
                ServerLogging.Warning
                    $"the send of version %s{versionId} to the pharmacy was not recorded: %s{e.Message}"
                |> Logging.logWarning env.logger
        }


    /// Returns the lock for the sends of a version and a document set. Equal arguments get the same lock.
    let sendLock = Memoization.memoize (fun (_: string * PharmacyDocumentSet) -> new SemaphoreSlim(1, 1))


    /// Runs a send of the document set of the version after the running send of the same set and version has ended.
    /// Sends on another server that uses the same database are not waited for.
    let oneAtATime versionId set send =
        async {
            let gate = sendLock (versionId, set)
            let! ct = Async.CancellationToken
            do! gate.WaitAsync ct |> Async.AwaitTask

            try
                return! send
            finally
                gate.Release() |> ignore
        }


    /// Runs a pharmacy command for the session in the cookie. A preview returns the documents and the earlier sends of
    /// the version. A send that the pharmacy accepts is recorded; the answer is Sent, also when it cannot be recorded.
    /// Raises an exception when the earlier sends cannot be read; nothing is sent then.
    let processCmd (env: AppEnv) cookie cmd =
        asyncResult {
            do! env.requireLoaded () |> Result.requireNone PharmacyRefusal.NotLoaded

            let versionId, set, opened =
                match cmd with
                | PharmacyCommand.Preview(id, set, opened)
                | PharmacyCommand.Send(id, set, _, opened) -> id, set |> toDocumentSet, opened

            let! user, identity, bed, version = versionId |> shownVersion env cookie opened

            let rules = version.Plan.PatientData |> env.solutionRules
            let printedAt = env.utcNow () |> env.localTime
            // The documents print the signing time in the hospital time zone, like the print time.
            let printed = { version with SignedAt = version.SignedAt |> env.localTime }

            match cmd with
            | PharmacyCommand.Preview _ ->
                let! files =
                    printed
                    |> PharmacySending.filesOf env.productLabel rules printedAt identity bed set
                    |> Result.mapError toRefusal

                let pdfs =
                    files
                    |> List.map (fun file ->
                        {
                            PharmacyPdf.FileName = file.FileName
                            Content = file.Content
                        }
                    )
                    |> List.toArray

                let! sends = env.pharmacySends.sendsOf versionId
                return PharmacyResponse.Preview(pdfs, sends |> toRecords)
            | PharmacyCommand.Send(confirmed = confirmed) ->
                do!
                    asyncResult {
                        let! sends = env.pharmacySends.sendsOf versionId
                        let earlier = sends |> List.filter (_.DocumentSet >> (=) set)

                        do!
                            (confirmed || earlier |> List.isEmpty)
                            |> Result.requireTrue (earlier |> toRecords |> PharmacyRefusal.AlreadySent)

                        do!
                            printed
                            |> PharmacySending.send env.pharmacy env.productLabel rules printedAt identity bed set
                            |> AsyncResult.mapError (fun error ->
                                match error with
                                | PharmacySending.SendError.NotCreated error -> error |> toRefusal
                                | PharmacySending.SendError.NotSent reason -> PharmacyRefusal.NotSent reason
                            )

                        do! versionId |> recordSend env user set
                    }
                    // A second send that arrives during the first must find the first in the earlier sends.
                    |> oneAtATime versionId set

                return PharmacyResponse.Sent
        }
        |> AsyncResult.foldResult id PharmacyResponse.Refused
