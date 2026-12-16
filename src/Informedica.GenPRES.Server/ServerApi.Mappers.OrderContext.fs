namespace ServerApi

open Informedica.Utils.Lib.BCL
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
// Opened last, so an unqualified case name refers to the contract case.
open Informedica.GenPRES.Shared.Types


/// Maps an order context of the contract to the plan context Dto of GenORDER and back, and returns the messages for
/// link errors and Dto errors.
module OrderContextMapper =

    module TextBlockDto = Informedica.GenOrder.Lib.TextBlock.Dto
    module FilterDto = Informedica.GenOrder.Lib.Filter.Dto
    module ScenarioDto = Informedica.GenOrder.Lib.OrderScenario.Dto
    module ContextDto = Informedica.GenOrder.Lib.OrderContext.Dto
    module PlanContextDto = Informedica.GenOrder.Lib.PlanContext.Dto
    module TotalsDto = Informedica.GenOrder.Lib.Totals.Dto
    module GenOrderTypes = Informedica.GenOrder.Lib.Types
    module GenFormTypes = Informedica.GenForm.Lib.Types
    module SharedScenario = Informedica.GenPRES.Shared.Models.OrderScenario


    /// Writes text items as marked-up text, with bold text between # characters and italic text between | characters.
    /// The markup has no escape, so an item cannot contain # or |. The items come from Mappers.parseTextItem, which
    /// splits text on these two characters, so an item never contains them.
    module TextItem =

        let render (items: TextItem[]) =
            items
            |> Array.map (
                function
                | Normal s -> s
                | Bold s -> $"#{s}#"
                | Italic s -> $"|{s}|"
            )
            |> String.concat ""


    /// Maps the order category of the contract, medication or a nutrition category, to the order category of GenORDER
    /// and back.
    module Category =

        let toDomain =
            function
            | OrderCategory.Medication -> GenOrderTypes.OrderCategory.Medication
            | OrderCategory.Nutrition c ->
                match c with
                | NutritionCategory.EnteralFeeding -> GenOrderTypes.NutritionCategory.EnteralFeeding
                | NutritionCategory.EnteralSupplement -> GenOrderTypes.NutritionCategory.EnteralSupplement
                | NutritionCategory.TPN -> GenOrderTypes.NutritionCategory.TPN
                | NutritionCategory.Lipid -> GenOrderTypes.NutritionCategory.Lipid
                | NutritionCategory.ElectrolyteGlucose -> GenOrderTypes.NutritionCategory.ElectrolyteGlucose
                | NutritionCategory.ContinuousFlush -> GenOrderTypes.NutritionCategory.ContinuousFlush
                | NutritionCategory.DiscontinuousFlush -> GenOrderTypes.NutritionCategory.DiscontinuousFlush
                |> GenOrderTypes.OrderCategory.Nutrition


        let ofDomain =
            function
            | GenOrderTypes.OrderCategory.Medication -> OrderCategory.Medication
            | GenOrderTypes.OrderCategory.Nutrition c ->
                match c with
                | GenOrderTypes.NutritionCategory.EnteralFeeding -> NutritionCategory.EnteralFeeding
                | GenOrderTypes.NutritionCategory.EnteralSupplement -> NutritionCategory.EnteralSupplement
                | GenOrderTypes.NutritionCategory.TPN -> NutritionCategory.TPN
                | GenOrderTypes.NutritionCategory.Lipid -> NutritionCategory.Lipid
                | GenOrderTypes.NutritionCategory.ElectrolyteGlucose -> NutritionCategory.ElectrolyteGlucose
                | GenOrderTypes.NutritionCategory.ContinuousFlush -> NutritionCategory.ContinuousFlush
                | GenOrderTypes.NutritionCategory.DiscontinuousFlush -> NutritionCategory.DiscontinuousFlush
                |> OrderCategory.Nutrition


    let doseType (dt: DoseType) =
        dt |> Mappers.mapFromSharedDoseTypeToOrderDoseType |> DoseTypeDto.toString


    /// Maps a dose type string to a dose type. An unknown string gives NoDoseType.
    let doseTypeBack (s: string) =
        s
        |> DoseTypeDto.fromString
        |> Result.defaultValue GenFormTypes.NoDoseType
        |> Mappers.mapFromOrderDoseTypeToSharedDoseType


    /// Maps a component selection to the Dto. All components gives None.
    let componentSelection =
        function
        | ComponentSelection.AllComponents -> None
        | ComponentSelection.Selected cs -> cs |> List.toArray |> Some


    let componentSelectionBack =
        function
        | None -> ComponentSelection.AllComponents
        | Some cs -> cs |> Array.toList |> ComponentSelection.Selected


    let textBlock (tb: TextBlock) : TextBlockDto.Dto =
        match tb with
        | Valid items ->
            {
                Kind = "valid"
                Text = TextItem.render items
            }
        | Caution items ->
            {
                Kind = "caution"
                Text = TextItem.render items
            }
        | Warning items ->
            {
                Kind = "warning"
                Text = TextItem.render items
            }
        | Alert items ->
            {
                Kind = "alert"
                Text = TextItem.render items
            }


    /// Maps a text block Dto to a text block. Throws InvalidOperationException for an unknown
    /// kind, because showing the block as valid would hide a warning.
    let textBlockBack (dto: TextBlockDto.Dto) : TextBlock =
        let items = dto.Text |> Mappers.parseTextItem

        match dto.Kind with
        | "valid" -> Valid items
        | "caution" -> Caution items
        | "warning" -> Warning items
        | "alert" -> Alert items
        | kind -> invalidOp $"The text block kind '%s{kind}' is unknown"


    let blocks (bs: TextBlock[][]) = bs |> Array.map (Array.map textBlock)

    let blocksBack (bs: TextBlockDto.Dto[][]) = bs |> Array.map (Array.map textBlockBack)


    let filter (f: Filter) : FilterDto.Dto =
        {
            Indications = f.Indications
            Generics = f.Generics
            Routes = f.Routes
            Forms = f.Forms
            DoseTypes = f.DoseTypes |> Array.map doseType
            Diluents = f.Diluents
            Components = f.Components
            DoseRuleComponents = f.DoseRuleComponents
            Indication = f.Indication
            Generic = f.Generic
            Route = f.Route
            Form = f.Form
            DoseType = f.DoseType |> Option.map doseType
            Diluent = f.Diluent
            SelectedComponents = f.SelectedComponents |> componentSelection
            PickedProducts = f.PickedProducts
        }


    let filterBack (dto: FilterDto.Dto) : Filter =
        {
            Indications = dto.Indications
            Generics = dto.Generics
            Routes = dto.Routes
            Forms = dto.Forms
            DoseTypes = dto.DoseTypes |> Array.map doseTypeBack
            Diluents = dto.Diluents
            Components = dto.Components
            DoseRuleComponents = dto.DoseRuleComponents
            Indication = dto.Indication
            Generic = dto.Generic
            Route = dto.Route
            Form = dto.Form
            DoseType = dto.DoseType |> Option.map doseTypeBack
            Diluent = dto.Diluent
            SelectedComponents = dto.SelectedComponents |> componentSelectionBack
            PickedProducts = dto.PickedProducts
        }


    /// Maps a scenario to the scenario Dto with number no. The order is not checked here;
    /// OrderScenario.Dto.fromDto returns OrderNotCreated for an invalid order.
    let scenario no (sc: OrderScenario) : ScenarioDto.Dto =
        {
            No = no
            Name = sc.Name
            Indication = sc.Indication
            Form = sc.Form
            Route = sc.Route
            DoseType = sc.DoseType |> doseType
            Diluent = sc.Diluent
            Component = sc.Component
            Item = sc.Item
            Diluents = sc.Diluents
            Components = sc.Components
            Items = sc.Items
            Prescription = sc.Prescription |> blocks
            Preparation = sc.Preparation |> blocks
            Administration = sc.Administration |> blocks
            Order = sc.Order |> Mappers.Order.mapFromSharedToOrder
            UseAdjust = sc.UseAdjust
            UseRenalRule = sc.UseRenalRule
            RenalRule = sc.RenalRule
            FitsOnlyWithoutDivisible = sc.FitsOnlyWithoutDivisible
            RulesNoLongerApply = sc |> SharedScenario.hasNotice ScenarioNotice.RulesNoLongerApply
            NotRecalculated = sc |> SharedScenario.hasNotice ScenarioNotice.NotRecalculated
            ProductsIds = sc.ProductIds
            Access =
                sc.Access
                |> Option.map Patient.access
                |> Option.defaultValue AnyAccess
                |> AccessDevice.toString
        }


    /// Returns the notices of a scenario Dto in the sequence the prescription shows them: an order calculated on
    /// earlier patient data, rules that no longer apply, then the preparation notice of the order. The order is
    /// absent when its Dto cannot be read, and then the scenario has no preparation notice.
    let notices (dto: ScenarioDto.Dto) ord =
        [
            if dto.NotRecalculated then
                ScenarioNotice.NotRecalculated
            if dto.RulesNoLongerApply then
                ScenarioNotice.RulesNoLongerApply
            match
                ord
                |> Option.bind (OrderScenario.preparationNotice dto.FitsOnlyWithoutDivisible)
            with
            | Some GenOrderTypes.PreparationNotice.NotPreparable -> ScenarioNotice.NotPreparable
            | Some GenOrderTypes.PreparationNotice.NoPreparation -> ScenarioNotice.NoPreparation
            | None -> ()
        ]


    /// Adds the dose change notice to each scenario of a context whose GenORDER scenario, at the same place,
    /// changed the dose to fit the time. The scenario Dto does not carry the dose change, so it comes from the
    /// GenORDER scenarios. Sorting puts the notices in the sequence of the ScenarioNotice cases, which is the
    /// sequence the prescription shows them.
    let addDoseChange (scenarios: GenOrderTypes.OrderScenario[]) (ctx: OrderContext) =
        { ctx with
            Scenarios =
                ctx.Scenarios
                |> Array.mapi (fun i sc ->
                    match scenarios |> Array.tryItem i with
                    | Some s when s.DoseChangedToFitTime ->
                        { sc with Notices = ScenarioNotice.DoseChangedToFitTime :: sc.Notices |> List.sort }
                    | _ -> sc
                )
        }


    let scenarioBack (dto: ScenarioDto.Dto) : OrderScenario =
        let ord = dto.Order |> Order.Dto.fromDto |> Result.toOption

        SharedScenario.create
            dto.Indication
            dto.Name
            dto.Form
            dto.Route
            (dto.DoseType |> doseTypeBack)
            dto.Diluent
            dto.Component
            dto.Item
            dto.Diluents
            dto.Components
            dto.Items
            (dto.Prescription |> blocksBack)
            (dto.Preparation |> blocksBack)
            (dto.Administration |> blocksBack)
            (dto.Order |> Mappers.Order.mapFromOrderToShared dto.Items)
            dto.UseAdjust
            dto.UseRenalRule
            dto.RenalRule
            dto.FitsOnlyWithoutDivisible
            (ord |> notices dto)
            dto.ProductsIds
            (dto.Access
             |> Option.ofObj
             |> Option.bind AccessDevice.tryFromString
             |> Option.bind Patient.accessBack)
        // the scenario Dto stores neither the reconstitution nor the predilution, so both come from the order
        |> fun sc ->
            { sc with
                Reconstitution = ord |> Option.bind Order.reconstitutionText
                Predilution = ord |> Option.bind Order.predilutionText
            }


    /// Maps a total state of the contract to the total state of GenORDER.
    let totalState =
        function
        | TotalState.NoNorm -> GenOrderTypes.TotalState.NoNorm
        | TotalState.WithinNorm -> GenOrderTypes.TotalState.WithinNorm
        | TotalState.BelowNorm -> GenOrderTypes.TotalState.BelowNorm
        | TotalState.AboveNorm -> GenOrderTypes.TotalState.AboveNorm
        | TotalState.OutsideNorm -> GenOrderTypes.TotalState.OutsideNorm


    /// Maps a total state of GenORDER to the total state of the contract.
    let totalStateBack =
        function
        | GenOrderTypes.TotalState.NoNorm -> TotalState.NoNorm
        | GenOrderTypes.TotalState.WithinNorm -> TotalState.WithinNorm
        | GenOrderTypes.TotalState.BelowNorm -> TotalState.BelowNorm
        | GenOrderTypes.TotalState.AboveNorm -> TotalState.AboveNorm
        | GenOrderTypes.TotalState.OutsideNorm -> TotalState.OutsideNorm


    /// Maps a total item of the contract to the total item of GenORDER.
    let totalItem =
        function
        | TotalItem.Volume -> GenOrderTypes.TotalItem.Volume
        | TotalItem.Energy -> GenOrderTypes.TotalItem.Energy
        | TotalItem.Carbohydrate -> GenOrderTypes.TotalItem.Carbohydrate
        | TotalItem.Protein -> GenOrderTypes.TotalItem.Protein
        | TotalItem.Fat -> GenOrderTypes.TotalItem.Fat
        | TotalItem.Micronutrient name -> GenOrderTypes.TotalItem.Micronutrient name
        | TotalItem.Excipient name -> GenOrderTypes.TotalItem.Excipient name


    /// Maps a total item of GenORDER to the total item of the contract.
    let totalItemBack =
        function
        | GenOrderTypes.TotalItem.Volume -> TotalItem.Volume
        | GenOrderTypes.TotalItem.Energy -> TotalItem.Energy
        | GenOrderTypes.TotalItem.Carbohydrate -> TotalItem.Carbohydrate
        | GenOrderTypes.TotalItem.Protein -> TotalItem.Protein
        | GenOrderTypes.TotalItem.Fat -> TotalItem.Fat
        | GenOrderTypes.TotalItem.Micronutrient name -> TotalItem.Micronutrient name
        | GenOrderTypes.TotalItem.Excipient name -> TotalItem.Excipient name


    /// Maps a norm to the norm Dto of GenORDER. A decimal bound maps to the exact BigRational.
    let norm (n: TotalNorm) : TotalsDto.NormDto =
        {
            Name = n.Name
            Min = n.Min |> Option.map BigRational.fromDecimal
            Max = n.Max |> Option.map BigRational.fromDecimal
        }


    /// Maps the norm Dto of GenORDER to the norm. A bound maps to the decimal of its numerator divided by its
    /// denominator, which is exact for a bound that came from a decimal; a bound such as 1/3 is rounded to 28
    /// decimal places.
    let normBack (dto: TotalsDto.NormDto) : TotalNorm =
        let toDecimal (br: BigRational) = decimal br.Numerator / decimal br.Denominator

        {
            Name = dto.Name
            Min = dto.Min |> Option.map toDecimal
            Max = dto.Max |> Option.map toDecimal
        }


    /// Maps a total to its Dto: the item, label and unit, the value, the norm text, the state, the norm and the source
    /// of the norm.
    let total (t: IntakeTotal) : TotalsDto.TotalDto =
        let item = t.Item |> totalItem

        {
            Item = item |> TotalsDto.itemToString
            Name = item |> TotalsDto.itemName
            Label = t.Label
            Unit = t.Unit
            Norm = t.Norm |> norm
            Value = t.Value |> textBlock
            NormText = t.NormText |> textBlock
            State = t.State |> totalState |> TotalsDto.stateToString
            Custom = t.Source = NormSource.Custom
        }


    /// Maps the Dto of a total to the total. Throws InvalidOperationException for a block of an unknown kind, as
    /// textBlockBack does, for an unknown state and for an unknown item.
    let totalBack (dto: TotalsDto.TotalDto) : IntakeTotal =
        {
            Item =
                match dto.Item |> TotalsDto.itemFromString dto.Name with
                | Ok item -> item |> totalItemBack
                | Error _ -> invalidOp $"The total item '%s{dto.Item}' is unknown"
            Label = dto.Label
            Unit = dto.Unit
            Norm = dto.Norm |> normBack
            Value = dto.Value |> textBlockBack
            NormText = dto.NormText |> textBlockBack
            State =
                match dto.State |> TotalsDto.stateFromString with
                | Ok state -> state |> totalStateBack
                | Error _ -> invalidOp $"The total state '%s{dto.State}' is unknown"
            Source =
                if dto.Custom then
                    NormSource.Custom
                else
                    NormSource.Standard
        }


    /// Maps the totals to the Dto, each total as its text block and its state.
    let totals (t: Totals) : TotalsDto.Dto =
        let block = Option.map total

        {
            Volume = t.Volume |> block
            Energy = t.Energy |> block
            Protein = t.Protein |> block
            Carbohydrate = t.Carbohydrate |> block
            Fat = t.Fat |> block
            Sodium = t.Sodium |> block
            Potassium = t.Potassium |> block
            Chloride = t.Chloride |> block
            Calcium = t.Calcium |> block
            Phosphate = t.Phosphate |> block
            Magnesium = t.Magnesium |> block
            Iron = t.Iron |> block
            VitaminD = t.VitaminD |> block
            Ethanol = t.Ethanol |> block
            Propyleenglycol = t.Propyleenglycol |> block
            BenzylAlcohol = t.BenzylAlcohol |> block
            BoricAcid = t.BoricAcid |> block
        }


    /// Maps the totals Dto to the totals, each total as its text block and its state. Throws
    /// InvalidOperationException for a block of an unknown kind, as textBlockBack does, and for an unknown state.
    let totalsBack (dto: TotalsDto.Dto) : Totals =
        let block = Option.map totalBack

        {
            Volume = dto.Volume |> block
            Energy = dto.Energy |> block
            Protein = dto.Protein |> block
            Carbohydrate = dto.Carbohydrate |> block
            Fat = dto.Fat |> block
            Sodium = dto.Sodium |> block
            Potassium = dto.Potassium |> block
            Chloride = dto.Chloride |> block
            Calcium = dto.Calcium |> block
            Phosphate = dto.Phosphate |> block
            Magnesium = dto.Magnesium |> block
            Iron = dto.Iron |> block
            VitaminD = dto.VitaminD |> block
            Ethanol = dto.Ethanol |> block
            Propyleenglycol = dto.Propyleenglycol |> block
            BenzylAlcohol = dto.BenzylAlcohol |> block
            BoricAcid = dto.BoricAcid |> block
        }


    /// Maps an order context to the plan context Dto.
    let ofModel (ctx: OrderContext) : PlanContextDto.Dto =
        {
            Id = ctx.Id
            Category = ctx.Category |> Category.toDomain |> OrderCategoryDto.toString
            Context =
                {
                    Filter = ctx.Filter |> filter
                    PatientData = ctx.PatientData |> Patient.ofModel
                    Scenarios = ctx.Scenarios |> Array.mapi scenario
                    Argumentation = ctx.Argumentation
                }
            Totals = ctx.Totals |> totals
            LinkedTo = ctx.LinkedTo
        }


    /// Maps a plan context Dto to an order context with the demo flag of the server. An unknown
    /// category gives Medication.
    let toModel (demo: bool) (dto: PlanContextDto.Dto) : OrderContext =
        {
            Id = dto.Id
            Category =
                dto.Category
                |> OrderCategoryDto.fromString
                |> Result.defaultValue GenOrderTypes.OrderCategory.Medication
                |> Category.ofDomain
            DemoVersion = demo
            Filter = dto.Context.Filter |> filterBack
            PatientData = dto.Context.PatientData |> Patient.toModel
            Scenarios = dto.Context.Scenarios |> Array.map scenarioBack
            Totals = dto.Totals |> totalsBack
            Argumentation = dto.Context.Argumentation
            LinkedTo = dto.LinkedTo
        }


    /// Maps an order view command of the contract to an order context command of GenORDER. Throws an ArgumentException
    /// for the argumentation command, which the server handles itself.
    module Command =

        module Domain = Informedica.GenOrder.Lib.OrderContext
        module Ctx = Informedica.GenPRES.Shared.Models.OrderContext
        module SharedApi = Informedica.GenPRES.Shared.Api


        /// Maps a filter field to GenORDER.
        let field (f: Ctx.FilterField) =
            match f with
            | Ctx.Indication -> FilterField.Indication
            | Ctx.Generic -> FilterField.Generic
            | Ctx.Route -> FilterField.Route
            | Ctx.Form -> FilterField.Form
            | Ctx.DoseType -> FilterField.DoseType


        /// Returns the command that sets the nth value of a target and the command that
        /// recalculates it. The second is None for a value that is never recalculated.
        let propertyCommands (t: Ctx.Target) =
            match t with
            | Ctx.Target.Schedule ScheduleProperty.Frequency -> SetNthScheduleFrequency, None
            | Ctx.Target.Schedule ScheduleProperty.Time -> SetNthScheduleTime, Some ReCalcScheduleTime
            | Ctx.Target.Orderable OrderableProperty.Quantity -> SetNthOrderableQuantity, Some ReCalcOrderableQuantity
            | Ctx.Target.Orderable OrderableProperty.DoseQuantity -> SetNthOrderableDoseQuantity, None
            | Ctx.Target.Orderable OrderableProperty.DoseRate -> SetNthOrderableDoseRate, None
            | Ctx.Target.Component(c, ComponentProperty.OrderableQuantity) ->
                (fun n -> SetNthComponentOrderableQuantity(c, n)), None
            | Ctx.Target.Component(c, ComponentProperty.DoseQuantityAdjust) ->
                (fun n -> SetNthComponentDoseQuantityAdjust(c, n)), Some(ReCalcComponentDoseQuantityAdjust c)
            | Ctx.Target.Item(c, i, p) ->
                match p with
                | ItemProperty.DoseQuantity ->
                    (fun n -> SetNthItemDoseQuantity(c, i, n)), Some(ReCalcItemDoseQuantity(c, i))
                | ItemProperty.DoseQuantityAdjust ->
                    (fun n -> SetNthItemDoseQuantityAdjust(c, i, n)), Some(ReCalcItemDoseQuantityAdjust(c, i))
                | ItemProperty.DosePerTime ->
                    (fun n -> SetNthItemDosePerTime(c, i, n)), Some(ReCalcItemDosePerTime(c, i))
                | ItemProperty.DosePerTimeAdjust ->
                    (fun n -> SetNthItemDosePerTimeAdjust(c, i, n)), Some(ReCalcItemDosePerTimeAdjust(c, i))
                | ItemProperty.DoseRate -> (fun n -> SetNthItemDoseRate(c, i, n)), Some(ReCalcItemDoseRate(c, i))
                | ItemProperty.DoseRateAdjust ->
                    (fun n -> SetNthItemDoseRateAdjust(c, i, n)), Some(ReCalcItemDoseRateAdjust(c, i))
                | ItemProperty.ComponentConcentration -> (fun n -> SetNthItemComponentConcentration(c, i, n)), None
                | ItemProperty.OrderableConcentration ->
                    (fun n -> SetNthItemOrderableConcentration(c, i, n)), Some(ReCalcItemOrderableConcentration(c, i))
                | ItemProperty.OrderableQuantity ->
                    (fun n -> SetNthItemOrderableQuantity(c, i, n)), Some(ReCalcItemOrderableQuantity(c, i))


        /// Maps a seed source to GenORDER.
        let seedSource (source: SeedSource) =
            match source with
            | SeedSource.Url -> GenOrderTypes.SeedSource.Url
            | SeedSource.Formulary -> GenOrderTypes.SeedSource.Formulary
            | SeedSource.Parenteralia -> GenOrderTypes.SeedSource.Parenteralia
            | SeedSource.Reload -> GenOrderTypes.SeedSource.Reload


        /// Maps an order view command to the GenORDER command for an order context of the
        /// category. Throws ArgumentException for SetArgumentationProperty and
        /// SetOrderableDoseQuantityToVolumeNorm, which the server handles itself.
        let toDomain category (cmd: SharedApi.OrderViewCommand) : GenOrderTypes.OrderContext -> Domain.Command =
            let category = category |> Category.toDomain

            let setNth t n =
                fun ctx -> Domain.SetNthOrderValue(ctx, (fst (propertyCommands t)) n)

            let reCalc t =
                fun ctx -> Domain.ReCalcOrderValue(ctx, snd (propertyCommands t))

            match cmd with
            | SharedApi.OrderViewCommand.ResetOrderScenario -> Domain.ResetOrderScenario
            // Frequency property commands
            | SharedApi.OrderViewCommand.DecreaseScheduleFrequencyProperty -> Domain.DecreaseScheduleFrequencyProperty
            | SharedApi.OrderViewCommand.IncreaseScheduleFrequencyProperty -> Domain.IncreaseScheduleFrequencyProperty
            | SharedApi.OrderViewCommand.SetMinScheduleFrequencyProperty -> Domain.SetMinScheduleFrequencyProperty
            | SharedApi.OrderViewCommand.SetMaxScheduleFrequencyProperty -> Domain.SetMaxScheduleFrequencyProperty
            | SharedApi.OrderViewCommand.SetMedianScheduleFrequencyProperty -> Domain.SetMedianScheduleFrequencyProperty
            // DoseQuantity property commands
            | SharedApi.OrderViewCommand.DecreaseOrderableDoseQuantityProperty(ntimes, useCalc) ->
                fun ctx -> Domain.DecreaseOrderableDoseQuantityProperty(ctx, ntimes, useCalc)
            | SharedApi.OrderViewCommand.IncreaseOrderableDoseQuantityProperty(ntimes, useCalc) ->
                fun ctx -> Domain.IncreaseOrderableDoseQuantityProperty(ctx, ntimes, useCalc)
            | SharedApi.OrderViewCommand.SetMinOrderableDoseQuantityProperty ->
                Domain.SetMinOrderableDoseQuantityProperty
            | SharedApi.OrderViewCommand.SetMaxOrderableDoseQuantityProperty ->
                Domain.SetMaxOrderableDoseQuantityProperty
            | SharedApi.OrderViewCommand.SetMedianOrderableDoseQuantityProperty ->
                Domain.SetMedianOrderableDoseQuantityProperty
            | SharedApi.OrderViewCommand.SetOrderableDoseQuantityPercProperty perc ->
                fun ctx -> Domain.SetOrderableDoseQuantityPercProperty(ctx, perc)
            // DoseRate property commands
            | SharedApi.OrderViewCommand.DecreaseOrderableDoseRateProperty(ntimes, useCalc) ->
                fun ctx -> Domain.DecreaseOrderableDoseRateProperty(ctx, ntimes, useCalc)
            | SharedApi.OrderViewCommand.IncreaseOrderableDoseRateProperty(ntimes, useCalc) ->
                fun ctx -> Domain.IncreaseOrderableDoseRateProperty(ctx, ntimes, useCalc)
            | SharedApi.OrderViewCommand.SetMinOrderableDoseRateProperty -> Domain.SetMinOrderableDoseRateProperty
            | SharedApi.OrderViewCommand.SetMaxOrderableDoseRateProperty -> Domain.SetMaxOrderableDoseRateProperty
            | SharedApi.OrderViewCommand.SetMedianOrderableDoseRateProperty -> Domain.SetMedianOrderableDoseRateProperty
            // Component Quantity property commands
            | SharedApi.OrderViewCommand.DecreaseComponentOrderableQuantityProperty(cmp, ntimes, useCalc) ->
                fun ctx -> Domain.DecreaseComponentQuantityProperty(ctx, cmp, ntimes, useCalc)
            | SharedApi.OrderViewCommand.IncreaseComponentOrderableQuantityProperty(cmp, ntimes, useCalc) ->
                fun ctx -> Domain.IncreaseComponentQuantityProperty(ctx, cmp, ntimes, useCalc)
            | SharedApi.OrderViewCommand.SetMinComponentOrderableQuantityProperty cmp ->
                fun ctx -> Domain.SetMinComponentQuantityProperty(ctx, cmp)
            | SharedApi.OrderViewCommand.SetMaxComponentOrderableQuantityProperty cmp ->
                fun ctx -> Domain.SetMaxComponentQuantityProperty(ctx, cmp)
            | SharedApi.OrderViewCommand.SetMedianComponentOrderableQuantityProperty cmp ->
                fun ctx -> Domain.SetMedianComponentQuantityProperty(ctx, cmp)
            | SharedApi.OrderViewCommand.SetNthFilterProperty(f, n) ->
                fun ctx -> Domain.ChangeFilter(ctx, category, field f, Some n)
            | SharedApi.OrderViewCommand.ClearFilterProperty f ->
                fun ctx -> Domain.ChangeFilter(ctx, category, field f, None)
            | SharedApi.OrderViewCommand.ClearAllFilterProperty -> Domain.ClearAllFilter
            | SharedApi.OrderViewCommand.SetNthDiluentProperty n ->
                fun ctx -> Domain.ChangeFilter(ctx, category, FilterField.Diluent, Some n)
            | SharedApi.OrderViewCommand.ClearDiluentProperty ->
                fun ctx -> Domain.ChangeFilter(ctx, category, FilterField.Diluent, None)
            | SharedApi.OrderViewCommand.SetNthComponentsProperty ns -> fun ctx -> Domain.SetNthComponents(ctx, ns)
            | SharedApi.OrderViewCommand.SelectNthOrderScenario n -> fun ctx -> Domain.SelectNthOrderScenario(ctx, n)
            | SharedApi.OrderViewCommand.SetNthScheduleProperty(prop, n) -> setNth (Ctx.Target.Schedule prop) n
            | SharedApi.OrderViewCommand.ReCalcScheduleProperty prop -> reCalc (Ctx.Target.Schedule prop)
            | SharedApi.OrderViewCommand.SetNthOrderableProperty(prop, n) -> setNth (Ctx.Target.Orderable prop) n
            | SharedApi.OrderViewCommand.ReCalcOrderableProperty prop -> reCalc (Ctx.Target.Orderable prop)
            | SharedApi.OrderViewCommand.SetNthComponentProperty(cmp, prop, n) ->
                setNth (Ctx.Target.Component(cmp, prop)) n
            | SharedApi.OrderViewCommand.ReCalcComponentProperty(cmp, prop) -> reCalc (Ctx.Target.Component(cmp, prop))
            | SharedApi.OrderViewCommand.SetNthItemProperty(cmp, itm, prop, n) ->
                setNth (Ctx.Target.Item(cmp, itm, prop)) n
            | SharedApi.OrderViewCommand.ReCalcItemProperty(cmp, itm, prop) -> reCalc (Ctx.Target.Item(cmp, itm, prop))
            | SharedApi.OrderViewCommand.SeedFilter(source, ind, gen, rte, frm, dt) ->
                fun ctx ->
                    let dt = dt |> Option.map Mappers.mapFromSharedDoseTypeToOrderDoseType
                    Domain.SeedFilter(ctx, seedSource source, ind, gen, rte, frm, dt)
            | SharedApi.OrderViewCommand.SetArgumentationProperty _ ->
                invalidArg (nameof cmd) "the argumentation is written by the server, without the domain"
            | SharedApi.OrderViewCommand.SetOrderableDoseQuantityToVolumeNorm _ ->
                invalidArg (nameof cmd) "the server calculates the dose quantity first and sets the nearest value"


    /// Returns the message for a link error.
    let linkWords =
        function
        | LinkError.NoSuchMainOrder main -> $"The main order %s{main} is not in the plan"
        | LinkError.MainOrderLinked main -> $"The main order %s{main} is itself linked to another order"
        | LinkError.NotAllowed generic -> $"No link rule links this order to the main order %s{generic}"
        | LinkError.MainOrderRequired -> "This order is only prescribed with its main order"


    /// Returns the message for a Dto error.
    let words =
        function
        | DtoError.PatientData s -> s
        | DtoError.PatientDataNotEnough e -> e |> Patient.notEnoughMessage
        | DtoError.OrderNotCreated m -> $"De order kon niet worden gemaakt: %s{m}"
        | DtoError.UnknownDoseType s -> $"Onbekend doseertype: %s{s}"
        | DtoError.UnknownTextKind s -> $"Onbekende tekstsoort: %s{s}"
        | DtoError.UnknownTotalState s -> $"Onbekende totaalstatus: %s{s}"
        | DtoError.UnknownTotalItem s -> $"Onbekend totaalitem: %s{s}"
        | DtoError.UnknownCategory s -> $"Onbekende categorie: %s{s}"
        | DtoError.Missing f -> $"Ontbreekt: %s{f}"
        | DtoError.Unreadable m -> $"Onleesbare tekst: %s{m}"
        | DtoError.NotANumber(p, s) -> $"Geen getal in %s{p}: %s{s}"
        | DtoError.UnknownUnit(p, u) -> $"Onbekende eenheid in %s{p}: %s{u}"
        | DtoError.WrongUnit(p, r) -> $"Verkeerde eenheid in %s{p}: %s{r}"
        | DtoError.UnknownOrderType(p, s) -> $"Onbekend ordertype in %s{p}: %s{s}"
        | DtoError.NotMadeOf(p, id) -> $"Product %s{id} in %s{p} past niet bij de stoffen"
        | DtoError.BrokenLink(id, e) -> $"Context %s{id}: %s{linkWords e}"
