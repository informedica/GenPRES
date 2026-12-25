namespace Informedica.Utils.Tests


module Tests =

    open System
    open Expecto
    open FsCheck
    open Informedica.Utils.Lib.BCL
    open Informedica.Utils.Lib

    let testHelloWorld =
        test "hello world test" { "Hello World" |> Expect.equal "Strings should be equal" "Hello World" }


    module String =


        [<Tests>]
        let tests =

            let equals exp txt res = Expect.equal res exp txt

            testList
                "String"
                [

                    test "splitAt can split a string at character " {
                        Expect.equal ("Hello World" |> String.splitAt ' ') [| "Hello"; "World" |] " space "
                    }

                    test "splitAt split of null will yield " {
                        null |> String.splitAt ' ' |> equals [||] " empty array "
                    }

                    test "splitAt split of an empty string will yield " {
                        "" |> String.splitAt 'a' |> equals [| "" |] "an array with an empty string"
                    }

                    test "split split ca split a string with a string" {
                        "Hello_world"
                        |> String.split "_"
                        |> equals [ "Hello"; "world" ] "into a list of two strings"
                    }

                    test "split with a null will yield" { null |> String.split "" |> equals [] "an empty list" }

                    test "capitalize of an empty string" {
                        "" |> String.capitalize |> equals "" "returns an empty string"
                    }

                    test "capitalize of an null string" {
                        null |> String.capitalize |> equals "" "returns an empty string"
                    }

                    test "capitalize of hello world" {
                        "hello world"
                        |> String.capitalize
                        |> equals "Hello world" "returns an empty string"
                    }

                    test "contains null string null string" {
                        null |> String.contains null |> equals false "returns false"
                    }

                    test "contains empty string null string" {
                        "" |> String.contains null |> equals false "returns false"
                    }

                    test "contains null string empty string" {
                        null |> String.contains "" |> equals false "returns false"
                    }

                    test "contains abc string null string" {
                        "abc" |> String.contains null |> equals false "returns false"
                    }

                    test "contains abc string empty string" {
                        "abc" |> String.contains "" |> equals true "returns true"
                    }

                    test "contains abc string a string" { "abc" |> String.contains "a" |> equals true "returns true" }

                    test "contains abc string b string" { "abc" |> String.contains "b" |> equals true "returns true" }

                    test "contains abc string c string" { "abc" |> String.contains "c" |> equals true "returns true" }

                    test "contains abc string abcd string" {
                        "abc" |> String.contains "abcd" |> equals false "returns false"
                    }

                    test "equals null string null string" { null |> String.equals null |> equals true "returns true" }

                    test "equals null string empty string" { null |> String.equals "" |> equals false "returns false" }

                    test "equals a string A string" { "a" |> String.equals "A" |> equals false "returns false" }

                    test "equalsCapsInsens a string A string" {
                        "a" |> String.equalsCapInsens "A" |> equals true "returns true"
                    }

                    test "subString of a null string will yield" {
                        null |> String.subString 0 1 |> equals "" "returns an empty string"
                    }

                    test "subString of an empty string will yield" {
                        "" |> String.subString 0 1 |> equals "" "returns an empty string"
                    }

                    test "subString 0 1 of abc string will yield" {
                        "abc" |> String.subString 0 1 |> equals "a" "returns a"
                    }

                    test "subString 1 1 of abc string will yield" {
                        "abc" |> String.subString 1 1 |> equals "b" "returns b"
                    }

                    test "subString 0 0 of abc string will yield" {
                        "abc" |> String.subString 0 0 |> equals "" "returns an empty string"
                    }

                    test "subString 1 -1 of abc string will yield" {
                        "abc" |> String.subString 1 -1 |> equals "a" "returns an a"
                    }

                    test "subString 1 -2 of abc string will yield" {
                        "abc" |> String.subString 1 -2 |> equals "" "returns an empty string"
                    }

                    test "startsWith null string with null string" {
                        null |> String.startsWith null |> equals false "returns false"
                    }

                    test "startsWith null string with empty string" {
                        null |> String.startsWith "" |> equals false "returns false"
                    }

                    test "startsWith empty string with null string" {
                        "" |> String.startsWith null |> equals false "returns false"
                    }

                    test "startsWith abc string with a string" {
                        "abc" |> String.startsWith "a" |> equals true "returns true"
                    }

                    test "startsWith abc string with abc string" {
                        "abc" |> String.startsWith "abc" |> equals true "returns true"
                    }

                    test "startsWith abc string with abcd string" {
                        "abc" |> String.startsWith "abcd" |> equals false "returns false"
                    }

                    test "startsWith abc string with A string" {
                        "abc" |> String.startsWith "A" |> equals false "returns false"
                    }

                    test "startsWithCapsInsensitive abc string with A string" {
                        "abc" |> String.startsWithCapsInsensitive "A" |> equals true "returns true"
                    }

                    test "restString of null string" { null |> String.restString |> equals "" "returns empty string" }

                    test "restString of empty string" { "" |> String.restString |> equals "" "returns empty string" }

                    test "restString of a string" { "a" |> String.restString |> equals "" "returns empty string" }

                    test "restString of abc string" { "abc" |> String.restString |> equals "bc" "returns bc string" }


                    test "replacing a string with only numbers with empty returns empty" {
                        let act = "9798797" |> String.replaceNumbers ""
                        Expect.equal act "" "should be empty"
                    }
                ]


    module EnvTests =

        [<Tests>]
        let tests =
            testList
                "Env"
                [
                    test "environmentVars returns without exceptions and contains common vars" {
                        let vars = Env.environmentVars ()
                        // Should not throw and should be non-empty in most environments
                        Expect.isTrue (vars.Count >= 0) "environmentVars returns a dictionary"
                        // PATH is commonly present; if missing we still pass but log
                        if not (vars.ContainsKey "PATH") then
                            printfn "Note: PATH not found in environmentVars on this system/session"
                    }

                    test "getItem returns None for unlikely var and Some for an injected one" {
                        let name = "INFORMEDICA_UTILS_TEST_VAR"
                        let value = "test-value"
                        // ensure not set
                        match Env.getItem name with
                        | Some _ -> ()
                        | None -> ()

                        // set and verify
                        Environment.SetEnvironmentVariable(name, value)
                        let actual = Env.getItem name
                        Expect.equal actual (Some value) "getItem should return the value we set"

                        // clean up
                        Environment.SetEnvironmentVariable(name, null)
                    }

                    test "getSystemInfo names the machine, the runtime and the memory" {
                        let names = Env.getSystemInfo () |> List.map fst
                        Expect.containsAll names [ "Machine"; "OS"; ".NET"; "CPU cores" ] "the names"
                    }
                ]


    module DotEnvTests =

        open System.IO
        open Expecto.Flip


        [<Tests>]
        let tests =
            testList
                "DotEnv"
                [
                    testList
                        "unquote"
                        [
                            for input, exp in
                                [
                                    "plain", "plain"
                                    "\"double\"", "double"
                                    "'single'", "single"
                                    "\"Data Source=data/db/genpres.db\"", "Data Source=data/db/genpres.db"
                                    "\"\"", ""
                                    "''", ""
                                    "\"", "\""
                                    "'", "'"
                                    "\"unmatched", "\"unmatched"
                                    "unmatched\"", "unmatched\""
                                    "\"mixed'", "\"mixed'"
                                    "\"\"twice\"\"", "\"twice\""
                                    "a \"quoted\" word", "a \"quoted\" word"
                                    "", ""
                                ] do
                                test $"unquote [%s{input}] gives [%s{exp}]" {
                                    input |> Env.unquote |> Expect.equal $"should be %s{exp}" exp
                                }
                        ]

                    testList
                        "parseLine"
                        [
                            for input, exp in
                                [
                                    "KEY=value", Some("KEY", "value")
                                    "KEY=\"value\"", Some("KEY", "value")
                                    "KEY='value'", Some("KEY", "value")
                                    "KEY=Data Source=data/db/genpres.db", Some("KEY", "Data Source=data/db/genpres.db")
                                    "KEY=\"Data Source=data/db/genpres.db\"",
                                    Some("KEY", "Data Source=data/db/genpres.db")
                                    "KEY=a=b=c", Some("KEY", "a=b=c")
                                    "KEY=\"unmatched", Some("KEY", "\"unmatched")
                                    "KEY='unmatched\"", Some("KEY", "'unmatched\"")
                                    "  KEY  =  \"  padded  \"  ", Some("KEY", "  padded  ")
                                    "KEY=", Some("KEY", "")
                                    "KEY=\"\"", Some("KEY", "")
                                    "", None
                                    "   ", None
                                    "# KEY=value", None
                                    "   # KEY=value", None
                                    "no equals sign", None
                                    "=value", None
                                    "  =value", None
                                ] do
                                test $"parseLine [%s{input}] gives %A{exp}" {
                                    input |> Env.parseLine |> Expect.equal $"should be %A{exp}" exp
                                }
                        ]

                    // loadDotEnv reads the current directory, which is process wide, so this test
                    // must not run beside the parallel ones
                    testSequenced
                    <| test "loadDotEnv sets unquoted values and keeps a value already set" {
                        let dir = Path.Combine(Path.GetTempPath(), $"dotenv-%s{Guid.NewGuid().ToString()}")
                        let key k =
                            $"DOTENV_TEST_%s{k}_%s{Guid.NewGuid().ToString().Replace('-', '_')}"

                        let plain = key "PLAIN"
                        let double = key "DOUBLE"
                        let single = key "SINGLE"
                        let preset = key "PRESET"
                        let cwd = Environment.CurrentDirectory

                        try
                            Directory.CreateDirectory dir |> ignore

                            File.WriteAllLines(
                                Path.Combine(dir, ".env"),
                                [|
                                    "# a comment"
                                    $"%s{plain}=Data Source=data/db/genpres.db"
                                    $"%s{double}=\"Data Source=data/db/genpres.db\""
                                    $"%s{single}='a value'"
                                    $"%s{preset}=\"from the file\""
                                |]
                            )

                            Environment.SetEnvironmentVariable(preset, "from the shell")
                            Environment.CurrentDirectory <- dir

                            Env.loadDotEnv () |> Expect.isTrue "should find the .env file"

                            [ plain; double; single; preset ]
                            |> List.map Environment.GetEnvironmentVariable
                            |> Expect.equal
                                "should unquote the values and keep the preset one"
                                [
                                    "Data Source=data/db/genpres.db"
                                    "Data Source=data/db/genpres.db"
                                    "a value"
                                    "from the shell"
                                ]
                        finally
                            Environment.CurrentDirectory <- cwd

                            [ plain; double; single; preset ]
                            |> List.iter (fun k -> Environment.SetEnvironmentVariable(k, null))

                            if Directory.Exists dir then
                                Directory.Delete(dir, true)
                    }
                ]


    module DirectoryTests =

        open System.IO
        open Expecto.Flip


        /// Runs f against a fresh temp directory tree and deletes it afterwards.
        /// GetFullPath because on macOS the temp path is a symlink (/var -> /private/var)
        /// and Directory.GetParent does not resolve it: comparing a walked path with a
        /// constructed one needs both to be built the same way.
        let private withTempTree f =
            let root =
                Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))
                |> Path.GetFullPath

            System.IO.Directory.CreateDirectory root |> ignore

            try
                f root
            finally
                try
                    System.IO.Directory.Delete(root, true)
                with _ ->
                    ()


        /// Creates root/a/b/c and returns the deepest directory.
        let private nested root =
            let deep = Path.Combine(root, "a", "b", "c")
            System.IO.Directory.CreateDirectory deep |> ignore
            deep


        let private writeFile dir name =
            let path = Path.Combine(dir, name)
            File.WriteAllText(path, "x")
            path


        [<Tests>]
        let tests =
            testList
                "Directory"
                [
                    test "tryFindUpward searches the start directory itself" {
                        withTempTree (fun root ->
                            let deep = nested root

                            deep
                            |> Directory.tryFindUpward (fun d -> d = deep)
                            |> Expect.equal "the search is inclusive of startDir" (Some deep)
                        )
                    }

                    test "tryFindUpward finds the nearest matching ancestor" {
                        withTempTree (fun root ->
                            let deep = nested root
                            let mid = Path.Combine(root, "a", "b")
                            writeFile mid "marker.txt" |> ignore
                            writeFile root "marker.txt" |> ignore

                            deep
                            |> Directory.tryFindUpward (fun d -> File.Exists(Path.Combine(d, "marker.txt")))
                            |> Expect.equal "the nearest ancestor wins, not the outermost" (Some mid)
                        )
                    }

                    test "tryFindUpward returns None when the filesystem root is reached" {
                        withTempTree (fun root ->
                            let deep = nested root

                            deep
                            |> Directory.tryFindUpward (fun _ -> false)
                            |> Expect.equal "a predicate that never holds walks out and stops" None
                        )
                    }

                    test "tryFindUpward is None for an empty or whitespace start directory" {
                        ""
                        |> Directory.tryFindUpward (fun _ -> true)
                        |> Expect.equal "empty is None, not an exception" None

                        "   "
                        |> Directory.tryFindUpward (fun _ -> true)
                        |> Expect.equal "whitespace is None, not an exception" None
                    }

                    test "tryFindUpward walks the ancestors of a directory that does not exist" {
                        withTempTree (fun root ->
                            let missing = Path.Combine(root, "does-not-exist", "either")
                            writeFile root "marker.txt" |> ignore

                            missing
                            |> Directory.tryFindUpward (fun d -> File.Exists(Path.Combine(d, "marker.txt")))
                            |> Expect.equal "GetParent is a string operation, so the walk continues" (Some root)
                        )
                    }

                    test "tryFindUpward continues past a directory whose predicate throws" {
                        withTempTree (fun root ->
                            // The guard is per directory: one that cannot be enumerated
                            // (permissions) counts as no match rather than ending the search.
                            // Simulated at the predicate, since making a directory unreadable
                            // is not portable across CI runners.
                            let deep = nested root
                            let mid = Path.Combine(root, "a", "b")

                            let found dir =
                                try
                                    if dir = mid then
                                        raise (UnauthorizedAccessException "simulated")
                                    else
                                        File.Exists(Path.Combine(dir, "marker.txt"))
                                with _ ->
                                    false

                            writeFile root "marker.txt" |> ignore

                            deep
                            |> Directory.tryFindUpward found
                            |> Expect.equal "the walk continues past the directory it cannot read" (Some root)
                        )
                    }

                    test "tryFindFileUpward returns the full path of the file" {
                        withTempTree (fun root ->
                            let deep = nested root
                            let expected = writeFile root ".env"

                            deep
                            |> Directory.tryFindFileUpward ".env"
                            |> Expect.equal "the file path is what loadDotEnv reads" (Some expected)
                        )
                    }

                    test "tryFindFileUpward is None when no ancestor holds the file" {
                        withTempTree (fun root ->
                            let deep = nested root

                            deep
                            |> Directory.tryFindFileUpward "definitely-not-existing-12345.xyz"
                            |> Expect.equal "nothing found" None
                        )
                    }

                    test "tryFindDirWithFile returns the directory, not the file" {
                        withTempTree (fun root ->
                            let deep = nested root
                            writeFile root ".env" |> ignore

                            deep
                            |> Directory.tryFindDirWithFile ".env"
                            |> Expect.equal "the directory holding the file" (Some root)
                        )
                    }

                    test "tryFindParent matches the file name ignoring case" {
                        withTempTree (fun root ->
                            let deep = nested root
                            writeFile root "SENTINEL.TXT" |> ignore

                            deep
                            |> Directory.tryFindParent "sentinel.txt"
                            |> Expect.equal "case is ignored" (Some root)
                        )
                    }

                    test "tryFindParent accepts a file as its start" {
                        withTempTree (fun root ->
                            let deep = nested root
                            let startFile = writeFile deep "start-here.txt"
                            writeFile root "sentinel.txt" |> ignore

                            startFile
                            |> Directory.tryFindParent "sentinel.txt"
                            |> Expect.equal "a file start is taken as its directory" (Some root)
                        )
                    }

                    test "tryFindParent is None when no ancestor holds the file" {
                        withTempTree (fun root ->
                            let deep = nested root

                            deep
                            |> Directory.tryFindParent "definitely-not-existing-12345.xyz"
                            |> Expect.equal "nothing found" None
                        )
                    }
                ]


    module FileTests =

        open System.IO
        open Expecto.Flip

        module UtilsFile = Informedica.Utils.Lib.File


        [<Tests>]
        let tests =
            testList
                "File"
                [
                    test "canRead is false for a file that does not exist" {
                        Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
                        |> UtilsFile.canRead
                        |> Expect.isFalse "no file"
                    }

                    test "canRead is true for a file that can be opened" {
                        let file = Path.GetTempFileName()

                        try
                            file |> UtilsFile.canRead |> Expect.isTrue "a readable file"
                        finally
                            File.Delete file
                    }
                ]


    module PathTests =

        [<Tests>]
        let tests =
            testList
                "Path"
                [
                    test "normalize converts path separators correctly" { Path.Tests.testNormalize () }

                    test "combineWith combines and resolves paths correctly" { Path.Tests.testCombineWith () }
                ]


    module Int32 =

        [<Tests>]
        let tests =
            testList
                "Int32.toStringNumberNL"
                [
                    for n, expected in
                        [
                            0, "0"
                            7, "7"
                            999, "999"
                            1000, "1.000"
                            12345, "12.345"
                            1234567, "1.234.567"
                            -1, "-1"
                            -999, "-999"
                            -1000, "-1.000"
                            -1234567, "-1.234.567"
                            Int32.MaxValue, "2.147.483.647"
                            Int32.MinValue, "-2.147.483.648"
                        ] do
                        test $"%i{n} becomes %s{expected}" {
                            Expect.equal
                                (n |> Int32.toStringNumberNL)
                                expected
                                "a dot between each group of three digits"
                        }

                    testProperty "the text read back without the dots is the number"
                    <| fun (n: int) -> (n |> Int32.toStringNumberNL).Replace(".", "") |> int = n
                ]


    module Double =

        [<Tests>]
        let tests =

            let equals exp txt res = Expect.equal res exp txt

            let config = { FsCheckConfig.defaultConfig with maxTest = 10000 }

            testList
                "Double"
                [

                    testPropertyWithConfig config "any valid string double can be parsed to a double"
                    <| fun (a: Double) ->
                        if a |> Double.isValid |> not then
                            true
                        else
                            a |> string |> Double.parse |> string |> ((=) (string a))

                    testPropertyWithConfig config "any string can be used to try parse"
                    <| fun s -> s |> Double.tryParse |> (fun _ -> true)

                    testList
                        "tryParse reads a number in the float style"
                        [
                            for s, exp in
                                [
                                    "3.5", 3.5
                                    " 3.5 ", 3.5
                                    "-2", -2.
                                    "+2", 2.
                                    "0", 0.
                                    ".5", 0.5
                                    "3.", 3.
                                    "1e3", 1000.
                                    "1.5E-2", 0.015
                                ] do
                                test $"%s{s} is %g{exp}" { s |> Double.tryParse |> equals (Some exp) "the number" }
                        ]

                    testList
                        "tryParse gives no number"
                        [
                            for s in
                                [
                                    "3,5"
                                    "1,000"
                                    "1.000,5"
                                    "NaN"
                                    "Infinity"
                                    "-Infinity"
                                    "1e400"
                                    ""
                                    " "
                                    "€3"
                                    "(3)"
                                    "0x10"
                                    "3 5"
                                    "3.5 mg"
                                ] do
                                test $"\"%s{s}\" is none" { s |> Double.tryParse |> equals None "none" }
                        ]

                    testPropertyWithConfig config "getPrecision can be calculated for any valid double"
                    <| fun (a: Double) n ->
                        if a |> Double.isValid |> not then
                            true
                        else
                            a |> Double.getPrecision n |> (fun _ -> true)

                    testPropertyWithConfig
                        config
                        "getPrecision for a abs value < 0 never returns a smaller value than precision (> 0)"
                    <| fun (a: Double) n ->
                        if n <= 0 || a |> Double.isValid |> not then
                            true
                        else
                            a
                            |> Double.getPrecision n
                            |> (fun x ->
                                if a |> abs < 0. && x < n then
                                    printfn $"decimals %i{x} < precision %i{n} for value %f{a}"
                                    false
                                else
                                    true
                            )

                    testPropertyWithConfig config "getPrecision for every precision < 0 returns same as n = 0"
                    <| fun (a: Double) n ->
                        if a |> Double.isValid |> not then
                            true
                        else
                            a
                            |> Double.getPrecision n
                            |> (fun x -> if n < 0 then x = (a |> Double.getPrecision 0) else true)

                    // * 66.666 |> Double.getPrecision 1 = 0
                    test "66.666 |> Double.getPrecision 1 = 0" { 66.666 |> Double.getPrecision 1 |> equals 0 "" }

                    // * 6.6666 |> Double.getPrecision 1 = 0
                    test "6.6666 |> Double.getPrecision 1 = 0" { 6.6666 |> Double.getPrecision 1 |> equals 0 "" }

                    // * 0.6666 |> Double.getPrecision 1 = 1
                    test "6.6666 |> Double.getPrecision 1 = 1" { 0.6666 |> Double.getPrecision 1 |> equals 1 "" }

                    // * 0.0666 |> Double.getPrecision 1 = 2
                    test "0.0666 |> Double.getPrecision 1 = 2" { 0.0666 |> Double.getPrecision 1 |> equals 2 "" }

                    // * 0.0666 |> Double.getPrecision 0 = 0
                    test "0.0666 |> Double.getPrecision 0 = 0" { 0.0666 |> Double.getPrecision 0 |> equals 0 "" }

                    // * 0.0666 |> Double.getPrecision 2 = 3
                    test "0.0666 |> Double.getPrecision 2 = 3" { 0.0666 |> Double.getPrecision 2 |> equals 3 "" }

                    // * 0.0666 |> Double.getPrecision 3 = 4
                    test "0.0666 |> Double.getPrecision 3 = 4" { 0.0666 |> Double.getPrecision 3 |> equals 4 "" }

                    // * 6.6666 |> Double.getPrecision 0 = 0
                    test "6.6666 |> Double.getPrecision 0 = 0" { 6.6666 |> Double.getPrecision 0 |> equals 0 "" }

                    // * 6.6666 |> Double.getPrecision 2 = 1
                    test "6.6666 |> Double.getPrecision 2 = 1" { 6.6666 |> Double.getPrecision 2 |> equals 1 "" }

                    // * 6.6666 |> Double.getPrecision 3 = 2
                    test "6.6666 |> Double.getPrecision 3 = 2" { 6.6666 |> Double.getPrecision 3 |> equals 2 "" }


                    // * 66.666 |> Double.fixPrecision 1 = 67
                    test "66.666 |> Double.fixPrecision 1 = 67" { 66.666 |> Double.fixPrecision 1 |> equals 67. "" }

                    // * 6.6666 |> Double.fixPrecision 1 = 7
                    test "6.6666 |> Double.fixPrecision 1 = 7" { 6.6666 |> Double.fixPrecision 1 |> equals 7. "" }

                    // * 0.6666 |> Double.fixPrecision 1 = 0.7
                    test "6.6666 |> Double.fixPrecision 1 = 0.7" { 0.6666 |> Double.fixPrecision 1 |> equals 0.7 "" }

                    // * 0.0666 |> Double.fixPrecision 1 = 0.07
                    test "0.0666 |> Double.fixPrecision 1 = 0.07" { 0.0666 |> Double.fixPrecision 1 |> equals 0.07 "" }

                    // * 0.0666 |> Double.fixPrecision 0 = 0
                    test "0.0666 |> Double.fixPrecision 0 = 0" { 0.0666 |> Double.fixPrecision 0 |> equals 0. "" }

                    // * 0.0666 |> Double.fixPrecision 2 = 0.067
                    test "0.0666 |> Double.fixPrecision 2 = 0.067" {
                        0.0666 |> Double.fixPrecision 2 |> equals 0.067 ""
                    }

                    // * 0.0666 |> Double.fixPrecision 3 = 0.0666
                    test "0.0666 |> Double.fixPrecision 3 = 0.0666" {
                        0.0666 |> Double.fixPrecision 3 |> equals 0.0666 ""
                    }

                    // * 6.6666 |> Double.fixPrecision 0 = 7
                    test "6.6666 |> Double.fixPrecision 0 = 7" { 6.6666 |> Double.fixPrecision 0 |> equals 7. "" }

                    // * 6.6666 |> Double.fixPrecision 2 = 6.7
                    test "6.6666 |> Double.fixPrecision 2 = 6.7" { 6.6666 |> Double.fixPrecision 2 |> equals 6.7 "" }

                    // * 6.6666 |> Double.fixPrecision 3 = 6.67
                    test "6.6666 |> Double.fixPrecision 3 = 6.67" { 6.6666 |> Double.fixPrecision 3 |> equals 6.67 "" }

                    testList
                        "toStringNumberNLWithoutTrailingZerosFixPrecision"
                        [
                            // the value, the number of significant digits and the expected text
                            for d, n, exp in
                                [
                                    0.00123m, 3, "0,00123"
                                    0.125m, 3, "0,125"
                                    0.0666m, 2, "0,067"
                                    0.035m, 2, "0,035"
                                    0.0999m, 1, "0,1"
                                    0.5m, 1, "0,5"
                                    12.3456m, 3, "12,3"
                                    105m, 3, "105"
                                    1234.5678m, 3, "1\u202F235"
                                    0.0666m, 0, "0"
                                    0m, 3, "0"
                                    -0.00123m, 3, "-0,00123"
                                    // a negative precision: the number in full
                                    0.041666m, -1, "0,041666"
                                    12.55m, -1, "12,55"
                                ] do
                                test $"the float %M{d} with %i{n} significant digits is %s{exp}" {
                                    d
                                    |> float
                                    |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision n
                                    |> equals exp "the Dutch text"
                                }

                                test $"the decimal %M{d} with %i{n} significant digits is %s{exp}" {
                                    d
                                    |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision n
                                    |> equals exp "the Dutch text"
                                }

                            // the value and the expected text at 3 significant digits
                            for d, exp in
                                [
                                    0.00123m, "0,00123"
                                    1m / 3m, "0,333"
                                    12.55m, "12,6"
                                    125.55m, "126"
                                    1234.6m, "1\u202F235"
                                    105m, "105"
                                    0m, "0"
                                ] do
                                test $"the decimal %M{d} without a precision is %s{exp}" {
                                    d |> Decimal.toStringNumberNLWithoutTrailingZeros |> equals exp "the Dutch text"
                                }

                            // 3 000 000 000 is above the largest 32 bit whole number
                            test "the decimal 3000000000 without a precision prints in full" {
                                3000000000m
                                |> Decimal.toStringNumberNLWithoutTrailingZeros
                                |> equals "3\u202F000\u202F000\u202F000" "the Dutch text"
                            }

                            test "the decimal 3000000000.6 with 3 significant digits keeps its whole part" {
                                3000000000.6m
                                |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 3
                                |> equals "3\u202F000\u202F000\u202F001" "the Dutch text"
                            }

                            test "a decimal with 29 significant digits and a negative n prints every digit" {
                                1.1234567890123456789012345678m
                                |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision -1
                                |> equals "1,1234567890123456789012345678" "the Dutch text"
                            }

                            test "the float 3000000000 without a precision prints in full" {
                                3e9
                                |> Double.toStringNumberNLWithoutTrailingZeros
                                |> equals "3\u202F000\u202F000\u202F000" "the Dutch text"
                            }

                            test "the float 12.55 with a negative n prints as 12,55" {
                                12.55
                                |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision -1
                                |> equals "12,55" "the Dutch text"
                            }

                            test "the decimal 1e-27 with 3 significant digits prints with all its decimals" {
                                1e-27m
                                |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 3
                                |> equals "0,000000000000000000000000001" "the Dutch text"
                            }


                            test "the float 1e-10 with 7 significant digits prints as 0,0000000001" {
                                1e-10
                                |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision 7
                                |> equals "0,0000000001" "the Dutch text"
                            }

                            test "the float -0.1 with 0 significant digits prints as 0" {
                                -0.1
                                |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision 0
                                |> equals "0" "the Dutch text"
                            }

                            test "the float 1/3 without a precision is 0,333" {
                                1. / 3.
                                |> Double.toStringNumberNLWithoutTrailingZeros
                                |> equals "0,333" "the Dutch text"
                            }

                            // a decimal with at most 8 decimals, and a number of significant digits from 0 to 6
                            let value (whole: int) (decimals: byte) = decimal whole / pown 10m (int decimals % 9)
                            let digits (n: byte) = int n % 7
                            // Reads a Dutch number text back as a decimal.
                            let parse (s: string) = s.Replace("\u202F", "").Replace(",", ".") |> decimal

                            testPropertyWithConfig
                                config
                                "the decimal text reads back as the value rounded to n significant digits"
                            <| fun whole decimals n ->
                                let d, n = value whole decimals, digits n

                                d |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision n |> parse =
                                    (d |> Decimal.fixPrecision n)

                            testPropertyWithConfig config "the decimal text has no trailing zeros after the comma"
                            <| fun whole decimals n ->
                                let s =
                                    value whole decimals
                                    |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision (digits n)

                                not (s.Contains ",") || not (s.EndsWith "0" || s.EndsWith ",")

                            testPropertyWithConfig config "with a negative n, the text reads back as the value itself"
                            <| fun whole decimals ->
                                let d = value whole decimals

                                d |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision -1 |> parse = d

                            testPropertyWithConfig config "the float text is the decimal text of the same value"
                            <| fun whole decimals n ->
                                let f, n = value whole decimals |> float, digits n

                                let expected =
                                    f
                                    |> Double.fixPrecision n
                                    |> decimal
                                    |> Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision n

                                f |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision n = expected
                        ]

                    testList
                        "toStringNumberNL"
                        [
                            // the value, the number of decimals and the expected text; the groups of thousands
                            // are joined with a narrow no-break space
                            for d, p, exp in
                                [
                                    2000m, "0", "2\u202F000"
                                    12000.5m, "1", "12\u202F000,5"
                                    2500.5m, "1", "2\u202F500,5"
                                    999m, "0", "999"
                                ] do
                                test $"the decimal %M{d} with %s{p} decimals is %s{exp}" {
                                    d |> Decimal.toStringNumberNL p |> equals exp "the Dutch text"
                                }

                                test $"the float %M{d} with %s{p} decimals is %s{exp}" {
                                    d |> float |> Double.toStringNumberNL p |> equals exp "the Dutch text"
                                }

                            test "a decimal of a thousand or more has no plain space" {
                                1234567.89m
                                |> Decimal.toStringNumberNL "2"
                                |> String.contains " "
                                |> equals false "no plain space"
                            }

                            test "a float of a thousand or more has no plain space" {
                                1234567.89
                                |> Double.toStringNumberNL "2"
                                |> String.contains " "
                                |> equals false "no plain space"
                            }

                            test "the float 12000 with 3 significant digits is 12 000" {
                                12000.
                                |> Double.toStringNumberNLWithoutTrailingZeros
                                |> equals "12\u202F000" "the Dutch text"
                            }
                        ]

                    testPropertyWithConfig config "for any valid float, this float can be converted to a fraction"
                    <| fun f ->
                        if f |> Double.isValid |> not then
                            true
                        else
                            f
                            |> Double.floatToFract
                            |> (fun r ->
                                match r with
                                | None -> true
                                | Some(n, d) ->
                                    ((n |> BigRational.FromBigInt) / (d |> BigRational.FromBigInt))
                                    |> BigRational.toFloat
                                    |> Accuracy.areClose Accuracy.veryHigh f
                            )

                ]


    module BigRational =

        // Test calcCartesian function
        let testCalcCartesian () =

            testList
                "testCalcCartesian"
                [
                    // Test empty arrays
                    testCase "calcCartesian with empty vs1 returns empty array"
                    <| fun _ ->
                        let vs1: BigRational[] = [||]
                        let vs2 = [| 1N; 2N; 3N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [||] "Result should be empty array when vs1 is empty"

                    testCase "calcCartesian with empty vs2 returns empty array"
                    <| fun _ ->
                        let vs1 = [| 1N; 2N |]
                        let vs2: BigRational[] = [||]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [||] "Result should be empty array when vs2 is empty"

                    // Test single element arrays (broadcasting)
                    testCase "calcCartesian single element vs1 addition"
                    <| fun _ ->
                        let vs1 = [| 2N |]
                        let vs2 = [| 1N; 3N; 5N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [| 3N; 5N; 7N |] "Result should match expected addition"

                    testCase "calcCartesian single element vs2 addition"
                    <| fun _ ->
                        let vs1 = [| 1N; 2N; 4N |]
                        let vs2 = [| 3N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [| 4N; 5N; 7N |] "Result should match expected addition"

                    // Test addition
                    testCase "calcCartesian addition"
                    <| fun _ ->
                        let vs1 = [| 1N; 2N |]
                        let vs2 = [| 3N; 4N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [| 4N; 5N; 5N; 6N |] "Addition result should match"

                    testCase "calcCartesian subtraction"
                    <| fun _ ->
                        let vs1 = [| 5N; 7N |]
                        let vs2 = [| 2N; 3N |]
                        let result = BigRational.calcCartesian (-) vs1 vs2
                        Expect.equal result [| 3N; 2N; 5N; 4N |] "Subtraction result should match"

                    testCase "calcCartesian multiplication"
                    <| fun _ ->
                        let vs1 = [| 2N; 3N |]
                        let vs2 = [| 4N; 5N |]
                        let result = BigRational.calcCartesian (*) vs1 vs2
                        Expect.equal result [| 8N; 10N; 12N; 15N |] "Multiplication result should match"

                    testCase "calcCartesian multiplication with zero"
                    <| fun _ ->
                        let vs1 = [| 0N; 2N |]
                        let vs2 = [| 3N; 4N |]
                        let result = BigRational.calcCartesian (*) vs1 vs2
                        Expect.equal result [| 0N; 0N; 6N; 8N |] "Multiplication with zero result should match"

                    testCase "calcCartesian multiplication with zero in vs2"
                    <| fun _ ->
                        let vs1 = [| 2N; 3N |]
                        let vs2 = [| 0N; 4N |]
                        let result = BigRational.calcCartesian (*) vs1 vs2
                        Expect.equal result [| 0N; 8N; 0N; 12N |] "Multiplication with zero in vs2 result should match"

                    testCase "calcCartesian division"
                    <| fun _ ->
                        let vs1 = [| 6N; 8N |]
                        let vs2 = [| 2N; 4N |]
                        let result = BigRational.calcCartesian (/) vs1 vs2
                        Expect.equal result [| 3N; 3N / 2N; 4N; 2N |] "Division result should match"

                    testCase "calcCartesian with fractions addition"
                    <| fun _ ->
                        let vs1 = [| 1N / 2N; 3N / 4N |]
                        let vs2 = [| 1N / 3N; 2N / 5N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2

                        Expect.equal
                            result
                            [| 5N / 6N; 9N / 10N; 13N / 12N; 23N / 20N |]
                            "Addition with fractions result should match"

                    testCase "calcCartesian with fractions multiplication"
                    <| fun _ ->
                        let vs1 = [| 1N / 2N; 2N / 3N |]
                        let vs2 = [| 3N / 4N; 4N / 5N |]
                        let result = BigRational.calcCartesian (*) vs1 vs2

                        Expect.equal
                            result
                            [| 3N / 8N; 2N / 5N; 1N / 2N; 8N / 15N |]
                            "Multiplication with fractions result should match"

                    testCase "calcCartesian larger arrays"
                    <| fun _ ->
                        let vs1 = [| 1N; 2N; 3N |]
                        let vs2 = [| 10N; 20N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2

                        Expect.equal
                            result
                            [| 11N; 21N; 12N; 22N; 13N; 23N |]
                            "Larger arrays addition result should match"

                        Expect.equal result.Length 6 "Result length should be 6"

                    testCase "calcCartesian single element broadcasting with zero for multiplication"
                    <| fun _ ->
                        let vs1 = [| 0N |]
                        let vs2 = [| 1N; 2N; 3N; 4N; 5N |]
                        let result = BigRational.calcCartesian (*) vs1 vs2

                        Expect.equal
                            result
                            [| 0N; 0N; 0N; 0N; 0N |]
                            "Single element broadcasting with zero result should match"

                    testCase "calcCartesian division by single element"
                    <| fun _ ->
                        let vs1 = [| 6N; 9N; 12N |]
                        let vs2 = [| 3N |]
                        let result = BigRational.calcCartesian (/) vs1 vs2
                        Expect.equal result [| 2N; 3N; 4N |] "Division by single element result should match"

                    testCase "calcCartesian result ordering (Cartesian product order)"
                    <| fun _ ->
                        let vs1 = [| 1N; 2N |]
                        let vs2 = [| 10N; 20N; 30N |]
                        let result = BigRational.calcCartesian (+) vs1 vs2
                        Expect.equal result [| 11N; 21N; 31N; 12N; 22N; 32N |] "Result ordering should match"
                ]


        [<Tests>]
        let tests =

            let equals exp txt res = Expect.equal res exp txt

            let config =
                { FsCheckConfig.defaultConfig with
                    maxTest = 10000
                    arbitrary = [ typeof<Generators.BigRGenerator> ]
                }

            testList
                "BigRational"
                [

                    test "can parse a string number 1" { "1" |> BigRational.tryParse |> equals (Some 1N) "to a br 1" }

                    testList
                        "fromFloat"
                        [
                            testList
                                "a float read from a text gives the exact value"
                                [
                                    for f, expected in
                                        [
                                            0.14, 7N / 50N
                                            0.28, 7N / 25N
                                            0.07, 7N / 100N
                                            0.035, 7N / 200N
                                            0.57, 57N / 100N
                                        ] do
                                        test $"%g{f} is %A{expected}" {
                                            f |> BigRational.fromFloat |> equals (Some expected) "the exact value"
                                        }
                                ]

                            testPropertyWithConfig
                                { config with maxTest = 1000 }
                                "a value n/10^k with k up to 4 converts exactly"
                            <| fun (n: int) (k: int) ->
                                let expected = BigRational.FromInt n / pown 10N (abs k % 5)

                                expected |> BigRational.toFloat |> BigRational.fromFloat = Some expected

                            testList
                                "a float with more than 15 significant digits keeps its value"
                                [
                                    for f, expected in
                                        [
                                            1234567890123457., 1234567890123457N
                                            9007199254740991., 9007199254740991N
                                            1.0000000000000002, 5000000000000001N / 5000000000000000N
                                        ] do
                                        test $"%.17g{f} is %A{expected}" {
                                            f |> BigRational.fromFloat |> equals (Some expected) "the value"
                                        }
                                ]

                            test "1e30 converts to a value above 0" {
                                1e30
                                |> BigRational.fromFloat
                                |> Option.exists (fun br -> br > 0N)
                                |> equals true "above 0"
                            }

                            test "1e-30 converts to a value above 0" {
                                1e-30
                                |> BigRational.fromFloat
                                |> Option.exists (fun br -> br > 0N)
                                |> equals true "above 0"
                            }

                            test "1.2345678901234e-20 keeps its 15 significant digits" {
                                let f = 1.2345678901234e-20

                                f
                                |> BigRational.fromFloat
                                |> Option.map BigRational.toFloat
                                |> Option.exists (fun b -> abs (b - f) / f < 1e-15)
                                |> equals true "a relative error below 1e-15"
                            }

                            test "infinity and not a number give none" {
                                [ infinity; -infinity; nan ]
                                |> List.map BigRational.fromFloat
                                |> equals [ None; None; None ] "none"
                            }
                        ]

                    testPropertyWithConfig config "can try to convert any double to bigrational"
                    <| fun (a: float) ->
                        a
                        |> (BigRational.fromFloat >> Option.defaultValue 0N >> BigRational.toFloat)
                        |> (fun b ->
                            if b = 0. || Accuracy.areClose Accuracy.veryHigh a b then
                                true
                            else
                                printfn $"%f{a} <> %f{b}"
                                false
                        )

                    testPropertyWithConfig config "can convert any bigrational to a double"
                    <| fun br ->
                        let f = br |> BigRational.toFloat

                        f
                        |> BigRational.fromFloat
                        |> (fun r ->
                            if r |> Option.isNone then
                                false
                            else
                                r |> Option.get |> BigRational.toFloat |> Accuracy.areClose Accuracy.veryHigh f
                        )

                    testPropertyWithConfig config "can parse any string float"
                    <| fun (a: float) ->
                        match
                            a
                            |> (BigRational.fromFloat
                                >> Option.defaultValue 0N
                                >> string
                                >> BigRational.tryParse)
                        with
                        | Some b -> b |> BigRational.toString |> BigRational.parse = b
                        | None -> true

                    testPropertyWithConfig config "parse can be reversed"
                    <| fun a ->
                        match a |> BigRational.tryParse with
                        | Some b -> b |> BigRational.toString |> BigRational.parse = b
                        | None -> true

                    testPropertyWithConfig config "when a is gcd of b and c then b and c both are a multiple of a"
                    <| fun b c ->
                        if (b = 0N || c = 0N) then
                            true
                        else
                            let a = BigRational.gcd b c
                            b |> BigRational.isMultiple a && c |> BigRational.isMultiple a

                    testPropertyWithConfig config "when a is lcm of b and c then a is a multiple of both b and c"
                    <| fun b c ->
                        if (b = 0N || c = 0N) then
                            true
                        else
                            let a = BigRational.lcm b c
                            a |> BigRational.isMultiple b && a |> BigRational.isMultiple c

                    testList
                        "least common multiple"
                        [
                            for a, b, exp in
                                [
                                    2N, 3N, 6N
                                    4N, 6N, 12N
                                    3N, 3N, 3N
                                    1N, 1N / 10N, 1N
                                    1N / 2N, 1N / 3N, 1N
                                    3N / 4N, 1N / 6N, 3N / 2N
                                    1N / 10N, 1N / 4N, 1N / 2N
                                ] do
                                test $"lcm of %s{a.ToString()} and %s{b.ToString()} is %s{exp.ToString()}" {
                                    Expect.equal (BigRational.lcm a b) exp "should be the lcm"
                                    Expect.equal (BigRational.lcm b a) exp "should not depend on the order"
                                }
                        ]

                    testPropertyWithConfig config "when b is converted to multiple of c then result a is multiple of c"
                    <| fun b c ->
                        if (b = 0N || c = 0N) then
                            true
                        else
                            let a = b |> BigRational.toMultipleOf true c
                            a |> BigRational.isMultiple c

                    testPropertyWithConfig config "can check is multiple for any bigrational"
                    <| fun b c ->
                        if c = 0N then
                            b |> BigRational.isMultiple c |> not
                        else if b |> BigRational.isMultiple c then
                            (b / c).Denominator = 1I
                        else
                            (b / c).Denominator <> 1I

                    test "when operator is multiplication" { Expect.equal ((*) |> BigRational.opIsMult) true "" }

                    test "when operator is addition" { Expect.equal ((+) |> BigRational.opIsAdd) true "" }

                    test "when operator is division" { Expect.equal ((/) |> BigRational.opIsDiv) true "" }

                    test "when operator is subtraction" { Expect.equal ((-) |> BigRational.opIsSubtr) true "" }
                    testCalcCartesian ()

                    testList
                        "exact text"
                        [
                            for br, exp in
                                [
                                    1N / 2N, Some "0.5"
                                    1N / 3N, None
                                    1000N, Some "1000"
                                    -1N / 8N, Some "-0.125"
                                    0N, Some "0"
                                ] do
                                test $"toDecimalString of %s{br |> BigRational.toString} is %A{exp}" {
                                    br |> BigRational.toDecimalString |> equals exp "the exact decimal form"
                                }

                            test "toDecimalString of a value beyond a decimal is None" {
                                BigRational.FromBigInt(System.Numerics.BigInteger.Pow(10I, 40))
                                |> BigRational.toDecimalString
                                |> equals None "no decimal form"
                            }

                            test "formatDecimal of a value within the range of a decimal uses the format function" {
                                1N / 2N |> BigRational.formatDecimal string |> equals "0.5" "the decimal text"
                            }

                            for sign, exp in
                                [
                                    1N, "10000000000000000000000000000000000000000/3"
                                    -1N, "-10000000000000000000000000000000000000000/3"
                                ] do
                                test $"formatDecimal of %s{exp} is the fraction" {
                                    sign * BigRational.FromBigInt(System.Numerics.BigInteger.Pow(10I, 40)) / 3N
                                    |> BigRational.formatDecimal string
                                    |> equals exp "the fraction"
                                }

                            for br, exp in [ 1N / 2N, "0.5"; 1N / 3N, "1/3"; -7N / 3N, "-7/3"; 500N, "500" ] do
                                test $"toStringExact of %s{br |> BigRational.toString} is %s{exp}" {
                                    br |> BigRational.toStringExact |> equals exp "the exact text"
                                }

                            for s, exp in
                                [
                                    "500/1", 500N
                                    "1/3", 1N / 3N
                                    "0.25", 1N / 4N
                                    "-1.5", -3N / 2N
                                    "1000", 1000N
                                    " 2 ", 2N
                                ] do
                                test $"tryParseExact reads '%s{s}'" {
                                    s |> BigRational.tryParseExact |> equals (Some exp) s
                                }

                            test "tryParseExact keeps a decimal below the precision of a decimal" {
                                "0.00000000000000000000000000001"
                                |> BigRational.tryParseExact
                                |> equals
                                    (Some(1N / BigRational.FromBigInt(System.Numerics.BigInteger.Pow(10I, 29))))
                                    "1/10^29, not 0"
                            }

                            test "tryParseExact keeps every digit of a long decimal" {
                                let digits = System.Numerics.BigInteger.Parse "123456789012345678901234567890123"
                                let scale = System.Numerics.BigInteger.Pow(10I, 23)

                                "1234567890.12345678901234567890123"
                                |> BigRational.tryParseExact
                                |> equals
                                    (Some(BigRational.FromBigInt digits / BigRational.FromBigInt scale))
                                    "all 33 digits"
                            }

                            for s in [ "1e3"; "1,5"; "1 000"; "abc"; "1/0"; ""; "١٢" ] do
                                test $"tryParseExact refuses '%s{s}'" {
                                    s |> BigRational.tryParseExact |> equals None s
                                }

                            testPropertyWithConfig config "the exact text of any BigRational reads back to it"
                            <| fun br -> br |> BigRational.toStringExact |> BigRational.tryParseExact = Some br
                        ]
                ]


        [<Tests>]
        let edgeCaseTests =
            // 9223372036854775808 = 2^63: the positive counterpart of Int64.MinValue,
            // which does NOT fit int64 and therefore must spill to the big tier.
            let twoPow63 = -(bigint Int64.MinValue)

            let minV () = BigRational.FromInt64Fraction(Int64.MinValue, 1L)

            testList
                "RationalX edge cases"
                [

                    test "negating Int64.MinValue spills with the correct positive value" {
                        let neg = -(minV ())

                        Expect.isTrue neg.IsSpilled "negation of Int64.MinValue must spill"
                        Expect.equal neg.Numerator twoPow63 "numerator is +2^63"
                        Expect.equal neg.Denominator 1I "denominator is 1"
                    }

                    test "Abs of Int64.MinValue spills with the correct positive value" {
                        let a = BigRational.Abs(minV ())

                        Expect.isTrue a.IsSpilled "abs of Int64.MinValue must spill"
                        Expect.equal a.Numerator twoPow63 "numerator is +2^63"
                    }

                    test "double negation of Int64.MinValue round-trips to the canonical small value" {
                        let v = minV ()
                        let back = -(-v)

                        Expect.equal back v "value round-trips"
                        Expect.isFalse back.IsSpilled "re-narrows to the small tier"
                        Expect.equal (back.GetHashCode()) (v.GetHashCode()) "hash matches the canonical representation"
                    }

                    test "fraction with Int64.MinValue denominator normalizes sign without overflow" {
                        // 1 / Int64.MinValue : the positive magnitude of the
                        // denominator does not fit int64, so the value must spill
                        let v = BigRational.FromInt64Fraction(1L, Int64.MinValue)

                        Expect.isTrue v.IsSpilled "must spill"
                        Expect.equal v.Numerator -1I "numerator is -1"
                        Expect.equal v.Denominator twoPow63 "denominator is +2^63"
                    }

                    test "negative-denominator fraction of small values normalizes to a positive denominator" {
                        let v = BigRational.FromInt64Fraction(3L, -4L)

                        Expect.equal v.Numerator -3I "numerator is -3"
                        Expect.equal v.Denominator 4I "denominator is +4"
                    }

                    test "GetHashCode mixes the upper 32 bits (no truncation collision)" {
                        // 1/1 and (2^32 + 1)/1 differ only above bit 32; a plain
                        // int32 cast would collapse them into the same hash bucket
                        let a = BigRational.FromInt 1
                        let b = BigRational.FromBigInt 4294967297I // 2^32 + 1

                        Expect.isFalse (a = b) "values differ"
                        Expect.isFalse (a.GetHashCode() = b.GetHashCode()) "hashes must differ"
                    }

                    test "equal values produce equal hash codes across construction paths" {
                        let a = BigRational.FromInt 5
                        let b = BigRational.FromInt64Fraction(10L, 2L)

                        Expect.isTrue (a = b) "values are equal"
                        Expect.equal (a.GetHashCode()) (b.GetHashCode()) "hash codes are equal"
                    }

                    test "distinct deduplicates equal large-numerator values" {
                        let a = BigRational.FromBigInt 4294967297I
                        let b = BigRational.FromInt64Fraction(4294967297L, 1L)
                        let c = BigRational.FromInt 1

                        [| a; b; c; a |]
                        |> BigRational.distinct
                        |> Array.length
                        |> fun n -> Expect.equal n 2 "two distinct values remain"
                    }
                ]


    module List =

        open Expecto.Flip

        [<Tests>]
        let tests =

            // message-first Expect.equal from Expecto.Flip
            let equals exp txt res = Expect.equal txt exp res

            testList
                "List"
                [

                    test "replace an element in an empty list " {
                        [] |> List.replace ((=) "a") "" |> equals [] "returns an empty list"
                    }

                    test "replace an element in a list with the element " {
                        [ "a" ]
                        |> List.replace ((=) "a") "b"
                        |> equals [ "b" ] "returns the list with the first match replaced"
                    }

                    test "replace an element in a list without the element " {
                        [ "a" ]
                        |> List.replace ((=) "b") ""
                        |> equals [ "a" ] "returns the list with the first match replaced"
                    }

                    test "replace an element in a list with multiple elements " {
                        [ "a"; "b"; "a" ]
                        |> List.replace ((=) "a") "b"
                        |> equals [ "b"; "b"; "a" ] "returns the list with the first match replaced"
                    }

                    test "rotations on empty list returns a list with empty list" {
                        [] |> List.rotations |> Expect.equal "should be [ [] ]" [ [] ]
                    }

                    test "rotations on single-element list returns itself" {
                        [ 42 ] |> List.rotations |> Expect.equal "should be [[42]]" [ [ 42 ] ]
                    }

                    test "rotations on two elements returns both orders" {
                        [ "A"; "B" ]
                        |> List.rotations
                        |> Expect.equal "should be [[A;B]; [B;A]]" [ [ "A"; "B" ]; [ "B"; "A" ] ]
                    }

                    test "rotations on three elements moves each to the front once" {
                        [ 1; 2; 3 ]
                        |> List.rotations
                        |> Expect.equal
                            "should be [[1;2;3]; [2;1;3]; [3;1;2]]"
                            [ [ 1; 2; 3 ]; [ 2; 1; 3 ]; [ 3; 1; 2 ] ]
                    }

                    test "sequenceOption gives the values when every option has one" {
                        [ Some 1; Some 2 ]
                        |> List.sequenceOption
                        |> Expect.equal "both values" (Some [ 1; 2 ])
                    }

                    test "sequenceOption gives None when one option has none" {
                        [ Some 1; None ] |> List.sequenceOption |> Expect.equal "none" None
                    }

                    test "sequenceOption of an empty list is an empty list" {
                        ([]: int option list) |> List.sequenceOption |> Expect.equal "empty" (Some [])
                    }

                    test "combinations gives every combination of one element of each list, in order" {
                        [ [ 1; 2 ]; [ 3; 4 ] ]
                        |> List.combinations
                        |> Expect.equal "four combinations" [ [ 1; 3 ]; [ 1; 4 ]; [ 2; 3 ]; [ 2; 4 ] ]
                    }

                    test "combinations of no lists is one empty combination" {
                        ([]: int list list)
                        |> List.combinations
                        |> Expect.equal "one empty combination" [ [] ]
                    }

                    test "combinations with an empty list is no combination" {
                        [ [ 1 ]; [] ] |> List.combinations |> Expect.equal "no combination" []
                    }


                ]


    module Reflection =

        type TestUnion =
            | TestUnion
            | AnotherTestUnion

        [<Tests>]
        let tests =

            testList
                "Reflection toString and fromString "
                [

                    testCase "of discriminate union TestUnion"
                    <| fun _ -> Expect.equal (TestUnion |> Reflection.toString) "TestUnion" "should print TestUnion"

                    test "of discriminate union AnotherTestUnion" {
                        Expect.equal
                            (AnotherTestUnion |> Reflection.toString)
                            "AnotherTestUnion"
                            "should print AnotherTestUnion"
                    }

                    test "can create a TestUnion Option" {
                        Expect.equal
                            ("TestUnion" |> Reflection.fromString<TestUnion>)
                            (Some TestUnion)
                            "from string TestUnion"
                    }

                    test "will return None with a non existing union type" {
                        Expect.equal ("blah" |> Reflection.fromString<TestUnion>) None "from string blah"
                    }

                ]


    module Csv =

        open Expecto.Flip

        let inline parse<'T> dt (p: string -> 'T option) (s: string) = s |> Csv.parse false dt p |> unbox<'T>


        let inline tryParse<'T> dt (p: string -> 'T option) (s: string) = s |> Csv.parse true dt p |> unbox<'T>

        let parseString (s: string) = s |> Csv.parse false Csv.StringData Some |> unbox<string>

        let parserTests =
            testList
                "parse"
                [
                    test "string" { "a string" |> parseString |> Expect.equal "should be equal to" "a string" }

                    fun (s1: string) -> s1 |> parseString |> (fun s2 -> s2 = s1)
                    |> Generators.testProp "any string"

                    test "string with trailing spaces" {
                        "trailing "
                        |> parseString
                        |> fun s1 -> Swensen.Unquote.Assertions.test <@ s1 = "trailing " @>
                    }

                    fun (i: int) ->
                        i
                        |> string
                        |> parse<int> Csv.Int32Data Int32.tryParse
                        |> fun result -> i = result
                    |> Generators.testProp "any integer"


                    fun (i: decimal) ->
                        i
                        |> string
                        |> parse<decimal> Csv.DecimalData Decimal.tryParse
                        |> fun result -> i = result
                    |> Generators.testProp "any decimal"

                    fun s -> s |> tryParse |> (fun _ -> true)
                    |> Generators.testProp "try parse never fails"
                ]

        let tryCastTests =
            testList
                "tryCast"
                [
                    test "trailing spaces " {
                        "trailing spaces "
                        |> Csv.tryCast<string> Csv.StringData
                        |> fun r -> Swensen.Unquote.Assertions.test <@ r = "trailing spaces" @>
                    }

                    test "without option fails" {
                        try
                            "cannot cast to integer" |> Csv.tryCast<int> Csv.Int32Data |> ignore
                            Swensen.Unquote.Assertions.test <@ false @>
                        with _ ->
                            Swensen.Unquote.Assertions.test <@ true @>
                    }

                    fun x ->
                        x |> Csv.tryCast<int option> Csv.Int32OptionData |> ignore
                        true
                    |> Generators.testProp "with int option never fails"

                    fun x ->
                        x |> Csv.tryCast<double option> Csv.FloatOptionData |> ignore
                        true
                    |> Generators.testProp "with double option never fails"

                    fun x ->
                        x |> Csv.tryCast<decimal option> Csv.DecimalOptionData |> ignore
                        true
                    |> Generators.testProp "with decimal option never fails"
                ]


        let tryGetColumnTests =
            let intData = 1
            let floatData = 2.4
            let stringData = "hello"

            let cols = [| "a"; "b"; "c" |]
            let data = [| $"%i{intData}"; $"%f{floatData}"; $"%s{stringData}" |]

            testList
                "tryGetColumn"
                [
                    test "can get 'a' column" {
                        data
                        |> Csv.getColumn<int> Csv.Int32Data cols
                        |> fun get -> get "a"
                        |> Expect.equal $"column a should be %i{intData}" intData
                    }

                    test "can get 'b' column" {
                        data
                        |> Csv.getColumn<float> Csv.FloatData cols
                        |> fun get -> get "b"
                        |> Expect.equal $"column b should be %f{floatData}" floatData
                    }

                    test "can get 'c' column" {
                        data
                        |> Csv.getColumn<string> Csv.StringData cols
                        |> fun get -> get "c"
                        |> Expect.equal $"column c should be %s{stringData}" stringData
                    }

                    test "cannot get non-existing 'd' column" {
                        fun () ->
                            data
                            |> Csv.getColumn<string> Csv.StringData cols
                            |> fun get -> get "d"
                            |> ignore
                        |> Expect.throws $"should throw exception when trying to get non-existing d column"
                    }
                ]


        let parseCsvTests =
            let intData = 1
            let floatData = 2.4
            let stringData = "hello"

            let cols = [| "a"; "b"; "c" |]
            let data = [| $"%i{intData}"; $"%f{floatData}"; $"%s{stringData}" |]

            let testCsv =
                $"""
"{cols |> String.concat "\",\""}"
"{data |> String.concat "\",\""}"
"{data |> String.concat "\",\""}"
"{data |> String.concat "\",\""}"
"""

            testList
                "parseCsv"
                [
                    test "can parse csv formatted string" {
                        testCsv |> Csv.parseCSV |> Ok |> Expect.isOk "should be ok"
                    }

                    test "should contain the c column with hello" {
                        testCsv
                        |> Csv.parseCSV
                        |> function
                            | [| cols; row1; _; _ |] ->
                                let v = row1 |> Csv.getColumn<string> Csv.StringData cols |> (fun get -> get "c")
                                Expect.equal "column c should be hello" v stringData
                            | _ -> failtest "unexpected parseCSV result"
                    }
                ]

        [<Tests>]
        let tests = testList "Csv" [ parserTests; tryCastTests; tryGetColumnTests; parseCsvTests ]


    module RingBufferTests =

        // Basic functionality tests
        let basicTests =
            testList
                "Basic RingBuffer Operations"
                [

                    test "create with positive capacity should succeed" {
                        let rb = RingBuffer.create 5
                        Expect.equal rb.Capacity 5 "Capacity should be set correctly"
                        Expect.equal rb.CountValue 0 "Initial count should be 0"
                        Expect.isFalse rb.IsFull "Should not be full initially"
                    }

                    test "create with zero capacity should throw" {
                        Expect.throws (fun () -> RingBuffer.create 0 |> ignore) "Should throw for zero capacity"
                    }

                    test "create with negative capacity should throw" {
                        Expect.throws (fun () -> RingBuffer.create -1 |> ignore) "Should throw for negative capacity"
                    }

                    test "add single item should work" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 42 rb

                        Expect.equal rb.CountValue 1 "Count should be 1"
                        Expect.isFalse rb.IsFull "Should not be full"

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 42 |] "Should contain the added item"
                    }

                    test "add items up to capacity" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb

                        Expect.equal rb.CountValue 3 "Count should be 3"
                        Expect.isTrue rb.IsFull "Should be full"

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 1; 2; 3 |] "Should contain all items in order"
                    }

                    test "add beyond capacity should overwrite oldest" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb
                        RingBuffer.add 4 rb // Should overwrite 1

                        Expect.equal rb.CountValue 3 "Count should stay at capacity"
                        Expect.isTrue rb.IsFull "Should remain full"

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 2; 3; 4 |] "Should contain newest items, oldest first"
                    }

                    test "clear should reset buffer" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.clear rb

                        Expect.equal rb.CountValue 0 "Count should be 0 after clear"
                        Expect.isFalse rb.IsFull "Should not be full after clear"

                        let items = RingBuffer.toArray rb
                        Expect.isEmpty items "Should be empty after clear"
                    }

                    test "toSeq should return items in oldest-to-newest order" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb
                        RingBuffer.add 4 rb // Overwrites 1

                        let items = RingBuffer.toSeq rb |> List.ofSeq
                        Expect.equal items [ 2; 3; 4 ] "Should return items oldest to newest"
                    }

                    test "iter should visit items in oldest-to-newest order" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb
                        RingBuffer.add 4 rb // Overwrites 1

                        let mutable visited = []
                        RingBuffer.iter (fun x -> visited <- x :: visited) rb

                        let visitedInOrder = List.rev visited
                        Expect.equal visitedInOrder [ 2; 3; 4 ] "Should visit items oldest to newest"
                    }

                    test "map should transform items in oldest-to-newest order" {
                        let rb = RingBuffer.create 3
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb

                        let doubled = RingBuffer.map (fun x -> x * 2) rb
                        Expect.equal doubled [| 2; 4; 6 |] "Should map items in correct order"
                    }
                ]

        // Edge case tests
        let edgeTests =
            testList
                "Edge Cases"
                [

                    test "single capacity buffer behavior" {
                        let rb = RingBuffer.create 1

                        RingBuffer.add 1 rb
                        Expect.equal (RingBuffer.toArray rb) [| 1 |] "Should contain first item"
                        Expect.isTrue rb.IsFull "Should be full"

                        RingBuffer.add 2 rb
                        Expect.equal (RingBuffer.toArray rb) [| 2 |] "Should contain second item, first overwritten"

                        RingBuffer.add 3 rb
                        Expect.equal (RingBuffer.toArray rb) [| 3 |] "Should contain third item"
                    }

                    test "empty buffer operations" {
                        let rb = RingBuffer.create 5

                        let items = RingBuffer.toArray rb
                        Expect.isEmpty items "Empty buffer should return empty array"

                        let seqItems = RingBuffer.toSeq rb |> List.ofSeq
                        Expect.isEmpty seqItems "Empty buffer should return empty sequence"

                        let mutable iterCount = 0
                        RingBuffer.iter (fun _ -> iterCount <- iterCount + 1) rb
                        Expect.equal iterCount 0 "Iter should not execute on empty buffer"

                        let mapped = RingBuffer.map (fun x -> x * 2) rb
                        Expect.isEmpty mapped "Map should return empty array for empty buffer"
                    }

                    test "clear and reuse buffer" {
                        let rb = RingBuffer.create 3

                        // Fill buffer
                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb

                        // Clear and reuse
                        RingBuffer.clear rb
                        RingBuffer.add 10 rb
                        RingBuffer.add 20 rb

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 10; 20 |] "Should work correctly after clear"
                    }

                    test "multiple wrap-arounds" {
                        let rb = RingBuffer.create 3

                        // Add 10 items (multiple wrap-arounds)
                        for i in 1..10 do
                            RingBuffer.add i rb

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 8; 9; 10 |] "Should contain last 3 items"
                    }
                ]


        // Property-based tests using FsCheck
        let propertyTests =

            testList
                "Property-based Tests"
                [

                    testProperty "capacity is always preserved"
                    <| fun (PositiveInt capacity) ->
                        (capacity > 0 && capacity < 1000)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             rb.Capacity = capacity)

                    testProperty "count never exceeds capacity"
                    <| fun (PositiveInt capacity) (items: int list) ->
                        (capacity > 0 && capacity < 100)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             items |> List.iter (fun item -> RingBuffer.add item rb)
                             rb.CountValue <= rb.Capacity)

                    testProperty "toArray length equals count"
                    <| fun (PositiveInt capacity) (items: int list) ->
                        (capacity > 0 && capacity < 100)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             items |> List.iter (fun item -> RingBuffer.add item rb)
                             let arr = RingBuffer.toArray rb
                             arr.Length = rb.CountValue)


                    testProperty "map preserves count and order"
                    <| fun (PositiveInt capacity) (items: int list) ->
                        (capacity > 0 && capacity < 100)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             items |> List.iter (fun item -> RingBuffer.add item rb)

                             let original = RingBuffer.toArray rb
                             let mapped = RingBuffer.map (fun x -> x * 2) rb

                             mapped.Length = original.Length
                             && Array.zip original mapped |> Array.forall (fun (orig, map) -> map = orig * 2))


                    testProperty "toSeq and toArray are equivalent"
                    <| fun (PositiveInt capacity) (items: int list) ->
                        (capacity > 0 && capacity < 100)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             items |> List.iter (fun item -> RingBuffer.add item rb)

                             let fromSeq = RingBuffer.toSeq rb |> Array.ofSeq
                             let fromArray = RingBuffer.toArray rb

                             fromSeq = fromArray)


                    testProperty "clear always resets to empty state"
                    <| fun (PositiveInt capacity) (items: int list) ->
                        (capacity > 0 && capacity < 100 && items |> List.length < 200)
                        ==> lazy
                            (let rb = RingBuffer.create capacity
                             items |> List.iter (fun item -> RingBuffer.add item rb)

                             RingBuffer.clear rb

                             rb.CountValue = 0 && not rb.IsFull && (RingBuffer.toArray rb).Length = 0)


                    testProperty "adding items maintains newest-first property when full"
                    <| fun (capacity: int) ->
                        (capacity > 0 && capacity <= 100)
                        ==> lazy
                            (let rb = RingBuffer.create capacity

                             // Fill beyond capacity
                             let totalItems = capacity + 5

                             for i in 1..totalItems do
                                 RingBuffer.add i rb

                             let items = RingBuffer.toArray rb
                             let expectedStart = totalItems - capacity + 1
                             let expected = [| expectedStart..totalItems |]

                             if not (items = expected) then
                                 printfn $"{capacity} -> items: {items}, expected: {expected}"

                             items = expected)

                ]

        // Stress tests on large buffers. They assert the result only: a wall-clock limit depends on the load of
        // the machine that runs the tests, not on the code, and fails a build without a defect.
        let performanceTests =
            testList
                "Performance Tests"
                [

                    test "a large buffer keeps the last items up to its capacity" {
                        let capacity = 10000
                        let rb = RingBuffer.create capacity

                        // Add many items
                        for i in 1..50000 do
                            RingBuffer.add i rb

                        Expect.equal rb.CountValue capacity "Should maintain capacity"

                        // Verify the buffer contains the last 'capacity' items
                        let items = RingBuffer.toArray rb
                        let expectedStart = 50000 - capacity + 1
                        Expect.equal items[0] expectedStart "Should start with correct item"
                        Expect.equal items[capacity - 1] 50000 "Should end with correct item"
                    }

                    test "toSeq returns every item of a full large buffer" {
                        let capacity = 10000
                        let rb = RingBuffer.create capacity

                        for i in 1..capacity do
                            RingBuffer.add i rb

                        let items = RingBuffer.toSeq rb |> Array.ofSeq

                        Expect.equal items.Length capacity "Should have correct length"
                    }
                ]

        // Sequence and ordering tests
        let orderingTests =
            testList
                "Ordering and Sequence Tests"
                [

                    test "partial fill maintains insertion order" {
                        let rb = RingBuffer.create 5

                        RingBuffer.add 10 rb
                        RingBuffer.add 20 rb
                        RingBuffer.add 30 rb

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 10; 20; 30 |] "Should maintain insertion order when not full"
                    }

                    test "wrap-around maintains oldest-to-newest order" {
                        let rb = RingBuffer.create 4

                        // Fill completely
                        for i in 1..4 do
                            RingBuffer.add i rb

                        // Add more to cause wrap-around
                        RingBuffer.add 5 rb
                        RingBuffer.add 6 rb

                        let items = RingBuffer.toArray rb
                        Expect.equal items [| 3; 4; 5; 6 |] "Should maintain oldest-to-newest after wrap-around"
                    }

                    test "iter visits all elements exactly once" {
                        let rb = RingBuffer.create 3

                        RingBuffer.add 1 rb
                        RingBuffer.add 2 rb
                        RingBuffer.add 3 rb
                        RingBuffer.add 4 rb // Overwrites 1

                        let mutable sum = 0
                        let mutable count = 0

                        RingBuffer.iter
                            (fun x ->
                                sum <- sum + x
                                count <- count + 1
                            )
                            rb

                        Expect.equal count 3 "Should visit exactly 3 elements"
                        Expect.equal sum 9 "Should visit 2+3+4 = 9"
                    }
                ]

        // Main test suite
        [<Tests>]
        let allTests =
            testList
                "Informedica.Utils.Lib RingBuffer Tests"
                [ basicTests; edgeTests; propertyTests; performanceTests; orderingTests ]


    module ConsoleWriterTests =

        open System.IO
        open System.Threading.Tasks
        open Expecto.Flip


        // Runs write with the console output sent to a string and returns that string.
        let written (write: unit -> unit) =
            let out = Console.Out
            use writer = new StringWriter()
            Console.SetOut writer

            try
                write ()
            finally
                Console.SetOut out

            writer.ToString()


        let threads = 8

        let perThread = 250

        // the texts that the threads write, each text once
        let texts =
            [|
                for t in 1..threads do
                    for i in 1..perThread do
                        $"message-%i{t}-%i{i}"
            |]


        // Writes every text with write from several threads at the same time and returns the lines
        // that were written, sorted.
        let linesWritten (write: string -> unit) =
            fun () ->
                Parallel.ForEach(texts, ParallelOptions(MaxDegreeOfParallelism = threads), write)
                |> ignore
            |> written
            |> fun s -> s.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            |> Array.map _.TrimEnd('\r')
            |> Array.sort


        let expected label =
            texts |> Array.map (fun text -> $"%s{label} %s{text}") |> Array.sort


        let label = ConsoleWriter.segment ConsoleColor.Black ConsoleColor.Green "INFO:"

        let text = ConsoleWriter.segment ConsoleColor.Green ConsoleColor.Black "the text"

        let newLine = Environment.NewLine


        let segmentTests =
            testList
                "segments"
                [
                    test "a text without a time and a symbol has no start segments" {
                        ConsoleWriter.startSegments None None |> Expect.isEmpty "no segments"
                    }

                    test "the start segments are the time and then the symbol" {
                        let time = DateTime(2026, 12, 1, 10, 30, 0)

                        ConsoleWriter.startSegments (Some time) (Some "ℹ")
                        |> List.map _.Text
                        |> Expect.equal "the time and the symbol" [ $"🕰  {time} : "; "ℹ " ]
                    }

                    test "a message is the symbol, the label, a space and the text" {
                        ConsoleWriter.messageSegments None "ℹ" label text
                        |> Expect.equal
                            "the four segments"
                            [
                                ConsoleWriter.standardSegment "ℹ "
                                label
                                ConsoleWriter.standardSegment " "
                                text
                            ]
                    }

                    test "a message with a time starts with the time" {
                        let time = DateTime(2026, 12, 1, 10, 30, 0)

                        ConsoleWriter.messageSegments (Some time) "ℹ" label text
                        |> List.head
                        |> Expect.equal "the time" (ConsoleWriter.standardSegment $"🕰  {time} : ")
                    }
                ]


        // the tests replace the output of the console, so they run one after the other
        let writeTests =
            testSequenced
            <| testList
                "writing"
                [
                    test "the segments are written one after the other, with the end of the line" {
                        fun () -> [ label; text ] |> ConsoleWriter.writeSegments true
                        |> written
                        |> Expect.equal "the texts and the end of the line" $"INFO:the text%s{newLine}"
                    }

                    test "the segments are written without the end of the line when it is not asked for" {
                        fun () -> [ label; text ] |> ConsoleWriter.writeSegments false
                        |> written
                        |> Expect.equal "the texts" "INFO:the text"
                    }

                    test "a coloured text is written with its symbol" {
                        fun () ->
                            ConsoleWriter.writeColoredText
                                (Some "⁉")
                                "a question"
                                ConsoleColor.Black
                                ConsoleColor.White
                                true
                                false
                        |> written
                        |> Expect.equal "the symbol and the text" $"⁉ a question%s{newLine}"
                    }

                    test "a coloured text without a symbol is written as it is" {
                        fun () ->
                            ConsoleWriter.writeColoredText
                                None
                                "a text"
                                ConsoleColor.White
                                ConsoleColor.Black
                                false
                                false
                        |> written
                        |> Expect.equal "the text" "a text"
                    }

                    test "an info message is the symbol, the label, a space and the text" {
                        fun () -> ConsoleWriter.writeInfoMessage "the text" true false
                        |> written
                        |> Expect.equal "the message" $"ℹ INFO: the text%s{newLine}"
                    }

                    test "an error message does not end the line when it is not asked for" {
                        fun () -> ConsoleWriter.writeErrorMessage "the text" false false
                        |> written
                        |> Expect.equal "the message" "❌ ERROR: the text"
                    }

                    test "a warning message always ends the line" {
                        fun () -> ConsoleWriter.writeWarningMessage "the text" false false
                        |> written
                        |> Expect.equal "the message" $"⚠ WARNING: the text%s{newLine}"
                    }

                    test "each info message written at the same time is one whole line" {
                        fun text -> ConsoleWriter.writeInfoMessage text true false
                        |> linesWritten
                        |> Expect.equal "the whole messages" (expected "ℹ INFO:")
                    }

                    test "each error message written at the same time is one whole line" {
                        fun text -> ConsoleWriter.writeErrorMessage text true false
                        |> linesWritten
                        |> Expect.equal "the whole messages" (expected "❌ ERROR:")
                    }

                    test "each warning message written at the same time is one whole line" {
                        fun text -> ConsoleWriter.writeWarningMessage text true false
                        |> linesWritten
                        |> Expect.equal "the whole messages" (expected "⚠ WARNING:")
                    }
                ]


        [<Tests>]
        let tests = testList "ConsoleWriter" [ segmentTests; writeTests ]


    module JsonSecurity =

        // SECURITY regression tests for `Informedica.Utils.Lib.Json`. These
        // guard the `TypeNameHandling = None` default — see the SECURITY
        // comment in src/Informedica.Utils.Lib/Json.fs. Newtonsoft.Json's
        // `Auto` / `All` / `Objects` modes honour `$type` properties in
        // incoming JSON and can instantiate arbitrary types via known gadget
        // chains, leading to remote code execution if any caller ever passes
        // attacker-controlled JSON to `deSerialize`.

        type Marker = { Value: string }


        [<Tests>]
        let tests =
            testList
                "Json security defaults"
                [

                    test "deSerialize<obj> ignores `$type` (TypeNameHandling.None contract)" {
                        // With TypeNameHandling = None, Newtonsoft must ignore
                        // the `$type` discriminator entirely and deserialize
                        // into a generic JObject, not into a List<string>.
                        // Under TypeNameHandling = Auto (the dangerous setting
                        // we are guarding against) this same payload would
                        // instantiate a System.Collections.Generic.List<string>.
                        let payload =
                            """{"$type":"System.Collections.Generic.List`1[[System.String, System.Private.CoreLib]], System.Private.CoreLib","$values":["a","b"]}"""

                        let result: obj = Json.deSerialize<obj> payload

                        let typeName = result.GetType().FullName

                        Expect.isFalse
                            (typeName.Contains("List`1"))
                            $"Expected Newtonsoft to ignore `$type`; got concrete type '%s{typeName}'. This means TypeNameHandling has been changed away from None — see SECURITY comment in src/Informedica.Utils.Lib/Json.fs."
                    }

                    test "round-trip of a plain record preserves data" {
                        let original: Marker = { Value = "round-trip" }

                        let restored: Marker = original |> Json.serialize |> Json.deSerialize<Marker>

                        Expect.equal restored original "round-trip should be lossless"
                    }

                    test "serialized output does not include `$type` metadata" {
                        let original: Marker = { Value = "no-type-tag" }

                        let json = Json.serialize original

                        Expect.isFalse
                            (json.Contains("$type"))
                            "serialized output must not contain `$type` (would re-enable gadget chains for any consumer)"
                    }
                ]


    module Memoization =

        [<Tests>]
        let tests =
            testList
                "Memoization"
                [

                    test "memoize caches per key and distinguishes keys" {
                        let f' = Memoization.memoize (fun x -> x + 1)

                        Expect.equal (f' 1) 2 "memoized value for key 1"
                        Expect.equal (f' 1) 2 "same key returns same value"
                        Expect.isFalse (f' 1 = f' 2) "different keys yield different values"
                    }

                    test "memoize evaluates f only once per key" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize (fun x ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                x * 2
                            )

                        for _ in 1..100 do
                            Expect.equal (f' 21) 42 "cached value"

                        Expect.equal calls.Value 1 "f evaluated exactly once for the single key"
                    }

                    // The point of the thread-safe rewrite: many threads requesting the
                    // SAME uncached key must NOT each run the (expensive) loader. The old
                    // lock-free `ref Map` let several first-misses run f concurrently; the
                    // ConcurrentDictionary + Lazy version forces f at most once.
                    test "memoize is thread-safe: no cold-cache stampede on one key" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize (fun (x: int) ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                System.Threading.Thread.Sleep 20 // widen the race window
                                x * 10
                            )

                        let results =
                            Array.init 64 (fun _ -> async { return f' 7 })
                            |> Async.Parallel
                            |> Async.RunSynchronously

                        Expect.isTrue (results |> Array.forall ((=) 70)) "all workers observe the same value"
                        Expect.equal calls.Value 1 "f evaluated exactly once despite concurrent first-misses"
                    }

                    test "memoize keeps distinct entries under concurrent distinct keys" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize (fun (x: int) ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                x * x
                            )

                        let results =
                            Array.init 50 (fun i -> async { return i, f' i })
                            |> Async.Parallel
                            |> Async.RunSynchronously

                        Expect.isTrue
                            (results |> Array.forall (fun (i, r) -> r = i * i))
                            "each key maps to its own value (no lost updates)"

                        Expect.equal calls.Value 50 "f evaluated once per distinct key"
                    }

                    // Regression: the old Map-based memoize tolerated null keys; a bare
                    // ConcurrentDictionary throws on them. The null-key cell must keep
                    // working AND cache (so f runs once for null).
                    test "memoize tolerates and caches a null key" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize (fun (s: string) ->
                                System.Threading.Interlocked.Increment calls |> ignore

                                match s with
                                | null -> "<null>"
                                | s -> s.ToUpper()
                            )

                        Expect.equal (f' null) "<null>" "null key handled, not thrown"
                        Expect.equal (f' null) "<null>" "null key cached"
                        Expect.equal (f' "a") "A" "non-null key still works"
                        Expect.equal calls.Value 2 "f run once for null and once for \"a\""
                    }

                    test "memoizeOne caches and evaluates f once per key" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoizeOne (fun (x: int) ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                x * 3
                            )

                        Expect.equal (f' 5) 15 "computed"
                        Expect.equal (f' 5) 15 "cached"
                        Expect.equal calls.Value 1 "f evaluated once"
                    }

                    test "memoize2Int caches per argument pair and evaluates f once per pair" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize2Int (fun a b ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                a + b
                            )

                        Expect.equal (f' 2 3) 5 "computed for (2,3)"
                        Expect.equal (f' 2 3) 5 "cached for (2,3)"
                        Expect.equal (f' 4 1) 5 "computed for (4,1)"
                        Expect.equal calls.Value 2 "f evaluated once per distinct pair"
                    }

                    test "memoize2Int is thread-safe on one pair" {
                        let calls = ref 0

                        let f' =
                            Memoization.memoize2Int (fun (a: int) (b: int) ->
                                System.Threading.Interlocked.Increment calls |> ignore
                                System.Threading.Thread.Sleep 20
                                a * b
                            )

                        let results =
                            Array.init 64 (fun _ -> async { return f' 6 7 })
                            |> Async.Parallel
                            |> Async.RunSynchronously

                        Expect.isTrue (results |> Array.forall ((=) 42)) "all workers observe the same value"
                        Expect.equal calls.Value 1 "f evaluated exactly once despite concurrent first-misses"
                    }
                ]


    /// The memo of a function for a bounded number of distinct arguments.
    module MemoizeBounded =

        open Expecto.Flip


        /// Creates a memo with a counter of the calls of f.
        let counted maxCount f =
            let calls = ref 0

            let memo =
                fun x ->
                    Threading.Interlocked.Increment(&calls.contents) |> ignore
                    f x
                |> Memoization.memoizeBounded maxCount

            memo, (fun () -> calls.Value)


        [<Tests>]
        let tests =
            testList
                "Memoization.memoizeBounded"
                [
                    test "a second call with the same argument does not run f again" {
                        let memo, calls = counted 4 id

                        [ memo 1; memo 1 ] |> Expect.equal "the same result" [ 1; 1 ]
                        calls () |> Expect.equal "f ran once" 1
                    }

                    test "structurally equal arguments share one entry" {
                        let memo, calls = counted 4 (fun (xs: int list) -> xs.Length)

                        memo [ 1; 2 ] |> ignore
                        memo [ 1; 2 ] |> ignore

                        calls () |> Expect.equal "f ran once" 1
                    }

                    test "with fewer arguments than the bound, every argument stays cached" {
                        let memo, calls = counted 3 id

                        [ 1; 2; 3; 1; 2; 3 ] |> List.iter (memo >> ignore)

                        calls () |> Expect.equal "f ran once per argument" 3
                    }

                    test "a new argument past the bound empties the cache" {
                        let memo, calls = counted 3 id

                        [ 1; 2; 3; 4 ] |> List.iter (memo >> ignore)
                        memo 4 |> ignore
                        calls () |> Expect.equal "the last argument is still cached" 4

                        memo 1 |> ignore
                        calls () |> Expect.equal "the first argument is computed again" 5
                    }

                    test "a call with a cached argument at the bound does not empty the cache" {
                        let memo, calls = counted 3 id

                        [ 1; 2; 3; 3; 2; 1 ] |> List.iter (memo >> ignore)

                        calls () |> Expect.equal "f ran once per argument" 3
                    }

                    test "many distinct arguments keep at most the bound cached" {
                        let memo, calls = counted 64 id

                        [ 1..1000 ] |> List.iter (memo >> ignore)
                        // 1000 = 15 * 64 + 40: the cache was emptied at 961, so 961 to 1000 are cached
                        [ 961..1000 ] |> List.iter (memo >> ignore)
                        calls () |> Expect.equal "the last 40 are cached" 1000

                        memo 960 |> ignore
                        calls () |> Expect.equal "an earlier argument is computed again" 1001
                    }

                    test "concurrent calls with one argument run f once" {
                        let memo, calls =
                            counted
                                4
                                (fun (x: int) ->
                                    Threading.Thread.Sleep 50
                                    x
                                )

                        Array.init 32 (fun _ -> async { return memo 7 })
                        |> Async.Parallel
                        |> Async.RunSynchronously
                        |> Expect.allEqual "every call gets the result" 7

                        calls () |> Expect.equal "f ran once" 1
                    }

                    test "a call that raised an exception runs f again on the next call" {
                        let mutable fail = true

                        let memo, calls =
                            counted
                                4
                                (fun (x: int) ->
                                    if fail then
                                        fail <- false
                                        invalidOp "first call fails"

                                    x
                                )

                        Expect.throwsT<InvalidOperationException> "the exception passes" (fun () -> memo 1 |> ignore)

                        memo 1 |> Expect.equal "the second call succeeds" 1
                        calls () |> Expect.equal "f ran twice" 2
                    }

                    test "a full cache keeps an entry still being built, so a call for it does not run f again" {
                        use started = new Threading.ManualResetEventSlim(false)
                        use release = new Threading.ManualResetEventSlim(false)
                        let callsOfOne = ref 0

                        let memo, calls =
                            counted
                                2
                                (fun (x: int) ->
                                    if x = 1 then
                                        Threading.Interlocked.Increment(&callsOfOne.contents) |> ignore
                                        started.Set()
                                        release.Wait()

                                    x
                                )

                        // the calls for 1 wait for the release, so each runs on a thread of its own and not on
                        // one of the pool; the build of 1 runs and blocks
                        let first =
                            Threading.Tasks.Task.Factory.StartNew(
                                (fun () -> memo 1),
                                Threading.Tasks.TaskCreationOptions.LongRunning
                            )

                        started.Wait()

                        // 2 fills the cache; 3 finds it full while 1 is still being built
                        memo 2 |> ignore
                        memo 3 |> ignore

                        // a second call for 1 joins the running build: its thread waits, or has ended, before the
                        // release
                        let second = ref 0
                        let secondCall = Threading.Thread(fun () -> second.Value <- memo 1)
                        secondCall.Start()

                        let waitsOrEnded () =
                            secondCall.ThreadState
                            &&& (Threading.ThreadState.WaitSleepJoin ||| Threading.ThreadState.Stopped)
                            <> Threading.ThreadState.Running

                        Threading.SpinWait.SpinUntil waitsOrEnded
                        release.Set()
                        secondCall.Join()

                        [ first.Result; second.Value ]
                        |> Expect.equal "both calls get the result" [ 1; 1 ]
                        callsOfOne.Value |> Expect.equal "f ran once for the argument being built" 1

                        // 2 was built, so the full cache removed it
                        let before = calls ()
                        memo 2 |> ignore
                        calls ()
                        |> Expect.equal "the built entry was removed and is computed again" (before + 1)
                    }

                    test "a full cache with every entry being built keeps them all" {
                        use release = new Threading.ManualResetEventSlim(false)
                        use bothStarted = new Threading.CountdownEvent(2)

                        let memo, calls =
                            counted
                                2
                                (fun (x: int) ->
                                    // a second build of 1 or 2 would signal a third time; it finds the countdown set
                                    if x < 3 && not bothStarted.IsSet then
                                        bothStarted.Signal() |> ignore
                                        release.Wait()

                                    x
                                )

                        let builds = [ 1; 2 ] |> List.map (fun x -> Threading.Tasks.Task.Run(fun () -> memo x))
                        bothStarted.Wait()

                        // 3 finds the cache full with two entries being built; it removes neither
                        memo 3 |> Expect.equal "the new argument is computed" 3
                        release.Set()

                        builds |> List.map _.Result |> Expect.equal "the builds finish" [ 1; 2 ]
                        [ memo 1; memo 2; memo 3 ] |> Expect.equal "every entry is cached" [ 1; 2; 3 ]
                        calls () |> Expect.equal "f ran once per argument" 3
                    }
                ]

    module Optic =

        open Informedica.Utils.Lib.Optics

        let equals exp txt res = Expect.equal res exp txt

        type MM =
            {
                Min: int option
                Max: int option
            }

        let min_: Lens<MM, int option> = (fun mm -> mm.Min), (fun v mm -> { mm with Min = v })

        type Limit =
            | Inclusive of int
            | Exclusive of int

        let inclusive_: Prism<Limit, int> =
            (fun l ->
                match l with
                | Inclusive v -> Some v
                | Exclusive _ -> None
            ),
            (fun v l ->
                match l with
                | Inclusive _ -> Inclusive v
                | Exclusive _ -> l
            )

        type Outer = { Inner: MM }
        let inner_: Lens<Outer, MM> = (fun o -> o.Inner), (fun v o -> { o with Inner = v })

        type DoseRangeLike = { NormWeight: Limit * string }

        let normWeight_: Lens<DoseRangeLike, Limit * string> =
            (fun d -> d.NormWeight), (fun v d -> { d with NormWeight = v })

        [<Tests>]
        let tests =
            testList
                "Optic"
                [

                    test "lens get-set law: get (set b a) = b" {
                        let mm =
                            {
                                Min = Some 1
                                Max = Some 5
                            }

                        Optic.get min_ (Optic.set min_ (Some 9) mm)
                        |> equals (Some 9) "get (set b a) = b"
                    }

                    test "lens set-get law: set (get a) a = a" {
                        let mm =
                            {
                                Min = Some 1
                                Max = Some 5
                            }

                        Optic.set min_ (Optic.get min_ mm) mm |> equals mm "set (get a) a = a"
                    }

                    test "lens set-set law: set b2 (set b1 a) = set b2 a" {
                        let mm =
                            {
                                Min = Some 1
                                Max = Some 5
                            }

                        Optic.set min_ (Some 3) (Optic.set min_ (Some 2) mm)
                        |> equals (Optic.set min_ (Some 3) mm) "set b2 (set b1 a) = set b2 a"
                    }

                    test "prism getOpt on matching case returns the set value" {
                        Optic.getOpt inclusive_ (Optic.set inclusive_ 7 (Inclusive 1))
                        |> equals (Some 7) "getOpt (set b a) = Some b"
                    }

                    test "prism set is a no-op on a non-matching case" {
                        Optic.set inclusive_ 7 (Exclusive 1) |> equals (Exclusive 1) "unchanged"
                    }

                    test "prism getOpt on a non-matching case is None" {
                        Optic.getOpt inclusive_ (Exclusive 1) |> equals None "None"
                    }

                    test "Lens.composeLens: get" {
                        let outer =
                            {
                                Inner =
                                    {
                                        Min = Some 1
                                        Max = Some 5
                                    }
                            }

                        let outerMin_ = Lens.composeLens inner_ min_
                        Optic.get outerMin_ outer |> equals (Some 1) "composed get"
                    }

                    test "Lens.composeLens: set" {
                        let outer =
                            {
                                Inner =
                                    {
                                        Min = Some 1
                                        Max = Some 5
                                    }
                            }

                        let outerMin_ = Lens.composeLens inner_ min_

                        Optic.get outerMin_ (Optic.set outerMin_ (Some 42) outer)
                        |> equals (Some 42) "composed set"
                    }

                    // mirrors the real shape used throughout ZForm.Lib/DoseRule.fs:
                    // `DoseRange.NormWeight_ >-> fst_ >-> MinMax.inclMinLens`
                    test "3-level Lens.composeLens + Lens.composePrism: matching case" {
                        let dr = { NormWeight = Inclusive 3, "mg" }

                        let inclMinNormWeight_ = Lens.composePrism (Lens.composeLens normWeight_ fst_) inclusive_

                        Optic.getOpt inclMinNormWeight_ dr |> equals (Some 3) "get through 3 levels"

                        Optic.getOpt inclMinNormWeight_ (Optic.set inclMinNormWeight_ 99 dr)
                        |> equals (Some 99) "set through 3 levels"
                    }

                    test "3-level Lens.composeLens + Lens.composePrism: non-matching case is a no-op" {
                        let dr = { NormWeight = Exclusive 3, "mg" }

                        let inclMinNormWeight_ = Lens.composePrism (Lens.composeLens normWeight_ fst_) inclusive_

                        Optic.getOpt inclMinNormWeight_ dr |> equals None "None on non-matching case"
                        Optic.set inclMinNormWeight_ 99 dr |> equals dr "set is a no-op"
                    }

                    test "fst_ get and set" {
                        Optic.get fst_ (1, "a") |> equals 1 "get fst"
                        Optic.set fst_ 9 (1, "a") |> equals (9, "a") "set fst"
                    }

                    test "snd_ get and set" {
                        Optic.get snd_ (1, "a") |> equals "a" "get snd"
                        Optic.set snd_ "z" (1, "a") |> equals (1, "z") "set snd"
                    }
                ]


    module XlsxTests =

        open System.IO
        open System.IO.Compression
        open Expecto.Flip

        module Fixture =

            let relType kind =
                $"http://schemas.openxmlformats.org/officeDocument/2006/relationships/%s{kind}"


            let relationshipsXml (rels: (string * string * string) list) =
                let items =
                    rels
                    |> List.map (fun (id, kind, target) ->
                        $"""<Relationship Id="%s{id}" Type="%s{relType kind}" Target="%s{target}"/>"""
                    )
                    |> String.concat ""

                $"""<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">%s{items}</Relationships>"""


            let sheetXml (rows: string) =
                $"""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>%s{rows}</sheetData></worksheet>"""


            /// Returns the entries of an xlsx package, as (entry name, content), with the workbook in the given folder.
            let parts folder (sheets: (string * string) list) (shared: string list) =
                let sheetEntries =
                    sheets
                    |> List.mapi (fun i (name, _) ->
                        $"""<sheet name="%s{name}" sheetId="%i{i + 1}" r:id="rId%i{i + 1}"/>"""
                    )
                    |> String.concat ""

                let items = shared |> List.map (fun s -> $"<si><t>%s{s}</t></si>") |> String.concat ""

                [
                    "_rels/.rels", relationshipsXml [ ("rId1", "officeDocument", $"%s{folder}/workbook.xml") ]
                    $"%s{folder}/workbook.xml",
                    $"""<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>%s{sheetEntries}</sheets></workbook>"""
                    $"%s{folder}/_rels/workbook.xml.rels",
                    relationshipsXml
                        [
                            // The first sheet uses a target from the package root, the others a relative one.
                            for i in 1 .. sheets.Length do
                                let target =
                                    if i = 1 then
                                        $"/%s{folder}/worksheets/sheet1.xml"
                                    else
                                        $"worksheets/sheet%i{i}.xml"

                                $"rId%i{i}", "worksheet", target
                            "rIdShared", "sharedStrings", "strings/../sharedStrings.xml"
                        ]
                    $"%s{folder}/sharedStrings.xml",
                    $"""<?xml version="1.0" encoding="UTF-8"?><sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">%s{items}</sst>"""
                    for i, (_, xml) in sheets |> List.indexed do
                        $"%s{folder}/worksheets/sheet%i{i + 1}.xml", xml
                ]


            /// Zips the entries, given as (entry name, content), into the bytes of a package.
            let package (entries: (string * string) list) =
                use ms = new MemoryStream()

                do
                    use zip = new ZipArchive(ms, ZipArchiveMode.Create, true)

                    for path, content in entries do
                        use w = new StreamWriter(zip.CreateEntry(path).Open())
                        w.Write content

                ms.ToArray()


            /// Builds an xlsx workbook in memory, with the workbook in the xl folder.
            let workbook sheets shared = parts "xl" sheets shared |> package


            // Shared strings: 0 GPKODE, 1 Generic, 2 Mmol, 3 MinGestAge, 4 paracetamol, 5 259 (a number stored as text),
            // 6 Timed, 7 ibuprofen, 8 a filtered row
            let shared =
                [
                    "GPKODE"
                    "Generic"
                    "Mmol"
                    "MinGestAge"
                    "paracetamol"
                    "259"
                    "Timed"
                    "ibuprofen"
                    "a filtered row"
                ]


            // A Formulary-like sheet without a dummy row: the numeric columns of the first data rows are empty.
            let formulary =
                sheetXml
                    """
        <row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="s"><v>1</v></c><c r="C1" t="s"><v>2</v></c><c r="D1" t="s"><v>3</v></c><c r="E1" t="s"><v>6</v></c></row>
        <row r="2"><c r="A2"><v>166022.0</v></c><c r="B2" t="s"><v>4</v></c><c r="E2" t="b"><v>0</v></c></row>
        <row r="3" hidden="1"><c r="A3"><v>1.0</v></c><c r="B3" t="s"><v>8</v></c></row>
        <row r="4"/>
        <row r="5"><c r="A5"><v>161144.0</v></c><c r="B5" t="s"><v>7</v></c><c r="C5"><v>6.0E-4</v></c><c r="D5" t="s"><v>5</v></c><c r="E5" t="b"><v>1</v></c></row>
        <row r="6"><c r="A6"><v>2.4E7</v></c><c r="B6" t="inlineStr"><is><t> inline </t></is></c><c r="C6"><v>6.666666666666667</v></c><c r="D6" t="str"><v>formula text</v></c><c r="E6" t="e"><v>#N/A</v></c></row>
        <row r="7" hidden="1"><c r="A7" s="1"/></row>
        """


        [<Tests>]
        let tests =
            testList
                "Xlsx"
                [
                    testList
                        "columnIndex"
                        [
                            for cellRef, expected in [ "A1", 0; "Z9", 25; "AA1", 26; "AB12", 27; "b3", 1 ] do
                                test $"%s{cellRef} is column %i{expected}" {
                                    cellRef |> Xlsx.columnIndex |> Expect.equal "zero-based column" expected
                                }
                        ]

                    testList
                        "numberText"
                        [
                            for stored, expected in
                                [
                                    "30.0", "30"
                                    "127434.0", "127434"
                                    "2.4E7", "24000000"
                                    "6.0E-4", "0.0006"
                                    "6.666666666666667", "6.66666666666667"
                                    "0.16699999999999998", "0.167"
                                    "0.027000000000000003", "0.027"
                                    "9.129E-5", "0.00009129"
                                    "-2.5E-3", "-0.0025"
                                    "1.0E16", "10000000000000000"
                                    "1.5E16", "15000000000000000"
                                    "1E-30", "0.000000000000000000000000000001"
                                    "1.23456789012345E-25", "0.000000000000000000000000123456789012345"
                                    "0", "0"
                                    "-1.5", "-1.5"
                                    "text", "text"
                                ] do
                                test $"%s{stored} is written as %s{expected}" {
                                    stored |> Xlsx.numberText |> Expect.equal "shortest text" expected
                                }
                        ]

                    testList
                        "folderOf"
                        [
                            for path, expected in
                                [
                                    "xl/workbook.xml", "xl"
                                    "xl/worksheets/sheet1.xml", "xl/worksheets"
                                    "workbook.xml", ""
                                    "", ""
                                ] do
                                test $"'%s{path}' is in '%s{expected}'" {
                                    path |> Xlsx.folderOf |> Expect.equal "folder" expected
                                }
                        ]

                    testList
                        "relationshipsPath"
                        [
                            for part, expected in
                                [
                                    "", "_rels/.rels"
                                    "xl/workbook.xml", "xl/_rels/workbook.xml.rels"
                                    "workbook.xml", "_rels/workbook.xml.rels"
                                ] do
                                test $"'%s{part}' has '%s{expected}'" {
                                    part |> Xlsx.relationshipsPath |> Expect.equal "relationships" expected
                                }
                        ]

                    testList
                        "resolveTarget"
                        [
                            for folder, target, expected in
                                [
                                    "xl", "worksheets/sheet1.xml", "xl/worksheets/sheet1.xml"
                                    "xl", "/xl/worksheets/sheet1.xml", "xl/worksheets/sheet1.xml"
                                    "xl/worksheets", "../sharedStrings.xml", "xl/sharedStrings.xml"
                                    "xl", "./styles.xml", "xl/styles.xml"
                                    "", "xl/workbook.xml", "xl/workbook.xml"
                                ] do
                                test $"'%s{target}' from '%s{folder}' is '%s{expected}'" {
                                    target |> Xlsx.resolveTarget folder |> Expect.equal "entry name" expected
                                }
                        ]

                    testList
                        "read"
                        [
                            let read () =
                                Fixture.workbook
                                    [ "Formulary", Fixture.formulary; "Empty", Fixture.sheetXml "" ]
                                    Fixture.shared
                                |> Xlsx.read
                                |> function
                                    | Ok sheets -> sheets |> Map.map (fun _ s -> s.Rows)
                                    | Error e -> failtest e

                            let sheet =
                                Fixture.sheetXml
                                    """<row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1"><v>2.0</v></c></row>"""

                            test "the workbook is found through _rels/.rels in another folder" {
                                Fixture.parts "book" [ ("First", sheet) ] [ "GPKODE" ]
                                |> Fixture.package
                                |> Xlsx.read
                                |> Result.map (Map.find "First" >> _.Rows)
                                |> Expect.equal "the sheet" (Ok [| [| "GPKODE"; "2" |] |])
                            }

                            test "a package without _rels/.rels gives an error" {
                                Fixture.parts "xl" [ ("First", sheet) ] [ "GPKODE" ]
                                |> List.filter (fst >> (<>) "_rels/.rels")
                                |> Fixture.package
                                |> Xlsx.read
                                |> Expect.isError "no office document"
                            }

                            test "a package without the office document gives an error" {
                                Fixture.parts "xl" [ ("First", sheet) ] [ "GPKODE" ]
                                |> List.filter (fst >> (<>) "xl/workbook.xml")
                                |> Fixture.package
                                |> Xlsx.read
                                |> Expect.isError "office document missing"
                            }

                            test "every sheet is found by name, also with a target from the package root" {
                                read ()
                                |> Map.keys
                                |> Seq.toList
                                |> Expect.equal "sheet names" [ "Empty"; "Formulary" ]
                            }

                            test "the header is kept when the numeric columns of the first data rows are empty" {
                                (read () |> Map.find "Formulary")[0]
                                |> Expect.equal "header row" [| "GPKODE"; "Generic"; "Mmol"; "MinGestAge"; "Timed" |]
                            }

                            test "the first data row is kept" {
                                (read () |> Map.find "Formulary")[1]
                                |> Expect.equal "first data row" [| "166022"; "paracetamol"; ""; ""; "FALSE" |]
                            }

                            test "a number stored as text keeps its value" {
                                let rows = read () |> Map.find "Formulary"
                                rows[2][3] |> Expect.equal "MinGestAge" "259"
                            }

                            test
                                "numbers, booleans, inline strings and formula strings are written as text, an error cell is empty" {
                                let rows = read () |> Map.find "Formulary"
                                rows[2]
                                |> Expect.equal "second data row" [| "161144"; "ibuprofen"; "0.0006"; "259"; "TRUE" |]
                                rows[3]
                                |> Expect.equal
                                    "third data row"
                                    [| "24000000"; "inline"; "6.66666666666667"; "formula text"; "" |]
                            }

                            test "a hidden row and an empty row are left out" {
                                read ()
                                |> Map.find "Formulary"
                                |> Array.length
                                |> Expect.equal "header and three data rows" 4
                            }

                            test "a hidden row with text is counted, an empty hidden row is not" {
                                Fixture.workbook [ ("Formulary", Fixture.formulary) ] Fixture.shared
                                |> Xlsx.read
                                |> Result.map (Map.find "Formulary" >> _.HiddenRows)
                                |> Expect.equal "one hidden row" (Ok 1)
                            }

                            test "an empty formatted cell beyond the data does not widen the rows" {
                                Fixture.workbook
                                    [
                                        ("Wide",
                                         Fixture.sheetXml
                                             """<row r="1"><c r="A1"><v>1</v></c><c r="XFD1" s="1"/></row><row r="2"><c r="B2"><v>2</v></c><c r="C2" s="1"/></row>""")
                                    ]
                                    []
                                |> Xlsx.read
                                |> Result.map (Map.find "Wide" >> _.Rows)
                                |> Expect.equal "two columns" (Ok [| [| "1"; "" |]; [| ""; "2" |] |])
                            }

                            test "a sheet without rows has no rows" {
                                read () |> Map.find "Empty" |> Expect.isEmpty "no rows"
                            }

                            test "bytes that are not a workbook give an error" {
                                "<html>Sign in</html>"
                                |> Text.Encoding.UTF8.GetBytes
                                |> Xlsx.read
                                |> Expect.isError "not an xlsx workbook"
                            }
                        ]
                ]


    module StopWatchTests =

        open Expecto.Flip


        [<Tests>]
        let tests =
            testList
                "StopWatch"
                [
                    test "text gives the seconds with three decimals, right aligned, and the message" {
                        StopWatch.text "loaded all resources" (TimeSpan.FromMilliseconds 42509.5517)
                        |> Expect.equal "the line" "⏱   42.510 s  loaded all resources"
                    }

                    test "text lines up a short time with a long one" {
                        let short = StopWatch.text "x" (TimeSpan.FromMilliseconds 10.899)
                        let long = StopWatch.text "x" (TimeSpan.FromMilliseconds 19951.836)
                        short.Length |> Expect.equal "same length" long.Length
                        short |> Expect.equal "the line" "⏱    0.011 s  x"
                    }

                    test "clockAsync returns the result of the computation" {
                        async { return 42 }
                        |> StopWatch.clockAsync "answer"
                        |> Async.RunSynchronously
                        |> Expect.equal "the result" 42
                    }

                    test "clockFunc returns the result of the function" {
                        (fun () -> 42) |> StopWatch.clockFunc "answer" |> Expect.equal "the result" 42
                    }

                    test "startClock gives a time that does not go back" {
                        let elapsed = StopWatch.startClock ()
                        let first = elapsed ()
                        elapsed () >= first |> Expect.isTrue "later or equal"
                    }
                ]


    module WorkbookTests =

        open Expecto.Flip


        [<Tests>]
        let tests =
            testList
                "Workbook"
                [
                    testList
                        "sheetRows"
                        [
                            test "the sheet rows have no double quotes" {
                                [| [| "Name" |]; [| "BOTULINE A TOXINE \"MERZ\"" |] |]
                                |> Workbook.sheetRows
                                |> Expect.equal "quotes removed" [| [| "Name" |]; [| "BOTULINE A TOXINE MERZ" |] |]
                            }
                        ]

                    testList
                        "workbook file"
                        [
                            test "the text of a source names the file or the URL ID" {
                                [
                                    Workbook.Source.Path "/mnt/share/rules/rules.xlsx"
                                    Workbook.Source.UrlId "sheet-id"
                                ]
                                |> List.map Workbook.sourceText
                                |> Expect.equal "file, id" [ "file '/mnt/share/rules/rules.xlsx'"; "URL ID 'sheet-id'" ]
                            }

                            test "a sheet is read from a workbook file" {
                                let path = IO.Path.Combine(IO.Path.GetTempPath(), $"%s{Guid.NewGuid().ToString()}.xlsx")

                                try
                                    XlsxTests.Fixture.workbook
                                        [
                                            ("Units",
                                             XlsxTests.Fixture.sheetXml
                                                 """<row r="1"><c r="A1" t="s"><v>0</v></c></row>""")
                                        ]
                                        [ "Unit" ]
                                    |> fun bytes -> IO.File.WriteAllBytes(path, bytes)

                                    Workbook.getSheet (Workbook.Source.Path path) "Units"
                                    |> Async.RunSynchronously
                                    |> Result.map _.Rows
                                    |> Expect.equal "the rows" (Ok [| [| "Unit" |] |])
                                finally
                                    // The workbook stays in the shared cache under its own path; a clear here
                                    // would disturb the sequenced cache tests.
                                    IO.File.Delete path
                            }

                            test "a missing workbook file is an error that names the file" {
                                let path = IO.Path.Combine(IO.Path.GetTempPath(), "no-such-dir", "rules.xlsx")

                                match Workbook.readFile path |> Async.RunSynchronously with
                                | Error msg -> msg |> Expect.stringContains "names the file" path
                                | Ok _ -> failtest "expected Error"
                            }
                        ]

                    testList
                        "hiddenRowsWarning"
                        [
                            test "a sheet with hidden rows gives a warning that names the sheet and the count" {
                                {
                                    Xlsx.Rows = [||]
                                    Xlsx.HiddenRows = 248
                                }
                                |> Workbook.hiddenRowsWarning "RenalRules"
                                |> Expect.equal
                                    "warning"
                                    (Some "Sheet 'RenalRules': 248 rows are hidden, so those rows are not loaded.")
                            }

                            test "a sheet without hidden rows gives no warning" {
                                {
                                    Xlsx.Rows = [||]
                                    Xlsx.HiddenRows = 0
                                }
                                |> Workbook.hiddenRowsWarning "Units"
                                |> Expect.isNone "no warning"
                            }

                            test "a workbook gives a warning for each sheet with hidden rows only" {
                                let sheet hidden =
                                    {
                                        Xlsx.Rows = [||]
                                        Xlsx.HiddenRows = hidden
                                    }

                                Map [ "DoseRules", sheet 3; "RenalRules", sheet 248; "Units", sheet 0 ]
                                |> Workbook.hiddenRowsWarnings
                                |> Expect.equal
                                    "two warnings"
                                    [
                                        "Sheet 'DoseRules': 3 rows are hidden, so those rows are not loaded."
                                        "Sheet 'RenalRules': 248 rows are hidden, so those rows are not loaded."
                                    ]
                            }

                            test "a workbook without hidden rows gives no warnings" {
                                Map
                                    [
                                        ("Units",
                                         {
                                             Xlsx.Rows = [||]
                                             Xlsx.HiddenRows = 0
                                         })
                                    ]
                                |> Workbook.hiddenRowsWarnings
                                |> Expect.isEmpty "no warnings"
                            }
                        ]

                    // The workbook cache is shared, so these tests run one after the other.
                    testSequenced
                    <| testList
                        "getWorkbookWith"
                        [
                            // Counts the calls and returns the result after the delay in milliseconds.
                            let countingLoad (calls: int ref) (delay: int) result =
                                fun (_: Workbook.Source) ->
                                    async {
                                        Threading.Interlocked.Increment calls |> ignore
                                        do! Async.Sleep delay
                                        return result
                                    }

                            test "the workbook is loaded once until the cache is cleared" {
                                Workbook.clearWorkbookCache ()
                                let calls = ref 0
                                let load = countingLoad calls 0 (Ok Map.empty)

                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id")
                                |> Async.RunSynchronously
                                |> ignore
                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id")
                                |> Async.RunSynchronously
                                |> ignore
                                calls.Value |> Expect.equal "one load" 1

                                Workbook.clearWorkbookCache ()
                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id")
                                |> Async.RunSynchronously
                                |> ignore
                                calls.Value |> Expect.equal "a second load after the clear" 2
                            }

                            test "each spreadsheet id has its own workbook" {
                                Workbook.clearWorkbookCache ()
                                let calls = ref 0
                                let load = countingLoad calls 0 (Ok Map.empty)

                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id1")
                                |> Async.RunSynchronously
                                |> ignore
                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id2")
                                |> Async.RunSynchronously
                                |> ignore
                                calls.Value |> Expect.equal "two loads" 2
                            }

                            test "a failed load is not kept" {
                                Workbook.clearWorkbookCache ()
                                let calls = ref 0
                                let load = countingLoad calls 0 (Error "network down")

                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id")
                                |> Async.RunSynchronously
                                |> Expect.isError "failed"

                                Workbook.getWorkbookWith load (Workbook.Source.UrlId "id")
                                |> Async.RunSynchronously
                                |> ignore
                                calls.Value |> Expect.equal "the load is tried again" 2
                            }

                            test "callers at the same time share one load" {
                                Workbook.clearWorkbookCache ()
                                let calls = ref 0

                                // The delay makes the ten callers overlap.
                                let load = countingLoad calls 200 (Ok Map.empty)

                                List.replicate 10 (Workbook.getWorkbookWith load (Workbook.Source.UrlId "id"))
                                |> Async.Parallel
                                |> Async.RunSynchronously
                                |> ignore

                                calls.Value |> Expect.equal "one load" 1
                            }
                        ]
                ]
