namespace Informedica.Utils.Lib

/// Finds, replaces, removes and counts the elements of a list and builds the rotations and combinations of lists.
[<RequireQualifiedAccess>]
module List =

    open Informedica.Utils.Lib.BCL


    /// Concatenates two lists, placing the elements of xs2 before the elements of xs1.
    /// /// Example: [1;2] |> prepend [3;4] = [1;2;3;4]
    let prepend xs1 xs2 = xs1 |> List.append xs2


    /// Prism onto the element at index i of a list: getOpt returns it when the
    /// list is long enough, set replaces it in place and is a no-op otherwise.
    /// Matches Aether's Optics.List.pos_, which the ZForm optics compose onto.
    let pos_ (i: int) : Informedica.Utils.Lib.Optics.Prism<'v list, 'v> =
        (fun xs -> if List.length xs > i then Some(List.item i xs) else None),
        (fun v xs -> xs |> List.mapi (fun j x -> if j = i then v else x))


    //----------------------------------------------------------------------------
    // Change lists
    //----------------------------------------------------------------------------


    /// In summary, the remove function removes the first element in the list
    /// that satisfies the given predicate, while keeping the order of the other
    /// elements intact. If no element satisfying the predicate is found,
    /// the original list is returned unchanged.
    let remove pred xs =
        match xs |> List.tryFindIndex pred with
        | Some ind -> xs |> List.mapi (fun i x -> if i = ind then None else Some x) |> List.choose id
        | None -> xs


    /// Replace an element x in a list xs
    /// when the pred function returns true.
    /// Note: will only replace the *first* element
    /// that satisfies the condition in pred
    /// Example: [1;2;3;2] |> replace (fun x -> x = 2) 4 = [1;4;3;2]
    let replace pred x xs =
        match List.tryFindIndex pred xs with
        | Some ind ->
            let before = xs |> List.take ind
            let after = xs |> List.skip (ind + 1)
            before @ [ x ] @ after
        | None -> xs


    /// filter a list of lists
    let listFilter p = List.filter (List.exists p)


    let collectLists p = List.collect (List.filter p)


    let pickList pl (xs: 'a List) =
        match pl with
        | [] -> xs
        | _ -> [ for i in pl -> xs[i] ]


    let removeFirst pred =
        List.fold
            (fun acc x ->
                let b, xs = acc

                if b then (true, x :: (acc |> snd))
                else if x |> pred then (true, xs)
                else (false, x :: (acc |> snd))
            )
            (false, [])
        >> snd


    /// <summary>
    /// Generate all possible cyclic rotations of a list. Each rotation moves
    /// one element from its current position to the front, creating n different
    /// arrangements where n is the length of the list.
    /// </summary>
    /// <param name="xs">The input list to rotate</param>
    /// <returns>An array of lists containing all possible rotations</returns>
    /// <example>
    /// <code>
    /// rotations [1; 2; 3]
    /// // Returns: [| [1; 2; 3]; [2; 1; 3]; [3; 1; 2] |]
    ///
    /// rotations ["A"; "B"]
    /// // Returns: [| ["A"; "B"]; ["B"; "A"] |]
    ///
    /// rotations [42]
    /// // Returns: [| [42] |]
    ///
    /// rotations []
    /// // Returns: [| |]
    /// </code>
    /// </example>
    let rotations xs =
        let n = xs |> List.length

        if n <= 1 then
            [ xs ]
        elif n = 2 then
            [ [ xs[0]; xs[1] ]; [ xs[1]; xs[0] ] ]
        else
            let y = xs[0]
            let xs = xs |> List.tail
            let n = n - 2

            [
                y :: xs
                for i in 0..n do
                    match i with
                    | 0 -> xs[0] :: y :: xs[1..n]
                    | _ when i = n -> xs[n] :: y :: xs[0 .. n - 1]
                    | _ -> xs[i] :: y :: xs[0 .. i - 1] @ xs[i + 1 .. n]
            ]


    //----------------------------------------------------------------------------
    // Logic
    //----------------------------------------------------------------------------

    let hasExactlyOne pred xs = xs |> List.filter pred |> List.length = 1


    //----------------------------------------------------------------------------
    // Find
    //----------------------------------------------------------------------------


    let tryFindInList pred xs = xs |> List.collect id |> List.tryFind pred

    /// Try to find the first element with n
    /// in a list of list xsl
    /// with a function get to
    /// get n from an element
    let tryFindFirst get n xs =
        let pred x = x |> get = n

        match xs |> List.filter (fun xs -> xs |> List.exists pred) with
        | [] -> None
        | xs :: _ -> xs |> List.find pred |> Some


    let tryFindRest pred xs =
        let rec find x xs notx =
            match xs with
            | [] -> x, notx
            | h :: tail ->
                if h |> pred then
                    find (Some h) tail notx
                else
                    find x tail ([ h ] |> List.append notx)

        find None xs []


    //----------------------------------------------------------------------------
    // Other
    //----------------------------------------------------------------------------


    let headTail xs =
        match xs with
        | [] -> (None, None)
        | h :: tail ->
            match tail |> List.rev with
            | [] -> (Some h, None)
            | t :: _ -> (Some h, Some t)


    let inline isConsecutive zero diff xs =
        match xs with
        | []
        | [ _ ] -> false
        | _ ->
            xs
            |> List.sort
            |> List.fold
                (fun acc x ->
                    let isC, prev = acc

                    if prev = zero then
                        (true, x)
                    else
                        (x - prev = diff && isC, x)

                )
                (true, zero)
            |> fst


    let countByList xs1 xs2 =
        xs2
        |> List.append xs1
        |> List.countBy id
        |> List.map (fun (k, v) -> k, v - 1)
        |> List.sortBy (fun (k, _) ->
            match xs1 |> List.tryFindIndex ((=) k) with
            | Some i -> i
            | None ->
                xs1
                |> String.concat ", "
                |> sprintf "countByList couldn't find %s in %s" k
                |> System.Collections.Generic.KeyNotFoundException
                |> raise
        )

    let inline findNearestMax n ns =
        match ns with
        | [] -> n
        | _ ->
            let n = if n > (ns |> List.max) then ns |> List.max else n

            ns
            |> List.sort
            |> List.rev
            |> List.fold (fun x a -> if (a - x) < (n - x) then x else a) n


    let removeDuplicates xs =
        xs
        |> List.fold
            (fun xs x ->
                if xs |> List.exists ((=) x) then
                    xs
                else
                    [ x ] |> List.append xs
            )
            []


    let distinct xs = xs |> Seq.ofList |> Seq.distinct |> Seq.toList


    let replaceOrAdd pred x xs =
        if xs |> List.exists pred then
            xs |> replace pred x
        else
            x :: xs


    let someIfOne =
        function
        | [ x ] -> Some x
        | _ -> None


    /// The values of the options when every option has a value; None when one has none.
    let sequenceOption xs =
        if xs |> List.forall Option.isSome then
            xs |> List.choose id |> Some
        else
            None


    /// Every combination of one element of each list, in order: no lists give one empty
    /// combination, and an empty list gives none.
    let combinations xss =
        (xss, [ [] ])
        ||> List.foldBack (fun xs acc ->
            [
                for x in xs do
                    for rest in acc do
                        x :: rest
            ]
        )


    //----------------------------------------------------------------------------
    // String functions
    //----------------------------------------------------------------------------

    let inline toString xs =
        match xs with
        | [] -> "[]"
        | _ ->
            let s = xs |> List.fold (fun s x -> s + string x + ";") "["
            (s |> String.subString 0 ((s |> String.length) - 1)) + "]"


    let inline toString2 xs =
        xs
        |> toString
        |> String.replace "[" ""
        |> String.replace "]" ""
        |> String.replace ";" ","
