namespace Informedica.GenSolver.Tests

/// Soundness properties of the value range operations, Equation.solve and Solver.solveAll, checked against a
/// reference membership that is independent of the library's own contains. Each property is listed in
/// proofs/CORRESPONDENCE.md.
module Soundness =

    open Expecto
    open Expecto.Flip
    open System
    open FsCheck
    open MathNet.Numerics
    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open Informedica.GenSolver.Lib

    module ValueRange = Variable.ValueRange
    module Minimum = ValueRange.Minimum
    module Maximum = ValueRange.Maximum
    module Increment = ValueRange.Increment
    module ValueSet = ValueRange.ValueSet

    open Types


    /// The set of base values a value range denotes.
    module Reference =

        /// The base values of the value unit vu.
        let baseValues vu = vu |> ValueUnit.getBaseValue

        /// Whether br is a whole number.
        let isIntegral (br: BigRational) = br.Denominator = 1I

        /// Whether x lies above the minimum m, or on it when m is inclusive.
        let aboveMin x m =
            let incl, vu = m |> Minimum.toBoolValueUnit
            baseValues vu |> Array.forall (fun v -> if incl then x >= v else x > v)

        /// Whether x lies below the maximum m, or on it when m is inclusive.
        let belowMax x m =
            let incl, vu = m |> Maximum.toBoolValueUnit
            baseValues vu |> Array.forall (fun v -> if incl then x <= v else x < v)

        /// Whether x is a multiple of a non-zero value of the increment i.
        let onIncr x i =
            i
            |> Increment.toValueUnit
            |> baseValues
            |> Array.exists (fun v -> v <> 0N && isIntegral (x / v))

        /// Whether the base value x belongs to the value range. A value range holds non-negative values
        /// only.
        let mem (x: BigRational) vr =
            x >= 0N
            && match vr with
               | Min m -> aboveMin x m
               | MinMax(mn, mx) -> aboveMin x mn && belowMax x mx
               | MinIncr(mn, i) -> aboveMin x mn && onIncr x i
               | MinIncrMax(mn, i, mx) -> aboveMin x mn && onIncr x i && belowMax x mx
               | ValSet(ValueSet vu) -> baseValues vu |> Array.contains x


        /// Up to n base values of the value range, spread over the range: candidates built from its
        /// bounds and increment, kept when mem accepts them.
        let members n vr =
            let first f = Option.map (f >> baseValues >> Array.head)
            let lo = vr |> ValueRange.getMin |> first Minimum.toValueUnit
            let hi = vr |> ValueRange.getMax |> first Maximum.toValueUnit

            let incrs =
                vr
                |> ValueRange.getIncr
                |> Option.map (Increment.toValueUnit >> baseValues)
                |> Option.defaultValue [||]

            let candidates =
                match vr with
                | ValSet(ValueSet vu) -> baseValues vu |> Array.toList
                | _ ->
                    let lo = lo |> Option.defaultValue 0N
                    let hi = hi |> Option.defaultValue (lo + 20N)

                    if incrs |> Array.isEmpty then
                        [
                            yield lo
                            yield hi
                            yield lo + 1N / 3N
                            yield hi - 1N / 7N
                            for j in 1..6 -> lo + (hi - lo) * BigRational.FromInt j / 7N
                        ]
                    else
                        [
                            for i in incrs do
                                let k0 = (lo / i).Numerator / (lo / i).Denominator

                                for k in k0 .. k0 + 40I -> BigRational.FromBigInt k * i
                        ]

            let ms = candidates |> List.filter (fun x -> mem x vr) |> List.distinct

            if ms.Length <= n then
                ms
            else
                [ for j in 0 .. n - 1 -> ms[j * (ms.Length - 1) / (n - 1)] ]


    /// Generators of values and value ranges in mass units.
    module Gens =

        /// The unit milligram.
        let mg = Units.Mass.milliGram
        /// The unit gram.
        let g = Units.Mass.gram

        /// A value unit of the values brs in unit u.
        let vu u brs = brs |> List.toArray |> ValueUnit.withUnit u

        /// Non-negative rationals with a numerator of 0 to 30 and a denominator of 1, 2, 3, 4 or 10.
        let brGen =
            Gen.map2
                (fun n d -> BigRational.FromInt n / BigRational.FromInt d)
                (Gen.choose (0, 30))
                (Gen.elements [ 1; 2; 3; 4; 10 ])

        /// Value ranges of every kind in milligram or gram, with small values.
        let valueRangeGen =
            gen {
                let! u = Gen.elements [ mg; mg; mg; g ]
                let! kind = Gen.choose (0, 10)
                let! a = brGen
                let! b = brGen
                let! i = brGen
                let! i2 = brGen
                let! twoIncrs = Gen.elements [ false; false; true ]
                let! incl1 = Gen.elements [ true; false ]
                let! incl2 = Gen.elements [ true; false ]
                let! n = Gen.choose (1, 5)
                let! vs = Gen.listOfLength n brGen
                let lo, hi = if a < b then a, b else b, a + 1N

                let mn () = vu u [ lo ] |> Minimum.create incl1 |> Some
                let mx () = vu u [ hi ] |> Maximum.create incl2 |> Some
                let inc () =
                    vu u (if twoIncrs then [ i; i2 ] else [ i ]) |> Increment.create |> Some

                let make () =
                    match kind with
                    | 0 -> ValueRange.nonNegative
                    | 1 -> ValueRange.create (mn ()) None None None
                    | 2 -> ValueRange.create None None (mx ()) None
                    | 3 -> ValueRange.create (mn ()) None (mx ()) None
                    | 4 -> ValueRange.create None (inc ()) None None
                    | 5 -> ValueRange.create (mn ()) (inc ()) None None
                    | 6 -> ValueRange.create None (inc ()) (mx ()) None
                    | 7 -> ValueRange.create (mn ()) (inc ()) (mx ()) None
                    | 8 -> ValueRange.nonZeroPositive
                    | _ -> ValueRange.create None None None (vu u vs |> ValueSet.create |> Some)

                // parts that make no value range, such as an increment of 0, are generated again
                return
                    try
                        make () |> Some
                    with _ ->
                        None
            }
            |> Gen.filter Option.isSome
            |> Gen.map Option.get


    /// An operator of a calculation on value ranges.
    type Op =
        /// Multiplication.
        | Mul
        /// Division.
        | Div
        /// Addition.
        | Add
        /// Subtraction.
        | Sub


    /// A value that a calculated or restricted range should hold and does not, or holds and should not.
    type Miss =
        {
            /// The case and what it misses, as text.
            Case: string
            /// The base value that is missed.
            Value: BigRational
        }


    /// The outcome of checking one generated case. Except holds the finding of the ledger that accounts for
    /// every counterexample of the case.
    type Outcome =
        /// The case was checked; the list holds the misses, empty when the property holds.
        | Checked of Miss list
        /// The case raised the named exception, which counts as passing.
        | Raised of string
        /// Every miss of the case is accounted for by the named finding.
        | Except of string


    /// Turns an outcome into an FsCheck property, classified by its kind.
    let toProp outcome =
        match outcome with
        | Raised msg -> true |> Prop.classify true $"raised: %s{msg}"
        | Except finding -> true |> Prop.classify true $"except %s{finding}"
        | Checked [] -> true |> Prop.classify true "holds"
        | Checked(m :: _) -> false |@ $"%s{m.Case}; value %O{m.Value}"


    /// The result of op on x1 and x2, or None when it lies outside the domain of a value range.
    let apply op (x1: BigRational) x2 =
        match op with
        | Mul -> Some(x1 * x2)
        | Div -> if x2 = 0N then None else Some(x1 / x2)
        | Add -> Some(x1 + x2)
        // a negative difference lies outside the domain of a value range
        | Sub -> if x1 < x2 then None else Some(x1 - x2)


    /// Calculates op on the value ranges vr1 and vr2 with ValueRange.calc.
    let calc onlyMinIncrMax op vr1 vr2 =
        match op with
        | Mul -> ValueRange.calc onlyMinIncrMax (*) (vr1, vr2)
        | Div -> ValueRange.calc onlyMinIncrMax (/) (vr1, vr2)
        | Add -> ValueRange.calc onlyMinIncrMax (+) (vr1, vr2)
        | Sub -> ValueRange.calc onlyMinIncrMax (-) (vr1, vr2)


    /// Runs f; returns its result, or the name of the exception it raises.
    let run f =
        try
            Ok(f ())
        with e ->
            Error(e.GetType().Name)


    /// The text of a value range with exact values.
    let str = ValueRange.toString true


    /// Every combination of members x1 of vr1 and x2 of vr2 has x1 op x2 in the calculated range.
    let calcIsSound onlyMinIncrMax (op, vr1, vr2) =
        match run (fun () -> calc onlyMinIncrMax op vr1 vr2) with
        | Error e -> Raised e
        | Ok res ->
            [
                for x1 in Reference.members 8 vr1 do
                    for x2 in Reference.members 8 vr2 do
                        match apply op x1 x2 with
                        | Some y when Reference.mem y res |> not ->
                            {
                                Case = $"%A{op} %s{str vr1} , %s{str vr2} = %s{str res}; misses %O{x1}, %O{x2}"
                                Value = y
                            }
                        | _ -> ()
            ]
            |> Checked


    /// Restricting y with expr keeps every member of y that is also a member of expr.
    let applyExprKeeps (y, expr) =
        match run (fun () -> ValueRange.applyExpr y expr) with
        | Error e -> Raised e
        | Ok res ->
            Reference.members 8 y
            |> List.filter (fun x -> Reference.mem x expr && not (Reference.mem x res))
            |> List.map (fun x ->
                {
                    Case = $"%s{str y} <- %s{str expr} = %s{str res}; loses"
                    Value = x
                }
            )
            |> Checked


    /// Restricting y with expr adds no value outside y.
    let applyExprNarrows (y, expr) =
        match run (fun () -> ValueRange.applyExpr y expr) with
        | Error e -> Raised e
        | Ok res ->
            Reference.members 8 res
            |> List.filter (fun x -> Reference.mem x y |> not)
            |> List.map (fun x ->
                {
                    Case = $"%s{str y} <- %s{str expr} = %s{str res}; adds"
                    Value = x
                }
            )
            |> Checked


    /// A candidate that isSubSetOf accepts as a subset of vr2 holds members of vr2 only. The candidates are
    /// expr itself and vr2 restricted by expr. A range accepted against a value set is attributed to GS-4.
    let isSubSetOfIsSound (vr2, expr) =
        let misses =
            [ Ok expr; run (fun () -> ValueRange.applyExpr vr2 expr) ]
            |> List.choose (
                function
                | Ok vr1 when vr1 |> ValueRange.isSubSetOf vr2 -> Some vr1
                | _ -> None
            )
            |> List.collect (fun vr1 ->
                Reference.members 8 vr1
                |> List.filter (fun x -> Reference.mem x vr2 |> not)
                |> List.map (fun x ->
                    vr1,
                    {
                        Case = $"%s{str vr1} isSubSetOf %s{str vr2}; holds"
                        Value = x
                    }
                )
            )

        let isGS4 (vr1: ValueRange) = vr2.IsValSet && not vr1.IsValSet

        match misses |> List.filter (fst >> isGS4 >> not) with
        | [] when misses |> List.isEmpty |> not -> Except "GS-4"
        | rest -> rest |> List.map snd |> Checked


    /// Equation systems with a known solution, every variable in count units.
    module Systems =

        /// A value unit of the values brs in count units.
        let count brs = brs |> List.toArray |> ValueUnit.withUnit Units.Count.times

        /// An equation system and an assignment that satisfies every equation.
        type EquationSystem =
            {
                Eqs: string list
                Solution: Map<string, BigRational>
            }

        /// A value range in count units that holds v; parts that make no value range are generated again.
        let rangeHolding (v: BigRational) =
            gen {
                let! kind = Gen.choose (0, 7)
                let! below = Gens.brGen
                let! above = Gens.brGen
                let! k = Gen.choose (1, 4)
                let! free = Gens.brGen
                let! extra = Gen.listOfLength 3 Gens.brGen
                let! incl1 = Gen.elements [ true; false ]
                let! incl2 = Gen.elements [ true; false ]

                let lo = if below >= v then 0N else v - below
                let hi = v + above
                let mn () = count [ lo ] |> Minimum.create (incl1 || lo = v) |> Some
                let mx () = count [ hi ] |> Maximum.create (incl2 || hi = v) |> Some
                // 0 lies on every increment
                let inc () =
                    count [ if v = 0N then free else v / BigRational.FromInt k ]
                    |> Increment.create
                    |> Some

                let make () =
                    match kind with
                    | 0 -> ValueRange.nonNegative
                    | 1 -> ValueRange.create (mn ()) None None None
                    | 2 -> ValueRange.create None None (mx ()) None
                    | 3 -> ValueRange.create (mn ()) None (mx ()) None
                    | 4 -> ValueRange.create None (inc ()) None None
                    | 5 -> ValueRange.create (mn ()) (inc ()) None None
                    | 6 -> ValueRange.create (mn ()) (inc ()) (mx ()) None
                    | _ -> ValueRange.create None None None (count (v :: extra) |> ValueSet.create |> Some)

                return
                    try
                        make () |> Some
                    with _ ->
                        None
            }
            |> Gen.filter Option.isSome
            |> Gen.map Option.get

        /// One to nEqs equations over 2 or 3 free variables, each defining a new variable as the sum or product
        /// of two variables defined before it. The equations share variables; no variable is defined through itself.
        let systemGen nEqs =
            let rec grow i (sys: EquationSystem) =
                if i = 0 then
                    Gen.constant sys
                else
                    gen {
                        let names = sys.Solution |> Map.keys |> Seq.toList
                        let! a = Gen.elements names
                        let! b = names |> List.filter ((<>) a) |> Gen.elements
                        let! isProd = Gen.elements [ true; false ]
                        let y = $"v%i{names.Length}"
                        let va, vb = sys.Solution[a], sys.Solution[b]

                        let eq, vy =
                            if isProd then
                                $"%s{y} = %s{a} * %s{b}", va * vb
                            else
                                $"%s{y} = %s{a} + %s{b}", va + vb

                        return!
                            grow
                                (i - 1)
                                {
                                    Eqs = sys.Eqs @ [ eq ]
                                    Solution = sys.Solution |> Map.add y vy
                                }
                    }

            gen {
                let! nFree = Gen.choose (2, 3)
                let! frees = Gen.listOfLength nFree Gens.brGen
                let! n = Gen.choose (1, nEqs)
                let free = frees |> List.mapi (fun i v -> $"v%i{i}", v) |> Map.ofList

                return!
                    grow
                        n
                        {
                            Eqs = []
                            Solution = free
                        }
            }

        /// A system, with a value range per variable that holds the value of the solution.
        let caseGen nEqs =
            gen {
                let! sys = systemGen nEqs

                let! ranges =
                    sys.Solution
                    |> Map.toList
                    |> List.map (fun (n, v) -> rangeHolding v |> Gen.map (fun vr -> n, vr))
                    |> Gen.sequence

                return sys, Map.ofList ranges
            }

        /// The equations of the system, each variable set to its range.
        let build (sys: EquationSystem) (ranges: Map<string, ValueRange>) =
            ranges
            |> Map.fold
                (fun eqs n vr ->
                    let var = Variable.createSucc (Variable.Name.createExc n) vr
                    eqs |> List.map (Equation.replace var)
                )
                (TestSolver.init sys.Eqs)

        /// The value range of every variable of the equations.
        let rangesOf eqs =
            eqs
            |> List.collect Equation.toVars
            |> List.map (fun var -> var |> Variable.getName |> Variable.Name.toString, var |> Variable.getValueRange)
            |> Map.ofList

        /// Every variable keeps the value of the solution (soundness) and holds members of its first range only
        /// (narrowing).
        let check (sys: EquationSystem) (ranges: Map<string, ValueRange>) (solved: Map<string, ValueRange>) =
            let eqs = sys.Eqs |> String.concat ", "

            [
                for KeyValue(n, vr) in solved do
                    let v = sys.Solution[n]
                    let first = ranges[n]

                    if Reference.mem v vr |> not then
                        yield
                            {
                                Case = $"%s{eqs}: %s{n} %s{str first} -> %s{str vr}; loses the solution"
                                Value = v
                            }

                    for x in Reference.members 8 vr do
                        if Reference.mem x first |> not then
                            yield
                                {
                                    Case = $"%s{eqs}: %s{n} %s{str first} -> %s{str vr}; adds"
                                    Value = x
                                }
            ]

        /// The errors with every error nested in a SolverErrored, in order.
        let rec flatten errs =
            errs
            |> List.collect (
                function
                | Exceptions.SolverErrored(_, es, _) as e -> e :: flatten es
                | e -> [ e ]
            )

        /// The finding of the ledger that accounts for an error or exception of a system with a solution.
        let attribute errs =
            let errs = flatten errs

            let has f = errs |> List.exists f

            if
                has (
                    function
                    | Exceptions.ValueRangeEmptyIncrement -> true
                    | _ -> false
                )
            then
                Some "GS-5"
            elif
                has (
                    function
                    | Exceptions.ValueRangeMinOverFlow _
                    | Exceptions.ValueRangeMaxOverFlow _ -> true
                    | _ -> false
                )
            then
                Some "GS-7"
            else
                None

        /// An error from a system that has a solution: a counterexample, or a known finding.
        let errorsOutcome (sys: EquationSystem) errs =
            match attribute errs with
            | Some finding -> Except finding
            | None ->
                Checked
                    [
                        {
                            Case = $"""%s{sys.Eqs |> String.concat ", "}: errors although a solution exists, %A{errs}"""
                            Value = 0N
                        }
                    ]

        /// An exception outside the solver exceptions: a counterexample, or GS-6 for a division by zero.
        let exceptionOutcome (sys: EquationSystem) e =
            if e = nameof DivideByZeroException then
                Except "GS-6"
            else
                Checked
                    [
                        {
                            Case = $"""%s{sys.Eqs |> String.concat ", "}: raises %s{e}"""
                            Value = 0N
                        }
                    ]


    /// A logger that writes nothing.
    let logger = SolverLogging.create ignore


    /// One Equation.solve of a single equation keeps the solution and narrows every variable.
    let equationSolveIsSound onlyMinIncrMax ((sys: Systems.EquationSystem), ranges) =
        match Systems.build sys ranges with
        | [ eq ] ->
            match run (fun () -> Equation.solve onlyMinIncrMax logger eq) with
            | Error e -> Systems.exceptionOutcome sys e
            | Ok(_, Errored errs) -> Systems.errorsOutcome sys errs
            | Ok(eq, _) -> Systems.check sys ranges (Systems.rangesOf [ eq ]) |> Checked
        | eqs -> Raised $"%i{eqs.Length} equations"


    /// Solver.solveAll keeps the solution and narrows every variable. SolverTooManyLoops is a stated outcome
    /// (termination ruling).
    let solverIsSound onlyMinIncrMax ((sys: Systems.EquationSystem), ranges) =
        let isTooManyLoops =
            function
            | Exceptions.SolverTooManyLoops _ -> true
            | _ -> false

        match run (fun () -> Systems.build sys ranges |> Solver.solveAll onlyMinIncrMax logger) with
        | Error e -> Systems.exceptionOutcome sys e
        | Ok(Error(_, errs)) when errs |> List.exists isTooManyLoops -> Raised "SolverTooManyLoops"
        | Ok(Error(_, errs)) -> Systems.errorsOutcome sys errs
        | Ok(Ok eqs) -> Systems.check sys ranges (Systems.rangesOf eqs) |> Checked


    /// Value ranges in milligram for the regression tests.
    module Fixtures =

        /// A value unit of the values brs in milligram.
        let mg brs = brs |> List.toArray |> ValueUnit.withUnit Gens.mg

        /// An increment of the values brs in milligram.
        let incr brs = mg brs |> Increment.create |> Some
        /// A value set of the values brs in milligram.
        let valSet brs = mg brs |> ValueSet.create |> Some
        /// The base value of br milligram.
        let baseOf br = mg [ br ] |> ValueUnit.getBaseValue |> Array.head


    /// The counterexamples of closed findings, kept as regression tests.
    module Closed =

        open Fixtures

        /// The regression tests of the closed findings.
        let tests =
            testList
                "Closed"
                [
                    test "GS-1 a sum of increments 2 and [2; 3] holds 2 + 3 = 5" {
                        let res =
                            calc
                                false
                                Add
                                (ValueRange.create None (incr [ 2N ]) None None)
                                (ValueRange.create None (incr [ 2N; 3N ]) None None)

                        res |> Reference.mem (baseOf 5N) |> Expect.isTrue $"5 mg in %s{str res}"
                    }

                    test "GS-1 [11/10..11/10..11/5] + [3/5; 11/10] holds 11/10 + 3/5 = 17/10" {
                        let x1 =
                            ValueRange.create
                                (mg [ 11N / 10N ] |> Minimum.create true |> Some)
                                (incr [ 11N / 10N ])
                                (mg [ 11N / 5N ] |> Maximum.create true |> Some)
                                None

                        let res = calc false Add x1 (ValueRange.create None None None (valSet [ 3N / 5N; 11N / 10N ]))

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
                    }

                    test "R1 <0..15] * [0..8/3..> holds 0 * 8/3 = 0" {
                        let x1 =
                            ValueRange.create
                                (mg [ 0N ] |> Minimum.create false |> Some)
                                None
                                (mg [ 15N ] |> Maximum.create true |> Some)
                                None

                        let x2 = ValueRange.create None (incr [ 8N / 3N ]) None None
                        let res = calc false Mul x1 x2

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


    /// Counterexamples to the claims of section 3.2 of
    /// docs/domain/gensolver-from-orders-to-quantitative-solutions.md, each a falsified
    /// entry of proofs/BUGS.md. A test fails once its counterexample no longer reproduces.
    module Falsified =

        /// A value unit of the values brs in count units.
        let count brs = brs |> List.toArray |> ValueUnit.withUnit Units.Count.times

        /// A value range of the values brs in count units.
        let valSet brs =
            ValueRange.create None None None (count brs |> ValueSet.create |> Some)

        /// The value range of the variable name in the equations eqs.
        let range name eqs =
            eqs
            |> List.collect (Equation.findName (Variable.Name.createExc name))
            |> List.head
            |> Variable.getValueRange

        /// Sets an inclusive maximum of max in count units on the variable name.
        let setMax name max eqs =
            eqs |> TestSolver.setProp name (count [ max ] |> Maximum.create true |> MaxProp)

        /// Sets the values brs in count units on the variable name.
        let setValues name brs eqs =
            eqs |> TestSolver.setProp name (count brs |> ValueSet.create |> ValsProp)

        /// The tests of the counterexamples.
        let tests =
            testList
                "Falsified"
                [
                    test "completeness_falsified min max mode: {2; 3} * {2; 3} holds 5, no product" {
                        let res = calc true Mul (valSet [ 2N; 3N ]) (valSet [ 2N; 3N ])

                        res |> Reference.mem 5N |> Expect.isTrue $"5 in %s{str res}"
                    }

                    test "completeness_falsified SA-2: [2..2..10] * [6..3..12] holds 30, no product" {
                        let range lo incr hi =
                            ValueRange.create
                                (count [ lo ] |> Minimum.create true |> Some)
                                (count [ incr ] |> Increment.create |> Some)
                                (count [ hi ] |> Maximum.create true |> Some)
                                None

                        for onlyMinIncrMax in [ true; false ] do
                            let res = calc onlyMinIncrMax Mul (range 2N 2N 10N) (range 6N 3N 12N)

                            res |> Reference.mem 30N |> Expect.isTrue $"30 in %s{str res}"
                    }

                    test "completeness_falsified local propagation: x = y + z, x = y * z keeps x = 2" {
                        // every domain a value set, all values mode; the only solution is y = z = 2, x = 4
                        match
                            TestSolver.init [ "x = y + z"; "x = y * z" ]
                            |> setValues "x" [ 2N; 3N; 4N ]
                            |> setValues "y" [ 1N; 2N ]
                            |> setValues "z" [ 1N; 2N ]
                            |> TestSolver.solveAll
                        with
                        | Ok eqs ->
                            let x = eqs |> range "x"
                            x |> Reference.mem 2N |> Expect.isTrue $"2 in %s{str x}"
                        | Error(_, errs) -> failtest $"%A{errs}"
                    }

                    test "GS-4 [3..14] isSubSetOf [1; 15] holds, 3 is no member" {
                        let vr1 =
                            ValueRange.create
                                (count [ 3N ] |> Minimum.create true |> Some)
                                None
                                (count [ 14N ] |> Maximum.create true |> Some)
                                None

                        vr1
                        |> ValueRange.isSubSetOf (valSet [ 1N; 15N ])
                        |> Expect.isTrue "[3..14] accepted as a subset of [1; 15]"
                    }

                    test "GS-5 a value set [0] with an increment range raises an empty increment" {
                        let range lo incr hi =
                            ValueRange.create
                                (count [ lo ] |> Minimum.create true |> Some)
                                (count [ incr ] |> Increment.create |> Some)
                                (hi |> Option.map (fun hi -> count [ hi ] |> Maximum.create true))
                                None

                        let isEmptyIncrement f =
                            try
                                f () |> ignore
                                false
                            with Exceptions.SolverException errs ->
                                errs
                                |> List.exists (
                                    function
                                    | Exceptions.ValueRangeEmptyIncrement -> true
                                    | _ -> false
                                )

                        for onlyMinIncrMax in [ true; false ] do
                            // [0] + [2..2..4] is [2..2..4]; [0] * [0..8/3..> is [0]
                            (fun () -> calc onlyMinIncrMax Add (valSet [ 0N ]) (range 2N 2N (Some 4N)))
                            |> isEmptyIncrement
                            |> Expect.isTrue "[0] + [2..2..4] raises"

                            (fun () -> calc onlyMinIncrMax Mul (valSet [ 0N ]) (range 0N (8N / 3N) None))
                            |> isEmptyIncrement
                            |> Expect.isTrue "[0] * [0..8/3..> raises"
                    }

                    test "GS-6 [2; 3] / [0; 1] in all values mode raises a division by zero" {
                        Expect.throwsT<DivideByZeroException>
                            "[2; 3] / [0; 1] raises"
                            (fun () -> calc false Div (valSet [ 2N; 3N ]) (valSet [ 0N; 1N ]) |> ignore)
                    }

                    test "GS-7 v3 = v1 + v2, v4 = v3 * v2 overflows with a solution" {
                        // a solution: v1 = 15, v2 = 1/5, v3 = 76/5, v4 = 76/25
                        let minMax lo hi incl =
                            ValueRange.create
                                (count [ lo ] |> Minimum.create incl |> Some)
                                None
                                (count [ hi ] |> Maximum.create incl |> Some)
                                None

                        let eqs =
                            [
                                "v1", valSet [ 15N ]
                                "v2", minMax 0N (56N / 5N) false
                                "v3",
                                ValueRange.create (count [ 193N / 15N ] |> Minimum.create true |> Some) None None None
                                "v4", minMax (26N / 25N) (626N / 25N) true
                            ]
                            |> Map.ofList
                            |> Systems.build
                                {
                                    Eqs = [ "v3 = v1 + v2"; "v4 = v3 * v2" ]
                                    Solution = Map.empty
                                }

                        match eqs |> TestSolver.solveAll with
                        | Error(_, errs) ->
                            errs
                            |> List.exists (
                                function
                                | Exceptions.ValueRangeMaxOverFlow _ -> true
                                | _ -> false
                            )
                            |> Expect.isTrue $"overflow in %A{errs}"
                        | Ok _ -> failtest "solved"
                    }

                    test "termination_falsified t = a + b, a = c * t without increments loops" {
                        // the maximum of t approaches 10 by t <= t / 2 + 5 and does not reach it
                        match
                            TestSolver.init [ "t = a + b"; "a = c * t" ]
                            |> setMax "t" 100N
                            |> setMax "c" (1N / 2N)
                            |> setMax "b" 5N
                            |> TestSolver.solveMinMax
                        with
                        | Error(_, errs) ->
                            errs
                            |> List.exists (
                                function
                                | Exceptions.SolverTooManyLoops _ -> true
                                | _ -> false
                            )
                            |> Expect.isTrue $"too many loops in %A{errs}"
                        | Ok eqs ->
                            let t = eqs |> range "t"
                            failtest $"solved: t %s{str t}"
                    }
                ]


    /// 2000 cases per property, or the number in the environment variable SOUNDNESS_MAX_TEST.
    let maxTest =
        match Environment.GetEnvironmentVariable "SOUNDNESS_MAX_TEST" |> Int32.TryParse with
        | true, n when n > 0 -> n
        | _ -> 2000

    /// The FsCheck configuration with maxTest cases.
    let config = { FsCheckConfig.defaultConfig with maxTest = maxTest }

    /// A tenth of the cases of config: a solve case takes up to 40 ms.
    let solveConfig = { config with maxTest = max 1 (maxTest / 10) }

    /// Cases of op with two generated value ranges.
    let calcCase op =
        Gen.map2 (fun a b -> op, a, b) Gens.valueRangeGen Gens.valueRangeGen
        |> Arb.fromGen

    /// Cases of two generated value ranges.
    let pairCase = Gen.two Gens.valueRangeGen |> Arb.fromGen

    /// A property test named name that checks every case of arb with check, under config.
    let propWith config name arb check =
        testPropertyWithConfig config name (Prop.forAll arb (check >> toProp))

    /// A property test under config.
    let prop name arb check = propWith config name arb check


    /// The soundness properties and the regression and counterexample tests.
    [<Tests>]
    let tests =
        testList
            "Soundness"
            [
                for op in [ Mul; Div; Add; Sub ] do
                    prop $"calc all values %A{op} contains every result" (calcCase op) (calcIsSound false)
                    prop $"calc min incr max %A{op} contains every result" (calcCase op) (calcIsSound true)

                prop "applyExpr keeps the members of both ranges" pairCase applyExprKeeps
                prop "applyExpr adds no member" pairCase applyExprNarrows
                prop "isSubSetOf accepts members of the range only" pairCase isSubSetOfIsSound

                for onlyMinIncrMax, mode in [ false, "all values"; true, "min incr max" ] do
                    propWith
                        solveConfig
                        $"Equation.solve %s{mode} keeps the solution and narrows"
                        (Systems.caseGen 1 |> Arb.fromGen)
                        (equationSolveIsSound onlyMinIncrMax)

                    propWith
                        solveConfig
                        $"Solver.solveAll %s{mode} keeps the solution and narrows"
                        (Systems.caseGen 4 |> Arb.fromGen)
                        (solverIsSound onlyMinIncrMax)

                Closed.tests
                Falsified.tests
            ]
