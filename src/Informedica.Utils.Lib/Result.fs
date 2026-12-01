namespace Informedica.Utils.Lib


/// Returns the value of an Ok result. Raises an InvalidOperationException for an Error result.
[<RequireQualifiedAccess>]
module Result =

    let get =
        function
        | Ok r -> r
        | Error _ -> invalidOp "cannot get result from Error"

    /// Holds the Unquote tests of the Result get function.
    module Tests =

        open Swensen.Unquote

        // Test get
        let testGet () =
            let result = Ok 1 in
            let actual = get result in
            let expected = 1 in
            test <@ actual = expected @>

        // Test get error
        let testGetError () = raises<System.Exception> <@ Error "error" |> get @>

        // Test all
        let testAll () =
            testGet ()
            testGetError ()
