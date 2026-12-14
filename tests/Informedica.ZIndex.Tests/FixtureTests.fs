namespace Informedica.ZIndex.Tests

open System
open System.IO


/// Ensures fixture files are in place before any test reads a ZIndex table.
/// Ordering is guaranteed because F# initializes modules in compilation order:
/// FixtureSetup (this module) precedes FixtureTests in the same file.
/// The ZIndex modules no longer read the G-Standaard files at module
/// initialisation, so loading them is safe on its own. The reads are
/// memoized, though, and a memoized failure is cached for the process just as a
/// success is, so the fixtures must still exist before the first read.
[<AutoOpen>]
module FixtureSetup =

    let fixtureZindexDir = Informedica.Utils.Lib.AppPath.zindexDir ()

    // Run fixture setup at module initialization time (before any test runs).
    // Pre-existing BST files are backed up and restored via ProcessExit handler.
    let fixtureCreatedFiles: ZIndexFixture.FixtureResult =
        let zDir = fixtureZindexDir

        if Directory.GetFiles(zDir, "BST*.test") |> Array.isEmpty then
            ZIndexFixture.generate zDir

        let result = ZIndexFixture.setupForTest zDir
        // Register ProcessExit handler for reliable teardown.
        // This fires regardless of whether Main.fs finally block runs.
        AppDomain.CurrentDomain.ProcessExit.Add(fun _ -> ZIndexFixture.teardownAfterTest result)
        result


