namespace Informedica.GenSolver.Tests

/// The regression tests of the closed findings in the defect ledger proofs/BUGS.md, one test per counterexample,
/// named after the finding. A test checks membership with Reference.mem, which reads the parts of a value range and
/// does not use the library's own contains.
module Soundness =

    open Expecto
    open Expecto.Flip
    open MathNet.Numerics
    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open Informedica.GenSolver.Lib

    module ValueRange = Variable.ValueRange
    module Minimum = ValueRange.Minimum
    module Maximum = ValueRange.Maximum
    module Increment = ValueRange.Increment
    module ValueSet = ValueRange.ValueSet


    /// The set of base values a value range denotes.
    module Reference =

        /// Whether the value range vr holds the base value x: x is not negative, lies within the minimum and the
        /// maximum, is a multiple of a value of the increment and is a value of the value set, for each part that
        /// vr has.
        let mem x vr =
            let baseValues = ValueUnit.getBaseValue

            let aboveMin =
                vr
                |> ValueRange.getMin
                |> Option.forall (fun m ->
                    let incl, vu = m |> Minimum.toBoolValueUnit
                    baseValues vu |> Array.forall (fun v -> if incl then x >= v else x > v)
                )

            let belowMax =
                vr
                |> ValueRange.getMax
                |> Option.forall (fun m ->
                    let incl, vu = m |> Maximum.toBoolValueUnit
                    baseValues vu |> Array.forall (fun v -> if incl then x <= v else x < v)
                )

            let onIncr =
                vr
                |> ValueRange.getIncr
                |> Option.forall (
                    Increment.toValueUnit
                    >> baseValues
                    >> Array.exists (fun v -> v <> 0N && (x / v).Denominator = 1I)
                )

            let inSet =
                vr
                |> ValueRange.getValSet
                |> Option.forall (ValueSet.toValueUnit >> baseValues >> Array.contains x)

            x >= 0N && aboveMin && belowMax && onIncr && inSet


    module Closed =

        let mg brs = brs |> List.toArray |> ValueUnit.withUnit Units.Mass.milliGram

        let incr brs = mg brs |> Increment.create |> Some

        let valSet brs = mg brs |> ValueSet.create |> Some

        let minIncl br = mg [ br ] |> Minimum.create true |> Some

        let maxIncl br = mg [ br ] |> Maximum.create true |> Some

        let baseOf br = mg [ br ] |> ValueUnit.getBaseValue |> Array.head

        let str vr = vr |> ValueRange.toString false


        let tests =
            testList
                "Closed"
                [
                    test "GS-1 [10..5..15] + [9/5; 2; 5] holds 10 + 9/5 = 59/5" {
                        let x1 = ValueRange.create (minIncl 10N) (incr [ 5N ]) (maxIncl 15N) None
                        let x2 = ValueRange.create None None None (valSet [ 9N / 5N; 2N; 5N ])
                        let res = ValueRange.calc false (+) (x1, x2)

                        res
                        |> Reference.mem (baseOf (59N / 5N))
                        |> Expect.isTrue $"59/5 mg in %s{str res}"
                    }

                    test "GS-1 a sum of increments 2 and [2; 3] holds 2 + 3 = 5" {
                        let x1 = ValueRange.create None (incr [ 2N ]) None None
                        let x2 = ValueRange.create None (incr [ 2N; 3N ]) None None
                        let res = ValueRange.calc false (+) (x1, x2)

                        res |> Reference.mem (baseOf 5N) |> Expect.isTrue $"5 mg in %s{str res}"
                    }

                    test "GS-1 [11/10..11/10..11/5] + [3/5; 11/10] holds 11/10 + 3/5 = 17/10" {
                        let x1 = ValueRange.create (minIncl (11N / 10N)) (incr [ 11N / 10N ]) (maxIncl (11N / 5N)) None

                        let x2 = ValueRange.create None None None (valSet [ 3N / 5N; 11N / 10N ])
                        let res = ValueRange.calc false (+) (x1, x2)

                        res
                        |> Reference.mem (baseOf (17N / 10N))
                        |> Expect.isTrue $"17/10 mg in %s{str res}"
                    }

                    test "GS-2 a value set with 0 applied to a non zero positive range drops 0" {
                        let res =
                            ValueRange.applyExpr
                                ValueRange.nonZeroPositive
                                (ValueRange.create None None None (valSet [ 0N; 1N ]))

                        res |> Reference.mem 0N |> Expect.isFalse $"0 in %s{str res}"
                        res |> Reference.mem (baseOf 1N) |> Expect.isTrue $"1 mg in %s{str res}"
                    }

                    test "R1 <0..15] * [0..8/3..> holds 0 * 8/3 = 0" {
                        let x1 =
                            ValueRange.create
                                (mg [ 0N ] |> Minimum.create false |> Some)
                                None
                                (mg [ 15N ] |> Maximum.create true |> Some)
                                None

                        let x2 = ValueRange.create None (incr [ 8N / 3N ]) None None
                        let res = ValueRange.calc false (*) (x1, x2)

                        res |> Reference.mem 0N |> Expect.isTrue $"0 in %s{str res}"
                    }

                    test "R1 a negative minimum cannot be created" {
                        (fun () -> mg [ -1N ] |> Minimum.create true |> ignore)
                        |> Expect.throws "a negative minimum raises"
                    }

                    test "R1 a value set with a negative value cannot be created" {
                        (fun () -> mg [ -1N; 1N ] |> ValueSet.create |> ignore)
                        |> Expect.throws "a negative value raises"
                    }
                ]


    [<Tests>]
    let tests = testList "Soundness" [ Closed.tests ]
