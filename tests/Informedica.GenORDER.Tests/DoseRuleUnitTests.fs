/// Tests that the item doses of an order are in the dose unit of the rule after every processing run, whatever the
/// equation that calculated them.
module DoseRuleUnitTests

open Expecto
open Expecto.Flip

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenOrder.Lib


module ValueRange = Variable.ValueRange
module Minimum = ValueRange.Minimum
module Maximum = ValueRange.Maximum
module Increment = ValueRange.Increment
module ValueSet = ValueRange.ValueSet


let private microgHour = Units.Mass.microGram |> ValueUnit.per Units.Time.hour


/// Builds the order of a medication; fails the test when the order cannot be built.
let private toOrder med =
    match med |> Medication.toOrder Scenarios.testStart with
    | Ok ord -> ord
    | Error e -> failtest $"could not build the order: %A{e}"


/// Processes an order with a command; fails the test when processing returns an error.
let private solve cmd ord =
    match ord |> cmd |> OrderProcessor.processPipeline OrderLogging.noOp with
    | Ok ord -> ord
    | Error(_, msgs) -> failtest $"not solved: %A{msgs}"


/// The distinct units of the minimum, increment, maximum and values of a dose variable of the first item.
let private unitsOf getVar (ord: Order) =
    let ovar: OrderVariable =
        ord.Orderable.Components
        |> List.head
        |> _.Items
        |> List.head
        |> _.Dose
        |> getVar

    let vr = ovar.Variable.Values

    [
        vr |> ValueRange.getMin |> Option.map Minimum.toValueUnit
        vr |> ValueRange.getIncr |> Option.map Increment.toValueUnit
        vr |> ValueRange.getMax |> Option.map Maximum.toValueUnit
        vr |> ValueRange.getValSet |> Option.map ValueSet.toValueUnit
    ]
    |> List.choose id
    |> List.map ValueUnit.getUnit
    |> List.distinct


let private rateUnits = unitsOf (_.Rate >> OrderVariable.Rate.toOrdVar)

let private perTimeUnits = unitsOf (_.PerTime >> OrderVariable.PerTime.toOrdVar)


/// The morphine infusion, with a dose rule in microg/kg/uur, after the min and max calculation.
let private morfMinMax () = Scenarios.morfCont |> toOrder |> solve CalcMinMax


/// Removes the defined constraints of the rate and the rate adjust of every item dose.
let private withoutRateConstraints (ord: Order) =
    let clear = OrderVariable.mapConstraints (fun _ -> Constraints.create None None None None)

    { ord with
        Order.Orderable.Components =
            ord.Orderable.Components
            |> List.map (fun c ->
                { c with
                    Items =
                        c.Items
                        |> List.map (fun i ->
                            { i with
                                Item.Dose.Rate = i.Dose.Rate |> OrderVariable.Rate.apply clear
                                Item.Dose.RateAdjust = i.Dose.RateAdjust |> OrderVariable.RateAdjust.apply clear
                            }
                        )
                }
            )
    }


[<Tests>]
let tests =
    testList
        "dose rule unit"
        [
            test "the dose rate after the min and max calculation is in the unit of the rule" {
                morfMinMax () |> rateUnits |> Expect.equal "microg/uur" [ microgHour ]
            }

            test "the dose rate after the value calculation and the solve stays in the unit of the rule" {
                morfMinMax ()
                |> solve CalcValues
                |> solve SolveOrder
                |> rateUnits
                |> Expect.equal "microg/uur" [ microgHour ]
            }

            test "the dose rate after a new weight stays in the unit of the rule" {
                morfMinMax ()
                |> solve CalcValues
                |> solve SolveOrder
                |> solve (fun o -> Readjust(o, ValueUnit.singleWithUnit Units.Weight.kiloGram 20N))
                |> rateUnits
                |> Expect.equal "microg/uur" [ microgHour ]
            }

            test "a dose in the unit of the rule keeps its unit" {
                Scenarios.pcmSupp
                |> toOrder
                |> solve CalcMinMax
                |> solve CalcValues
                |> perTimeUnits
                |> Expect.equal "mg/dag" [ Units.Mass.milliGram |> ValueUnit.per Units.Time.day ]
            }

            test "a dose without defined constraints keeps the unit of the calculation" {
                Scenarios.morfCont
                |> toOrder
                |> withoutRateConstraints
                |> solve CalcMinMax
                |> rateUnits
                |> Expect.equal "mg/uur" [ Units.Mass.milliGram |> ValueUnit.per Units.Time.hour ]
            }
        ]
