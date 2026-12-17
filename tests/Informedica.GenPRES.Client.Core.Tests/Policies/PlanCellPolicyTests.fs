namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// Which cells of the order plan table the user can step, and which order variable a cell steps.
module PlanCellPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.Tests

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Localization
    open Informedica.GenPRES.Shared.Types
    open PlanCellPolicy


    let solvedVar = QuantityModePolicyTests.solvedVar
    let unsolvedVar = QuantityModePolicyTests.unsolvedVar

    /// A solved order variable holding one value of its own, so a mapping to the wrong variable
    /// shows.
    let solvedAt (v: decimal) =
        QuantityModePolicyTests.variable None None None (Some [| v |])
        |> QuantityModePolicyTests.withIncr

    let frequency = solvedAt 3m
    let doseQuantity = solvedAt 5m
    let doseRate = solvedAt 7m
    let orderableQuantity = solvedAt 11m

    /// The order with the variables the columns show set apart.
    let distinct (ord: Order) =
        { ord with
            Order.Schedule.Frequency = frequency
            Order.Orderable.Dose.Quantity = doseQuantity
            Order.Orderable.Dose.QuantityAdjust = solvedAt 13m
            Order.Orderable.Dose.PerTimeAdjust = solvedAt 17m
            Order.Orderable.Dose.PerTime = solvedAt 19m
            Order.Orderable.Dose.Rate = doseRate
            Order.Orderable.OrderableQuantity = orderableQuantity
        }

    /// A solved discontinuous order with one component.
    let discontinuous = QuantityModePolicyTests.order [ solvedVar ] solvedVar |> distinct

    /// The order with its schedule set by f; every schedule flag is cleared first.
    let scheduled (f: Schedule -> Schedule) (ord: Order) =
        let cleared =
            { ord.Schedule with
                IsOnce = false
                IsOnceTimed = false
                IsContinuous = false
                IsDiscontinuous = false
                IsTimed = false
            }

        { ord with Schedule = f cleared }

    let timed = discontinuous |> scheduled (fun s -> { s with IsTimed = true })
    let once = discontinuous |> scheduled (fun s -> { s with IsOnce = true })
    let onceTimed = discontinuous |> scheduled (fun s -> { s with IsOnceTimed = true })
    let continuous = discontinuous |> scheduled (fun s -> { s with IsContinuous = true })

    let ten = { Informedica.GenPRES.Shared.Models.PatientData.Age.ageZero with Age.Years = 10<year> }
    let patient = { Informedica.GenPRES.Shared.Models.PatientData.empty with Age = Some ten }

    /// A context in the plan contributing the order.
    let contextOf (ord: Order) =
        { Informedica.GenPRES.Shared.Models.OrderContext.empty with
            Id = "c-1"
            PatientData = patient
            Scenarios = [| { OrderFixtures.scenario "o-1" "test" with Order = ord } |]
        }

    /// The plan of the context alone.
    let planOf ctx =
        Informedica.GenPRES.Shared.Models.OrderPlan.create patient [| ctx |]

    /// The field and the order variable a cell of the order steps, if any.
    let stepsOf (ord: Order) column =
        let ctx = contextOf ord
        stepable (planOf ctx) ctx column

    let steppingFrequency = Some(QuantityModePolicy.Field.Frequency, frequency)
    let steppingDoseQuantity = Some(QuantityModePolicy.Field.DoseQuantity, doseQuantity)
    let steppingDoseRate = Some(QuantityModePolicy.Field.DoseRate, doseRate)

    /// An item named name whose order variables each hold a value of their own, counted up from n + 1.
    let item name n : Item =
        let dose = QuantityModePolicyTests.dose (solvedAt n)

        { OrderFixtures.defaultFor<Item>() with
            Name = name
            IsAdditional = false
            OrderableQuantity = solvedAt (n + 7m)
            Dose =
                { dose with
                    Quantity = solvedAt (n + 1m)
                    QuantityAdjust = solvedAt (n + 2m)
                    PerTime = solvedAt (n + 3m)
                    PerTimeAdjust = solvedAt (n + 4m)
                    Rate = solvedAt (n + 5m)
                    RateAdjust = solvedAt (n + 6m)
                }
        }

    /// The order with the items in each of its components.
    let withItems items (ord: Order) =
        { ord with
            Order.Orderable.Components = ord.Orderable.Components |> Array.map (fun c -> { c with Items = items })
        }

    let one = withItems [| item "a" 100m |]
    let two = withItems [| item "a" 100m; item "b" 200m |]


    [<Tests>]
    let tests =
        testList
            "PlanCellPolicy"
            [
                testList
                    "fieldOf"
                    [
                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Frequency, steppingFrequency
                                "discontinuous", discontinuous, Column.Solution, steppingDoseQuantity
                                "timed", timed, Column.Frequency, steppingFrequency
                                "timed", timed, Column.Solution, steppingDoseQuantity
                                "once", once, Column.Frequency, None
                                "once", once, Column.Solution, steppingDoseQuantity
                                "once timed", onceTimed, Column.Frequency, None
                                "once timed", onceTimed, Column.Solution, steppingDoseQuantity
                                "continuous", continuous, Column.Frequency, steppingDoseRate
                                "continuous", continuous, Column.Solution, None
                            ] do
                            test $"the %A{column} column of a %s{name} order steps %A{exp |> Option.map fst}" {
                                fieldOf column ord |> Expect.equal "the field and its own variable" exp
                            }

                        for column in [ Column.Medication; Column.Route; Column.Quantity; Column.Dose ] do
                            test $"the %A{column} column steps nothing" {
                                [ discontinuous; timed; once; onceTimed; continuous ]
                                |> List.choose (fieldOf column)
                                |> Expect.isEmpty "no step command for it"
                            }
                    ]

                testList
                    "stepable"
                    [
                        test "a solved discontinuous order steps its frequency and its dose quantity" {
                            [ Column.Frequency; Column.Solution ]
                            |> List.map (stepsOf discontinuous)
                            |> Expect.equal "both open a field" [ steppingFrequency; steppingDoseQuantity ]
                        }

                        test "a solved continuous order steps its rate" {
                            stepsOf continuous Column.Frequency
                            |> Expect.equal "the rate opens a field" steppingDoseRate
                        }

                        test "an unsolved order steps nothing" {
                            let unsolved = { discontinuous with Order.Orderable.Dose.Quantity = unsolvedVar }

                            [ Column.Frequency; Column.Solution ]
                            |> List.choose (stepsOf unsolved)
                            |> Expect.isEmpty "an unsolved value is not stepped"
                        }

                        test "a solved order with two components steps its dose quantity" {
                            let two = QuantityModePolicyTests.order [ solvedVar; solvedVar ] solvedVar |> distinct

                            stepsOf two Column.Solution
                            |> Expect.equal "every component is solved" steppingDoseQuantity
                        }

                        test "an order with a component unsolved does not step its dose quantity" {
                            let two = QuantityModePolicyTests.order [ solvedVar; unsolvedVar ] solvedVar |> distinct

                            stepsOf two Column.Solution
                            |> Expect.isNone "the dose quantity waits for the components"
                        }

                        test "a cell of an order locked, by itself or by its group, steps nothing" {
                            let notCalculated (ctx: OrderContext) =
                                { ctx with
                                    Scenarios =
                                        ctx.Scenarios
                                        |> Array.map (fun sc ->
                                            { sc with Notices = [ ScenarioNotice.NotRecalculated ] }
                                        )
                                }

                            let main = contextOf discontinuous
                            let linked =
                                { contextOf discontinuous with
                                    Id = "c-2"
                                    LinkedTo = Some "c-1"
                                }

                            let planOf contexts =
                                Informedica.GenPRES.Shared.Models.OrderPlan.create patient contexts

                            stepable (planOf [| main; linked |]) main Column.Frequency
                            |> Expect.equal "steps on a calculated plan" steppingFrequency

                            stepable (planOf [| notCalculated main; linked |]) (notCalculated main) Column.Frequency
                            |> Expect.isNone "locked by itself"

                            stepable (planOf [| main; notCalculated linked |]) main Column.Frequency
                            |> Expect.isNone "locked by its group"
                        }

                        test "a nutrition order steps as a drug order does" {
                            let ctx =
                                { contextOf discontinuous with
                                    Category = OrderCategory.Nutrition NutritionCategory.EnteralFeeding
                                }

                            stepable (planOf ctx) ctx Column.Frequency
                            |> Expect.equal "the rule applies to every row" steppingFrequency
                        }

                        test "a context on other patient data than the plan steps as any other" {
                            let ctx =
                                { contextOf discontinuous with PatientData = { patient with Department = Some "ICK" } }

                            stepable (planOf ctx) ctx Column.Frequency
                            |> Expect.equal "steps as any other" steppingFrequency
                        }

                        test "a context without an order steps nothing" {
                            let ctx = { contextOf discontinuous with Scenarios = [||] }

                            stepable (planOf ctx) ctx Column.Frequency |> Expect.isNone "nothing to step"
                        }
                    ]

                testList
                    "shownIn"
                    [
                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Frequency, [ 3m ]
                                "discontinuous", discontinuous, Column.Quantity, [ 101m ]
                                "discontinuous", discontinuous, Column.Solution, [ 5m ]
                                "discontinuous", discontinuous, Column.Dose, [ 104m ]
                                "timed", timed, Column.Frequency, [ 3m ]
                                "timed", timed, Column.Quantity, [ 101m ]
                                "timed", timed, Column.Solution, [ 5m ]
                                "timed", timed, Column.Dose, [ 104m ]
                                "once", once, Column.Frequency, []
                                "once", once, Column.Quantity, [ 101m ]
                                "once", once, Column.Solution, [ 5m ]
                                "once", once, Column.Dose, [ 102m ]
                                "once timed", onceTimed, Column.Frequency, []
                                "once timed", onceTimed, Column.Quantity, [ 101m ]
                                "once timed", onceTimed, Column.Solution, [ 5m ]
                                "once timed", onceTimed, Column.Dose, [ 102m ]
                                "continuous", continuous, Column.Frequency, [ 7m ]
                                "continuous", continuous, Column.Quantity, [ 107m ]
                                "continuous", continuous, Column.Solution, [ 11m ]
                                "continuous", continuous, Column.Dose, [ 106m ]
                            ] do
                            test $"the %A{column} column of a %s{name} order with one item shows %A{exp}" {
                                ord
                                |> one
                                |> shownIn column
                                |> Expect.equal "its own variables" (exp |> List.map solvedAt |> List.toArray)
                            }

                        for column in [ Column.Medication; Column.Route ] do
                            test $"the %A{column} column shows no order variable" {
                                [ discontinuous; timed; once; onceTimed; continuous ]
                                |> List.map (one >> shownIn column)
                                |> List.forall Array.isEmpty
                                |> Expect.isTrue "only text of the order"
                            }

                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Quantity, [ 101m; 201m ]
                                "discontinuous", discontinuous, Column.Dose, [ 104m; 204m ]
                                "once", once, Column.Dose, [ 102m; 202m ]
                                "continuous", continuous, Column.Quantity, [ 107m; 207m ]
                                "continuous", continuous, Column.Dose, [ 106m; 206m ]
                            ] do
                            test $"the %A{column} column of a %s{name} order shows the values of every item" {
                                ord
                                |> two
                                |> shownIn column
                                |> Expect.equal "the variables of both items" (exp |> List.map solvedAt |> List.toArray)
                            }

                        test "an additional item is not shown" {
                            discontinuous
                            |> withItems [| item "a" 100m; { item "water" 200m with IsAdditional = true } |]
                            |> shownIn Column.Dose
                            |> Expect.equal "only the dosed item" [| solvedAt 104m |]
                        }

                        test "the items of another component are not shown" {
                            let cmp = discontinuous.Orderable.Components[0]

                            { discontinuous with
                                Order.Orderable.Components =
                                    [|
                                        { cmp with Items = [| item "a" 100m |] }
                                        { cmp with Items = [| item "b" 200m |] }
                                    |]
                            }
                            |> shownIn Column.Dose
                            |> Expect.equal "only the item of the first component" [| solvedAt 104m |]
                        }

                        test "an order without items shows no quantity and no dose" {
                            [ Column.Quantity; Column.Dose ]
                            |> List.map (fun column -> discontinuous |> withItems [||] |> shownIn column)
                            |> Expect.equal "nothing to show" [ [||]; [||] ]
                        }

                        let notAdjusted (item: Item) =
                            let empty = QuantityModePolicyTests.emptyVar |> QuantityModePolicyTests.withoutIncr

                            { item with
                                Item.Dose.QuantityAdjust = empty
                                Item.Dose.PerTimeAdjust = empty
                                Item.Dose.RateAdjust = empty
                            }

                        for name, ord, exp in
                            [
                                "discontinuous", discontinuous, 103m
                                "timed", timed, 103m
                                "once", once, 101m
                                "once timed", onceTimed, 101m
                                "continuous", continuous, 105m
                            ] do
                            test $"without an adjusted dose a %s{name} order shows the dose itself" {
                                ord
                                |> withItems [| item "a" 100m |> notAdjusted |]
                                |> shownIn Column.Dose
                                |> Expect.equal "the dose itself" [| solvedAt exp |]
                            }

                        test "an adjusted dose with only a range is shown" {
                            let range = QuantityModePolicyTests.range |> QuantityModePolicyTests.withIncr
                            let a = item "a" 100m

                            discontinuous
                            |> withItems [| { a with Item.Dose.PerTimeAdjust = range } |]
                            |> shownIn Column.Dose
                            |> Expect.equal "the range of the adjusted dose" [| range |]
                        }
                    ]

                testList
                    "textOf"
                    [
                        for column, exp in
                            [
                                Column.Medication, ""
                                Column.Route, ""
                                Column.Frequency, "3 mg"
                                Column.Quantity, "101 mg"
                                Column.Solution, "5 mg"
                                Column.Dose, "104 mg"
                            ] do
                            test $"the %A{column} column of a discontinuous order with one item reads %s{exp}" {
                                discontinuous |> one |> textOf Dutch column |> Expect.equal "the text" exp
                            }

                        for column, exp in
                            [
                                Column.Frequency, "7 mg"
                                Column.Quantity, "107/207 mg"
                                Column.Solution, "11 mg"
                                Column.Dose, "106/206 mg"
                            ] do
                            test $"the %A{column} column of a continuous order with two items reads %s{exp}" {
                                continuous |> two |> textOf Dutch column |> Expect.equal "the text" exp
                            }

                        let withUnit unit (ovar: OrderVariable) =
                            let var = ovar.Variable
                            let setUnit = Option.map (fun (vu: ValueUnit) -> { vu with Unit = unit })

                            { ovar with
                                Variable =
                                    { var with
                                        Min = var.Min |> setUnit
                                        Max = var.Max |> setUnit
                                        Vals = var.Vals |> setUnit
                                    }
                            }

                        let range min max =
                            QuantityModePolicyTests.variable (Some min) None (Some max) None
                            |> QuantityModePolicyTests.withIncr

                        test "a frequency with a unit of two words keeps its spaces" {
                            { discontinuous with Order.Schedule.Frequency = solvedAt 1m |> withUnit "x/36 uur" }
                            |> textOf Dutch Column.Frequency
                            |> Expect.equal "the text of the value" "1 x/36 uur"
                        }

                        test "a frequency range keeps its spaces" {
                            { discontinuous with Order.Schedule.Frequency = range 1m 3m |> withUnit "x/dag" }
                            |> textOf Dutch Column.Frequency
                            |> Expect.equal "the text of the range" "1 - 3 x/dag"
                        }

                        test "a solution range keeps its spaces" {
                            { discontinuous with Order.Orderable.Dose.Quantity = range 10m 20m |> withUnit "mL" }
                            |> textOf Dutch Column.Solution
                            |> Expect.equal "the text of the range" "10 - 20 mL"
                        }

                        test "the dose range of one item keeps its spaces" {
                            let a = item "a" 100m

                            discontinuous
                            |> withItems [| { a with Item.Dose.PerTimeAdjust = range 10m 20m } |]
                            |> textOf Dutch Column.Dose
                            |> Expect.equal "the text of the range" "10 - 20 mg"
                        }

                        test "the numbers are in the language of the user" {
                            let a = item "a" 100m
                            let ord =
                                discontinuous
                                |> withItems [| { a with Item.Dose.PerTimeAdjust = solvedAt 1.5m } |]

                            [ Dutch; English ]
                            |> List.map (fun lang -> ord |> textOf lang Column.Dose)
                            |> Expect.equal "a decimal comma in Dutch" [ "1,5 mg"; "1.5 mg" ]
                        }
                    ]

                testList
                    "markedBy"
                    [
                        let unnamed = List.map (fun v -> Marked.Shown, solvedAt v) >> List.toArray

                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Dose, [ 104m; 103m ]
                                "timed", timed, Column.Dose, [ 104m; 103m ]
                                "once", once, Column.Dose, [ 102m; 101m ]
                                "once timed", onceTimed, Column.Dose, [ 102m; 101m ]
                                "continuous", continuous, Column.Dose, [ 106m; 105m ]
                                "discontinuous", discontinuous, Column.Quantity, [ 102m; 101m ]
                                "timed", timed, Column.Quantity, [ 102m; 101m ]
                                "once", once, Column.Quantity, [ 101m ]
                                "once timed", onceTimed, Column.Quantity, [ 101m ]
                                "continuous", continuous, Column.Quantity, [ 107m ]
                                "discontinuous", discontinuous, Column.Frequency, [ 3m ]
                                "timed", timed, Column.Frequency, [ 3m ]
                                "continuous", continuous, Column.Frequency, [ 7m ]
                                "discontinuous", discontinuous, Column.Solution, [ 5m; 13m ]
                                "timed", timed, Column.Solution, [ 5m; 13m ]
                                "once", once, Column.Solution, [ 5m; 13m ]
                                "once timed", onceTimed, Column.Solution, [ 5m; 13m ]
                                "continuous", continuous, Column.Solution, [ 11m ]
                                "once", once, Column.Frequency, []
                                "once timed", onceTimed, Column.Frequency, []
                                "once", once, Column.Medication, []
                                "once", once, Column.Route, []
                            ] do
                            test $"the %A{column} column of a %s{name} order" {
                                ord |> one |> markedBy column |> Expect.equal "its own variables" (unnamed exp)
                            }

                        test "without items the solution column checks the dose per time of the order" {
                            discontinuous
                            |> withItems [||]
                            |> markedBy Column.Solution
                            |> Expect.equal
                                "the dose quantity and the dose per time, each with its adjusted form"
                                (unnamed [ 5m; 13m; 17m; 19m ])
                        }

                        test "with several items each variable has the name of its item" {
                            once
                            |> two
                            |> markedBy Column.Quantity
                            |> Expect.equal
                                "both items"
                                [| Marked.Item "a", solvedAt 101m; Marked.Item "b", solvedAt 201m |]
                        }

                        test "with several items the dose column names the item of each dose" {
                            discontinuous
                            |> two
                            |> markedBy Column.Dose
                            |> Expect.equal
                                "both doses of both items"
                                [|
                                    Marked.Item "a", solvedAt 104m
                                    Marked.Item "a", solvedAt 103m
                                    Marked.Item "b", solvedAt 204m
                                    Marked.Item "b", solvedAt 203m
                                |]
                        }
                    ]
            ]
