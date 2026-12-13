namespace Informedica.GenForm.Lib


/// Declares the resources of the formulary, loads each resource once in dependency order, and provides the loaded
/// resources with an optional cache.
module Resources =

    open System
    open Informedica.Logging.Lib

    module CoreNormalValueTables = Informedica.GenCore.Lib.Patients.NormalValueTables
    module CoreCalculationWeightsAndHeights = Informedica.GenCore.Lib.Patients.CalculationWeightsAndHeights
    module CoreEGFRBandOptions = Informedica.GenCore.Lib.Patients.EGFRBandOptions
    module CoreEGFRBand = Informedica.GenCore.Lib.Patients.EGFRBand
    module Memoization = Informedica.Utils.Lib.Memoization
    module StopWatch = Informedica.Utils.Lib.StopWatch
    module GoogleSheets = Informedica.Utils.Lib.Web.GoogleSheets

    type CoreNormalValueError = Informedica.GenCore.Lib.Patients.NormalValueError
    type CoreNormalValueTables = Informedica.GenCore.Lib.Patients.NormalValueTables
    type CoreCalculationWeightsAndHeights = Informedica.GenCore.Lib.Patients.CalculationWeightsAndHeights
    type CoreNormalValueSheetError = Informedica.GenCore.Lib.Patients.NormalValueSheetError
    type CoreNormalValueSheetWarning = Informedica.GenCore.Lib.Patients.NormalValueSheetWarning
    type CoreEGFRBandOption = Informedica.GenCore.Lib.Patients.EGFRBandOption
    type CoreEGFRBandSheetWarning = Informedica.GenCore.Lib.Patients.EGFRBandSheetWarning
    type Stack<'T> = System.Collections.Generic.Stack<'T>

    type Data =
        {
            UnitMappings: UnitMapping[]
            RouteMappings: RouteMapping[]
            ValidForms: string[]
            FormRoutes: FormRoute[]
            FormularyProducts: FormularyProduct[]
            GenPresProducts: Informedica.ZIndex.Lib.Types.GenPresProduct[]
            DoseRuleData: DoseRuleData[]
            SolutionRuleData: SolutionRuleData[]
            RenalRuleData: RenalRuleData[]
            TotalsData: TotalsData[]
        }


    /// The name of a resource, typed with the value type 'T of the resource.
    type ResourceKey<'T> = { Name: string }

    /// Creates the typed key of a resource from the name of the resource.
    module ResourceKey =
        let create<'T> name : ResourceKey<'T> = { Name = name }


    /// Resolves the other resources a loader depends on while the loader runs.
    [<Interface>]
    type IResourceResolver =
        abstract member Get: ResourceKey<'T> -> 'T


    /// Takes the resolver for the dependencies and returns the boxed value with the non-fatal warnings,
    /// or the fatal errors. The value is boxed so one registry holds every resource type; the typed
    /// keys unbox it at the right type.
    type ResourceLoader = IResourceResolver -> Result<obj * Message list, Message list>

    /// The loader of every resource by name. A new resource needs only a new entry.
    type ResourceRegistry = Map<string, ResourceLoader>


    /// Gives the loaded resources, built and in memory.
    type IResourceProvider =
        /// Resolves any registered resource by its typed key. Raises KeyNotFoundException for a key the provider
        /// does not hold.
        abstract member Get: ResourceKey<'T> -> 'T
        abstract member GetData: unit -> Data
        abstract member GetUnitMappings: unit -> UnitMapping[]
        abstract member GetRouteMappings: unit -> RouteMapping[]
        abstract member GetValidForms: unit -> string[]
        abstract member GetFormRoutes: unit -> FormRoute[]
        abstract member GetFormularyProducts: unit -> FormularyProduct[]
        abstract member GetReconstitution: unit -> Reconstitution[]
        abstract member GetParenteralMeds: unit -> ProductComponent[]
        abstract member GetEnteralFeeding: unit -> ProductComponent[]
        abstract member GetProducts: unit -> ProductComponent[]
        abstract member GetDoseRules: unit -> DoseRule[]
        abstract member GetSolutionRules: unit -> SolutionRule[]
        abstract member GetRenalRules: unit -> RenalRule[]
        abstract member GetTotals: unit -> TotalsData[]
        abstract member GetGStandProvider: unit -> Check.GStandProvider
        /// The departments the loaded rules name, distinct and sorted; none when the rules did not load.
        abstract member GetDepartments: unit -> string[]
        /// The locations the loaded rules name, distinct and sorted; none when the rules did not load.
        abstract member GetLocations: unit -> string[]
        abstract member GetResourceInfo: unit -> ResourceInfo

    and ResourceInfo =
        {
            Messages: Message[]
            LastUpdated: DateTime
            IsLoaded: bool
        }


    /// The loaded resources: the data read from the sources in Data, and the products and rules built
    /// from it at the top level.
    type ResourceState =
        {
            Data: Data
            Reconstitution: Reconstitution[]
            ParenteralMeds: ProductComponent[]
            EnteralFeeding: ProductComponent[]
            Products: ProductComponent[]
            DoseRules: DoseRule[]
            SolutionRules: SolutionRule[]
            RenalRules: RenalRule[]
            Messages: Message[]
            IsLoaded: bool
            LastReloaded: DateTime
        }


    let private emptyData =
        {
            UnitMappings = [||]
            RouteMappings = [||]
            ValidForms = [||]
            FormRoutes = [||]
            FormularyProducts = [||]
            GenPresProducts = [||]
            DoseRuleData = [||]
            SolutionRuleData = [||]
            RenalRuleData = [||]
            TotalsData = [||]
        }


    let private resourceInfo (state: ResourceState) =
        {
            Messages = state.Messages
            LastUpdated = state.LastReloaded
            IsLoaded = state.IsLoaded
        }


    exception ResourceLoadError of Message list


    /// Resolves a resource on its first request, after the resources it depends on, and caches the value.
    /// Collects the warnings of every loader and, with the clock function elapsed, the time each resource takes
    /// without its dependencies.
    /// Raises ResourceLoadError for a loader error, a cyclic dependency or a resource that is not registered.
    type LoadEngine(registry: ResourceRegistry, elapsed: unit -> TimeSpan) =
        let cache = System.Collections.Generic.Dictionary<string, obj>()
        let inProgress = System.Collections.Generic.HashSet<string>()
        let warnings = ResizeArray<Message>()
        let timings = ResizeArray<string * TimeSpan>()
        // The time of the dependencies of each resource in progress, the innermost resource on top.
        let dependencyTimes = Stack<TimeSpan>()

        /// Creates an engine without a clock, so every own time is zero.
        new(registry) = LoadEngine(registry, (fun () -> TimeSpan.Zero))

        member private this.ResolveObj(name: string) : obj =
            match cache.TryGetValue name with
            | true, v -> v
            | _ ->
                if not (inProgress.Add name) then
                    raise (
                        ResourceLoadError
                            [ ErrorMsg(MessageContent.create MessageKind.CyclicResource [ name ] "", None) ]
                    )

                match registry.TryFind name with
                | None ->
                    raise (
                        ResourceLoadError
                            [
                                ErrorMsg(MessageContent.create MessageKind.UnregisteredResource [ name ] "", None)
                            ]
                    )
                | Some loader ->
                    let start = elapsed ()
                    dependencyTimes.Push TimeSpan.Zero

                    let result =
                        try
                            loader (this :> IResourceResolver)
                        finally
                            // The own time leaves out the dependencies, and the total time counts as a dependency
                            // of the resource that asked for this one.
                            let total = elapsed () - start
                            let dependencies = dependencyTimes.Pop()

                            if dependencyTimes.Count > 0 then
                                dependencyTimes.Push(dependencyTimes.Pop() + total)

                            timings.Add(name, total - dependencies)

                    match result with
                    | Ok(v, ws) ->
                        warnings.AddRange ws
                        cache[name] <- v
                        inProgress.Remove name |> ignore
                        v
                    | Error es -> raise (ResourceLoadError es)

        /// Resolves one resource at the type of its key, from the cache after the first time.
        member this.Resolve(key: ResourceKey<'T>) : 'T = this.ResolveObj key.Name :?> 'T

        /// Resolves every registered resource.
        member this.ForceAll() =
            registry |> Map.iter (fun name _ -> this.ResolveObj name |> ignore)

        member _.Warnings = warnings |> List.ofSeq
        member _.Resolved = cache |> Seq.map (fun kv -> kv.Key, kv.Value) |> Map.ofSeq

        /// The own time of each resolved resource, without the time of its dependencies, in the order the loads ended.
        member _.Timings = timings |> List.ofSeq

        interface IResourceResolver with
            member this.Get key = this.Resolve key


    /// Makes a loader without dependencies from a read that returns a Result. An error fails the whole load.
    let ofResult (f: unit -> Result<'T, Message list>) : ResourceLoader =
        fun _ -> f () |> Result.map (fun v -> box v, [])

    /// Makes a loader without dependencies that passes the warnings of its result on.
    let ofResultWith (f: unit -> Result<'T * Message list, Message list>) : ResourceLoader =
        fun _ -> f () |> Result.map (fun (v, warnings) -> box v, warnings)

    /// Makes a loader that builds a value from other resources, without warnings.
    let derive (f: IResourceResolver -> 'T) : ResourceLoader = fun r -> Ok(box (f r), [])

    /// Makes a loader that builds a value from other resources, with warnings.
    let deriveWith (f: IResourceResolver -> 'T * Message list) : ResourceLoader =
        fun r ->
            let v, ws = f r
            Ok(box v, ws)


    let private messageText =
        function
        | Info c
        | Warning c
        | ErrorMsg(c, _) -> c |> MessageContent.toText


    /// Returns the warning for an error in the normal-value rows.
    let normalValueErrorWarning err =
        match err with
        | CoreNormalValueError.MissingSheet sheet -> [ sheet ], "missing"
        | CoreNormalValueError.MissingColumns(sheet, columns) ->
            let names = columns |> String.concat ", "
            [ sheet ], $"columns missing: %s{names}"
        | CoreNormalValueError.NotANumber(sheet, row, column) -> [ sheet; $"row %i{row}" ], $"no number in %s{column}"
        | CoreNormalValueError.UnknownSex(sheet, row, sex) ->
            [ sheet; $"row %i{row}" ], $"the sex '%s{sex}' is not M or F"
        |> fun (subject, detail) -> MessageContent.create MessageKind.NormalValues subject detail


    /// Parses the normal-value tables from the rows with GenCORE. Returns None with a warning per error
    /// when the rows do not parse. Empty rows return None without a warning, because the failed sheet
    /// read has already warned.
    let normalValueTablesOf (rows: Map<string, string[][]>) =
        if rows.IsEmpty then
            None, []
        else
            match rows |> CoreNormalValueTables.ofRows with
            | Ok tables -> Some tables, []
            | Error errs -> None, errs |> List.map (normalValueErrorWarning >> Warning)


    /// Returns the content of the error for the rows of the sheet of the calculation weights or heights.
    let normalValueSheetError err =
        match err with
        | CoreNormalValueSheetError.MissingSheet sheet -> [ sheet ], "missing"
        | CoreNormalValueSheetError.MissingColumn(sheet, column) -> [ sheet ], $"column missing: %s{column}"
        | CoreNormalValueSheetError.NotAPositiveNumber(sheet, row, value) ->
            [ sheet; $"row %i{row}" ], $"'%s{value}' is not a positive number"
        | CoreNormalValueSheetError.RoundsToZero(sheet, row, value) ->
            [ sheet; $"row %i{row}" ], $"'%s{value}' rounds to 0"
        | CoreNormalValueSheetError.NoValues sheet -> [ sheet ], "no values"
        |> fun (subject, detail) -> MessageContent.create MessageKind.CalculationWeightsAndHeights subject detail


    /// Returns the warning for a problem in the sheet of the calculation weights or heights that the parse corrects.
    let normalValueSheetWarning warning =
        match warning with
        | CoreNormalValueSheetWarning.NotAscending(sheet, row) ->
            sheet, row, "lower than a row above it, the values are sorted"
        | CoreNormalValueSheetWarning.Duplicate(sheet, row) ->
            sheet, row, "a value a row above it holds, the value is used once"
        |> fun (sheet, row, detail) ->
            MessageContent.create MessageKind.CalculationWeightsAndHeights [ sheet; $"row %i{row}" ] detail


    /// Returns the warning for a problem in the eGFR band sheet.
    let egfrBandSheetWarning warning =
        let sheet = CoreEGFRBandOptions.sheet

        match warning with
        | CoreEGFRBandSheetWarning.MissingColumns columns ->
            let names = columns |> String.concat ", "
            [ sheet ], $"columns missing: %s{names}"
        | CoreEGFRBandSheetWarning.NoBand(row, minimum, maximum) ->
            [ sheet; $"row %i{row}" ], $"the limits '%s{minimum}' to '%s{maximum}' are no band"
        | CoreEGFRBandSheetWarning.DuplicateBand row ->
            [ sheet; $"row %i{row}" ], "a second row for a band, the first row is used"
        | CoreEGFRBandSheetWarning.MissingBand band ->
            let minimum, maximum = band |> CoreEGFRBand.limits
            [ sheet ], $"no row with MinEGFR '%s{minimum}' and MaxEGFR '%s{maximum}'"
        |> fun (subject, detail) -> MessageContent.create MessageKind.EGFRBands subject detail


    /// Parses the eGFR band options from the rows with GenCORE, with a warning for every problem. Empty rows give
    /// no options and no warning, because the failed sheet read has already warned.
    let egfrBandOptionsOf rows =
        let options, warnings = rows |> CoreEGFRBandOptions.ofRows
        options, warnings |> List.map (egfrBandSheetWarning >> Warning)


    /// Parses the calculation weights and heights from the rows with GenCORE. Returns them with a warning for
    /// each correction, or an error for each problem.
    let calculationWeightsAndHeightsOf rows =
        rows
        |> CoreCalculationWeightsAndHeights.ofRows
        |> Result.map (fun (calc, warnings) -> calc, warnings |> List.map (normalValueSheetWarning >> Warning))
        |> Result.mapError (List.map (fun err -> ErrorMsg(normalValueSheetError err, None)))


    /// <summary>Makes a loader without dependencies whose failure does not fail the whole load.</summary>
    /// <remarks>
    /// On an error the loader returns <paramref name="fallback"/> and turns each error into a warning
    /// that starts with <paramref name="note"/>. The warning shows in ResourceInfo.Messages, and a
    /// reload of the resources retries the read.
    /// </remarks>
    /// <param name="note">Says what was not loaded and what that means.</param>
    /// <param name="fallback">The value returned on an error.</param>
    /// <param name="f">The read.</param>
    let ofResultOrDefault (note: string) (fallback: 'T) (f: unit -> Result<'T, Message list>) : ResourceLoader =
        fun _ ->
            match f () with
            | Ok v -> Ok(box v, [])
            | Error msgs ->
                let warning m =
                    MessageContent.create MessageKind.ResourceNotLoaded [ note ] (messageText m)
                    |> Warning

                Ok(box fallback, msgs |> List.map warning)


    /// Returns the names the rules give, such as the departments or the locations: trimmed, blanks ignored,
    /// distinct and sorted.
    let distinctNames (named: string option seq) =
        named
        |> Seq.choose id
        |> Seq.map _.Trim()
        |> Seq.filter (String.IsNullOrWhiteSpace >> not)
        |> Seq.distinct
        |> Seq.sort
        |> Seq.toArray


    /// Collects the distinct departments named by the dose rules, the solution rules and the reconstitutions, and tests
    /// whether a department is known.
    module Departments =

        /// Makes the departments from the dose rules, the solution rules and the reconstitutions.
        let ofRules (doseRows: DoseRuleData[]) (solutionRows: SolutionRuleData[]) (reconstitutions: Reconstitution[]) =
            [
                doseRows |> Seq.map (fun d -> Some d.Patient.Dep)
                solutionRows |> Seq.map _.Department
                reconstitutions |> Seq.map _.Department
            ]
            |> Seq.concat
            |> distinctNames


        /// Returns whether the department is one of the departments.
        let isKnown departments (department: string) = departments |> Array.contains department


    /// Collects the distinct locations named by the dose rules, the solution rules and the reconstitutions.
    module Locations =

        /// Makes the locations from the dose rules, the solution rules and the reconstitutions.
        let ofRules (doseRows: DoseRuleData[]) (solutionRows: SolutionRuleData[]) (reconstitutions: Reconstitution[]) =
            [
                doseRows |> Seq.map (fun d -> Some d.Patient.Location)
                solutionRows |> Seq.map _.Location
                reconstitutions |> Seq.map _.Location
            ]
            |> Seq.concat
            |> distinctNames


    /// A cache of the prescription rules per patient for the dose rules and the stand-alone dose rules of a load,
    /// with the other rules of the load it is built from.
    type PrescriptionRuleCache =
        {
            /// The solution rules the prescription rules are built from.
            SolutionRules: SolutionRule[]
            /// The renal rules the prescription rules are built from.
            RenalRules: RenalRule[]
            /// The route mappings the prescription rules are built from.
            RouteMappings: RouteMapping[]
            /// The additive lookup the prescription rules are built from.
            IsAdditive: string -> bool
            /// The predilution rules the prescription rules are built from.
            Predilutions: ProductPredilution[]
            /// Returns the cached prescription rules of a patient for the dose rules when the dose rules are the
            /// dose rules or the stand-alone dose rules of the load, the same arrays; None for any other array.
            TryRulesOf: DoseRule[] -> (PatientData -> Result<PrescriptionRule[], Message list>) option
        }


    /// Holds the typed key of every resource.
    module Keys =
        let unitMappings = ResourceKey.create<UnitMapping[]> "unitMappings"
        let routeMappings = ResourceKey.create<RouteMapping[]> "routeMappings"
        let validForms = ResourceKey.create<string[]> "validForms"
        // The form routes as written, those refused by the range checks included.
        let formRouteData = ResourceKey.create<FormRoute[]> "formRouteData"
        // The form routes without those refused by the range checks.
        let formRoutes = ResourceKey.create<FormRoute[]> "formRoutes"
        // The form routes refused by the range checks, each with the reasons.
        let refusedFormRoutes = ResourceKey.create<(FormRoute * string list)[]> "refusedFormRoutes"
        let formularyProducts = ResourceKey.create<FormularyProduct[]> "formularyProducts"

        let genPresProducts =
            ResourceKey.create<Informedica.ZIndex.Lib.Types.GenPresProduct[]> "genPresProducts"

        let reconstitution = ResourceKey.create<Reconstitution[]> "reconstitution"
        let predilution = ResourceKey.create<Predilution[]> "predilution"
        let productPredilutions = ResourceKey.create<ProductPredilution[]> "productPredilutions"
        let parenteralMeds = ResourceKey.create<ProductComponent[]> "parenteralMeds"
        let enteralFeeding = ResourceKey.create<ProductComponent[]> "enteralFeeding"
        let doseRuleData = ResourceKey.create<DoseRuleData[]> "doseRuleData"
        let solutionRuleData = ResourceKey.create<SolutionRuleData[]> "solutionRuleData"
        let departments = ResourceKey.create<string[]> "departments"
        let locations = ResourceKey.create<string[]> "locations"
        let normalValueRows = ResourceKey.create<Map<string, string[][]>> "normalValueRows"
        // The normal-value tables GenCORE parses from the rows; None when the rows do not parse.
        let normalValueTables = ResourceKey.create<CoreNormalValueTables option> "normalValueTables"
        // The weights and heights an estimate is rounded to and the user picks from.
        let calculationWeightsAndHeights =
            ResourceKey.create<CoreCalculationWeightsAndHeights> "calculationWeightsAndHeights"
        // The rows of the eGFR band sheet; empty when the sheet fails to load.
        let egfrBandRows = ResourceKey.create<string[][]> "egfrBandRows"
        // The eGFR bands the user picks from, each with the text of its row.
        let egfrBandOptions = ResourceKey.create<CoreEGFRBandOption list> "egfrBandOptions"
        let renalRuleData = ResourceKey.create<RenalRuleData[]> "renalRuleData"
        // The rows of the Totals sheet, each a row or the reason it is left out; empty when the sheet fails to load.
        let totalsRows = ResourceKey.create<Result<TotalsData, Mapping.TotalsRowError>[]> "totalsRows"
        // The valid rows of the Totals sheet.
        let totalsData = ResourceKey.create<TotalsData[]> "totalsData"
        // The rows of the RuleSets sheet as written.
        let ruleSetRows = ResourceKey.create<RuleSetData[]> "ruleSetRows"
        // The rule set rows with every empty generic filled in from the dose rules.
        let ruleSetData = ResourceKey.create<RuleSetData[]> "ruleSetData"
        // Checks the rule set rows against the dose rules and the formulary; gives only warnings.
        let ruleSetChecks = ResourceKey.create<unit> "ruleSetChecks"
        // The rows of the LinkRules sheet as written, blank rows included.
        let linkRuleRows = ResourceKey.create<LinkRuleData[]> "linkRuleRows"
        // The link rules parsed from the rows; an invalid row fails the whole load.
        let linkRules = ResourceKey.create<LinkRule[]> "linkRules"
        // Checks the link rules against the dose rules; gives only warnings.
        let linkRuleChecks = ResourceKey.create<unit> "linkRuleChecks"
        let products = ResourceKey.create<ProductComponent[]> "products"
        let doseRules = ResourceKey.create<DoseRule[]> "doseRules"
        // The dose rules whose orders can be prescribed on their own, without a main order.
        let standAloneDoseRules = ResourceKey.create<DoseRule[]> "standAloneDoseRules"
        let solutionRules = ResourceKey.create<SolutionRule[]> "solutionRules"
        // The solution rules refused by the range checks, each with the reasons.
        let refusedSolutionRules = ResourceKey.create<(SolutionRule * string list)[]> "refusedSolutionRules"
        let renalRules = ResourceKey.create<RenalRule[]> "renalRules"
        // The renal rules refused by the unit and the range checks, each with the reasons.
        let refusedRenalRules = ResourceKey.create<(RenalRule * string list)[]> "refusedRenalRules"
        // Checks the renal rules against the dose rules; gives only warnings.
        let renalRuleChecks = ResourceKey.create<unit> "renalRuleChecks"
        // Checks the dose rules and the solution rules for errors in the sheets; gives only warnings.
        let ruleChecks = ResourceKey.create<unit> "ruleChecks"
        // The G-Standaard dose rules, as a function.
        let gStandProvider = ResourceKey.create<Check.GStandProvider> "gStandProvider"
        // Returns whether the Formulary marks the product with a GPK as IsAdditive.
        let isAdditive = ResourceKey.create<string -> bool> "isAdditive"

        // The Nederlands Kinder Formularium medication index; empty when the fetch failed.
        let nkfMedications = ResourceKey.create<Source.NKFMedication list> "nkfMedications"

        // The Nederlands Kinder Formularium link lookup, as a function.
        let nkfLinkProvider = ResourceKey.create<Source.LinkProvider> "nkfLinkProvider"

        // The prescription rules of a patient for the dose rules and the stand-alone dose rules, cached for at most
        // maxCachedPatients patients.
        let prescriptionRuleCache = ResourceKey.create<PrescriptionRuleCache> "prescriptionRuleCache"


    /// The number of distinct patients the prescription rules are cached for.
    let maxCachedPatients = 64


    /// Builds the prescription rule cache over the solution and renal rules, the route mappings, the additive
    /// lookup and the predilution rules of one load. The dose rules and the stand-alone dose rules of the load each get a memo of at most
    /// maxCachedPatients patients. A reload builds a new, empty cache.
    let prescriptionRuleCacheLoader: ResourceLoader =
        derive (fun r ->
            let solutionRules = r.Get Keys.solutionRules
            let renalRules = r.Get Keys.renalRules
            let routeMappings = r.Get Keys.routeMappings
            let isAdditive = r.Get Keys.isAdditive
            let predilutions = r.Get Keys.productPredilutions

            let memoOf doseRules =
                doseRules,
                PrescriptionRule.getForPatient isAdditive doseRules solutionRules renalRules predilutions routeMappings
                |> Memoization.memoizeBounded maxCachedPatients

            let memos = [ r.Get Keys.doseRules |> memoOf; r.Get Keys.standAloneDoseRules |> memoOf ]

            {
                SolutionRules = solutionRules
                RenalRules = renalRules
                RouteMappings = routeMappings
                IsAdditive = isAdditive
                Predilutions = predilutions
                TryRulesOf =
                    fun doseRules ->
                        memos
                        |> List.tryFind (fun (drs, _) -> obj.ReferenceEquals(drs, doseRules))
                        |> Option.map snd
            }
        )


    /// The loader of the renal rule data. A renal sheet that fails to load fails the whole load,
    /// because empty renal rules would give every patient with a reduced kidney function the full dose.
    let renalRuleDataLoader fetch = ofResult fetch


    /// The default registry, which reads the sheets of dataUrlId. A loader names its dependencies with
    /// r.Get, and the engine loads each resource once. The parenteral, enteral and other products all
    /// read the formularyProducts resource, so the Formulary sheet is read once.
    let defaultRegistry logger dataUrlId : ResourceRegistry =
        Map
            [
                Keys.unitMappings.Name, ofResult (fun () -> Mapping.getUnitMapping dataUrlId)
                Keys.routeMappings.Name, ofResult (fun () -> Mapping.getRouteMapping dataUrlId)
                Keys.validForms.Name, ofResult (fun () -> Mapping.getValidForms dataUrlId)

                Keys.formRouteData.Name,
                (fun r ->
                    Mapping.getFormRoutes dataUrlId (r.Get Keys.unitMappings)
                    |> Result.map (fun v -> box v, [])
                )

                Keys.formRoutes.Name,
                derive (fun r ->
                    r.Get Keys.formRouteData
                    |> Array.filter (Mapping.formRouteRefusals >> List.isEmpty)
                )

                Keys.refusedFormRoutes.Name,
                derive (fun r ->
                    r.Get Keys.formRouteData
                    |> Array.choose (fun fr ->
                        match fr |> Mapping.formRouteRefusals with
                        | [] -> None
                        | reasons -> Some(fr, reasons)
                    )
                )

                Keys.formularyProducts.Name, ofResult (fun () -> Product.getFormularyProducts dataUrlId)
                Keys.reconstitution.Name, ofResult (fun () -> Product.Reconstitution.get dataUrlId)
                Keys.predilution.Name, ofResult (fun () -> Product.Predilution.get dataUrlId)

                // The parenteral and enteral products have no sheet of their own: they are the Formulary
                // rows of that Type, with the Formulary nutrition columns as their substances.
                Keys.parenteralMeds.Name,
                derive (fun r ->
                    r.Get Keys.formularyProducts
                    |> Product.Parenteral.get logger (r.Get Keys.unitMappings) (r.Get Keys.routeMappings)
                )

                // The predilution rules, each with the substances of its diluent from the parenteral products.
                Keys.productPredilutions.Name,
                derive (fun r ->
                    r.Get Keys.predilution
                    |> Array.map (Product.ProductPredilution.create (r.Get Keys.parenteralMeds))
                )

                Keys.enteralFeeding.Name,
                derive (fun r ->
                    r.Get Keys.formularyProducts
                    |> Product.Enteral.get logger (r.Get Keys.unitMappings) (r.Get Keys.routeMappings)
                )

                // Reads the G-Standaard products from ZIndex.
                Keys.genPresProducts.Name,
                ofResult (fun () ->
                    try
                        Informedica.ZIndex.Lib.GenPresProduct.get [] |> Ok
                    with exn ->
                        Utils.Result.createError "GetGenPresProducts" exn
                )

                Keys.doseRuleData.Name, ofResult (fun () -> DoseRuleLoader.getData dataUrlId)
                Keys.solutionRuleData.Name, ofResult (fun () -> SolutionRule.getData dataUrlId)
                Keys.renalRuleData.Name, renalRuleDataLoader (fun () -> RenalRule.getData dataUrlId)

                // The departments the rules name.
                Keys.departments.Name,
                derive (fun r ->
                    Departments.ofRules
                        (r.Get Keys.doseRuleData)
                        (r.Get Keys.solutionRuleData)
                        (r.Get Keys.reconstitution)
                )

                // The locations the rules name.
                Keys.locations.Name,
                derive (fun r ->
                    Locations.ofRules
                        (r.Get Keys.doseRuleData)
                        (r.Get Keys.solutionRuleData)
                        (r.Get Keys.reconstitution)
                )

                // A normal-value sheet that fails to load gives no normal-value estimates and a warning,
                // and does not empty the rules.
                Keys.normalValueRows.Name,
                ofResultOrDefault
                    "Normal values not loaded"
                    Map.empty
                    (fun () -> Mapping.getSheetRows dataUrlId CoreNormalValueTables.sheets)

                // Rows that do not parse give no normal-value tables and a warning per error, and do not
                // empty the rules.
                Keys.normalValueTables.Name, deriveWith (fun r -> r.Get Keys.normalValueRows |> normalValueTablesOf)

                // A calculation weight or height sheet that fails to load or holds an error fails the whole
                // load, because the estimates and the options need it.
                Keys.calculationWeightsAndHeights.Name,
                ofResultWith (fun () ->
                    Mapping.getSheetRows dataUrlId CoreCalculationWeightsAndHeights.sheets
                    |> Result.bind calculationWeightsAndHeightsOf
                )

                // An eGFR band sheet that fails to load gives no eGFR band options and a warning, and does not
                // empty the rules.
                Keys.egfrBandRows.Name,
                ofResultOrDefault
                    "eGFR bands not loaded"
                    ([||]: string[][])
                    (fun () ->
                        Mapping.getSheetRows dataUrlId [ CoreEGFRBandOptions.sheet ]
                        |> Result.map (Map.find CoreEGFRBandOptions.sheet)
                    )

                Keys.egfrBandOptions.Name, deriveWith (fun r -> r.Get Keys.egfrBandRows |> egfrBandOptionsOf)

                // A Totals sheet that fails to load gives no totals and a warning, and does not empty
                // the other resources.
                Keys.totalsRows.Name,
                ofResultOrDefault
                    "Totals resource not loaded"
                    ([||]: Result<TotalsData, Mapping.TotalsRowError>[])
                    (fun () -> Mapping.getTotals dataUrlId)

                // A row without an x in exactly one of IsNutr, IsMicr and IsExc is left out with a warning.
                Keys.totalsData.Name, deriveWith (fun r -> r.Get Keys.totalsRows |> Mapping.validTotals)

                // A RuleSets sheet that fails to load fails the whole load, because a category without
                // a rule set is refused.
                Keys.ruleSetRows.Name, ofResult (fun () -> Mapping.getRuleSets dataUrlId)

                Keys.ruleSetData.Name,
                derive (fun r ->
                    r.Get Keys.ruleSetRows
                    |> RuleSet.expand (r.Get Keys.doseRuleData |> RuleSet.DoseRuleNames.ofData)
                )

                Keys.ruleSetChecks.Name,
                deriveWith (fun r ->
                    (),
                    r.Get Keys.ruleSetRows
                    |> RuleSet.checkData (r.Get Keys.routeMappings) (r.Get Keys.doseRuleData) (r.Get Keys.products)
                )

                Keys.linkRuleRows.Name, ofResult (fun () -> Mapping.getLinkRules dataUrlId)

                // An invalid link rule row fails the whole load, because a Required link that is left
                // out would let the linked order be prescribed alone.
                Keys.linkRules.Name,
                (fun r -> r.Get Keys.linkRuleRows |> LinkRule.ofRows |> Result.map (fun v -> box v, []))

                Keys.linkRuleChecks.Name,
                deriveWith (fun r ->
                    (),
                    r.Get Keys.linkRuleRows
                    |> LinkRule.checkData (r.Get Keys.routeMappings) (r.Get Keys.doseRuleData)
                )

                // Filters the ZIndex products to those the dose rules can use before building them,
                // so the other products are never built.
                Keys.products.Name,
                derive (fun r ->
                    let filtered =
                        r.Get Keys.genPresProducts
                        |> Product.filterGenPresProductsByData
                            (r.Get Keys.routeMappings)
                            (r.Get Keys.formularyProducts)
                            (r.Get Keys.doseRuleData)

                    Product.fromGenPresProducts
                        logger
                        (r.Get Keys.unitMappings)
                        (r.Get Keys.routeMappings)
                        (r.Get Keys.validForms)
                        (r.Get Keys.formRoutes)
                        (r.Get Keys.reconstitution)
                        (r.Get Keys.parenteralMeds)
                        (r.Get Keys.enteralFeeding)
                        (r.Get Keys.formularyProducts)
                        filtered
                )

                // Builds the dose rules and leaves out those a refused solution rule, a refused renal rule or a
                // refused form route applies to. The warnings of all steps go to ResourceState.Messages.
                Keys.doseRules.Name,
                deriveWith (fun r ->
                    let drs, msgs =
                        DoseRuleLoader.fromData
                            (r.Get Keys.routeMappings)
                            (r.Get Keys.formRoutes)
                            (r.Get Keys.products)
                            (r.Get Keys.solutionRules)
                            (r.Get Keys.doseRuleData)

                    let drs, solutionMsgs =
                        drs
                        |> SolutionRule.withoutRefused (r.Get Keys.routeMappings) (r.Get Keys.refusedSolutionRules)

                    let drs, renalMsgs =
                        drs
                        |> RenalRule.withoutRefused (r.Get Keys.routeMappings) (r.Get Keys.refusedRenalRules)

                    let drs, formRouteMsgs =
                        drs
                        |> DoseRule.withoutRefusedFormRoutes (r.Get Keys.routeMappings) (r.Get Keys.refusedFormRoutes)

                    drs, msgs @ solutionMsgs @ renalMsgs @ formRouteMsgs
                )

                // Leaves out the dose rules a Required link rule matches as the linked order; those orders
                // come only with their main order.
                Keys.standAloneDoseRules.Name,
                derive (fun r ->
                    r.Get Keys.doseRules
                    |> LinkRule.standAlone (r.Get Keys.routeMappings) (r.Get Keys.linkRules)
                )

                Keys.solutionRules.Name,
                (fun r ->
                    SolutionRule.map
                        (r.Get Keys.routeMappings)
                        (r.Get Keys.parenteralMeds)
                        (r.Get Keys.products)
                        (r.Get Keys.solutionRuleData)
                    |> Result.map (fun v -> box v, [])
                )

                Keys.refusedSolutionRules.Name,
                (fun r ->
                    SolutionRule.refused
                        (r.Get Keys.routeMappings)
                        (r.Get Keys.parenteralMeds)
                        (r.Get Keys.products)
                        (r.Get Keys.solutionRuleData)
                    |> Result.map (fun v -> box v, [])
                )

                Keys.refusedRenalRules.Name, derive (fun r -> r.Get Keys.renalRuleData |> RenalRule.refused logger)

                Keys.renalRules.Name,
                (fun r ->
                    RenalRule.map logger (r.Get Keys.renalRuleData)
                    |> Result.map (fun v -> box v, [])
                )

                // A renal rule for a reduced kidney function with a higher maximum than a dose rule
                // it applies to is reported -> ResourceState.Messages.
                Keys.renalRuleChecks.Name,
                deriveWith (fun r ->
                    (),
                    r.Get Keys.renalRules
                    |> RenalRule.doseRuleWarnings (r.Get Keys.routeMappings) (r.Get Keys.doseRules)
                )

                // Reported -> ResourceState.Messages:
                // - a dose rule with a minimum above its maximum
                // - a solution rule whose diluents match no parenteral product
                // - a solution rule without diluents whose concentration limit allows no strength of its products
                // - a solution rule whose dose count has no maximum and no maximum on the preparation
                // - two solution rules that apply to one dose rule and one patient
                // - a diluent that is also a component of a dose rule the solution rule applies to
                // - a diluent whose Formulary product is not marked IsDiluent
                // - a generic for the same line that the Formulary does not have
                // - a solution rule with a diluent row but no diluent
                // - a solution rule with more than one dilution limit for the same component or substance
                // - rows of a solution rule for the same dilution target with different dilution limits
                // - a solution rule whose rows give different source texts
                // - a solution rule with HPKs that are not trade products of its GPKs
                // - a solution rule with a volume or a quantity per adjust but no adjust unit
                // - the rows of a solution rule that give different adjust units
                // - a dose rule and a solution rule with different adjust units
                // - a dose rule and a solution rule whose ranges for a component no order can meet
                // - a product of a dose rule without a Divisible, or products whose Divisible disagree
                Keys.ruleChecks.Name,
                deriveWith (fun r ->
                    (),
                    (r.Get Keys.solutionRuleData
                     |> SolutionRule.missingDiluents (r.Get Keys.parenteralMeds))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.unmarkedDiluents (r.Get Keys.formularyProducts))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.unknownLineGenerics (r.Get Keys.formularyProducts))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.diluentRowsWithoutDiluent (r.Get Keys.parenteralMeds))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.missingAdjustUnits (r.Get Keys.parenteralMeds))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.mixedAdjustUnits (r.Get Keys.parenteralMeds))
                    @ (r.Get Keys.solutionRuleData |> SolutionRule.mixedSourceTexts)
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.hpksOutsideGpks (r.Get Keys.genPresProducts))
                    @ (r.Get Keys.solutionRuleData
                       |> SolutionRule.duplicateRows (r.Get Keys.parenteralMeds))
                    @ (r.Get Keys.solutionRules
                       |> SolutionRule.diluentsThatAreComponents (r.Get Keys.routeMappings) (r.Get Keys.doseRules))
                    @ (r.Get Keys.doseRules |> DoseRule.invertedRanges)
                    @ (r.Get Keys.doseRules |> DoseRule.divisibleWarnings)
                    @ (r.Get Keys.solutionRules |> SolutionRule.openDoseCounts)
                    @ (r.Get Keys.solutionRules |> SolutionRule.repeatedTargets)
                    @ (r.Get Keys.solutionRules
                       |> SolutionRule.competingRules (r.Get Keys.routeMappings) (r.Get Keys.doseRules))
                    @ (r.Get Keys.solutionRules
                       |> SolutionRule.undilutedRulesWithoutAllowedStrength
                           (r.Get Keys.routeMappings)
                           (r.Get Keys.doseRules))
                    @ (r.Get Keys.solutionRules
                       |> SolutionRule.conflictingLimits (r.Get Keys.routeMappings) (r.Get Keys.doseRules))
                    @ (r.Get Keys.solutionRules
                       |> SolutionRule.adjustUnitMismatches (r.Get Keys.routeMappings) (r.Get Keys.doseRules))
                )

                // The G-Standaard dose rules as a function that depends only on the route mappings;
                // ZIndex.Lib caches the G-Standaard data itself.
                Keys.gStandProvider.Name, derive (fun r -> Check.gStandProvider (r.Get Keys.routeMappings))

                // The lookup by GPK of the products marked IsAdditive, built once per load.
                Keys.isAdditive.Name,
                derive (fun r ->
                    let gpks =
                        r.Get Keys.formularyProducts
                        |> Array.filter _.CanBeUsedAsAdditive
                        |> Array.map _.GPKODE
                        |> Set.ofArray

                    fun gpk -> gpks |> Set.contains gpk
                )

                // The prescription rules of a patient, cached per load.
                Keys.prescriptionRuleCache.Name, prescriptionRuleCacheLoader

                // The NKF index is optional like totalsData: the links only annotate a printed dose rule,
                // and the index is fetched from a third party. A failed fetch gives a warning in
                // ResourceInfo, and a reload retries it. The fallback is the empty index and not
                // Source.noLinks: it loses the NKF links but keeps the Farmacotherapeutisch Kompas links,
                // which are built from the generic name alone.
                Keys.nkfMedications.Name,
                ofResultOrDefault
                    "NKF links not loaded, the Kinderformularium rules show without a link"
                    []
                    SourceLoader.fetchNKFMedications

                // The route words are the routes of the dose rules in lower case.
                Keys.nkfLinkProvider.Name,
                derive (fun r ->
                    let routeWords = r.Get Keys.doseRules |> DoseRule.routes |> Array.map _.ToLower() |> Set.ofArray

                    (Source.getLink routeWords (r.Get Keys.nkfMedications): Source.LinkProvider)
                )
            ]


    /// The loaded resources as a typed ResourceState, and as a map of every resolved resource by name
    /// for IResourceProvider.Get and the resources that are functions.
    type LoadedResources =
        {
            State: ResourceState
            Resolved: Map<string, obj>
        }


    /// The own time from which the console reports the load time of a resource.
    let slowResourceTime = TimeSpan.FromMilliseconds 250.


    /// Returns the timings of at least the given time, the slowest first.
    let slowTimings time timings =
        timings |> List.filter (fun (_, t) -> t >= time) |> List.sortByDescending snd


    /// Loads every resource with the engine. Returns the errors of the first resource that fails.
    let loadWithEngine (eng: LoadEngine) =
        try
            // The first fatal error stops the load.
            eng.ForceAll()

            let state =
                {
                    Data =
                        {
                            UnitMappings = eng.Resolve Keys.unitMappings
                            RouteMappings = eng.Resolve Keys.routeMappings
                            ValidForms = eng.Resolve Keys.validForms
                            FormRoutes = eng.Resolve Keys.formRoutes
                            FormularyProducts = eng.Resolve Keys.formularyProducts
                            GenPresProducts = eng.Resolve Keys.genPresProducts
                            DoseRuleData = eng.Resolve Keys.doseRuleData
                            SolutionRuleData = eng.Resolve Keys.solutionRuleData
                            RenalRuleData = eng.Resolve Keys.renalRuleData
                            TotalsData = eng.Resolve Keys.totalsData
                        }
                    Reconstitution = eng.Resolve Keys.reconstitution
                    ParenteralMeds = eng.Resolve Keys.parenteralMeds
                    EnteralFeeding = eng.Resolve Keys.enteralFeeding
                    Products = eng.Resolve Keys.products
                    DoseRules = eng.Resolve Keys.doseRules
                    SolutionRules = eng.Resolve Keys.solutionRules
                    RenalRules = eng.Resolve Keys.renalRules
                    Messages = eng.Warnings |> List.toArray
                    LastReloaded = DateTime.UtcNow
                    IsLoaded = true
                }

            Ok
                {
                    State = state
                    Resolved = eng.Resolved
                }
        with
        | ResourceLoadError es -> Error es
        | exn ->
            [
                (MessageContent.create MessageKind.LoadFailed [ "resources" ] "", Some exn)
                |> ErrorMsg
            ]
            |> Error


    /// Loads every resource of the registry. Returns the errors of the first resource that fails.
    let loadAllResourcesWithRegistry registry = LoadEngine registry |> loadWithEngine


    /// Loads every resource of the default registry, and writes to the console the own time of each resource that
    /// takes at least slowResourceTime and the time of the whole load.
    let loadAllResources logger dataUrlId =
        let clock = StopWatch.startClock ()
        let eng = LoadEngine(defaultRegistry logger dataUrlId, clock)
        let result = eng |> loadWithEngine

        eng.Timings
        |> slowTimings slowResourceTime
        |> List.iter (fun (name, t) -> StopWatch.write $"loaded %s{name}" t)

        StopWatch.write "loaded all resources" (clock ())
        result


    /// The departments of a resolved resource set; none when the rules did not load.
    let departmentsOf (loaded: LoadedResources) =
        match loaded.Resolved |> Map.tryFind Keys.departments.Name with
        | Some d -> d :?> string[]
        | None -> [||]


    /// The locations of a resolved resource set; none when the rules did not load.
    let locationsOf (loaded: LoadedResources) =
        match loaded.Resolved |> Map.tryFind Keys.locations.Name with
        | Some l -> l :?> string[]
        | None -> [||]


    /// A plain provider over an already-loaded resource set.
    type ResourceProvider(loaded: LoadedResources) =
        let state = loaded.State

        interface IResourceProvider with
            member _.Get(key: ResourceKey<'T>) : 'T = loaded.Resolved[key.Name] :?> 'T
            member _.GetData() = state.Data
            member _.GetUnitMappings() = state.Data.UnitMappings
            member _.GetRouteMappings() = state.Data.RouteMappings
            member _.GetValidForms() = state.Data.ValidForms
            member _.GetFormRoutes() = state.Data.FormRoutes
            member _.GetFormularyProducts() = state.Data.FormularyProducts
            member _.GetReconstitution() = state.Reconstitution
            member _.GetParenteralMeds() = state.ParenteralMeds
            member _.GetEnteralFeeding() = state.EnteralFeeding
            member _.GetProducts() = state.Products
            member _.GetDoseRules() = state.DoseRules
            member _.GetSolutionRules() = state.SolutionRules
            member _.GetRenalRules() = state.RenalRules
            member _.GetTotals() = state.Data.TotalsData

            member _.GetGStandProvider() =
                loaded.Resolved[Keys.gStandProvider.Name] :?> Check.GStandProvider

            member _.GetDepartments() = departmentsOf loaded
            member _.GetLocations() = locationsOf loaded

            member _.GetResourceInfo() = resourceInfo state


    /// A resource provider that loads the resources on first use and caches them. With a TTL in minutes
    /// it loads them again after the TTL; without one the cache never expires. A failed load is cached as
    /// empty resources.
    type CachedResourceProvider
        (logger: Logger, loadAllResources: unit -> Result<LoadedResources, Message list>, ttlMinutes: int option)
        =
        let mutable cached: (LoadedResources * DateTime) option = None
        let lockObj = obj ()

        let isExpired (timestamp: DateTime) =
            match ttlMinutes with
            | None -> false // No expiration if ttl is not set
            | Some ttlMinutes -> DateTime.UtcNow.Subtract(timestamp).TotalMinutes > float ttlMinutes

        let loadFresh () =
            // Every load downloads the workbook again, so a reload sees the edits in the spreadsheet.
            GoogleSheets.clearWorkbookCache ()

            match loadAllResources () with
            | Ok loaded ->
                cached <- Some(loaded, DateTime.UtcNow)
                loaded
            | Error msgs ->
                msgs
                |> List.iter (fun m ->
                    ErrorMsg(MessageContent.create MessageKind.LoadFailed [ "resources" ] (messageText m), None)
                    |> Logging.logError logger
                )
                // Return empty state on error and cache it to prevent retry on every request
                let emptyLoaded =
                    {
                        State =
                            {
                                Data = emptyData
                                Reconstitution = [||]
                                ParenteralMeds = [||]
                                EnteralFeeding = [||]
                                Products = [||]
                                DoseRules = [||]
                                SolutionRules = [||]
                                RenalRules = [||]
                                Messages = [| yield! msgs |> List.toArray |]
                                LastReloaded = DateTime.MinValue
                                IsLoaded = false
                            }
                        // The rule lookup reads isAdditive and the product predilutions, so the empty
                        // resources need a lookup that always returns false and no predilutions instead of
                        // missing keys.
                        Resolved =
                            Map
                                [
                                    Keys.isAdditive.Name, box (fun (_: string) -> false)
                                    Keys.productPredilutions.Name, box Array.empty<ProductPredilution>
                                ]
                    }

                cached <- Some(emptyLoaded, DateTime.UtcNow)
                emptyLoaded

        member private _.getFromCache(selector: LoadedResources -> 'T) =
            lock
                lockObj
                (fun () ->
                    match cached with
                    | Some(loaded, timestamp) when not (isExpired timestamp) -> selector loaded
                    | _ -> selector (loadFresh ())
                )

        member _.ReloadCache() =
            lock
                lockObj
                (fun () ->
                    cached <- None // Invalidate cache
                    loadFresh () |> ignore // Load fresh data
                )

        interface IResourceProvider with
            member this.Get(key: ResourceKey<'T>) : 'T = this.getFromCache (fun l -> l.Resolved[key.Name] :?> 'T)

            member this.GetData() = this.getFromCache _.State.Data

            member this.GetUnitMappings() = this.getFromCache _.State.Data.UnitMappings

            member this.GetRouteMappings() = this.getFromCache _.State.Data.RouteMappings

            member this.GetValidForms() = this.getFromCache _.State.Data.ValidForms

            member this.GetFormRoutes() = this.getFromCache _.State.Data.FormRoutes

            member this.GetFormularyProducts() = this.getFromCache _.State.Data.FormularyProducts

            member this.GetReconstitution() = this.getFromCache _.State.Reconstitution

            member this.GetEnteralFeeding() = this.getFromCache _.State.EnteralFeeding

            member this.GetParenteralMeds() = this.getFromCache _.State.ParenteralMeds

            member this.GetProducts() = this.getFromCache _.State.Products
            member this.GetDoseRules() = this.getFromCache _.State.DoseRules
            member this.GetSolutionRules() = this.getFromCache _.State.SolutionRules
            member this.GetRenalRules() = this.getFromCache _.State.RenalRules

            member this.GetTotals() = this.getFromCache _.State.Data.TotalsData

            member this.GetGStandProvider() =
                this.getFromCache (fun l -> l.Resolved[Keys.gStandProvider.Name] :?> Check.GStandProvider)

            member this.GetDepartments() = this.getFromCache departmentsOf
            member this.GetLocations() = this.getFromCache locationsOf

            member this.GetResourceInfo() = this.getFromCache (fun l -> resourceInfo l.State)
