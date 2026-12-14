namespace Informedica.ZForm.Tests


open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL

open Informedica.GenCore.Lib.Ranges
open Informedica.ZForm.Lib

module ValueUnit = Informedica.GenUnits.Lib.ValueUnit


module Helpers =

    module Env = Informedica.Utils.Lib.Env


    /// Remove whitespace inside numbers (e.g. "1 000" -> "1000")
    /// so tests don't depend on thousands-separator formatting.
    let private normalizeNumbers (s: string) =
        System.Text.RegularExpressions.Regex.Replace(s, @"(\d)\s+(\d)", "$1$2")

    /// Check that a string contains all expected substrings.
    /// Both actual and expected are normalized to remove number
    /// formatting differences before comparison.
    let shouldContainAll msg (expected: string list) (actual: string) =
        let actual' = normalizeNumbers actual

        for sub in expected do
            let sub' = normalizeNumbers sub
            actual' |> Expect.stringContains $"{msg}: should contain '{sub}'" sub'


    let vuFromStr v u =
        ValueUnit.unitFromZIndexString u |> ValueUnit.singleWithValue v |> Some


    // Rendering a DoseRange to string and creating G-Standaard dose rules load the unit mappings from Google
    // Sheets, which requires GENPRES_URL_ID. When it is not configured, such as in CI, where only the demo cache
    // is available, these tests cannot run, so they are skipped. The DTO round-trip tests need no sheet data and
    // always run. Workbook.genpresUrlId is not called here, because it is a deferred, memoized accessor, and
    // calling it to build the test list would force it.
    let private hasUrlId =
        Env.loadDotEnv () |> ignore
        Env.getItem "GENPRES_URL_ID" |> Option.isSome

    /// A test when GENPRES_URL_ID is configured, otherwise a skipped test.
    let testUrl name = if hasUrlId then test name else ptest name


open Helpers


module MinMaxTests =

    open Informedica.GenUnits.Lib

    let fromDecimal (v: decimal) u = v |> BigRational.fromDecimal |> ValueUnit.createSingle u

    let ageInMo = (fun n -> fromDecimal n Units.Time.month)
    let ageInYr = (fun n -> fromDecimal n Units.Time.year)

    let ageInclOneMo, ageExclOneYr = 1m |> ageInMo |> Inclusive, 1m |> ageInYr |> Exclusive

    let ageRange =
        MinMax.empty
        |> MinMax.Optics.setMin ageInclOneMo
        |> MinMax.Optics.setMax ageExclOneYr

    let tests =
        testList
            "MinMax"
            [
                test "ageToString" {
                    ageRange
                    |> MinMax.ageToString
                    |> shouldContainAll "age range" [ "1 maand"; "1 jaar" ]
                }
            ]


module PatientTests =

    open PatientCategory

    let processDto f dto =
        dto |> f
        dto

    let setMinAge =
        fun (dto: Dto.Dto) ->
            dto.Age.HasMin <- true
            dto.Age.Min.Value <- [| 1N |]
            dto.Age.Min.Unit <- "maand"
            dto.Age.Min.Group <- "Time"
            dto.Age.Min.Language <- "dutch"
            dto.Age.Min.Short <- true
            dto.Age.MinIncl <- true

    let setWrongUnit =
        fun (dto: Dto.Dto) ->
            dto.Age.HasMin <- true
            dto.Age.Min.Value <- [| 1N |]
            dto.Age.Min.Unit <- "m"
            dto.Age.Min.Group <- "Time"
            dto.Age.Min.Language <- "dutch"
            dto.Age.Min.Short <- true
            dto.Age.MinIncl <- true

    let setWrongGroup =
        fun (dto: Dto.Dto) ->
            dto.Age.HasMin <- true
            dto.Age.Min.Value <- [| 1N |]
            dto.Age.Min.Unit <- "g"
            dto.Age.Min.Group <- "Mass"
            dto.Age.Min.Language <- "dutch"
            dto.Age.Min.Short <- true
            dto.Age.MinIncl <- true

    let tests =
        testList
            "Patient"
            [
                test "an 'empty patient'" {
                    Dto.dto ()
                    |> Dto.fromDto
                    |> function
                        | None -> "false"
                        | Some p -> p |> toString
                    |> Expect.equal "should be an empty string" ""
                }

                test "a patient with a min age" {
                    Dto.dto ()
                    |> processDto setMinAge
                    |> Dto.fromDto
                    |> function
                        | None -> "false"
                        | Some p -> p |> toString
                    |> Expect.equal "should be 'Leeftijd: van 1 maand'" "Leeftijd: van 1 maand"
                }

                test "a patient with a min age wrong unit" {
                    skiptest "TODO: not yet implemented — currently throws during toString"
                }

                test "a patient with a min age wrong group" {
                    skiptest "TODO: not yet implemented — currently throws during toString"
                }
            ]


