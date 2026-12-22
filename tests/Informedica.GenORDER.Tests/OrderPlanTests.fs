/// The rules of the one order plan on the domain types: what its contexts contribute,
/// which the row filter keeps, what it admits, and what leaves with what.
module OrderPlanTests

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

module CoreWeightValue = Informedica.GenCore.Lib.Patients.WeightValue
module CoreHeightValue = Informedica.GenCore.Lib.Patients.HeightValue
module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData

type CoreGender = Informedica.GenCore.Lib.Patients.Gender
type CoreAdultMark = Informedica.GenCore.Lib.Patients.AdultMark
type TotalsData = Informedica.GenForm.Lib.Types.Data.TotalsData


module Fixtures =

    let order =
        match
            Scenarios.pcmSupp
            |> Medication.toOrderDto Scenarios.testStart
            |> Order.Dto.fromDto
        with
        | Ok o -> o
        | Error e -> invalidOp $"fixture order could not be created: {e}"


    let filter: Filter =
        {
            Indications = [| "koorts"; "pijn"; "voeding" |]
            Generics = [| "paracetamol"; "nutrini"; "glucose" |]
            Routes = [||]
            Forms = [||]
            DoseTypes = [||]
            Diluents = [| "NaCl 0.9%" |]
            Components = [||]
            DoseRuleComponents = [||]
            Indication = None
            Generic = Some "paracetamol"
            Route = None
            Form = None
            DoseType = None
            Diluent = None
            SelectedComponents = ComponentSelection.Selected [ "paracetamol" ]
            PickedProducts = [||]
        }


    /// A scenario whose order carries the id, so that a plan's orders can be told apart.
    let scenario orderId : OrderScenario =
        {
            No = 1
            Name = orderId
            Indication = ""
            Form = ""
            Route = ""
            DoseType = Informedica.GenForm.Lib.Types.NoDoseType
            Diluent = None
            Component = None
            Item = None
            Diluents = [||]
            Components = [||]
            Items = [||]
            Prescription = [||]
            Preparation = [||]
            Administration = [||]
            Order = { order with Id = Id orderId }
            UseAdjust = false
            UseRenalRule = false
            RenalRule = None
            FitsOnlyWithoutDivisible = false
            RulesNoLongerApply = false
            NotRecalculated = false
            DoseChangedToFitTime = false
            ProductsIds = [||]
            Access = AnyAccess
            PreparationText = ""
            ShelfLife = None
            StorageCondition = ""
        }


    /// The morphine continuous infusion solved to its bounds, as the scenario of the order o-inf. For a patient
    /// of 32 kg its volume is 0.525 to 2.1 mL/kg/day.
    let infusion =
        lazy
            (match
                Scenarios.morfCont
                |> Medication.toOrderDto Scenarios.testStart
                |> Order.Dto.fromDto
                |> Result.mapError string
                |> Result.bind (fun o ->
                    OrderProcessor.processPipeline OrderLogging.noOp (CalcMinMax o)
                    |> Result.mapError (fun (_, e) -> $"%A{e}")
                )
             with
             | Ok o -> { scenario "o-inf" with Order = { o with Id = Id "o-inf" } }
             | Error e -> invalidOp $"fixture order could not be solved: %s{e}")


    /// A Totals row for the volume in mL per day, with the minimum and the maximum per kg per day.
    let volumeRow min max : TotalsData =
        {
            Name = "volume"
            Item = TotalItem.Volume
            Label = "volume"
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinGestAge = None
            MaxGestAge = None
            Unit = Some Units.Volume.milliLiter
            Adj = None
            TimeUnit = Some Units.Time.day
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = min
            MaxPerTimeAdj = max
        }


    let context (scenarios: OrderScenario[]) : OrderContext =
        {
            Filter = filter
            PatientData = PatientData.unknown
            Scenarios = scenarios
            Argumentation = None
        }


    let drug id orderId =
        PlanContext.create id OrderCategory.Medication (context [| scenario orderId |])


    let nutrition id category (orderIds: string[]) =
        PlanContext.create id (OrderCategory.Nutrition category) (context (orderIds |> Array.map scenario))


    let plan contexts = OrderPlan.create PatientData.unknown contexts


    let ids (p: OrderPlan) =
        OrderPlan.orders p |> Array.map (fun s -> let (Id id) = s.Order.Id in id)


    /// A row of a rule set for the indication and the generic, at the location and the department.
    let ruleSetData indication generic location department : RuleSetData =
        {
            RuleSetData.Category = ""
            RuleSetData.Label = ""
            RuleSetData.Indication = indication
            RuleSetData.Generic = generic
            RuleSetData.Location = location
            RuleSetData.Department = department
        }


    /// A nutrition rule set with a row for every indication and generic, for every location and department.
    /// An empty list stands for any name.
    let nutritionRuleSet category label (indications: string[]) (generics: string[]) : RuleSet =
        let orAny names = if Array.isEmpty names then [| "" |] else names

        {
            Kind = RuleSetKind.Nutrition category
            Label = label
            Rows =
                [|
                    for indication in orAny indications do
                        for generic in orAny generics do
                            ruleSetData indication generic None None
                |]
        }


    let ruleSets =
        [|
            nutritionRuleSet NutritionCategory.TPN "TPN" [| "voeding" |] [| "glucose" |]
            nutritionRuleSet NutritionCategory.EnteralFeeding "Feeding" [||] [||]
        |]


open Fixtures


let tests =
    testList
        "OrderPlan"
        [
            test "the orders of the plan are what its narrowed contexts contribute, in context order" {
                let wide = nutrition "c-w" NutritionCategory.TPN [| "o-1"; "o-2" |]
                let none = nutrition "c-n" NutritionCategory.Lipid [||]

                plan [| drug "c-d" "o-d"; wide; none; drug "c-e" "o-e" |]
                |> ids
                |> Expect.equal "the narrowed ones" [| "o-d"; "o-e" |]

                wide |> PlanContext.contribution |> Expect.isNone "two candidates"
                none |> PlanContext.contribution |> Expect.isNone "no candidate"
            }

            test "a drug has no nutrition category, a nutrition context its own" {
                drug "c-d" "o-d" |> PlanContext.nutritionCategory |> Expect.equal "a drug" None

                nutrition "c-t" NutritionCategory.TPN [||]
                |> PlanContext.nutritionCategory
                |> Expect.equal "tpn" (Some NutritionCategory.TPN)
            }

            test "a plan created on a version has its contexts, nothing filtered and no totals" {
                let p = plan [| drug "c-d" "o-d" |]
                p.Filtered |> Expect.isEmpty "no filter"
                p.Totals |> Expect.equal "no totals" Totals.empty
                p.Contexts |> Array.map _.Id |> Expect.equal "as given" [| "c-d" |]
                p.Contexts[0].Totals |> Expect.equal "no intake yet" Totals.empty
            }

            test "the totals are recomputed over the orders of the contexts the filter keeps, for the patient's weight" {
                let child = PatientData.unknown |> SamplePatients.withWeightInKg 32m
                let formRoutes = Scenarios.totalsFormRoutes [| infusion.Value.Order |]
                let volume = volumeRow None None

                let p =
                    { OrderPlan.create child [| drug "c-supp" "o-supp" |] with
                        Contexts =
                            [|
                                drug "c-supp" "o-supp"
                                PlanContext.create "c-inf" OrderCategory.Medication (context [| infusion.Value |])
                            |]
                    }

                let all = p |> OrderPlan.recalculate [||] formRoutes [| volume |]
                all.Totals
                |> totalOf TotalItem.Volume
                |> Expect.isSome "the infusion has a volume"
                all.Totals |> totalOf TotalItem.Energy |> Expect.isNone "no data for energy"
                // the context holds a patient without a weight, so a volume comes from the patient of the plan
                all.Contexts[1].Totals
                |> totalOf TotalItem.Volume
                |> Expect.isSome "the intake is on the patient of the plan"

                { all with
                    Totals = p.Totals
                    Contexts = p.Contexts
                }
                |> Expect.equal "nothing else changes" p

                { p with Filtered = [| "c-supp" |] }
                |> OrderPlan.recalculate [||] formRoutes [| volume |]
                |> _.Totals
                |> totalOf TotalItem.Volume
                |> Option.map _.Value
                |> Expect.equal "a volume of 0" (Some(Valid "#0# mL||/kg||/dag||"))

                { p with PatientData = PatientData.unknown }
                |> OrderPlan.recalculate [||] formRoutes [| volume |]
                |> _.Totals
                |> Expect.equal "no weight, no totals" Totals.empty
            }

            test "the totals of the plan and of its contexts are checked against the norms of the plan" {
                // the infusion of 0.525 to 2.1 mL/kg/day lies within a volume row of 0.5 to 3 mL/kg/day, and below
                // a norm of 1 to 3 mL/kg/day set for the patient
                let p =
                    OrderPlan.create
                        (PatientData.unknown |> SamplePatients.withWeightInKg 32m)
                        [|
                            PlanContext.create "c-inf" OrderCategory.Medication (context [| infusion.Value |])
                        |]

                let recalculated norms =
                    { p with Norms = norms }
                    |> OrderPlan.recalculate
                        [||]
                        (Scenarios.totalsFormRoutes [| infusion.Value.Order |])
                        [| volumeRow (Some(1N / 2N)) (Some 3N) |]

                let volumeStates (plan: OrderPlan) =
                    [ plan.Totals; plan.Contexts[0].Totals ]
                    |> List.map (totalOf TotalItem.Volume)
                    |> List.map (Option.map _.State)

                recalculated [||]
                |> volumeStates
                |> Expect.equal "within the row" [ Some TotalState.WithinNorm; Some TotalState.WithinNorm ]

                recalculated
                    [|
                        {
                            Name = "volume"
                            Min = Some 1N
                            Max = Some 3N
                        }
                    |]
                |> volumeStates
                |> Expect.equal "below the patient's norm" [ Some TotalState.BelowNorm; Some TotalState.BelowNorm ]
            }

            test "the filter names contexts: empty keeps all, otherwise those named" {
                let tpn = nutrition "c-1" NutritionCategory.TPN [| "o-tpn" |]
                let p = plan [| drug "c-d" "o-drug"; tpn |]

                p
                |> OrderPlan.filtered
                |> Array.map _.Id
                |> Expect.equal "all" [| "c-d"; "c-1" |]

                { p with Filtered = [| "c-1" |] }
                |> OrderPlan.filtered
                |> Array.map _.Id
                |> Expect.equal "the tpn" [| "c-1" |]
            }

            test "an evaluated context takes its place, with the id and category the plan gave it" {
                let p =
                    plan
                        [|
                            drug "c-d" "o-drug"
                            nutrition "c-1" NutritionCategory.Lipid [| "o-lipid-0" |]
                        |]

                let evaluated =
                    { PlanContext.create "" OrderCategory.Medication (context [| scenario "o-lipid" |]) with
                        Totals =
                            [
                                {
                                    Item = TotalItem.Energy
                                    Label = "energie"
                                    Unit = "kCal/kg/dag"
                                    Norm = Totals.noNorm
                                    Value = Valid "10 kcal"
                                    NormText = Valid ""
                                    State = TotalState.WithinNorm
                                    Source = NormSource.Standard
                                }
                            ]
                    }

                match p |> OrderPlan.updateContext ruleSets "c-1" evaluated with
                | Ok p ->
                    let c = p.Contexts[1]
                    c.Id |> Expect.equal "the plan's id" "c-1"

                    c.Category
                    |> Expect.equal "the plan's category" (OrderCategory.Nutrition NutritionCategory.Lipid)

                    c.Totals
                    |> totalOf TotalItem.Energy
                    |> Expect.equal
                        "the intake as evaluated"
                        (Some
                            {
                                Item = TotalItem.Energy
                                Label = "energie"
                                Unit = "kCal/kg/dag"
                                Norm = Totals.noNorm
                                Value = Valid "10 kcal"
                                NormText = Valid ""
                                State = TotalState.WithinNorm
                                Source = NormSource.Standard
                            })
                    ids p |> Expect.equal "its order follows" [| "o-drug"; "o-lipid" |]
                | Error e -> failtest $"{e}"

                p
                |> OrderPlan.updateContext ruleSets "c-9" evaluated
                |> Expect.equal "no such context" (Error(OrderPlanError.NoSuchContext "c-9"))
            }

            test "a TPN cleared to several scenarios is refused: a prescribed order keeps its one scenario" {
                let p = plan [| drug "c-d" "o-drug"; nutrition "c-t" NutritionCategory.TPN [| "o-tpn" |] |]

                let evaluated =
                    PlanContext.create
                        ""
                        OrderCategory.Medication
                        (context [| scenario "o-tpn-1"; scenario "o-tpn-2" |])

                p
                |> OrderPlan.updateContext ruleSets "c-t" evaluated
                |> Expect.equal "not narrowed" (Error(OrderPlanError.NotNarrowed 2))
            }

            test "a nutrition context's pick lists are narrowed to its category's rule set" {
                let p =
                    plan
                        [|
                            nutrition "c-t" NutritionCategory.TPN [| "o-t" |]
                            nutrition "c-f" NutritionCategory.EnteralFeeding [| "o-f" |]
                        |]

                let evaluated = PlanContext.create "" OrderCategory.Medication (context [| scenario "o-stepped" |])

                match p |> OrderPlan.updateContext ruleSets "c-t" evaluated with
                | Ok p ->
                    let f = p.Contexts[0].Context.Filter
                    f.Indications |> Expect.equal "the set's indications" [| "voeding" |]
                    f.Generics |> Expect.equal "the set's generics" [| "glucose" |]
                    f.Diluents |> Expect.equal "diluents pass through" [| "NaCl 0.9%" |]

                    f.SelectedComponents
                    |> Expect.equal "the selection passes through" (ComponentSelection.Selected [ "paracetamol" ])
                | Error e -> failtest $"{e}"

                match p |> OrderPlan.updateContext ruleSets "c-f" evaluated with
                | Ok p ->
                    p.Contexts[1].Context.Filter
                    |> Expect.equal "an empty set restricts nothing" filter
                | Error e -> failtest $"{e}"

                match p |> OrderPlan.updateContext [||] "c-t" evaluated with
                | Ok p -> p.Contexts[0].Context.Filter |> Expect.equal "no set: nothing narrowed" filter
                | Error e -> failtest $"{e}"
            }

            test "a removed context takes its order; a feeding takes the supplements linked to it" {
                let p =
                    plan
                        [|
                            drug "c-d" "o-drug"
                            nutrition "c-f" NutritionCategory.EnteralFeeding [| "o-f" |]
                            { nutrition "c-s" NutritionCategory.EnteralSupplement [| "o-s" |] with
                                LinkedTo = Some "c-f"
                            }
                            nutrition "c-u" NutritionCategory.EnteralSupplement [| "o-u" |]
                            nutrition "c-t" NutritionCategory.TPN [| "o-t" |]
                        |]

                let p = p |> OrderPlan.removeOrderContext "c-f"

                p.Contexts
                |> Array.map _.Id
                |> Expect.equal "the drug, the supplement without a link and the tpn stay" [| "c-d"; "c-u"; "c-t" |]

                ids p |> Expect.equal "with their orders" [| "o-drug"; "o-u"; "o-t" |]

                let p = p |> OrderPlan.removeOrderContext "c-t"
                ids p |> Expect.equal "the drug and the supplement" [| "o-drug"; "o-u" |]
            }

            test "a removed supplement leaves its feeding; a removed context leaves the filter" {
                let p =
                    { plan
                          [|
                              nutrition "c-f" NutritionCategory.EnteralFeeding [| "o-f" |]
                              nutrition "c-s" NutritionCategory.EnteralSupplement [| "o-s" |]
                          |] with
                        Filtered = [| "c-f"; "c-s" |]
                    }

                let p = p |> OrderPlan.removeOrderContext "c-s"
                p.Contexts |> Array.map _.Id |> Expect.equal "the feeding stays" [| "c-f" |]
                p.Filtered |> Expect.equal "gone from the filter" [| "c-f" |]
            }

            test "removing contexts of every kind: each takes its order, a feeding its supplements" {
                plan
                    [|
                        drug "c-d" "o-d"
                        nutrition "c-f" NutritionCategory.EnteralFeeding [| "o-f" |]
                        { nutrition "c-s" NutritionCategory.EnteralSupplement [| "o-s" |] with LinkedTo = Some "c-f" }
                        nutrition "c-t" NutritionCategory.TPN [| "o-t" |]
                    |]
                |> OrderPlan.removeOrderContexts [| "c-d"; "c-f" |]
                |> ids
                |> Expect.equal "the tpn's order" [| "o-t" |]
            }

            test "an order context into the plan as a medication context, once, and only narrowed to one order" {
                let newId () = "c-new"

                let workbench =
                    { PlanContext.create "" OrderCategory.Medication (context [| scenario "o-p" |]) with
                        Totals =
                            [
                                {
                                    Item = TotalItem.Volume
                                    Label = "volume"
                                    Unit = "mL/kg/dag"
                                    Norm = Totals.noNorm
                                    Value = Valid "5 ml"
                                    NormText = Valid ""
                                    State = TotalState.WithinNorm
                                    Source = NormSource.Standard
                                }
                            ]
                    }

                let p =
                    plan [| drug "c-d" "o-drug" |]
                    |> OrderPlan.addOrderContext newId workbench
                    |> Result.defaultWith (fun e -> failtest $"{e}")

                let added = p.Contexts[1]
                added.Id |> Expect.equal "the minted id" "c-new"
                added.Category |> Expect.equal "a medication" OrderCategory.Medication

                added.Context.Filter.Generic
                |> Expect.equal "the workbench as it was" (Some "paracetamol")

                added.Totals
                |> totalOf TotalItem.Volume
                |> Expect.equal
                    "with its intake"
                    (Some
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = Totals.noNorm
                            Value = Valid "5 ml"
                            NormText = Valid ""
                            State = TotalState.WithinNorm
                            Source = NormSource.Standard
                        })
                ids p |> Expect.equal "its order after the others" [| "o-drug"; "o-p" |]

                p
                |> OrderPlan.addOrderContext newId workbench
                |> Expect.equal "the same order twice refused" (Error(OrderPlanError.OrderHeld "o-p"))

                let wide = { workbench with Context = context [| scenario "o-1"; scenario "o-2" |] }

                plan [||]
                |> OrderPlan.addOrderContext newId wide
                |> Expect.equal "a workbench not narrowed refused" (Error(OrderPlanError.NotNarrowed 2))
            }

            test "the plan takes any number of orders of every category" {
                let newId () = "c-new"
                let second = nutrition "" NutritionCategory.EnteralFeeding [| "o-f-2" |]

                plan [| nutrition "c-f" NutritionCategory.EnteralFeeding [| "o-f" |] |]
                |> OrderPlan.addOrderContext newId second
                |> Result.map ids
                |> Expect.equal "a second feeding" (Ok [| "o-f"; "o-f-2" |])

                plan [||]
                |> OrderPlan.addOrderContext newId (nutrition "" NutritionCategory.EnteralSupplement [| "o-s" |])
                |> Result.map ids
                |> Expect.equal "a supplement on its own, which the link rules decide on" (Ok [| "o-s" |])
            }
        ]


