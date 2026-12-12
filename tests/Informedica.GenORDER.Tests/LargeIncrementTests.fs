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
                    for unitName, u in [ "mL", mL; "mL/hour", mLPerHour; "mg", mg ] do
                        for def, exp in [ 1N / 10N, 1N; 1N / 2N, 5N; 1N / 4N, 5N / 2N; 1N, 10N; 5N, 50N ] do
                            test
                                $"a defined increment of %s{def |> BigRational.toString} %s{unitName} gives %s{exp |> BigRational.toString} %s{unitName}" {
                                ovarWith u 10N None (Some def)
                                |> largeOf
                                |> Expect.equal "ten times the defined increment" (Some [| exp |])
                            }

                    test
                        "a calculated increment of 10 mL does not set the large step, a defined increment of 0.1 mL gives 1 mL" {
                        ovarWith mL (72N / 10N) (Some 10N) (Some(1N / 10N))
                        |> largeOf
                        |> Expect.equal "1 mL" (Some [| 1N |])
                    }

                    test "a calculated increment of 0.5 mL with a defined increment of 0.1 mL gives 1 mL" {
                        ovarWith mL 10N (Some(1N / 2N)) (Some(1N / 10N))
                        |> largeOf
                        |> Expect.equal "1 mL" (Some [| 1N |])
                    }

                    test "no defined increment gives none, also with a calculated increment" {
                        ovarWith mL 10N (Some 5N) None |> largeOf |> Expect.isNone "no large increment"
                    }

                    test "the unit stays that of the defined increment" {
                        ovarWith mLPerHour 10N None (Some(1N / 10N))
                        |> OrderVariable.largeIncrement
                        |> Option.map (Increment.toValueUnit >> ValueUnit.getUnit)
                        |> Expect.equal "mL/hour" (Some mLPerHour)
                    }
                ]

            testList
                "step"
                [
                    test "a large step up from 7.2 mL with a calculated increment of 10 mL gives 8" {
                        ovarWith mL (72N / 10N) (Some 10N) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "8 mL" (Some [| 8N |])
                    }

                    test "a large step down from 7.2 mL with a calculated increment of 10 mL gives 7" {
                        ovarWith mL (72N / 10N) (Some 10N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "7 mL" (Some [| 7N |])
                    }

                    test "a small step up from 7.2 mL gives 7.3" {
                        ovarWith mL (72N / 10N) (Some 10N) (Some(1N / 10N))
                        |> OrderVariable.increase false 1
                        |> valueOf
                        |> Expect.equal "7.3 mL" (Some [| 73N / 10N |])
                    }

                    test "a large step up on a rate of 10 mL/hour with a defined increment of 0.1 mL/hour gives 11" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "11 mL/hour" (Some [| 11N |])
                    }

                    test "a large step down on the same rate gives 9" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "9 mL/hour" (Some [| 9N |])
                    }

                    test "a large step down from 1 mL/hour stops at the defined increment, 0.1" {
                        ovarWith mLPerHour 1N (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL/hour" (Some [| 1N / 10N |])
                    }

                    test "a large step up from 5 mL with a calculated increment of 0.5 mL gives 6" {
                        ovarWith mL 5N (Some(1N / 2N)) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "6 mL" (Some [| 6N |])
                    }

                    test "a large step down from 5 mL with a calculated increment of 5 mL gives 4" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "4 mL" (Some [| 4N |])
                    }

                    test "a large step up from 7.5 mL with a defined increment of 0.5 mL snaps to 10" {
                        ovarWith mL (15N / 2N) None (Some(1N / 2N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "10 mL" (Some [| 10N |])
                    }

                    test "a large step up from 2.5 mL with a defined increment of 0.25 mL gives 5" {
                        ovarWith mL (5N / 2N) None (Some(1N / 4N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "5 mL" (Some [| 5N |])
                    }

                    test "a large step up without a minimum and a maximum gives the large increment, 1" {
                        ovarWith mLPerHour 10N (Some(1N / 10N)) (Some(1N / 10N))
                        |> withoutBounds
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "1 mL/hour" (Some [| 1N |])
                    }

                    test "a large step up from an exclusive minimum of 0 gives the large increment, 1" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> withMinZero mL
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "1 mL" (Some [| 1N |])
                    }

                    test "two large steps up from an exclusive minimum of 0 give 2" {
                        ovarWith mL 5N (Some 5N) (Some(1N / 10N))
                        |> withMinZero mL
                        |> OrderVariable.increase true 2
                        |> valueOf
                        |> Expect.equal "2 mL" (Some [| 2N |])
                    }

                    test "a large step up from 0.1 mL snaps to 1" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.increase true 1
                        |> valueOf
                        |> Expect.equal "1 mL" (Some [| 1N |])
                    }

                    test "a large step down from 0.1 mL stays at the floor, 0.1" {
                        ovarWith mL (1N / 10N) (Some 5N) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "0.1 mL" (Some [| 1N / 10N |])
                    }

                    test "a large step down from 10.3 mL/hour snaps to 10" {
                        ovarWith mLPerHour (103N / 10N) (Some(1N / 10N)) (Some(1N / 10N))
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "10 mL/hour" (Some [| 10N |])
                    }

                    test "a large step without a defined increment leaves the order variable unchanged" {
                        ovarWith mL 7N (Some 5N) None
                        |> OrderVariable.decrease true 1
                        |> valueOf
                        |> Expect.equal "7 mL" (Some [| 7N |])
                    }

                    test "a small step without a defined increment leaves the order variable unchanged" {
                        ovarWith mL 7N (Some 5N) None
                        |> OrderVariable.decrease false 1
                        |> valueOf
                        |> Expect.equal "7 mL" (Some [| 7N |])
                    }

                    // A large step snaps to the next multiple of the large increment, 1 mL, so only from a
                    // multiple of 1 mL does it equal ten small steps.
                    for v in [ 1N; 10N ] do
                        test $"ten small steps up from %s{v |> BigRational.toString} mL equal one large step" {
                            let ovar = ovarWith mL v None (Some(1N / 10N))

                            ovar
                            |> OrderVariable.increase true 1
                            |> valueOf
                            |> Expect.equal "the same value" (ovar |> OrderVariable.increase false 10 |> valueOf)
                        }

                    for v in [ 1N / 10N; 72N / 10N; 10N; 103N / 10N ] do
                        test $"ten small steps up from %s{v |> BigRational.toString} mL give v + 1" {
                            ovarWith mL v None (Some(1N / 10N))
                            |> OrderVariable.increase false 10
                            |> valueOf
                            |> Expect.equal "v + 1 mL" (Some [| v + 1N |])
                        }
                ]

            testList
                "Dto"
                [
                    test "toDto carries the large increment, ten times the defined increment" {
                        ovarWith mLPerHour 10N None (Some(1N / 10N))
                        |> OrderVariable.Dto.toDto
                        |> _.LargeIncrOpt
                        |> Option.map _.Value
                        |> Expect.equal "1 mL/hour" (Some [| 1N |])
                    }

                    test "the large increment is stored and read back" {
                        let dto = ovarWith mLPerHour 10N None (Some(1N / 10N)) |> OrderVariable.Dto.toDto

                        dto
                        |> Canonical.serialize
                        |> Canonical.deserialize<OrderVariable.Dto.Dto>
                        |> largeOfDto
                        |> Expect.equal "the same large increment" (dto |> largeOfDto)
                    }

                    test "toDto carries no large increment without a defined increment" {
                        ovarWith mL 10N (Some(1N / 10N)) None
                        |> OrderVariable.Dto.toDto
                        |> _.LargeIncrOpt
                        |> Expect.isNone "no large increment"
                    }
                ]
        ]
