/// The values of an order as the pages render them.
module Informedica.GenPRES.Client.Core.Tests.Models.OrderDisplayTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Localization
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Client.Core.Models


/// A value unit with an explicit unit, one value per element
let vu u vals =
    Order.ValueUnit.create (vals |> Array.map (fun v -> (string v, v))) u "mass" true "nl" ""

/// A variable with a single value
let valVar u v =
    Order.Variable.create "test" false None false None None false (vu u [| v |] |> Some)

/// A variable with several values
let valsVar u vals =
    Order.Variable.create "test" false None false None None false (vu u vals |> Some)

/// A variable with a min and a max, i.e. an unnarrowed range
let rangeVar u min max =
    Order.Variable.create "test" false (vu u [| min |] |> Some) false None (vu u [| max |] |> Some) false None

let emptyVar = Order.Variable.create "test" false None false None None false None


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


/// An order variable with the variable var.
let orderVar var =
    Order.OrderVariable.create "test" emptyVar emptyVar var None IsNormal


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