/// The fixtures of the evaluation: fresh pick lists, a held selection, a context on them.
module EvaluateFixtures =

    let order = Fixtures.order

    let disc = Informedica.GenForm.Lib.Types.Discontinuous "3-4 x/dag"
    let once = Informedica.GenForm.Lib.Types.Once "eenmalig"

    let fresh: Filter =
        {
            Indications = [| "koorts"; "pijn" |]
            Generics = [| "paracetamol"; "ibuprofen" |]
            Routes = [| "or"; "rect" |]
            Forms = [| "tablet"; "zetpil" |]
            DoseTypes = [| disc; once |]
            Diluents = [||]
            Components = [||]
            DoseRuleComponents = [||]
            Indication = None
            Generic = None
            Route = None
            Form = None
            DoseType = None
            Diluent = None
            SelectedComponents = ComponentSelection.AllComponents
            PickedProducts = [||]
        }

    let held: Filter =
        { fresh with
            Indications = [| "stale" |]
            Generics = [| "Paracetamol" |]
            DoseTypes = [| disc |]
            Indication = Some "koorts"
            Generic = Some "Paracetamol"
            Route = Some "iv"
            Form = None
            DoseType = Some disc
            Diluents = [| "NaCl 0.9%" |]
            Components = [| "paracetamol" |]
            Diluent = Some "NaCl 0.9%"
            SelectedComponents = ComponentSelection.Selected [ "paracetamol" ]
            PickedProducts = [||]
        }

    let child =
        PatientData.unknown
        |> SamplePatients.withDepartment (Some "ICK")
        |> SamplePatients.withGender CoreGender.Male
        |> SamplePatients.withAge [ Patient.AgeParts.Days 3650 ]
        |> SamplePatients.withWeightInKg 32m
        |> SamplePatients.withHeightInCm 140m

    let pcmScenario: OrderScenario =
        {
            No = 1
            Name = "paracetamol"
            Indication = "koorts"
            Form = "zetpil"
            Route = "rect"
            DoseType = disc
            Diluent = None
            Component = Some "paracetamol"
            Item = Some "paracetamol"
            Diluents = [||]
            Components = [| "paracetamol" |]
            Items = [| "paracetamol" |]
            Prescription = [||]
            Preparation = [||]
            Administration = [||]
            Order = order
            UseAdjust = true
            UseRenalRule = false
            RenalRule = None
            FitsOnlyWithoutDivisible = false
            RulesNoLongerApply = false
            NotRecalculated = false
            DoseChangedToFitTime = false
            ProductsIds = [||]
            Access = AnyAccess
            PreparationText = ""
            ShelfLife = None
            StorageCondition = ""
        }

    let pcmContext: OrderContext =
        {
            Filter = held
            PatientData = child
            Scenarios = [| pcmScenario |]
            Argumentation = None
        }


    /// One row of the "RuleSets" sheet.
    let ruleSetRow category label indication generic : Informedica.GenForm.Lib.Types.Data.RuleSetData =
        {
            Category = category
            Label = label
            Indication = indication
            Generic = generic
            Location = None
            Department = None
        }


open EvaluateFixtures


let evaluateTests =
    testList
        "evaluation"
        [
            test "a selection still offered narrows its list to it, in the fresh spelling" {
                let f = Filter.reconcile fresh held
                f.Indication |> Expect.equal "kept" (Some "koorts")
                f.Indications |> Expect.equal "narrowed" [| "koorts" |]
                f.Generic |> Expect.equal "kept as held" (Some "Paracetamol")
                f.Generics |> Expect.equal "the fresh spelling" [| "paracetamol" |]
                f.DoseType |> Expect.equal "kept" (Some disc)
                f.DoseTypes |> Expect.equal "narrowed" [| disc |]
            }

            test "a selection no longer offered is dropped and the fresh list kept whole" {
                let f = Filter.reconcile fresh held
                f.Route |> Expect.equal "dropped" None
                f.Routes |> Expect.equal "the fresh routes" [| "or"; "rect" |]
                f.Form |> Expect.equal "none held, none picked" None
                f.Forms |> Expect.equal "the fresh forms" [| "tablet"; "zetpil" |]

                let f =
                    Filter.reconcile
                        fresh
                        { held with
                            DoseType = Some once
                            DoseTypes = [| disc; once |]
                        }

                f.DoseType |> Expect.equal "once is offered" (Some once)
                f.DoseTypes |> Expect.equal "narrowed to it" [| once |]

                let cont = Informedica.GenForm.Lib.Types.Continuous "continu"
                let f = Filter.reconcile { fresh with DoseTypes = [| once; cont |] } held
                f.DoseType |> Expect.equal "the held dose type is not offered" None
                f.DoseTypes |> Expect.equal "the held dose types stay" [| disc |]

                let f = Filter.reconcile { fresh with DoseTypes = [| once |] } held
                f.DoseType |> Expect.equal "not offered either" None

                f.DoseTypes
                |> Expect.equal "a fresh list of one entry is taken as it is" [| once |]
            }

            test "diluents, components and the selection among them pass through as held" {
                let f = Filter.reconcile fresh held
                f.Diluents |> Expect.equal "diluents" [| "NaCl 0.9%" |]
                f.Components |> Expect.equal "components" [| "paracetamol" |]
                f.Diluent |> Expect.equal "diluent" (Some "NaCl 0.9%")
                f.SelectedComponents
                |> Expect.equal "selected" (ComponentSelection.Selected [ "paracetamol" ])
            }

            test "nothing held: the fresh lists, nothing selected, the dose types as held" {
                let f =
                    Filter.reconcile
                        fresh
                        { fresh with
                            Indications = [||]
                            DoseTypes = [||]
                        }

                f
                |> Expect.equal "the fresh filter, no dose types yet" { fresh with DoseTypes = [||] }
            }

            test "a category without a rule set is refused" {
                [||]
                |> PlanContext.findRuleSet NutritionCategory.Lipid
                |> Expect.equal "refused" (Error(OrderPlanError.NoRuleSet NutritionCategory.Lipid))
            }

            test "a rule set without rows for the patient is refused as no rule set" {
                let feeding =
                    { nutritionRuleSet NutritionCategory.EnteralFeeding "Feeding" [||] [||] with
                        Rows = [| ruleSetData "voeding" "Nutrini" (Some "UMCU") None |]
                    }

                [ "UMCU"; "AMC" ]
                |> List.map (fun loc ->
                    [|
                        feeding |> RuleSet.forPatient { PatientData.unknown with Location = Some loc }
                    |]
                    |> PlanContext.findRuleSet NutritionCategory.EnteralFeeding
                    |> Result.isOk
                )
                |> Expect.equal "found at UMCU, refused at AMC" [ true; false ]
            }

            test "a rule set for a patient narrows to the names of the rows that apply to that patient" {
                let set =
                    {
                        Kind = RuleSetKind.EmergencyList
                        Label = "Noodlijst"
                        Rows =
                            [|
                                ruleSetData "Noodlijst intubatie" "fentanyl" None None
                                ruleSetData "Intubatie" "propofol" (Some "UMCU") None
                            |]
                    }

                let amc = { PatientData.unknown with Location = Some "AMC" }

                { pcmContext with
                    PatientData = amc
                    Filter =
                        { fresh with
                            Indications = [| "Noodlijst intubatie"; "Intubatie" |]
                            Generics = [| "fentanyl"; "propofol" |]
                        }
                }
                |> OrderContext.narrowToRuleSet (set |> RuleSet.forPatient amc)
                |> fun ctx -> ctx.Filter.Indications, ctx.Filter.Generics
                |> Expect.equal "no UMCU names at AMC" ([| "Noodlijst intubatie" |], [| "fentanyl" |])
            }

            test "a narrowing that leaves one generic without its choice is evaluated again, which picks it" {
                let workbench =
                    { pcmContext with
                        Filter =
                            { fresh with
                                Indications = [| "voeding" |]
                                Generics = [| "glucose" |]
                                DoseTypes = [| disc |]
                            }
                    }

                let rounds = ref 0

                // the first evaluation offers more generics than the category allows and picks
                // none; the next reads the list of one it is given as its choice, as the rule
                // lookup does
                let evaluate (ctx: OrderContext) =
                    rounds.Value <- rounds.Value + 1

                    let generics =
                        if rounds.Value = 1 then
                            [| "glucose"; "paracetamol" |]
                        else
                            ctx.Filter.Generics

                    Ok
                        { ctx with
                            Filter =
                                { ctx.Filter with
                                    Indications = [| "voeding" |]
                                    Indication = Some "voeding"
                                    Generics = generics
                                    Generic = generics |> Array.tryExactlyOne
                                    DoseTypes = [| disc |]
                                    DoseType = Some disc
                                }
                        }

                match
                    workbench
                    |> evaluate
                    |> Result.bind (OrderContext.settle id (OrderContext.narrowToRuleSet Fixtures.ruleSets[0]) evaluate)
                with
                | Ok r ->
                    r.Filter.Generic |> Expect.equal "the one generic picked" (Some "glucose")
                    rounds.Value |> Expect.equal "evaluated twice" 2
                | Error e -> failtest $"{e}"
            }

            test "settling stops once an evaluation changes nothing the narrowing keeps" {
                // a context made afresh, as for a patient without weight or height: a list of one
                // and no choice, which no evaluation picks
                let open' =
                    { pcmContext with
                        Filter =
                            { fresh with
                                Generics = [| "glucose" |]
                                Generic = None
                            }
                    }

                let rounds = ref 0

                let evaluate (ctx: OrderContext) =
                    rounds.Value <- rounds.Value + 1
                    Ok ctx

                open'
                |> OrderContext.settle id id evaluate
                |> Expect.equal "the context as it was" (Ok open')

                rounds.Value |> Expect.equal "evaluated once" 1
            }

            test "settling stops after five rounds when every evaluation changes something" {
                let open' =
                    { pcmContext with
                        Filter =
                            { fresh with
                                Generics = [| "glucose" |]
                                Generic = None
                            }
                    }

                let rounds = ref 0

                let evaluate (ctx: OrderContext) =
                    rounds.Value <- rounds.Value + 1

                    Ok
                        { ctx with
                            Filter =
                                { ctx.Filter with Routes = Array.append ctx.Filter.Routes [| $"r%i{rounds.Value}" |] }
                        }

                open'
                |> OrderContext.settle id id evaluate
                |> Result.isOk
                |> Expect.isTrue "an answer"
                rounds.Value |> Expect.equal "five rounds" 5
            }

            test "a narrowing that leaves no list of one without its choice is evaluated once" {
                let workbench =
                    { pcmContext with
                        Filter =
                            { fresh with
                                Indications = [| "voeding" |]
                                Generics = [| "glucose"; "paracetamol" |]
                                DoseTypes = [| disc |]
                            }
                    }

                let rounds = ref 0

                let evaluate (ctx: OrderContext) =
                    rounds.Value <- rounds.Value + 1

                    Ok
                        { ctx with
                            Filter =
                                { ctx.Filter with
                                    Indications = [| "voeding" |]
                                    Indication = Some "voeding"
                                    Generics = [| "glucose"; "paracetamol" |]
                                    Routes = [| "iv"; "or" |]
                                    Forms = [| "vloeistof"; "poeder" |]
                                    DoseTypes = [| disc |]
                                    DoseType = Some disc
                                }
                        }

                let set = nutritionRuleSet NutritionCategory.TPN "TPN" [| "voeding" |] [| "glucose"; "paracetamol" |]

                workbench
                |> evaluate
                |> Result.bind (OrderContext.settle id (OrderContext.narrowToRuleSet set) evaluate)
                |> Result.isOk
                |> Expect.isTrue "evaluated"
                rounds.Value |> Expect.equal "evaluated once" 1
            }

            test "no totals data, or no scenario: no totals" {
                pcmContext
                |> OrderContext.contextTotals [||] [||] [||] [||]
                |> Expect.equal "no data" Totals.empty

                { pcmContext with Scenarios = [||] }
                |> OrderContext.contextTotals [||] [||] [||] [||]
                |> Expect.equal "no scenario" Totals.empty
            }
        ]


/// A provider holding no rules: what the rule lookup reads answers empty, every other resource
/// raises, so a test sees which branch the lookup takes and nothing else.
type NoRules() =
    interface Resources.IResourceProvider with
        // the rule lookup reads the additives; there are none
        member _.Get(key: Resources.ResourceKey<'T>) : 'T =
            if key.Name = Resources.Keys.isAdditive.Name then
                box (fun (_: string) -> false) :?> 'T
            elif key.Name = Resources.Keys.productPredilutions.Name then
                box Array.empty<ProductPredilution> :?> 'T
            else
                raise (System.Collections.Generic.KeyNotFoundException key.Name)

        member _.GetData() = raise (System.NotImplementedException())

        member _.GetUnitMappings() = raise (System.NotImplementedException())

        member _.GetRouteMappings() = [||]

        member _.GetValidForms() = raise (System.NotImplementedException())

        member _.GetFormRoutes() = [||]

        member _.GetFormularyProducts() = raise (System.NotImplementedException())

        member _.GetReconstitution() = raise (System.NotImplementedException())

        member _.GetParenteralMeds() = raise (System.NotImplementedException())

        member _.GetEnteralFeeding() = raise (System.NotImplementedException())

        member _.GetProducts() = raise (System.NotImplementedException())

        member _.GetDoseRules() = [||]
        member _.GetSolutionRules() = [||]
        member _.GetRenalRules() = [||]

        member _.GetTotals() = raise (System.NotImplementedException())

        member _.GetGStandProvider() = raise (System.NotImplementedException())

        member _.GetDepartments() = Resources.distinctNames []

        member _.GetLocations() = [||]

        member _.GetResourceInfo() = raise (System.NotImplementedException())


/// A provider whose load failed: every keyed read raises but the additives, which a failed load
/// answers as none, the rules read empty and there are no departments.
type NotLoaded() =
    inherit NoRules()

    interface Resources.IResourceProvider with
        member _.Get(key: Resources.ResourceKey<'T>) : 'T =
            if key.Name = Resources.Keys.isAdditive.Name then
                box (fun (_: string) -> false) :?> 'T
            elif key.Name = Resources.Keys.productPredilutions.Name then
                box Array.empty<ProductPredilution> :?> 'T
            else
                raise (System.Collections.Generic.KeyNotFoundException())


/// One dose rule built from a data row as the loader builds them, for the department it names:
/// paracetamol for a fever, once, rectally, on ICK. The row narrows to no form: the rule takes
/// its form from the one product attached, a suppository.
module RuleFixtures =

    let private emptyGeneric: GenericData =
        {
            Name = ""
            Form = ""
            Brand = ""
            GPKs = [||]
            HPKs = [||]
        }

    let private emptyLimit: DoseLimitData =
        {
            CmpBased = false
            Component = ""
            Substance = ""
            DoseUnit = ""
            MinQty = None
            MaxQty = None
            MinQtyAdj = None
            MaxQtyAdj = None
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
            MinRate = None
            MaxRate = None
            MinRateAdj = None
            MaxRateAdj = None
        }

    let private emptySchedule: ScheduleData =
        {
            DoseType = "once"
            DoseText = ""
            Freqs = [||]
            AdjustUnit = ""
            FreqUnit = ""
            RateUnit = ""
            MinTime = None
            MaxTime = None
            TimeUnit = ""
            MinInt = None
            MaxInt = None
            IntUnit = ""
            MinDur = None
            MaxDur = None
            DurUnit = ""
            DoseLimitData = emptyLimit
        }

    let private emptyCategory: PatientCategoryData =
        {
            Location = ""
            Dep = ""
            IsAdult = false
            Gender = AnyGender
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinBSA = None
            MaxBSA = None
            MinGestAge = None
            MaxGestAge = None
            MinPMAge = None
            MaxPMAge = None
        }

    /// The row: the department in its patient category.
    let row (department: string) : DoseRuleData =
        {
            Id = HashId.empty
            RowId = HashId.empty
            RowNo = 0
            RuleId = HashId.empty
            GrpId = HashId.empty
            GrpNo = 0
            Source = "FTK"
            SourceText = ""
            Generic = { emptyGeneric with Name = "paracetamol" }
            Indication = "koorts"
            Route = "RECTAAL"
            PatientText = ""
            Patient = { emptyCategory with Dep = department }
            ScheduleText = ""
            ScheduleData =
                { emptySchedule with
                    DoseLimitData =
                        { emptyLimit with
                            Component = "paracetamol"
                            Substance = "paracetamol"
                            DoseUnit = "mg"
                            MaxQty = Some(BigRational.FromInt 100)
                        }
                }
            Validated = None
            FreqCheck = None
            DoseCheck = None
        }

    /// The route mapping the rules are built with.
    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "RECTAAL"
                Short = "rect"
            }
        |]

    /// The one product: a paracetamol suppository, given rectally.
    let private suppository = Product.create "paracetamol" "zetpil" "RECTAAL" [| "paracetamol" |]

    /// The dose rules the loader builds from the rows, with the suppository to attach.
    let rules (rows: DoseRuleData[]) =
        DoseRuleLoader.fromData routeMapping [||] [| suppository |] [||] rows |> fst

    /// A second row beside the first: the same suppository, for pain, at most 20 mg/kg, so its rule
    /// needs a weight. The first row, for a fever at most 100 mg, needs none.
    let perKgRow department =
        let r = row department

        { r with
            Indication = "pijn"
            ScheduleData =
                { r.ScheduleData with
                    AdjustUnit = "kg"
                    DoseLimitData =
                        { r.ScheduleData.DoseLimitData with
                            MaxQty = None
                            MaxQtyAdj = Some(BigRational.FromInt 20)
                        }
                }
        }

    /// The row with a per kg limit beside an absolute one: 5 to 20 mg/kg and 50 to 100 mg. For a
    /// child of 10 kg the per kg limit allows 50 to 200 mg, so the two overlap and both stay.
    let overlapRow department =
        let r = row department

        { r with
            ScheduleData =
                { r.ScheduleData with
                    AdjustUnit = "kg"
                    DoseLimitData =
                        { r.ScheduleData.DoseLimitData with
                            MinQty = Some(BigRational.FromInt 50)
                            MaxQty = Some(BigRational.FromInt 100)
                            MinQtyAdj = Some(BigRational.FromInt 5)
                            MaxQtyAdj = Some(BigRational.FromInt 20)
                        }
                }
        }

    /// A row of the suppository for the indication, with the adjust unit, the dose limit and the
    /// patient category changed.
    let rowFor indication adjustUnit limit category =
        let r = row "ICK"

        { r with
            Indication = indication
            Patient = category r.Patient
            ScheduleData =
                { r.ScheduleData with
                    AdjustUnit = adjustUnit
                    DoseLimitData = limit r.ScheduleData.DoseLimitData
                }
        }

    /// At most 20 mg/kg in place of the 100 mg of the row.
    let perKg (dl: DoseLimitData) =
        { dl with
            MaxQty = None
            MaxQtyAdj = Some(BigRational.FromInt 20)
        }

    /// At most 600 mg/m2 in place of the 100 mg of the row.
    let perM2 (dl: DoseLimitData) =
        { dl with
            MaxQty = None
            MaxQtyAdj = Some(BigRational.FromInt 600)
        }

    /// The patient category of adults.
    let adults (c: PatientCategoryData) = { c with IsAdult = true }


    /// The patient category of children below 18 years.
    let children (c: PatientCategoryData) = { c with MaxAge = Some(BigRational.FromInt(18 * 365)) }


    /// The rules for every age, for adults and for children: for every age an absolute, a per kg
    /// and a per m2 rule; for adults an absolute and a per kg rule; for children below 18 years an
    /// absolute rule.
    let adultsAndChildren () =
        rules
            [|
                rowFor "koorts" "" id id
                rowFor "pijn" "kg" perKg id
                rowFor "kanker pijn" "m2" perM2 id
                rowFor "volwassen koorts" "" id adults
                rowFor "volwassen pijn" "kg" perKg adults
                rowFor "kind koorts" "" id children
            |]

    /// The dose rules with a change to each of their products.
    let mapProducts f (rules: DoseRule[]) =
        rules
        |> Array.map (fun dr ->
            { dr with
                ComponentLimits =
                    dr.ComponentLimits
                    |> Array.map (fun cl -> { cl with Products = cl.Products |> Array.map f })
            }
        )

    /// The rules of both rows for the department ICK.
    let feverAndPain () =
        let dep = "ICK"
        rules [| row dep; perKgRow dep |]


    /// A patient of the department ICK with the age in years, the adult mark, the weight in kg
    /// and the height in cm.
    let patient years marked weight height =
        let withAge pat =
            match years with
            | Some y ->
                pat
                |> SamplePatients.withAge [ Patient.AgeParts.Days(y * 365N |> BigRational.ToInt32) ]
            | None -> pat

        { PatientData.unknown with AdultMark = CoreAdultMark.MarkableAdult marked }
        |> withAge
        |> SamplePatients.withWeight (weight |> Option.map (BigRational.toDecimal >> CoreWeightValue.weightInKg))
        |> SamplePatients.withHeight (height |> Option.map (BigRational.toDecimal >> CoreHeightValue.heightInCm))
        |> SamplePatients.withDepartment (Some "ICK")


/// A provider holding the dose rules given and the route mapping they are built with.
type RulesOf(rules: DoseRule[]) =
    inherit NoRules()

    interface Resources.IResourceProvider with
        member _.GetDoseRules() = rules
        member _.GetRouteMappings() = RuleFixtures.routeMapping


/// A provider holding one intravenous rule for vancomycin: a vial of 50 mg/mL, a dilution limit of
/// 9 to 11 mg/mL and no diluent, so the medication cannot become an order.
type UndilutedVancomycin() =
    inherit NoRules()

    let mgPerMl = Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter

    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
        |]

    let vial =
        { Product.create "vancomycine" "injectievloeistof" "INTRAVENEUS" [| "vancomycine" |] with
            FormQuantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter
            Substances =
                [|
                    {
                        Name = "vancomycine"
                        Concentration = 50N |> ValueUnit.singleWithUnit mgPerMl |> Some
                        MolarConcentration = None
                    }
                |]
        }

    let row =
        let r = RuleFixtures.row "ICK"

        { r with
            Generic = { r.Generic with Name = "vancomycine" }
            Indication = "infectie"
            Route = "INTRAVENEUS"
            ScheduleData =
                { r.ScheduleData with
                    DoseLimitData =
                        { r.ScheduleData.DoseLimitData with
                            Component = "vancomycine"
                            Substance = "vancomycine"
                        }
                }
        }

    let solutionRule: SolutionRule =
        {
            Id = HashId.empty
            DataId = RuleDataId.empty
            SourceText = ""
            GPKs = [||]
            HPKs = [||]
            ShelfLife = None
            StorageCondition = ""
            MinPh = None
            MaxPh = None
            SameLine = [||]
            NotSameLine = [||]
            Notes = ""
            PrepText = ""
            AdminText = ""
            Generic = "vancomycine"
            Form = None
            Route = "INTRAVENEUS"
            Indication = None
            DoseType = NoDoseType
            PatientCategory = PatientCategory.empty
            Dose = Informedica.GenCore.Lib.Ranges.MinMax.empty
            AdjustUnit = None
            Diluents = [||]
            SolutionLimit = SolutionRule.SolutionLimit.empty
            DilutionLimits =
                [|
                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "vancomycine") with
                        Concentration =
                            Informedica.GenCore.Lib.Ranges.MinMax.createInclIncl
                                (9N |> ValueUnit.singleWithUnit mgPerMl)
                                (11N |> ValueUnit.singleWithUnit mgPerMl)
                    }
                |]
        }

    interface Resources.IResourceProvider with
        member _.GetDoseRules() =
            DoseRuleLoader.fromData routeMapping [||] [| vial |] [||] [| row |] |> fst
        member _.GetSolutionRules() = [| solutionRule |]
        member _.GetRouteMappings() = routeMapping


