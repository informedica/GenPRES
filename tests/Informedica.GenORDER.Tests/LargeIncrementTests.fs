/// The large step of an order variable: the increment it moves by, and the step that uses it.
module LargeIncrementTests

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip


module ValueRange = Variable.ValueRange
module Minimum = ValueRange.Minimum
module Increment = ValueRange.Increment
module ValueSet = ValueRange.ValueSet
module Constraints = OrderVariable.Constraints


let mL = Units.Volume.milliLiter
let mLPerHour = Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour
let mg = Units.Mass.milliGram


/// An order variable with the value v, and with the calculated increment calc and the defined
/// increment def in the unit u when they are given.
let ovarWith u v calc def =
    let incr i =
        i |> Option.map (fun i -> [| i |] |> ValueUnit.withUnit u |> Increment.create)

    let ovar = OrderVariable.createNew ("x" |> Variable.Name.createExc) u

    { ovar with
        CalculatedConstraints = Constraints.create None (incr calc) None None
        DefinedConstraints = Constraints.create None (incr def) None None
        Variable = { ovar.Variable with Values = [| v |] |> ValueUnit.withUnit u |> ValueSet.create |> ValSet }
    }


/// The order variable without a value, a minimum and a maximum.
let withoutBounds (ovar: OrderVariable) =
    { ovar with Variable = { ovar.Variable with Values = ValueRange.nonNegative } }


/// The order variable with only the exclusive minimum 0 in the unit u.
let withMinZero u (ovar: OrderVariable) =
    let min = 0N |> ValueUnit.singleWithUnit u |> Minimum.create false
    { ovar with Variable = { ovar.Variable with Values = min |> Min } }


let valueOf ovar =
    ovar |> OrderVariable.solvedValue |> Option.map ValueUnit.getValue


let largeOf ovar =
    ovar
    |> OrderVariable.largeIncrement
    |> Option.map (Increment.toValueUnit >> ValueUnit.getValue)


/// The value and unit of the large increment a Dto carries.
let largeOfDto (dto: OrderVariable.Dto.Dto) = dto.LargeIncrOpt |> Option.map (fun vu -> vu.Value, vu.Unit)


