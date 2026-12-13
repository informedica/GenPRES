namespace Informedica.GenOrder.Lib

// The plan context, the nutrition rule sets and the order plan, with their Dtos. This file compiles after
// OrderContext.fs because a plan context holds an order context.

open System
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open FsToolkit.ErrorHandling


/// Creates a plan context, an order context with an id, a category, totals and a link, and evaluates a command on the
/// plan context.
module PlanContext =

    /// Creates a plan context from an id, a category and an order context, with empty totals and no link.
    let create id category (ctx: OrderContext) : PlanContext =
        {
            Id = id
            Category = category
            Context = ctx
            Totals = Totals.empty
            LinkedTo = None
        }


    /// Sets the patient data of the order context of a plan context.
    let withPatientData patientData (pc: PlanContext) =
        { pc with Context = { pc.Context with PatientData = patientData } }


    /// Returns the nutrition category of a plan context, or None for a medication.
    let nutritionCategory (pc: PlanContext) =
        match pc.Category with
        | OrderCategory.Nutrition category -> Some category
        | OrderCategory.Medication -> None


    /// Returns the order scenario that the context contributes to the plan, when it has exactly one scenario.
    let contribution (pc: PlanContext) = pc.Context |> OrderContext.contribution


    /// Returns the generic of the order of the context, else the generic picked in the filter, else an
    /// empty string.
    let generic (pc: PlanContext) =
        pc
        |> contribution
        |> Option.map _.Name
        |> Option.orElse pc.Context.Filter.Generic
        |> Option.defaultValue ""


    /// Applies a filter pick, a scenario pick or a seed to the context as sent, before the context is
    /// reconciled with the rules, because a pick reads an index in the lists as sent. Returns the existing
    /// command to evaluate with the changed plan context, or an error when the index is out of range.
    /// Any other command is returned unchanged.
    let resolveChange (cmd: OrderContext -> OrderContext.Command) (pc: PlanContext) =
        match pc.Context |> cmd |> OrderContext.resolveChange with
        | Some(Ok(changed, asCommand)) -> Ok(asCommand, { pc with Context = changed })
        | Some(Error e) -> Error [ ErrorMsg(MessageContent.create MessageKind.InvalidChange [] e, None) ]
        | None -> Ok(cmd, pc)


    /// Evaluates the plan context against the rules and returns the outcome. An update of the order context
    /// looks the rules up again, and a reload does so after reloading the resources. A pick that the rules no
    /// longer offer for the patient gives a refusal with the context as sent, so the pick is not lost without
    /// notice. A refusal of the lookup, except one for a missing diluent, has each pick list narrowed by the
    /// other picks. After a successful lookup, restore sets the component quantities of the sent context
    /// again. Any other command runs on the reconciled context. The totals are calculated after the
    /// evaluation, except for the refusal of a pick that the rules no longer offer. Each total is checked against
    /// the norm in norms with the name of its Totals row, or else against the standard norm of the row. The id,
    /// the category and the link do not change. Returns an error when the evaluation fails.
    let evaluateSent
        (start: System.DateTime)
        logger
        (provider: Resources.IResourceProvider)
        (totalsData: unit -> Types.Data.TotalsData[])
        norms
        restore
        (cmd: OrderContext -> OrderContext.Command)
        (pc: PlanContext)
        : Result<Outcome<PlanContext>, Message list>
        =
        let sent = pc.Context

        let recorded answer =
            let ctx = answer |> OrderContext.Command.get

            { pc with
                Context = ctx
                Totals =
                    ctx
                    |> OrderContext.contextTotals
                        (provider.GetRouteMappings())
                        (provider.GetFormRoutes())
                        (totalsData ())
                        norms
            }

        // A refusal for a missing diluent keeps the pick lists of the lookup.
        let offerListsOfOtherPicks outcome =
            match outcome with
            | Refused(answer, refusal) when refusal <> Refusal.NoDiluent ->
                let ctx =
                    answer
                    |> OrderContext.Command.get
                    |> OrderContext.withListsOfOtherPicks logger provider
                Refused(OrderContext.UpdateOrderContext ctx, refusal)
            | _ -> outcome

        let lookUp () =
            let reconciled = sent |> OrderContext.reconcile logger provider

            if Filter.dropped sent.Filter reconciled.Filter then
                let ctx = sent |> OrderContext.withListsOfOtherPicks logger provider
                Refused({ pc with Context = ctx }, OrderContext.refusal provider sent) |> Ok
            else
                reconciled
                |> OrderContext.UpdateOrderContext
                |> OrderContext.evaluateOutcome start logger provider
                |> Result.map (
                    offerListsOfOtherPicks
                    >> Outcome.mapEvaluated (OrderContext.Command.get >> restore >> OrderContext.UpdateOrderContext)
                    >> Outcome.map recorded
                )

        match sent |> cmd with
        | OrderContext.UpdateOrderContext _ -> lookUp ()
        | OrderContext.ReloadResources _ ->
            Api.reloadCache logger provider
            lookUp ()
        | _ ->
            sent
            |> OrderContext.reconcile logger provider
            |> cmd
            |> OrderContext.evaluateOutcome start logger provider
            |> Result.map (Outcome.map recorded)


    /// Evaluates the plan context against the rules and returns the outcome. A filter or scenario pick is first
    /// applied to the context as sent. Each total is checked against the norm in norms with the name of its
    /// Totals row, or else against the standard norm of the row.
    let evaluateOutcome start logger provider totalsData norms cmd pc =
        let restore = pc.Context |> cmd |> OrderContext.restoreQuantities logger

        pc
        |> resolveChange cmd
        |> Result.bind (fun (cmd, pc) -> pc |> evaluateSent start logger provider totalsData norms restore cmd)


    /// Returns the rule set of a nutrition category, or the error NoRuleSet when there is none or when it has no
    /// rules.
    let findRuleSet category sets =
        sets
        |> RuleSet.tryFindWithRows category
        |> Result.requireSome (OrderPlanError.NoRuleSet category)


    /// Returns the rule sets for the patient and the rule set of a nutrition category, or the error NoRuleSet
    /// when there is no rule set for the category. For a medication, returns no rule sets and no rule set.
    let ruleSetOf provider pat category =
        match category with
        | Some c ->
            let sets = Api.getRuleSets provider pat
            sets |> findRuleSet c |> Result.map (fun s -> sets, Some s)
        | None -> Ok([||], None)


    /// Evaluates the plan context with the command and returns the outcome. An evaluated nutrition context is
    /// narrowed to the rule set and evaluated again, with every single-option list taken as its choice, until no
    /// single-option list is left without a choice; a refusal along the way is returned as the refused context.
    /// A refused nutrition context is also narrowed to the rule set, so it offers no medication of another
    /// category. A medication context, which has no rule set, is evaluated once. Each total is checked against
    /// the norm in norms with the name of its Totals row, or else against the standard norm of the row.
    let evaluateSettled start logger (provider: Resources.IResourceProvider) norms set cmd pc =
        let evaluate cmd pc =
            pc |> evaluateOutcome start logger provider provider.GetTotals norms cmd

        let narrowTo set =
            Outcome.map (fun (pc: PlanContext) -> { pc with Context = pc.Context |> OrderContext.narrowToRuleSet set })

        match pc |> evaluate cmd, set with
        | Ok(Evaluated e), Some set ->
            Evaluated e
            |> OrderContext.settle
                (Outcome.get >> _.Context)
                (narrowTo set)
                (function
                | Evaluated pc ->
                    // The evaluation rebuilds the lists from a fresh context and keeps a narrowed list only when
                    // its field has a choice, so every single-option list is made the choice first.
                    { pc with Context = pc.Context |> OrderContext.withFilterPicks }
                    |> evaluate OrderContext.UpdateOrderContext
                // A refusal is returned unchanged, so the filter stays the same and the settling stops.
                | refused -> Ok refused
                )
        | Ok(Refused _ as refused), Some set -> refused |> narrowTo set |> Ok
        | answer, _ -> answer


    /// Holds the serializable shape of a plan context, with the category as a string, and converts a plan context to
    /// and from the Dto.
    module Dto =

        type Dto =
            {
                Id: string
                Category: string
                Context: OrderContext.Dto.Dto
                Totals: Totals.Dto.Dto
                LinkedTo: string option
            }


        let toDto (pc: PlanContext) : Dto =
            {
                Id = pc.Id
                Category = pc.Category |> OrderCategoryDto.toString
                Context = pc.Context |> OrderContext.Dto.toDto
                Totals = pc.Totals |> Totals.Dto.toDto
                LinkedTo = pc.LinkedTo
            }


        let fromDto today (dto: Dto) : Result<PlanContext, DtoError list> =
            Nested.required
                "PlanContext"
                dto
                (fun dto ->
                    let category = dto.Category |> OrderCategoryDto.fromString |> Result.mapError List.singleton

                    let context = Nested.required "Context" dto.Context (OrderContext.Dto.fromDto today)
                    let totals = Nested.required "Totals" dto.Totals Totals.Dto.fromDto

                    match category, context, totals with
                    | Ok category, Ok context, Ok totals ->
                        Ok
                            {
                                Id = dto.Id |> DtoResult.orBlank
                                Category = category
                                Context = context
                                Totals = totals
                                LinkedTo = dto.LinkedTo
                            }
                    | _ ->
                        let errorsOf r =
                            match r with
                            | Error es -> es
                            | Ok _ -> []

                        Error(errorsOf category @ errorsOf context @ errorsOf totals)
                )