/// The electrolyte and glucose mixture as the production sheet holds it: a dose rule without dose values
/// for no department, 3 to 16 kg, and a solution rule for ICK from a weight in grams that limits both
/// components per kg.
module Electrolytes =

    open Informedica.GenCore.Lib.Ranges

    let mL = Units.Volume.milliLiter
    let kg = Units.Weight.kiloGram
    let gram = Units.Weight.gram


    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
        |]


    let product generic =
        { Product.create generic "vloeistof" "INTRAVENEUS" [| generic |] with
            FormQuantities = 10N |> ValueUnit.singleWithUnit mL
        }


    /// A row of the electrolyte and glucose mixture, 3 to 16 kg, without dose values, for no department.
    let row cmp : DoseRuleData =
        let r = RuleFixtures.row ""

        { r with
            Generic = { r.Generic with Name = "electrolyt/glucose mengsel" }
            Indication = "Parenterale suppletie"
            Route = "INTRAVENEUS"
            Patient =
                { r.Patient with
                    MinWeight = Some 3000N
                    MaxWeight = Some 16000N
                }
            ScheduleData =
                { r.ScheduleData with
                    DoseType = "timed"
                    Freqs = [| 1N |]
                    FreqUnit = "dag"
                    MinTime = Some 20N
                    MaxTime = Some 24N
                    TimeUnit = "uur"
                    AdjustUnit = "kg"
                    DoseLimitData =
                        { r.ScheduleData.DoseLimitData with
                            Component = cmp
                            Substance = ""
                            DoseUnit = "mL"
                            MaxQty = None
                        }
                }
        }


    let perKg max =
        MinMax.createInclIncl
            (0N |> ValueUnit.singleWithUnit (mL |> ValueUnit.per kg))
            (max |> ValueUnit.singleWithUnit (mL |> ValueUnit.per kg))


    /// The solution rule for ICK, from minWeight to 16 kg, in grams: at most 6 and 2 mL per kg.
    let solutionRule minWeight : SolutionRule =
        let limit u = ValueUnit.singleWithUnit u >> Limit.inclusive >> Some

        {
            Id = HashId.empty
            DataId = RuleDataId.empty
            SourceText = ""
            GPKs = [||]
            HPKs = [||]
            ShelfLife = None
            StorageCondition = ""
            MinPh = None
            MaxPh = None
            SameLine = [||]
            NotSameLine = [||]
            Notes = ""
            PrepText = ""
            AdminText = ""
            Generic = "electrolyt/glucose mengsel"
            Form = None
            Route = "INTRAVENEUS"
            Indication = Some "Parenterale suppletie"
            DoseType = NoDoseType
            PatientCategory =
                { PatientCategory.empty with
                    Department = Some "ICK"
                    Weight =
                        MinMax.create
                            (minWeight |> limit gram)
                            (16000N |> ValueUnit.singleWithUnit gram |> Limit.exclusive |> Some)
                }
            Dose = MinMax.empty
            AdjustUnit = Some kg
            Diluents = [||]
            SolutionLimit =
                { SolutionRule.SolutionLimit.empty with
                    DoseFraction = { MinMax.empty with Max = 1N |> limit Units.Count.times }
                }
            DilutionLimits =
                [|
                    { SolutionRule.DilutionLimit.create (DilutionTarget.Component "NaCl 3%") with
                        QuantityAdjust = perKg 6N
                    }
                    { SolutionRule.DilutionLimit.create (DilutionTarget.Component "KCl 7,4%") with
                        QuantityAdjust = perKg 2N
                    }
                |]
        }


    /// A patient of a year old in the department, with a weight in kg.
    let patient department weightKg =
        PatientData.unknown
        |> SamplePatients.withDepartment (Some department)
        |> SamplePatients.withAge [ Patient.AgeParts.Days 365 ]
        |> SamplePatients.withWeightInGram (weightKg * 1000N |> BigRational.toDecimal)


/// The electrolyte and glucose mixture with a solution rule for ICK from minWeight grams, and the products
/// given.
type ElectrolyteRules(minWeight, products) =
    inherit NoRules()

    let solutionRules = [| Electrolytes.solutionRule minWeight |]

    interface Resources.IResourceProvider with
        member _.GetDoseRules() =
            [| Electrolytes.row "NaCl 3%"; Electrolytes.row "KCl 7,4%" |]
            |> DoseRuleLoader.fromData Electrolytes.routeMapping [||] products solutionRules
            |> fst

        member _.GetSolutionRules() = solutionRules
        member _.GetRouteMappings() = Electrolytes.routeMapping
        member _.GetDepartments() = Resources.distinctNames [ Some "ICK"; Some "NEO" ]
        member _.GetLocations() = [||]


/// The rules for a patient without a department: the lookup runs on the context as held,
/// where it used to answer a context made afresh and no rules.
let rulesTests =
    testList
        "the rules for a patient without a department"
        [
            test "a patient without a department keeps its context: the selection, the components and the scenarios" {
                let held =
                    { EvaluateFixtures.pcmContext with
                        PatientData = EvaluateFixtures.child |> SamplePatients.withDepartment None
                    }

                let ctx, rules = held |> OrderContext.getRules OrderLogging.noOp (NoRules())

                rules |> Expect.equal "no rules to find" (Ok [||])
                ctx.Scenarios |> Expect.equal "the scenarios as held" held.Scenarios

                ctx.Filter.SelectedComponents
                |> Expect.equal "the selection as held" held.Filter.SelectedComponents

                ctx.Filter.Diluents |> Expect.equal "the diluents as held" held.Filter.Diluents
                ctx.PatientData
                |> Patient.getDepartment
                |> Expect.equal "still no department" None
            }

            test "a patient with a department is treated the same" {
                let held =
                    { EvaluateFixtures.pcmContext with
                        PatientData = EvaluateFixtures.child |> SamplePatients.withDepartment (Some "ICK")
                    }

                let ctx, rules = held |> OrderContext.getRules OrderLogging.noOp (NoRules())

                rules |> Expect.equal "no rules to find" (Ok [||])
                ctx.Scenarios |> Expect.equal "the scenarios as held" held.Scenarios
            }

            test "without a weight and a height the context is made afresh" {
                let held =
                    { EvaluateFixtures.pcmContext with
                        PatientData = EvaluateFixtures.child |> SamplePatients.withWeight None
                    }

                let ctx, rules = held |> OrderContext.getRules OrderLogging.noOp (NoRules())

                rules |> Expect.equal "no rules" (Ok [||])
                ctx.Scenarios |> Expect.isEmpty "afresh: no scenarios"
            }

            test "the context afresh keeps the patient's department: none stays none, and the lists are the rules'" {
                let fresh =
                    EvaluateFixtures.child
                    |> SamplePatients.withDepartment None
                    |> OrderContext.create OrderLogging.noOp (NoRules())

                fresh.PatientData
                |> Patient.getDepartment
                |> Expect.equal "still no department" None
                fresh.Filter.Forms |> Expect.isEmpty "no rules, no forms"
                fresh.Scenarios |> Expect.isEmpty "no scenarios"

                let own =
                    EvaluateFixtures.child
                    |> SamplePatients.withDepartment (Some "NEO")
                    |> OrderContext.create OrderLogging.noOp (NoRules())

                own.PatientData
                |> Patient.getDepartment
                |> Expect.equal "its own department" (Some "NEO")
            }

            test "a rule for the department of the patient is offered, and its form survives the reconcile" {
                let rules = RuleFixtures.rules [| RuleFixtures.row "ICK" |]
                rules |> Expect.isNonEmpty "the fixture builds a rule"

                let provider = RulesOf rules
                let patient = EvaluateFixtures.child |> SamplePatients.withDepartment (Some "ICK")
                let fresh = patient |> OrderContext.create OrderLogging.noOp provider

                fresh.Filter.Forms |> Expect.equal "the rule's form is offered" [| "zetpil" |]
                fresh.Filter.Generics
                |> Expect.equal "the rule's generic is offered" [| "paracetamol" |]

                let held =
                    { fresh with
                        Filter =
                            { fresh.Filter with
                                Form = Some "zetpil"
                                Generic = Some "paracetamol"
                            }
                    }

                let reconciled = held |> OrderContext.reconcile OrderLogging.noOp provider

                Filter.dropped held.Filter reconciled.Filter |> Expect.isFalse "no pick dropped"
                reconciled.Filter.Form |> Expect.equal "the form kept" (Some "zetpil")
                reconciled.Filter.Forms |> Expect.equal "the form alone" [| "zetpil" |]
            }

            test "a rule for another department is not offered to a patient without one" {
                let rules = RuleFixtures.rules [| RuleFixtures.row "NEO" |]
                let fresh =
                    EvaluateFixtures.child
                    |> SamplePatients.withDepartment None
                    |> OrderContext.create OrderLogging.noOp (RulesOf rules)

                fresh.Filter.Forms |> Expect.isEmpty "not for a patient without a department"
            }

            test "a provider whose load failed answers an empty context and keeps the patient's department" {
                let fresh =
                    EvaluateFixtures.child
                    |> SamplePatients.withDepartment None
                    |> OrderContext.create OrderLogging.noOp (NotLoaded())

                fresh.Filter.Forms |> Expect.isEmpty "no forms"
                fresh.PatientData
                |> Patient.getDepartment
                |> Expect.equal "still no department" None
            }

            test "a department alone filters on the department: its own rules, not another ward's" {
                let neo = RuleFixtures.rules [| RuleFixtures.row "NEO" |]
                let ick = RuleFixtures.rules [| RuleFixtures.row "ICK" |]
                let rules = Array.append neo ick
                (neo.Length, ick.Length) |> Expect.equal "the fixture builds a rule each" (1, 1)

                let filterFor department =
                    rules
                    |> Api.filterDoseRules
                        (RulesOf rules)
                        { Informedica.GenForm.Lib.Filter.doseFilter with
                            PatientData = PatientData.unknown |> SamplePatients.withDepartment department
                        }
                    |> Array.map _.PatientCategory.Department

                filterFor (Some "NEO") |> Expect.equal "NEO's rule only" [| Some "NEO" |]

                filterFor None
                |> Expect.equal "no patient: every rule" [| Some "NEO"; Some "ICK" |]
            }

            test
                "the lists the rules give a context are among those of the context afresh, with or without a department" {
                // a rule without a department, so that it applies with and without a department
                let provider = RulesOf(RuleFixtures.rules [| RuleFixtures.row "" |])

                let within name (narrowed: 'a[]) (all: 'a[]) =
                    narrowed
                    |> Array.forall (fun x -> all |> Array.contains x)
                    |> Expect.isTrue $"%s{name} among those afresh"

                for department in [ None; Some "ICK" ] do
                    let fresh =
                        EvaluateFixtures.child
                        |> SamplePatients.withDepartment department
                        |> OrderContext.create OrderLogging.noOp provider

                    fresh.Filter.Forms |> Expect.isNonEmpty "the rule's form afresh"

                    let ctx, _ = fresh |> OrderContext.getRules OrderLogging.noOp provider

                    ctx.Filter.Forms |> Expect.isNonEmpty "the rule's form for the context"
                    within "indications" ctx.Filter.Indications fresh.Filter.Indications
                    within "generics" ctx.Filter.Generics fresh.Filter.Generics
                    within "routes" ctx.Filter.Routes fresh.Filter.Routes
                    within "forms" ctx.Filter.Forms fresh.Filter.Forms
                    within "dose types" ctx.Filter.DoseTypes fresh.Filter.DoseTypes
            }

            test "made afresh, the context keeps its argumentation" {
                let held =
                    { EvaluateFixtures.pcmContext with
                        PatientData = EvaluateFixtures.child |> SamplePatients.withWeight None
                        Argumentation = Some "Sepsis, hogere dosis in overleg met de apotheek"
                    }

                let ctx, _ = held |> OrderContext.getRules OrderLogging.noOp (NoRules())

                ctx.Scenarios |> Expect.isEmpty "afresh: no scenarios"
                ctx.Argumentation |> Expect.equal "the text kept" held.Argumentation
            }
        ]


