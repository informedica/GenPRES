/// The values of an order as the pages render them.
module Informedica.GenPRES.Client.Core.Tests.Models.OrderDisplayTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Localization
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures.Variables
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures.PreparationFixtures


[<Tests>]
let tests =
    testList
        "Variable renderValues"
        [

            // https://github.com/informedica/GenPRES/issues/485
            test "two items with a range each are rendered as two ranges" {
                let exp = "91,7-104 / 9,17-10,4 mg/kg/dag"

                [| rangeVar "mg/kg/dag" 91.7m 104m; rangeVar "mg/kg/dag" 9.17m 10.4m |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "three items with a range each are rendered as three ranges" {
                let exp = "1-2 / 3-4 / 5-6 mg"

                [| rangeVar "mg" 1m 2m; rangeVar "mg" 3m 4m; rangeVar "mg" 5m 6m |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "two items with a single value are slash separated" {
                let exp = "10/5 mg"

                [| valVar "mg" 10m; valVar "mg" 5m |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "one item with a range is rendered as a range" {
                let exp = "10-20 mg"

                [| rangeVar "mg" 10m 20m |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "one item with a single value is rendered as that value" {
                let exp = "500 mg"

                [| valVar "mg" 500m |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "an empty variable renders as an empty string" {
                [| emptyVar |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal "should render as an empty string" ""
            }

            test "an empty variable is skipped" {
                let exp = "10 mg"

                [| valVar "mg" 10m; emptyVar |]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal $"should render as {exp}" exp
            }

            test "no variables render as an empty string" {
                [||]
                |> OrderDisplay.Variable.renderValues Dutch 3
                |> Expect.equal "should render as an empty string" ""
            }
        ]


[<Tests>]
let renderValueTests =
    testList
        "Variable renderValue"
        [
            test "a single value has a decimal comma" {
                valVar "mg/kg" 6.9m
                |> OrderDisplay.Variable.renderValue Dutch 3
                |> Expect.equal "should render as 6,9 mg/kg" "6,9 mg/kg"
            }

            test "a range has a decimal comma in the minimum and the maximum" {
                rangeVar "mL/uur" 0.7m 1.25m
                |> OrderDisplay.Variable.renderValue Dutch 3
                |> Expect.equal "should render as 0,7 - 1,25 mL/uur" "0,7 - 1,25 mL/uur"
            }

            test "a value in English has a decimal point" {
                valVar "mg/kg" 6.9m
                |> OrderDisplay.Variable.renderValue English 3
                |> Expect.equal "should render as 6.9 mg/kg" "6.9 mg/kg"
            }

            test "several values are rendered as the lowest and the highest value" {
                valsVar "mg" [| 2.5m; 10.5m; 1.5m |]
                |> OrderDisplay.Variable.renderValue Dutch 3
                |> Expect.equal "should render as 1,5 - 10,5 mg" "1,5 - 10,5 mg"
            }
        ]


[<Tests>]
let displayStringTests =
    testList
        "OrderVariable displayString"
        [
            test "a value in Dutch has a decimal comma and the unit" {
                valVar "mL/uur" 4.1666m
                |> orderVar
                |> OrderDisplay.OrderVariable.displayString Dutch 3
                |> Expect.equal "three significant digits" "4,17 mL/uur"
            }

            test "a value in English has a decimal point" {
                valVar "mL/hour" 4.1666m
                |> orderVar
                |> OrderDisplay.OrderVariable.displayString English 3
                |> Expect.equal "three significant digits" "4.17 mL/hour"
            }

            test "a value with precision 2 has two significant digits" {
                valVar "mL/uur" 4.1666m
                |> orderVar
                |> OrderDisplay.OrderVariable.displayString Dutch 2
                |> Expect.equal "two significant digits" "4,2 mL/uur"
            }

            test "a variable without values gives an empty string" {
                emptyVar
                |> orderVar
                |> OrderDisplay.OrderVariable.displayString Dutch 3
                |> Expect.equal "no text" ""
            }
        ]


/// The variable with a minimum and a maximum and the increment incr.
let rangeWithIncr u incr min max = { rangeVar u min max with Incr = vu u [| incr |] |> Some }


/// An order variable with the variable var and a defined increment, or none.
let constrainedVar incr var =
    let defined =
        incr
        |> Option.map (fun i -> { emptyVar with Incr = vu "mg" [| i |] |> Some })
        |> Option.defaultValue emptyVar

    Order.OrderVariable.create "test" defined emptyVar var None IsNormal


/// Renders the variable of an order variable with the precision of the order variable.
let renderWithPrecision (ovar: OrderVariable) =
    ovar.Variable
    |> OrderDisplay.Variable.renderValue Dutch (ovar |> OrderDisplay.OrderVariable.precision)


[<Tests>]
let precisionTests =
    testList
        "OrderVariable precision"
        [
            test "an order variable with a defined increment shows all decimals" {
                valVar "mg" 16.94m
                |> constrainedVar (Some 0.01m)
                |> OrderDisplay.OrderVariable.precision
                |> Expect.equal "all decimals" -1
            }

            test "an order variable with an increment of its own shows all decimals" {
                rangeWithIncr "mL/uur" 0.1m 0.1m 12.5m
                |> constrainedVar None
                |> OrderDisplay.OrderVariable.precision
                |> Expect.equal "all decimals" -1
            }

            test "an order variable without an increment shows three significant digits" {
                rangeVar "mL" (25m / 6m) 12.5m
                |> constrainedVar None
                |> OrderDisplay.OrderVariable.precision
                |> Expect.equal "three digits" 3
            }

            test "an order variable with an increment of 1/8 shows all decimals" {
                valVar "mL" 0.375m
                |> constrainedVar (Some 0.125m)
                |> OrderDisplay.OrderVariable.precision
                |> Expect.equal "all decimals" -1
            }

            test "an order variable with an increment of 1/3 shows three significant digits" {
                // the server sends 1/3 as a decimal from a float
                valVar "mL" 7.33333333333333m
                |> constrainedVar (Some 0.333333333333333m)
                |> OrderDisplay.OrderVariable.precision
                |> Expect.equal "three digits" 3
            }

            test "a value with an increment of 1/3 has three significant digits" {
                valVar "mL" 7.33333333333333m
                |> constrainedVar (Some 0.333333333333333m)
                |> renderWithPrecision
                |> Expect.equal "the rounded value" "7,33 mL"
            }

            test "a value with an increment is shown in full" {
                valVar "mg" 16.94m
                |> constrainedVar (Some 0.01m)
                |> renderWithPrecision
                |> Expect.equal "the exact value" "16,94 mg"
            }

            test "a range with an increment is shown in full" {
                rangeVar "mg" 0.25m 12.75m
                |> constrainedVar (Some 0.25m)
                |> renderWithPrecision
                |> Expect.equal "the exact range" "0,25 - 12,75 mg"
            }

            test "a range without an increment has three significant digits" {
                rangeVar "mL" (25m / 6m) 12.5m
                |> constrainedVar None
                |> renderWithPrecision
                |> Expect.equal "the rounded range" "4,17 - 12,5 mL"
            }
        ]


[<Tests>]
let valueTextsTests =
    testList
        "OrderVariable valueTexts"
        [
            test "the values keep their keys and get a text with the unit" {
                valsVar "mg" [| 1.5m; 2.26m |]
                |> orderVar
                |> OrderDisplay.OrderVariable.valueTexts Dutch 2
                |> Expect.equal "a text per value" [| "1.5", "1,5 mg"; "2.26", "2,3 mg" |]
            }

            test "a range without values is one text with the key range" {
                rangeVar "mg" 1m 4m
                |> orderVar
                |> OrderDisplay.OrderVariable.valueTexts Dutch 3
                |> Expect.equal "the range" [| "range", "1 - 4 mg" |]
            }

            test "a variable without values and range has no texts" {
                emptyVar
                |> orderVar
                |> OrderDisplay.OrderVariable.valueTexts Dutch 3
                |> Expect.isEmpty "no texts"
            }

            test "the values with an increment are shown in full" {
                valsVar "mg" [| 16.94m; 33.88m |]
                |> constrainedVar (Some 0.01m)
                |> OrderDisplay.OrderVariable.valueTextsByIncrement Dutch
                |> Array.map snd
                |> Expect.equal "the exact values" [| "16,94 mg"; "33,88 mg" |]
            }

            test "the range without an increment has three significant digits" {
                rangeVar "mL" (25m / 6m) 12.5m
                |> constrainedVar None
                |> OrderDisplay.OrderVariable.valueTextsByIncrement Dutch
                |> Expect.equal "the rounded range" [| "range", "4,17 - 12,5 mL" |]
            }
        ]


[<Tests>]
let hasValsOrRangeTests =
    testList
        "OrderVariable hasValsOrRange"
        [
            test "a minimum and a maximum without values are a range" {
                rangeVar "mg" 1m 4m
                |> orderVar
                |> OrderDisplay.OrderVariable.hasValsOrRange
                |> Expect.isTrue "should be a range"
            }

            test "a minimum without a maximum is no range" {
                let var = rangeVar "mg" 1m 4m
                { var with Max = None }
                |> orderVar
                |> OrderDisplay.OrderVariable.hasValsOrRange
                |> Expect.isFalse "should not be a range"
            }
        ]


[<Tests>]
let hasToBeChosenTests =
    testList
        "OrderVariable hasToBeChosen"
        [
            for name, ovar, exp in
                [
                    "a single value", solved, false
                    "several values", several, true
                    "a range without values", withMaximum, true
                    "no values and no range", noRate, false
                ] do
                test $"%s{name}: %b{exp}" {
                    ovar
                    |> OrderDisplay.OrderVariable.hasToBeChosen
                    |> Expect.equal "whether the variable still has to be chosen" exp
                }
        ]


let perDayValues vu =
    vu
    |> OrderDisplay.perDay
    |> Option.map (fun day -> day.Value |> Array.map snd, day.Unit)


[<Tests>]
let perDayTests =
    testList
        "perDay"
        [
            test "a single value per uur gives 24 times the value per dag" {
                vu "mL/uur" [| 6.2m |]
                |> perDayValues
                |> Expect.equal "should be 148.8 mL/dag" (Some([| 148.8m |], "mL/dag"))
            }

            test "a single value per kg per hour gives 24 times the value per kg per day" {
                vu "mL/kg/hour" [| 2m |]
                |> perDayValues
                |> Expect.equal "should be 48 mL/kg/day" (Some([| 48m |], "mL/kg/day"))
            }

            test "several values give none" {
                vu "mL/uur" [| 1m; 2m |] |> perDayValues |> Expect.isNone "should be none"
            }

            test "no values give none" { vu "mL/uur" [||] |> perDayValues |> Expect.isNone "should be none" }

            test "a unit not per hour gives none" {
                vu "mL/dag" [| 6m |] |> perDayValues |> Expect.isNone "should be none"
            }
        ]


[<Tests>]
let preparationTests =
    testList
        "isPreparationSolved"
        [
            for name, ord, exp in
                [
                    "a single component quantity and a single item concentration",
                    order [ (solved, [ item solved ]) ],
                    true
                    "a second item with several concentrations",
                    order [ (solved, [ item solved; item several ]) ],
                    false
                    "an additional item with several concentrations",
                    order [ (solved, [ item solved; additional several ]) ],
                    true
                    "a second component quantity with several values",
                    order [ solved, [ item solved ]; several, [ item solved ] ],
                    false
                    "a component quantity of a continuous order without values and without a maximum",
                    order [ (withoutMaximum, [ item solved ]) ] |> continuous,
                    true
                    "a component quantity without values and with a maximum",
                    order [ (withMaximum, [ item solved ]) ],
                    false
                ] do
                test $"%s{name}: %b{exp}" {
                    ord
                    |> OrderDisplay.isPreparationSolved
                    |> Expect.equal "whether the preparation is solved" exp
                }
        ]


[<Tests>]
let itemDoseRateTests =
    testList
        "hasItemDoseRateToChoose"
        [
            for name, ord, exp in
                [
                    "items without a dose rate", order [ (solved, [ item solved ]) ] |> continuous, false
                    "a single dose rate",
                    order [ (solved, [ item solved |> withItemRate solved ]) ] |> continuous,
                    false
                    "a dose rate that is a range",
                    order [ (solved, [ item solved |> withItemRate withMaximum ]) ] |> continuous,
                    true
                    "a dose rate that is a range in a timed order",
                    order [ (solved, [ item solved |> withItemRate withMaximum ]) ] |> timed,
                    false
                ] do
                test $"%s{name}: %b{exp}" {
                    ord
                    |> OrderDisplay.hasItemDoseRateToChoose
                    |> Expect.equal "whether an item dose rate still has to be chosen" exp
                }
        ]


[<Tests>]
let fixedTextsTests =
    testList
        "fixedTexts"
        [
            test "several values with none selected show as one range from the first to the last" {
                [| "1", "1 mL/uur"; "2", "2 mL/uur"; "3", "3 mL/uur" |]
                |> OrderDisplay.fixedTexts None
                |> Expect.equal "should be one range" [| "fixed", "1 mL/uur – 3 mL/uur" |]
            }

            test "several values with one selected stay the values" {
                [| "1", "1 mL/uur"; "2", "2 mL/uur" |]
                |> OrderDisplay.fixedTexts (Some "2")
                |> Expect.equal "should be the values" [| "1", "1 mL/uur"; "2", "2 mL/uur" |]
            }

            test "values with the same text show once" {
                [| "1", "1 mL/uur"; "1.0", "1 mL/uur" |]
                |> OrderDisplay.fixedTexts None
                |> Expect.equal "should be one value" [| "1", "1 mL/uur" |]
            }

            test "a range stays the range" {
                [| "range", "1 - 3 mL/uur" |]
                |> OrderDisplay.fixedTexts None
                |> Expect.equal "should be the range" [| "range", "1 - 3 mL/uur" |]
            }
        ]


[<Tests>]
let labelAndValueTextsTests =
    testList
        "OrderDisplay.OrderVariable label and valueTextsWith"
        [
            test "the label has the unit of the values" {
                valVar "mL" 5m
                |> orderVar
                |> OrderDisplay.OrderVariable.label "dose"
                |> Expect.equal "the name with the unit" "dose (mL)"
            }

            test "without values the label is the name" {
                emptyVar
                |> orderVar
                |> OrderDisplay.OrderVariable.label "dose"
                |> Expect.equal "the name alone" "dose"
            }

            test "the values are written by the format, with the unit" {
                valsVar "mL" [| 0.5m; 10m |]
                |> orderVar
                |> OrderDisplay.OrderVariable.valueTextsWith (NumberText.exact Dutch)
                |> Expect.equal "keys and texts" [| "0.5", "0,5 mL"; "10", "10 mL" |]
            }

            test "a range has no value texts" {
                rangeVar "mL" 1m 10m
                |> orderVar
                |> OrderDisplay.OrderVariable.valueTextsWith (NumberText.exact Dutch)
                |> Expect.isEmpty "no values"
            }
        ]
