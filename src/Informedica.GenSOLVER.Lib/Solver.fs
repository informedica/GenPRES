namespace Informedica.GenSolver.Lib


/// Solves a list of product and sum equations, solving again every equation that holds a changed variable until no
/// variable changes. Returns the equations with the errors when solving fails.
module Solver =

    module EQD = Equation.Dto
    module Name = Variable.Name

    open Types

    /// <summary>
    /// Sort a list of equations by the name of the
    /// first variable in the equation.
    /// </summary>
    /// <param name="eqs">The list of Equations</param>
    let sortByName eqs =
        eqs
        |> List.sortBy (fun e -> e |> Equation.toVars |> List.head |> Variable.getName)


    /// <summary>
    /// Format a set of equations to print.
    /// Using f to allow additional processing
    /// of the string.
    /// </summary>
    /// <param name="exact">Whether to print the exact value</param>
    /// <param name="pf">The print function</param>
    /// <param name="eqs">The equations to print</param>
    let printEqs exact pf eqs =

        "equations result:\n" |> pf

        eqs
        |> sortByName
        |> List.map (Equation.toString exact)
        |> List.iteri (fun i s -> $"%i{i}.\t%s{s}" |> pf)

        "-----" |> pf

        eqs


    /// <summary>
    /// Checks whether a list of <c>Equation</c> eqs
    /// contains an <c>Equation</c> eq
    /// </summary>
    /// <param name="eq">The <c>Equation</c> to check for</param>
    /// <param name="eqs">The list of <c>Equation</c> to check in</param>
    let contains eq eqs = eqs |> List.exists ((=) eq)


    /// <summary>
    /// Replace a list of <c>Variable</c> vs
    /// in a list of <c>Equation</c> es, return
    /// a list of replaced <c>Equation</c> and a list
    /// of unchanged <c>Equation</c>
    /// </summary>
    /// <param name="vars">The list of <c>Variable</c> to replace</param>
    /// <param name="eqs">The list of <c>Equation</c> to replace in</param>
    let replace vars eqs =
        let rpl, rst =
            eqs
            |> List.partition (fun e -> vars |> List.exists (fun v -> e |> Equation.contains v))

        vars |> List.fold (fun acc v -> acc |> List.map (Equation.replace v)) rpl, rst


    /// <summary>
    /// Sort a list of equations by the number of
    /// total values in the equation.
    /// </summary>
    /// <param name="onlyMinMax">Whether only min incr max is calculated</param>
    /// <param name="eqs">The list of Equations</param>
    let sortQue onlyMinMax eqs =
        eqs
        |> List.map (fun eq -> eq |> Equation.count onlyMinMax, eq)
        |> List.sortBy fst //Equation.countProduct


    /// <summary>
    /// Solve a set of equations.
    /// </summary>
    /// <param name="onlyMinIncrMax">Whether to only use min, incr and max</param>
    /// <param name="log">The log function</param>
    /// <param name="sortQue">The sort function for the que. Called only when equations were put back on the queue
    /// or changed in it; it must keep the order of the tail of a sorted queue.</param>
    /// <param name="var">An option variable to solve for</param>
    /// <param name="eqs">The equations to solve</param>
    /// <typeparam name="'a"></typeparam>
    /// <returns></returns>
    let solve onlyMinIncrMax log sortQue var eqs =

        let solveE n eqs eq =
            try
                Equation.solve onlyMinIncrMax log eq
            with
            | Exceptions.SolverException errs ->
                (n, errs, eqs)
                |> Exceptions.SolverErrored
                |> Exceptions.raiseExc (Some log) errs
            | e ->
                e |> Exceptions.UnexpectedException |> Logger.logError log

                reraise ()

        // The queue and the accumulated equations together always hold all the equations, so the loop limit is
        // computed once
        let maxLoops = (eqs |> List.length) * Constants.MAX_LOOP_COUNT

        // The queue is sorted only when equations were put back on it or changed in it; the tail of a sorted queue
        // is still sorted
        let rec loop isSorted n que acc =
            match acc with
            | Error _ -> acc
            | Ok acc ->
                let n = n + 1

                if n > maxLoops then
                    (n, que @ acc)
                    |> Exceptions.SolverTooManyLoops
                    |> Exceptions.raiseExc (Some log) []

                let que =
                    if isSorted then
                        que
                    else
                        let sorted = que |> sortQue onlyMinIncrMax

                        Logger.logDebugLazy log (fun () -> (n, sorted) |> Events.SolverLoopedQue)

                        sorted |> List.map snd

                match que with
                | [] -> acc |> Ok
                | eq :: tail ->
                    // need to calculate a result first to enable tail call optimization
                    let q, r, isSorted =
                        // An equation that cannot change is put on the accumulated equations,
                        // unless its variables are all solved: then it is evaluated. A sum with
                        // mismatched units always goes to the solve, which returns the unit mismatch error
                        if
                            eq |> Equation.isSolvable |> not
                            && eq |> Equation.isSolved |> not
                            && eq |> Equation.hasSumUnitMismatch |> not
                        then
                            tail, [ eq ] |> List.append acc |> Ok, true
                        // Else go solve the equation
                        else
                            match eq |> solveE n (acc @ que) with
                            // Equation is changed, so every other equation can
                            // be changed as well (if changed vars are in the other
                            // equations) so start new
                            | eq, Changed cs ->
                                let vars = cs |> List.map fst
                                // find all eqs with vars in acc and put these back on que
                                let rpl, rst = acc |> replace vars
                                // replace vars in the que tail
                                let es1, es2 = tail |> replace vars
                                let que = es1 |> List.append es2 |> List.append rpl
                                // the tail stays sorted when no equation was put back or changed in it
                                let isSorted = rpl |> List.isEmpty && es1 |> List.isEmpty

                                que, rst |> List.append [ eq ] |> Ok, isSorted

                            // Equation did not in fact change, so put it to
                            // the accumulated equations and go on with the rest
                            | eq, Unchanged -> tail, [ eq ] |> List.append acc |> Ok, true

                            | eq, Errored m ->
                                let eqs =
                                    [ eq ] // TODO: check if this is right
                                    |> List.append acc
                                    |> List.append que

                                [], Error(eqs, m), true

                    loop isSorted n q r

        match var with
        | None -> eqs, []
        | Some var -> eqs |> replace [ var ]
        |> function
            | rpl, rst ->
                try
                    match rpl with
                    | [] -> eqs |> Ok
                    | _ ->
                        Logger.logDebugLazy log (fun () -> (onlyMinIncrMax, rpl) |> Events.SolverStartSolving)

                        loop false 0 rpl (Ok rst)
                with
                | Exceptions.SolverException errs -> Error(rpl @ rst, errs)
                | e ->
                    e |> Exceptions.UnexpectedException |> Logger.logError log
                    reraise ()

                |> function
                    | Ok eqs ->
                        Logger.logDebugLazy log (fun () -> eqs |> Events.SolverFinishedSolving)

                        eqs |> Ok
                    | Error(eqs, m) ->
                        Logger.logDebugLazy log (fun () -> eqs |> Events.SolverFinishedSolving)

                        Error(eqs, m)


    /// <summary>
    /// Solve a set of equations for a specific variable.
    /// </summary>
    /// <param name="onlyMinIncrMax">Whether to only use min, incr and max</param>
    /// <param name="log">The log function</param>
    /// <param name="sortQue">The sort function for the que</param>
    /// <param name="vr">The variable to solve for</param>
    /// <param name="eqs">The equations to solve</param>
    /// <typeparam name="'a"></typeparam>
    /// <returns></returns>
    let solveVariable onlyMinIncrMax log sortQue vr eqs =
        let n1 = eqs |> List.length
        let solve = solve onlyMinIncrMax log sortQue (Some vr)

        match solve eqs with
        | Error(eqs, errs) -> Error(eqs, errs)
        | Ok eqs ->
            //TODO: need to clean up the number check
            let n2 = eqs |> List.length

            if n2 <> n1 then
                invalidOp $"not the same number of eqs, was: {n1}, now {n2}"
            else
                Ok eqs


    /// <summary>
    /// Solve a set of equations for all variables.
    /// </summary>
    /// <param name="onlyMinIncrMax">Whether to only use min, incr and max</param>
    /// <param name="log">The log function</param>
    /// <param name="eqs">The equations to solve</param>
    /// <typeparam name="'a"></typeparam>
    /// <returns></returns>
    let solveAll onlyMinIncrMax log eqs =
        let n1 = eqs |> List.length
        let solve = solve onlyMinIncrMax log sortQue None

        match solve eqs with
        | Error(eqs, errs) -> Error(eqs, errs)
        | Ok eqs ->
            //TODO: need to clean up the number check
            let n2 = eqs |> List.length

            if n2 <> n1 then
                invalidOp $"not the same number of eqs, was: {n1}, now {n2}"
            else
                Ok eqs