/// The order context offers only the rules that can be prescribed for the patient: a rule that
/// needs a weight is not offered without one.
let prescribableTests =
    let logger = OrderLogging.noOp

    let provider () =
        RulesOf(RuleFixtures.feverAndPain ()) :> Resources.IResourceProvider

    let noWeight = RuleFixtures.patient (Some 40N) false None None
    let weightOnly = RuleFixtures.patient (Some 40N) false (Some 70N) None

    let measured =
        [ 1N / 10N, 3N, 50N; 6N, 20N, 115N; 30N, 70N, 175N ]
        |> List.map (fun (a, w, h) -> RuleFixtures.patient (Some a) false (Some w) (Some h))

    // the warnings among the events a logger captured
    let capture () =
        let events = ResizeArray<Informedica.Logging.Lib.Event>()
        Informedica.Logging.Lib.Logging.create events.Add, events

    let warnings (events: ResizeArray<Informedica.Logging.Lib.Event>) =
        events
        |> Seq.filter (fun e -> e.Level = Informedica.Logging.Lib.Level.Warning)
        |> Seq.length

    // the options of the pick lists of a context whose rules for the patient all fail the check
    let unprescribableOptions provider (ctx: OrderContext) =
        let pat = ctx.PatientData

        let failing field options setPick =
            options
            |> Array.filter (fun o ->
                // the lookup matches the patient as create does
                { Filter.doseFilter with PatientData = pat }
                |> setPick o
                |> Api.filterPrescriptionRules provider
                |> Result.defaultValue [||]
                |> Array.exists (PrescriptionRule.isPrescribable pat)
                |> not
            )
            |> Array.map (fun o -> field, $"%A{o}")

        [|
            yield! failing "indication" ctx.Filter.Indications (fun o f -> { f with Indication = Some o })
            yield! failing "generic" ctx.Filter.Generics (fun o f -> { f with Generic = Some o })
            yield! failing "route" ctx.Filter.Routes (fun o f -> { f with Route = Some o })
            yield! failing "form" ctx.Filter.Forms (fun o f -> { f with Form = Some o })
            yield! failing "dose type" ctx.Filter.DoseTypes (fun o f -> { f with DoseType = Some o })
        |]

    testList
        "the order context offers only the rules that can be prescribed"
        [
            test "the fixture builds an absolute and a per kg rule" {
                RuleFixtures.feverAndPain ()
                |> Array.map (fun dr -> dr.Indication, dr.AdjustUnit)
                |> Array.sort
                |> Expect.equal "fever without, pain with kg" [| "koorts", None; "pijn", Some Units.Weight.kiloGram |]
            }

            test "without a weight only the fever is offered, with a weight both" {
                (noWeight |> OrderContext.create logger (provider ())).Filter.Indications
                |> Expect.equal "the fever" [| "koorts" |]

                (weightOnly |> OrderContext.create logger (provider ())).Filter.Indications
                |> Array.sort
                |> Expect.equal "both" [| "koorts"; "pijn" |]
            }

            test "a pick list never holds an option whose rules all fail the check" {
                let provider = provider ()

                for pat in [ noWeight; weightOnly ] do
                    pat
                    |> OrderContext.create logger provider
                    |> unprescribableOptions provider
                    |> Expect.isEmpty $"none for %A{pat.Weight}"
            }

            test "with a weight and a height every rule of the patient is offered and found" {
                let provider = provider ()

                for pat in measured do
                    let ctx = pat |> OrderContext.create logger provider

                    ctx.Filter.Indications
                    |> Array.sort
                    |> Expect.equal "both" [| "koorts"; "pijn" |]

                    for ind in ctx.Filter.Indications do
                        let _, rules =
                            { ctx with Filter = { ctx.Filter with Indication = Some ind } }
                            |> OrderContext.getRules logger provider

                        rules |> Result.map Array.length |> Expect.equal $"the rule of %s{ind}" (Ok 1)
            }

            test "no rule left after the check gives one warning, a rule left none" {
                let lookup pat =
                    let logger, events = capture ()

                    let rules =
                        { Filter.doseFilter with
                            PatientData = pat
                            Indication = Some "pijn"
                        }
                        |> FilterHelpers.getPrescribableRules logger (provider ())
                        |> Result.map Array.length

                    rules, events |> warnings

                noWeight |> lookup |> Expect.equal "no rule, one warning" (Ok 0, 1)
                weightOnly |> lookup |> Expect.equal "the rule, no warning" (Ok 1, 0)
            }
        ]


/// The per kg fields and the printed order follow the order of the scenario: a scenario uses the
/// dose per kg when an adjusted dose of its order has a limit, also beside an absolute limit.
let useAdjustTests =
    let child =
        PatientData.unknown
        |> SamplePatients.withAge [ Patient.AgeParts.Days 365 ]
        |> SamplePatients.withWeightInKg 10m
        |> SamplePatients.withHeightInCm 75m
        |> SamplePatients.withDepartment (Some "ICK")

    // the one scenario the row gives the child of 10 kg
    let scenarioOf row =
        let provider = RulesOf(RuleFixtures.rules [| row |]) :> Resources.IResourceProvider

        { Filter.doseFilter with PatientData = child }
        |> Api.filterPrescriptionRules provider
        |> Result.defaultWith (fun e -> failtest $"no rules: %A{e}")
        |> OrderContext.Helpers.evaluateRules Scenarios.testStart OrderLogging.noOp
        |> Array.exactlyOne
        |> function
            | Ok(ord, pr, _) -> OrderScenario.fromRule (fun _ -> false) false 0 pr ord
            | Error _ -> failtest "not evaluated"

    let prescription (sc: OrderScenario) =
        sc.Prescription |> Array.concat |> Array.map (sprintf "%A") |> String.concat " "

    let dep = "ICK"

    testList
        "the per kg fields and the print follow the order"
        [
            test "a rule whose per kg and absolute limits overlap uses the dose per kg" {
                let sc = RuleFixtures.overlapRow dep |> scenarioOf

                sc.Order
                |> EquationMapping.usesAdjust
                |> Expect.isTrue "the order has a per kg limit"
                sc.UseAdjust |> Expect.isTrue "the per kg fields"
            }

            test "an absolute rule does not use the dose per kg" {
                (RuleFixtures.row dep |> scenarioOf).UseAdjust
                |> Expect.isFalse "no per kg fields"
            }

            test "the printed order of the overlapping rule shows the dose per kg" {
                RuleFixtures.overlapRow dep
                |> scenarioOf
                |> prescription
                // the print marks values with # and units with |, so mg||/kg is the unit of a dose per kg
                |> Expect.stringContains "the dose per kg beside the dose" "mg||/kg"
            }
        ]


/// The rules are looked up for an adult, with or without a weight or a height, and for a child
/// with a weight; the check whether a rule can be prescribed then leaves out what a missing
/// measurement makes unusable.
/// The components a prescriber can switch on and off: the Components of a scenario and the options
/// of the order context.
let componentOptionTests =
    let child =
        PatientData.unknown
        |> SamplePatients.withAge [ Patient.AgeParts.Days 365 ]
        |> SamplePatients.withWeightInKg 10m
        |> SamplePatients.withHeightInCm 75m
        |> SamplePatients.withDepartment (Some "ICK")

    // the order and the rule of the one scenario the row gives the child of 10 kg
    let evaluated () =
        let provider = RulesOf(RuleFixtures.rules [| RuleFixtures.row "ICK" |]) :> Resources.IResourceProvider

        { Filter.doseFilter with PatientData = child }
        |> Api.filterPrescriptionRules provider
        |> Result.defaultWith (fun e -> failtest $"no rules: %A{e}")
        |> OrderContext.Helpers.evaluateRules Scenarios.testStart OrderLogging.noOp
        |> Array.exactlyOne
        |> function
            | Ok(ord, pr, _) -> ord, pr
            | Error _ -> failtest "not evaluated"

    // the rule with the main component, a glucose that is not an additive, and two additives
    let withComponents (pr: PrescriptionRule) =
        let cl = pr.DoseRule.ComponentLimits[0]

        let cmp name =
            { cl with
                Name = name
                Products = cl.Products |> Array.map (fun p -> { p with GPK = name })
            }

        { pr with DoseRule = { pr.DoseRule with ComponentLimits = [| cl; cmp "gluc"; cmp "NaCl"; cmp "KCl" |] } }

    let isAdditive gpk = [ "NaCl"; "KCl" ] |> List.contains gpk

    testList
        "the component options"
        [
            test "the Components of a scenario are the additives after the first component" {
                let ord, pr = evaluated ()

                (OrderScenario.fromRule isAdditive false 0 (pr |> withComponents) ord).Components
                |> Expect.equal "the glucose is not an option" [| "NaCl"; "KCl" |]
            }

            test "a scenario of one component keeps that component and has no options" {
                let ord, pr = evaluated ()
                let sc = OrderScenario.fromRule isAdditive false 0 pr ord

                sc.Component
                |> Expect.equal "the single component" (Some pr.DoseRule.ComponentLimits[0].Name)

                sc.Components |> Expect.isEmpty "no options"
            }

            test "the options of the order context are the Components of its one scenario" {
                let ord, pr = evaluated ()
                let sc = OrderScenario.fromRule isAdditive false 0 (pr |> withComponents) ord

                let ctx =
                    OrderContext.create OrderLogging.noOp (NoRules()) child
                    |> fun ctx -> { ctx with Scenarios = [| sc |] }

                (ctx |> OrderContext.updateFilterIfOneScenario).Filter.Components
                |> Expect.equal "the Components, the first not skipped" [| "NaCl"; "KCl" |]
            }
        ]


let selectsRulesTests =
    let logger = OrderLogging.noOp

    let provider () =
        RulesOf(RuleFixtures.adultsAndChildren ()) :> Resources.IResourceProvider

    let patient = RuleFixtures.patient

    let contextOf pat = pat |> OrderContext.create logger (provider ())

    // the indications the pick lists offer the patient after the rule lookup
    let indications pat =
        pat
        |> contextOf
        |> OrderContext.getRules logger (provider ())
        |> fst
        |> _.Filter.Indications
        |> Array.sort
        |> Array.toList

    // the prescription rules the lookup returns with the indication picked
    let rules pat indication =
        let ctx = pat |> contextOf

        { ctx with Filter = { ctx.Filter with Indication = Some indication } }
        |> OrderContext.getRules logger (provider ())
        |> snd
        |> Result.map Array.length

    testList
        "the rules are looked up for an adult, and for a child with a weight"
        [
            test "an adult without a weight gets the absolute rules, and no per kg or per m2 rule" {
                patient (Some 40N) false None None
                |> indications
                |> Expect.equal "absolute only" [ "koorts"; "volwassen koorts" ]

                rules (patient (Some 40N) false None None) "koorts"
                |> Expect.equal "the rule" (Ok 1)
            }

            test "an adult with a weight and no height gets the absolute and per kg rules, and no per m2 rule" {
                patient (Some 40N) false (Some 70N) None
                |> indications
                |> Expect.equal "absolute and per kg" [ "koorts"; "pijn"; "volwassen koorts"; "volwassen pijn" ]
            }

            test "an adult with a weight and a height gets the absolute, per kg and per m2 rules" {
                patient (Some 40N) false (Some 70N) (Some 175N)
                |> indications
                |> Expect.equal
                    "every rule for an adult"
                    [ "kanker pijn"; "koorts"; "pijn"; "volwassen koorts"; "volwassen pijn" ]
            }

            test "a child without a weight is offered no pick, gets no rules and is refused" {
                let child = patient (Some 10N) false None (Some 140N)

                child |> OrderContext.selectsRules |> Expect.isFalse "no rule lookup"
                (contextOf child).Filter.Indications |> Expect.isEmpty "no pick"
                rules child "koorts" |> Expect.equal "no rules" (Ok 0)

                let ctx = contextOf child

                { ctx with Filter = { ctx.Filter with Indication = Some "koorts" } }
                |> OrderContext.refusal (provider ())
                |> Expect.equal "none for the patient" Refusal.NoDoseRulesForPatient
            }

            test "a child with a weight and no height gets the absolute and per kg rules, and no per m2 rule" {
                let child = patient (Some 10N) false (Some 30N) None

                child
                |> indications
                |> Expect.equal "absolute and per kg" [ "kind koorts"; "koorts"; "pijn" ]

                rules child "pijn" |> Expect.equal "the per kg rule" (Ok 1)
            }

            test "an adult whose weight is cleared gets the absolute rules and the fever rule" {
                let ctx = patient (Some 40N) false (Some 70N) None |> contextOf
                let cleared = { ctx with PatientData = ctx.PatientData |> SamplePatients.withWeight None }

                let ctx, _ = cleared |> OrderContext.getRules logger (provider ())

                ctx.Filter.Indications
                |> Array.sort
                |> Expect.equal "absolute only" [| "koorts"; "volwassen koorts" |]

                let _, rules =
                    { ctx with Filter = { ctx.Filter with Indication = Some "koorts" } }
                    |> OrderContext.getRules logger (provider ())

                rules
                |> Result.map (Array.map _.DoseRule.Indication)
                |> Expect.equal "the fever rule" (Ok [| "koorts" |])
            }

            test "the empty patient gets no rules from the order context" {
                PatientData.unknown
                |> SamplePatients.withDepartment (Some "ICK")
                |> contextOf
                |> OrderContext.getRules logger (provider ())
                |> snd
                |> Expect.equal "no rules" (Ok [||])
            }

            test "a weight cleared after a per kg pick is refused with MeasurementMissing" {
                let picked =
                    patient (Some 40N) false (Some 70N) None
                    |> contextOf
                    |> fun ctx -> { ctx with Filter = { ctx.Filter with Indication = Some "pijn" } }

                { picked with PatientData = picked.PatientData |> SamplePatients.withWeight None }
                |> OrderContext.refusal (provider ())
                |> Expect.equal "the weight is missing" Refusal.MeasurementMissing
            }

            test "a marked patient of 17 without a weight gets the adult and all-age absolute rules" {
                patient (Some 17N) true None None
                |> indications
                |> Expect.equal "absolute adult and all-age" [ "koorts"; "volwassen koorts" ]
            }

            test "a marked patient of 17 with a weight gets the adult rules and no rules for children" {
                patient (Some 17N) true (Some 60N) None
                |> indications
                |> Expect.equal "adult and all-age" [ "koorts"; "pijn"; "volwassen koorts"; "volwassen pijn" ]
            }

            test "a patient marked as an adult without an age gets the adult and all-age rules" {
                patient None true None None
                |> indications
                |> Expect.equal "absolute adult and all-age" [ "koorts"; "volwassen koorts" ]
            }

            test "a patient of 17 not marked is a child, and needs a weight" {
                patient (Some 17N) false None None
                |> OrderContext.selectsRules
                |> Expect.isFalse "no rule lookup"

                patient (Some 17N) false (Some 60N) None
                |> indications
                |> Expect.equal "the child rules" [ "kind koorts"; "koorts"; "pijn" ]
            }
        ]


