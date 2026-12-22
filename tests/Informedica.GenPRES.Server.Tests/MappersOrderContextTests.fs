/// The order context mapper: the contract model's order context to the plan context's Dto and
/// back, and the wire's command verbs as the domain's commands.
module Informedica.GenPRES.Server.Tests.MappersOrderContextTests

open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL
open Informedica.GenForm.Lib
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib
// after Expecto, whose FocusState has a Normal case too
open Informedica.GenPRES.Shared.Types
open ServerApi
open Informedica.GenPRES.Server.Tests.TestTotals
open Informedica.GenPRES.Server.Tests.TestDates


module Domain = Informedica.GenOrder.Lib.OrderContext
module GenOrderTypes = Informedica.GenOrder.Lib.Types


/// A paracetamol suppository order from the test scenarios, as the contract model carries
/// it: the domain's order Dto through the order mapper.
let order: Order =
    Scenarios.pcmSupp
    |> Medication.toOrderDto Scenarios.testStart
    |> Mappers.Order.mapFromOrderToShared [| "paracetamol" |]


let scenario: OrderScenario =
    Informedica.GenPRES.Shared.Models.OrderScenario.create
        "koorts"
        "paracetamol"
        "zetpil"
        "rect"
        (Discontinuous "3-4 x/dag")
        None
        (Some "paracetamol")
        (Some "paracetamol")
        [||]
        [| "paracetamol" |]
        [| "paracetamol" |]
        [| [| Valid [| Normal "paracetamol "; Bold "240 mg"; Normal " 3 x/dag" |] |] |]
        [| [| Caution [| Normal "zetpil "; Italic "240 mg" |] |] |]
        [| [| Warning [| Normal "rectaal" |] |] |]
        order
        true
        false
        None
        false
        // the notice the server works out from the fixture order
        [ ScenarioNotice.NotPreparable ]
        [| "gpk-1" |]
        None


