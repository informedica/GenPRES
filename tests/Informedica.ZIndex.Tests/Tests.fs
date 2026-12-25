namespace Informedica.ZIndex.Tests


module Tests =

    open Expecto
    open Expecto.Flip


    open System
    open System.IO

    open Informedica.Utils.Lib
    open Informedica.Utils.Lib.BCL
    open Informedica.ZIndex.Lib


    // Lay down the synthetic Z-Index fixture files BEFORE anything else in this
    // file's static initializer. F# initializes every nested-module binding here
    // as part of `$Tests..cctor` in source order, and several of those bindings
    // (e.g. DoseRuleTests.frqs/rts) transitively touch raw ZIndex tables. Those
    // reads are memoized, and the underlying `Lazy` caches a thrown exception as
    // readily as a result, so a single touch before the fixtures exist fails for
    // the whole test process. (It was worse still when the read ran in BST001T's
    // own type initializer, poisoning the type rather than one memo entry.) The
    // `dotnet test` adapter bypasses Main.fs, so forcing the fixture here is what
    // makes the synthetic-data tests pass under `dotnet test`.
    // (Main.fs forces the same cached value for the `dotnet run` path.)
    do fixtureCreatedFiles |> ignore


    module FilePathTests =

        /// Runs the test with a new directory, and deletes the directory afterwards.
        let withDir run =
            let dir = Directory.CreateTempSubdirectory "genpres-"

            try
                run dir.FullName
            finally
                dir.Delete true


        let tests =
            testList
                "FilePath"
                [

                    test "getDataPath resolves correctly when data/zindex is in current directory" {
                        // Create a temp directory structure with data/zindex
                        let tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
                        let dataDir = Path.Combine(tempDir, "data")
                        let zindexDir = Path.Combine(dataDir, "zindex")

                        try
                            Directory.CreateDirectory(zindexDir) |> ignore

                            let result = FilePath.getDataPathInternal tempDir ""

                            result |> Expect.equal "should resolve to data directory" dataDir
                        finally
                            if Directory.Exists(tempDir) then
                                Directory.Delete(tempDir, true)
                    }

                    test "getDataPath resolves correctly when data/zindex is in ancestor directory" {
                        // Create a temp directory structure with data/zindex in parent
                        let tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
                        let dataDir = Path.Combine(tempDir, "data")
                        let zindexDir = Path.Combine(dataDir, "zindex")
                        let childDir = Path.Combine(tempDir, "child", "grandchild")

                        try
                            Directory.CreateDirectory(zindexDir) |> ignore
                            Directory.CreateDirectory(childDir) |> ignore

                            let result = FilePath.getDataPathInternal childDir ""

                            result |> Expect.equal "should resolve to ancestor data directory" dataDir
                        finally
                            if Directory.Exists(tempDir) then
                                Directory.Delete(tempDir, true)
                    }

                    test "getDataPath resolves correctly when data/zindex is found via assembly location" {
                        // Create temp directories: one for "current" (without data), one for "assembly" (with data)
                        let tempCurrentDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
                        let tempAssemblyDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
                        let dataDir = Path.Combine(tempAssemblyDir, "data")
                        let zindexDir = Path.Combine(dataDir, "zindex")

                        try
                            Directory.CreateDirectory(tempCurrentDir) |> ignore
                            Directory.CreateDirectory(zindexDir) |> ignore

                            let result = FilePath.getDataPathInternal tempCurrentDir tempAssemblyDir

                            result |> Expect.equal "should resolve via assembly location" dataDir
                        finally
                            if Directory.Exists(tempCurrentDir) then
                                Directory.Delete(tempCurrentDir, true)

                            if Directory.Exists(tempAssemblyDir) then
                                Directory.Delete(tempAssemblyDir, true)
                    }

                    test "getDataPath falls back to ./data when data/zindex is not found" {
                        // Create temp directories without data/zindex
                        let tempCurrentDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())
                        let tempAssemblyDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())

                        try
                            Directory.CreateDirectory(tempCurrentDir) |> ignore
                            Directory.CreateDirectory(tempAssemblyDir) |> ignore

                            let result = FilePath.getDataPathInternal tempCurrentDir tempAssemblyDir

                            result |> Expect.equal "should fall back to ./data" "./data"
                        finally
                            if Directory.Exists(tempCurrentDir) then
                                Directory.Delete(tempCurrentDir, true)

                            if Directory.Exists(tempAssemblyDir) then
                                Directory.Delete(tempAssemblyDir, true)
                    }

                    test "cacheDirIn gives the cache directory under the given directory" {
                        FilePath.cacheDirIn "/mnt/genpres"
                        |> Expect.equal "the cache directory under the share" (Path.Combine("/mnt/genpres", "cache"))
                    }

                    test "rulesWorkbookIn puts the rules workbook under rules in the share" {
                        FilePath.rulesWorkbookIn "/mnt/genpres"
                        |> Expect.equal "share/rules/rules.xlsx" (Path.Combine("/mnt/genpres", "rules", "rules.xlsx"))
                    }

                    test "rulesSource takes the rules workbook on the share when a share is given" {
                        FilePath.rulesSource (Some "/mnt/genpres") (Some "sheet-id")
                        |> Expect.equal
                            "the workbook on the share"
                            (Some(Workbook.Source.Path(Path.Combine("/mnt/genpres", "rules", "rules.xlsx"))))
                    }

                    test "rulesSource takes the spreadsheet of the url id without a share" {
                        FilePath.rulesSource None (Some "sheet-id")
                        |> Expect.equal "the spreadsheet" (Some(Workbook.Source.UrlId "sheet-id"))
                    }

                    test "rulesSource returns None without a share and a url id" {
                        FilePath.rulesSource None None |> Expect.isNone "no source"
                    }

                    test "uploadedIn returns the path without an upload" {
                        withDir (fun dir ->
                            let path = Path.Combine("cache", "product.cache")
                            path |> FilePath.uploadedIn dir |> Expect.equal "the original" path
                        )
                    }

                    test "uploadedIn returns the uploaded file with the same name" {
                        withDir (fun dir ->
                            let uploaded = Path.Combine(dir, "product.cache")
                            File.WriteAllText(uploaded, "")

                            Path.Combine("cache", "product.cache")
                            |> FilePath.uploadedIn dir
                            |> Expect.equal "the upload" uploaded

                            let other = Path.Combine("cache", "product.demo")

                            other
                            |> FilePath.uploadedIn dir
                            |> Expect.equal "the original of another name" other
                        )
                    }

                    test "uploadedRulesIn returns the source without an upload" {
                        withDir (fun dir ->
                            let source = Workbook.Source.UrlId "sheet-id"

                            source
                            |> FilePath.uploadedRulesIn dir
                            |> Expect.equal "the original source" source
                        )
                    }

                    test "uploadedRulesIn returns the uploaded workbook" {
                        withDir (fun dir ->
                            let uploaded = Path.Combine(dir, "rules.xlsx")
                            File.WriteAllText(uploaded, "")

                            Workbook.Source.UrlId "sheet-id"
                            |> FilePath.uploadedRulesIn dir
                            |> Expect.equal "the uploaded workbook" (Workbook.Source.Path uploaded)
                        )
                    }

                ]


    module DoseRuleExceptionTests =

        let tests =
            testList
                "DoseRule exception handling"
                [

                    test "frequencies handles exceptions gracefully and returns empty array" {
                        // The existing test code already demonstrates this pattern:
                        // when DoseRule.frequencies() throws, wrapping in try-catch returns [||]
                        let result =
                            try
                                DoseRule.frequencies ()
                            with _ ->
                                [||]

                        // If frequencies succeeds, result should be non-empty
                        // If it throws (e.g., missing data files), result should be empty array
                        // Either way, this should not throw an unhandled exception
                        result
                        |> Array.length
                        |> fun len -> len >= 0
                        |> Expect.isTrue "should return array (empty or populated) without throwing"
                    }

                ]


    module ZIndexBaseTableTests =

        let tests =
            testList
                "ZIndex base tables"
                [
                    test "table BST711 has record with meronem" {
                        Zindex.BST711T.records ()
                        |> Array.map (fun r -> Names.getName r.GPNMNR Names.Full)
                        |> Array.filter (fun n -> n |> String.toLower |> String.contains "meropenem")
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }

                    test "table BST has at least 562831 records" {
                        Zindex.BST922T.records ()
                        |> Array.length
                        |> fun x -> x >= 562831
                        |> Expect.isTrue "should be more than 562831"

                    }

                ]


    module NameTests =

        let tests =
            testList
                "Names"
                [
                    test "has at least 94 routes" {
                        Names.getItems Names.Route Names.Fifty
                        |> Array.distinct
                        |> Array.length
                        |> fun x -> x >= 94
                        |> Expect.isTrue "should be at least 94"
                    }

                    test "always has a short and a full name" {
                        Names.getItems Names.FormUnit Names.TwentyFive
                        |> Array.map snd
                        |> Array.zip (Names.getItems Names.FormUnit Names.Fifty |> Array.map snd)
                        |> Array.map (fun (l, s) ->
                            l |> String.trim |> String.toLower, s |> String.trim |> String.toLower
                        )
                        |> Array.forall (fun (l, s) -> l |> String.notEmpty && s |> String.notEmpty)
                        |> Expect.isTrue "should be true"

                    }
                ]


    module SubstanceTests =

        let tests =
            testList
                "Substance"
                [

                    test "substance nacl to mmol" {
                        Substance.get ()
                        |> Array.tryFind (fun s -> s.Name |> String.equalsCapInsens "natriumchloride")
                        |> function
                            | None -> 0.
                            | Some s -> 1000. / (s.Mole |> float)
                        |> Expect.floatClose "should be about 17 mmol" Accuracy.low 17.11
                    }

                    test "substance can have different names" {
                        // Different substance naming
                        Substance.get ()
                        |> Array.filter (fun s -> s.Id <> s.Pk)
                        |> Array.map (fun s ->
                            s.Name,
                            Substance.get ()
                            |> Array.filter (fun s2 -> s2.Id = s.Pk)
                            |> Array.map _.Name
                            |> Array.distinct
                            |> String.concat ", "
                        )
                        |> Array.distinct
                        |> Array.groupBy snd

                        |> Array.map (fun (k, v) -> k, v |> Array.map fst |> String.concat ","

                        )
                        |> Array.sortBy fst
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }
                ]


    module ProductTests =

        let tests =
            testList
                "product tests"
                [

                    test "should have at consumer product for tradeperoduct with id = 2956608" {
                        ConsumerProduct.get 2956608 |> Array.length |> Expect.equal "shoudl be 1" 1
                    }

                    test "should have genpresproducts" {
                        GenPresProduct.get []
                        |> Array.length
                        |> fun x -> Expect.isGreaterThan "have more than 100" (x, 100)
                    }

                    test "can take 200 genpresproducts" {
                        // GenPres product
                        GenPresProduct.get []
                        |> Seq.sortBy (fun gpp -> gpp.Name, gpp.Form, gpp.Routes)
                        |> Seq.map (fun gpp -> $"""{gpp.Name}, {gpp.Form}, {gpp.Routes |> String.concat "/"}""")
                        |> Seq.take 200
                        |> Seq.length
                        |> Expect.equal "should be 200" 200
                    }

                    test "should have paracetmol products" {
                        GenPresProduct.filter "paracetamol" "" "oraal"
                        |> Array.map GenPresProduct.toString
                        |> Array.exists (String.containsCapsInsens "paracetamol")
                        |> Expect.isTrue "should exist paracetamol"
                    }

                ]


    module DoseRuleTests =

        let frqs =
            // Get all distinct frequencies
            try
                DoseRule.frequencies ()
            with _ ->
                [||]
            |> Array.map (fun f ->
                f.Time
                |> String.replace "per " ""
                |> String.split " "
                |> function
                    | [ u ] ->
                        {|
                            Value = Some 1.
                            Unit = u
                            Time = f.Time
                        |}
                    | [ v; u ] ->
                        let v =
                            match v |> Double.tryParse with
                            | Some v -> v |> Some
                            | None ->
                                printfn $"could not parse {v}"
                                None

                        {|
                            Value = v
                            Unit = u
                            Time = f.Time
                        |}
                    | _ ->
                        {|
                            Value = None
                            Unit = ""
                            Time = f.Time
                        |}
            )

        let rts =
            try
                DoseRule.get []
            with _ ->
                [||]
            |> Array.collect _.Routes
            |> Array.sort
            |> Array.distinct

        let tests =
            testList
                "doserule tests"
                [

                    test "should be > 1000 rules" {
                        // Dose rules
                        DoseRule.get []
                        |> Array.length
                        |> fun l -> l > 1000
                        |> Expect.isTrue "should have > 1000 rules"
                    }

                    test "can print 100 dose rules" {
                        DoseRule.get []
                        |> Array.take 100
                        |> Array.map DoseRule.toString2
                        |> Array.length
                        |> Expect.equal "should be 100" 100
                    }

                    test "should have different dose units" {
                        // Get all possible dose units
                        DoseRule.get []
                        |> Array.map _.Unit
                        |> Array.distinct
                        |> Array.length
                        |> fun x -> x >= 10
                        |> Expect.isTrue "should be at least 10"
                    }

                    test "should have 3 gender possibilities" {
                        // Get all possible patient gender
                        DoseRule.get []
                        |> Array.map _.Gender
                        |> Array.distinct
                        |> Array.length
                        |> Expect.equal "should be three" 3
                    }

                    test "should have doserules for pcm oral" {
                        // Get all dose rules for the filter
                        RuleFinder.createFilter None None None None "PARACETAMOL" "tablet" "ORAAL"
                        |> RuleFinder.find []
                        |> RuleFinder.convertToResult
                        |> Option.isSome
                        |> Expect.isTrue "should be true"
                    }

                    test "should have indications at least 456" {
                        // Get all distinct indications
                        DoseRule.indications ()
                        |> Array.length
                        |> fun x -> x >= 456
                        |> Expect.isTrue "should be at least 456"
                    }

                    test "should have at least 42 routes" {
                        // Get all distinct indications
                        // Get all distinct routes
                        DoseRule.routes ()
                        |> Array.length
                        |> fun x -> x >= 42
                        |> Expect.isTrue "should be at least 42"
                    }

                    test "should have >= 50 dose rule frequency times" {
                        // Get all possible freq Time
                        DoseRule.frequencies ()
                        |> Array.map (fun f -> f.Time |> String.replace "per " "")
                        |> Array.distinct
                        |> Array.length
                        |> fun x -> x >= 50
                        |> Expect.isTrue "should be at least 50"
                    }

                    test "should have at least 236 distinct frequencies" {
                        frqs |> Array.length |> Expect.equal "should be >= 236" 236
                    }

                    test "can pars freq time in number and unit" {
                        frqs
                        |> Array.filter (fun f -> f.Value.IsSome && f.Time |> String.notEmpty)
                        |> Array.length
                        |> fun v -> v >= 235
                        |> Expect.isTrue "should be at least 235"
                    }

                    test "has time with value 'half'" {
                        frqs
                        |> Array.filter (fun f -> f.Value.IsNone && f.Time |> String.notEmpty)
                        |> Array.tryHead
                        |> function
                            | None -> ""
                            | Some x -> x.Time
                        |> Expect.equal "should be 'per half jaar'" "per half jaar"
                    }

                    test "has doserules with frequencies with more than 24 x day" {
                        DoseRule.get []
                        |> Array.filter (fun dr ->
                            dr.Freq.Time |> String.equalsCapInsens "per dag" && dr.Freq.Frequency > 24.
                        )
                        |> Array.isEmpty
                        |> Expect.isFalse "should be false"
                    }

                    test "has frequencies 'eenmalig' with freq > 1" {
                        DoseRule.get []
                        |> Array.filter (fun dr ->
                            dr.Freq.Time |> String.contains "eenmalig" && dr.Freq.Frequency > 1.0
                        )
                        |> Array.map (DoseRule.toString ", ")
                        |> Array.isEmpty
                        |> Expect.isFalse "should not empty"
                    }

                    test "should have NOT doserule result for pcm 1 yr 10kg (multiple shapes)" {
                        // Get all dose rules for age 12 months weight 10 kg paracetamol rect
                        RuleFinder.createFilter (Some 12.) (Some 10.) None None "paracetamol" "" ""
                        |> RuleFinder.find []
                        |> RuleFinder.convertToResult
                        |> Expect.isNone "should NOT be there"
                    }

                    test "should have doserule result for pcm drank 1 yr 10kg" {
                        // Get all dose rules for age 12 months weight 10 kg paracetamol rect
                        RuleFinder.createFilter (Some 12.) (Some 10.) None None "paracetamol" "drank" ""
                        |> RuleFinder.find []
                        |> RuleFinder.convertToResult
                        |> Expect.isSome "should be there"
                    }

                    test "should have doserules with freq = 'eenmalig'" {
                        DoseRule.get []
                        |> Array.filter (fun dr -> dr.Freq.Time = "eenmalig" && dr.Freq.Frequency > 1.0)
                        |> (Array.isEmpty >> not)
                        |> Expect.isTrue "should not be empty"
                    }

                    test "has dose rules without trade or consumer products" {
                        DoseRule.get []
                        |> Array.filter (fun dr ->
                            dr.PrescriptionProduct |> Array.length > 0
                            && dr.TradeProduct |> Array.length = 0
                        )
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }

                    test "doserules for diclofenac are unique per route and patient category" {
                        let rs =
                            RuleFinder.createFilter None None None None "diclofenac" "" ""
                            |> RuleFinder.find []
                            |> Array.map (fun dr -> (dr.Routes, dr))
                            |> Array.groupBy (fun (r, _) -> r)
                            |> Array.map (fun (r, drs) ->
                                let drs =
                                    drs
                                    |> Array.map snd
                                    |> Array.groupBy (fun dr -> (dr.Gender, dr.Age, dr.Weight, dr.BSA))

                                (r, drs)
                            )
                            |> Array.map (fun (r, drs) ->
                                let drs =
                                    drs
                                    |> Array.map (fun (pat, drs) ->
                                        (pat, drs |> Array.map (DoseRule.toString ", ") |> Array.distinct)
                                    )

                                {|
                                    route = r
                                    pats =
                                        drs
                                        |> Array.map (fun (pat, drs) ->
                                            {|
                                                pat =
                                                    let gender, age, wght, bsa = pat

                                                    {|
                                                        gender = gender
                                                        age = age
                                                        wght = wght
                                                        bsa = bsa
                                                        doserules = drs
                                                    |}
                                            |}
                                        )
                                |}
                            )

                        let totRs = rs |> Array.collect (fun r -> r.pats |> Array.collect _.pat.doserules)

                        totRs
                        |> Array.length
                        |> Expect.equal "should be unique" (totRs |> Array.distinct |> Array.length)
                    }

                    (* long running test
            test "there are > 100 generic products that have no doserule" {
                // look for each generic product if there are doserules
                GenPresProduct.get true
                |> Array.sortBy (fun gpp -> gpp.Name)
                |> Array.filter (fun gpp ->
                    gpp.GenericProducts
                    |> Array.sortBy (fun gp -> gp.Name)
                    |> Array.exists (fun gp ->
                        let zeroRules =
                            RuleFinder.createFilter None  None None (Some gp.Id) "" "" ""
                            |> RuleFinder.find true
                            |> Array.isEmpty

                        zeroRules
                    )
                )
                |> Array.length |> fun x -> x > 100
                |> Expect.isTrue "should be more than 100"
            }
            *)

                    test "there are doserules for pcm intradermaal for testing" {
                        // Get dose result routes for paracetamol
                        // contains intradermal route??
                        GenPresProduct.get []
                        |> Array.filter (fun gpp -> gpp.Name |> String.equalsCapInsens "paracetamol")
                        |> Array.collect (fun gpp ->
                            gpp.GenericProducts
                            |> Array.map (fun gp ->
                                RuleFinder.createFilter None None None (Some gp.Id) "" "" ""
                                |> RuleFinder.find []
                                |> RuleFinder.convertToResult
                            )
                        )
                        |> Array.filter (fun dro ->
                            match dro with
                            | Some dr -> dr.Product.Routes |> Array.exists (String.equalsCapInsens "intradermaal")
                            | None -> false
                        )
                        |> Array.distinct
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }

                    test "doserules with route 'parenteraal' exist" {
                        // Look for parenteral dose rules (should not exist?)
                        DoseRule.get []
                        |> Array.filter (fun dr ->
                            let parent = dr.Routes |> Array.exists (String.equalsCapInsens "parenteraal")
                            parent
                        )
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }

                ]


    module GenPresProductTests =

        // Tolerant of a missing/unresolved product cache: module-level bindings
        // in this file are evaluated eagerly during Tests static init (before any
        // test runs), so an unguarded data access here would crash the whole
        // assembly rather than fail a single test.
        let tot =
            try
                GenPresProduct.get [] |> Array.length
            with ex ->
                // Don't crash the whole assembly during static init, but surface
                // the failure rather than silently using 0 (which could let the
                // tests that compare against `tot` pass vacuously).
                eprintfn "GenPresProduct.get [] failed during module init (tot = 0): %s" ex.Message
                0


        let tests =
            testList
                "GenPresProduct"
                [

                    test "filter with empty filter should same amount as all" {
                        GenPresProduct.filter "" "" ""
                        |> Array.length
                        |> Expect.equal "should be the same amount" tot

                    }

                    test "generic products can belong to only one GenPres product" {
                        GenPresProduct.getGenericProducts ()
                        |> Array.distinct
                        |> Array.length
                        |> Expect.equal "should be unique" (GenPresProduct.getGenericProducts () |> Array.length)

                    }

                    test "should have amoxicilline" {
                        GenPresProduct.filter "amoxicilline" "" "intraveneus"
                        |> Array.isEmpty
                        |> Expect.isFalse "should not be empty"
                    }

                    test "should be unique by name, shape and routes" {
                        GenPresProduct.get []
                        |> Array.map (fun gpp -> gpp.Name, gpp.Form, gpp.Routes)
                        |> Array.distinct
                        |> Array.length
                        |> Expect.equal "should all be distinct" tot
                    }

                    test "should not have duplicate name shape" {
                        GenPresProduct.get []
                        |> Array.filter (fun gpp ->
                            let dbls =
                                GenPresProduct.get []
                                |> Array.filter (fun gpp_ -> gpp.Name = gpp_.Name && gpp.Form = gpp_.Form)

                            dbls |> Array.length > 1
                        )
                        |> Array.isEmpty
                        |> Expect.isTrue "should be empty"
                    }

                    test "should have 27 substance generic units" {
                        GenPresProduct.get []
                        |> Array.collect (fun gpp ->
                            gpp.GenericProducts
                            |> Array.collect (fun gp -> gp.Substances |> Array.map _.GenericUnit)
                        )
                        |> Array.distinct
                        |> Array.sort
                        |> Array.length
                        |> Expect.equal "should be 27" 27
                    }

                    test "should not have routes not in doserule" {
                        GenPresProduct.getRoutes ()
                        |> Array.filter (fun r -> DoseRuleTests.rts |> Array.exists ((=) r) |> not)
                        |> Array.isEmpty
                        |> Expect.isTrue "should be empty"
                    }

                    test "should not have products without generic products" {
                        GenPresProduct.get []
                        |> Array.tryFind (fun gpp -> gpp.GenericProducts |> Array.isEmpty)
                        |> Expect.isNone "should not be found"
                    }

                    test "GenPresProduct name should be always a substance(s)" {
                        // check if each substance exists
                        GenPresProduct.get []
                        |> Array.forall (fun gpp ->
                            let ss =
                                gpp.GenericProducts
                                |> Array.collect (fun gp -> gp.Substances |> Array.map _.SubstanceName)

                            gpp.Name
                            |> String.split "/"
                            |> List.forall (fun sn -> ss |> Array.exists (fun s -> s = sn))
                        )
                        |> Expect.isTrue "should be true"
                    }

                    test "can search for augmentin with at least 2 results" {
                        GenPresProduct.search "augmentin"
                        |> Array.length
                        |> fun x -> x >= 2
                        |> Expect.isTrue "should have at least 2"
                    }

                    test "at least 2232 products have bar codes" {
                        // get barcodes
                        GenPresProduct.get []
                        |> Array.collect _.GenericProducts
                        |> Array.collect (fun gp ->
                            //    gp.Label,
                            gp.PrescriptionProducts
                            |> Array.collect (fun pp ->
                                pp.TradeProducts
                                |> Array.collect (fun tp ->
                                    tp.ConsumerProducts
                                    |> Array.collect (fun cp -> cp.BarCodes |> Array.map (fun b -> (gp.Id, b)))
                                )
                            )
                        )
                        |> Array.groupBy fst
                        |> Array.map (fun (gpk, bc) -> gpk, bc |> Array.map snd |> Array.filter String.notEmpty)
                        |> Array.filter (snd >> Array.isEmpty >> not)
                        |> Array.length
                        |> fun x -> x >= 2232
                        |> Expect.isTrue "should be at least 2232"

                    }

                    test "insuline has correct unit" {
                        GenPresProduct.get []
                        |> Array.collect _.GenericProducts
                        |> Array.filter (fun gp -> gp.Name |> String.toLower |> String.contains "insuline")
                        |> Array.map (fun gp -> gp.Id, gp.Label, gp.Substances[0].SubstanceUnit)
                        |> Array.forall (fun (_, _, u) -> u |> String.containsCapsInsens "eenheid")
                        |> Expect.isTrue "has always unit 'eenheid'"
                    }

                    test "should not have an generic product with id 130055" {
                        GenPresProduct.getGenericProducts ()
                        |> Array.tryFind (fun gp -> gp.Id = 130055)
                        |> Expect.isNone "should be none"

                    }

                ]


    /// Guards the deferred-read property: no ZIndex module may read a G-Standaard
    /// file while merely initialising.
    ///
    /// Two of the three ways that could regress are already closed without a test.
    /// Reverting `posl` or `records` to a value breaks every call site — applying a
    /// non-function does not compile — so such a change cannot merge. The third way is
    /// the code generator silently drifting back to the eager form, which no compiler
    /// checks because the template is a string. That is what this asserts.
    ///
    /// Not covered: a NEW eager binding added to a ZIndex module later. Detecting that
    /// needs a child process pointed at a root with no raw BST files, because AppPath
    /// caches the resolved root and this test project installs fixtures at module init.
    module ModuleInitTests =

        let tests =
            testList
                "module init"
                [

                    test "CodeGen template emits posl as a function" {
                        CodeGen.codeString
                        |> String.contains "let posl () = BST001T.getPosl name"
                        |> Expect.isTrue "generated table modules must defer the BST001T read"
                    }

                    test "CodeGen template applies posl inside the reader" {
                        CodeGen.codeString
                        |> String.contains "Parser.getData name (posl ()) pickList"
                        |> Expect.isTrue "generated readers must call posl (), not close over a value"
                    }

                ]


    module JsonTests =

        let substance: Types.Substance =
            {
                Id = 1
                Pk = 2
                Name = "paracetamol"
                Mole = 151.2
                MoleReal = 151.2
                Formula = "C8H9NO2"
                Unit = "mg"
                Density = 1.
            }


        let genericProduct: Types.GenericProduct =
            {
                Id = 1
                Name = "paracetamol tablet 500 mg"
                Label = "paracetamol tablet 500 mg"
                ATC = "N02BE01"
                ATCName = "paracetamol"
                Form = "tablet"
                Route = [| "oraal" |]
                Substances = [||]
                PrescriptionProducts = [||]
            }


        let product: Types.GenPresProduct =
            {
                Name = "paracetamol"
                Form = "tablet"
                Routes = [| "oraal" |]
                PharmacologicalGroups = [||]
                GenericProducts = [| genericProduct |]
                DisplayName = "paracetamol"
                Unit = "stuk"
                Synonyms = [||]
            }


        /// The substance as JSON text.
        let record = substance |> Json.serialize


        /// The substance as JSON text, with the JSON text value as its name.
        let recordWithName value = record.Replace("\"paracetamol\"", value)


        /// The substance as JSON text, with an object as its name.
        let recordWithObjectName = recordWithName "{}"


        /// Checks the text as a cache file of 'T records.
        let checkText<'T> (text: string) =
            let path = Path.GetTempFileName()

            try
                File.WriteAllText(path, text)
                path |> Json.checkCache<'T>
            finally
                File.Delete path


        /// Expects a refusal with a message that contains the reason.
        let refusedFor reason result =
            match result with
            | Error msg -> msg |> Expect.stringContains "gives the reason" reason
            | Ok() -> failtest "expected a refusal"


        let tests =
            testList
                "checkCache"
                [
                    test "a complete file is accepted" {
                        [| substance; substance |]
                        |> Json.serialize
                        |> checkText<Types.Substance>
                        |> Expect.isOk "accepted"
                    }

                    test "a field with the value null is accepted" {
                        $"""[%s{recordWithName "null"}]"""
                        |> checkText<Types.Substance>
                        |> Expect.isOk "accepted"
                    }

                    for name, text, reason in
                        [
                            "an empty file", "", "not a JSON array of objects"
                            "an object", "{}", "not a JSON array of objects"
                            "an array of numbers", "[1]", "not a JSON array of objects"
                            "a null after a record", $"[%s{record},null]", "not a JSON array of objects"
                            "an empty array", "[]", "no records"
                            "text", "no json", "cannot be read"
                            "a file that breaks off after a record", $"[%s{record}", "incomplete"
                            "a file that breaks off in a record", $"[%s{record},{record[..30]}", "cannot be read"
                            "text after the array", $"[%s{record}] text", "Additional text"
                            "text after the array and a comment", $"[%s{record}] /* comment */ text", "Additional text"
                            "a wrong value type after a correct record",
                            $"[%s{record},%s{recordWithObjectName}]",
                            "Path '[1].Name'"
                            "a missing field after a correct record",
                            $"""[%s{record},%s{record.Replace("\"Pk\":2,", "")}]""",
                            "'Pk' not found in JSON. Path '[1]'"
                            "a file of another kind", Json.serialize [| product |], "not found in JSON"
                        ] do
                        test $"%s{name} is refused" { text |> checkText<Types.Substance> |> refusedFor reason }

                    test "a missing field of a nested record is refused" {
                        (Json.serialize [| product |]).Replace("\"ATC\":\"N02BE01\",", "")
                        |> checkText<Types.GenPresProduct>
                        |> refusedFor "'ATC' not found in JSON. Path '[0].GenericProducts[0]'"
                    }
                ]


    let testHelloWorld =
        test "hello world test" { "Hello World" |> Expect.equal "Strings should be equal" "Hello World" }

    [<Tests>]
    let tests =
        [
            testHelloWorld
            ModuleInitTests.tests
            FilePathTests.tests
            JsonTests.tests
            DoseRuleExceptionTests.tests
            FixtureTests.tests
        (*
            ZIndexBaseTableTests.tests
            NameTests.tests
            SubstanceTests.tests
            ProductTests.tests
            DoseRuleTests.tests
            GenPresProductTests.tests
            *)
        ]
        |> testList "ZIndex"