/// The access device a scenario is labelled with: that of the solution rule its order was made
/// from, paired by place with the medications of the rule.
let scenarioAccessTests =
    let solutionRule access : SolutionRule =
        {
            Id = HashId.empty
            DataId = RuleDataId.empty
            SourceText = ""
            GPKs = [||]
            HPKs = [||]
            ShelfLife = None
            StorageCondition = ""
            MinPh = None
            MaxPh = None
            SameLine = [||]
            NotSameLine = [||]
            Notes = ""
            PrepText = ""
            AdminText = ""
            Generic = "paracetamol"
            Form = None
            Route = "iv"
            Indication = None
            DoseType = NoDoseType
            PatientCategory = { PatientCategory.empty with Access = access }
            Dose = Informedica.GenCore.Lib.Ranges.MinMax.empty
            AdjustUnit = None
            Diluents = [||]
            SolutionLimit = SolutionRule.SolutionLimit.empty
            DilutionLimits = [||]
        }

    // a function, so that the rule lookup runs in the test and not when the file loads
    let rule accesses =
        let provider = RulesOf(RuleFixtures.rules [| RuleFixtures.row "ICK" |])

        EvaluateFixtures.child
        |> Api.getPrescriptionRules provider
        |> Result.defaultValue [||]
        |> Array.head
        |> fun pr -> { pr with SolutionRules = accesses |> Array.map solutionRule }

    testList
        "the access of a scenario"
        [
            test "a rule without solution rules gives a single any access" {
                rule [||]
                |> OrderScenario.accessOfRule
                |> Expect.equal "any access, once" [| AnyAccess |]
            }

            test "each solution rule gives its access device, in the order of the rules" {
                rule [| CVL; PVL; AnyAccess |]
                |> OrderScenario.accessOfRule
                |> Expect.equal "the devices of the rules" [| CVL; PVL; AnyAccess |]
            }

            for accesses in [ [||]; [| CVL |]; [| CVL; PVL; AnyAccess |] ] do
                test $"%i{accesses.Length} solution rules give as many devices as medications" {
                    let pr = rule accesses

                    pr
                    |> OrderScenario.accessOfRule
                    |> Array.length
                    |> Expect.equal
                        "one device per medication"
                        (pr |> Medication.fromRule OrderLogging.noOp |> Array.length)
                }

            for accesses in [ [||]; [| CVL; PVL |]; [| PVL; AnyAccess; CVL |] ] do
                test $"evaluated, the scenarios of %i{accesses.Length} solution rules hold the access of their rule" {
                    let expected =
                        if accesses |> Array.isEmpty then
                            [| AnyAccess |]
                        else
                            accesses

                    [| rule accesses |]
                    |> OrderContext.Helpers.evaluateRules (System.DateTime(2026, 1, 1)) OrderLogging.noOp
                    |> OrderContext.Helpers.processEvaluationResults (fun _ -> false) false
                    |> Array.map _.Access
                    |> Expect.equal "the access of each rule, in the order of the rules" expected
                }

            for accesses in [ [||]; [| CVL; PVL |] ] do
                test $"evaluated, the scenarios of %i{accesses.Length} solution rules hold the texts of their rule" {
                    let pr = rule accesses

                    let pr =
                        { pr with
                            SolutionRules =
                                pr.SolutionRules
                                |> Array.mapi (fun i sr ->
                                    { sr with
                                        PrepText = $"bereiding %i{i}"
                                        StorageCondition = $"bewaring %i{i}"
                                    }
                                )
                        }

                    let expected =
                        if accesses |> Array.isEmpty then
                            [| ("", "") |]
                        else
                            [| ("bereiding 0", "bewaring 0"); ("bereiding 1", "bewaring 1") |]

                    [| pr |]
                    |> OrderContext.Helpers.evaluateRules (System.DateTime(2026, 1, 1)) OrderLogging.noOp
                    |> OrderContext.Helpers.processEvaluationResults (fun _ -> false) false
                    |> Array.map (fun sc -> sc.PreparationText, sc.StorageCondition)
                    |> Expect.equal "the preparation text and the storage condition of each rule" expected
                }
        ]


/// An evaluation that finds no dose rule answers a refusal with the context as sent; the
/// message-list evaluate still answers the message.
let refusalTests =
    let start = System.DateTime(2026, 9, 28)
    let evaluateOutcome cmd =
        cmd |> OrderContext.evaluateOutcome start OrderLogging.noOp (NoRules())
    let evaluate cmd = cmd |> OrderContext.evaluate start OrderLogging.noOp (NoRules())

    testList
        "a refused evaluation"
        [
            testList
                "the picks"
                [
                    test "the field's own choice is the pick, over no patient" {
                        let picks = EvaluateFixtures.pcmContext |> OrderContext.filterPicks

                        picks.Generic |> Expect.equal "chosen" (Some "Paracetamol")
                        picks.Indication |> Expect.equal "chosen" (Some "koorts")
                        picks.PatientData |> Expect.equal "no patient" PatientData.unknown
                    }

                    test "one option offered is the pick, more are none" {
                        let fresh = { EvaluateFixtures.pcmContext with Filter = EvaluateFixtures.fresh }
                        (OrderContext.filterPicks fresh).Route |> Expect.isNone "two routes, no pick"

                        let one = { fresh with Filter = { fresh.Filter with Routes = [| "or" |] } }

                        (OrderContext.filterPicks one).Route |> Expect.equal "the one route" (Some "or")
                    }

                    test "a list of one without its choice leaves a choice open; chosen, or two, it does not" {
                        let fresh = { EvaluateFixtures.pcmContext with Filter = EvaluateFixtures.fresh }
                        fresh |> OrderContext.choicesOpen |> Expect.isFalse "two options in every list"

                        let one = { fresh with Filter = { fresh.Filter with Generics = [| "paracetamol" |] } }
                        one |> OrderContext.choicesOpen |> Expect.isTrue "one generic, none chosen"

                        { one with Filter = { one.Filter with Generic = Some "paracetamol" } }
                        |> OrderContext.choicesOpen
                        |> Expect.isFalse "the one generic chosen"

                        { fresh with Filter = { fresh.Filter with DoseTypes = [| EvaluateFixtures.disc |] } }
                        |> OrderContext.choicesOpen
                        |> Expect.isTrue "one dose type, none chosen"
                    }

                    test "withFilterPicks makes a list of one the choice and leaves a longer list open" {
                        let fresh = { EvaluateFixtures.pcmContext with Filter = EvaluateFixtures.fresh }
                        let one = { fresh with Filter = { fresh.Filter with Generics = [| "paracetamol" |] } }

                        let ctx = one |> OrderContext.withFilterPicks

                        (ctx.Filter.Generic, ctx.Filter.Route)
                        |> Expect.equal "the one generic, no route of two" (Some "paracetamol", None)

                        ctx |> OrderContext.choicesOpen |> Expect.isFalse "no choice left open"
                    }

                    test "withFilterPicks keeps a choice that is made" {
                        EvaluateFixtures.pcmContext
                        |> OrderContext.withFilterPicks
                        |> _.Filter.Generic
                        |> Expect.equal "kept" (Some "Paracetamol")
                    }
                ]

            testList
                "the refusal"
                [
                    test "the four cases, read from the two rule sets and the missing measurement" {
                        OrderContext.refusalOf [||] [||] false
                        |> Expect.equal "none at all" Refusal.NoDoseRules

                        OrderContext.refusalOf [| 1 |] [||] false
                        |> Expect.equal "none for the patient" Refusal.NoDoseRulesForPatient

                        OrderContext.refusalOf [| 1 |] [| 1 |] true
                        |> Expect.equal "every rule needs a measurement" Refusal.MeasurementMissing

                        OrderContext.refusalOf [| 1 |] [| 1 |] false
                        |> Expect.equal "rules for the patient, dropped for their products" Refusal.NoProducts
                    }

                    testList
                        "for want of a diluent"
                        [
                            let ctx = EvaluateFixtures.pcmContext
                            let undiluted = Scenarios.amfoUndiluted

                            let answer meds scenarios = scenarios |> OrderContext.withScenarios ctx (fun () -> meds)

                            let isNoDiluent =
                                function
                                | Refused(_, Refusal.NoDiluent) -> true
                                | _ -> false

                            test "no scenario and every medication lacking its diluent is refused, picks kept" {
                                match [||] |> answer [| undiluted |] with
                                | Refused(refused, Refusal.NoDiluent) ->
                                    refused.Filter |> Expect.equal "the narrowed picks" ctx.Filter
                                    refused.Scenarios |> Expect.isEmpty "no scenario"
                                | other -> failtest $"not refused: %A{other}"
                            }

                            test "no scenario and a medication with its diluent is not refused" {
                                [||]
                                |> answer [| undiluted; Scenarios.amfo |]
                                |> isNoDiluent
                                |> Expect.isFalse "it failed for another reason"
                            }

                            test "a scenario left is not refused, and the medications are not read" {
                                ctx.Scenarios |> Expect.isNonEmpty "the fixture holds a scenario"

                                ctx.Scenarios
                                |> OrderContext.withScenarios ctx (fun () -> failtest "the medications are read")
                                |> isNoDiluent
                                |> Expect.isFalse "the scenario is answered"
                            }

                            testList
                                "through the rule lookup"
                                [
                                    let provider = UndilutedVancomycin() :> Resources.IResourceProvider
                                    let start = System.DateTime(2026, 9, 28, 0, 0, 0, System.DateTimeKind.Utc)

                                    let picked =
                                        RuleFixtures.patient (Some 40N) false (Some 70N) None
                                        |> OrderContext.create OrderLogging.noOp provider
                                        |> fun ctx ->
                                            { ctx with
                                                Filter =
                                                    { ctx.Filter with
                                                        Indication = Some "infectie"
                                                        Generic = Some "vancomycine"
                                                    }
                                            }

                                    test "the rules with no diluent answer the refusal, the picks named" {
                                        match picked |> OrderContext.getScenarios start OrderLogging.noOp provider with
                                        | Ok(Refused(refused, Refusal.NoDiluent)) ->
                                            refused.Filter.Generic |> Expect.equal "the generic" (Some "vancomycine")

                                            refused.Filter.Route
                                            |> Expect.equal "the route the lookup narrowed" (Some "INTRAVENEUS")
                                        | other -> failtest $"not refused: %A{other}"
                                    }

                                    test "the message-list evaluate answers the context with no scenario" {
                                        match
                                            OrderContext.UpdateOrderContext picked
                                            |> OrderContext.evaluate start OrderLogging.noOp provider
                                        with
                                        | Ok cmd ->
                                            (OrderContext.Command.get cmd).Scenarios
                                            |> Expect.isEmpty "no scenario, and no error"
                                        | Error msgs -> failtest $"an error: %A{msgs}"
                                    }
                                ]
                        ]

                    test "a measurement is missing only when every prescription rule needs one the patient lacks" {
                        let provider = RulesOf(RuleFixtures.feverAndPain ()) :> Resources.IResourceProvider

                        let noWeight =
                            PatientData.unknown
                            |> SamplePatients.withAge [ Patient.AgeParts.Days(40 * 365) ]
                            |> SamplePatients.withDepartment (Some "ICK")

                        // the fever rule needs no measurement, the pain rule a weight
                        let rulesFor indication =
                            { Filter.doseFilter with
                                Indication = Some indication
                                PatientData = noWeight
                            }
                            |> Api.filterPrescriptionRules provider
                            |> Result.defaultValue [||]

                        let fever, pain = rulesFor "koorts", rulesFor "pijn"

                        [
                            pain |> OrderContext.measurementMissing noWeight
                            Array.append fever pain |> OrderContext.measurementMissing noWeight
                            fever |> OrderContext.measurementMissing noWeight
                            [||] |> OrderContext.measurementMissing noWeight
                        ]
                        |> Expect.equal "only the pain rule alone" [ true; false; false; false ]
                    }

                    test "no rules for the picks is the first case" {

                        EvaluateFixtures.pcmContext
                        |> OrderContext.refusal (NoRules())
                        |> Expect.equal "none from the provider" Refusal.NoDoseRules
                    }

                    test "the picks are asked in the patient's department: its ward's rule makes it the second case" {
                        let neo = RuleFixtures.row "NEO"
                        // a rule for NEO the patient does not fit: for up to 10 kg only
                        let rules =
                            RuleFixtures.rules [| { neo with Patient = { neo.Patient with MaxWeight = Some 10N } } |]

                        rules |> Expect.isNonEmpty "the fixture builds a rule"

                        { EvaluateFixtures.pcmContext with
                            PatientData = EvaluateFixtures.child |> SamplePatients.withDepartment (Some "NEO")
                            Filter =
                                { EvaluateFixtures.fresh with
                                    Generic = Some "paracetamol"
                                    Indication = Some "koorts"
                                }
                        }
                        |> OrderContext.refusal (RulesOf rules)
                        |> Expect.equal "a rule for the picks, none for the patient" Refusal.NoDoseRulesForPatient
                    }

                    test "a pick without rules is refused with the context as sent" {
                        let sent = EvaluateFixtures.pcmContext

                        match sent |> OrderContext.UpdateOrderContext |> evaluateOutcome with
                        | Ok(Refused(OrderContext.UpdateOrderContext ctx, Refusal.NoDoseRules)) ->
                            ctx.Filter.Generic |> Expect.equal "the pick kept" sent.Filter.Generic
                            ctx.Scenarios |> Expect.equal "the scenarios as sent" sent.Scenarios
                        | other -> failtest $"expected a refusal without rules, got %A{other}"
                    }

                    test "a form alone is a pick, refused without rules" {
                        let formOnly =
                            { EvaluateFixtures.pcmContext with
                                Filter = { EvaluateFixtures.fresh with Form = Some "tablet" }
                            }

                        match formOnly |> OrderContext.UpdateOrderContext |> evaluateOutcome with
                        | Ok(Refused(_, Refusal.NoDoseRules)) -> ()
                        | other -> failtest $"expected a refusal without rules, got %A{other}"
                    }

                    test "no pick at all is evaluated, not refused" {
                        let fresh = { EvaluateFixtures.pcmContext with Filter = EvaluateFixtures.fresh }

                        match fresh |> OrderContext.UpdateOrderContext |> evaluateOutcome with
                        | Ok(Evaluated(OrderContext.UpdateOrderContext _)) -> ()
                        | other -> failtest $"expected an evaluation, got %A{other}"
                    }

                    test "a scenario command is evaluated" {
                        match
                            EvaluateFixtures.pcmContext
                            |> OrderContext.SelectOrderScenario
                            |> evaluateOutcome
                        with
                        | Ok(Evaluated(OrderContext.SelectOrderScenario _)) -> ()
                        | other -> failtest $"expected an evaluation, got %A{other}"
                    }

                    test "evaluate answers the refusal of the rules" {
                        EvaluateFixtures.pcmContext
                        |> OrderContext.UpdateOrderContext
                        |> evaluate
                        |> Expect.equal "the refusal" (Error(EvaluationFailure.Refused Refusal.NoDoseRules))
                    }
                ]

            testList
                "the plan context as an outcome"
                [
                    let planContext = PlanContext.create "c-1" OrderCategory.Medication EvaluateFixtures.pcmContext

                    let evaluateOutcome cmd pc =
                        pc
                        |> PlanContext.evaluateOutcome start OrderLogging.noOp (NoRules()) (fun () -> [||]) [||] cmd

                    test "a pick the rules no longer offer is gone from the reconciled filter" {
                        let held = EvaluateFixtures.pcmContext.Filter
                        let reconciled =
                            EvaluateFixtures.pcmContext
                            |> OrderContext.reconcile OrderLogging.noOp (NoRules())

                        reconciled.Filter.Generic |> Expect.isNone "dropped by the reconciliation"
                        Filter.dropped held reconciled.Filter |> Expect.isTrue "the generic gone"
                        Filter.dropped held held |> Expect.isFalse "kept"
                        Filter.dropped reconciled.Filter held
                        |> Expect.isFalse "nothing chosen, nothing gone"
                    }

                    test "a dropped pick is refused with the plan context as sent, id and category kept" {
                        match planContext |> evaluateOutcome OrderContext.UpdateOrderContext with
                        | Ok(Refused(pc, Refusal.NoDoseRules)) ->
                            pc.Id |> Expect.equal "the id" "c-1"
                            pc.Category |> Expect.equal "the category" OrderCategory.Medication

                            pc.Context.Filter.Generic
                            |> Expect.equal "the pick kept" EvaluateFixtures.pcmContext.Filter.Generic
                        | other -> failtest $"expected a refusal without rules, got %A{other}"
                    }

                    test "no pick is evaluated, and so is a scenario command over a dropped pick" {
                        let fresh =
                            { planContext with
                                Context = { EvaluateFixtures.pcmContext with Filter = EvaluateFixtures.fresh }
                            }

                        match fresh |> evaluateOutcome OrderContext.UpdateOrderContext with
                        | Ok(Evaluated pc) -> pc.Id |> Expect.equal "the id" "c-1"
                        | other -> failtest $"expected an evaluation, got %A{other}"

                        match planContext |> evaluateOutcome OrderContext.SelectOrderScenario with
                        | Ok(Evaluated _) -> ()
                        | other -> failtest $"expected an evaluation, got %A{other}"
                    }
                ]
        ]


