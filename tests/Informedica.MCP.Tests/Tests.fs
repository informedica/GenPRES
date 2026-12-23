namespace Informedica.MCP.Tests


module Tests =

    open System
    open System.IO
    open System.Text.Json
    open Expecto
    open Expecto.Flip
    open Informedica.GenCore.Tests
    open Serilog.Events
    open Serilog.Formatting


    /// The date the patient data is read on.
    let today = DateTime(2026, 1, 1)
    open Serilog.Parsing
    open Informedica.Logging.Lib
    open Informedica.MCP.Lib

    type CoreEGFRBandOption = Informedica.GenCore.Lib.Patients.EGFRBandOption
    type MessageKind = Informedica.GenForm.Lib.Types.MessageKind
    type FormMessage = Informedica.GenForm.Lib.Types.Message

    module FormLogging = Informedica.GenForm.Lib.FormLogging
    module MessageContent = Informedica.GenForm.Lib.MessageContent

    let testHelloWorld =
        test "hello world test" { "Hello World" |> Expect.equal "Strings should be equal" "Hello World" }


    let eventOf (level: Level) (msg: IMessage) : Event =
        {
            TimeStamp = DateTime(2026, 9, 21, 19, 40, 3)
            Level = level
            Message = msg
        }


    /// The log event the bridge would hand a sink for this Event, at a fixed time.
    let logEventOf (ev: Event) =
        LogEvent(
            DateTimeOffset(2026, 9, 21, 19, 40, 3, TimeSpan.FromHours 2.),
            ev.Level |> McpLogging.SerilogBridge.toSerilogLevel,
            null,
            MessageTemplateParser().Parse McpLogging.SerilogBridge.Template,
            [ LogEventProperty(McpLogging.SerilogBridge.EventProperty, ScalarValue ev) ]
        )


    let jsonLine (logEvent: LogEvent) =
        use writer = new StringWriter()

        let renderer = McpLogging.EventFormat.Renderer McpLogging.EventFormat.formatMessage

        (McpLogging.EventFormat.JsonLines renderer :> ITextFormatter).Format(logEvent, writer)

        writer.ToString()


    let textOf (line: string) =
        use doc = JsonDocument.Parse line
        doc.RootElement.GetProperty("Text").GetString()


    let eventTypeOf (line: string) =
        use doc = JsonDocument.Parse line
        doc.RootElement.GetProperty("EventType").GetString()


    /// What the production sink configuration writes to its file for the events logged.
    let fileLinesOf (events: Event list) =
        let path = Path.Combine(Path.GetTempPath(), $"genpres_mcp_test_{Guid.NewGuid():N}.log")

        try
            let serilogLogger = McpLogging.buildLoggerAt path Level.Debug
            let logger = serilogLogger :> Serilog.ILogger |> McpLogging.SerilogBridge.toLogger

            for ev in events do
                logger.Log ev

            // disposing flushes both queues
            (serilogLogger :> IDisposable).Dispose()

            if File.Exists path then File.ReadAllLines path else [||]
        finally
            if File.Exists path then
                File.Delete path


    let loggingTests =
        testList
            "logging"
            [
                test "the JSON line of a tool call is pinned, tools read it" {
                    let exp =
                        "{\"@t\":\"2026-09-21T19:40:03.0000000+02:00\",\"@l\":\"Information\","
                        + "\"EventType\":\"ToolCallCompleted\","
                        + "\"Text\":\"tool get_formulary completed in 12.5 ms\"}\n"

                    McpMessage.ToolCallCompleted("get_formulary", 12.5)
                    |> eventOf Level.Informative
                    |> logEventOf
                    |> jsonLine
                    |> Expect.equal "the line" exp
                }

                test "the messages of a resource load give one line each, with the type of the message" {
                    let lines =
                        [ "aciclovir"; "cortison" ]
                        |> List.map (fun generic ->
                            MessageContent.create MessageKind.NoDoseType [ generic; "ORAAL" ] ""
                            |> FormMessage.Warning
                        )
                        |> FormLogging.LoadMessages
                        :> IMessage
                        |> eventOf Level.Warning
                        |> logEventOf
                        |> jsonLine
                        |> fun s -> s.Split('\n', StringSplitOptions.RemoveEmptyEntries)

                    lines
                    |> Array.map eventTypeOf
                    |> Expect.equal "the type of each message" [| "Warning"; "Warning" |]

                    let lines = lines |> Array.map textOf

                    lines
                    |> Expect.equal
                        "one line per message"
                        [|
                            "Dose rules without a dose type: aciclovir, ORAAL"
                            "Dose rules without a dose type: cortison, ORAAL"
                        |]

                    lines
                    |> Array.exists (fun l -> l.Contains "cannot format")
                    |> Expect.isFalse "no line says cannot format"
                }

                test "every MCP message is rendered, not refused" {
                    [
                        McpMessage.ServerStarted "stdio" :> IMessage, "MCP server started on stdio"
                        McpMessage.ToolCallStarted("t", [| "a"; "b" |]), "tool t started with arguments: a, b"
                        McpMessage.ToolCallFailed("t", 3., "no rule"), "tool t failed after 3.0 ms: no rule"
                    ]
                    |> List.iter (fun (msg, exp) ->
                        msg
                        |> eventOf Level.Informative
                        |> logEventOf
                        |> jsonLine
                        |> textOf
                        |> Expect.equal "the text" exp
                    )
                }

                test "the production sink configuration writes one line per event, in order" {
                    [
                        McpMessage.ToolCallStarted("t", [||]) :> IMessage
                        McpMessage.ToolCallCompleted("t", 1.)
                    ]
                    |> List.map (eventOf Level.Informative)
                    |> fileLinesOf
                    |> Array.map textOf
                    |> Expect.equal "two lines" [| "tool t started with arguments: "; "tool t completed in 1.0 ms" |]
                }
            ]


    module GenOrderToolsTests =

        open Informedica.GenForm.Lib.Resources
        open Informedica.MCP.Lib.GenOrderTools

        let private emptyInput =
            {
                AgeYears = Some 2
                AgeMonths = None
                AgeWeeks = None
                AgeDays = None
                WeightKg = None
                HeightCm = None
                Sex = None
                Department = None
                Generic = Some "paracetamol"
                Indication = None
                Route = None
                Form = None
            }

        /// A provider that must never be called. Used to prove that createOrderContext and
        /// getOrderScenarios refuse before reaching the resource layer when the input is no
        /// patient — not just that requireAgeOrMeasures alone reports an error, which would
        /// still pass if either function stopped calling the shared guard.
        let private unusedProvider: IResourceProvider = Unchecked.defaultof<_>

        let tests =
            testList
                "requireAgeOrMeasures"
                [
                    test "an age alone is Ok" { emptyInput |> requireAgeOrMeasures |> Expect.isOk "should be Ok" }

                    test "both measures without an age are Ok" {
                        { emptyInput with
                            AgeYears = None
                            WeightKg = Some 12.0
                            HeightCm = Some 86.0
                        }
                        |> requireAgeOrMeasures
                        |> Expect.isOk "should be Ok"
                    }

                    test "one measure without an age is Error" {
                        { emptyInput with
                            AgeYears = None
                            WeightKg = Some 12.0
                        }
                        |> requireAgeOrMeasures
                        |> Expect.isError "should be Error"
                    }

                    test "nothing is Error" {
                        { emptyInput with AgeYears = None }
                        |> requireAgeOrMeasures
                        |> Expect.isError "should be Error"
                    }

                    test "createOrderContext refuses before touching the provider when the input is no patient" {
                        { emptyInput with AgeYears = None }
                        |> createOrderContext today unusedProvider
                        |> Expect.isError "should refuse without evaluating"
                    }

                    test "getFilterOptions refuses before touching the provider when the input is no patient" {
                        {
                            Generic = Some "paracetamol"
                            Indication = None
                            Route = None
                            Form = None
                            AgeYears = None
                            AgeMonths = None
                            AgeWeeks = None
                            AgeDays = None
                            WeightKg = Some 12.0
                            HeightCm = None
                        }
                        |> getFilterOptions today unusedProvider
                        |> Expect.isError "should refuse without building the options"
                    }

                    test "getOrderScenarios refuses before touching the provider when the input is no patient" {
                        { emptyInput with
                            AgeYears = None
                            HeightCm = Some 86.0
                        }
                        |> getOrderScenarios today unusedProvider
                        |> Expect.isError "should refuse without evaluating"
                    }
                ]


    module EstimateFixtures =

        /// Two tables, one row per sex at two years: a boy of two is twelve kilograms and 87
        /// centimetres, a girl eleven and 86. The neonatal sheets hold only their header, since
        /// every sheet must be there.
        let rows: Map<string, string[][]> =
            Map
                [
                    "norm_weight",
                    [|
                        [| "sex"; "age"; "p3"; "mean"; "p97" |]
                        [| "M"; "2"; "10"; "12"; "14" |]
                        [| "F"; "2"; "9"; "11"; "13" |]
                    |]
                    "norm_height",
                    [|
                        [| "sex"; "age"; "p3"; "mean"; "p97" |]
                        [| "M"; "2"; "80"; "87"; "94" |]
                        [| "F"; "2"; "79"; "86"; "93" |]
                    |]
                    "norm_weight_neo", [| [| "sex"; "age"; "p3"; "mean"; "p97" |] |]
                    "norm_height_neo", [| [| "sex"; "age"; "p3"; "mean"; "p97" |] |]
                ]


        /// The tables GenCORE parses from rows, as the registry holds them: none when they do
        /// not parse.
        let tablesOf rows =
            rows
            |> Informedica.GenCore.Lib.Patients.NormalValueTables.ofRows
            |> Result.toOption


        /// The patient that buildPatient builds from the input; fails the test when the input is refused.
        let patientOf provider input =
            input
            |> GenOrderTools.buildPatient today provider
            |> Expect.wantOk "the patient is built"


    module CheckDepartmentTests =

        open Informedica.GenForm.Lib.Resources
        open Informedica.GenOrder.Lib
        open Informedica.MCP.Lib.GenOrderTools
        module GenFormTypes = Informedica.GenForm.Lib.Types

        /// The departments the tests prescribe for, named by rules.
        let private departments = distinctNames [ Some "NEO"; Some "ICC" ]

        /// A provider that answers the departments and nothing else: a test that reaches any
        /// rule raises, so a refusal proves that the guard ran before the rules were read.
        let private departmentsOnly: IResourceProvider =
            { new IResourceProvider with
                member _.Get(key: ResourceKey<'T>) : 'T =
                    if key.Name = Keys.normalValueTables.Name then
                        box (EstimateFixtures.rows |> EstimateFixtures.tablesOf) :?> 'T
                    elif key.Name = Keys.calculationWeightsAndHeights.Name then
                        box CalculationWeightsAndHeightsFixture.calc :?> 'T
                    elif key.Name = Keys.egfrBandOptions.Name then
                        box ([]: CoreEGFRBandOption list) :?> 'T
                    elif key.Name = Keys.isAdditive.Name then
                        box (fun (_: string) -> false) :?> 'T
                    elif key.Name = Keys.productPredilutions.Name then
                        box Array.empty<GenFormTypes.ProductPredilution> :?> 'T
                    else
                        raise (System.Collections.Generic.KeyNotFoundException key.Name)

                member _.GetData() = raise (NotImplementedException())
                member _.GetUnitMappings() = raise (NotImplementedException())
                member _.GetRouteMappings() = raise (NotImplementedException())
                member _.GetValidForms() = raise (NotImplementedException())
                member _.GetFormRoutes() = raise (NotImplementedException())
                member _.GetFormularyProducts() = raise (NotImplementedException())
                member _.GetReconstitution() = raise (NotImplementedException())
                member _.GetParenteralMeds() = raise (NotImplementedException())
                member _.GetEnteralFeeding() = raise (NotImplementedException())
                member _.GetProducts() = raise (NotImplementedException())
                member _.GetDoseRules() = raise (NotImplementedException())
                member _.GetSolutionRules() = raise (NotImplementedException())
                member _.GetRenalRules() = raise (NotImplementedException())
                member _.GetTotals() = raise (NotImplementedException())
                member _.GetGStandProvider() = raise (NotImplementedException())
                member _.GetDepartments() = departments
                member _.GetLocations() = [||]
                member _.GetResourceInfo() = raise (NotImplementedException())
            }

        /// A provider that answers the departments and no rule at all, so an evaluation that
        /// passes the guards is refused by the domain for lack of rules and by nothing else.
        let emptyRules: IResourceProvider =
            { new IResourceProvider with
                member _.Get(key: ResourceKey<'T>) : 'T =
                    if key.Name = Keys.normalValueTables.Name then
                        box (EstimateFixtures.rows |> EstimateFixtures.tablesOf) :?> 'T
                    elif key.Name = Keys.calculationWeightsAndHeights.Name then
                        box CalculationWeightsAndHeightsFixture.calc :?> 'T
                    elif key.Name = Keys.egfrBandOptions.Name then
                        box ([]: CoreEGFRBandOption list) :?> 'T
                    elif key.Name = Keys.isAdditive.Name then
                        box (fun (_: string) -> false) :?> 'T
                    elif key.Name = Keys.productPredilutions.Name then
                        box Array.empty<GenFormTypes.ProductPredilution> :?> 'T
                    else
                        raise (System.Collections.Generic.KeyNotFoundException key.Name)

                member _.GetData() = raise (NotImplementedException())
                member _.GetUnitMappings() = raise (NotImplementedException())
                member _.GetRouteMappings() = [||]
                member _.GetValidForms() = raise (NotImplementedException())
                member _.GetFormRoutes() = raise (NotImplementedException())
                member _.GetFormularyProducts() = raise (NotImplementedException())
                member _.GetReconstitution() = [||]
                member _.GetParenteralMeds() = raise (NotImplementedException())
                member _.GetEnteralFeeding() = raise (NotImplementedException())
                member _.GetProducts() = raise (NotImplementedException())
                member _.GetDoseRules() = [||]
                member _.GetSolutionRules() = [||]
                member _.GetRenalRules() = [||]
                member _.GetTotals() = raise (NotImplementedException())
                member _.GetGStandProvider() = raise (NotImplementedException())
                member _.GetDepartments() = departments
                member _.GetLocations() = [||]
                member _.GetResourceInfo() = raise (NotImplementedException())
            }

        /// A provider that must never be called.
        let private unusedProvider: IResourceProvider = Unchecked.defaultof<_>

        let private measured: CreateOrderContextInput =
            {
                AgeYears = Some 2
                AgeMonths = None
                AgeWeeks = None
                AgeDays = None
                WeightKg = Some 12.0
                HeightCm = Some 86.0
                Sex = None
                Department = None
                Generic = Some "paracetamol"
                Indication = None
                Route = None
                Form = None
            }

        let tests =
            testList
                "checkDepartment"
                [
                    test "the names are the ones the rules name, sorted" {
                        departments |> Expect.equal "the names" [| "ICC"; "NEO" |]
                    }

                    test "no department is Ok and stays none, so only the rules without a department apply" {
                        measured
                        |> checkDepartment departments
                        |> Expect.equal "unchanged" (Ok measured)
                    }

                    test "a department the rules name is Ok as given" {
                        { measured with Department = Some "NEO" }
                        |> checkDepartment departments
                        |> Result.map _.Department
                        |> Expect.equal "NEO" (Ok(Some "NEO"))
                    }

                    test "a department in another case is Ok as the rules spell it" {
                        { measured with Department = Some "neo" }
                        |> checkDepartment departments
                        |> Result.map _.Department
                        |> Expect.equal "NEO" (Ok(Some "NEO"))
                    }

                    test "a department with spaces around it is Ok trimmed" {
                        { measured with Department = Some " icc " }
                        |> checkDepartment departments
                        |> Result.map _.Department
                        |> Expect.equal "ICC" (Ok(Some "ICC"))
                    }

                    test "a department the rules do not name is refused, naming the ones they do" {
                        match { measured with Department = Some "PICU" } |> checkDepartment departments with
                        | Ok _ -> failtest "should refuse"
                        | Error msg ->
                            msg |> Expect.stringContains "names the input" "'PICU'"
                            msg |> Expect.stringContains "names the known" "ICC, NEO"
                    }

                    test "when the rules spell a name in two cases, the spelling given wins" {
                        let both = distinctNames [ Some "NEO"; Some "neo" ]

                        { measured with Department = Some "neo" }
                        |> checkDepartment both
                        |> Result.map _.Department
                        |> Expect.equal "neo as given" (Ok(Some "neo"))
                    }

                    test "when the rules spell a name in two cases, a third case is refused" {
                        let both = distinctNames [ Some "NEO"; Some "neo" ]

                        { measured with Department = Some "Neo" }
                        |> checkDepartment both
                        |> Expect.isError "ambiguous, so refused"
                    }

                    test "an empty department is refused, not taken as none" {
                        { measured with Department = Some "" }
                        |> checkDepartment departments
                        |> Expect.isError "should refuse"
                    }

                    test "the checked department is the one the patient is built with" {
                        { measured with Department = Some "neo" }
                        |> checkDepartment departments
                        |> Result.bind (buildPatient today departmentsOnly)
                        |> Result.map Patient.getDepartment
                        |> Expect.equal "NEO on the patient" (Ok(Some "NEO"))
                    }

                    test "evaluateOrderContext with an accepted department reaches the rules" {
                        // no rule at all is loaded, so the evaluation stops for lack of rules:
                        // the domain's refusal, not the department's, which proves the guard
                        // let the department through and the patient was built with it
                        { measured with Department = Some "neo" }
                        |> evaluateOrderContext today emptyRules
                        |> Result.mapError (fun msg -> msg.Contains "Unknown department")
                        |> Expect.equal "refused for lack of rules, not for the department" (Error false)
                    }

                    test "evaluateOrderContext gives the reason of the refusal" {
                        measured
                        |> evaluateOrderContext today emptyRules
                        |> Result.mapError _.StartsWith("Failed to evaluate order context: no dose rule")
                        |> Expect.equal "the reason of the refusal" (Error true)
                    }

                    test "applyFilters sets each of the four filters on its own field" {
                        let input =
                            { measured with
                                Generic = Some "paracetamol"
                                Indication = Some "pijn"
                                Route = Some "oraal"
                                Form = Some "drank"
                            }

                        let filter =
                            input
                            |> EstimateFixtures.patientOf departmentsOnly
                            |> OrderContext.create OrderLogging.noOp emptyRules
                            |> applyFilters input
                            |> _.Filter

                        (filter.Generic, filter.Indication, filter.Route, filter.Form)
                        |> Expect.equal
                            "each filter on its own field"
                            (Some "paracetamol", Some "pijn", Some "oraal", Some "drank")
                    }

                    test "applyFilters leaves out the filters the input does not name" {
                        let ctx =
                            measured
                            |> EstimateFixtures.patientOf departmentsOnly
                            |> OrderContext.create OrderLogging.noOp emptyRules

                        let filter = ctx |> applyFilters { measured with Generic = None } |> _.Filter

                        (filter.Generic, filter.Indication, filter.Route, filter.Form)
                        |> Expect.equal
                            "as the fresh context has them"
                            (ctx.Filter.Generic, ctx.Filter.Indication, ctx.Filter.Route, ctx.Filter.Form)
                    }

                    test "getFilterOptions with a weight and a height and no age reaches the rules" {
                        // no rule at all is loaded, so every option list is empty: an answer, not a
                        // refusal, which proves both measures passed the guard and reached the provider
                        {
                            Generic = Some "paracetamol"
                            Indication = None
                            Route = None
                            Form = None
                            AgeYears = None
                            AgeMonths = None
                            AgeWeeks = None
                            AgeDays = None
                            WeightKg = Some 12.0
                            HeightCm = Some 86.0
                        }
                        |> getFilterOptions today emptyRules
                        |> Result.map (fun o -> o.Generics, o.Routes, o.Indications, o.Forms, o.DoseTypes)
                        |> Expect.equal "the options, all empty" (Ok([||], [||], [||], [||], [||]))
                    }

                    test "evaluateOrderContext refuses an unknown department before reading any rule" {
                        { measured with Department = Some "PICU" }
                        |> evaluateOrderContext today departmentsOnly
                        |> Expect.isError "should refuse without evaluating"
                    }

                    test "evaluateOrderContext refuses no patient before touching the provider" {
                        { measured with
                            AgeYears = None
                            HeightCm = None
                            Department = Some "PICU"
                        }
                        |> evaluateOrderContext today unusedProvider
                        |> Result.mapError (fun msg -> msg.Contains "HeightCm")
                        |> Expect.equal "the patient, not the department" (Error true)
                    }
                ]


    module EstimateTests =

        open Informedica.GenForm.Lib.Resources
        open Informedica.GenOrder.Lib
        open Informedica.GenOrder.Lib.Patient.AgeParts
        open Informedica.MCP.Lib.GenOrderTools
        module GenFormTypes = Informedica.GenForm.Lib.Types

        module CoreWeight = Informedica.GenCore.Lib.Patients.Weight
        module CoreHeight = Informedica.GenCore.Lib.Patients.Height
        module CoreWeightValue = Informedica.GenCore.Lib.Patients.WeightValue
        module CoreHeightValue = Informedica.GenCore.Lib.Patients.HeightValue
        module CoreSource = Informedica.GenCore.Lib.Patients.Source
        module Api = Informedica.GenForm.Lib.Api

        type CoreGender = Informedica.GenCore.Lib.Patients.Gender


        let private weightMeasured (pat: PatientData) = pat.Weight |> CoreWeight.isMeasured

        let private heightMeasured (pat: PatientData) = pat.Height |> CoreHeight.isMeasured

        let private kg = CoreWeightValue.weightInKg >> Some

        let private gram = CoreWeightValue.weightInGram >> Some

        let private cm = CoreHeightValue.heightInCm >> Some

        /// A provider that answers the given normal-value rows and the departments and nothing
        /// else: an evaluation that reaches a rule raises, so a refusal proves the guard ran first.
        let private withRows (rows: Map<string, string[][]>) : IResourceProvider =
            let departments = distinctNames []

            { new IResourceProvider with
                member _.Get(key: ResourceKey<'T>) : 'T =
                    if key.Name = Keys.normalValueTables.Name then
                        box (rows |> EstimateFixtures.tablesOf) :?> 'T
                    elif key.Name = Keys.calculationWeightsAndHeights.Name then
                        box CalculationWeightsAndHeightsFixture.calc :?> 'T
                    elif key.Name = Keys.egfrBandOptions.Name then
                        box ([]: CoreEGFRBandOption list) :?> 'T
                    elif key.Name = Keys.isAdditive.Name then
                        box (fun (_: string) -> false) :?> 'T
                    elif key.Name = Keys.productPredilutions.Name then
                        box Array.empty<GenFormTypes.ProductPredilution> :?> 'T
                    else
                        raise (System.Collections.Generic.KeyNotFoundException key.Name)

                member _.GetData() = raise (NotImplementedException())
                member _.GetUnitMappings() = raise (NotImplementedException())
                member _.GetRouteMappings() = raise (NotImplementedException())
                member _.GetValidForms() = raise (NotImplementedException())
                member _.GetFormRoutes() = raise (NotImplementedException())
                member _.GetFormularyProducts() = raise (NotImplementedException())
                member _.GetReconstitution() = raise (NotImplementedException())
                member _.GetParenteralMeds() = raise (NotImplementedException())
                member _.GetEnteralFeeding() = raise (NotImplementedException())
                member _.GetProducts() = raise (NotImplementedException())
                member _.GetDoseRules() = raise (NotImplementedException())
                member _.GetSolutionRules() = raise (NotImplementedException())
                member _.GetRenalRules() = raise (NotImplementedException())
                member _.GetTotals() = raise (NotImplementedException())
                member _.GetGStandProvider() = raise (NotImplementedException())
                member _.GetDepartments() = departments
                member _.GetLocations() = [||]
                member _.GetResourceInfo() = raise (NotImplementedException())
            }

        let private tablesOnly = withRows EstimateFixtures.rows

        /// The tables not loaded: the resource's fallback, empty rows.
        let private noTables = withRows Map.empty

        /// The tables loaded with the boys' rows alone.
        let private boysOnly =
            EstimateFixtures.rows
            |> Map.map (fun _ rows -> rows |> Array.filter (fun r -> r[0] <> "F"))
            |> withRows

        let private ageAlone: CreateOrderContextInput =
            {
                AgeYears = Some 2
                AgeMonths = None
                AgeWeeks = None
                AgeDays = None
                WeightKg = None
                HeightCm = None
                Sex = Some "male"
                Department = None
                Generic = None
                Indication = None
                Route = None
                Form = None
            }

        let tests =
            testList
                "the estimate at the MCP host"
                [
                    test "an age and a sex alone build a patient with the weight and height the client shows" {
                        let pat = ageAlone |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getWeight,
                         pat |> Patient.getHeight,
                         pat |> weightMeasured,
                         pat |> heightMeasured)
                        |> Expect.equal
                            "twelve kilograms, 87 centimetres, estimated"
                            (gram 12000m, cm 87m, false, false)
                    }

                    test "a measure given stays measured, the other estimated" {
                        let pat = { ageAlone with WeightKg = Some 14.0 } |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getWeight,
                         pat |> weightMeasured,
                         pat |> Patient.getHeight,
                         pat |> heightMeasured)
                        |> Expect.equal "fourteen measured, 87 estimated" (kg 14m, true, cm 87m, false)
                    }

                    test "both measures given, nothing is estimated" {
                        let pat =
                            { ageAlone with
                                WeightKg = Some 14.0
                                HeightCm = Some 90.0
                            }
                            |> EstimateFixtures.patientOf tablesOnly

                        (pat |> weightMeasured, pat |> heightMeasured)
                        |> Expect.equal "measured" (true, true)
                    }

                    test "no sex: the estimate is the average of the two, as the client's" {
                        { ageAlone with Sex = None }
                        |> EstimateFixtures.patientOf tablesOnly
                        |> Patient.getWeight
                        |> Expect.equal "eleven and a half kilograms" (gram 11500m)
                    }

                    test "without an age nothing is estimated" {
                        let pat = { ageAlone with AgeYears = None } |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getWeight, pat |> Patient.getHeight)
                        |> Expect.equal "none" (None, None)
                    }

                    test "a child's age alone while the tables are not loaded is refused, naming the weight" {
                        ageAlone
                        |> evaluateOrderContext today noTables
                        |> Expect.equal "refused before the rules" (Error(noEstimate [ "WeightKg" ]))
                    }

                    test "a child with a weight and no height while the tables are not loaded passes the check" {
                        { ageAlone with WeightKg = Some 14.0 }
                        |> validPatient today noTables
                        |> Result.isOk
                        |> Expect.isTrue "passes"
                    }

                    test "an adult without a weight and a height while the tables are not loaded passes the check" {
                        { ageAlone with AgeYears = Some 40 }
                        |> validPatient today noTables
                        |> Result.isOk
                        |> Expect.isTrue "passes"
                    }

                    test "an adult of 40 gets no estimate" {
                        let pat = { ageAlone with AgeYears = Some 40 } |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getWeight, pat |> Patient.getHeight)
                        |> Expect.equal "none" (None, None)
                    }

                    test "without the tables nothing is estimated" {
                        ageAlone
                        |> EstimateFixtures.patientOf noTables
                        |> Patient.getWeight
                        |> Expect.isNone "no weight"
                    }

                    test "the age, the gender and the department are on the patient" {
                        let pat =
                            { ageAlone with Department = Some "NEO" }
                            |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getAge, pat |> Patient.getGender, pat |> Patient.getDepartment)
                        |> Expect.equal "two years, a boy, the NEO" ([ Years 2 ], CoreGender.Male, Some "NEO")
                    }

                    test "the measured and the estimated weight and height have no date" {
                        let pat = { ageAlone with WeightKg = Some 14.0 } |> EstimateFixtures.patientOf tablesOnly

                        (pat.Weight.Calculation |> Option.map (CoreSource.value >> _.Date),
                         pat.Height.Calculation |> Option.map (CoreSource.value >> _.Date))
                        |> Expect.equal "no dates" (Some None, Some None)
                    }

                    test "the body surface area is calculated from the weight and the height" {
                        { ageAlone with
                            WeightKg = Some 14.0
                            HeightCm = Some 90.0
                        }
                        |> EstimateFixtures.patientOf tablesOnly
                        |> _.BodySurfaceArea
                        |> Expect.isSome "a body surface area"
                    }

                    test "a weight outside the bounds is refused" {
                        { ageAlone with WeightKg = Some 1000.0 }
                        |> buildPatient today tablesOnly
                        |> Expect.isError "1000 kg"
                    }

                    test "the tables loaded without a row for the sex are refused the same way" {
                        { ageAlone with Sex = Some "female" }
                        |> evaluateOrderContext today boysOnly
                        |> Result.mapError (fun m -> m.Contains "hold no row")
                        |> Expect.equal "named as a missing row too" (Error true)
                    }

                    test "the patient data resources are the tables, the calculation values and the eGFR bands" {
                        (tablesOnly |> Api.getPatientDataResources |> Option.map _.EGFRBandOptions,
                         noTables |> Api.getPatientDataResources)
                        |> Expect.equal "the resources, none without the tables" (Some [], None)
                    }

                    test "a weight given is rounded to the calculation weights and stays measured" {
                        let pat = { ageAlone with WeightKg = Some 12.34 } |> EstimateFixtures.patientOf tablesOnly

                        (pat |> Patient.getWeight, pat |> weightMeasured)
                        |> Expect.equal "12.5 kg measured" (gram 12500m, true)
                    }

                    test "the weight and height given are kept as given, in kg and in cm without a date" {
                        let pat =
                            { ageAlone with
                                WeightKg = Some 12.34
                                HeightCm = Some 87.5
                            }
                            |> EstimateFixtures.patientOf tablesOnly

                        (pat.Weight.Actual |> List.map (fun w -> w.Date, Some w.Weight),
                         pat.Height.Actual |> List.map (fun h -> h.Date, Some h.Height))
                        |> Expect.equal "12.34 kg and 87.5 cm" ([ (None, kg 12.34m) ], [ (None, cm 87.5m) ])
                    }

                    test "the answer gives the weight GenCORE uses, rounded or estimated" {
                        ({ ageAlone with WeightKg = Some 12.34 }
                         |> EstimateFixtures.patientOf tablesOnly
                         |> patientWeightKg,
                         ageAlone |> EstimateFixtures.patientOf tablesOnly |> patientWeightKg)
                        |> Expect.equal "12.5 kg given, 12 kg estimated" (Some 12.5, Some 12.0)
                    }

                    test "the age parts are read together and reported as GenCORE completed them" {
                        { ageAlone with
                            AgeYears = Some 1
                            AgeMonths = Some 6
                            AgeWeeks = Some 2
                            AgeDays = Some 3
                        }
                        |> EstimateFixtures.patientOf tablesOnly
                        |> patientAge
                        |> Expect.equal "1 year, 6 months, 2 weeks, 3 days" (Some 1, Some 6, Some 2, Some 3)
                    }

                    test "months beyond 11 are refused with the GenCORE message" {
                        { ageAlone with
                            AgeYears = None
                            AgeMonths = Some 24
                        }
                        |> buildPatient today tablesOnly
                        |> Result.mapError _.Contains("Months")
                        |> Expect.equal "refused" (Error true)
                    }

                    test "any age part alone is an age" {
                        { ageAlone with
                            AgeYears = None
                            AgeDays = Some 3
                        }
                        |> requireAgeOrMeasures
                        |> Expect.isOk "an age"
                    }
                ]


    module RefusalTests =

        open Informedica.GenForm.Lib.Resources
        open Informedica.GenOrder.Lib
        open Informedica.MCP.Lib.GenOrderTools
        module GenFormTypes = Informedica.GenForm.Lib.Types

        /// The vancomycin rule without a diluent, with the growth tables the tool reads for the
        /// patient, here empty because the input gives the weight and the height.
        type UndilutedVancomycin() =
            inherit OrderPlanTests.UndilutedVancomycin()

            interface IResourceProvider with
                member _.Get(key: ResourceKey<'T>) : 'T =
                    if key.Name = Keys.normalValueTables.Name then
                        box (None: Informedica.GenCore.Lib.Patients.NormalValueTables option) :?> 'T
                    elif key.Name = Keys.calculationWeightsAndHeights.Name then
                        box CalculationWeightsAndHeightsFixture.calc :?> 'T
                    elif key.Name = Keys.egfrBandOptions.Name then
                        box ([]: CoreEGFRBandOption list) :?> 'T
                    elif key.Name = Keys.isAdditive.Name then
                        box (fun (_: string) -> false) :?> 'T
                    elif key.Name = Keys.productPredilutions.Name then
                        box Array.empty<GenFormTypes.ProductPredilution> :?> 'T
                    else
                        raise (System.Collections.Generic.KeyNotFoundException key.Name)

                // the department of the vancomycin rule
                member _.GetDepartments() = distinctNames [ Some "ICK" ]
                member _.GetLocations() = [||]


        let refusals =
            [
                Refusal.NoDoseRules
                Refusal.NoDoseRulesForPatient
                Refusal.NoProducts
                Refusal.MeasurementMissing
                Refusal.NoDiluent
                Refusal.NotSolved
                Refusal.NoAdjustedDose
            ]

        let tests =
            testList
                "the order context tools answer a refusal with its reason"
                [
                    test "a value evaluated is answered as it is" {
                        Evaluated 1 |> refusedAsError |> Expect.equal "the value" (Ok 1)
                    }

                    testList
                        "a refusal is an error, with the prefix of an evaluation that failed"
                        [
                            for refusal in refusals do
                                test $"%A{refusal}" {
                                    Refused(1, refusal)
                                    |> refusedAsError
                                    |> Result.mapError _.StartsWith("Failed to evaluate order context: ")
                                    |> Expect.equal "the prefix" (Error true)
                                }
                        ]

                    test "each refusal has a reason of its own" {
                        refusals
                        |> List.map refusalReason
                        |> List.distinct
                        |> List.length
                        |> Expect.equal "as many reasons as refusals" refusals.Length
                    }

                    test "a medication without its diluent is not an empty success" {
                        Refused(1, Refusal.NoDiluent)
                        |> refusedAsError
                        |> Result.mapError _.Contains("given undiluted")
                        |> Expect.equal "says the medication is given undiluted" (Error true)
                    }

                    test "the undiluted reason does not say a diluent is missing" {
                        let reason = refusalReason Refusal.NoDiluent

                        [ "diluent"; "formulary"; "solution rule"; "must be diluted" ]
                        |> List.filter reason.Contains
                        |> Expect.isEmpty "no missing-diluent framing"
                    }

                    test "a medication without its diluent is an error through the tool path" {
                        {
                            AgeYears = Some 40
                            AgeMonths = None
                            AgeWeeks = None
                            AgeDays = None
                            WeightKg = Some 70.0
                            HeightCm = Some 175.0
                            Sex = None
                            Department = Some "ICK"
                            Generic = Some "vancomycine"
                            Indication = Some "infectie"
                            Route = None
                            Form = None
                        }
                        |> evaluateOrderContext today (UndilutedVancomycin())
                        |> Result.mapError _.Contains("given undiluted")
                        |> Expect.equal "says the medication is given undiluted" (Error true)
                    }
                ]


    module ToJsonResultTests =

        open ModelContextProtocol.Protocol

        let textOfResult (r: CallToolResult) =
            r.Content
            |> Seq.map (fun c -> (c :?> TextContentBlock).Text)
            |> String.concat ""

        let isErrorOf (r: CallToolResult) = r.IsError |> Option.ofNullable |> Option.defaultValue false

        let tests =
            testList
                "toJsonResult"
                [
                    test "an Ok value is JSON text and no failure" {
                        let r = McpHelpers.toJsonResult (Ok {| Generic = "paracetamol" |})

                        r |> isErrorOf |> Expect.isFalse "an answer is not flagged"

                        r
                        |> textOfResult
                        |> Expect.stringContains "the value is serialized" "paracetamol"
                    }

                    test "an Error is its message and flagged as a failure" {
                        let r = McpHelpers.toJsonResult (Result<int, string>.Error "no age")

                        r |> isErrorOf |> Expect.isTrue "a refusal is flagged"

                        r |> textOfResult |> Expect.equal "the message is the text" "no age"
                    }
                ]


    module FilterOptionsToolTests =

        open System
        open ToJsonResultTests

        let private noRules = CheckDepartmentTests.emptyRules

        let tests =
            testList
                "get_order_context_filter_options"
                [
                    test "a weight and a height and no age answer with options" {
                        GenOrderMcpTools.SetProvider noRules

                        let r =
                            GenOrderMcpTools.GetFilterOptions(
                                "paracetamol",
                                null,
                                null,
                                null,
                                Nullable(),
                                Nullable(),
                                Nullable(),
                                Nullable(),
                                Nullable 12.0,
                                Nullable 86.0
                            )

                        r |> isErrorOf |> Expect.isFalse "an answer is not flagged"

                        r
                        |> textOfResult
                        |> Expect.stringContains "the options are serialized" "\"Generics\""
                    }

                    test "a weight without a height or an age is refused, naming the height" {
                        GenOrderMcpTools.SetProvider noRules

                        let r =
                            GenOrderMcpTools.GetFilterOptions(
                                "paracetamol",
                                null,
                                null,
                                null,
                                Nullable(),
                                Nullable(),
                                Nullable(),
                                Nullable(),
                                Nullable 12.0,
                                Nullable()
                            )

                        r |> isErrorOf |> Expect.isTrue "a refusal is flagged"

                        r
                        |> textOfResult
                        |> Expect.stringContains "the refusal names the missing measure" "HeightCm"
                    }
                ]


    /// The tools as a client reaches them: a real server and client joined by in-memory pipes, so the
    /// SDK binds the JSON arguments to the method parameters, as it does over stdio.
    module SdkInvocationTests =

        open System.Collections.Generic
        open System.IO.Pipelines
        open System.Threading
        open ModelContextProtocol.Client
        open ModelContextProtocol.Protocol
        open ModelContextProtocol.Server

        let methodsOf (t: Type) =
            t.GetMethods()
            |> Array.filter (fun m -> m.GetCustomAttributes(typeof<McpServerToolAttribute>, false).Length > 0)

        let createTool (m: System.Reflection.MethodInfo) =
            McpServerTool.Create(m, (null: obj), McpServerToolCreateOptions())

        let allTools =
            lazy
                ([ typeof<GenFormMcpTools>; typeof<GenOrderMcpTools> ]
                 |> List.collect (methodsOf >> List.ofArray)
                 |> List.map createTool)

        /// The names of the parameters a client sees as required in the tool's input schema.
        let requiredOf (tool: McpServerTool) =
            match tool.ProtocolTool.InputSchema.TryGetProperty "required" with
            | true, req -> [ for e in req.EnumerateArray() -> e.GetString() ]
            | false, _ -> []

        /// The time after which a call that hangs is stopped. A slow machine does not reach it.
        let hangLimit = TimeSpan.FromMinutes 5.

        /// Starts a server with the GenORDER tools and calls the tool with the given arguments.
        let callTool name args =
            task {
                GenOrderMcpTools.SetProvider CheckDepartmentTests.emptyRules

                let clientToServer = Pipe()
                let serverToClient = Pipe()
                use cts = new CancellationTokenSource(hangLimit)

                let options = McpServerOptions()
                options.ToolCollection <- McpServerPrimitiveCollection<McpServerTool>()

                for t in allTools.Value do
                    options.ToolCollection.Add t

                let transport =
                    StreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())

                use server = McpServer.Create(transport, options)
                let serverRun = server.RunAsync cts.Token

                let clientTransport =
                    StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream())

                let! result =
                    task {
                        use! client = McpClient.CreateAsync(clientTransport, cancellationToken = cts.Token)

                        return! client.CallToolAsync(name, dict args |> Dictionary, cancellationToken = cts.Token)
                    }

                cts.Cancel()

                try
                    do! serverRun
                with :? OperationCanceledException ->
                    // cancelling the token is how the server is stopped, so its run task ends cancelled
                    ()

                return result
            }

        /// Asserts the result is an answer, not a flagged error, and returns its text.
        let answerText r =
            let text = ToJsonResultTests.textOfResult r

            r
            |> ToJsonResultTests.isErrorOf
            |> Expect.isFalse $"an answer, not an error, got {text}"

            text

        let tests =
            testList
                "tool invocation through the SDK"
                [
                    testTask "get_order_context_filter_options without form and height binds and answers" {
                        let! r =
                            callTool
                                "get_order_context_filter_options"
                                [ "generic", box "paracetamol"; "ageYears", box 6; "weightKg", box 24 ]

                        r |> answerText |> Expect.stringContains "the options are serialized" "Generics"
                    }

                    testTask "get_order_context_filter_options with only an age binds and answers" {
                        let! r = callTool "get_order_context_filter_options" [ ("ageYears", box 6) ]

                        r |> answerText |> Expect.stringContains "the options are serialized" "Generics"
                    }

                    testTask "create_order_context without its optional arguments binds" {
                        let! r = callTool "create_order_context" [ ("ageYears", box 6) ]

                        // the empty rules give a summary with no scenarios, not the SDK's invocation failure
                        r
                        |> answerText
                        |> Expect.stringContains "the summary reports the scenario count" "\"ScenarioCount\": 0"
                    }

                    test "no tool of either class has a required parameter" {
                        allTools.Value
                        |> List.map (fun t -> t.ProtocolTool.Name, requiredOf t)
                        |> List.filter (snd >> List.isEmpty >> not)
                        |> Expect.isEmpty "every parameter is optional in the schema clients see"
                    }
                ]


    [<Tests>]
    let tests =
        testList
            "MCP"
            [
                testHelloWorld
                loggingTests
                GenOrderToolsTests.tests
                CheckDepartmentTests.tests
                EstimateTests.tests
                RefusalTests.tests
                ToJsonResultTests.tests
                FilterOptionsToolTests.tests
                SdkInvocationTests.tests
            ]