module DoseRangeTests =

    open Informedica.Utils.Lib.Optics
    open Informedica.GenUnits.Lib

    module Dto = DoseRule.DoseRange.Dto
    module DoseRange = DoseRule.DoseRange

    let setMinNormDose = Optic.set DoseRange.Optics.inclMinNormLens
    let setMaxNormDose = Optic.set DoseRange.Optics.inclMaxNormLens

    let setMinNormPerKgDose vu dr =
        dr
        |> Optic.set DoseRange.Optics.inclMinNormWeightLens vu
        |> Optic.set DoseRange.Optics.normWeightUnitLens Units.Weight.kiloGram

    let setMaxNormPerKgDose vu dr =
        dr
        |> Optic.set DoseRange.Optics.inclMaxNormWeightLens vu
        |> Optic.set DoseRange.Optics.normWeightUnitLens Units.Weight.kiloGram

    let setMinAbsDose vu dr =
        dr
        |> Optic.set DoseRange.Optics.inclMinAbsLens vu
        |> Optic.set DoseRange.Optics.absBSAUnitLens Units.BSA.m2

    let setMaxAbsDose vu dr =
        dr
        |> Optic.set DoseRange.Optics.inclMaxAbsLens vu
        |> Optic.set DoseRange.Optics.absBSAUnitLens Units.BSA.m2

    let drToStr = DoseRange.toString None

    let processDto f dto =
        dto |> f
        dto

    let addValues =
        fun (dto: Dto.Dto) ->
            dto.Norm.HasMin <- true
            dto.Norm.Min.Value <- [| 1N |]
            dto.Norm.Min.Unit <- "mg"
            dto.Norm.Min.Group <- "mass"

            dto.Norm.HasMax <- true
            dto.Norm.Max.Value <- [| 10N |]
            dto.Norm.Max.Unit <- "mg"
            dto.Norm.Max.Group <- "mass"

            dto.NormWeight.HasMin <- true
            dto.NormWeight.Min.Value <- [| 1N / 1_000N |]
            dto.NormWeight.Min.Unit <- "mg"
            dto.NormWeight.Min.Group <- "mass"
            dto.NormWeightUnit <- "kg"

            dto.NormWeight.HasMax <- true
            dto.NormWeight.Max.Value <- [| 1N |]
            dto.NormWeight.Max.Unit <- "mg"
            dto.NormWeight.Max.Group <- "mass"
            dto.NormWeightUnit <- "kg"

    let tests =
        testList
            "DoseRange"
            [
                test "there and back again empty doserange dto" {
                    let expct = Dto.dto () |> Dto.fromDto

                    expct |> Dto.toDto |> Dto.fromDto |> Expect.equal "should be equal" expct
                }

                test "there and back again with filled doserange dto" {
                    let expct = Dto.dto () |> processDto addValues |> Dto.fromDto

                    expct |> Dto.toDto |> Dto.fromDto |> Expect.equal "should be equal" expct
                }

                testUrl "can create a dose range" {
                    DoseRange.empty
                    |> setMaxNormDose (vuFromStr 10N "milligram")
                    |> setMaxAbsDose (vuFromStr 100N "milligram")
                    |> drToStr
                    |> shouldContainAll "dose range" [ "10 mg"; "100 mg"; "maximaal" ]
                }

                testUrl "can create a dose range with a rate" {
                    DoseRange.empty
                    |> setMinNormDose (vuFromStr 10N "milligram")
                    |> setMaxNormDose (vuFromStr 100N "milligram")
                    |> DoseRange.toString (Some ValueUnit.Units.hour)
                    |> shouldContainAll "dose range rate" [ "10 mg/uur"; "100 mg/uur" ]
                }

                testUrl "can create a dose range with a rate per kg" {
                    DoseRange.empty
                    |> setMinNormPerKgDose (vuFromStr (1N / 1_000N) "milligram")
                    |> setMaxNormPerKgDose (vuFromStr 1N "milligram")
                    |> DoseRange.convertTo ValueUnit.Units.mcg
                    |> DoseRange.toString (Some ValueUnit.Units.hour)
                    |> shouldContainAll "dose range rate per kg" [ "1 microg/kg/uur"; "1000 microg/kg/uur" ]
                }

                testUrl "can covert a unit" {
                    DoseRange.empty
                    |> setMaxNormDose (vuFromStr 1N "milligram")
                    |> setMinNormDose (vuFromStr (1N / 1_000N) "milligram")
                    |> DoseRange.convertTo ValueUnit.Units.mcg
                    |> drToStr
                    |> shouldContainAll "unit conversion" [ "1 microg"; "1000 microg" ]
                }
            ]


