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

    /// A context with the order, linked to the context that contextOf makes.
    let linkedOf (ord: Order) =
        { contextOf ord with
            Id = "c-2"
            LinkedTo = Some "c-1"
        }

    /// The context with its order not calculated on the current patient data.
    let notCalculated (ctx: OrderContext) =
        { ctx with
            Scenarios =
                ctx.Scenarios
                |> Array.map (fun sc -> { sc with Notices = [ ScenarioNotice.NotRecalculated ] })
        }

    /// The plan of the contexts.
    let planOfAll contexts =
        Informedica.GenPRES.Shared.Models.OrderPlan.create patient contexts

    /// The plan of the context alone.
    let planOf ctx = planOfAll [| ctx |]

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
            ComponentConcentration = solvedAt (n + 8m)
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
                            let main = contextOf discontinuous
                            let linked = linkedOf discontinuous

                            stepable (planOfAll [| main; linked |]) main Column.Frequency
                            |> Expect.equal "steps on a calculated plan" steppingFrequency

                            stepable (planOfAll [| notCalculated main; linked |]) (notCalculated main) Column.Frequency
                            |> Expect.isNone "locked by itself"

                            stepable (planOfAll [| main; notCalculated linked |]) main Column.Frequency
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
                    "doseCell"
                    [
                        let cellOf ord =
                            let ctx = contextOf ord
                            doseCell (planOf ctx) ctx

                        let additional = { item "water" 300m with IsAdditional = true }

                        for name, ord, exp in
                            [
                                "once", once, 102m
                                "once timed", onceTimed, 102m
                                "discontinuous", discontinuous, 104m
                                "timed", timed, 104m
                                "continuous", continuous, 106m
                            ] do
                            test $"one dosed item of a %s{name} order steps its adjusted dose" {
                                match ord |> withItems [| item "a" 100m; additional |] |> cellOf with
                                | DoseCell.Step(step, dose) ->
                                    step.Derived |> Expect.equal "the dose the cell shows" exp
                                    dose |> Expect.equal "the order variable of that dose" (solvedAt exp)
                                | cell -> failtest $"the cell should step, but is %A{cell}"
                            }

                        test "without an adjusted dose the dose itself steps" {
                            let empty = QuantityModePolicyTests.emptyVar |> QuantityModePolicyTests.withoutIncr
                            let notAdjusted = { item "a" 100m with Item.Dose.PerTimeAdjust = empty }

                            match discontinuous |> withItems [| notAdjusted |] |> cellOf with
                            | DoseCell.Step(step, dose) ->
                                step.Derived |> Expect.equal "the dose per time" 103m
                                dose |> Expect.equal "the order variable of the dose per time" (solvedAt 103m)
                            | cell -> failtest $"the cell should step, but is %A{cell}"
                        }

                        test "several dosed items open the order" {
                            discontinuous
                            |> two
                            |> cellOf
                            |> Expect.equal "the user chooses the item" DoseCell.OpenOrder
                        }

                        test "an order without items, or not solved, shows text" {
                            [
                                discontinuous |> withItems [||]
                                { one discontinuous with Order.Orderable.Dose.Quantity = unsolvedVar }
                                { two discontinuous with Order.Orderable.Dose.Quantity = unsolvedVar }
                            ]
                            |> List.map cellOf
                            |> Expect.equal "nothing to step" [ DoseCell.Text; DoseCell.Text; DoseCell.Text ]
                        }

                        test "an order locked, by itself or by its group, shows text" {
                            let main = discontinuous |> one |> contextOf
                            let linked = discontinuous |> one |> linkedOf

                            doseCell (planOfAll [| notCalculated main; linked |]) (notCalculated main)
                            |> Expect.equal "locked by itself" DoseCell.Text

                            doseCell (planOfAll [| main; notCalculated linked |]) main
                            |> Expect.equal "locked by its group" DoseCell.Text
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

                        // every value has four significant digits, so a rounded value shows; the orderable
                        // values are made by at, with or without an increment
                        let precise at (ord: Order) =
                            let a = item "a" 100m

                            let dose =
                                { a.Dose with
                                    Quantity = solvedAt 54.54m
                                    PerTimeAdjust = solvedAt 65.67m
                                    RateAdjust = solvedAt 76.76m
                                }

                            let ord =
                                ord
                                |> withItems
                                    [|
                                        { a with
                                            OrderableQuantity = solvedAt 87.87m
                                            Dose = dose
                                        }
                                    |]

                            { ord with
                                Order.Orderable.Dose.Quantity = at 16.94m
                                Order.Orderable.Dose.Rate = at 127.9m
                                Order.Orderable.OrderableQuantity = at 38.94m
                            }

                        // a solved order variable without an increment
                        let unsteppedAt (v: decimal) =
                            QuantityModePolicyTests.variable None None None (Some [| v |])
                            |> QuantityModePolicyTests.withoutIncr

                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Quantity, "54,5 mg"
                                "discontinuous", discontinuous, Column.Dose, "65,7 mg"
                                "continuous", continuous, Column.Quantity, "87,9 mg"
                                "continuous", continuous, Column.Dose, "76,8 mg"
                            ] do
                            test
                                $"the item value in the %A{column} column of a %s{name} order has three significant digits" {
                                ord
                                |> precise solvedAt
                                |> textOf Dutch column
                                |> Expect.equal "the rounded value" exp
                            }

                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Solution, "16,94 mg"
                                "continuous", continuous, Column.Frequency, "127,9 mg"
                                "continuous", continuous, Column.Solution, "38,94 mg"
                            ] do
                            test
                                $"the orderable value with an increment in the %A{column} column of a %s{name} order has all decimals" {
                                ord
                                |> precise solvedAt
                                |> textOf Dutch column
                                |> Expect.equal "the exact value" exp
                            }

                        for name, ord, column, exp in
                            [
                                "discontinuous", discontinuous, Column.Solution, "16,9 mg"
                                "continuous", continuous, Column.Solution, "38,9 mg"
                            ] do
                            test
                                $"the orderable value without an increment in the %A{column} column of a %s{name} order has three significant digits" {
                                ord
                                |> precise unsteppedAt
                                |> textOf Dutch column
                                |> Expect.equal "the rounded value" exp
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

                        // the solution column also checks the preparation, and the dose column of an order with an
                        // administration time the item rates, which other tests cover
                        let shownBy column ord =
                            let marks = ord |> markedBy column
                            let onlyShown = Array.filter (fst >> (=) Marked.Shown)

                            match column with
                            | Column.Solution -> marks |> onlyShown
                            | Column.Dose when ord.Schedule.IsTimed || ord.Schedule.IsOnceTimed -> marks |> onlyShown
                            | _ -> marks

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
                                ord |> one |> shownBy column |> Expect.equal "its own variables" (unnamed exp)
                            }

                        test "without items the solution column checks the dose per time of the order" {
                            discontinuous
                            |> withItems [||]
                            |> shownBy Column.Solution
                            |> Expect.equal
                                "the dose quantity and the dose per time, each with its adjusted form"
                                (unnamed [ 5m; 13m; 17m; 19m ])
                        }

                        // The marks with a raised level in a column, each with its level.
                        let raisedMarks column (ord: Order) =
                            ord
                            |> markedBy column
                            |> Array.filter (fun (_, ovar) -> ovar.Level <> IsNormal)
                            |> Array.map (fun (about, ovar) -> about, ovar.Level)

                        let marksOf name exp (ord: Order) =
                            ord |> one |> raisedMarks Column.Solution |> Expect.equal name exp

                        let raised level (ovar: OrderVariable) = { ovar with Level = level }

                        test "the total quantity of the preparation marks the solution column" {
                            { discontinuous with
                                Order.Orderable.OrderableQuantity = orderableQuantity |> raised IsCaution
                            }
                            |> marksOf "a caution" [| Marked.Total, IsCaution |]
                        }

                        for name, ord in [ "timed", timed; "once timed", onceTimed ] do
                            test $"the time and the rate of a %s{name} order mark the solution column as caution" {
                                { ord with
                                    Order.Schedule.Time = solvedVar |> raised IsCaution
                                    Order.Orderable.Dose.Rate = doseRate |> raised IsAlert
                                }
                                |> marksOf "two cautions" [| Marked.Time, IsCaution; Marked.Rate, IsCaution |]
                            }

                        for name, ord in [ "discontinuous", discontinuous; "timed", timed; "once", once ] do
                            test $"the quantity of an item in the preparation of a %s{name} order keeps its warning" {
                                let item = { item "a" 100m with OrderableQuantity = solvedVar |> raised IsWarning }

                                ord
                                |> withItems [| item |]
                                |> raisedMarks Column.Solution
                                |> Expect.equal "a warning" [| Marked.Quantity "a", IsWarning |]
                            }

                        for name, ord in [ "timed", timed; "once timed", onceTimed ] do
                            test $"the dose rate of an item of a %s{name} order marks the dose column with its level" {
                                let item = { item "a" 100m with Item.Dose.Rate = solvedAt 105m |> raised IsAlert }

                                ord
                                |> withItems [| item |]
                                |> raisedMarks Column.Dose
                                |> Expect.equal "an alert about the rate of item a" [| Marked.ItemRate "a", IsAlert |]
                            }

                        test "the dose column of a timed order checks the adjusted dose rate of each item" {
                            timed
                            |> two
                            |> markedBy Column.Dose
                            |> Array.filter (fst >> isShown >> not)
                            |> Expect.equal
                                "the adjusted dose rate and the dose rate of each item"
                                [|
                                    Marked.ItemRate "a", solvedAt 106m
                                    Marked.ItemRate "a", solvedAt 105m
                                    Marked.ItemRate "b", solvedAt 206m
                                    Marked.ItemRate "b", solvedAt 205m
                                |]
                        }

                        test "the dose column checks no rate of an additional item or of another component" {
                            let cmp = timed.Orderable.Components[0]
                            let water = { item "water" 200m with IsAdditional = true }

                            { timed with
                                Order.Orderable.Components =
                                    [|
                                        { cmp with Items = [| item "a" 100m; water |] }
                                        { cmp with Items = [| item "b" 300m |] }
                                    |]
                            }
                            |> markedBy Column.Dose
                            |> Expect.equal
                                "the doses and the rates of item a"
                                [|
                                    Marked.Shown, solvedAt 104m
                                    Marked.Shown, solvedAt 103m
                                    Marked.ItemRate "a", solvedAt 106m
                                    Marked.ItemRate "a", solvedAt 105m
                                |]
                        }

                        test "the time and the rate of an order without an administration time are not marked" {
                            { discontinuous with
                                Order.Schedule.Time = solvedVar |> raised IsCaution
                                Order.Orderable.Dose.Rate = doseRate |> raised IsAlert
                            }
                            |> marksOf "no marks" [||]
                        }

                        test "the quantity of an additional item in the preparation is not marked" {
                            let water =
                                { item "water" 200m with
                                    IsAdditional = true
                                    OrderableQuantity = solvedVar |> raised IsWarning
                                }

                            discontinuous
                            |> withItems [| item "a" 100m; water |]
                            |> raisedMarks Column.Solution
                            |> Expect.isEmpty "no marks"
                        }

                        for name, ord in [ "discontinuous", discontinuous; "continuous", continuous ] do
                            test $"the caution of a component marks the solution column of a %s{name} order" {
                                let cmp = ord.Orderable.Components[0]

                                { ord with
                                    Order.Orderable.Components =
                                        [| { cmp with OrderableQuantity = solvedVar |> raised IsCaution } |]
                                }
                                |> marksOf "a caution" [| Marked.Quantity cmp.Name, IsCaution |]
                            }

                        test "the administration time of a continuous order marks the solution column" {
                            { continuous with Order.Schedule.Time = solvedVar |> raised IsCaution }
                            |> marksOf "a caution" [| Marked.Time, IsCaution |]
                        }

                        test "only the value the cell shows takes the colour of its mark" {
                            [
                                Marked.Shown
                                Marked.Item "a"
                                Marked.Time
                                Marked.Rate
                                Marked.ItemRate "a"
                                Marked.Total
                                Marked.Quantity "a"
                                Marked.Concentration "a"
                            ]
                            |> List.filter isShown
                            |> Expect.equal "the value and the value of an item" [ Marked.Shown; Marked.Item "a" ]
                        }

                        test "a continuous order marks the items of the other components in the solution column" {
                            let cmp = continuous.Orderable.Components[0]
                            let withItem name = { cmp with Items = [| item name 100m |] }

                            { continuous with Order.Orderable.Components = [| withItem "a"; withItem "b" |] }
                            |> markedBy Column.Solution
                            |> Expect.equal
                                "not the first component"
                                [|
                                    Marked.Shown, orderableQuantity
                                    Marked.Quantity "b", solvedAt 107m
                                    Marked.Time, continuous.Schedule.Time
                                |]
                        }

                        test "a component whose limits do not show the reason is marked by its quantity" {
                            let cmp = discontinuous.Orderable.Components[0]

                            { cmp with OrderableQuantity = solvedVar |> raised IsCaution }
                            |> componentCautions
                            |> Array.map (fun (about, ovar) -> about, ovar.Level)
                            |> Expect.equal "the quantity" [| Marked.Quantity cmp.Name, IsCaution |]
                        }

                        test "a concentration outside its limits is what the caution is about" {
                            let cmp = discontinuous.Orderable.Components[0]
                            let limit = QuantityModePolicyTests.variable None None None (Some [| 5m |])

                            let concentration =
                                { solvedAt 9m with
                                    DefinedConstraints =
                                        { limit with
                                            Vals = None
                                            Max = limit.Vals
                                            MaxIncl = true
                                        }
                                }

                            { cmp with
                                OrderableQuantity = solvedVar |> raised IsCaution
                                Items = [| { item "a" 100m with OrderableConcentration = concentration } |]
                            }
                            |> componentCautions
                            |> Array.map (fun (about, ovar) -> about, ovar.Level)
                            |> Expect.equal "the concentration of the item" [| Marked.Concentration "a", IsCaution |]
                        }

                        test "a component within its limits gives no caution" {
                            discontinuous.Orderable.Components[0]
                            |> componentCautions
                            |> Expect.isEmpty "nothing to mark"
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