/// Rules for a child of the department ICK, every age: paracetamol rectally for a fever, with a
/// start and a maintenance dose, and for pain with a maintenance dose; ibuprofen rectally for a
/// headache, once without a text. Paracetamol with a dose type without text picks a dose type no
/// paracetamol rule has, while the rule of another medication has it.
module RefusedFixtures =

    let rowOf generic indication doseText =
        let r = RuleFixtures.row "ICK"

        { r with
            Generic = { r.Generic with Name = generic }
            Indication = indication
            ScheduleData =
                { r.ScheduleData with
                    DoseText = doseText
                    DoseLimitData =
                        { r.ScheduleData.DoseLimitData with
                            Component = generic
                            Substance = generic
                        }
                }
        }

    let provider () =
        let product g = Product.create g "zetpil" "RECTAAL" [| g |]

        DoseRuleLoader.fromData
            RuleFixtures.routeMapping
            [||]
            [| product "paracetamol"; product "ibuprofen" |]
            [||]
            [|
                rowOf "paracetamol" "koorts" "start"
                rowOf "paracetamol" "koorts" "onderhoud"
                rowOf "paracetamol" "pijn" "onderhoud"
                rowOf "ibuprofen" "hoofdpijn" ""
            |]
        |> fst
        |> RulesOf
        :> Resources.IResourceProvider

    let child = RuleFixtures.patient (Some 5N) false (Some 20N) None

    let fresh provider = child |> OrderContext.create OrderLogging.noOp provider

    /// The context with the picks, as a seed from a medication list sends it.
    let picked provider generic route doseType =
        let fresh = fresh provider

        { fresh with
            Filter =
                { fresh.Filter with
                    Generic = generic
                    Route = route
                    DoseType = doseType
                }
        }

    /// The context of the refusal an update of the context answers.
    let refused provider ctx =
        match
            ctx
            |> PlanContext.create "ctx" OrderCategory.Medication
            |> PlanContext.evaluateOutcome
                Scenarios.testStart
                OrderLogging.noOp
                provider
                (fun () -> [||])
                [||]
                OrderContext.UpdateOrderContext
        with
        | Ok(Refused(pc, _)) -> pc.Context
        | other -> failtest $"expected a refusal, got %A{other}"

    let once = Informedica.GenForm.Lib.Types.Once
    let noText = once ""
    let start = once "start"
    let maintenance = once "onderhoud"


/// A refused order context offers in each list what the other picks allow, so that the user can
/// change a pick that does not fit, and no list offers an option of another medication.
let listsOfOtherPicksTests =
    testList
        "a refused order context offers the lists of the other picks"
        [
            test "the fixture: every indication of the patient is offered before any pick" {
                let fresh = RefusedFixtures.fresh (RefusedFixtures.provider ())

                fresh.Filter.Indications
                |> Array.sort
                |> Expect.equal "three indications" [| "hoofdpijn"; "koorts"; "pijn" |]

                fresh.Filter.DoseTypes
                |> Array.contains RefusedFixtures.noText
                |> Expect.isTrue "a dose type without text, from the ibuprofen rule"
            }

            test "a dose type that fits no rule of the medication: the dose type list offers the medication's" {
                let provider = RefusedFixtures.provider ()

                let refused =
                    RefusedFixtures.picked provider (Some "paracetamol") (Some "RECTAAL") (Some RefusedFixtures.noText)
                    |> RefusedFixtures.refused provider

                refused.Filter.DoseTypes
                |> Array.sort
                |> Expect.equal "the paracetamol dose types" [| RefusedFixtures.maintenance; RefusedFixtures.start |]

                refused.Filter.Indications
                |> Expect.isEmpty "no indication fits paracetamol with a dose type without text"

                refused.Filter.Generics
                |> Expect.equal "the medication with that dose type" [| "ibuprofen" |]

                (refused.Filter.Generic, refused.Filter.Route, refused.Filter.DoseType)
                |> Expect.equal "the picks as sent" (Some "paracetamol", Some "RECTAAL", Some RefusedFixtures.noText)
            }

            test "a pick the patient's rules no longer offer: the refusal also offers the lists of the other picks" {
                let provider = RefusedFixtures.provider ()
                let eenmalig = RefusedFixtures.once "eenmalig"

                let refused =
                    RefusedFixtures.picked provider (Some "paracetamol") (Some "RECTAAL") (Some eenmalig)
                    |> RefusedFixtures.refused provider

                refused.Filter.DoseTypes
                |> Array.sort
                |> Expect.equal "the paracetamol dose types" [| RefusedFixtures.maintenance; RefusedFixtures.start |]

                refused.Filter.DoseType |> Expect.equal "the pick as sent" (Some eenmalig)
            }

            test "each list holds what the other picks allow, its own pick left out" {
                let provider = RefusedFixtures.provider ()
                let fresh = RefusedFixtures.fresh provider

                let ctx =
                    { fresh with
                        Filter =
                            { fresh.Filter with
                                Indication = Some "koorts"
                                Generic = Some "paracetamol"
                            }
                    }
                    |> OrderContext.withListsOfOtherPicks OrderLogging.noOp provider

                ctx.Filter.Indications
                |> Array.sort
                |> Expect.equal "the paracetamol indications" [| "koorts"; "pijn" |]

                ctx.Filter.Generics |> Expect.equal "the fever medication" [| "paracetamol" |]

                ctx.Filter.DoseTypes
                |> Array.sort
                |> Expect.equal "paracetamol for a fever" [| RefusedFixtures.maintenance; RefusedFixtures.start |]
            }

            test "a child without a weight keeps the lists, since no rule is looked up" {
                let provider = RefusedFixtures.provider ()
                let fresh = RefusedFixtures.fresh provider
                let noWeight = { fresh with PatientData = RuleFixtures.patient (Some 5N) false None None }

                noWeight
                |> OrderContext.withListsOfOtherPicks OrderLogging.noOp provider
                |> _.Filter
                |> Expect.equal "the filter as it was" noWeight.Filter
            }
        ]


/// The argumentation on the order context: kept through the Dto and through an evaluation,
/// none where a row from before the field holds nothing.
let argumentationTests =
    let text = "Sepsis, hogere dosis in overleg met de apotheek"

    let argued = { EvaluateFixtures.pcmContext with Argumentation = Some text }

    let roundTrip (ctx: OrderContext) =
        ctx |> OrderContext.Dto.toDto |> OrderContext.Dto.fromDto SamplePatients.readAt

    testList
        "the argumentation"
        [
            test "to the Dto and back keeps the text, and keeps none" {
                match roundTrip argued with
                | Ok ctx -> ctx.Argumentation |> Expect.equal "the text" (Some text)
                | Error e -> failtest $"the round trip failed: %A{e}"

                match roundTrip EvaluateFixtures.pcmContext with
                | Ok ctx -> ctx.Argumentation |> Expect.isNone "none stays none"
                | Error e -> failtest $"the round trip failed: %A{e}"
            }

            test "to the Dto and back keeps every component apart from none" {
                for sel in
                    [
                        ComponentSelection.AllComponents
                        ComponentSelection.Selected []
                        ComponentSelection.Selected [ "paracetamol" ]
                    ] do
                    let ctx =
                        { EvaluateFixtures.pcmContext with
                            Filter = { EvaluateFixtures.pcmContext.Filter with SelectedComponents = sel }
                        }

                    match roundTrip ctx with
                    | Ok ctx -> ctx.Filter.SelectedComponents |> Expect.equal $"%A{sel}" sel
                    | Error e -> failtest $"the round trip failed: %A{e}"
            }

            test "the JSON a version 1 row holds, without the field, reads as none" {
                // the canonical form as the release before the field wrote it: the field cut out
                let json =
                    (EvaluateFixtures.pcmContext |> OrderContext.Dto.toDto |> Canonical.serialize)
                        .Replace(",\"Argumentation\":null", "")

                json.Contains "Argumentation" |> Expect.isFalse "no such field in the row"

                match
                    json
                    |> Canonical.deserialize<OrderContext.Dto.Dto>
                    |> OrderContext.Dto.fromDto SamplePatients.readAt
                with
                | Ok ctx -> ctx |> Expect.equal "the context, the field none" EvaluateFixtures.pcmContext
                | Error e -> failtest $"a version 1 context does not parse: %A{e}"
            }

            test "the new Dto's canonical JSON carries the field, null or the text" {
                let none = EvaluateFixtures.pcmContext |> OrderContext.Dto.toDto |> Canonical.serialize
                let some = argued |> OrderContext.Dto.toDto |> Canonical.serialize

                none.Contains "\"Argumentation\":null"
                |> Expect.isTrue "none is written as null"
                some.Contains $"\"Argumentation\":\"{text}\""
                |> Expect.isTrue "the text is written"
            }
        ]


module LinkFixtures =

    open Fixtures


    // a patient the Dto reads: the patient of the plan and of every context
    let child = EvaluateFixtures.child


    let ofOrder orderId = { context [| scenario orderId |] with PatientData = child }


    // a context of two orders, not narrowed to one
    let twoOrders = { ofOrder "o-1" with Scenarios = [| scenario "o-1"; scenario "o-2" |] }


    let medication id orderId = PlanContext.create id OrderCategory.Medication (ofOrder orderId)


    let nutrition id category orderId =
        PlanContext.create id (OrderCategory.Nutrition category) (ofOrder orderId)


    let linked mainId (pc: PlanContext) = { pc with LinkedTo = Some mainId }


    let plan contexts = OrderPlan.create child contexts


    let ids (p: OrderPlan) = p.Contexts |> Array.map _.Id


    let feeding id = nutrition id NutritionCategory.EnteralFeeding $"o-%s{id}"


    let supplement id = nutrition id NutritionCategory.EnteralSupplement $"o-%s{id}"


open LinkFixtures


/// The link of an order to its main order: the check of its shape, the add, the removal and the Dto.
let linkTests =
    testList
        "Links"
        [
            testList
                "the link check"
                [
                    let p =
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-l" "o-l" |> linked "c-m"
                                feeding "c-f"
                            |]

                    test "an order that is not linked holds" {
                        medication "c-x" "o-x"
                        |> OrderPlan.linkError p
                        |> Expect.isNone "no link, no refusal"
                    }

                    test "a link to an order of the plan that is not linked holds" {
                        medication "c-x" "o-x"
                        |> linked "c-m"
                        |> OrderPlan.linkError p
                        |> Expect.isNone "a main order"
                    }

                    test "a link to an order not in the plan is refused" {
                        medication "c-x" "o-x"
                        |> linked "c-gone"
                        |> OrderPlan.linkError p
                        |> Expect.equal "no main order" (Some(LinkError.NoSuchMainOrder "c-gone"))
                    }

                    test "a link to a linked order is refused: one level" {
                        medication "c-x" "o-x"
                        |> linked "c-l"
                        |> OrderPlan.linkError p
                        |> Expect.equal "the main order is linked" (Some(LinkError.MainOrderLinked "c-l"))
                    }

                    test "a context linked to itself is refused" {
                        let self = medication "c-s" "o-s" |> linked "c-s"

                        self
                        |> OrderPlan.linkError (plan [| self |])
                        |> Expect.equal "linked to itself" (Some(LinkError.MainOrderLinked "c-s"))
                    }

                    test "the category is not checked: that is for the link rules" {
                        supplement "c-x"
                        |> linked "c-f"
                        |> OrderPlan.linkError p
                        |> Expect.isNone "under a feeding"

                        supplement "c-x"
                        |> linked "c-m"
                        |> OrderPlan.linkError p
                        |> Expect.isNone "under a medication"
                    }

                    test "a supplement without a main order still holds, until every supplement is linked" {
                        supplement "c-x" |> OrderPlan.linkError p |> Expect.isNone "no link"
                    }
                ]

            testList
                "the add"
                [
                    let newId () = "c-new"

                    test "keeps the category and the link of the context" {
                        let p =
                            plan [| feeding "c-f" |]
                            |> OrderPlan.addOrderContext newId (supplement "" |> linked "c-f")
                            |> Result.defaultWith (fun e -> failtest $"%A{e}")

                        let added = p.Contexts[1]
                        added.Id |> Expect.equal "the minted id" "c-new"

                        added.Category
                        |> Expect.equal "a supplement" (OrderCategory.Nutrition NutritionCategory.EnteralSupplement)

                        added.LinkedTo |> Expect.equal "under the feeding" (Some "c-f")
                    }

                    test "a medication context stays a medication, not linked" {
                        let p =
                            plan [||]
                            |> OrderPlan.addOrderContext newId (medication "" "o-p")
                            |> Result.defaultWith (fun e -> failtest $"%A{e}")

                        p.Contexts[0].Category |> Expect.equal "a medication" OrderCategory.Medication
                        p.Contexts[0].LinkedTo |> Expect.isNone "not linked"
                    }

                    test "the same order twice and a context not narrowed are refused" {
                        plan [| medication "c-m" "o-p" |]
                        |> OrderPlan.addOrderContext newId (medication "" "o-p")
                        |> Expect.equal "the same order twice" (Error(OrderPlanError.OrderHeld "o-p"))

                        let wide = { medication "" "o-p" with Context = twoOrders }

                        plan [||]
                        |> OrderPlan.addOrderContext newId wide
                        |> Expect.equal "not narrowed" (Error(OrderPlanError.NotNarrowed 2))
                    }
                ]

            testList
                "the removal"
                [
                    test "a main order takes the orders linked to it" {
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-a" "o-a" |> linked "c-m"
                                medication "c-b" "o-b" |> linked "c-m"
                                medication "c-x" "o-x"
                            |]
                        |> OrderPlan.removeOrderContext "c-m"
                        |> ids
                        |> Expect.equal "the other order stays" [| "c-x" |]
                    }

                    test "a linked order goes alone" {
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-a" "o-a" |> linked "c-m"
                                medication "c-b" "o-b" |> linked "c-m"
                            |]
                        |> OrderPlan.removeOrderContext "c-a"
                        |> ids
                        |> Expect.equal "the main order and the other linked order stay" [| "c-m"; "c-b" |]
                    }

                    test "a feeding takes its linked supplements, not those of another feeding" {
                        plan
                            [|
                                feeding "c-f1"
                                feeding "c-f2"
                                supplement "c-s1" |> linked "c-f1"
                                supplement "c-s2" |> linked "c-f2"
                            |]
                        |> OrderPlan.removeOrderContext "c-f1"
                        |> ids
                        |> Expect.equal "the other feeding and its supplement stay" [| "c-f2"; "c-s2" |]
                    }

                    test "a feeding leaves a supplement without a link, as from a plan signed before the links" {
                        plan
                            [|
                                medication "c-d" "o-d"
                                feeding "c-f"
                                supplement "c-s"
                                nutrition "c-t" NutritionCategory.TPN "o-t"
                            |]
                        |> OrderPlan.removeOrderContext "c-f"
                        |> ids
                        |> Expect.equal "the medication, the supplement and the tpn stay" [| "c-d"; "c-s"; "c-t" |]
                    }

                    test "a medication without a linked feeding leaves the supplements alone" {
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-a" "o-a" |> linked "c-m"
                                feeding "c-f"
                                supplement "c-s"
                            |]
                        |> OrderPlan.removeOrderContext "c-m"
                        |> ids
                        |> Expect.equal "the feeding and its supplement stay" [| "c-f"; "c-s" |]
                    }

                    test "the orders gone leave the filter" {
                        { plan
                              [|
                                  medication "c-m" "o-m"
                                  medication "c-a" "o-a" |> linked "c-m"
                                  medication "c-x" "o-x"
                              |] with
                            Filtered = [| "c-m"; "c-a"; "c-x" |]
                        }
                        |> OrderPlan.removeOrderContext "c-m"
                        |> _.Filtered
                        |> Expect.equal "the other order alone" [| "c-x" |]
                    }

                    test "removing several: each takes the orders linked to it" {
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-a" "o-a" |> linked "c-m"
                                medication "c-x" "o-x"
                                medication "c-y" "o-y"
                            |]
                        |> OrderPlan.removeOrderContexts [| "c-m"; "c-x" |]
                        |> ids
                        |> Expect.equal "the last order" [| "c-y" |]
                    }
                ]

            testList
                "the Dto"
                [
                    let p =
                        plan
                            [|
                                medication "c-m" "o-m"
                                medication "c-a" "o-a" |> linked "c-m"
                                feeding "c-f"
                                supplement "c-s" |> linked "c-f"
                            |]

                    test "the round trip keeps every link and every none" {
                        p
                        |> OrderPlan.Dto.toDto
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map (_.Contexts >> Array.map (fun c -> c.Id, c.LinkedTo))
                        |> Expect.equal
                            "the links"
                            (Ok [| "c-m", None; "c-a", Some "c-m"; "c-f", None; "c-s", Some "c-f" |])
                    }

                    test "the round trip keeps the totals of a context" {
                        let withTotals =
                            { medication "c-m" "o-m" with
                                Totals =
                                    [
                                        {
                                            Item = TotalItem.Volume
                                            Label = "volume"
                                            Unit = "mL/kg/dag"
                                            Norm = Totals.noNorm
                                            Value = Warning "5 ml"
                                            NormText = Valid ""
                                            State = TotalState.AboveNorm
                                            Source = NormSource.Standard
                                        }
                                    ]
                            }

                        plan [| withTotals |]
                        |> OrderPlan.Dto.toDto
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map (fun p -> p.Contexts[0].Totals |> totalOf TotalItem.Volume)
                        |> Expect.equal
                            "the volume with its severity"
                            (Ok(
                                Some
                                    {
                                        Item = TotalItem.Volume
                                        Label = "volume"
                                        Unit = "mL/kg/dag"
                                        Norm = Totals.noNorm
                                        Value = Warning "5 ml"
                                        NormText = Valid ""
                                        State = TotalState.AboveNorm
                                        Source = NormSource.Standard
                                    }
                            ))
                    }

                    test "the round trip keeps the norms of the plan" {
                        let norms: TotalNorm[] =
                            [|
                                {
                                    Name = "volume"
                                    Min = Some 60N
                                    Max = Some 80N
                                }
                            |]

                        { p with Norms = norms }
                        |> OrderPlan.Dto.toDto
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map _.Norms
                        |> Expect.equal "the norms" (Ok norms)
                    }

                    test "null norms in a plan Dto read as none" {
                        { (p |> OrderPlan.Dto.toDto) with Norms = null }
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map _.Norms
                        |> Expect.equal "no norms" (Ok [||])
                    }

                    test "the canonical JSON carries the link, null when there is none, and the totals" {
                        let json = p |> OrderPlan.Dto.toDto |> Canonical.serialize
                        json |> Expect.stringContains "a link" "\"LinkedTo\":\"c-m\""
                        json |> Expect.stringContains "no link" "\"LinkedTo\":null"
                        json.Contains "\"Intake\"" |> Expect.isFalse "no intake"

                        json
                        |> Canonical.deserialize<OrderPlan.Dto.Dto>
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map (_.Contexts >> Array.map _.LinkedTo)
                        |> Expect.equal "read back" (Ok [| None; Some "c-m"; None; Some "c-f" |])
                    }

                    test "a plan with broken links is refused with every one of them" {
                        { p with
                            Contexts =
                                Array.append
                                    p.Contexts
                                    [|
                                        medication "c-x" "o-x" |> linked "c-gone"
                                        medication "c-y" "o-y" |> linked "c-a"
                                    |]
                        }
                        |> OrderPlan.Dto.toDto
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Expect.equal
                            "each broken link"
                            (Error
                                [
                                    DtoError.BrokenLink("c-x", LinkError.NoSuchMainOrder "c-gone")
                                    DtoError.BrokenLink("c-y", LinkError.MainOrderLinked "c-a")
                                ])
                    }

                    test "a link checked over the whole plan: a linked order before its main order holds" {
                        plan [| medication "c-a" "o-a" |> linked "c-m"; medication "c-m" "o-m" |]
                        |> OrderPlan.Dto.toDto
                        |> OrderPlan.Dto.fromDto SamplePatients.readAt
                        |> Result.map ids
                        |> Expect.equal "read" (Ok [| "c-a"; "c-m" |])
                    }
                ]
        ]