module FixtureTests =

    open Expecto
    open Expecto.Flip

    open Informedica.Utils.Lib.BCL
    open Informedica.ZIndex.Lib


    module BstTableTests =

        let tests =
            testList
                "BST table parsing with synthetic data"
                [

                    test "BST001T has field definitions for multiple tables" {
                        BST001T.getPosl "BST902T"
                        |> List.isEmpty
                        |> Expect.isFalse "BST001T should define BST902T fields"
                    }

                    test "BST711T contains paracetamol tablet record" {
                        Zindex.BST711T.records ()
                        |> Array.exists (fun r -> r.GPKODE = 694554)
                        |> Expect.isTrue "GPK 694554 (paracetamol tablet) should exist"
                    }

                    test "BST711T contains meropenem record" {
                        Zindex.BST711T.records ()
                        |> Array.map (fun r -> Names.getName r.GPNMNR Names.Full)
                        |> Array.filter (fun n -> n |> String.toLower |> String.contains "meropenem")
                        |> Array.isEmpty
                        |> Expect.isFalse "BST711T should contain a record whose name includes 'meropenem'"
                    }

                    test "BST711T paracetamol has correct ATC code" {
                        Zindex.BST711T.records ()
                        |> Array.tryFind (fun r -> r.GPKODE = 694554)
                        |> Option.map _.ATCODE.Trim()
                        |> Option.defaultValue ""
                        |> Expect.equal "paracetamol ATC should be N02BE01" "N02BE01"
                    }

                    test "BST902T contains route entries" {
                        Names.getItems Names.Route Names.Fifty
                        |> Array.length
                        |> fun n -> n >= 5
                        |> Expect.isTrue "should have at least 5 routes"
                    }

                    test "BST902T contains unit entries for GenericUnit" {
                        Names.getItems Names.GenericUnit Names.Fifty
                        |> Array.length
                        |> fun n -> n >= 5
                        |> Expect.isTrue "should have at least 5 units"
                    }

                    test "BST902T has 'oraal' in routes" {
                        Names.getItems Names.Route Names.TwentyFive
                        |> Array.map snd
                        |> Array.exists (fun s -> s |> String.toLower |> String.contains "oraal")
                        |> Expect.isTrue "routes should include 'oraal'"
                    }

                    test "BST902T has 'mg' in generic units" {
                        Names.getItems Names.GenericUnit Names.TwentyFive
                        |> Array.map snd
                        |> Array.exists (fun s -> s.Trim() = "mg")
                        |> Expect.isTrue "units should include 'mg'"
                    }

                    test "BST750T natriumchloride has correct molar mass" {
                        Zindex.BST750T.records ()
                        |> Array.tryFind (fun r -> r.GNGNAM |> String.equalsCapInsens "natriumchloride")
                        |> function
                            | None -> failtest "natriumchloride not found in BST750T"
                            | Some s ->
                                s.GNMOLE
                                |> Expect.floatClose "natriumchloride molar mass should be ~58.44" Accuracy.low 58.44
                    }

                    test "BST750T paracetamol molar mass is ~151.163" {
                        Zindex.BST750T.records ()
                        |> Array.tryFind (fun r -> r.GNGNAM |> String.equalsCapInsens "paracetamol")
                        |> function
                            | None -> failtest "paracetamol not found in BST750T"
                            | Some s ->
                                s.GNMOLE
                                |> Expect.floatClose "paracetamol molar mass should be ~151.163" Accuracy.low 151.163
                    }

                    test "BST643T has dose categories" {
                        Zindex.BST643T.records ()
                        |> Array.length
                        |> fun n -> n >= 1
                        |> Expect.isTrue "should have at least 1 dose category"
                    }

                    test "BST649T has dose values" {
                        Zindex.BST649T.records ()
                        |> Array.length
                        |> fun n -> n >= 1
                        |> Expect.isTrue "should have at least 1 dose value record"
                    }

                    test "BST649T paracetamol oral norm min is 500 mg" {
                        Zindex.BST649T.records ()
                        |> Array.tryFind (fun r -> r.GPDDNR = 3001)
                        |> function
                            | None -> failtest "dose number 3001 not found in BST649T"
                            | Some d ->
                                d.GPNRMMIN
                                |> Expect.floatClose "paracetamol oral norm min should be 500 mg" Accuracy.low 500.0
                    }

                    test "BST922T has text block records" {
                        Zindex.BST922T.records ()
                        |> Array.length
                        |> fun n -> n >= 1
                        |> Expect.isTrue "should have at least 1 text block"
                    }

                    test "BST801T has paracetamol ATC entry" {
                        Zindex.BST801T.records ()
                        |> Array.exists (fun r -> r.ATCODE.Trim() = "N02BE01")
                        |> Expect.isTrue "BST801T should contain N02BE01 (paracetamol)"
                    }

                ]


    module SubstanceTests =

        let tests =
            testList
                "Substance cache (demo)"
                [

                    test "demo cache has natriumchloride" {
                        Substance.get ()
                        |> Array.exists (fun s -> s.Name |> String.equalsCapInsens "natriumchloride")
                        |> Expect.isTrue "natriumchloride should be in substance cache"
                    }

                    test "natriumchloride 1g ≈ 17 mmol" {
                        Substance.get ()
                        |> Array.tryFind (fun s -> s.Name |> String.equalsCapInsens "natriumchloride")
                        |> function
                            | None -> failtest "natriumchloride not found in substance cache"
                            | Some s ->
                                1000.0 / (s.Mole |> float)
                                |> Expect.floatClose "1 g NaCl should be ≈17.11 mmol" Accuracy.low 17.11
                    }

                ]


    module GenPresProductTests =

        let tests =
            testList
                "GenPresProduct cache (demo)"
                [

                    test "demo cache returns products" {
                        GenPresProduct.get []
                        |> Array.length
                        |> fun n -> n >= 1
                        |> Expect.isTrue "demo cache should have products"
                    }

                ]


    module RuleFinderTests =

        /// Finds the dose rules as find did before the GPK index, by scanning all dose rules for each GPK.
        let findByScan gpks (filter: Filter) =
            let pat = filter.Patient

            let r =
                match filter.Product with
                | GPKRoute(_, route) -> route
                | GenericFormRoute gsr -> gsr.Route

            match filter.Product with
            | GPKRoute(gpk, _) -> [| gpk |]
            | GenericFormRoute gsr ->
                GenPresProduct.filter gsr.Generic gsr.Form gsr.Route
                |> Array.collect (fun gpp -> gpp.GenericProducts |> Array.map _.Id)
            |> Array.collect (fun gpk ->
                DoseRule.get gpks
                |> Array.filter (fun dr ->
                    (dr.CareGroup = DoseRule.Constants.intensive
                     || dr.CareGroup = DoseRule.Constants.all)
                    && dr.GenericProduct |> Array.exists (fun gp -> gp.Id = gpk)
                    && dr.Routes |> Array.exists (String.equalsCapInsens r)
                    && dr.Age |> RuleFinder.inRange pat.Age
                    && dr.Weight |> RuleFinder.inRange pat.Weight
                    && dr.BSA |> RuleFinder.inRange pat.BSA
                )
                |> Array.distinct
            )


        /// At most n items spread evenly over xs.
        let spread n (xs: 'a[]) =
            if xs.Length <= n then
                xs
            else
                [| for i in 0 .. n - 1 -> xs[i * xs.Length / n] |]


        /// Age in months, weight in kg and body surface area in m2.
        let patients =
            [
                None, None, None
                Some 0.5, Some 3.5, None
                Some 24., Some 14.5, None
                Some 240., Some 70., Some 1.8
            ]


        let tests =
            testList
                "RuleFinder (demo)"
                [

                    test "an index of no dose rules is empty" {
                        [||] |> RuleFinder.indexByGpk |> _.Count |> Expect.equal "no GPKs" 0
                    }

                    test "the index lists each dose rule under each of its GPKs, in the order of the dose rules" {
                        let rules = DoseRule.get []
                        let index = rules |> RuleFinder.indexByGpk

                        for KeyValue(gpk, listed) in index |> Seq.truncate 200 do
                            rules
                            |> Array.filter (fun dr -> dr.GenericProduct |> Array.exists (fun gp -> gp.Id = gpk))
                            |> Expect.equal $"the dose rules of GPK %i{gpk}" listed
                    }

                    test "a GPK without dose rules has no dose rules" {
                        -1 |> RuleFinder.doseRulesOf [] |> Expect.isEmpty "no dose rules"
                    }

                    test "find gives the dose rules of a scan of all dose rules for a product and a route" {
                        let products =
                            GenPresProduct.get []
                            |> Array.collect (fun gpp -> gpp.Routes |> Array.map (fun rte -> gpp.Name, gpp.Form, rte))
                            |> Array.distinct
                            |> spread 200

                        for gen, frm, rte in products do
                            for age, wght, bsa in patients do
                                let filter = RuleFinder.createFilter age wght bsa None gen frm rte

                                filter
                                |> RuleFinder.find []
                                |> Expect.equal $"%s{gen} %s{frm} %s{rte} %A{age}" (filter |> findByScan [])
                    }

                    test "find gives the dose rules of a scan of all dose rules for a GPK and a route" {
                        for gpp in GenPresProduct.get [] |> spread 50 do
                            for gp in gpp.GenericProducts do
                                for rte in gp.Route do
                                    let filter = RuleFinder.createGPKRouteFilter (Some gp.Id) rte

                                    filter
                                    |> RuleFinder.find []
                                    |> Expect.equal $"GPK %i{gp.Id} %s{rte}" (filter |> findByScan [])
                    }

                ]


    let tests =
        testList
            "ZIndex synthetic fixture tests"
            [
                BstTableTests.tests
                SubstanceTests.tests
                GenPresProductTests.tests
                RuleFinderTests.tests
            ]
