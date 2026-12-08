namespace Informedica.GenSolver.Lib


/// Creates, inspects and solves an equation whose first variable is the product or the sum of the other variables.
module Equation =

    open System
    open Informedica.Utils.Lib
    open Informedica.GenUnits.Lib

    open Types
    open Variable.Operators

    module Name = Variable.Name
    module ValueRange = Variable.ValueRange

    /// Writes a solve result as text: unchanged, the changed variables with the changed properties, or the errors.
    module SolveResult =


        module Property = Variable.ValueRange.Property

        /// <summary>
        /// Get the string representation of a SolveResult
        /// </summary>
        let toString =
            function
            | Unchanged -> "Unchanged"
            | Changed cs ->
                let toStr (var: Variable, props) =
                    $"""changes: {var.Name |> Variable.Name.toStringReplace true}: {props |> Set.map (Property.toString false) |> String.concat ", "}"""

                if cs |> List.isEmpty then
                    ""
                else
                    cs |> List.map toStr |> String.concat ", "
            | Errored ms -> ms |> List.map string |> String.concat ", "


    /// <summary>
    /// Create an <c>Equation</c> with an y and
    /// xs. Fails if a variable is added more
    /// than one time using the fail function.
    /// The type of Equation product or sum
    /// is determined by the constructor c.
    /// </summary>
    let create c succ fail (y, xs) =
        y :: xs
        |> List.filter (fun v -> y :: xs |> List.filter (Variable.eqName v) |> List.length > 1)
        |> function
            | [] -> (y, xs) |> c |> succ
            | duplicates -> duplicates |> Exceptions.EquationDuplicateVariables |> fail


    /// <summary>
    /// Create a <c>ProductEquation</c> with an y and
    /// xs. Fails if a variable is added more
    /// than one time using the fail function.
    /// </summary>
    let createProductEq = create ProductEquation


    /// <summary>
    /// Create a <c>SumEquation</c> with an y and
    /// xs. Fails if a variable is added more
    /// than one time using the fail function.
    /// </summary>
    let createSumEq = create SumEquation


    /// <summary>
    /// Create a <c>ProductEquation</c> with an y and
    /// xs. Fails if a variable is added more
    /// than one time, raising an exception.
    /// </summary>
    let createProductEqExc = createProductEq id (Exceptions.raiseExc None [])


    /// <summary>
    /// Create a <c>SumEquation</c> with an y and
    /// xs. Fails if a variable is added more
    /// than one time, raising an exception.
    /// </summary>
    let createSumEqExc = createSumEq id (Exceptions.raiseExc None [])


    /// <summary>
    /// Apply fp to a <c>ProductEquation</c> and
    /// fs to a <c>SumEquation</c>.
    /// </summary>
    let apply fp fs =
        function
        | ProductEquation(y, xs) -> fp y xs
        | SumEquation(y, xs) -> fs y xs


    /// <summary>
    /// Check whether an <c>Equation</c> is a product equation
    /// </summary>
    let isProduct = apply (fun _ _ -> true) (fun _ _ -> false)


    /// <summary>
    /// Check whether an <c>Equation</c> is a sum equation
    /// </summary>
    let isSum = apply (fun _ _ -> true) (fun _ _ -> false)


    /// <summary>
    /// Turn an <c>Equation</c> into a list of <c>Variable</c>
    /// </summary>
    let toVars =
        let f y xs = y :: xs
        apply f f


    /// <summary>
    /// Get the count of <c>Variable</c>s in an <c>Equation</c>
    /// </summary>
    /// <param name="onlyMinMax">Whether only min max is used</param>
    /// <param name="eq">The equation</param>
    let count onlyMinMax eq =
        let vars = eq |> toVars

        if vars |> List.forall Variable.isSolved then
            Int32.MaxValue
        else
            let b =
                let n = vars |> List.filter Variable.isSolved |> List.length
                (vars |> List.length) - n = 1

            if b then
                -100
            else if onlyMinMax then
                if vars |> List.length <= 1 then
                    0
                else
                    let incrCount =
                        vars
                        |> List.skip 1
                        |> List.filter (fun var ->
                            // prioritize increment calculations
                            // when only min max to avoid loops
                            var.Values |> ValueRange.getIncr |> Option.isSome || var |> Variable.isSolved
                        )
                        |> List.length

                    if (vars |> List.length) - incrCount = 1 then
                        -50
                    else if vars |> List.exists Variable.isSolved then
                        -20
                    else
                        vars |> List.fold (fun (acc: int) v -> (+) (v |> Variable.count) acc) 0
            else
                vars |> List.fold (fun (acc: int) v -> (+) (v |> Variable.count) acc) 0


    /// <summary>
    /// Get product of the <c>Variable</c>s in an <c>Equation</c>
    /// </summary>
    let countProduct eq =
        //match eq with
        //| SumEquation _ -> -1
        //| _ ->
        eq
        |> toVars
        |> List.fold
            (fun acc v ->
                let c = v |> Variable.count
                (if c = 0 then 1 else c) * acc
            )
            1


    /// <summary>
    /// Get the string representation of an <c>Equation</c>
    /// </summary>
    let toString exact eq =
        let op = if eq |> isProduct then " * " else " + "
        let varToString = Variable.toString exact

        match eq |> toVars with
        | [] -> ""
        | [ _ ] -> ""
        | y :: xs -> $"""{y |> varToString} = {xs |> List.map varToString |> String.concat op}"""


    /// <summary>
    /// Get the string representation of an <c>Equation</c>
    /// </summary>
    let toStringShort eq =
        let op = if eq |> isProduct then " * " else " + "
        let varToString = Variable.toStringShort

        match eq |> toVars with
        | [] -> ""
        | [ _ ] -> ""
        | y :: xs -> $"""{y |> varToString} = {xs |> List.map varToString |> String.concat op}"""


    /// <summary>
    /// Make sure that the <c>Variables</c> in the
    /// <c>Equation</c> can only contain positive
    /// non-zero values.
    /// </summary>
    let nonZeroOrNegative eq =
        let set c y xs =
            let y = y |> Variable.setNonZeroAndPositive
            let xs = xs |> List.map Variable.setNonZeroAndPositive
            (y, xs) |> c

        let fp = set ProductEquation
        let fs = set SumEquation
        eq |> apply fp fs


    /// <summary>
    /// Check whether an <c>Equation</c> contains
    /// a <c>Variable</c> v
    /// </summary>
    let contains v = toVars >> (List.exists (Variable.eqName v))


    /// <summary>
    /// Check whether <c>Equation</c>s
    /// eq1 and eq2 are equal
    /// </summary>
    let equals eq1 eq2 =
        let vrs1 = eq1 |> toVars
        let vrs2 = eq2 |> toVars

        vrs1 |> List.forall (fun vr -> vrs2 |> List.exists (Variable.eqName vr))
        && ((eq1 |> isProduct) && (eq2 |> isProduct) || (eq1 |> isSum) && (eq2 |> isSum))


    /// <summary>
    /// Find a <c>Variable</c> vr in
    /// an <c>Equation</c> eq and return
    /// the result in a list
    /// </summary>
    let find var eq =
        eq
        |> toVars
        |> List.filter (fun v -> v |> Variable.getName = (var |> Variable.getName))


    /// <summary>
    /// Find a <c>Variable</c> with <c>Name</c>
    /// n in an <c>Equation</c> eq
    /// and return the result as a list
    /// </summary>
    let findName n eq =
        eq |> toVars |> List.filter (fun vr -> vr |> Variable.getName = n)


    /// <summary>
    /// Replace a <c>Variable</c> v in the
    /// <c>Equation</c> e.
    /// </summary>
    let replace var eq =
        let r c v vs =
            let vs = vs |> List.replace (Variable.eqName v) v
            c id (fun _ -> eq) ((vs |> List.head), (vs |> List.tail))

        let fp y xs = r createProductEq var (y :: xs)
        let fs y xs = r createSumEq var (y :: xs)
        eq |> apply fp fs


    /// <summary>
    /// Check whether an equation is solved
    /// </summary>
    let isSolved =
        function
        | ProductEquation(y, xs)
        | SumEquation(y, xs) -> y :: xs |> List.forall Variable.isSolved


    /// <summary>
    /// Check whether an equation will change by calc
    /// This is different from <c>isSolved</c>!! If all
    /// the variables hold every non-negative value, then the equation
    /// is not solvable but is also not solved.
    /// </summary>
    let isSolvable =
        function
        | ProductEquation(y, xs)
        | SumEquation(y, xs) ->
            let es = y :: xs

            es |> List.exists Variable.isSolvable
            && es |> List.filter Variable.isNonNegative |> List.length > 1 |> not


    /// <summary>
    /// Check whether an equation is valid
    /// </summary>
    /// <param name="onlyMinIncrMax">Only calculate min/incr/max</param>
    /// <param name="eq">The equation</param>
    let check onlyMinIncrMax eq =
        let isSub op (y: Variable) (xs: Variable list) =
            match xs with
            | [] -> true
            | _ ->
                if y |> Variable.isValSet && xs |> List.forall Variable.isValSet then
                    y.Values |> ValueRange.valueSetIsSubsetOf (xs |> List.reduce op).Values
                else
                    true

        if not onlyMinIncrMax && (eq |> isSolvable || eq |> isSolved) then
            match eq with
            | ProductEquation(y, xs) -> xs |> isSub (^*) y
            | SumEquation(y, xs) -> xs |> isSub (^+) y

        else
            true


    /// True when a sum equation holds variables with a known unit in more than one unit group,
    /// so the values cannot be added. A variable without a unit, or with the dimensionless zero
    /// unit, matches any unit, as in the addition of two value units. A product equation is
    /// never a mismatch, as any two units can be multiplied or divided.
    let hasSumUnitMismatch eq =
        match eq with
        | ProductEquation _ -> false
        | SumEquation(y, xs) ->
            y :: xs
            |> List.choose Variable.getUnit
            |> List.filter ((<>) ZeroUnit)
            |> function
                | [] -> false
                | u :: us -> us |> List.exists (ValueUnit.Group.eqsGroup u >> not)


    /// <summary>
    /// Get the string representation of a calculation
    /// </summary>
    let calculationToString b op1 op2 y xs =
        let varToStr = if b then Variable.toString b else Variable.toStringShort

        let opToStr op = $" {op |> Variable.Operators.toString} "

        let cost = xs |> List.map Variable.count |> List.reduce (*)
        let x1 = xs |> List.head
        let xs = xs |> List.filter (fun x -> x.Name <> x1.Name)

        $"""{y |> varToStr} = {x1 |> varToStr}{op2 |> opToStr}{xs |> List.map varToStr |> String.concat (op1 |> opToStr)} (cost: {cost})"""


    /// Performs the calculations on the vars, except for the variable named skip, and returns the first variable that
    /// changes.
    let private calcVars log op1 op2 skip vars =
        // perform a calculation with op1 for list reduction and
        // op1 for the first var and the reduced list
        // i.e., a = b + c + d -> b = a - (c + d)
        // op1 = (+) and op2 = (-)
        let calc op1 op2 xs =
            match xs with
            | [] -> None
            | [ x ] -> Some x
            | y :: xs -> y |> op2 <| (xs |> List.reduce op1) |> Some

        // optimization to skip the most expensive calculation
        // let c = vars |> List.length

        vars
        |> List.fold
            (fun (n, acc) vars ->
                let n = n + 1

                if acc |> Option.isSome then
                    n, acc
                else
                    match vars with
                    | _, []
                    | _, [ _ ] -> n, acc
                    | i, y :: xs ->
                        // skip the calculation if the variable is already solved, or if the variable
                        // changed in the pass before: the other variables did not change since then
                        if y |> Variable.isSolved || skip = Some y.Name then
                            None
                        else
                            let op2 = if i = 0 then op1 else op2
                            // log starting the calculation
                            Logger.logDebugLazy log (fun () -> (op1, op2, y, xs) |> Events.EquationStartCalculation)

                            xs |> calc op1 op2
                        |> function
                            | None ->
                                // log finishing the calculation
                                Logger.logDebugLazy
                                    log
                                    (fun () -> (y :: xs, false) |> Events.EquationFinishedCalculation)

                                n, None
                            | Some var ->
                                let yNew = y @<- var

                                if yNew <> y then
                                    // log finishing the calculation
                                    Logger.logDebugLazy
                                        log
                                        (fun () -> ([ yNew ], true) |> Events.EquationFinishedCalculation)

                                    n, Some yNew
                                else
                                    // log finishing the calculation
                                    Logger.logDebugLazy
                                        log
                                        (fun () -> ([], false) |> Events.EquationFinishedCalculation)

                                    n, None
            )
            (0, None)
        |> snd


    // loop until no changes are detected, i.e.
    // calcVars returns None
    [<TailCall>]
    let rec private loop log onlyMinIncrMax op1 op2 skip acc vars =
        let vars =
            if onlyMinIncrMax then
                vars
            else
                vars
                |> List.sortBy (fun (_, xs) -> xs |> List.tail |> List.sumBy Variable.count)

        match calcVars log op1 op2 skip vars with
        | None -> acc, vars
        | Some var ->
            // No re-sort here: the top of the next loop iteration re-sorts by
            // Variable.count (sum) before calcVars runs, so any ordering applied
            // here is immediately overwritten and never reaches calcVars. The
            // loop's final vars list is consumed by index (List.find (fst = 0)),
            // so its order is irrelevant. Dropping this sort removed ~half the
            // per-iteration List.sortBy cost with no behavioural change.
            let vars =
                vars
                |> List.map (fun (i, xs) -> i, xs |> List.replace (Variable.eqName var) var)

            let acc = acc |> List.replaceOrAdd (Variable.eqName var) var

            // the pass ends at the first variable that changes, so the next pass skips that variable
            loop log onlyMinIncrMax op1 op2 (Some var.Name) acc vars


    /// The actual solving function
    let private solve_ onlyMinIncrMax log eq =

        let reorder = List.rotations >> List.mapi (fun i x -> i, x)

        // a sum of values in different unit groups cannot be calculated or checked, so it is an
        // error before anything else is done with the equation
        if eq |> hasSumUnitMismatch then
            eq |> Exceptions.EquationSumUnitMismatch |> Exceptions.raiseExc None []

        // an equation whose variables all hold one value cannot change, but it can be
        // false: the single values of the order may contradict it. The check runs on
        // values in both modes, as single values are value sets, and a min max check
        // decides nothing
        if eq |> isSolved then
            if eq |> check false then
                eq, Unchanged
            else
                let errs = [ Exceptions.SolverInvalidEquations [ eq ] ]
                errs |> List.iter (Logger.logError log)
                eq, Errored errs
        else
            // log starting the equation solve
            Logger.logDebugLazy log (fun () -> (onlyMinIncrMax, eq) |> Events.EquationStartedSolving)

            // get the vars and the matching operators: op1 reduces the list and
            // op2 combines the first var with the reduced list,
            // i.e., a = b + c + d -> b = a - (c + d), op1 = (+) and op2 = (-)
            let vars, op1, op2 =
                match eq with
                | ProductEquation(y, xs) ->
                    if onlyMinIncrMax then
                        y :: xs, (@*), (@/)
                    else
                        y :: xs, (^*), (^/)
                | SumEquation(y, xs) ->
                    if onlyMinIncrMax then
                        y :: xs, (@+), (@-)
                    else
                        y :: xs, (^+), (^-)
            // reorder the vars such that
            // a = b + d becomes a list representing
            // [ a = b + d; b = a - d; d = a - b ]
            let vars = vars |> reorder
            // loop until no changes are detected, i.e.
            // calcVars returns None
            vars
            |> loop log onlyMinIncrMax op1 op2 None []
            |> fun (changed, vars) ->
                if changed |> List.isEmpty then
                    eq, Unchanged
                else
                    // calculate which vars are changed from the original eq
                    let solveResult =
                        let vars = eq |> toVars

                        changed
                        |> List.map (fun v2 ->
                            vars
                            |> List.tryFind (Variable.eqName v2)
                            |> function
                                | Some v1 -> v2, v2.Values |> Variable.ValueRange.diffWith v1.Values
                                | None ->
                                    raise (
                                        System.Collections.Generic.KeyNotFoundException $"cannot find {v2}! in {vars}!"
                                    )
                        )
                        |> List.filter (snd >> Set.isEmpty >> not)
                        |> Changed

                    let y, xs =
                        let vars = vars |> List.find (fst >> (=) 0) |> snd
                        vars |> List.head, vars |> List.tail

                    (match eq with
                     | ProductEquation _ -> createProductEqExc (y, xs)
                     | SumEquation _ -> createSumEqExc (y, xs)
                     , solveResult)
                    |> fun (eq, sr) ->
                        // log finishing equation solving
                        Logger.logDebugLazy log (fun () -> (eq, sr) |> Events.EquationFinishedSolving)

                        eq, sr


    /// <summary>
    /// Solve an equation eq and return the resulting eq with
    /// the variables that were changed as a SolveResult
    /// </summary>
    /// <param name="onlyMinIncrMax">Calculate only Min, Incr and Max if true</param>
    /// <param name="log">The logger to log solving steps</param>
    /// <param name="eq">The equation</param>
    /// <returns>The resulting equation and the changed variables</returns>
    /// <exception cref="Exceptions.SolverException">If solving the equation runs into an error</exception>
    let solve onlyMinIncrMax log eq =
        try
            solve_ onlyMinIncrMax log eq
        with Exceptions.SolverException errs ->
            errs |> List.iter (Logger.logError log)

            eq, Errored errs


    /// Holds the Dto of an equation and converts an equation to and from the Dto. Raises a solver exception for an
    /// empty variable list or duplicate variables.
    module Dto =

        type VariableDto = Variable.Dto.Dto

        /// Dto for an Equation
        type Dto =
            {
                Vars: VariableDto[]
                IsProdEq: bool
            }

        /// Create a Dto with vars (variable dto array)
        /// that is either a ProductEquation or a SumEquation
        let create isProd vars =
            {
                Vars = vars
                IsProdEq = isProd
            }

        /// Create a ProductEquation Dto
        let createProd = create true

        /// Create a SumEquation Dto
        let createSum = create false

        /// Return the string representation of a Dto
        let toString exact (dto: Dto) =
            let op = if dto.IsProdEq then "*" else "+"
            let varToString = Variable.Dto.toString exact

            match dto.Vars |> Array.toList with
            | [] -> ""
            | [ _ ] -> ""
            | y :: xs ->
                let s =
                    $"%s{y |> varToString} = "
                    + (xs |> List.fold (fun s v -> s + (v |> varToString) + " " + op + " ") "")

                s.Substring(0, s.Length - 2)


        /// Create a Dto and raise an exception if it fails
        let fromDto dto =
            let succ = id
            let fail = Exceptions.raiseExc None []

            match dto.Vars |> Array.toList with
            | [] -> Exceptions.EquationEmptyVariableList |> fail
            | y :: xs ->
                let y = y |> Variable.Dto.fromDto
                let e = (y, xs |> List.map Variable.Dto.fromDto)

                if dto.IsProdEq then
                    e |> createProductEq succ fail
                else
                    e |> createSumEq succ fail

        /// Create a Dto from an Equation e
        let toDto e =
            let c isProd y xs =
                {
                    Vars = y :: xs |> List.map Variable.Dto.toDto |> List.toArray
                    IsProdEq = isProd
                }

            let fp = c true
            let fs = c false

            e |> apply fp fs