/// The link rules from the LinkRules sheet over the order contexts and the links of a plan.
module LinkRuleFixtures =

    let row: LinkRuleData =
        {
            LinkRuleData.Generic = "Fantomalt pdr"
            LinkRuleData.Route = ""
            LinkRuleData.Indication = "Enterale toevoeging"
            LinkRuleData.DoseType = "discontinuous"
            LinkRuleData.DoseText = ""
            LinkRuleData.MainGeneric = ""
            LinkRuleData.MainRoute = ""
            LinkRuleData.MainIndication = "Enterale voeding"
            LinkRuleData.MainDoseType = "discontinuous"
            LinkRuleData.MainDoseText = ""
            LinkRuleData.Required = "yes"
        }


    let ataluren: LinkRuleData =
        {
            LinkRuleData.Generic = "ataluren"
            LinkRuleData.Route = "ORAAL"
            LinkRuleData.Indication = "Duchenne"
            LinkRuleData.DoseType = "discontinuous"
            LinkRuleData.DoseText = "avond"
            LinkRuleData.MainGeneric = "ataluren"
            LinkRuleData.MainRoute = "ORAAL"
            LinkRuleData.MainIndication = "Duchenne"
            LinkRuleData.MainDoseType = "discontinuous"
            LinkRuleData.MainDoseText = "ochtend middag"
            LinkRuleData.Required = "yes"
        }


    let rulesOf rows =
        rows |> LinkRule.ofRows |> Result.defaultWith (fun e -> failtest $"%A{e}")


    let rules = rulesOf [| row; ataluren |]


    let routes: RouteMapping[] =
        [|
            {
                Long = "ORAAL"
                Short = "or"
            }
        |]


    // DoseType.Discontinuous is written qualified: GenORDER's own Discontinuous case shadows GenFORM's

    /// An order context narrowed to one order with the picks, its order made from a dose rule with the
    /// same generic label, indication, route and dose type.
    let narrowed ind gen rte dt =
        let sc =
            { Fixtures.scenario "o-1" with
                Name = gen
                Indication = ind
                Route = rte
                DoseType = dt
            }

        let ctx = Fixtures.context [| sc |]

        { ctx with
            Filter =
                { ctx.Filter with
                    Indication = Some ind
                    Generic = Some gen
                    Route = Some rte
                    DoseType = Some dt
                }
        }


    let feeding = narrowed "Enterale voeding" "Nutrini (Nutricia)" "ORAAL" (DoseType.Discontinuous "")
    let fantomalt = narrowed "Enterale toevoeging" "Fantomalt pdr" "ORAAL" (DoseType.Discontinuous "")
    let morning = narrowed "Duchenne" "ataluren" "ORAAL" (DoseType.Discontinuous "ochtend middag")
    let evening = narrowed "Duchenne" "ataluren" "ORAAL" (DoseType.Discontinuous "avond")
    let paracetamol = narrowed "Pijn" "paracetamol" "ORAAL" (DoseType.Discontinuous "")


    /// The hydrocortison taper of week 0 at the dose type, as "poeder voor injectievloeistof" with
    /// INTRAMUSCULAIR and INTRAVENEUS offered: a scenario for each route, the route not chosen.
    let taper doseType =
        let scenario no route =
            { Fixtures.scenario $"o-%i{no}" with
                No = no
                Name = "hydrocortison"
                Indication = "Afbouwschema week 0"
                Form = "poeder voor injectievloeistof"
                Route = route
                DoseType = doseType
            }

        let ctx = Fixtures.context [| scenario 1 "INTRAMUSCULAIR"; scenario 2 "INTRAVENEUS" |]

        { ctx with
            Filter =
                { ctx.Filter with
                    Indication = Some "Afbouwschema week 0"
                    Generic = Some "hydrocortison"
                    Route = None
                    Routes = [| "INTRAMUSCULAIR"; "INTRAVENEUS" |]
                    Form = Some "poeder voor injectievloeistof"
                    DoseType = Some doseType
                }
        }


    let taperMorning = DoseType.Discontinuous "week 0 7:00 uur"
    let taperLater = DoseType.Discontinuous "week 0 13:00 en 18:00 uur"


    /// The taper at the dose type with the nth scenario selected; the selection writes the form, not
    /// the route.
    let selected n doseType =
        taper doseType
        |> OrderContext.selectNthScenario n
        |> Result.defaultWith (fun e -> failtest e)


    /// The row of the LinkRules sheet for the taper of week 0, intravenous.
    let taperRules =
        rulesOf
            [|
                {
                    LinkRuleData.Generic = "hydrocortison"
                    LinkRuleData.Route = "INTRAVENEUS"
                    LinkRuleData.Indication = "Afbouwschema week 0"
                    LinkRuleData.DoseType = "discontinuous"
                    LinkRuleData.DoseText = "week 0 13:00 en 18:00 uur"
                    LinkRuleData.MainGeneric = "hydrocortison"
                    LinkRuleData.MainRoute = "INTRAVENEUS"
                    LinkRuleData.MainIndication = "Afbouwschema week 0"
                    LinkRuleData.MainDoseType = "discontinuous"
                    LinkRuleData.MainDoseText = "week 0 7:00 uur"
                    LinkRuleData.Required = "yes"
                }
            |]


    let taperRoutes: RouteMapping[] =
        [|
            {
                Long = "INTRAMUSCULAIR"
                Short = "im"
            }
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
        |]


    /// A plan context with the id, linked to the main order with the id, if any.
    let planContext id linkedTo ctx =
        { PlanContext.create id OrderCategory.Medication ctx with LinkedTo = linkedTo }


    let planOf = Fixtures.plan


    /// Why the link rules refuse the linked context in a plan that holds it and its main order.
    let refusal rules (main: (string * OrderContext) option) linked =
        let pc = linked |> planContext "c-l" (main |> Option.map fst)

        let mains = main |> Option.map (fun (id, ctx) -> planContext id None ctx) |> Option.toArray

        pc
        |> OrderPlan.linkRuleError routes rules (planOf (Array.append mains [| pc |]))


open LinkRuleFixtures


let linkRuleTests =
    testList
        "LinkRules"
        [
            testList
                "the link rules of an order context"
                [
                    test "a feeding offers the supplements" {
                        feeding
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Array.map _.Linked.Generic
                        |> Expect.equal "Fantomalt" [| "Fantomalt pdr" |]
                    }

                    test "the morning dose of ataluren offers the evening dose" {
                        morning
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Array.map _.Linked.DoseType
                        |> Expect.equal "the evening" [| DoseType.Discontinuous "avond" |]
                    }

                    test "an order no main side matches offers nothing" {
                        paracetamol
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Expect.isEmpty "nothing"
                        evening
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Expect.isEmpty "the evening is no main order"
                    }

                    test "a context not narrowed to one order offers nothing" {
                        { feeding with Scenarios = [||] }
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Expect.isEmpty "nothing"
                    }

                    test "a narrowed context matches by its order, not by its filter" {
                        { morning with
                            Filter =
                                { morning.Filter with
                                    Indication = None
                                    Route = None
                                    DoseType = None
                                }
                        }
                        |> OrderContext.rulesForMainOrder routes rules
                        |> Array.map _.Linked.DoseType
                        |> Expect.equal "the evening" [| DoseType.Discontinuous "avond" |]
                    }
                ]

            testList
                "the link rule error of a plan context"
                [
                    test "a linked order with a main order a rule links it to" {
                        fantomalt
                        |> refusal rules (Some("c-f", feeding))
                        |> Expect.isNone "under the feeding"
                        evening
                        |> refusal rules (Some("c-m", morning))
                        |> Expect.isNone "the evening under the morning"
                    }

                    test "a linked order with a main order no rule links it to is refused" {
                        fantomalt
                        |> refusal rules (Some("c-p", paracetamol))
                        |> Expect.equal "under paracetamol" (Some(LinkError.NotAllowed "paracetamol"))

                        paracetamol
                        |> refusal rules (Some("c-f", feeding))
                        |> Expect.equal "no rule for paracetamol" (Some(LinkError.NotAllowed "Nutrini (Nutricia)"))
                    }

                    test "an order a required rule matches is refused without a main order" {
                        evening
                        |> refusal rules None
                        |> Expect.equal "alone" (Some LinkError.MainOrderRequired)
                    }

                    test "an order without a required rule is allowed alone" {
                        paracetamol |> refusal rules None |> Expect.isNone "paracetamol"
                        morning |> refusal rules None |> Expect.isNone "the morning dose"

                        let optional = rulesOf [| { ataluren with Required = "no" } |]
                        evening |> refusal optional None |> Expect.isNone "an optional link"
                    }

                    test "a context that is not narrowed matches no side" {
                        { evening with Scenarios = [||] }
                        |> OrderContext.matchesLinkSide routes rules[1].Linked
                        |> Expect.isFalse "no order to match"
                    }

                    test "a main order that is not narrowed to one order links nothing" {
                        let sc = Fixtures.scenario "o-2"

                        evening
                        |> refusal
                            rules
                            (Some("c-m", { morning with Scenarios = Array.append morning.Scenarios [| sc |] }))
                        |> Expect.equal "two candidates, named by the pick" (Some(LinkError.NotAllowed "ataluren"))
                    }

                    test "a main order not in the plan is left to the link error" {
                        let pc = fantomalt |> planContext "c-l" (Some "c-9")

                        pc
                        |> OrderPlan.linkRuleError routes rules (planOf [| pc |])
                        |> Expect.isNone "not this check's"
                    }

                    test "a route on a side matches by its short name" {
                        let short =
                            rulesOf
                                [|
                                    { ataluren with
                                        Route = "or"
                                        MainRoute = "or"
                                    }
                                |]

                        evening |> refusal short (Some("c-m", morning)) |> Expect.isNone "or is ORAAL"
                    }
                ]

            testList
                "a selected scenario of the hydrocortison taper"
                [
                    let alone ctx =
                        let pc = ctx |> planContext "c-l" None
                        pc |> OrderPlan.linkRuleError taperRoutes taperRules (planOf [| pc |])

                    test "the selection leaves the route of the filter empty" {
                        (selected 1 taperMorning).Filter.Route
                        |> Expect.isNone "the filter as the clinician left it"
                    }

                    test "the IV 7:00 dose offers the 13:00 and 18:00 dose" {
                        selected 1 taperMorning
                        |> OrderContext.rulesForMainOrder taperRoutes taperRules
                        |> Array.map _.Linked.DoseType
                        |> Expect.equal "the later dose" [| taperLater |]
                    }

                    test "the IM 7:00 dose offers nothing from the IV row" {
                        selected 0 taperMorning
                        |> OrderContext.rulesForMainOrder taperRoutes taperRules
                        |> Expect.isEmpty "another route"
                    }

                    test "the IV 13:00 and 18:00 dose alone is refused" {
                        selected 1 taperLater
                        |> alone
                        |> Expect.equal "a main order required" (Some LinkError.MainOrderRequired)
                    }

                    test "the IM 13:00 and 18:00 dose alone is not refused by the IV row" {
                        selected 0 taperLater |> alone |> Expect.isNone "another route"
                    }
                ]
        ]


/// The order context a side of a link rule offers, and the category of an offered order.
let linkOfferTests =
    let doseTypes =
        [|
            DoseType.Discontinuous ""
            DoseType.Discontinuous "ochtend middag"
            DoseType.Discontinuous "avond"
            DoseType.Continuous ""
        |]

    let sets =
        [|
            nutritionRuleSet
                NutritionCategory.EnteralFeeding
                "Enterale Voeding"
                [| "Enterale voeding" |]
                [| "Nutrini (Nutricia)" |]
            nutritionRuleSet NutritionCategory.EnteralSupplement "Enterale Toevoeging" [| "Enterale toevoeging" |] [||]
            {
                Kind = RuleSetKind.EmergencyList
                Label = "Noodlijst"
                Rows = [| ruleSetData "Duchenne" "ataluren" None None |]
            }
        |]

    let evening = rulesOf [| ataluren |] |> Array.head |> _.Linked
    let supplement = rulesOf [| row |] |> Array.head |> _.Linked

    testList
        "the linked offers"
        [
            test "the context a side offers picks the indication, generic and route the side names" {
                (OrderContext.ofLinkSide evening PatientData.unknown).Filter
                |> fun f -> f.Indication, f.Generic, f.Route, f.DoseType
                |> Expect.equal "the evening dose" (Some "Duchenne", Some "ataluren", Some "ORAAL", None)
            }

            test "the context a side offers leaves out what the side leaves empty" {
                (OrderContext.ofLinkSide supplement PatientData.unknown).Filter.Route
                |> Expect.isNone "any route"
            }

            test "the dose types are narrowed to the ones the side matches" {
                OrderContext.ofLinkSide evening PatientData.unknown
                |> fun ctx -> { ctx with Filter = { ctx.Filter with DoseTypes = doseTypes } }
                |> OrderContext.narrowToLinkSide evening
                |> _.Filter.DoseTypes
                |> Expect.equal "the evening only" [| DoseType.Discontinuous "avond" |]
            }

            test "a supplement under a supplement rule set without generics" {
                OrderCategory.ofRuleSets sets (Some "Enterale toevoeging") (Some "Fantomalt pdr")
                |> Expect.equal "supplement" (OrderCategory.Nutrition NutritionCategory.EnteralSupplement)
            }

            test "a generic the rule set does not hold is a medication" {
                OrderCategory.ofRuleSets sets (Some "Enterale voeding") (Some "Infatrini")
                |> Expect.equal "medication" OrderCategory.Medication
            }

            test "the rule sets are read without regard to case" {
                OrderCategory.ofRuleSets sets (Some "enterale VOEDING") (Some "nutrini (nutricia)")
                |> Expect.equal "feeding" (OrderCategory.Nutrition NutritionCategory.EnteralFeeding)
            }

            test "an absent indication or generic is a medication" {
                OrderCategory.ofRuleSets sets None (Some "Fantomalt pdr")
                |> Expect.equal "no indication" OrderCategory.Medication

                OrderCategory.ofRuleSets sets (Some "Enterale toevoeging") None
                |> Expect.equal "no generic" OrderCategory.Medication
            }

            test "a nutrition rule set for a patient without its rows gives no nutrition category" {
                let umcu =
                    { nutritionRuleSet NutritionCategory.EnteralFeeding "Feeding" [||] [||] with
                        Rows = [| ruleSetData "Enterale voeding" "Nutrini (Nutricia)" (Some "UMCU") None |]
                    }

                [ Some "UMCU"; Some "AMC" ]
                |> List.map (fun loc ->
                    OrderCategory.ofRuleSets
                        [| umcu |> RuleSet.forPatient { PatientData.unknown with Location = loc } |]
                        (Some "Enterale voeding")
                        (Some "Nutrini (Nutricia)")
                )
                |> Expect.equal
                    "feeding at UMCU, medication at AMC"
                    [
                        OrderCategory.Nutrition NutritionCategory.EnteralFeeding
                        OrderCategory.Medication
                    ]
            }

            test "an indication only the emergency list rule set holds is a medication" {
                OrderCategory.ofRuleSets sets (Some "Duchenne") (Some "ataluren")
                |> Expect.equal "medication" OrderCategory.Medication
            }
        ]