[<Tests>]
let tests =
    testList
        "the large step"
        [

            testList
                "largeIncrement"
                [
                    test "a calculated increment of 0.1 mL gives 1 mL" {
                        ovarWith mL 10N (Some(1N / 10N)) None
                        |> largeOf
                        |> Expect.equal "1 mL" (Some [| 1N |])
                    }

                    test "a calculated increment of 0.1 mL/hour gives 1 mL/hour" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) None
                        |> largeOf
                        |> Expect.equal "1 mL/hour" (Some [| 1N |])
                    }

                    test "a calculated increment of 0.5 mL stays 0.5 mL" {
                        ovarWith mL 10N (Some(1N / 2N)) None
                        |> largeOf
                        |> Expect.equal "0.5 mL" (Some [| 1N / 2N |])
                    }

                    test "a calculated increment of 0.1 mg stays 0.1 mg" {
                        ovarWith mg 10N (Some(1N / 10N)) None
                        |> largeOf
                        |> Expect.equal "0.1 mg" (Some [| 1N / 10N |])
                    }

                    test "no calculated increment gives none" {
                        ovarWith mL 10N None (Some(1N / 10N))
                        |> largeOf
                        |> Expect.isNone "no large increment"
                    }

                    test "the unit stays that of the calculated increment" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) None
                        |> OrderVariable.largeIncrement
                        |> Option.map (Increment.toValueUnit >> ValueUnit.getUnit)
                        |> Expect.equal "mL/hour" (Some mLPerHour)
                    }
                ]

            testList
                "step"
                [
                    test "a large step up on a rate of 10 mL/hour with a calculated increment of 0.1 mL/hour gives 11" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "11 mL/hour" (Some [| 11N |])
                    }

                    test "a large step down on a rate of 10 mL/hour with a calculated increment of 0.1 mL/hour gives 9" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "9 mL/hour" (Some [| 9N |])
                    }

                    test "a large step down from 0.5 mL/hour stops at the defined increment, 0.1" {
                        ovarWith mLPerHour (1N / 2N) (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL/hour" (Some [| 1N / 10N |])
                    }

                    test "a large step down from 1 mL/hour stops at the defined increment, 0.1" {
                        ovarWith mLPerHour 1N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL/hour" (Some [| 1N / 10N |])
                    }

                    test "a small step up on the same rate gives 10.1" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.increase false 1
                        |> valueOf
                        |> Expect.equal "10.1 mL/hour" (Some [| 101N / 10N |])
                    }

                    test "a large step up on a quantity of 5 mL with a calculated increment of 0.5 mL gives 5.5" {
                        ovarWith mL 5N (Some(1N / 2N)) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "5.5 mL" (Some [| 11N / 2N |])
                    }

                    for n, exp in [ 1, 1N / 10N; 2, 2N / 10N; 3, 3N / 10N; 10, 1N ] do
                        test
                            $"%i{n} small steps up without a minimum and a maximum give %s{exp |> BigRational.toString}" {
                            ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                            |> withoutBounds
                            |> OrderVariable.increase false n
                            |> valueOf
                            |> Expect.equal "n times the increment of 0.1 mL/hour" (Some [| exp |])
                        }

                    test "a large step up without a minimum and a maximum gives the large increment, 1" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> withoutBounds
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "1 mL/hour" (Some [| 1N |])
                    }

                    test "a small step down without a minimum and a maximum gives the increment, 0.1" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> withoutBounds
                        |> OrderVariable.decrease false 1
                        |> valueOf
                        |> Expect.equal "0.1 mL/hour" (Some [| 1N / 10N |])
                    }

                    test "a large step down from 5 mL by 5 mL gives the defined increment, 0.1" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL" (Some [| 1N / 10N |])
                    }

                    test "a small step down from 0.1 mL stays at the defined increment, 0.1" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease false 1
                        |> valueOf
                        |> Expect.equal "0.1 mL" (Some [| 1N / 10N |])
                    }

                    test "a large step down without a defined increment stops at the calculated increment, 5" {
                        ovarWith mL 7N (Some 5N) None
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "5 mL" (Some [| 5N |])
                    }

                    test "a large step up from an exclusive minimum of 0 snaps to the large increment, 5" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> withMinZero mL
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "5 mL" (Some [| 5N |])
                    }

                    test "two large steps up from an exclusive minimum of 0 give 10" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> withMinZero mL
                        |> OrderVariable.increase true 2
                        |> valueOf
                        |> Expect.equal "10 mL" (Some [| 10N |])
                    }

                    test "a small step up from an exclusive minimum of 0 gives the defined increment, 0.1" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> withMinZero mL
                        |> OrderVariable.increase false 1
                        |> valueOf
                        |> Expect.equal "0.1 mL" (Some [| 1N / 10N |])
                    }

                    test "a large step up from 0.1 mL by 5 mL snaps back to 5" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "5 mL" (Some [| 5N |])
                    }

                    test "two large steps up from 0.1 mL by 5 mL give 10" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.increase true 2
                        |> valueOf
                        |> Expect.equal "10 mL" (Some [| 10N |])
                    }

                    test "a large step down from 0.1 mL stays at the floor, 0.1" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL" (Some [| 1N / 10N |])
                    }

                    test "a large step up from 7.3 mL by 5 mL snaps to 10" {
                        ovarWith mL (73N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "10 mL" (Some [| 10N |])
                    }

                    test "a large step down from 7.3 mL by 5 mL snaps to 5" {
                        ovarWith mL (73N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "5 mL" (Some [| 5N |])
                    }

                    test "a large step down from 10.3 mL/hour by 1 mL/hour snaps to 10" {
                        ovarWith mLPerHour (103N / 10N) (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "10 mL/hour" (Some [| 10N |])
                    }

                    test "a small step up from 0.1 mL by 0.1 mL gives 0.2" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.increase false 1
                        |> valueOf
                        |> Expect.equal "0.2 mL" (Some [| 2N / 10N |])
                    }

                    test "a small step without a defined increment leaves the order variable unchanged" {
                        ovarWith mL 7N (Some 5N) None
                        |> OrderVariable.decrease false 1
                        |> valueOf
                        |> Expect.equal "7 mL" (Some [| 7N |])
                    }
                ]

            testList
                "Dto"
                [
                    test "toDto carries the large increment" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) None
                        |> OrderVariable.Dto.toDto
                        |> _.LargeIncrOpt
                        |> Option.map _.Value
                        |> Expect.equal "1 mL/hour" (Some [| 1N |])
                    }

                    test "the large increment is stored and read back" {
                        let dto = ovarWith mLPerHour 10N (Some(1N / 10N)) None |> OrderVariable.Dto.toDto

                        dto
                        |> Canonical.serialize
                        |> Canonical.deserialize<OrderVariable.Dto.Dto>
                        |> largeOfDto
                        |> Expect.equal "the same large increment" (dto |> largeOfDto)
                    }

                    test "toDto carries no large increment without a calculated increment" {
                        ovarWith mL 10N None (Some(1N / 10N))
                        |> OrderVariable.Dto.toDto
                        |> _.LargeIncrOpt
                        |> Expect.isNone "no large increment"
                    }
                ]
        ]
