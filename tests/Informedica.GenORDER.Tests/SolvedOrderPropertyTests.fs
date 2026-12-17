/// The property that no variable of an order holds 0 or a negative value after any sequence of order actions,
/// over generated orders and generated sequences of actions.
module SolvedOrderPropertyTests

open FsCheck
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

module Name = Informedica.GenSolver.Lib.Variable.Name
module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange


/// The solved fixtures by name.
let orders = lazy (Tests.RecipeTests.solvedFixtures.Value |> Map.ofList)


/// Generates how a value is selected: the min, the max, the median, a percentile, one of the first values or a
/// step of up to three increments either way.
let choiceGen =
    Gen.oneof
        [
            Gen.constant Choice.Min
            Gen.constant Choice.Max
            Gen.constant Choice.Median
            Gen.choose (0, 100) |> Gen.map Choice.Percentile
            Gen.choose (0, 5) |> Gen.map Choice.Nth
            Gen.map2
                (fun n incr -> Choice.Step(n, incr))
                (Gen.choose (-3, 3))
                (Gen.elements [ StepIncrement.Defined; StepIncrement.Calculated ])
        ]


/// Generates an action on the order ord: a reset, values, a readjust, or a set or recalculation of one of the
/// variables of ord.
let actionGen ord =
    let refs = ord |> Tests.ReferenceTests.allRefs

    Gen.frequency
        [
            1, Gen.constant OrderAction.Reset
            1, Gen.constant OrderAction.CalcValues
            1, Gen.constant OrderAction.Readjust
            4, Gen.map2 (fun r c -> OrderAction.Set(r, c)) (Gen.elements refs) choiceGen
            2, Gen.elements refs |> Gen.map OrderAction.ReCalc
        ]


/// Generates the name of a solved fixture with one to five actions on its order.
let scenarioGen =
    gen {
        let! name = orders.Value |> Map.keys |> List.ofSeq |> Gen.elements
        let! n = Gen.choose (1, 5)
        let! actions = orders.Value[name] |> actionGen |> Gen.listOfLength n
        return name, actions
    }


/// Checks whether every value the variable allows is above 0: every value of a list, or the minimum of a range,
/// which must be above 0 or an exclusive 0.
let isPositive (ovar: OrderVariable) =
    let vr = ovar.Variable.Values

    match vr |> ValueRange.getValSet with
    | Some vs ->
        vs
        |> ValueRange.ValueSet.toValueUnit
        |> ValueUnit.getValue
        |> Array.forall (fun v -> v > 0N)
    | None ->
        match vr |> ValueRange.getMin |> Option.map ValueRange.Minimum.toBoolValueUnit with
        | Some(incl, vu) ->
            let v = vu |> ValueUnit.getValue |> Array.min
            v > 0N || (v = 0N && not incl)
        | None -> false


/// The names of the variables of the order that allow 0 or a negative value.
let notPositive ord =
    ord
    |> Order.toOrdVars
    |> List.filter (isPositive >> not)
    |> List.map (_.Variable.Name >> Name.toString)


/// Runs the actions in turn on the order of the fixture name and returns, per action that succeeds, the action
/// with the variables that allow 0 or a negative value. A failed action leaves the order as it was.
let failures (name, actions) =
    ((orders.Value[name], []), actions)
    ||> List.fold (fun (ord, fails) action ->
        match
            ord
            |> OrderProcessor.OrderAction.run Order.ValueCaps.defaults OrderLogging.noOp [ action ]
        with
        | Ok next ->
            match next |> notPositive with
            | [] -> next, fails
            | names -> next, (action, names) :: fails
        | Error _ -> ord, fails
    )
    |> snd
    |> List.rev


let config = { FsCheckConfig.defaultConfig with maxTest = 100 }


[<Tests>]
let tests =
    testList
        "a solved order holds positive values only"
        [
            test "every solved fixture holds positive values only" {
                orders.Value
                |> Map.toList
                |> List.collect (fun (name, ord) -> ord |> notPositive |> List.map (fun n -> $"%s{name}: %s{n}"))
                |> Expect.isEmpty "no variable allows 0"
            }

            testPropertyWithConfig config "no action leaves a variable that allows 0 or a negative value"
            <| Prop.forAll (Arb.fromGen scenarioGen) (fun scenario -> scenario |> failures |> List.isEmpty)
        ]