/// A main order and its linked orders added to a plan together, over the link rule fixtures.
module GroupAddFixtures =

    open LinkRuleFixtures


    /// A new id function counting from c-1, one per test, since the tests run in parallel.
    let newIds () =
        let n = ref 0

        fun () ->
            n.Value <- n.Value + 1
            $"c-%i{n.Value}"


    /// An order context narrowed to the order with the id, made from a dose rule with the generic label,
    /// indication, route and dose type.
    let narrowedAs orderId ind gen rte dt =
        let ctx = narrowed ind gen rte dt

        { ctx with
            Scenarios =
                ctx.Scenarios
                |> Array.map (fun sc ->
                    { Fixtures.scenario orderId with
                        Name = sc.Name
                        Indication = sc.Indication
                        Route = sc.Route
                        DoseType = sc.DoseType
                    }
                )
        }


    let medication ctx = PlanContext.create "" OrderCategory.Medication ctx

    let nutrition category ctx = PlanContext.create "" (OrderCategory.Nutrition category) ctx


    let morning =
        narrowedAs "o-m" "Duchenne" "ataluren" "ORAAL" (DoseType.Discontinuous "ochtend middag")
        |> medication
    let evening =
        narrowedAs "o-e" "Duchenne" "ataluren" "ORAAL" (DoseType.Discontinuous "avond")
        |> medication
    let paracetamol =
        narrowedAs "o-p" "Pijn" "paracetamol" "ORAAL" (DoseType.Discontinuous "")
        |> medication

    let feeding =
        narrowedAs "o-f" "Enterale voeding" "Nutrini (Nutricia)" "ORAAL" (DoseType.Discontinuous "")
        |> nutrition NutritionCategory.EnteralFeeding

    let fantomalt =
        narrowedAs "o-s" "Enterale toevoeging" "Fantomalt pdr" "ORAAL" (DoseType.Discontinuous "")
        |> nutrition NutritionCategory.EnteralSupplement


    let empty = Fixtures.plan [||]


    let addAll main linked plan =
        plan |> OrderPlan.addOrderContexts (newIds ()) routes rules main linked


    /// The id and the link of every context of the plan added to.
    let links = Result.map (fun (p: OrderPlan) -> p.Contexts |> Array.map (fun c -> c.Id, c.LinkedTo))


open GroupAddFixtures


let groupAddTests =
    testList
        "the group add"
        [
            test "the morning dose of ataluren enters with its evening dose linked to it" {
                empty
                |> addAll morning [| evening |]
                |> links
                |> Expect.equal "c-2 under c-1" (Ok [| "c-1", None; "c-2", Some "c-1" |])
            }

            test "a feeding enters with its supplement linked to it" {
                empty
                |> addAll feeding [| fantomalt |]
                |> links
                |> Expect.equal "c-2 under c-1" (Ok [| "c-1", None; "c-2", Some "c-1" |])
            }

            test "a main order without linked orders enters alone" {
                empty
                |> addAll paracetamol [||]
                |> links
                |> Expect.equal "c-1" (Ok [| "c-1", None |])
            }

            test "the links come from the add, not from the contexts as sent" {
                empty
                |> addAll { morning with LinkedTo = Some "c-x" } [| { evening with LinkedTo = Some "c-y" } |]
                |> links
                |> Expect.equal "c-2 under c-1" (Ok [| "c-1", None; "c-2", Some "c-1" |])
            }

            test "an order that needs its main order is refused alone, named" {
                empty
                |> addAll evening [||]
                |> Expect.equal
                    "ataluren needs its main order"
                    (Error(
                        OrderPlanError.OrderRefused("ataluren", OrderPlanError.BrokenLink LinkError.MainOrderRequired)
                    ))
            }

            test "a linked order no link rule allows under the main order is refused, both named" {
                empty
                |> addAll paracetamol [| evening |]
                |> Expect.equal
                    "not under paracetamol"
                    (Error(
                        OrderPlanError.OrderRefused(
                            "ataluren",
                            OrderPlanError.BrokenLink(LinkError.NotAllowed "paracetamol")
                        )
                    ))
            }

            test "a linked order not narrowed to one order refuses the whole group" {
                let wide =
                    { evening with
                        Context =
                            { evening.Context with
                                Scenarios = Array.append evening.Context.Scenarios evening.Context.Scenarios
                            }
                    }

                empty
                |> addAll morning [| wide |]
                |> Expect.equal
                    "two candidates"
                    (Error(OrderPlanError.OrderRefused("ataluren", OrderPlanError.NotNarrowed 2)))
            }

            test "a single add is refused named by its generic" {
                let plan =
                    empty
                    |> addAll paracetamol [||]
                    |> Result.defaultWith (fun e -> failtest $"%A{e}")

                plan
                |> addAll paracetamol [||]
                |> Expect.equal
                    "paracetamol is held"
                    (Error(OrderPlanError.OrderRefused("paracetamol", OrderPlanError.OrderHeld "o-p")))
            }

            test "an order of the group the plan already holds refuses the group" {
                let plan =
                    empty
                    |> addAll paracetamol [||]
                    |> Result.defaultWith (fun e -> failtest $"%A{e}")

                plan
                |> addAll morning [| paracetamol |]
                |> Expect.equal
                    "paracetamol is held"
                    (Error(OrderPlanError.OrderRefused("paracetamol", OrderPlanError.OrderHeld "o-p")))
            }
        ]


/// The totals over a set of plan contexts, for the totals query.
module TotalsOverFixtures =

    open Fixtures


    // a continuous infusion solved to its bounds: an order with a volume
    let infusion =
        match
            Scenarios.morfCont
            |> Medication.toOrderDto Scenarios.testStart
            |> Order.Dto.fromDto
            |> Result.mapError string
            |> Result.bind (fun o ->
                OrderProcessor.processPipeline OrderLogging.noOp (CalcMinMax o)
                |> Result.mapError (fun (_, e) -> $"%A{e}")
            )
        with
        | Ok o -> { scenario "o-inf" with Order = { o with Id = Id "o-inf" } }
        | Error e -> failtest $"fixture order could not be solved: %s{e}"


    let volume: Informedica.GenForm.Lib.Types.Data.TotalsData =
        {
            Name = "volume"
            Item = TotalItem.Volume
            Label = "volume"
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinGestAge = None
            MaxGestAge = None
            Unit = Some Units.Volume.milliLiter
            Adj = None
            TimeUnit = Some Units.Time.day
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
        }


    let child = PatientData.unknown |> SamplePatients.withWeightInKg 32m

    let formRoutes = Scenarios.totalsFormRoutes [| infusion.Order |]

    let suppository = PlanContext.create "c-supp" OrderCategory.Medication (context [| scenario "o-supp" |])

    let infusionContext = PlanContext.create "c-inf" OrderCategory.Medication (context [| infusion |])

    // the infusion as a slot that offers two orders and has none picked
    let wide = PlanContext.create "c-wide" OrderCategory.Medication (context [| infusion; scenario "o-2" |])


open TotalsOverFixtures


let totalsOverTests =
    testList
        "the totals query"
        [
            test "the totals over the contexts count every order narrowed to one" {
                [| suppository; infusionContext |]
                |> OrderPlan.totalsOver [||] formRoutes [| volume |] [||] child
                |> totalOf TotalItem.Volume
                |> Expect.isSome "the infusion has a volume"
            }

            test "a context that is not narrowed adds nothing to a volume of 0" {
                [| suppository; wide |]
                |> OrderPlan.totalsOver [||] formRoutes [| volume |] [||] child
                |> totalOf TotalItem.Volume
                |> Option.map _.Value
                |> Expect.equal "a volume of 0" (Some(Valid "#0# mL||/kg||/dag||"))
            }

            test "without contexts the volume is 0" {
                [||]
                |> OrderPlan.totalsOver [||] formRoutes [| volume |] [||] child
                |> totalOf TotalItem.Volume
                |> Option.map _.Value
                |> Expect.equal "a volume of 0" (Some(Valid "#0# mL||/kg||/dag||"))
            }

            // the infusion has a highest volume of 2.1 mL/kg/day
            test "the remaining volume over the contexts is the norm minus the volume of the orders narrowed to one" {
                [| suppository; infusionContext |]
                |> OrderPlan.remainingVolumeOver [||] formRoutes [| volumeRow (Some 80N) (Some 100N) |] [||] child
                |> Expect.equal
                    "80 to 100 minus 2.1"
                    (Some
                        {
                            Name = "volume"
                            Min = Some(80N - 21N / 10N)
                            Max = Some(100N - 21N / 10N)
                        })
            }

            test "a context that is not narrowed adds nothing to the remaining volume" {
                [| suppository; wide |]
                |> OrderPlan.remainingVolumeOver [||] formRoutes [| volumeRow (Some 80N) (Some 100N) |] [||] child
                |> Expect.equal
                    "the norm"
                    (Some
                        {
                            Name = "volume"
                            Min = Some 80N
                            Max = Some 100N
                        })
            }

            test "the totals of the plan are the totals over the contexts its filter keeps" {
                let p = OrderPlan.create child [| suppository; infusionContext |]

                p
                |> OrderPlan.recalculate [||] formRoutes [| volume |]
                |> _.Totals
                |> Expect.equal "the same" (OrderPlan.totalsOver [||] formRoutes [| volume |] [||] child p.Contexts)

                { p with Filtered = [| "c-supp" |] }
                |> OrderPlan.recalculate [||] formRoutes [| volume |]
                |> _.Totals
                |> totalOf TotalItem.Volume
                |> Option.map _.Value
                |> Expect.equal "a volume of 0" (Some(Valid "#0# mL||/kg||/dag||"))
            }

            // the infusion of 0.525 to 2.1 mL/kg/day lies within a volume row of 0.5 to 3 mL/kg/day, and below a
            // custom norm of 1 to 3 mL/kg/day
            test "the totals of a context are checked against the norms, a differing norm as a custom norm" {
                let volume norms =
                    context [| infusion |]
                    |> OrderContext.contextTotalsFor
                        [||]
                        formRoutes
                        [| volumeRow (Some(1N / 2N)) (Some 3N) |]
                        norms
                        child
                    |> totalOf TotalItem.Volume
                    |> Option.map (fun t -> t.State, t.Source)

                volume [||]
                |> Expect.equal "within the standard norm" (Some(TotalState.WithinNorm, NormSource.Standard))

                volume
                    [|
                        {
                            Name = "volume"
                            Min = Some 1N
                            Max = Some 3N
                        }
                    |]
                |> Expect.equal "below the custom norm" (Some(TotalState.BelowNorm, NormSource.Custom))
            }

            test "the totals over the contexts are checked against the norms, a differing norm as a custom norm" {
                let volume norms =
                    [| suppository; infusionContext |]
                    |> OrderPlan.totalsOver [||] formRoutes [| volumeRow (Some(1N / 2N)) (Some 3N) |] norms child
                    |> totalOf TotalItem.Volume
                    |> Option.map (fun t -> t.State, t.Source)

                volume [||]
                |> Expect.equal "within the standard norm" (Some(TotalState.WithinNorm, NormSource.Standard))

                volume
                    [|
                        {
                            Name = "volume"
                            Min = Some 1N
                            Max = Some 3N
                        }
                    |]
                |> Expect.equal "below the custom norm" (Some(TotalState.BelowNorm, NormSource.Custom))
            }
        ]


/// The refusal of a context whose dose rule has no limits and gets them from a solution rule.
let refusalWithoutLimitsTests =
    let picked provider (pat: PatientData) : OrderContext =
        let ctx = OrderContext.create OrderLogging.noOp provider pat

        { ctx with
            Filter =
                { ctx.Filter with
                    Indication = Some "Parenterale suppletie"
                    Generic = Some "electrolyt/glucose mengsel"
                }
        }

    let products = [| Electrolytes.product "NaCl 3%"; Electrolytes.product "KCl 7,4%" |]

    let refusal minWeight pat =
        let provider = ElectrolyteRules(minWeight, products)
        pat |> picked provider |> OrderContext.refusal provider

    testList
        "the refusal of a dose rule without limits"
        [
            test "the rule loads and a 5 kg ICK patient gets it" {
                let provider = ElectrolyteRules(3000N, products)

                (provider :> Resources.IResourceProvider).GetDoseRules()
                |> Expect.hasLength "the kept rule" 1

                { Filter.doseFilter with PatientData = Electrolytes.patient "ICK" 5N }
                |> Api.filterPrescriptionRules provider
                |> Result.map Array.length
                |> Expect.equal "one prescription rule" (Ok 1)
            }

            test "outside ICK no dose rule is there for the picks" {
                Electrolytes.patient "NEO" 5N
                |> refusal 3000N
                |> Expect.equal "no dose rules" Refusal.NoDoseRules
            }

            test "in ICK, below the weight of the solution rule, no dose rule is there for the patient" {
                Electrolytes.patient "ICK" 5N
                |> refusal 7000N
                |> Expect.equal "none for the patient" Refusal.NoDoseRulesForPatient
            }

            test "a rule without limits whose products are missing answers NoProducts, as a rule with limits" {
                let provider = ElectrolyteRules(3000N, [||])

                (provider :> Resources.IResourceProvider).GetDoseRules()
                |> Expect.hasLength "the kept rule, without products" 1

                Electrolytes.patient "ICK" 5N
                |> picked provider
                |> OrderContext.refusal provider
                |> Expect.equal "no products" Refusal.NoProducts
            }

            test "a rule without limits whose products have no reconstitution for the patient answers NoProducts" {
                // powders that need reconstitution, with no reconstitution for any department
                let powder generic =
                    { Electrolytes.product generic with
                        RequiresReconstitution = true
                        Reconstitution = [||]
                    }

                let provider = ElectrolyteRules(3000N, [| powder "NaCl 3%"; powder "KCl 7,4%" |])

                (provider :> Resources.IResourceProvider).GetDoseRules()
                |> Expect.hasLength "the kept rule, with its powders" 1

                Electrolytes.patient "ICK" 5N
                |> picked provider
                |> OrderContext.refusal provider
                |> Expect.equal "no products" Refusal.NoProducts
            }

            test "in ICK, above the weight of the dose rule, the reason stays NoDoseRulesForPatient" {
                Electrolytes.patient "ICK" 20N
                |> refusal 3000N
                |> Expect.equal "none for the patient" Refusal.NoDoseRulesForPatient
            }
        ]


/// The adjust of an order: the adjust unit of the dose rule, else that of the solution rule, and no adjust
/// when neither rule gives one.
let orderAdjustUnitTests =
    let kg = Units.Weight.kiloGram
    let m2 = Units.BSA.m2

    // a child of 20 kg and 120 cm, so with a body surface area
    let child =
        PatientData.unknown
        |> SamplePatients.withWeightInKg 20m
        |> SamplePatients.withHeightInCm 120m

    let weight = child |> CorePatientData.weightInKg
    let bsa = child |> CorePatientData.bodySurfaceArea

    let doseRuleOf row = [| row |] |> RuleFixtures.rules |> Array.exactlyOne

    // the paracetamol dose rule at most 100 mg, without an adjust unit
    let doseRuleWithoutAdjust = RuleFixtures.row "" |> doseRuleOf

    // the paracetamol dose rule at most 20 mg/kg
    let doseRulePerKg = RuleFixtures.perKgRow "" |> doseRuleOf

    let solutionRule au =
        { Electrolytes.solutionRule 3000N with
            AdjustUnit = au
            DilutionLimits = [||]
        }

    // the adjust of each medication of the prescription rule for the patient
    let adjustsFor pat dr solRules =
        {
            PatientData = pat
            DoseRule = dr
            SolutionRules = solRules
            RenalRules = [||]
        }
        |> Medication.fromRule OrderLogging.noOp
        |> Array.map _.Adjust

    let adjusts = adjustsFor child

    testList
        "the adjust unit of the order"
        [
            // without a weight and a body surface area, an expected weight or body surface area is None
            // and the tests below could pass on None = None
            test "the child has a weight and a body surface area" {
                weight |> Expect.isSome "a weight"
                bsa |> Expect.isSome "a body surface area"
            }

            test "a dose rule without an adjust unit and no solution rule gives no adjust" {
                adjusts doseRuleWithoutAdjust [||] |> Expect.equal "no adjust" [| None |]
            }

            test "a dose rule per kg adjusts by the weight" {
                adjusts doseRulePerKg [||] |> Expect.equal "the weight" [| weight |]
            }

            test "a dose rule without an adjust unit and a solution rule per m2 adjusts by the body surface area" {
                adjusts doseRuleWithoutAdjust [| solutionRule (Some m2) |]
                |> Expect.equal "the body surface area" [| bsa |]
            }

            test "a dose rule without an adjust unit and a solution rule per kg adjusts by the weight" {
                adjusts doseRuleWithoutAdjust [| solutionRule (Some kg) |]
                |> Expect.equal "the weight" [| weight |]
            }

            test "neither rule with an adjust unit gives no adjust" {
                adjusts doseRuleWithoutAdjust [| solutionRule None |]
                |> Expect.equal "no adjust" [| None |]
            }

            test "each medication takes the adjust unit of its own solution rule" {
                adjusts doseRuleWithoutAdjust [| solutionRule (Some kg); solutionRule (Some m2); solutionRule None |]
                |> Expect.equal "weight, body surface area, none" [| weight; bsa; None |]
            }

            test "a solution rule per m2 for a patient with only a weight gives no adjust" {
                let pat = PatientData.unknown |> SamplePatients.withWeightInKg 20m

                adjustsFor pat doseRuleWithoutAdjust [| solutionRule (Some m2) |]
                |> Expect.equal "no adjust" [| None |]
            }
        ]