/// Returns the nutrition category whose rule set names the indication and allows the generic, otherwise Medication.
module OrderCategory =

    /// Returns the nutrition category whose rule set names the indication and allows the generic, otherwise
    /// Medication, also when the indication or the generic is missing.
    let ofRuleSets sets indication generic =
        RuleSet.nutritionCategoryOf sets indication generic
        |> Option.map OrderCategory.Nutrition
        |> Option.defaultValue OrderCategory.Medication


/// Creates an order plan for a patient, adds, updates and removes its order contexts, checks the links between orders
/// and recalculates the totals.
module OrderPlan =

    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData
    module CoreConversions = Informedica.GenCore.Lib.Conversions
    module MassPercentage = Informedica.GenCore.Lib.Calculations.MassPercentage
    module Variable = Informedica.GenSolver.Lib.Variable
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
    module ValueSet = Informedica.GenSolver.Lib.Variable.ValueRange.ValueSet
    module BigRational = Informedica.Utils.Lib.BCL.BigRational

    /// Creates a plan for the patient data with the contexts, an empty filter, empty totals and no norms. The
    /// contexts are not evaluated.
    let create (patientData: PatientData) (contexts: PlanContext[]) : OrderPlan =
        {
            PatientData = patientData
            Filtered = [||]
            Contexts = contexts
            Totals = Totals.empty
            Norms = [||]
        }


    /// Returns the order scenario of every context with exactly one scenario, in context order.
    let orders (plan: OrderPlan) = plan.Contexts |> Array.choose PlanContext.contribution


    /// Returns the contexts whose id is in the plan filter, or all contexts when the filter is empty.
    let filtered (plan: OrderPlan) =
        if plan.Filtered |> Array.isEmpty then
            plan.Contexts
        else
            plan.Contexts |> Array.filter (fun c -> plan.Filtered |> Array.contains c.Id)


    /// Calculates the totals of the orders of the contexts with exactly one scenario, for the patient data. Each
    /// total is checked against the norm in norms with the name of its Totals row, or else against the standard
    /// norm of the row. A context without exactly one scenario adds nothing.
    let totalsOver routeMapping formRoutes totalsData norms patientData contexts =
        contexts
        |> Array.choose PlanContext.contribution
        |> Array.map _.Order
        |> OrderContext.totalsFor routeMapping formRoutes totalsData norms patientData


    /// Returns the volume that is left within the volume norm of the patient while the orders of the contexts with
    /// exactly one scenario are below the minimum of the norm, as Totals.remainingVolume calculates it. A context
    /// without exactly one scenario adds nothing.
    let remainingVolumeOver routeMapping formRoutes totalsData norms patientData contexts =
        contexts
        |> Array.choose PlanContext.contribution
        |> Array.map _.Order
        |> Totals.remainingVolume
            routeMapping
            formRoutes
            totalsData
            norms
            (patientData |> CorePatientData.ageInDays)
            (patientData |> CorePatientData.weightInKg)
            (patientData |> CorePatientData.gestationalAgeInDays)


    /// Returns the percentage of the order of each linked context against the feeding volume of the order of its main
    /// context, with the id of the linked order: gram per dL for a linked order dosed in a unit of mass, and mL per dL
    /// for one dosed in a unit of volume. The amount is the orderable dose quantity of the linked order and the volume
    /// is the orderable dose quantity of the main order, both per administration. A context counts only with exactly
    /// one scenario. A linked order without a main order among the contexts, dosed in another unit, continuous or
    /// with a continuous main order, or with a main order not dosed in a unit of volume, or whose amount or main
    /// volume is not a single value, has no percentage.
    let feedingPercentagesOver (contexts: PlanContext[]) =
        // the value of a variable in the unit u when the variable holds a single value
        let singleValueIn u var =
            var
            |> Variable.getValueRange
            |> ValueRange.getValSet
            |> Option.map ValueSet.toValueUnit
            |> Option.bind (fun vu ->
                match vu |> ValueUnit.convertTo u |> ValueUnit.getValue with
                | [| v |] -> Some(v |> BigRational.toDecimal)
                | _ -> None
            )

        // a continuous order has a rate and no dose quantity per administration
        let doseQuantity (ord: Order) =
            match ord.Schedule with
            | Schedule.Continuous _ -> None
            | Schedule.Timed _
            | Schedule.Discontinuous _
            | Schedule.Once
            | Schedule.OnceTimed _ ->
                ord.Orderable.Dose.Quantity
                |> OrderVariable.Quantity.toOrdVar
                |> OrderVariable.getVar
                |> Some

        let hasGroup group ord =
            ord
            |> doseQuantity
            |> Option.bind Variable.getUnit
            |> Option.exists (Units.hasGroup group)

        let quantityIn u ord = ord |> doseQuantity |> Option.bind (singleValueIn u)

        // the dose quantity of the main order in mL; None for a dose that is not a volume, because
        // ValueUnit.convertTo does not check the unit group
        let feedingVolume ord =
            if ord |> hasGroup Units.Volume.milliLiter then
                ord
                |> quantityIn Units.Volume.milliLiter
                |> Option.map CoreConversions.milliLiterFromDecimal
            else
                None

        // the percentage is calculated with the units of measure of GenCORE and returned without them
        let percentage volume ord =
            if ord |> hasGroup Units.Mass.gram then
                ord
                |> quantityIn Units.Mass.gram
                |> Option.map CoreConversions.gramFromDecimal
                |> Option.bind (MassPercentage.percentage volume)
                |> Option.map decimal
            elif ord |> hasGroup Units.Volume.milliLiter then
                ord
                |> quantityIn Units.Volume.milliLiter
                |> Option.map CoreConversions.milliLiterFromDecimal
                |> Option.bind (MassPercentage.percentage volume)
                |> Option.map decimal
            else
                None

        let orderOf id =
            contexts
            |> Array.tryFind (fun c -> c.Id = id)
            |> Option.bind PlanContext.contribution
            |> Option.map _.Order

        contexts
        |> Array.choose (fun pc ->
            match pc.LinkedTo, pc |> PlanContext.contribution with
            | Some main, Some sc ->
                option {
                    let! feeding = orderOf main
                    let! volume = feeding |> feedingVolume
                    let! pct = sc.Order |> percentage volume
                    let (Id id) = sc.Order.Id
                    return id, pct
                }
            | _ -> None
        )


    /// Returns the dose quantity of the order of the context that brings the volume of that order and of the orders
    /// of the other contexts within the volume norm of the patient of the context, with the side on which the
    /// nearest value is taken, as Totals.correctedDose calculates it. Each context adds an order when it has
    /// exactly one scenario. Returns None for a context without exactly one scenario, and when the dose needs no
    /// correction or cannot be corrected.
    let volumeCorrection routeMapping formRoutes totalsData norms others pc =
        pc
        |> PlanContext.contribution
        |> Option.bind (fun sc ->
            let patientData = pc.Context.PatientData

            let ords =
                others
                |> Array.choose PlanContext.contribution
                |> Array.map _.Order
                |> Array.append [| sc.Order |]

            sc.Order
            |> Totals.correctedDose
                routeMapping
                formRoutes
                totalsData
                norms
                (patientData |> CorePatientData.ageInDays)
                (patientData |> CorePatientData.weightInKg)
                (patientData |> CorePatientData.gestationalAgeInDays)
                ords
        )


    /// Calculates the totals of every context and of the plan again for the patient data of the plan. Each total
    /// is checked against the norm of the plan with the name of its Totals row, or else against the standard norm
    /// of the row. The plan totals cover the filtered contexts. The patient
    /// data of a context can be older than that of the plan, so it is not used.
    let recalculate routeMapping formRoutes totalsData (plan: OrderPlan) =
        let contextTotals =
            OrderContext.contextTotalsFor routeMapping formRoutes totalsData plan.Norms plan.PatientData

        { plan with
            Contexts =
                plan.Contexts
                |> Array.map (fun pc -> { pc with Totals = pc.Context |> contextTotals })
            Totals =
                plan
                |> filtered
                |> totalsOver routeMapping formRoutes totalsData plan.Norms plan.PatientData
        }


    /// Calculates every order of the plan again on the patient data of the plan. An order keeps its amounts;
    /// only its values per kg are solved again. An order that cannot be calculated stays as it was, marked
    /// with a notice. A context without an order only gets the patient data.
    let followPatientData logger provider (plan: OrderPlan) =
        let follow (pc: PlanContext) =
            match pc |> PlanContext.contribution with
            | None -> pc |> PlanContext.withPatientData plan.PatientData
            | Some sc ->
                match
                    pc.Context
                    |> OrderContext.orderOnPatientData logger provider plan.PatientData sc
                with
                // A refused order stays as it was, marked, and the other orders still get the patient data update;
                // the prescriber decides.
                | Evaluated ctx
                | Refused(ctx, _) -> { pc with Context = ctx }

        { plan with Contexts = plan.Contexts |> Array.map follow }


    /// Replaces the plan context with this id by the evaluated context, with the id and the category of the
    /// plan context. A nutrition context gets its pick lists narrowed to the rule set of its category.
    /// Returns NoSuchContext for an unknown id, and NotNarrowed when the evaluated context does not have
    /// exactly one scenario, because a context in the plan always has an order.
    let updateContext
        (ruleSets: RuleSet[])
        id
        (evaluated: PlanContext)
        (plan: OrderPlan)
        : Result<OrderPlan, OrderPlanError>
        =
        match plan.Contexts |> Array.tryFind (fun c -> c.Id = id), evaluated |> PlanContext.contribution with
        | None, _ -> Error(OrderPlanError.NoSuchContext id)
        | Some _, None -> Error(OrderPlanError.NotNarrowed evaluated.Context.Scenarios.Length)
        | Some held, Some _ ->
            let ctx =
                match
                    held
                    |> PlanContext.nutritionCategory
                    |> Option.bind (fun c -> ruleSets |> RuleSet.tryFind c)
                with
                | Some set -> evaluated.Context |> OrderContext.narrowToRuleSet set
                | None -> evaluated.Context

            let updated =
                { evaluated with
                    Id = held.Id
                    Category = held.Category
                    Context = ctx
                }

            { plan with Contexts = plan.Contexts |> Array.map (fun c -> if c.Id = id then updated else c) }
            |> Ok


    /// Returns NoSuchMainOrder when the main order of a linked context is not in the plan, and
    /// MainOrderLinked when the main order is linked itself, which includes a context linked to itself.
    /// Returns None for a context without a link or with a valid link.
    let linkError (plan: OrderPlan) (pc: PlanContext) =
        pc.LinkedTo
        |> Option.bind (fun id ->
            match plan.Contexts |> Array.tryFind (fun c -> c.Id = id) with
            | None -> Some(LinkError.NoSuchMainOrder id)
            | Some main when main.LinkedTo.IsSome -> Some(LinkError.MainOrderLinked id)
            | Some _ -> None
        )


    /// Returns the link rule error of a plan context, or None when the link rules allow it. A linked context
    /// gives NotAllowed when no rule of its main order links it; a main order counts only with exactly one
    /// scenario. A context without a link gives MainOrderRequired when a rule that matches it requires a main
    /// order. A main order that is not in the plan is checked by linkError.
    let linkRuleError routeMapping (rules: LinkRule[]) (plan: OrderPlan) (pc: PlanContext) =
        let matches = OrderContext.matchesLinkSide routeMapping

        let rulesForLinkedOrder = rules |> Array.filter (fun r -> pc.Context |> matches r.Linked)

        let allowedUnder (main: PlanContext) =
            main.Context
            |> OrderContext.rulesForMainOrder routeMapping rules
            |> Array.exists (fun r -> pc.Context |> matches r.Linked)

        match pc.LinkedTo with
        | Some id ->
            plan.Contexts
            |> Array.tryFind (fun c -> c.Id = id)
            |> Option.filter (allowedUnder >> not)
            |> Option.map (PlanContext.generic >> LinkError.NotAllowed)
        | None when
            rulesForLinkedOrder
            |> Array.exists (fun r -> r.Requirement = LinkRequirement.Required)
            ->
            Some LinkError.MainOrderRequired
        | None -> None


    /// Removes the context with this id and every context linked to it from the plan and from the filter.
    let removeOrderContext id (plan: OrderPlan) =
        let goes (c: PlanContext) = c.Id = id || c.LinkedTo = Some id

        let gone, kept = plan.Contexts |> Array.partition goes
        let goneIds = gone |> Array.map _.Id

        { plan with
            Contexts = kept
            Filtered = plan.Filtered |> Array.filter (fun f -> goneIds |> Array.contains f |> not)
        }


    /// Removes the contexts with these ids, each with the contexts linked to it.
    let removeOrderContexts (ids: string[]) (plan: OrderPlan) =
        ids |> Array.fold (fun p id -> p |> removeOrderContext id) plan


    /// Adds a plan context to the plan with a new id. Returns NotNarrowed when the context does not have
    /// exactly one scenario, and OrderHeld when the plan already has that order, because a plan with an
    /// order twice is refused at signing. The link is not checked here.
    let addOrderContext (newId: unit -> string) (context: PlanContext) (plan: OrderPlan) =
        match context |> PlanContext.contribution with
        | None -> Error(OrderPlanError.NotNarrowed context.Context.Scenarios.Length)
        | Some sc when orders plan |> Array.exists (fun s -> s.Order.Id = sc.Order.Id) ->
            let (Id id) = sc.Order.Id
            Error(OrderPlanError.OrderHeld id)
        | Some _ ->
            let added = { context with Id = newId () }
            Ok { plan with Contexts = Array.append plan.Contexts [| added |] }


    /// Adds a main order and its linked orders to the plan, each with a new id, or none of them when one is
    /// refused. The main order gets no link and every linked order gets a link to the main order. An order
    /// is refused for the errors of addOrderContext or a link rule error, as OrderRefused with its generic.
    let addOrderContexts newId routeMapping rules (main: PlanContext) linked plan =
        // The link rules read the link and the order of a context, not its id, so the context as sent is
        // checked against the plan it was added to.
        let add id (pc: PlanContext) plan =
            plan
            |> addOrderContext id pc
            |> Result.bind (fun added ->
                match pc |> linkRuleError routeMapping rules added with
                | Some e -> Error(OrderPlanError.BrokenLink e)
                | None -> Ok added
            )
            |> Result.mapError (fun e -> OrderPlanError.OrderRefused(PlanContext.generic pc, e))

        let mainId = newId ()

        linked
        |> Array.fold
            (fun acc pc -> acc |> Result.bind (add newId { pc with LinkedTo = Some mainId }))
            (plan |> add (fun () -> mainId) { main with LinkedTo = None })


    /// Returns the plan contexts the link rules offer to link to the main context when it is narrowed to one
    /// order. There is one offer per rule, or for a rule without a generic one offer per generic the dose rules
    /// give. Each offer is evaluated for the patient of the main context, with its dose types narrowed to the
    /// link side, its category from the rule sets and, for a nutrition category, its lists narrowed to that rule
    /// set. When the narrowing leaves one dose type of several, the offer is evaluated again to get the scenarios
    /// of that dose type. An offer is left out when the rules refuse it, its evaluation fails, or it has no dose
    /// type of the link side.
    let linkedOffers routeMapping rules sets evaluate (main: PlanContext) =
        let offer side (ctx: OrderContext) =
            let category = OrderCategory.ofRuleSets sets ctx.Filter.Indication ctx.Filter.Generic

            let set =
                match category with
                | OrderCategory.Nutrition c -> sets |> RuleSet.tryFind c
                | OrderCategory.Medication -> None

            match ctx |> PlanContext.create "" category |> evaluate set with
            | Ok(Evaluated pc) ->
                // The evaluation picks a dose type when it finds only one, so an offer without a dose type of the
                // link side is left out rather than offered with another dose type.
                let narrowed = pc.Context |> OrderContext.narrowToLinkSide side

                match narrowed.Filter.DoseTypes with
                | [||] -> None
                | [| _ |] when pc.Context.Filter.DoseTypes.Length > 1 ->
                    // Without a picked dose type the evaluation finds no scenarios. Evaluated again, the single
                    // dose type left in the list counts as the pick, so the answer has only that dose type and
                    // needs no narrowing.
                    match { pc with Context = narrowed } |> evaluate set with
                    | Ok(Evaluated pc) -> Some pc
                    | _ -> None
                | _ -> Some { pc with Context = narrowed }
            | _ -> None

        let offers (rule: LinkRule) =
            let unpicked = OrderContext.ofLinkSide rule.Linked main.Context.PatientData

            match unpicked.Filter.Generic with
            | Some _ -> [| unpicked |]
            | None ->
                // A rule without a generic offers every generic the dose rules give for its other fields; a
                // refusal offers none.
                match unpicked |> PlanContext.create "" OrderCategory.Medication |> evaluate None with
                | Ok(Evaluated pc) ->
                    pc.Context.Filter.Generics
                    |> Array.map (fun g -> { unpicked with OrderContext.Filter.Generic = Some g })
                | _ -> [||]
            |> Array.choose (offer rule.Linked)

        main.Context
        |> OrderContext.rulesForMainOrder routeMapping rules
        |> Array.collect offers


    /// Holds the serializable shape of an order plan, with the patient data, the filtered ids, every context, the
    /// totals and the norms, and converts a plan to and from the Dto. Reading returns a BrokenLink error for every
    /// context with a link error.
    module Dto =

        type Dto =
            {
                PatientData: CorePatientData.Dto.Dto
                Filtered: string[]
                Contexts: PlanContext.Dto.Dto[]
                Totals: Totals.Dto.Dto
                Norms: Totals.Dto.NormDto[]
            }


        let toDto (plan: OrderPlan) : Dto =
            {
                PatientData = plan.PatientData |> CorePatientData.Dto.toDto
                Filtered = plan.Filtered
                Contexts = plan.Contexts |> Array.map PlanContext.Dto.toDto
                Totals = plan.Totals |> Totals.Dto.toDto
                Norms = plan.Norms |> Array.map Totals.Dto.normToDto
            }


        /// Reads an order plan from a Dto. Returns the errors of the patient data, the contexts and the
        /// totals; when these read, returns a BrokenLink error for every context with a link error. The links
        /// are checked on the whole plan, so the order of the contexts does not matter.
        let fromDto today (dto: Dto) : Result<OrderPlan, DtoError list> =
            Nested.required
                "OrderPlan"
                dto
                (fun dto ->
                    let patient = Nested.required "PatientData" dto.PatientData (Patient.fromDto today)

                    let contexts =
                        dto.Contexts
                        |> DtoResult.orEmpty
                        |> Array.toList
                        |> List.map (fun pc -> Nested.required "Context" pc (PlanContext.Dto.fromDto today))
                        |> DtoResult.sequence
                        |> Result.mapError List.concat

                    let totals = Nested.required "Totals" dto.Totals Totals.Dto.fromDto

                    match patient, contexts, totals with
                    | Ok patient, Ok contexts, Ok totals ->
                        let plan: OrderPlan =
                            {
                                PatientData = patient
                                Filtered = dto.Filtered |> DtoResult.orEmpty
                                Contexts = contexts |> List.toArray
                                Totals = totals
                                Norms = dto.Norms |> DtoResult.orEmpty |> Array.map Totals.Dto.normFromDto
                            }

                        match
                            plan.Contexts
                            |> Array.choose (fun pc ->
                                pc |> linkError plan |> Option.map (fun e -> DtoError.BrokenLink(pc.Id, e))
                            )
                            |> Array.toList
                        with
                        | [] -> Ok plan
                        | es -> Error es
                    | _ ->
                        let errorsOf r =
                            match r with
                            | Error es -> es
                            | Ok _ -> []

                        Error(errorsOf patient @ errorsOf contexts @ errorsOf totals)
                )