let context: OrderContext =
    { Informedica.GenPRES.Shared.Models.OrderContext.empty with
        Id = "c-1"
        Category = OrderCategory.Nutrition NutritionCategory.TPN
        DemoVersion = false
        Filter =
            { Informedica.GenPRES.Shared.Models.OrderContext.filter with
                Indications = [| "koorts"; "pijn" |]
                Generics = [| "paracetamol" |]
                DoseTypes = [| Discontinuous "3-4 x/dag"; Once "eenmalig" |]
                Indication = Some "koorts"
                Generic = Some "paracetamol"
                DoseType = Some(Discontinuous "3-4 x/dag")
                Diluents = [| "NaCl 0.9%" |]
                SelectedComponents = Informedica.GenPRES.Shared.Types.ComponentSelection.Selected [ "paracetamol" ]
                PickedProducts = [||]
            }
        PatientData = StubEhrPatient.contractPatient
        Scenarios = [| scenario |]
        Totals =
            [
                {
                    Item = TotalItem.Volume
                    Label = "volume"
                    Unit = "mL/kg/dag"
                    Norm = noNorm
                    Value = Valid [| Normal "100 ml" |]
                    NormText = Valid [||]
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
                {
                    Item = TotalItem.Energy
                    Label = "energie"
                    Unit = "kCal/kg/dag"
                    Norm = noNorm
                    Value = Valid [| Bold "50 kcal"; Normal "/dag" |]
                    NormText = Valid [||]
                    State = TotalState.WithinNorm
                    Source = NormSource.Standard
                }
            ]
    }


/// A main order and a supplement linked to it, as the contract model carries them, and a plan Dto
/// built from contexts by the mapper.
module LinkFixtures =

    let main =
        { context with
            Id = "c-1"
            Category = OrderCategory.Medication
        }


    let linked =
        { context with
            Id = "c-2"
            Category = OrderCategory.Nutrition NutritionCategory.EnteralSupplement
            LinkedTo = Some "c-1"
        }


    let planDto (contexts: OrderContext[]) : OrderPlan.Dto.Dto =
        {
            PatientData = context.PatientData |> ServerApi.Patient.ofModel
            Filtered = [||]
            Contexts = contexts |> Array.map OrderContextMapper.ofModel
            Totals = Totals.empty |> Totals.Dto.toDto
            Norms = [||]
        }


[<Tests>]
let tests =
    testList
        "the order context mapper"
        [
            test "L3: to the Dto and back is the identity, the demo flag the server's" {
                context
                |> OrderContextMapper.ofModel
                |> OrderContextMapper.toModel false
                |> Expect.equal "the same context" context

                (context |> OrderContextMapper.ofModel |> OrderContextMapper.toModel true).DemoVersion
                |> Expect.isTrue "demo as the server says"
            }

            for link in [ Some "c-0"; None ] do
                test $"the link %A{link} goes to the Dto and back" {
                    let linked = { context with LinkedTo = link }
                    let dto = linked |> OrderContextMapper.ofModel

                    dto.LinkedTo |> Expect.equal "the Dto carries the link" link

                    dto
                    |> OrderContextMapper.toModel false
                    |> Expect.equal "the same context" linked
                }

            test "the domain reads the link the mapper writes in a context" {
                LinkFixtures.linked
                |> OrderContextMapper.ofModel
                |> PlanContext.Dto.fromDto readAt
                |> Result.map _.LinkedTo
                |> Expect.equal "the main order's id" (Ok(Some "c-1"))
            }

            test "the domain reads the links the mapper writes in a plan" {
                [| LinkFixtures.main; LinkFixtures.linked |]
                |> LinkFixtures.planDto
                |> OrderPlan.Dto.fromDto readAt
                |> Result.map (_.Contexts >> Array.map (fun c -> c.Id, c.LinkedTo))
                |> Expect.equal "the links" (Ok [| "c-1", None; "c-2", Some "c-1" |])
            }

            test "a plan from the wire with a link to a context not in it is refused" {
                [| LinkFixtures.main; { LinkFixtures.linked with LinkedTo = Some "c-gone" } |]
                |> LinkFixtures.planDto
                |> OrderPlan.Dto.fromDto readAt
                |> Expect.equal
                    "the broken link"
                    (Error [ DtoError.BrokenLink("c-2", LinkError.NoSuchMainOrder "c-gone") ])
            }

            for access in [ Some CVL; Some PVL; Some EnteralTube; None ] do
                test $"the scenario access %A{access} goes to the Dto and back" {
                    let sc = { scenario with Access = access }

                    sc
                    |> OrderContextMapper.scenario 0
                    |> OrderContextMapper.scenarioBack
                    |> _.Access
                    |> Expect.equal "the same access" access
                }

            test "the preparation text, the shelf life and the storage condition go to the Dto and back" {
                { scenario with
                    PreparationText = "Los op in 10 ml."
                    ShelfLifeMinutes = Some 1440
                    StorageCondition = "koelkast"
                }
                |> OrderContextMapper.scenario 0
                |> OrderContextMapper.scenarioBack
                |> fun sc -> sc.PreparationText, sc.ShelfLifeMinutes, sc.StorageCondition
                |> Expect.equal
                    "the same text, shelf life and storage condition"
                    ("Los op in 10 ml.", Some 1440, "koelkast")
            }

            test "the shelf life goes to the Dto in minutes" {
                { scenario with ShelfLifeMinutes = Some 1440 }
                |> OrderContextMapper.scenario 0
                |> _.ShelfLife
                |> Option.bind ValueUnit.Dto.fromDto
                |> Expect.equal "1440 minutes" (Some(ValueUnit.singleWithUnit Units.Time.minute 1440N))
            }

            test "the mark of an order that fits only without the Divisible goes to the Dto and back" {
                for fitsOnlyWithoutDivisible in [ true; false ] do
                    { scenario with FitsOnlyWithoutDivisible = fitsOnlyWithoutDivisible }
                    |> OrderContextMapper.scenario 0
                    |> OrderContextMapper.scenarioBack
                    |> _.FitsOnlyWithoutDivisible
                    |> Expect.equal "the same mark" fitsOnlyWithoutDivisible
            }

            test "the rule notices go to the Dto and back, in the sequence the prescription shows them" {
                for ns in
                    [
                        []
                        [ ScenarioNotice.NotRecalculated ]
                        [ ScenarioNotice.RulesNoLongerApply ]
                        [ ScenarioNotice.NotRecalculated; ScenarioNotice.RulesNoLongerApply ]
                    ] do
                    { scenario with Notices = ns }
                    |> OrderContextMapper.scenario 0
                    |> OrderContextMapper.scenarioBack
                    |> _.Notices
                    |> Expect.equal $"%A{ns}, then the preparation notice" (ns @ [ ScenarioNotice.NotPreparable ])
            }

            test "the preparation notice comes from the order" {
                { scenario with Notices = [] }
                |> OrderContextMapper.scenario 0
                |> OrderContextMapper.scenarioBack
                |> _.Notices
                |> Expect.equal "the fixture order" [ ScenarioNotice.NotPreparable ]
            }

            test "a dose changed to fit the time adds its notice after the rule notices, and only then" {
                let marked =
                    { context with Scenarios = [| { scenario with Notices = [ ScenarioNotice.RulesNoLongerApply ] } |] }

                match marked |> OrderContextMapper.ofModel |> PlanContext.Dto.fromDto readAt with
                | Ok pc ->
                    let notices changed =
                        let sc = { pc.Context.Scenarios[0] with DoseChangedToFitTime = changed }

                        { pc with Context.Scenarios = [| sc |] }
                        |> OrderContextService.toModel false
                        |> _.Scenarios[0].Notices

                    notices true
                    |> Expect.equal
                        "the rules, the dose, then the preparation"
                        [
                            ScenarioNotice.RulesNoLongerApply
                            ScenarioNotice.DoseChangedToFitTime
                            ScenarioNotice.NotPreparable
                        ]

                    notices false
                    |> Expect.equal "no dose notice" [ ScenarioNotice.RulesNoLongerApply; ScenarioNotice.NotPreparable ]
                | Error e -> failtest $"%A{e}"
            }

            test "the component selection goes to the Dto and back, every component apart from none" {
                for sel in
                    [
                        Informedica.GenPRES.Shared.Types.ComponentSelection.AllComponents
                        Informedica.GenPRES.Shared.Types.ComponentSelection.Selected []
                        Informedica.GenPRES.Shared.Types.ComponentSelection.Selected [ "paracetamol" ]
                    ] do
                    { context.Filter with SelectedComponents = sel }
                    |> OrderContextMapper.filter
                    |> OrderContextMapper.filterBack
                    |> _.SelectedComponents
                    |> Expect.equal $"%A{sel}" sel
            }

            test "the client selects none when no component is picked" {
                context
                |> Informedica.GenPRES.Shared.Models.OrderContext.componentsChange [||]
                |> _.Filter.SelectedComponents
                |> Expect.equal "none" (Informedica.GenPRES.Shared.Types.ComponentSelection.Selected [])
            }

            test "the picked products go to the Dto and back, and a change of a choice clears them" {
                let picked = { context.Filter with PickedProducts = [| "gpk-1" |] }

                picked
                |> OrderContextMapper.filter
                |> OrderContextMapper.filterBack
                |> _.PickedProducts
                |> Expect.equal "the same products" [| "gpk-1" |]

                { context with Filter = picked }
                |> Informedica.GenPRES.Shared.Models.OrderContext.indicationChange (Some "pijn")
                |> _.Filter.PickedProducts
                |> Expect.isEmpty "cleared, as the domain does"
            }

            test "a scenario Dto without an access reads as none" {
                { (scenario |> OrderContextMapper.scenario 0) with Access = null }
                |> OrderContextMapper.scenarioBack
                |> _.Access
                |> Expect.isNone "no access"
            }

            test "the argumentation goes to the Dto and back, the text and none" {
                let text = "Sepsis, hogere dosis in overleg met de apotheek"
                let argued = { context with Argumentation = Some text }

                (argued |> OrderContextMapper.ofModel).Context.Argumentation
                |> Expect.equal "on the Dto" (Some text)

                (argued |> OrderContextMapper.ofModel |> OrderContextMapper.toModel false).Argumentation
                |> Expect.equal "and back" (Some text)

                (context |> OrderContextMapper.ofModel |> OrderContextMapper.toModel false).Argumentation
                |> Expect.isNone "none stays none"
            }

            test "a plan context JSON from before the field, a version 1 row, reads with none" {
                let json =
                    (context |> OrderContextMapper.ofModel |> Canonical.serialize)
                        .Replace(",\"Argumentation\":null", "")

                json.Contains "Argumentation" |> Expect.isFalse "no such field in the row"

                json
                |> Canonical.deserialize<PlanContext.Dto.Dto>
                |> OrderContextMapper.toModel false
                |> Expect.equal "the context as it was, the field none" context
            }

            test "the cap: none and a text of at most 1000 characters pass, one over is refused in the server's words" {
                let atCap = String.replicate 1000 "a"

                OrderContextService.Argumentation.check None |> Expect.equal "none" (Ok None)

                OrderContextService.Argumentation.check (Some atCap)
                |> Expect.equal "at the cap" (Ok(Some atCap))

                OrderContextService.Argumentation.check (Some(atCap + "a"))
                |> Expect.equal "one over" (Error [| "De argumentatie is te lang: 1001 tekens, ten hoogste 1000" |])
            }

            test "the parse refuses a text over the cap before it maps, for a context and for a plan" {
                let over = { context with Argumentation = Some(String.replicate 1001 "a") }
                let refused = Error [| "De argumentatie is te lang: 1001 tekens, ten hoogste 1000" |]

                over
                |> OrderContextService.parse readAt
                |> Result.map ignore
                |> Expect.equal "the context" refused

                { Informedica.GenPRES.Shared.Models.OrderPlan.empty with OrderContexts = [| context; over |] }
                |> OrderPlanCommand.parsePlan readAt
                |> Result.map ignore
                |> Expect.equal "the plan, on any of its contexts" refused

                match { context with Argumentation = Some "kort" } |> OrderContextService.parse readAt with
                | Ok pc -> pc.Context.Argumentation |> Expect.equal "within the cap, parsed" (Some "kort")
                | Error e -> failtest $"refused: %A{e}"
            }

            test "outside L3: empty text items are dropped, blank ones kept, and the scenario number is the Dto's" {
                let items =
                    { context with
                        Scenarios =
                            [|
                                { scenario with
                                    Prescription = [| [| Valid [| Normal ""; Bold "240 mg"; Normal "  " |] |] |]
                                }
                            |]
                    }

                let back = items |> OrderContextMapper.ofModel |> OrderContextMapper.toModel false

                back.Scenarios[0].Prescription
                |> Expect.equal "the empty one gone" [| [| Valid [| Bold "240 mg"; Normal "  " |] |] |]

                (context |> OrderContextMapper.ofModel).Context.Scenarios
                |> Array.map _.No
                |> Expect.equal "numbered by place" [| 0 |]
            }

            test "the Dto parses: the domain reads what the mapper writes" {
                match context |> OrderContextMapper.ofModel |> PlanContext.Dto.fromDto readAt with
                | Ok pc ->
                    pc.Id |> Expect.equal "id" "c-1"

                    pc.Category
                    |> Expect.equal
                        "category"
                        (Informedica.GenOrder.Lib.Types.OrderCategory.Nutrition
                            Informedica.GenOrder.Lib.Types.NutritionCategory.TPN)

                    pc.Context.Scenarios.Length |> Expect.equal "one scenario" 1
                    pc.Context.Filter.Generic |> Expect.equal "the selection" (Some "paracetamol")

                    pc.Context.Scenarios[0].Prescription
                    |> Expect.equal
                        "marked-up text"
                        [| [| Informedica.GenOrder.Lib.Types.Valid "paracetamol #240 mg# 3 x/dag" |] |]

                    pc.Totals
                    |> List.tryFind (fun t -> t.Item = GenOrderTypes.TotalItem.Energy)
                    |> Expect.equal
                        "the totals"
                        (Some
                            {
                                Item = GenOrderTypes.TotalItem.Energy
                                Label = "energie"
                                Unit = "kCal/kg/dag"
                                Norm = Totals.noNorm
                                Value = GenOrderTypes.Valid "#50 kcal#/dag"
                                NormText = GenOrderTypes.Valid ""
                                State = GenOrderTypes.TotalState.WithinNorm
                                Source = GenOrderTypes.NormSource.Standard
                            })
                | Error e -> failtest $"no plan context: %A{e}"
            }

            test "text: what the parser cut from the domain's text renders back to that text" {
                // the items the client ever holds: the parser's output over the domain's markup
                let text = "paracetamol #240 mg# per |zetpil| 3 x/dag"
                let items = text |> Mappers.parseTextItem

                items
                |> Array.forall (
                    function
                    | Normal s
                    | Bold s
                    | Italic s -> s.Contains "#" |> not && s.Contains "|" |> not
                )
                |> Expect.isTrue "no item holds a delimiter"

                items
                |> OrderContextMapper.TextItem.render
                |> Expect.equal "the domain's text again" text
            }

            test "text: rendering and parsing are inverse on items with text; a blank item is kept" {
                let items = [| Normal "a "; Bold "b"; Normal " and "; Italic "c"; Normal " d" |]

                items
                |> OrderContextMapper.TextItem.render
                |> Expect.equal "rendered" "a #b# and |c| d"

                items
                |> OrderContextMapper.TextItem.render
                |> Mappers.parseTextItem
                |> Expect.equal "parsed back" items

                [| Bold "b"; Normal " "; Italic "c" |]
                |> OrderContextMapper.TextItem.render
                |> Mappers.parseTextItem
                |> Expect.equal "the blank item between kept" [| Bold "b"; Normal " "; Italic "c" |]
            }

            test "every command verb becomes the domain command over the context given" {
                let ctx: Informedica.GenOrder.Lib.Types.OrderContext =
                    {
                        Filter =
                            context.Filter
                            |> OrderContextMapper.filter
                            |> Filter.Dto.fromDto
                            |> Result.defaultWith (fun e -> failtest $"{e}")
                        PatientData = PatientData.unknown
                        Scenarios = [||]
                        Argumentation = None
                    }

                let verbs =
                    [
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ResetOrderScenario,
                        Domain.ResetOrderScenario ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.DecreaseScheduleFrequencyProperty,
                        Domain.DecreaseScheduleFrequencyProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.IncreaseScheduleFrequencyProperty,
                        Domain.IncreaseScheduleFrequencyProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMinScheduleFrequencyProperty,
                        Domain.SetMinScheduleFrequencyProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMaxScheduleFrequencyProperty,
                        Domain.SetMaxScheduleFrequencyProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMedianScheduleFrequencyProperty,
                        Domain.SetMedianScheduleFrequencyProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.DecreaseOrderableDoseQuantityProperty(2, true),
                        Domain.DecreaseOrderableDoseQuantityProperty(ctx, 2, true)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.IncreaseOrderableDoseQuantityProperty(3, false),
                        Domain.IncreaseOrderableDoseQuantityProperty(ctx, 3, false)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMinOrderableDoseQuantityProperty,
                        Domain.SetMinOrderableDoseQuantityProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMaxOrderableDoseQuantityProperty,
                        Domain.SetMaxOrderableDoseQuantityProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMedianOrderableDoseQuantityProperty,
                        Domain.SetMedianOrderableDoseQuantityProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetOrderableDoseQuantityPercProperty 50,
                        Domain.SetOrderableDoseQuantityPercProperty(ctx, 50)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.DecreaseOrderableDoseRateProperty(1, true),
                        Domain.DecreaseOrderableDoseRateProperty(ctx, 1, true)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.IncreaseOrderableDoseRateProperty(1, false),
                        Domain.IncreaseOrderableDoseRateProperty(ctx, 1, false)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMinOrderableDoseRateProperty,
                        Domain.SetMinOrderableDoseRateProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMaxOrderableDoseRateProperty,
                        Domain.SetMaxOrderableDoseRateProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMedianOrderableDoseRateProperty,
                        Domain.SetMedianOrderableDoseRateProperty ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.DecreaseComponentOrderableQuantityProperty(
                            "cmp",
                            2,
                            true
                        ),
                        Domain.DecreaseComponentQuantityProperty(ctx, "cmp", 2, true)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.IncreaseComponentOrderableQuantityProperty(
                            "cmp",
                            2,
                            false
                        ),
                        Domain.IncreaseComponentQuantityProperty(ctx, "cmp", 2, false)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMinComponentOrderableQuantityProperty "cmp",
                        Domain.SetMinComponentQuantityProperty(ctx, "cmp")
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMaxComponentOrderableQuantityProperty "cmp",
                        Domain.SetMaxComponentQuantityProperty(ctx, "cmp")
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetMedianComponentOrderableQuantityProperty
                            "cmp",
                        Domain.SetMedianComponentQuantityProperty(ctx, "cmp")
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthFilterProperty(
                            Informedica.GenPRES.Shared.Models.OrderContext.Route,
                            1
                        ),
                        Domain.ChangeFilter(ctx, Types.OrderCategory.Medication, FilterField.Route, Some 1)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ClearFilterProperty
                            Informedica.GenPRES.Shared.Models.OrderContext.Generic,
                        Domain.ChangeFilter(ctx, Types.OrderCategory.Medication, FilterField.Generic, None)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ClearAllFilterProperty,
                        Domain.ClearAllFilter ctx
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthDiluentProperty 0,
                        Domain.ChangeFilter(ctx, Types.OrderCategory.Medication, FilterField.Diluent, Some 0)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ClearDiluentProperty,
                        Domain.ChangeFilter(ctx, Types.OrderCategory.Medication, FilterField.Diluent, None)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthComponentsProperty [| 0; 2 |],
                        Domain.SetNthComponents(ctx, [| 0; 2 |])
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SelectNthOrderScenario 1,
                        Domain.SelectNthOrderScenario(ctx, 1)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthScheduleProperty(
                            ScheduleProperty.Frequency,
                            2
                        ),
                        Domain.SetNthOrderValue(ctx, SetNthScheduleFrequency 2)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ReCalcScheduleProperty(ScheduleProperty.Time),
                        Domain.ReCalcOrderValue(ctx, Some ReCalcScheduleTime)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthOrderableProperty(
                            OrderableProperty.DoseRate,
                            1
                        ),
                        Domain.SetNthOrderValue(ctx, SetNthOrderableDoseRate 1)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ReCalcOrderableProperty(
                            OrderableProperty.Quantity
                        ),
                        Domain.ReCalcOrderValue(ctx, Some ReCalcOrderableQuantity)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthComponentProperty(
                            "cmp",
                            ComponentProperty.OrderableQuantity,
                            0
                        ),
                        Domain.SetNthOrderValue(ctx, SetNthComponentOrderableQuantity("cmp", 0))
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ReCalcComponentProperty(
                            "cmp",
                            ComponentProperty.DoseQuantityAdjust
                        ),
                        Domain.ReCalcOrderValue(ctx, Some(ReCalcComponentDoseQuantityAdjust "cmp"))
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SetNthItemProperty(
                            "cmp",
                            "itm",
                            ItemProperty.DoseRate,
                            3
                        ),
                        Domain.SetNthOrderValue(ctx, SetNthItemDoseRate("cmp", "itm", 3))
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.ReCalcItemProperty(
                            "cmp",
                            "itm",
                            ItemProperty.ComponentConcentration
                        ),
                        Domain.ReCalcOrderValue(ctx, None)
                        Informedica.GenPRES.Shared.Api.OrderViewCommand.SeedFilter(
                            SeedSource.Formulary,
                            Some "pijn",
                            Some "morfine",
                            None,
                            None,
                            Some(DoseType.Discontinuous "onderhoud")
                        ),
                        Domain.SeedFilter(
                            ctx,
                            Types.SeedSource.Formulary,
                            Some "pijn",
                            Some "morfine",
                            None,
                            None,
                            Some(Informedica.GenForm.Lib.Types.Discontinuous "onderhoud")
                        )
                    ]

                verbs
                |> List.length
                |> Expect.equal "every case of the wire's union but the argumentation" 38

                for verb, expected in verbs do
                    OrderContextMapper.Command.toDomain OrderCategory.Medication verb ctx
                    |> Expect.equal $"{verb}" expected
            }

            test "the argumentation is no domain command" {
                (fun () ->
                    OrderContextMapper.Command.toDomain
                        OrderCategory.Medication
                        (Informedica.GenPRES.Shared.Api.OrderViewCommand.SetArgumentationProperty "text")
                    |> ignore
                )
                |> Expect.throwsT<System.ArgumentException> "answered by the server"
            }
        ]


[<Tests>]
let variableTests =
    let vu =
        Informedica.GenPRES.Shared.Models.Order.ValueUnit.create [| "10", 10m |] "mg" "Mass" true "dutch" ""

    let variable isNonZeroPositive =
        Informedica.GenPRES.Shared.Models.Order.Variable.create
            "dose"
            isNonZeroPositive
            (Some vu)
            true
            (Some vu)
            (Some vu)
            true
            None

    // the orders of the test medications, as built and after each step the dose dialog takes
    let orders =
        lazy
            [
                for med in
                    [
                        Scenarios.pcmSupp
                        Scenarios.pcmDrink
                        Scenarios.morfCont
                        Scenarios.amfo
                        Scenarios.cotrim
                        Scenarios.tpn
                    ] do
                    match med |> Medication.toOrder Scenarios.testStart with
                    | Error _ -> ()
                    | Ok ord ->
                        yield!
                            [ CalcMinMax; CalcValues; SolveOrder ]
                            |> List.scan
                                (fun ord cmd ->
                                    ord
                                    |> Result.bind (
                                        cmd
                                        >> OrderProcessor.processPipeline OrderLogging.noOp
                                        >> Result.mapError ignore
                                    )
                                )
                                (Ok ord)
                            |> List.choose Result.toOption
            ]

    let fields (dto: Informedica.GenSolver.Lib.Variable.Dto.Dto) =
        let vu (v: Informedica.GenUnits.Lib.ValueUnit.Dto.Dto option) = v |> Option.map (fun v -> v.Value, v.Unit)

        dto.Name,
        dto.IsNonZeroPositive,
        vu dto.MinOpt,
        dto.MinIncl,
        vu dto.IncrOpt,
        vu dto.MaxOpt,
        dto.MaxIncl,
        vu dto.ValsOpt

    testList
        "a variable to the domain"
        [
            test "a marked variable goes with its mark and its bounds" {
                let dto = variable true |> Mappers.Order.mapFromVariable

                (dto.IsNonZeroPositive, dto.MinOpt.IsSome, dto.IncrOpt.IsSome, dto.MaxOpt.IsSome)
                |> Expect.equal "the mark and the bounds" (true, true, true, true)
            }

            test "a range goes with its bounds" {
                let dto = variable false |> Mappers.Order.mapFromVariable

                dto.IsNonZeroPositive |> Expect.isFalse "no mark"

                (dto.MinOpt.IsSome, dto.IncrOpt.IsSome, dto.MaxOpt.IsSome)
                |> Expect.equal "the bounds" (true, true, true)
            }

            test "every variable of an order goes back to the domain as the server sent it" {
                orders.Value
                |> List.collect Order.toOrdVars
                |> List.collect (fun ovar ->
                    let dto = ovar |> OrderVariable.Dto.toDto
                    [ dto.Variable; dto.Constraints; dto.Calculated ]
                )
                |> List.filter (fun dto ->
                    (dto |> Mappers.Order.mapToVariable |> Mappers.Order.mapFromVariable |> fields)
                    <> fields dto
                )
                |> List.map _.Name
                |> Expect.equal "no variable differs" []
            }

            test "every variable of an order carries the large increment the domain names" {
                orders.Value
                |> List.collect Order.toOrdVars
                |> List.filter (fun ovar ->
                    let expected =
                        ovar
                        |> OrderVariable.largeIncrement
                        |> Option.map Informedica.GenSolver.Lib.Variable.ValueRange.Increment.toValueUnit

                    let mapped =
                        ovar
                        |> OrderVariable.Dto.toDto
                        |> Mappers.Order.mapToOrderVariable
                        |> _.LargeIncr
                        |> Option.bind (Mappers.Order.mapFromValueUnit >> ValueUnit.Dto.fromDto)

                    mapped <> expected
                )
                |> List.map (OrderVariable.getName >> Informedica.GenSolver.Lib.Variable.Name.toString)
                |> Expect.equal "no variable differs" []
            }

            test "the orders have variables with a large increment" {
                orders.Value
                |> List.collect Order.toOrdVars
                |> List.exists (OrderVariable.largeIncrement >> Option.isSome)
                |> Expect.isTrue "some variable has a large increment"
            }
        ]


/// The amoxicilline/clavulaanzuur medication with its 500/50 mg product reconstituted in 10 mL water and then
/// 3 mL diluted with 7 mL gluc 5%.
let preDilutedAmoxClavText =
    let preparation =
        [
            "        Reconstitution:"
            "          Solvent: water"
            "          SolventVolume:"
            "            Value:"
            "              - \"10\""
            "            Unit: ml"
            "        Predilution:"
            "          MedVolume:"
            "            Value:"
            "              - \"3\""
            "            Unit: ml"
            "          DiluentVolume:"
            "            Value:"
            "              - \"7\""
            "            Unit: ml"
            "          Diluent: gluc 5%"
        ]
        |> String.concat "\n"

    Scenarios.amoxClavText
    // a checkout with CRLF line endings holds \r\n in the text
    |> String.replace "\r\n" "\n"
    |> String.replace "      - Id: amox-clav-500-50\n" $"      - Id: amox-clav-500-50\n%s{preparation}\n"


/// The medication of the text; a text that does not parse fails the test.
let parseMedication text =
    match text |> MedicationText.fromString with
    | Ok med -> med
    | Error errs -> failtest $"could not parse: %A{errs}"


[<Tests>]
let productTests =
    testList
        "the products of a component"
        [
            test "an order to the contract model and back keeps a reconstituted and pre-diluted product" {
                let med = preDilutedAmoxClavText |> parseMedication

                let products =
                    med
                    |> Medication.toOrderDto Scenarios.testStart
                    |> Mappers.Order.mapFromOrderToShared [||]
                    |> Mappers.Order.mapFromSharedToOrder
                    |> Order.Dto.fromDto
                    |> Result.defaultWith (fun msgs -> failtest $"could not read: %A{msgs}")
                    |> _.Orderable.Components
                    |> List.collect _.Products

                products
                |> List.choose _.Predilution
                |> Expect.equal
                    "3 mL with 7 mL gluc 5%"
                    [
                        {
                            MedVolume = 3N |> ValueUnit.singleWithUnit Units.Volume.milliLiter
                            DiluentVolume = 7N |> ValueUnit.singleWithUnit Units.Volume.milliLiter
                            Diluent = "gluc 5%"
                        }
                    ]

                products
                |> Expect.equal "the products" (med.Components |> List.collect _.Products)
            }

            test "the scenario from the Dto gets the predilution of its order as the caption text" {
                // only the pre-diluted product, so that exactly one product applies
                let med =
                    preDilutedAmoxClavText
                    |> fun s ->
                        s[.. s.IndexOf "      - Id: amox-clav-1000-200" - 1]
                        + s[s.IndexOf "    Substances:" ..]
                    |> parseMedication

                let ord =
                    med
                    |> Medication.toOrderDto Scenarios.testStart
                    |> Mappers.Order.mapFromOrderToShared [||]

                { scenario with Order = ord }
                |> OrderContextMapper.scenario 0
                |> OrderContextMapper.scenarioBack
                |> fun sc -> sc.Reconstitution, sc.Predilution
                |> Expect.equal "the texts" (Some "10 mL water", Some "3 mL verdund met 7 mL gluc 5%")
            }


            test "an order to the contract model and back keeps the products of its components" {
                match Scenarios.amoxClavText |> MedicationText.fromString with
                | Error errs -> failtest $"could not parse: %A{errs}"
                | Ok med ->
                    med
                    |> Medication.toOrderDto Scenarios.testStart
                    |> Mappers.Order.mapFromOrderToShared [||]
                    |> Mappers.Order.mapFromSharedToOrder
                    |> Order.Dto.fromDto
                    |> Result.defaultWith (fun msgs -> failtest $"could not read: %A{msgs}")
                    |> _.Orderable.Components
                    |> List.map _.Products
                    |> Expect.equal "the products" (med.Components |> List.map _.Products)
            }
        ]


[<Tests>]
let textBlockTests =
    testList
        "a text block from the Dto"
        [
            let items = [| Normal "paracetamol "; Bold "500 mg" |]

            for block in [ Valid items; Caution items; Warning items; Alert items ] do
                test $"%A{block} goes to the Dto and back" {
                    block
                    |> OrderContextMapper.textBlock
                    |> OrderContextMapper.textBlockBack
                    |> Expect.equal "the same block" block
                }

            for kind in [ "info"; "Valid"; "" ] do
                test $"the unknown kind '%s{kind}' throws instead of showing as valid" {
                    let dto: Informedica.GenOrder.Lib.TextBlock.Dto.Dto =
                        {
                            Kind = kind
                            Text = "paracetamol"
                        }

                    fun () -> dto |> OrderContextMapper.textBlockBack |> ignore
                    |> Expect.throwsT<System.InvalidOperationException> "an unknown kind"
                }
        ]


[<Tests>]
let totalsTests =
    testList
        "the totals mapper"
        [
            test "a Warning block of GenORDER reaches the contract as a Warning block with the norm apart" {
                let totals: GenOrderTypes.Totals =
                    [
                        {
                            Item = GenOrderTypes.TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = Totals.noNorm
                            Value = Types.Warning "#142# ml/kg/dag"
                            NormText = Types.Valid "(120 - 150)"
                            State = Types.TotalState.OutsideNorm
                            Source = Types.NormSource.Standard
                        }
                    ]

                totals
                |> Totals.Dto.toDto
                |> OrderContextMapper.totalsBack
                |> List.tryFind (fun t -> t.Item = TotalItem.Volume)
                |> Expect.equal
                    "a warning"
                    (Some
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = noNorm
                            Value = Warning [| Bold "142"; Normal " ml/kg/dag" |]
                            NormText = Valid [| Normal "(120 - 150)" |]
                            State = TotalState.OutsideNorm
                            Source = NormSource.Standard
                        })
            }

            test "the totals round trip through the Dto with their kind" {
                let t =
                    [
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = noNorm
                            Value = Warning [| Bold "142"; Normal " ml/kg/dag" |]
                            NormText = Valid [| Normal "(120 - 150)" |]
                            State = TotalState.AboveNorm
                            Source = NormSource.Standard
                        }
                        {
                            Item = TotalItem.Energy
                            Label = "energie"
                            Unit = "kCal/kg/dag"
                            Norm = noNorm
                            Value = Valid [| Bold "80"; Normal " kCal/kg/dag" |]
                            NormText = Valid [||]
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        }
                    ]

                t
                |> OrderContextMapper.totals
                |> OrderContextMapper.totalsBack
                |> Expect.equal "the same" t
            }

            for state in
                [
                    TotalState.NoNorm
                    TotalState.WithinNorm
                    TotalState.BelowNorm
                    TotalState.AboveNorm
                    TotalState.OutsideNorm
                ] do
                test $"the state %A{state} reads back from GenORDER" {
                    state
                    |> OrderContextMapper.totalState
                    |> OrderContextMapper.totalStateBack
                    |> Expect.equal "the same state" state
                }

            test "a decimal bound of a norm maps to the exact BigRational" {
                {
                    Name = "volume"
                    Min = Some 0.5m
                    Max = Some 120m
                }
                |> OrderContextMapper.norm
                |> fun dto -> dto.Name, dto.Min, dto.Max
                |> Expect.equal "1/2 and 120" ("volume", Some(1N / 2N), Some 120N)
            }

            test "a norm without bounds maps to a Dto without bounds" {
                noNorm
                |> OrderContextMapper.norm
                |> fun dto -> dto.Min, dto.Max
                |> Expect.equal "no bounds" (None, None)
            }

            let normDtoWithMin min : Totals.Dto.NormDto =
                {
                    Name = "volume"
                    Min = Some min
                    Max = None
                }

            test "a bound of a norm with 16 significant digits maps back to the exact decimal" {
                1.000000000000001m
                |> BigRational.fromDecimal
                |> normDtoWithMin
                |> OrderContextMapper.normBack
                |> _.Min
                |> Expect.equal "the exact decimal" (Some 1.000000000000001m)
            }

            test "the largest decimal as a bound of a norm maps back to the largest decimal" {
                79228162514264337593543950335m
                |> BigRational.fromDecimal
                |> normDtoWithMin
                |> OrderContextMapper.normBack
                |> _.Min
                |> Expect.equal "the largest decimal" (Some 79228162514264337593543950335m)
            }

            test "a bound of a norm without an exact decimal maps back rounded to 28 decimal places" {
                1N / 3N
                |> normDtoWithMin
                |> OrderContextMapper.normBack
                |> _.Min
                |> Expect.equal "0.3333333333333333333333333333" (Some 0.3333333333333333333333333333m)
            }

            test "a total reads back from its Dto with its state and its norm" {
                let t =
                    {
                        Item = TotalItem.Volume
                        Label = "volume"
                        Unit = "mL/kg/dag"
                        Norm =
                            {
                                Name = "volume"
                                Min = Some 120m
                                Max = Some 150.5m
                            }
                        Value = Warning [| Bold "142"; Normal " ml/kg/dag" |]
                        NormText = Valid [| Normal "(120 - 150)" |]
                        State = TotalState.BelowNorm
                        Source = NormSource.Standard
                    }

                t
                |> OrderContextMapper.total
                |> OrderContextMapper.totalBack
                |> Expect.equal "the same" t
            }

            test "the state of a Warning block is the state of the total, not one from the kind of the block" {
                {
                    Item = TotalItem.Volume
                    Label = "volume"
                    Unit = "mL/kg/dag"
                    Norm = noNorm
                    Value = Warning [| Bold "142"; Normal " ml/kg/dag" |]
                    NormText = Valid [| Normal "(120 - 150)" |]
                    State = TotalState.AboveNorm
                    Source = NormSource.Standard
                }
                |> OrderContextMapper.total
                |> _.State
                |> Expect.equal "above" "aboveNorm"
            }

            test "an unknown state in a Dto throws" {
                let dto: Totals.Dto.TotalDto =
                    {
                        Item = "micronutrient"
                        Name = "natrium"
                        Label = "natrium"
                        Unit = "mmol/kg/dag"
                        Norm = Totals.noNorm |> Totals.Dto.normToDto
                        Value = Valid [| Normal "1" |] |> OrderContextMapper.textBlock
                        NormText = Valid [||] |> OrderContextMapper.textBlock
                        State = "loud"
                        Custom = false
                    }

                (fun () -> dto |> OrderContextMapper.totalBack |> ignore)
                |> Expect.throwsT<System.InvalidOperationException> "unknown state"
            }

            for item in
                [
                    TotalItem.Volume
                    TotalItem.Energy
                    TotalItem.Carbohydrate
                    TotalItem.Protein
                    TotalItem.Fat
                    TotalItem.Micronutrient "natrium"
                    TotalItem.Excipient "ethanol"
                ] do
                test $"a %A{item} total reads back from its Dto with its item, label and unit" {
                    let t =
                        {
                            Item = item
                            Label = "Label"
                            Unit = "mmol/kg/dag"
                            Norm = noNorm
                            Value = Valid [| Normal "1" |]
                            NormText = Valid [||]
                            State = TotalState.NoNorm
                            Source = NormSource.Standard
                        }

                    t
                    |> OrderContextMapper.total
                    |> OrderContextMapper.totalBack
                    |> Expect.equal "the same" t
                }

            test "an unknown item in a Dto throws" {
                let dto: Totals.Dto.TotalDto =
                    {
                        Item = "vitamin"
                        Name = ""
                        Label = ""
                        Unit = ""
                        Norm = Totals.noNorm |> Totals.Dto.normToDto
                        Value = Valid [| Normal "1" |] |> OrderContextMapper.textBlock
                        NormText = Valid [||] |> OrderContextMapper.textBlock
                        State = "noNorm"
                        Custom = false
                    }

                (fun () -> dto |> OrderContextMapper.totalBack |> ignore)
                |> Expect.throwsT<System.InvalidOperationException> "unknown item"
            }

            test "a total with a custom norm reads back from its Dto with a custom norm" {
                let t =
                    {
                        Item = TotalItem.Volume
                        Label = "volume"
                        Unit = "mL/kg/dag"
                        Norm =
                            {
                                Name = "volume"
                                Min = Some 60.5m
                                Max = Some 80m
                            }
                        Value = Valid [| Normal "70 ml/kg/dag" |]
                        NormText = Valid [| Normal "(60,5 - 80)" |]
                        State = TotalState.WithinNorm
                        Source = NormSource.Custom
                    }

                t
                |> OrderContextMapper.total
                |> OrderContextMapper.totalBack
                |> Expect.equal "the same" t
            }

            test "a custom total of GenORDER maps to a custom total of the contract" {
                let dto: Totals.Dto.TotalDto =
                    {
                        Item = "micronutrient"
                        Name = "natrium"
                        Label = "natrium"
                        Unit = "mmol/kg/dag"
                        Norm = Totals.noNorm |> Totals.Dto.normToDto
                        Value = Valid [| Normal "2 ml/kg/dag" |] |> OrderContextMapper.textBlock
                        NormText = Valid [||] |> OrderContextMapper.textBlock
                        State = GenOrderTypes.TotalState.WithinNorm |> Totals.Dto.stateToString
                        Custom = true
                    }

                dto
                |> OrderContextMapper.totalBack
                |> _.Source
                |> Expect.equal "custom" NormSource.Custom
            }
        ]