module DoseRuleTests =

    module Dto = DoseRule.Dto

    let tests =
        testList
            "DoseRule"
            [
                test "there and back again with an empty doserule" {
                    let doseRule = Dto.dto () |> Dto.fromDto

                    doseRule |> Dto.toDto |> Dto.fromDto |> Expect.equal "should be equal" doseRule
                }
            ]


module DosageTests =

    module Dosage = DoseRule.Dosage

    let tests =
        testList
            "Dosage"
            [
                test "an empty Dosage is not high risk" {
                    Dosage.empty.HighRisk |> Expect.isFalse "default should be false"
                }

                test "setHighRisk sets the GPRISC flag" {
                    Dosage.empty
                    |> Dosage.Optics.setHighRisk true
                    |> _.HighRisk
                    |> Expect.isTrue "should be true"
                }

                test "Dosage Dto carries the HighRisk field" {
                    let dto = Dosage.Dto.dto ()
                    dto.HighRisk <- true
                    dto.HighRisk |> Expect.isTrue "Dto exposes HighRisk"
                }
            ]


module DoseRuleDtoTests =

    open Informedica.Utils.Lib.Optics
    open Informedica.GenUnits.Lib

    module DoseRange = DoseRule.DoseRange
    module Dosage = DoseRule.Dosage
    module FormDosage = DoseRule.FormDosage
    module IndicationDosage = DoseRule.IndicationDosage


    let mg n = n |> ValueUnit.singleWithUnit Units.Mass.milliGram


    // the limits from lo mg up to and including hi mg
    let limits lo hi =
        MinMax.empty
        |> Optic.set MinMax.Optics.inclMinLens (Some(mg lo))
        |> Optic.set MinMax.Optics.inclMaxLens (Some(mg hi))


    // a dose range with every limit set
    let range: DoseRange =
        {
            Norm = limits 1N 10N
            NormWeight = limits 1N 2N, Units.Weight.kiloGram
            NormBSA = limits 3N 4N, Units.BSA.m2
            Abs = limits 5N 50N
            AbsWeight = limits 6N 7N, Units.Weight.kiloGram
            AbsBSA = limits 8N 9N, Units.BSA.m2
        }


    // a dosage with every part set
    let dosage =
        {
            Name = "paracetamol"
            StartDosage = range
            SingleDosage = range
            RateDosage = range, Units.Time.hour
            TotalDosage =
                range,
                {
                    Frequencies = [ 2N; 3N ]
                    TimeUnit = Units.Time.day
                    MinimalInterval = Some(4N |> ValueUnit.singleWithUnit Units.Time.hour)
                }
            Rules = [ GStandRule "a G-Standaard rule"; PedFormRule "a PedForm rule" ]
            HighRisk = true
        }


    // a patient dosage with the empty form dosage that PatientDosage.create gives
    let patientDosage =
        { DoseRule.PatientDosage.create PatientCategory.empty with SubstanceDosages = [ dosage ] }


    let formDosage =
        {
            Form = [ "tablet" ]
            TradeProducts =
                [
                    {
                        HPK = 1
                        Label = "a trade product"
                    }
                ]
            GenericProducts =
                [
                    {
                        GPK = 2
                        Label = "a generic product"
                    }
                ]
            PatientDosages = [ patientDosage ]
        }


    let indicationDosage =
        {
            Indications = [ "pijn"; "koorts" ]
            RouteDosages =
                [
                    {
                        Route = "oraal"
                        FormDosages = [ formDosage ]
                    }
                ]
        }


    let doseRule =
        DoseRule.create
            "paracetamol"
            [ "acetaminophen" ]
            "N02BE01"
            "a therapy group"
            "a therapy subgroup"
            "a generic group"
            "a generic subgroup"
            [ indicationDosage ]


    let tests =
        testList
            "dose rule Dto round trip"
            [
                test "a dose range with every limit set comes back the same" {
                    range
                    |> DoseRange.Dto.toDto
                    |> DoseRange.Dto.fromDto
                    |> Expect.equal "the same dose range" range
                }

                test "a dosage with every part set comes back the same" {
                    dosage
                    |> Dosage.Dto.toDto
                    |> Dosage.Dto.fromDto
                    |> Expect.equal "the same dosage" dosage
                }

                test "the empty dosage comes back the same" {
                    Dosage.empty
                    |> Dosage.Dto.toDto
                    |> Dosage.Dto.fromDto
                    |> Expect.equal "the empty dosage" Dosage.empty
                }

                test "a dosage without a rate comes back with its other parts" {
                    let noRate = { dosage with RateDosage = Dosage.empty.RateDosage }

                    noRate
                    |> Dosage.Dto.toDto
                    |> Dosage.Dto.fromDto
                    |> Expect.equal "the same dosage" noRate
                }

                test "a dosage without a frequency comes back with its other parts" {
                    let noTotal = { dosage with TotalDosage = Dosage.empty.TotalDosage }

                    noTotal
                    |> Dosage.Dto.toDto
                    |> Dosage.Dto.fromDto
                    |> Expect.equal "the same dosage" noTotal
                }

                test "a form dosage comes back with its patient dosages" {
                    formDosage
                    |> FormDosage.Dto.toDto
                    |> FormDosage.Dto.fromDto
                    |> Expect.equal "the same form dosage" (Some formDosage)
                }

                test "an indication dosage comes back with its indications" {
                    (indicationDosage |> IndicationDosage.Dto.toDto |> IndicationDosage.Dto.fromDto).Indications
                    |> Expect.equal "the indications" [ "pijn"; "koorts" ]
                }

                test "a dose rule comes back the same" {
                    doseRule
                    |> DoseRule.Dto.toDto
                    |> DoseRule.Dto.fromDto
                    |> Expect.equal "the same dose rule" doseRule
                }
            ]


