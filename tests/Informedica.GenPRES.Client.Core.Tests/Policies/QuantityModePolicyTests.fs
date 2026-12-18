namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// How the user may move the value of a quantity field: one rule for every order variable.
module QuantityModePolicyTests =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.Policies

    open System
    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models


    let vu vals =
        Order.ValueUnit.create (vals |> Array.map (fun v -> (string v, v))) "mg" "mass" true "nl" ""


    let variable min incr max vals =
        Order.Variable.create
            "test"
            false
            (min |> Option.map (Array.singleton >> vu))
            false
            (incr |> Option.map (Array.singleton >> vu))
            (max |> Option.map (Array.singleton >> vu))
            false
            (vals |> Option.map vu)


    let emptyVar = variable None None None None


    /// An order variable with a defined increment, or none, and its variable.
    let ovar (defIncr: decimal option) var =
        Order.OrderVariable.create "test" (variable None defIncr None None) emptyVar var None IsNormal


    let withIncr = ovar (Some 1m)
    let withoutIncr = ovar None

    let oneVal = variable None None None (Some [| 5m |])
    let twoVals = variable None None None (Some [| 5m; 10m |])
    let range = variable (Some 1m) None (Some 10m) None
    let minOnly = variable (Some 1m) None None None
    let maxOnly = variable None None (Some 10m) None


    let solvedVar = oneVal |> withIncr
    let unsolvedVar = twoVals |> withIncr


    let dose qty =
        Order.Dose.create qty solvedVar solvedVar solvedVar solvedVar solvedVar solvedVar solvedVar


    let cmp orbQty =
        Order.Component.create
            "c"
            "c"
            "form"
            solvedVar
            orbQty
            solvedVar
            solvedVar
            solvedVar
            solvedVar
            solvedVar
            (dose solvedVar)
            [||]
            [||]


    /// A discontinuous order whose component orderable quantities and dose quantity are given.
    let order (cmpQtys: OrderVariable list) doseQty =
        let orb =
            Order.Orderable.create
                "o"
                solvedVar
                solvedVar
                solvedVar
                solvedVar
                solvedVar
                (dose doseQty)
                (cmpQtys |> List.map cmp |> List.toArray)

        let schedule = Order.Prescription.create false false false true false solvedVar solvedVar

        Order.create "id" solvedVar orb schedule "or" solvedVar DateTime.MinValue None


    let openVar = minOnly |> withIncr
    let boundedVar = range |> withIncr


    /// A continuous order with one component whose orderable quantity is qty, an orderable quantity and a dose
    /// quantity qty, and the rate given.
    let continuousOrder rate qty =
        let dose = Order.Dose.create qty solvedVar rate solvedVar solvedVar solvedVar solvedVar solvedVar
        let orb = Order.Orderable.create "o" qty solvedVar solvedVar solvedVar solvedVar dose [| cmp qty |]
        let schedule = Order.Prescription.create false false true false false (emptyVar |> withoutIncr) openVar

        Order.create "id" solvedVar orb schedule "or" solvedVar DateTime.MinValue None


    [<Tests>]
    let tests =
        testList
            "QuantityModePolicy"
            [
                testList
                    "decide"
                    [
                        test "more than one value is Selectable, whatever the rest" {
                            for canStep, allSolved in [ true, true; true, false; false, true; false, false ] do
                                twoVals
                                |> withIncr
                                |> QuantityModePolicy.decide canStep allSolved
                                |> Expect.equal "should be Selectable" QuantityModePolicy.Mode.Selectable
                        }

                        test "one value that can step, all solved and an increment is Stepable" {
                            oneVal
                            |> withIncr
                            |> QuantityModePolicy.decide true true
                            |> Expect.equal "should be Stepable" QuantityModePolicy.Mode.Stepable
                        }

                        test "one value with dependents unsolved is Fixed" {
                            oneVal
                            |> withIncr
                            |> QuantityModePolicy.decide true false
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "one value without a defined increment is Fixed" {
                            oneVal
                            |> withoutIncr
                            |> QuantityModePolicy.decide true true
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "one value that cannot step is Fixed" {
                            oneVal
                            |> withIncr
                            |> QuantityModePolicy.decide false true
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "no value with a max and an increment that can step is Navigable" {
                            range
                            |> withIncr
                            |> QuantityModePolicy.decide true false
                            |> Expect.equal "should be Navigable" QuantityModePolicy.Mode.Navigable
                        }

                        test "no value with a navigable range that cannot step is Selectable" {
                            range
                            |> withIncr
                            |> QuantityModePolicy.decide false false
                            |> Expect.equal "should be Selectable" QuantityModePolicy.Mode.Selectable
                        }

                        test "no value with a range but no increment that can step is Fixed" {
                            range
                            |> withoutIncr
                            |> QuantityModePolicy.decide true false
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "no value with only a min and an increment that can step is Fixed" {
                            minOnly
                            |> withIncr
                            |> QuantityModePolicy.decide true false
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "no value with only a max but no increment that can step is Fixed" {
                            maxOnly
                            |> withoutIncr
                            |> QuantityModePolicy.decide true false
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "no value and no bounds that can step is Selectable" {
                            emptyVar
                            |> withIncr
                            |> QuantityModePolicy.decide true true
                            |> Expect.equal "should be Selectable" QuantityModePolicy.Mode.Selectable
                        }

                        test "no value and no bounds that cannot step is Selectable" {
                            emptyVar
                            |> withoutIncr
                            |> QuantityModePolicy.decide false false
                            |> Expect.equal "should be Selectable" QuantityModePolicy.Mode.Selectable
                        }
                    ]

                testList
                    "canStep"
                    [
                        test "component quantity, dose rate and frequency can step" {
                            let ord = order [ unsolvedVar ] unsolvedVar

                            [
                                QuantityModePolicy.Field.ComponentQuantity
                                QuantityModePolicy.Field.DoseRate
                                QuantityModePolicy.Field.Frequency
                            ]
                            |> List.forall (fun field -> ord |> QuantityModePolicy.canStep field)
                            |> Expect.isTrue "should all step"
                        }

                        test "any other field cannot step" {
                            order [ solvedVar ] solvedVar
                            |> QuantityModePolicy.canStep QuantityModePolicy.Field.Other
                            |> Expect.isFalse "should not step"
                        }

                        test "dose quantity steps when every component quantity holds one value" {
                            order [ solvedVar; solvedVar ] unsolvedVar
                            |> QuantityModePolicy.canStep QuantityModePolicy.Field.DoseQuantity
                            |> Expect.isTrue "should step"
                        }

                        test "dose quantity cannot step when a component quantity holds several values" {
                            order [ solvedVar; unsolvedVar ] unsolvedVar
                            |> QuantityModePolicy.canStep QuantityModePolicy.Field.DoseQuantity
                            |> Expect.isFalse "should not step"
                        }
                    ]

                testList
                    "decideFor"
                    [
                        test "a solved order steps its dose quantity" {
                            let ord = order [ solvedVar ] solvedVar

                            ord.Orderable.Dose.Quantity
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseQuantity ord
                            |> Expect.equal "should be Stepable" QuantityModePolicy.Mode.Stepable
                        }

                        test "an unsolved order fixes a single dose quantity" {
                            let ord = order [ unsolvedVar ] solvedVar

                            ord.Orderable.Dose.Quantity
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseQuantity ord
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test
                            "a component quantity with several values is Selectable while the preparation is not solved" {
                            let ord = order [ unsolvedVar ] solvedVar

                            ord.Orderable.Components[0].OrderableQuantity
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.ComponentQuantity ord
                            |> Expect.equal "should be Selectable" QuantityModePolicy.Mode.Selectable
                        }
                    ]

                testList
                    "a continuous order"
                    [
                        test "is solved with a single rate and quantities without values and without a maximum" {
                            continuousOrder solvedVar openVar
                            |> OrderDisplay.isSolved
                            |> Expect.isTrue "should be solved"
                        }

                        test "is solved with a single rate and single quantities" {
                            continuousOrder solvedVar solvedVar
                            |> OrderDisplay.isSolved
                            |> Expect.isTrue "should be solved"
                        }

                        test "is not solved with a rate range" {
                            continuousOrder boundedVar openVar
                            |> OrderDisplay.isSolved
                            |> Expect.isFalse "should not be solved"
                        }

                        test "is not solved with quantities that have a maximum" {
                            continuousOrder solvedVar boundedVar
                            |> OrderDisplay.isSolved
                            |> Expect.isFalse "should not be solved"
                        }

                        test "is not solved with quantities that have several values" {
                            continuousOrder solvedVar unsolvedVar
                            |> OrderDisplay.isSolved
                            |> Expect.isFalse "should not be solved"
                        }

                        test "a rate range is Fixed while the component quantity has several values" {
                            let ord = continuousOrder boundedVar unsolvedVar

                            ord.Orderable.Dose.Rate
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseRate ord
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "a rate with several values is Fixed while the component quantity has several values" {
                            let ord = continuousOrder unsolvedVar unsolvedVar

                            ord.Orderable.Dose.Rate
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseRate ord
                            |> Expect.equal "should be Fixed" QuantityModePolicy.Mode.Fixed
                        }

                        test "a rate range is Navigable once the preparation is solved" {
                            let ord = continuousOrder boundedVar openVar

                            ord.Orderable.Dose.Rate
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseRate ord
                            |> Expect.equal "should be Navigable" QuantityModePolicy.Mode.Navigable
                        }

                        test "the rate cannot be chosen while the component quantity has several values" {
                            continuousOrder unsolvedVar unsolvedVar
                            |> QuantityModePolicy.canChoose QuantityModePolicy.Field.DoseRate
                            |> Expect.isFalse "should not be choosable"
                        }

                        test "the rate can be chosen once the preparation is solved" {
                            continuousOrder unsolvedVar openVar
                            |> QuantityModePolicy.canChoose QuantityModePolicy.Field.DoseRate
                            |> Expect.isTrue "should be choosable"
                        }

                        test "the component quantity can be chosen while the preparation is not solved" {
                            continuousOrder unsolvedVar unsolvedVar
                            |> QuantityModePolicy.canChoose QuantityModePolicy.Field.ComponentQuantity
                            |> Expect.isTrue "should be choosable"
                        }

                        test "a single rate with an increment is Stepable when the quantities are open" {
                            let ord = continuousOrder solvedVar openVar

                            ord.Orderable.Dose.Rate
                            |> QuantityModePolicy.decideFor QuantityModePolicy.Field.DoseRate ord
                            |> Expect.equal "should be Stepable" QuantityModePolicy.Mode.Stepable
                        }
                    ]
            ]