module GStandTests =

    module GenPresProduct = Informedica.ZIndex.Lib.GenPresProduct


    let morfineIV () = GenPresProduct.filter "morfine" "" "INTRAVENEUS"


    let tests =
        testList
            "GStand"
            [
                test "the ATC groups of the morfine INTRAVENEUS products repeat a product" {
                    morfineIV ()
                    |> Array.collect (fun gpp ->
                        gpp |> GStand.getATCGroups None |> Array.map (fun _ -> gpp.Name, gpp.Form)
                    )
                    |> fun xs -> xs.Length > (xs |> Array.distinct |> Array.length)
                    |> Expect.isTrue "a product is in more than one ATC group"
                }

                testUrl "a product listed more than once gives the same dose rule as listed once" {
                    let gpps = morfineIV ()
                    let dr = DoseRule.create "MORFINE" [] "N02AA01" "" "" "" "" []

                    let fold gpps =
                        GStand.foldDoseRules "INTRAVENEUS" (Some 24.) (Some 14.5) None None GStand.config dr gpps

                    Array.append gpps gpps
                    |> fold
                    |> Expect.equal "the same dose rule" (gpps |> fold)
                }
            ]


module Tests =

    [<Tests>]
    let tests =
        testList
            "ZForm"
            [
                MinMaxTests.tests
                PatientTests.tests
                DoseRangeTests.tests
                DoseRuleTests.tests
                DosageTests.tests
                DoseRuleDtoTests.tests
                GStandTests.tests
            ]
