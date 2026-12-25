namespace Informedica.GenForm.Tests


module GenericLabelTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib


    /// Regression tests for the generic-name vs generic-label distinction.
    /// External lookups (G-Standaard / dose checking) must key on the base
    /// substance name, while selection/display uses the full label.
    let tests =
        testList
            "GenericLabel name vs label"
            [
                test "genericName strips the brand qualifier" {
                    GenericBrand("glycopyrronium", "Sialanar")
                    |> GenericLabel.genericName
                    |> Expect.equal "should be the base substance name" "glycopyrronium"
                }

                test "genericName strips the form qualifier" {
                    GenericForm("paracetamol", "tablet")
                    |> GenericLabel.genericName
                    |> Expect.equal "should be the base substance name" "paracetamol"
                }

                test "toString keeps the brand qualifier for display/selection" {
                    GenericBrand("glycopyrronium", "Sialanar")
                    |> GenericLabel.toString
                    |> Expect.equal "should be the full label" "glycopyrronium (Sialanar)"
                }

                test "Generic.genericName delegates to the label" {
                    Generic.create (GenericBrand("glycopyrronium", "Sialanar")) (Solid "drank") []
                    |> Generic.genericName
                    |> Expect.equal "should be the base substance name" "glycopyrronium"
                }

                test "shorthand and canonical names are returned as-is" {
                    Shorthand "amoxicilline"
                    |> GenericLabel.genericName
                    |> Expect.equal "shorthand is the name" "amoxicilline"

                    Canonical [ "amoxicilline"; "clavulaanzuur" ]
                    |> GenericLabel.genericName
                    |> Expect.equal "canonical joins with /" "amoxicilline/clavulaanzuur"
                }
            ]


module ProductFilterTests =


    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib


    /// Route mapping covering the routes used by the test fixtures.
    let routeMapping =
        [|
            {
                Long = "oraal"
                Short = "or"
            }
            {
                Long = "iv"
                Short = "iv"
            }
        |]


    /// Build a Substance with only its name set.
    let subst name : SubstanceItem =
        {
            Name = name
            Concentration = None
            MolarConcentration = None
        }


    let para = subst "paracetamol"
    let sorbitol = subst "sorbitol"
    let amox = subst "amoxicilline"


    /// Build a TradeProduct.
    let trade hpk brand substs : TradeProduct =
        {
            HPK = hpk
            Brand = brand
            Substances = substs
        }


    /// A ProductComponent with neutral defaults; only the fields that
    /// drive Product.filter are overridden per fixture.
    let baseProd: ProductComponent =
        {
            GPK = ""
            ATC = ""
            MainGroup = ""
            SubGroup = ""
            Generic = ""
            TallMan = ""
            Synonyms = [||]
            ProductLabels = []
            Label = ""
            Form = ""
            Routes = [||]
            FormQuantities = ValueUnit.singleWithUnit Units.Mass.milliGram 1N
            FormUnit = Units.Mass.milliGram
            RequiresReconstitution = false
            Reconstitution = [||]
            Predilution = None
            Divisible = None
            Substances = [||]
            TradeProducts = []
        }


    // paracetamol tablet, oraal, two brands
    let prodA =
        { baseProd with
            GPK = "1001"
            Generic = "paracetamol"
            Form = "tablet"
            Routes = [| "oraal" |]
            Substances = [| para |]
            TradeProducts = [ trade "H1" "BrandX" [ para ]; trade "H2" "BrandY" [ para ] ]
        }

    // paracetamol drank, oraal; carries sorbitol that the trade product does not
    let prodB =
        { baseProd with
            GPK = "1002"
            Generic = "paracetamol"
            Form = "drank"
            Routes = [| "oraal" |]
            Substances = [| para; sorbitol |]
            TradeProducts = [ trade "H3" "BrandZ" [ para ] ]
        }

    // amoxicilline poeder, iv — should never match a paracetamol/oraal filter
    let prodC =
        { baseProd with
            GPK = "2001"
            Generic = "amoxicilline"
            Form = "poeder"
            Routes = [| "iv" |]
            Substances = [| amox |]
            TradeProducts = [ trade "H9" "BrandQ" [ amox ] ]
        }

    let prods = [| prodA; prodB; prodC |]


    let tests =
        testList
            "Product.filter tests"
            [

                test "filter by required cmp name and route returns matching products" {
                    prods
                    |> Product.filter routeMapping "oraal" "paracetamol" "" "" [||] [||]
                    |> Array.map _.GPK
                    |> Array.sort
                    |> Expect.equal "should return both paracetamol oraal products" [| "1001"; "1002" |]
                }

                test "filter excludes products whose route does not match" {
                    prods
                    |> Product.filter routeMapping "iv" "paracetamol" "" "" [||] [||]
                    |> Expect.isEmpty "no paracetamol product has route iv"
                }

                test "filter excludes products whose cmp name does not match" {
                    prods
                    |> Product.filter routeMapping "iv" "amoxicilline" "" "" [||] [||]
                    |> Array.map _.GPK
                    |> Expect.equal "only the amoxicilline product matches" [| "2001" |]
                }

                test "form refines the selected set" {
                    prods
                    |> Product.filter routeMapping "oraal" "paracetamol" "tablet" "" [||] [||]
                    |> Array.map _.GPK
                    |> Expect.equal "only the tablet remains" [| "1001" |]
                }

                test "empty form does not refine the selected set" {
                    prods
                    |> Product.filter routeMapping "oraal" "paracetamol" "" "" [||] [||]
                    |> Array.length
                    |> Expect.equal "both forms still pass" 2
                }

                test "gpk list refines the selected set" {
                    prods
                    |> Product.filter routeMapping "oraal" "paracetamol" "" "" [| "1002" |] [||]
                    |> Array.map _.GPK
                    |> Expect.equal "only the listed gpk remains" [| "1002" |]
                }

                test "brand refines to products carrying that trade product" {
                    let result = prods |> Product.filter routeMapping "oraal" "paracetamol" "" "BrandX" [||] [||]

                    result
                    |> Array.map _.GPK
                    |> Expect.equal "only the product with a BrandX trade product remains" [| "1001" |]

                    result[0].TradeProducts
                    |> List.map _.HPK
                    |> Expect.equal "trade products narrowed to the BrandX trade product" [ "H1" ]
                }

                test "hpk list refines and narrows substances to the trade product" {
                    let result = prods |> Product.filter routeMapping "oraal" "paracetamol" "" "" [||] [| "H3" |]

                    result
                    |> Array.map _.GPK
                    |> Expect.equal "only the product carrying HPK H3 remains" [| "1002" |]

                    result[0].TradeProducts
                    |> List.map _.HPK
                    |> Expect.equal "trade products narrowed to H3" [ "H3" ]

                    result[0].Substances
                    |> Array.map _.Name
                    |> Expect.equal "substances narrowed to those carried by H3" [| "paracetamol" |]
                }

                test "without brand or hpk the substances are not narrowed" {
                    let result =
                        prods
                        |> Product.filter routeMapping "oraal" "paracetamol" "" "" [||] [||]
                        |> Array.find (fun p -> p.GPK = "1002")

                    result.Substances
                    |> Array.map _.Name
                    |> Expect.equal "all substances of the product kept" [| "paracetamol"; "sorbitol" |]
                }
            ]


module ProductIdTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib


    let tests =
        testList
            "ProductId.parseCodes"
            [
                test "splits a cell on semicolons and trims the codes" {
                    " 12345 ;67890 "
                    |> ProductId.parseCodes
                    |> Expect.equal "the two codes" [| "12345"; "67890" |]
                }

                test "leaves out empty codes and keeps each code once" {
                    "12345;; 12345;67890;"
                    |> ProductId.parseCodes
                    |> Expect.equal "each code once" [| "12345"; "67890" |]
                }

                test "an empty cell gives no codes" { "" |> ProductId.parseCodes |> Expect.isEmpty "no codes" }
            ]


module HashIdTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib


    let tests =
        testList
            "HashId"
            [
                test "ofFields gives 12 lowercase hexadecimal characters" {
                    [ "morfine"; "INTRAVENEUS" ]
                    |> HashId.ofFields
                    |> HashId.toString
                    |> HashId.isHash
                    |> Expect.isTrue "a hash"
                }

                test "create keeps a hash" {
                    "0687555379e8"
                    |> HashId.create
                    |> HashId.toString
                    |> Expect.equal "the hash" "0687555379e8"
                }

                test "create removes white space and a leading apostrophe and makes the hash lower case" {
                    " '0687555379E8 "
                    |> HashId.create
                    |> HashId.toString
                    |> Expect.equal "the hash" "0687555379e8"
                }

                testList
                    "create gives the empty HashId for a text that is not a hash"
                    [
                        for s in [ ""; "   "; "'"; "6.88E+16"; "0687555379e"; "0687555379e81"; "abcdefghijkl" ] do
                            test $"'%s{s}'" { s |> HashId.create |> Expect.equal "empty" HashId.empty }
                    ]

                test "create gives the empty HashId for null" {
                    null |> HashId.create |> Expect.equal "empty" HashId.empty
                }

                test "create of the text of a hash gives the same HashId" {
                    let id = [ "morfine" ] |> HashId.ofFields
                    id |> HashId.toString |> HashId.create |> Expect.equal "the same id" id
                }
            ]


module MessageContentTests =


    open Expecto
    open Expecto.Flip
    open Informedica.Logging.Lib
    open Informedica.GenForm.Lib


    let tests =
        testList
            "MessageContent"
            [
                test "toText gives the header, the subject fields and the detail" {
                    MessageContent.create MessageKind.NoDivisible [ "paracetamol"; "tablet" ] "GPK 12345"
                    |> MessageContent.toText
                    |> Expect.equal "the text" "Products without Divisible: paracetamol, tablet: GPK 12345"
                }

                test "toText leaves out an empty detail" {
                    MessageContent.create MessageKind.NoDivisible [ "paracetamol"; "tablet" ] ""
                    |> MessageContent.toText
                    |> Expect.equal "the text" "Products without Divisible: paracetamol, tablet"
                }

                test "toText leaves out empty subject fields" {
                    MessageContent.create MessageKind.NoDivisible [ "paracetamol"; ""; " "; "tablet" ] "GPK 12345"
                    |> MessageContent.toText
                    |> Expect.equal "the text" "Products without Divisible: paracetamol, tablet: GPK 12345"
                }

                test "toText leaves out an empty subject" {
                    MessageContent.create MessageKind.LoadFailed [] "no sheet"
                    |> MessageContent.toText
                    |> Expect.equal "the text" "Loads that failed: no sheet"
                }

                test "toText gives only the header without a subject and a detail" {
                    MessageContent.create MessageKind.LoadFailed [ "" ] " "
                    |> MessageContent.toText
                    |> Expect.equal "the text" "Loads that failed"
                }

                test "formatMessage does not write the level" {
                    MessageContent.create MessageKind.NoDoseType [ "aciclovir"; "ORAAL" ] ""
                    |> Warning
                    :> IMessage
                    |> FormLogging.formatMessage
                    |> Expect.equal "the text" "Dose rules without a dose type: aciclovir, ORAAL"
                }

                test "formatMessage writes the exception of an error after the text" {
                    (MessageContent.create MessageKind.LoadFailed [ "getData" ] "", Some(exn "boom"))
                    |> ErrorMsg
                    :> IMessage
                    |> FormLogging.formatMessage
                    |> Expect.equal "the text and the exception" "Loads that failed: getData\nException: boom"
                }
            ]


module MessageGroupTests =


    open Expecto
    open Expecto.Flip
    open Informedica.Logging.Lib
    open Informedica.GenForm.Lib


    let noDoseType generic =
        MessageContent.create MessageKind.NoDoseType [ generic; "ORAAL" ] ""


    let noDivisible gpk label form =
        MessageContent.create MessageKind.NoDivisible [ $"GPK %s{gpk}"; label; form ] ""


    let minAboveMax label detail =
        MessageContent.create MessageKind.MinimumAboveMaximum [ label ] detail


    let text msgs = msgs |> FormLogging.MessageGroup.messagesText


    /// The rows of a grouped text, the lines under a header.
    let rowsOf (text: string) =
        text.Split '\n' |> Array.toList |> List.filter _.StartsWith("    ")


    let tests =
        testList
            "MessageGroup"
            [
                test "writes the messages of a resource load grouped" {
                    [ Warning(noDoseType "cortison"); Warning(noDoseType "cortison") ]
                    |> FormLogging.LoadMessages
                    :> IMessage
                    |> FormLogging.formatMessage
                    |> Expect.equal "the group" "⚠ Dose rules without a dose type (2)\n    cortison   ORAAL   ×2"
                }

                testList
                    "MessageGroup.messagesText"
                    [
                        test "gives an empty text for no messages" { [] |> text |> Expect.equal "empty" "" }

                        test "groups by kind in the order the kinds first occur" {
                            [
                                Warning(noDoseType "cortison")
                                Warning(noDivisible "117145" "ACETYLSALICYLZUUR 80MG DISP" "dispergeerbare tablet")
                                Warning(noDoseType "aciclovir")
                            ]
                            |> text
                            |> fun s -> s.Split '\n' |> Array.filter _.StartsWith("⚠") |> Array.toList
                            |> Expect.equal
                                "two headers with the counts"
                                [ "⚠ Dose rules without a dose type (2)"; "⚠ Products without Divisible (1)" ]
                        }

                        test "starts the header of a group with the symbol of its level" {
                            [
                                Info(noDoseType "a")
                                ErrorMsg(MessageContent.create MessageKind.LoadFailed [ "getData" ] "boom", None)
                            ]
                            |> text
                            |> fun s -> s.Split '\n' |> Array.filter (_.StartsWith("    ") >> not) |> Array.toList
                            |> Expect.equal
                                "an information and an error header"
                                [ "ℹ Dose rules without a dose type (1)"; ""; "✖ Loads that failed (1)" ]
                        }

                        test "sorts the rows of a group" {
                            [ Warning(noDoseType "cortison"); Warning(noDoseType "aciclovir") ]
                            |> text
                            |> rowsOf
                            |> List.map _.Trim()
                            |> Expect.equal "aciclovir first" [ "aciclovir   ORAAL"; "cortison    ORAAL" ]
                        }

                        test "writes an exact repeat once with its count, and counts the repeats in the header" {
                            [
                                yield! List.replicate 9 (Warning(noDoseType "cortison"))
                                Warning(noDoseType "aciclovir")
                            ]
                            |> text
                            |> Expect.equal
                                "the repeat with its count"
                                ("⚠ Dose rules without a dose type (10)\n"
                                 + "    aciclovir   ORAAL\n"
                                 + "    cortison    ORAAL   ×9")
                        }

                        test "does not merge messages with another detail" {
                            [ Warning(minAboveMax "a" "age"); Warning(minAboveMax "a" "weight") ]
                            |> text
                            |> rowsOf
                            |> List.length
                            |> Expect.equal "two rows" 2
                        }

                        test "aligns the details when the subjects differ in the number of fields" {
                            [
                                Warning(MessageContent.create MessageKind.DoseRuleLeftOut [ "a"; "ORAAL" ] "x")
                                Warning(MessageContent.create MessageKind.DoseRuleLeftOut [ "bbb" ] "y")
                            ]
                            |> text
                            |> rowsOf
                            |> Expect.equal "one detail column" [ "    a     ORAAL   x"; "    bbb           y" ]
                        }

                        test "sorts the rows without regard to case" {
                            [ Warning(noDoseType "NaCl 0,9%"); Warning(noDoseType "aciclovir") ]
                            |> text
                            |> rowsOf
                            |> List.map (fun r -> r.Trim().Split(' ')[0])
                            |> Expect.equal "aciclovir first" [ "aciclovir"; "NaCl" ]
                        }

                        test "shortens a long subject field to its start and its end" {
                            let long = String.replicate 30 "a" + String.replicate 30 "b"

                            [ Warning(noDoseType long) ]
                            |> text
                            |> rowsOf
                            |> List.exactlyOne
                            |> Expect.equal
                                "the start and the end"
                                ("    " + String.replicate 20 "a" + "…" + String.replicate 19 "b" + "   ORAAL")
                        }

                        test "keeps fields apart that differ only at the end" {
                            let start = String.replicate 50 "a"

                            [
                                Warning(noDoseType (start + " ba.1"))
                                Warning(noDoseType (start + " ba.4-5"))
                            ]
                            |> text
                            |> rowsOf
                            |> List.distinct
                            |> List.length
                            |> Expect.equal "two different rows" 2
                        }

                        test "keeps fields in full that differ only in the middle" {
                            let a = String.replicate 25 "a" + " ZONDER " + String.replicate 25 "b"
                            let b = String.replicate 25 "a" + " MET " + String.replicate 25 "b"

                            [ Warning(noDoseType a); Warning(noDoseType b) ]
                            |> text
                            |> rowsOf
                            |> List.forall (fun row -> row.Contains "ZONDER" || row.Contains "MET")
                            |> Expect.isTrue "both rows show the part that differs"
                        }

                        test "keeps a short detail on its row, however long the row" {
                            let long = String.replicate 40 "x"

                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.DoseRuleLeftOut
                                        [ long; long; long ]
                                        "MinTime, MaxTime"
                                )
                            ]
                            |> text
                            |> rowsOf
                            |> List.exactlyOne
                            |> Expect.stringEnds "the detail on the row" "   MinTime, MaxTime"
                        }

                        test "writes every detail of a group under its row when one detail is too long" {
                            [
                                Warning(minAboveMax "a" "age")
                                Warning(minAboveMax "b" (String.replicate 120 "d"))
                            ]
                            |> text
                            |> fun s -> s.Split '\n' |> Array.toList |> List.tail
                            |> Expect.equal
                                "the details under the rows"
                                [ "    a"; "        age"; "    b"; "        " + String.replicate 120 "d" ]
                        }

                        test "writes the count before the detail, so that the details form one column" {
                            [
                                Warning(minAboveMax "a" "age")
                                Warning(minAboveMax "a" "age")
                                Warning(minAboveMax "b" "weight")
                            ]
                            |> text
                            |> rowsOf
                            |> Expect.equal "one detail column" [ "    a   ×2   age"; "    b        weight" ]
                        }

                        test "writes a detail that makes the row too long on the next line" {
                            let detail = String.replicate 110 "d"

                            [ Warning(minAboveMax "paracetamol" detail) ]
                            |> text
                            |> fun s -> s.Split '\n' |> Array.toList |> List.tail
                            |> Expect.equal "the detail under the row" [ "    paracetamol"; "        " + detail ]
                        }

                        test "writes the detail of a message without subject at the row indent" {
                            [ Warning(MessageContent.create MessageKind.EGFRBands [] "columns missing") ]
                            |> text
                            |> rowsOf
                            |> Expect.equal "the detail" [ "    columns missing" ]
                        }

                        test "writes the message of the exception of an error with a blank detail as its detail" {
                            [
                                ErrorMsg(
                                    MessageContent.create MessageKind.LoadFailed [ "getData" ] "",
                                    Some(exn "no sheet")
                                )
                            ]
                            |> text
                            |> Expect.equal "the reason on the row" "✖ Loads that failed (1)\n    getData   no sheet"
                        }

                        test "separates the groups by a blank line" {
                            [ Warning(noDoseType "a"); Warning(noDivisible "1" "b" "c") ]
                            |> text
                            |> Expect.stringContains "a blank line between" "ORAAL\n\n⚠"
                        }

                        testProperty "leaves out no message"
                        <| fun (picks: (bool * string * string) list) ->
                            let msgs =
                                picks
                                |> List.map (fun (isRule, subject, detail) ->
                                    let kind =
                                        if isRule then
                                            MessageKind.DoseRuleLeftOut
                                        else
                                            MessageKind.NoDivisible

                                    Warning(MessageContent.create kind [ subject |> string ] (detail |> string))
                                )

                            let groups = msgs |> FormLogging.MessageGroup.ofMessages

                            (groups |> List.sumBy _.Count) = msgs.Length
                            && (groups |> List.sumBy (_.Rows >> List.sumBy snd)) = msgs.Length
                    ]
            ]


module DoseRuleProductTests =


    open Expecto
    open Expecto.Flip
    open Informedica.Utils.Lib.BCL
    open Informedica.GenForm.Lib


    /// String non-empty (avoids depending on a BCL open in this module).
    let private ne s = s |> System.String.IsNullOrWhiteSpace |> not


    module PT = ProductFilterTests

    let private bp = PT.baseProd
    let private sCita = PT.subst "citalopram"
    let private sBup = PT.subst "bupropion"
    let private sAdr = PT.subst "adrenaline"
    let private sEth = PT.subst "ethanol"


    /// Route mapping covering the routes used by the fixtures.
    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "ORAAL"
                Short = "or"
            }
            {
                Long = "INTRAMUSCULAIR"
                Short = "im"
            }
        |]


    /// Minimal product set reproducing the real attachment behaviour:
    /// two citalopram forms, two bupropion brands (one shared, one Wellbutrin-only),
    /// three adrenaline injection products (two listed, one not).
    let prods: ProductComponent[] =
        [|
            { bp with
                GPK = "182729"
                Generic = "citalopram"
                Form = "tablet"
                Routes = [| "ORAAL" |]
                Substances = [| sCita |]
                TradeProducts = [ PT.trade "2905779" "" [ sCita ] ]
            }
            { bp with
                GPK = "106496"
                Generic = "citalopram"
                Form = "druppels voor oraal gebruik"
                Routes = [| "ORAAL" |]
                Substances = [| sEth; sCita |]
                TradeProducts = [ PT.trade "1165933" "CIPRAMIL" [ sCita ] ]
            }
            { bp with
                GPK = "109347"
                Generic = "bupropion"
                Form = "tablet met gereguleerde afgifte"
                Routes = [| "ORAAL" |]
                Substances = [| sBup |]
                TradeProducts =
                    [
                        PT.trade "1181572" "ZYBAN" [ sBup ]
                        PT.trade "1848437" "WELLBUTRIN" [ sBup ]
                    ]
            }
            { bp with
                GPK = "126969"
                Generic = "bupropion"
                Form = "tablet met gereguleerde afgifte"
                Routes = [| "ORAAL" |]
                Substances = [| sBup |]
                TradeProducts = [ PT.trade "1848445" "WELLBUTRIN" [ sBup ] ]
            }
            { bp with
                GPK = "170925"
                Generic = "adrenaline"
                Form = "injectievloeistof"
                Routes = [| "INTRAMUSCULAIR"; "INTRAVENEUS" |]
                Substances = [| sAdr |]
                TradeProducts = [ PT.trade "786993" "EPIPEN" [ sAdr ] ]
            }
            { bp with
                GPK = "170933"
                Generic = "adrenaline"
                Form = "injectievloeistof"
                Routes = [| "INTRAMUSCULAIR" |]
                Substances = [| sAdr |]
                TradeProducts = [ PT.trade "787000" "EPIPEN JUNIOR" [ sAdr ] ]
            }
            { bp with
                GPK = "170976"
                Generic = "adrenaline"
                Form = "injectievloeistof"
                Routes = [| "INTRAMUSCULAIR"; "INTRAVENEUS" |]
                Substances = [| sAdr |]
                TradeProducts = [ PT.trade "2590654" "" [ sAdr ] ]
            }
        |]


    // Neutral DoseRuleData defaults; mkData overrides only the narrowing fields.
    let private emptyGen: GenericData =
        {
            Name = ""
            Form = ""
            Brand = ""
            GPKs = [||]
            HPKs = [||]
        }

    let emptyDL: DoseLimitData =
        {
            CmpBased = false
            Component = ""
            Substance = ""
            DoseUnit = ""
            MinQty = None
            MaxQty = None
            MinQtyAdj = None
            MaxQtyAdj = None
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
            MinRate = None
            MaxRate = None
            MinRateAdj = None
            MaxRateAdj = None
        }

    let private emptySched: ScheduleData =
        {
            // Once is always valid under validateData, so each fixture
            // survives fromData's validation without schedule plumbing.
            DoseType = "once"
            DoseText = ""
            Freqs = [||]
            AdjustUnit = ""
            FreqUnit = ""
            RateUnit = ""
            MinTime = None
            MaxTime = None
            TimeUnit = ""
            MinInt = None
            MaxInt = None
            IntUnit = ""
            MinDur = None
            MaxDur = None
            DurUnit = ""
            DoseLimitData = emptyDL
        }

    let emptyPat: PatientCategoryData =
        {
            Location = ""
            Dep = ""
            IsAdult = false
            Gender = AnyGender
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinBSA = None
            MaxBSA = None
            MinGestAge = None
            MaxGestAge = None
            MinPMAge = None
            MaxPMAge = None
        }

    let private baseData: DoseRuleData =
        {
            Id = HashId.empty
            RowId = HashId.empty
            RowNo = 0
            RuleId = HashId.empty
            GrpId = HashId.empty
            GrpNo = 0
            Source = "FTK"
            SourceText = ""
            Generic = emptyGen
            Indication = "test"
            Route = ""
            PatientText = ""
            Patient = emptyPat
            ScheduleText = ""
            ScheduleData = emptySched
            Validated = None
            FreqCheck = None
            DoseCheck = None
        }


    /// Build a DoseRuleData row with the given generic, route and narrowing.
    /// Component is set to the generic so products match by component name.
    /// A component dose value is set so the built rule carries a real limit and
    /// is not dropped by DoseRule.removeEmptyLimits (these fixtures exercise
    /// product attachment, not limits).
    let mkData gen rte form brand gpks hpks : DoseRuleData =
        { baseData with
            Route = rte
            Generic =
                { emptyGen with
                    Name = gen
                    Form = form
                    Brand = brand
                    GPKs = gpks
                    HPKs = hpks
                }
            ScheduleData =
                { emptySched with
                    DoseLimitData =
                        { emptyDL with
                            Component = gen
                            DoseUnit = "mg"
                            MaxQty = Some(BigRational.FromInt 100)
                        }
                }
        }


    /// Build the DoseRules for the given raw rows (empty FormRoutes is safe:
    /// addFormLimits only sets FormLimit, product attachment is unaffected).
    let buildRules (data: DoseRuleData[]) = DoseRuleLoader.fromData routeMapping [||] prods [||] data |> fst


    /// Sorted, distinct GPKs attached to a set of DoseRules.
    let attachedGpks (rules: DoseRule[]) =
        rules
        |> Array.collect (fun r -> r.ComponentLimits |> Array.collect _.Products)
        |> Array.map _.GPK
        |> Array.filter ne
        |> Array.distinct
        |> Array.sort


    let builtGpks data = data |> buildRules |> attachedGpks


    /// Apply the production single-narrowing normaliser (as parseDoseRuleData does).
    let normalize (d: DoseRuleData) =
        { d with Generic = d.Generic |> DoseRuleData.withSingleNarrowing }


    let formRow = mkData "citalopram" "ORAAL" "tablet" "" [||] [||]
    let brandRow = mkData "bupropion" "ORAAL" "" "Zyban" [||] [||]

    let gpksRow = mkData "adrenaline" "INTRAMUSCULAIR" "" "" [| "170925"; "170933" |] [||]
    // Same gpks narrowing, plus a Form that would (if applied) exclude every
    // adrenaline injection product — proves Form is dropped when GPKs win.
    let gpksFormRow = mkData "adrenaline" "INTRAMUSCULAIR" "tablet" "" [| "170925"; "170933" |] [||]


    /// Build a (component, substance) row with an optional MaxQty dose value,
    /// with RowId/RuleId/GrpId hashed (as the build pipeline does before dedup).
    let mkRow cmp subst (maxQty: int option) =
        { baseData with
            Route = "ORAAL"
            Generic = { emptyGen with Name = cmp }
            ScheduleData =
                { emptySched with
                    DoseLimitData =
                        { emptyDL with
                            Component = cmp
                            Substance = subst
                            DoseUnit = "mg"
                            MaxQty = maxQty |> Option.map BigRational.FromInt
                        }
                }
        }
        |> DoseRuleData.setDataHashIds


    let tests =
        testList
            "DoseRule.fromData product attachment"
            [

                test "form narrowing attaches only the matching-form product" {
                    builtGpks [| formRow |]
                    |> Expect.equal "only the tablet GPK attaches (drank/druppels excluded)" [| "182729" |]
                }

                test "brand narrowing attaches only the branded product" {
                    let rules = buildRules [| brandRow |]

                    rules
                    |> attachedGpks
                    |> Expect.equal "only the Zyban-carrying GPK attaches" [| "109347" |]

                    rules
                    |> Array.collect (fun r -> r.ComponentLimits |> Array.collect _.Products)
                    |> Array.collect (_.TradeProducts >> List.toArray)
                    |> Array.map _.Brand
                    |> Array.distinct
                    |> Array.sort
                    |> Expect.equal "trade products narrowed to the Zyban brand" [| "ZYBAN" |]
                }

                test "gpks narrowing attaches exactly the listed gpks" {
                    builtGpks [| gpksRow |]
                    |> Expect.equal "the two listed GPKs attach (170976 excluded)" [| "170925"; "170933" |]
                }

                test "precedence: GPKs win over Form (Form is ignored)" {
                    let normalized = builtGpks [| normalize gpksFormRow |]

                    normalized
                    |> Expect.equal "normalised row attaches the GPK-narrowed products" [| "170925"; "170933" |]

                    // Without normalisation the conflicting Form would exclude all
                    // injection products: this contrast proves Form was dropped.
                    let raw = builtGpks [| gpksFormRow |]

                    raw |> Expect.isEmpty "raw (unnormalised) gpks+form row attaches nothing"

                    normalized |> Expect.notEqual "normalisation changes the outcome" raw
                }

                test "each narrowed row yields exactly one DoseRule with products" {
                    for row in [| formRow; brandRow; gpksRow |] do
                        let rules = buildRules [| row |]

                        rules |> Array.length |> Expect.equal "one DoseRule built" 1

                        rules[0].ComponentLimits
                        |> Array.collect _.Products
                        |> Array.isEmpty
                        |> Expect.isFalse "the DoseRule carries attached products"
                }

                // Regression (GenFORM v2): a component-based combination
                // dose rule must keep its combination generic label, not be
                // collapsed onto its single marker substance. Otherwise the
                // combination (e.g. amoxicilline/clavulaanzuur) is filed under the
                // marker generic (amoxicilline) and becomes un-prescribable.
                test "combination generic label is preserved (not collapsed to marker substance)" {
                    let comboRow =
                        { baseData with
                            Route = "ORAAL"
                            Generic = { emptyGen with Name = "amoxicilline/clavulaanzuur" }
                            ScheduleData =
                                { emptySched with
                                    DoseLimitData =
                                        { emptyDL with
                                            Component = "amoxicilline/clavulaanzuur"
                                            Substance = "amoxicilline"
                                            DoseUnit = "mg"
                                            MaxQty = Some(BigRational.FromInt 500)
                                        }
                                }
                        }

                    let rules = buildRules [| comboRow |]

                    rules |> Array.length |> Expect.equal "one DoseRule built" 1

                    rules[0].Generic
                    |> Generic.toString
                    |> Expect.equal "label stays the combination, not the marker substance" "amoxicilline/clavulaanzuur"
                }

                // Regression (GenFORM v2): the substance rows of one
                // component must collapse into a single DoseRule with one
                // component carrying every substance limit. Rows are grouped by
                // semantic identity (hashId), never by DataId/GrpNo,
                // which are source-row bookkeeping that may be unset or differ
                // between substance rows. Otherwise amoxicilline/clavulaanzuur
                // splits into separate single-substance rules.
                test "combination substances collapse into one component (not split by DataId/GrpNo)" {
                    let mk subst grpNo dataId =
                        { baseData with
                            RuleId = HashId.ofFields [ dataId ]
                            GrpNo = grpNo
                            Route = "ORAAL"
                            Generic = { emptyGen with Name = "amoxicilline/clavulaanzuur" }
                            ScheduleData =
                                { emptySched with
                                    DoseLimitData =
                                        { emptyDL with
                                            Component = "amoxicilline/clavulaanzuur"
                                            Substance = subst
                                            DoseUnit = "mg"
                                            MaxQty = Some(BigRational.FromInt 250)
                                        }
                                }
                        }

                    // distinct DataId + GrpNo per substance row, as the source data may carry
                    let rules = buildRules [| mk "amoxicilline" 1 "A"; mk "clavulaanzuur" 2 "B" |]

                    rules
                    |> Array.length
                    |> Expect.equal "substance rows collapse into one DoseRule" 1

                    rules[0].ComponentLimits
                    |> Array.length
                    |> Expect.equal "one component, not split per substance" 1

                    rules[0].ComponentLimits[0].SubstanceLimits
                    |> Array.map (_.DoseLimitTarget >> LimitTarget.toString)
                    |> Array.sort
                    |> Expect.equal "both substances live in the one component" [| "amoxicilline"; "clavulaanzuur" |]
                }

                testList
                    "Id and DataId"
                    [
                        let rowOf subst maxQty =
                            { baseData with
                                Route = "ORAAL"
                                Generic = { emptyGen with Name = "amoxicilline/clavulaanzuur" }
                                ScheduleData =
                                    { emptySched with
                                        DoseLimitData =
                                            { emptyDL with
                                                Component = "amoxicilline/clavulaanzuur"
                                                Substance = subst
                                                DoseUnit = "mg"
                                                MaxQty = Some maxQty
                                            }
                                    }
                            }

                        let row = rowOf "amoxicilline" 250N

                        // the ids of the rows as the data has them
                        let dataIdOf (rows: DoseRuleData[]) =
                            let rows = rows |> Array.map DoseRuleData.setDataHashIds |> Array.toList

                            rows
                            |> List.map (fun r -> r.RowId, r.Id)
                            |> RuleDataId.create rows.Head.RuleId (Some rows.Head.GrpId)

                        test "a dose rule of one row has the ids of the row" {
                            buildRules [| row |]
                            |> Array.map _.DataId
                            |> Expect.equal "the ids of the row" [| [| row |] |> dataIdOf |]
                        }

                        test "a dose rule of two rows has the ids of each row in the order of the rows" {
                            let rows = [| rowOf "clavulaanzuur" 125N; row |]

                            buildRules rows
                            |> Array.map _.DataId
                            |> Expect.equal "the ids in the order of the rows" [| rows |> dataIdOf |]
                        }

                        test "a row that is left out for a row with the same RowId is not in the DataId" {
                            buildRules [| row; rowOf "amoxicilline" 500N |]
                            |> Array.map _.DataId
                            |> Expect.equal "only the ids of the first row" [| [| row |] |> dataIdOf |]
                        }

                        test "a change of a dose limit changes the FullIds and keeps the other ids" {
                            let dataId maxQty =
                                buildRules [| rowOf "amoxicilline" maxQty |]
                                |> Array.map _.DataId
                                |> Array.exactlyOne

                            let id1 = dataId 250N
                            let id2 = dataId 500N

                            { id2 with FullIds = [] }
                            |> Expect.equal "the same RuleId, GroupId and RowIds" { id1 with FullIds = [] }

                            id2.FullIds |> Expect.notEqual "other FullIds" id1.FullIds
                        }

                        test "a row with a value its dose type does not use keeps the ids of the row of the data" {
                            let given =
                                { row with
                                    ScheduleData =
                                        { row.ScheduleData with
                                            DoseType = "once"
                                            Freqs = [| 2N |]
                                            FreqUnit = "dag"
                                        }
                                }

                            // The load removes the frequencies, which a once dose does not use.
                            given
                            |> DoseRuleData.ignoreValuesNotForDoseType
                            |> snd
                            |> Option.isSome
                            |> Expect.isTrue "the row has a value that is ignored"

                            buildRules [| given |]
                            |> Array.map _.DataId
                            |> Expect.equal "the ids of the row as given" [| [| given |] |> dataIdOf |]
                        }

                        test "a dose rule has the GrpId of its rows as its GroupId" {
                            buildRules [| row |]
                            |> Array.map _.DataId.GroupId
                            |> Expect.equal "the GrpId" [| Some (row |> DoseRuleData.setDataHashIds).GrpId |]
                        }

                        test "the dose rules of one data rule have the same DataId and each an Id of its own" {
                            // no form: one dose rule for the tablet and one for the drops
                            let rules = buildRules [| mkData "citalopram" "ORAAL" "" "" [||] [||] |]

                            rules.Length > 1 |> Expect.isTrue "more than one dose rule"

                            rules |> Array.distinctBy _.DataId |> Expect.hasLength "one DataId" 1

                            rules
                            |> Array.distinctBy _.Id
                            |> Expect.hasLength "each dose rule has an Id of its own" rules.Length
                        }

                        test "the Id of a dose rule is a hash" {
                            buildRules [| row |]
                            |> Array.map (_.Id >> HashId.toString >> HashId.isHash)
                            |> Expect.equal "a hash" [| true |]
                        }
                    ]

                testList
                    "Id, GrpNo and RowNo of a row"
                    [
                        let row doseType subst maxQty =
                            { baseData with
                                Route = "ORAAL"
                                Generic = { emptyGen with Name = "amoxicilline/clavulaanzuur" }
                                ScheduleData =
                                    { emptySched with
                                        DoseType = doseType
                                        DoseLimitData =
                                            { emptyDL with
                                                Component = "amoxicilline/clavulaanzuur"
                                                Substance = subst
                                                DoseUnit = "mg"
                                                MaxQty = Some maxQty
                                            }
                                    }
                            }

                        let withIds = DoseRuleData.setDataHashIds

                        test "setDataHashIds sets an Id that is a hash" {
                            (row "discontinuous" "amoxicilline" 250N |> withIds).Id
                            |> HashId.toString
                            |> HashId.isHash
                            |> Expect.isTrue "a hash"
                        }

                        test "a changed dose limit gives another Id and the same other ids" {
                            let r1 = row "discontinuous" "amoxicilline" 250N |> withIds
                            let r2 = row "discontinuous" "amoxicilline" 500N |> withIds

                            r2.Id |> Expect.notEqual "another Id" r1.Id

                            (r2.RowId, r2.RuleId, r2.GrpId)
                            |> Expect.equal "the same RowId, RuleId and GrpId" (r1.RowId, r1.RuleId, r1.GrpId)
                        }

                        test "a changed schedule field gives another Id and the same other ids" {
                            let r1 = row "discontinuous" "amoxicilline" 250N
                            let r2 =
                                { r1 with
                                    ScheduleData =
                                        { r1.ScheduleData with
                                            Freqs = [| 3N |]
                                            FreqUnit = "dag"
                                        }
                                }

                            let r1, r2 = r1 |> withIds, r2 |> withIds

                            r2.Id |> Expect.notEqual "another Id" r1.Id

                            (r2.RowId, r2.RuleId, r2.GrpId)
                            |> Expect.equal "the same RowId, RuleId and GrpId" (r1.RowId, r1.RuleId, r1.GrpId)
                        }

                        test "the same row gives the same Id" {
                            (row "discontinuous" "amoxicilline" 250N |> withIds).Id
                            |> Expect.equal "the same Id" (row "discontinuous" "amoxicilline" 250N |> withIds).Id
                        }

                        test "setNumbers numbers the rules of a group and the rows of each rule from 0" {
                            [|
                                row "discontinuous" "amoxicilline" 250N
                                row "once" "amoxicilline" 250N
                                row "discontinuous" "clavulaanzuur" 125N
                                row "once" "clavulaanzuur" 125N
                            |]
                            |> Array.map withIds
                            |> DoseRuleData.setNumbers
                            |> Array.map (fun r ->
                                r.ScheduleData.DoseType, r.ScheduleData.DoseLimitData.Substance, r.GrpNo, r.RowNo
                            )
                            |> Expect.equal
                                "the rule by its first row, the rows in their order"
                                [|
                                    "discontinuous", "amoxicilline", 0, 0
                                    "once", "amoxicilline", 1, 0
                                    "discontinuous", "clavulaanzuur", 0, 1
                                    "once", "clavulaanzuur", 1, 1
                                |]
                        }

                        test "setNumbers numbers the rules of each group from 0" {
                            let other (r: DoseRuleData) = { r with Indication = "another indication" }

                            [|
                                row "discontinuous" "amoxicilline" 250N
                                row "discontinuous" "amoxicilline" 250N |> other
                                row "once" "amoxicilline" 250N |> other
                                row "once" "amoxicilline" 250N
                            |]
                            |> Array.map withIds
                            |> DoseRuleData.setNumbers
                            |> Array.map (fun r -> r.Indication, r.ScheduleData.DoseType, r.GrpNo)
                            |> Expect.equal
                                "each group numbered on its own, in the order of the rows"
                                [|
                                    "test", "discontinuous", 0
                                    "another indication", "discontinuous", 0
                                    "another indication", "once", 1
                                    "test", "once", 1
                                |]
                        }

                        test "setNumbers replaces the numbers a row has" {
                            [|
                                { row "discontinuous" "amoxicilline" 250N with
                                    GrpNo = 7
                                    RowNo = 7
                                }
                            |]
                            |> Array.map withIds
                            |> DoseRuleData.setNumbers
                            |> Array.map (fun r -> r.GrpNo, r.RowNo)
                            |> Expect.equal "numbered from 0" [| 0, 0 |]
                        }

                        test "setNumbers of no rows gives no rows" {
                            [||] |> DoseRuleData.setNumbers |> Expect.isEmpty "no rows"
                        }

                        test "the dose rules of a group have the GrpNo of their rule" {
                            // two rules of one group: the same dose type with another dose text
                            let withText text (r: DoseRuleData) =
                                { r with ScheduleData = { r.ScheduleData with DoseText = text } }

                            buildRules
                                [|
                                    row "once" "amoxicilline" 250N |> withText "first"
                                    row "once" "amoxicilline" 250N |> withText "second"
                                |]
                            |> Array.map _.GrpNo
                            |> Array.distinct
                            |> Array.sort
                            |> Expect.equal "the two rules numbered 0 and 1" [| 0; 1 |]
                        }

                        test "a row written as TSV has its Id and its RowNo" {
                            let rows =
                                [|
                                    row "discontinuous" "amoxicilline" 250N
                                    row "discontinuous" "clavulaanzuur" 125N
                                |]
                                |> Array.map withIds
                                |> DoseRuleData.setNumbers

                            match rows |> DoseRuleData.dataToCsv |> List.map (String.splitAt '\t') with
                            | header :: lines ->
                                let column name = header |> Array.findIndex ((=) name)

                                lines
                                |> List.map (fun cells -> cells[column "Id"], cells[column "RowNo"])
                                |> Expect.equal
                                    "the Id and the RowNo of each row"
                                    (rows
                                     |> Array.toList
                                     |> List.map (fun r -> r.Id |> HashId.toString, string r.RowNo))
                            | [] -> failtest "no header line"
                        }

                        test "the header line has Loc between ScheduleText and Dep" {
                            let columns = DoseRuleData.headers |> List.head |> String.splitAt '\t'
                            let loc = columns |> Array.findIndex ((=) "Loc")

                            (columns[loc - 1], columns[loc + 1])
                            |> Expect.equal "the columns beside Loc" ("ScheduleText", "Dep")
                        }

                        test "a row with a location written as TSV and parsed again has its location and its ids" {
                            let atLocation (r: DoseRuleData) = { r with Patient = { r.Patient with Location = "UMCU" } }

                            let ids (r: DoseRuleData) = r.Patient.Location, r.Id, r.RowId, r.RuleId, r.GrpId

                            let rows =
                                [|
                                    row "discontinuous" "amoxicilline" 250N
                                    row "discontinuous" "clavulaanzuur" 125N
                                |]
                                |> Array.map (atLocation >> withIds)
                                |> DoseRuleData.setNumbers

                            rows
                            |> DoseRuleData.dataToCsv
                            |> List.map (String.splitAt '\t')
                            |> List.toArray
                            |> DoseRuleData.parseDoseRuleData
                            // The ids are calculated again from the parsed fields, as a load does.
                            |> Result.map (Array.map (withIds >> ids))
                            |> Expect.equal "the location and the ids of each row" (rows |> Array.map ids |> Ok)
                        }
                    ]

                // --- unit tests for the fromData build helpers ---

                test "dataGroupKey groups by selection key" {
                    let r1 = mkData "citalopram" "ORAAL" "tablet" "" [||] [||]
                    let r3 = mkData "citalopram" "INTRAMUSCULAIR" "tablet" "" [||] [||]

                    [| r1; r1; r3 |]
                    |> Array.groupBy DoseRuleData.dataGroupKey
                    |> Array.length
                    |> Expect.equal "same key merges, different route splits" 2
                }

                test "candidateProducts keeps only products matching a group component" {
                    DoseRuleLoader.candidateProducts prods [| mkData "citalopram" "ORAAL" "" "" [||] [||] |]
                    |> Array.map _.Generic
                    |> Array.distinct
                    |> Array.sort
                    |> Expect.equal "only citalopram products" [| "citalopram" |]
                }

                // An unnarrowed row expands to one DoseRule per pharmaceutical
                // form, each carrying that form's product (the form fan-out that
                // the old expandRowByFormAndUnitGroup tested, now driven through
                // the public fromData build).
                test "unnarrowed row expands to one DoseRule per pharmaceutical form" {
                    buildRules [| mkData "citalopram" "ORAAL" "" "" [||] [||] |]
                    |> Array.map (fun r ->
                        r.ComponentLimits |> Array.collect _.Products |> Array.map _.GPK |> Array.sort
                    )
                    |> Array.sortBy (Array.tryHead >> Option.defaultValue "")
                    |> Expect.equal
                        "one DoseRule per form, each with that form's product"
                        [| [| "106496" |]; [| "182729" |] |]
                }

                // A narrowing that matches no product still yields a DoseRule, but
                // built on a placeholder product carrying no real GPK. (The new
                // pipeline does not emit a no-products warning; that diagnostic is
                // a deferred follow-up.)
                test "no matching products yields a placeholder DoseRule (no real product attached)" {
                    let rules = buildRules [| mkData "citalopram" "ORAAL" "" "" [| "999999" |] [||] |]

                    rules |> Array.length |> Expect.equal "one placeholder DoseRule built" 1

                    rules
                    |> Array.collect (fun r -> r.ComponentLimits |> Array.collect _.Products)
                    |> Array.map _.GPK
                    |> Array.filter ne
                    |> Expect.isEmpty "placeholder carries no real GPK"
                }

                // --- RowId dedup (DoseRule.dedupRowsByRowId) ---

                test "identical duplicate (same comp+subst+values) collapses to one row, no warning" {
                    let rows =
                        [|
                            mkRow "amoxicilline" "amoxicilline" (Some 500)
                            mkRow "amoxicilline" "amoxicilline" (Some 500)
                        |]

                    let deduped, warns = rows |> DoseRuleData.dedupRowsByRowId

                    deduped |> Array.length |> Expect.equal "collapses to one row" 1
                    warns |> Expect.isEmpty "no warning for identical duplicate"
                }

                test "duplicate with differing dose values collapses to one row and warns" {
                    let rows =
                        [|
                            mkRow "amoxicilline" "amoxicilline" (Some 500)
                            mkRow "amoxicilline" "amoxicilline" (Some 750)
                        |]

                    let deduped, warns = rows |> DoseRuleData.dedupRowsByRowId

                    deduped |> Array.length |> Expect.equal "collapses to one row" 1

                    deduped[0].ScheduleData.DoseLimitData.MaxQty
                    |> Expect.equal "keeps the first occurrence (MaxQty 500)" (Some(BigRational.FromInt 500))

                    warns |> List.length |> Expect.equal "exactly one conflict warning" 1
                }

                test "keep-first is by input order: reversing the rows keeps the other value" {
                    // Pins the (intentional) order-dependence of dedupRowsByRowId:
                    // the survivor is the first row by position, NOT e.g. the
                    // smallest/strictest value. Reversing the input flips which
                    // dose-limit value is retained, and still emits one warning.
                    let rows =
                        [|
                            mkRow "amoxicilline" "amoxicilline" (Some 750)
                            mkRow "amoxicilline" "amoxicilline" (Some 500)
                        |]

                    let deduped, warns = rows |> DoseRuleData.dedupRowsByRowId

                    deduped |> Array.length |> Expect.equal "collapses to one row" 1

                    deduped[0].ScheduleData.DoseLimitData.MaxQty
                    |> Expect.equal
                        "keeps the first occurrence (MaxQty 750), not the smaller value"
                        (Some(BigRational.FromInt 750))

                    warns |> List.length |> Expect.equal "exactly one conflict warning" 1
                }

                test "distinct substances in the same component are kept as separate rows" {
                    let rows =
                        [|
                            mkRow "co-amoxiclav" "amoxicilline" (Some 500)
                            mkRow "co-amoxiclav" "clavulaanzuur" (Some 125)
                        |]

                    let deduped, warns = rows |> DoseRuleData.dedupRowsByRowId

                    deduped |> Array.length |> Expect.equal "both substances kept" 2
                    warns |> Expect.isEmpty "no warning for distinct substances"
                }

                test "RowId is equal for same (component, substance) and differs across substances" {
                    let a = mkRow "co-amoxiclav" "amoxicilline" (Some 500)
                    let b = mkRow "co-amoxiclav" "amoxicilline" (Some 750)
                    let c = mkRow "co-amoxiclav" "clavulaanzuur" (Some 125)

                    a.RowId |> Expect.equal "same (comp,subst) => equal RowId" b.RowId

                    (a.RowId = c.RowId) |> Expect.isFalse "different substance => differing RowId"
                }

                // --- empty-dose-rule removal (DoseRule.removeEmptyLimits) ---
                // A row that PASSES validateData (Once needs no schedule plumbing)
                // but carries NO dose values yields a dose rule whose only limit is
                // empty — no dosing meaning. fromData must drop it.

                test "fromData drops a dose rule whose only limit is empty" {
                    buildRules [| mkRow "citalopram" "citalopram" None |]
                    |> Expect.isEmpty "an all-empty-limit row produces no dose rule"
                }

                test "fromData keeps a dose rule that carries a real limit" {
                    let rules = buildRules [| mkRow "citalopram" "citalopram" (Some 100) |]

                    rules
                    |> Array.isEmpty
                    |> Expect.isFalse "the row with a dose value yields a rule"

                    rules
                    |> Array.forall (fun dr ->
                        dr.ComponentLimits
                        |> Array.exists (fun cl -> cl.SubstanceLimits |> Array.exists (DoseLimit.hasNoLimits >> not))
                    )
                    |> Expect.isTrue "every surviving rule carries a non-empty substance limit"
                }
            ]


module DoseRuleToDataTests =


    open Expecto
    open Expecto.Flip
    open Informedica.Utils.Lib.BCL
    open Informedica.GenForm.Lib


    module DP = DoseRuleProductTests


    /// A component-only row with no dose limit reverses to nothing (the forward
    /// path builds a ComponentLimit with Limit = None). The narrowing fixtures
    /// therefore carry a substance so a SubstanceLimit — and hence a reversed
    /// row — is produced.
    let private withSubst subst (d: DoseRuleData) : DoseRuleData =
        { d with DoseRuleData.ScheduleData.DoseLimitData.Substance = subst }


    /// Forward (fromData) then reverse (DoseRule.toData) the given raw rows.
    /// This is the structural half of the round-trip: it exercises that toData
    /// recovers the categorical identity and the form/brand/gpks narrowing.
    /// (The full quantitative round-trip is DoseRuleRoundtripTests, below.)
    let private roundTrip (data: DoseRuleData[]) = data |> DP.buildRules |> Array.collect DoseRule.toData


    /// <summary>
    /// Declares which spreadsheet columns each sheet parser reads, and fails when a
    /// parser stops agreeing with its declaration. These tests, not a document, are
    /// the specification of the sheet contract.
    /// </summary>
    /// <remarks>
    /// <c>Csv.getColumn</c> RAISES on a column that is not in the header row, and
    /// every sheet parser wraps its body in try/with -> Error. So two assertions
    /// fix a declared column set exactly:
    ///
    /// 1. parsing a sheet whose header row is EXACTLY the declared set succeeds
    ///    => the parser reads no column outside the declared set;
    /// 2. dropping any single declared column makes the parse fail
    ///    => the parser really reads every declared column.
    ///
    /// Columns that may legitimately be absent are listed in <c>tolerated</c> and
    /// are exempt from (2) only; that list is the optionality contract.
    ///
    /// A failure means the parser and the declared column set disagree. Fix
    /// whichever is wrong - do NOT relax the test. If a column genuinely became
    /// optional, move it to <c>tolerated</c> and make the parser read it through a
    /// tolerant reader.
    ///
    /// Verified by mutation: renaming <c>get "MinQty"</c> to <c>get "MinQuantity"</c>
    /// in SolutionRule.fs turns assertion (1) for SolutionRules red. Note it is (1)
    /// that catches a rename - (2) stays green because the parse then fails for the
    /// wrong reason - so do not weaken (1) into "parses with at least these columns".
    /// </remarks>
    module ColumnContract =


        /// A sheet with the given header row and ONE data row. Cells are empty
        /// unless <c>overrides</c> gives a value: every parser must cope with an
        /// empty cell, so an empty row keeps each fixture down to the columns that
        /// must carry a value for the parser to reach the rest.
        let mkSheet (overrides: (string * string) list) (columns: string list) =
            let row =
                columns
                |> List.map (fun c ->
                    overrides
                    |> List.tryFind (fst >> String.equalsCapInsens c)
                    |> Option.map snd
                    |> Option.defaultValue ""
                )

            [| columns |> List.toArray; row |> List.toArray |]


        /// The unit mapping the FormRoute fixture needs: without a resolvable dose
        /// unit that parser short-circuits and never reads its dose columns.
        let unitMappingFixture =
            [|
                {
                    Long = "milligram"
                    Short = "mg"
                    MV = "mg"
                    Group = "Mass"
                }
            |]


        /// The DoseRules columns, taken from the ONE production list so the two
        /// cannot drift. <c>headers</c> is a single tab-joined line.
        let doseRuleColumns = DoseRuleData.headers |> List.head |> String.split "\t" |> List.map String.trim


        /// The Reconstitution columns, the one list for the contract and for the Reconstitution tests.
        let reconstitutionColumns =
            [
                "GPK"
                "Route"
                "Loc"
                "Dep"
                "MinAge"
                "MaxAge"
                "MinWeight"
                "MaxWeight"
                "SolventVol"
                "ExpansionVol"
                "Solvent"
                "ShelfLife"
                "Notes"
            ]


        /// The Predilution columns that the parser reads, the one list for the contract and for the
        /// Predilution tests.
        let predilutionColumns =
            [
                "GPK"
                "Route"
                "Indication"
                "Loc"
                "Dep"
                "MinAge"
                "MaxAge"
                "MinWeight"
                "MaxWeight"
                "MedVol"
                "DiluentVol"
                "Diluent"
            ]


        /// The Formulary columns, the one list for the contract and for the FormularyProduct tests.
        let formularyColumns =
            [
                "GPKODE"
                "Type"
                "UMCU"
                "ICC"
                "NEO"
                "ICK"
                "HCK"
                "Generic"
                "TallMan"
                "Divisible"
                "UseGenName"
                "Mmol"
                "Form"
                "Routes"
                "Brand"
                "GenName"
                "GStand"
                "AltName"
                "Unit"
                "Energy kCal"
                "Carb g"
                "Prot g"
                "Lip g"
                "Sod mmol"
                "Pot mmol"
                "Calc mmol"
                "Posph mmol"
                "Magn mmol"
                "Chlor mmol"
                "Iron mmol"
                "VitD IE"
                "IsSolvent"
                "IsDiluent"
                "IsAdditive"
            ]


        /// Formulary products parsed from a sheet of the Formulary columns with the given rows, each row given as
        /// column and value pairs.
        let parseFormulary rows =
            [|
                yield formularyColumns |> List.toArray
                for r in rows -> (mkSheet r formularyColumns)[1]
            |]
            |> Product.parseFormularyProducts


        /// name, declared columns, columns that may be absent, empty-cell
        /// overrides, and the parser under test reduced to a success flag.
        let sheets: (string * string list * string list * (string * string) list * (string[][] -> bool)) list =
            [
                "Routes",
                [ "ZIndex"; "ShortDutch" ],
                [],
                [],
                (Mapping.parseSheet Mapping.routeMappingRow >> Result.isOk)

                "Units",
                [ "ZIndexUnitLong"; "Unit"; "MetaVisionUnit"; "Group" ],
                [],
                [],
                (Mapping.parseSheet Mapping.unitMappingRow >> Result.isOk)

                "ValidForms", [ "Form" ], [], [], (Mapping.parseSheet Mapping.validFormRow >> Result.isOk)

                "FormRoute",
                [
                    "Route"
                    "Form"
                    "Unit"
                    "DoseUnit"
                    "MinDoseQty"
                    "MaxDoseQty"
                    "MinDoseQtyKg"
                    "MaxDoseQtyKg"
                    "Divisible"
                    "Timed"
                    "Reconstitute"
                    "IsSolution"
                    "Totals"
                ],
                [],
                [ "Unit", "mg"; "DoseUnit", "mg" ],
                (Mapping.parseSheet (Mapping.formRouteRow unitMappingFixture) >> Result.isOk)

                "Totals",
                [
                    "Name"
                    "MinAge"
                    "MaxAge"
                    "MinWeight"
                    "MaxWeight"
                    "MinGestAge"
                    "MaxGestAge"
                    "Unit"
                    "Adj"
                    "TimeUnit"
                    "MinPerTime"
                    "MaxPerTime"
                    "MinPerTimeAdj"
                    "MaxPerTimeAdj"
                    "IsNutr"
                    "IsMicr"
                    "IsExc"
                    "Item"
                    "Label"
                ],
                [],
                // a known Item, so that the parser reads the kind columns
                [ ("Item", "Energy") ],
                (Mapping.parseSheet Mapping.totalsRow >> Result.isOk)

                "RuleSets",
                [ "Category"; "Label"; "Indication"; "Generic"; "Loc"; "Dep" ],
                [],
                [],
                (Mapping.parseSheet Mapping.ruleSetRow >> Result.isOk)

                "LinkRules",
                [
                    "Generic"
                    "Route"
                    "Indication"
                    "DoseType"
                    "DoseText"
                    "MainGeneric"
                    "MainRoute"
                    "MainIndication"
                    "MainDoseType"
                    "MainDoseText"
                    "Required"
                ],
                [],
                [],
                (Mapping.parseSheet Mapping.linkRuleRow >> Result.isOk)

                "Reconstitution",
                reconstitutionColumns,
                [],
                // a row with a solvent and a solvent volume, so that the parser keeps it and reads every column
                [ "Solvent", "water"; "SolventVol", "10" ],
                (Product.Reconstitution.parseReconstitution >> Result.isOk)

                "Predilution",
                predilutionColumns,
                [],
                // a rule with a diluent and both volumes, so that the parser keeps it and reads every column
                [ "Diluent", "NaCl 0,9%"; "MedVol", "1"; "DiluentVol", "9" ],
                (Product.Predilution.parsePredilution >> Result.isOk)

                "Formulary", formularyColumns, [], [], (Product.parseFormularyProducts >> Result.isOk)

                "DoseRules",
                doseRuleColumns,
                // read through getIfNull / getOpt / getInt, so a sheet may omit them
                [
                    "Id"
                    "RowId"
                    "RowNo"
                    "RuleId"
                    "GrpId"
                    "GrpNo"
                    "SourceText"
                    "PatientText"
                    "ScheduleText"
                    "Loc"
                    "Validated"
                    "FreqCheck"
                    "DoseCheck"
                ],
                [],
                (DoseRuleData.parseDoseRuleData >> Result.isOk)

                "SolutionRules",
                [
                    "Id"
                    "RowId"
                    "RowNo"
                    "RuleId"
                    "Generic"
                    "Form"
                    "Route"
                    "Indication"
                    "GPKs"
                    "HPKs"
                    "Loc"
                    "Dep"
                    "SourceText"
                    "CVL"
                    "PVL"
                    "MinAge"
                    "MaxAge"
                    "MinWeight"
                    "MaxWeight"
                    "MinGestAge"
                    "MaxGestAge"
                    "MinDose"
                    "MaxDose"
                    "DoseType"
                    "DoseText"
                    "Diluents"
                    "Volumes"
                    "Div"
                    "MinVol"
                    "MaxVol"
                    "MinVolAdj"
                    "MaxVolAdj"
                    "MinPerc"
                    "MaxPerc"
                    "Component"
                    "Substance"
                    "Unit"
                    "AdjustUnit"
                    "Quantities"
                    "MinQty"
                    "MaxQty"
                    "MinQtyAdj"
                    "MaxQtyAdj"
                    "MinDrip"
                    "MaxDrip"
                    "MinConc"
                    "MaxConc"
                    "ShelfLife"
                    "ShelfTemp"
                    "MinPh"
                    "MaxPh"
                    "CombY"
                    "NonCombY"
                    "PrepText"
                    "AdminText"
                    "Notes"
                ],
                [],
                [],
                (SolutionRule.parseSolutionRuleData >> Result.isOk)

                "RenalRules",
                [
                    "Generic"
                    "Route"
                    "Indication"
                    "Source"
                    "MinAge"
                    "MaxAge"
                    "IntDial"
                    "ContDial"
                    "PerDial"
                    "MinGFR"
                    "MaxGFR"
                    "DoseType"
                    "DoseText"
                    "Freqs"
                    "DoseRed"
                    "DoseUnit"
                    "AdjustUnit"
                    "FreqUnit"
                    "RateUnit"
                    "MinInt"
                    "MaxInt"
                    "IntUnit"
                    "Substance"
                    "MinQty"
                    "MaxQty"
                    "MinQtyAdj"
                    "MaxQtyAdj"
                    "MinPerTime"
                    "MaxPerTime"
                    "MinPerTimeAdj"
                    "MaxPerTimeAdj"
                    "MinRate"
                    "MaxRate"
                    "MinRateAdj"
                    "MaxRateAdj"
                ],
                [],
                [],
                (RenalRule.parseRenalRuleData >> Result.isOk)
            ]


        let tests =
            testList
                "sheet column contract"
                [
                    for name, columns, tolerated, overrides, parseOk in sheets do
                        testList
                            name
                            [
                                test "the declared columns are sufficient to parse the sheet" {
                                    columns
                                    |> mkSheet overrides
                                    |> parseOk
                                    |> Expect.isTrue
                                        $"the %s{name} parser must not read any column outside its declared set"
                                }

                                for col in columns |> List.filter (fun c -> tolerated |> List.contains c |> not) do
                                    test $"the sheet cannot be parsed without column {col}" {
                                        columns
                                        |> List.filter (fun c -> c <> col)
                                        |> mkSheet overrides
                                        |> parseOk
                                        |> Expect.isFalse
                                            $"%s{name}.%s{col} is declared but never read - drop it or read it"
                                    }

                                for col in tolerated do
                                    test $"column {col} may be absent" {
                                        columns
                                        |> List.filter (fun c -> c <> col)
                                        |> mkSheet overrides
                                        |> parseOk
                                        |> Expect.isTrue
                                            $"%s{name}.%s{col} is declared optional but the parser requires it"
                                    }
                            ]

                    test "SolutionRules reads the quantity per adjust unit from MinQtyAdj and MaxQtyAdj" {
                        let columns =
                            sheets
                            |> List.pick (fun (name, columns, _, _, _) ->
                                if name = "SolutionRules" then Some columns else None
                            )

                        columns
                        |> mkSheet [ "MinQtyAdj", "1"; "MaxQtyAdj", "2" ]
                        |> SolutionRule.parseSolutionRuleData
                        |> Result.map (Array.map (fun r -> r.MinQtyAdj, r.MaxQtyAdj))
                        |> Expect.equal "1 and 2" (Ok [| Some 1N, Some 2N |])
                    }

                    test "Totals reads the gestational age bounds" {
                        let cells =
                            Map
                                [
                                    "Name", "volume"
                                    "Item", "Volume"
                                    "MinAge", "4"
                                    "MaxAge", "5"
                                    "MinGestAge", "259"
                                    "MaxGestAge", ""
                                    "Unit", "mL"
                                    "Adj", "kg"
                                    "TimeUnit", "dag"
                                    "MinPerTimeAdj", "60"
                                    "MaxPerTimeAdj", "100"
                                    "IsNutr", "x"
                                ]

                        let get c = cells |> Map.tryFind c |> Option.defaultValue ""

                        Mapping.totalsRow get (fun _ -> None)
                        |> _.Data
                        |> Option.map (fun parsed -> parsed.MinGestAge, parsed.MaxGestAge)
                        |> Expect.equal "259 days to no maximum" (Some(Some 259N, None))
                    }

                    for text, item in
                        [
                            "Volume", TotalItem.Volume
                            "energy", TotalItem.Energy
                            "CARBOHYDRATE", TotalItem.Carbohydrate
                            "Protein", TotalItem.Protein
                            "Fat", TotalItem.Fat
                            "MicroNutrient", TotalItem.Micronutrient "natrium"
                            "Excipient", TotalItem.Excipient "natrium"
                        ] do
                        test $"Totals reads the Item %s{text} as %A{item}" {
                            let get c =
                                match c with
                                | "Name" -> "natrium"
                                | "Item" -> text
                                | _ -> ""

                            Mapping.totalsRow get (fun _ -> None)
                            |> _.Data
                            |> Option.map _.Item
                            |> Expect.equal "the item" (Some item)
                        }

                    for item, kind in
                        [
                            TotalItem.Volume, TotalKind.Macronutrient
                            TotalItem.Energy, TotalKind.Macronutrient
                            TotalItem.Carbohydrate, TotalKind.Macronutrient
                            TotalItem.Protein, TotalKind.Macronutrient
                            TotalItem.Fat, TotalKind.Macronutrient
                            TotalItem.Micronutrient "natrium", TotalKind.Micronutrient
                            TotalItem.Excipient "ethanol", TotalKind.Excipient
                        ] do
                        test $"the item %A{item} has the kind %A{kind}" {
                            item |> TotalItem.kind |> Expect.equal "the kind" kind
                        }

                    for column, kind in Mapping.kindColumns do
                        test $"Totals accepts an x in %s{column} for an Item of the kind %A{kind}" {
                            let itemText =
                                match kind with
                                | TotalKind.Macronutrient -> "Energy"
                                | TotalKind.Micronutrient -> "MicroNutrient"
                                | TotalKind.Excipient -> "Excipient"

                            let get c =
                                match c with
                                | "Item" -> itemText
                                | _ when c = column -> "x"
                                | _ -> ""

                            Mapping.totalsRow get (fun _ -> None) |> _.Issues |> Expect.isEmpty "no issues"
                        }

                    test "Totals reads an X in capitals as a mark and another text as no mark" {
                        let issues cell =
                            let get c =
                                match c with
                                | "Item" -> "Fat"
                                | "IsNutr" -> cell
                                | _ -> ""

                            Mapping.totalsRow get (fun _ -> None) |> _.Issues

                        [ "X"; "true" ]
                        |> List.map issues
                        |> Expect.equal
                            "no issue, then an issue for no mark"
                            [ []; [ Mapping.TotalsRowIssue.KindNotItem("", "Fat", []) ] ]
                    }

                    test "Totals keeps a row with an x in more than one kind column, with an issue" {
                        let get c =
                            match c with
                            | "Name" -> "ijzer"
                            | "Item" -> "MicroNutrient"
                            | "IsMicr"
                            | "IsExc" -> "x"
                            | _ -> ""

                        Mapping.totalsRow get (fun _ -> None)
                        |> fun row -> row.Data |> Option.map _.Item, row.Issues
                        |> Expect.equal
                            "the row and the issue"
                            (Some(TotalItem.Micronutrient "ijzer"),
                             [
                                 Mapping.TotalsRowIssue.KindNotItem("ijzer", "MicroNutrient", [ "IsMicr"; "IsExc" ])
                             ])
                    }

                    test "Totals keeps a row whose x marks another kind than the kind of its Item, with an issue" {
                        let get c =
                            match c with
                            | "Name" -> "ethanol"
                            | "Item" -> "Excipient"
                            | "IsNutr" -> "x"
                            | _ -> ""

                        Mapping.totalsRow get (fun _ -> None)
                        |> fun row -> row.Data |> Option.map _.Item, row.Issues
                        |> Expect.equal
                            "the row and the issue"
                            (Some(TotalItem.Excipient "ethanol"),
                             [ Mapping.TotalsRowIssue.KindNotItem("ethanol", "Excipient", [ "IsNutr" ]) ])
                    }

                    for itemText in [ ""; "Sodium" ] do
                        test $"Totals leaves out a row with the Item '%s{itemText}'" {
                            let get c =
                                match c with
                                | "Name" -> "natrium"
                                | "Item" -> itemText
                                | "IsMicr" -> "x"
                                | _ -> ""

                            Mapping.totalsRow get (fun _ -> None)
                            |> fun row -> row.Data, row.Issues
                            |> Expect.equal
                                "no rule and an unknown item"
                                (None, [ Mapping.TotalsRowIssue.UnknownItem("natrium", itemText) ])
                        }

                    test "Totals reads the Label and falls back to the Name when the Label is empty" {
                        let label cell =
                            let get c =
                                match c with
                                | "Name" -> "koolhydraat"
                                | "Item" -> "Carbohydrate"
                                | "Label" -> cell
                                | _ -> ""

                            Mapping.totalsRow get (fun _ -> None) |> _.Data |> Option.map _.Label

                        [ "glucose"; ""; "  " ]
                        |> List.map label
                        |> Expect.equal
                            "the label, then the name twice"
                            [ Some "glucose"; Some "koolhydraat"; Some "koolhydraat" ]
                    }

                    test "Totals keeps the rows that are not left out in their order, with a warning for each issue" {
                        let parse cells =
                            let get c = cells |> Map.ofList |> Map.tryFind c |> Option.defaultValue ""
                            Mapping.totalsRow get (fun _ -> None)

                        [|
                            [ ("Name", "volume"); ("Item", "Volume"); ("IsNutr", "x") ]
                            [ ("Name", "vet"); ("IsNutr", "x") ]
                            [ ("Name", "natrium"); ("Item", "MicroNutrient"); ("IsMicr", "x") ]
                            [
                                ("Name", "ijzer")
                                ("Item", "MicroNutrient")
                                ("IsMicr", "x")
                                ("IsExc", "x")
                            ]
                            [ ("Name", "ethanol"); ("Item", "Excipient"); ("IsExc", "x") ]
                        |]
                        |> Array.map parse
                        |> Mapping.validTotals
                        |> fun (rows, warnings) -> rows |> Array.map (fun r -> r.Name, r.Item), warnings
                        |> Expect.equal
                            "the rows and the warnings"
                            ([|
                                "volume", TotalItem.Volume
                                "natrium", TotalItem.Micronutrient "natrium"
                                "ijzer", TotalItem.Micronutrient "ijzer"
                                "ethanol", TotalItem.Excipient "ethanol"
                             |],
                             [
                                 Warning(
                                     MessageContent.create
                                         MessageKind.TotalsRowLeftOut
                                         [ "row 3"; "vet" ]
                                         "unknown Item ''"
                                 )
                                 Warning(
                                     MessageContent.create
                                         MessageKind.TotalsRowKindNotItem
                                         [ "row 5"; "ijzer" ]
                                         "Item MicroNutrient with an x in 'IsMicr, IsExc'"
                                 )
                             ])
                    }
                ]


    let roundTripTests =
        testList
            "DoseRule.toData round-trip"
            [
                test "form narrowing is recovered from the generic label" {
                    let rev = roundTrip [| DP.formRow |> withSubst "citalopram" |]

                    rev
                    |> Array.exists (fun r ->
                        r.Generic.Name = "citalopram"
                        && r.Generic.Form = "tablet"
                        && r.Generic.Brand = ""
                        && r.Generic.GPKs |> Array.isEmpty
                    )
                    |> Expect.isTrue "a reversed row recovers Name + Form, with no brand/gpks"
                }

                test "brand narrowing is recovered from the generic label" {
                    let rev = roundTrip [| DP.brandRow |> withSubst "bupropion" |]

                    rev
                    |> Array.exists (fun r ->
                        r.Generic.Name = "bupropion"
                        && r.Generic.Brand |> String.equalsCapInsens "Zyban"
                        && r.Generic.Form = ""
                    )
                    |> Expect.isTrue "a reversed row recovers Name + Brand, with no form"
                }

                test "gpks narrowing is recovered from the products" {
                    let rev = roundTrip [| DP.gpksRow |> withSubst "adrenaline" |]

                    rev
                    |> Array.exists (fun r ->
                        r.Generic.Name = "adrenaline"
                        && (r.Generic.GPKs |> Array.sort) = [| "170925"; "170933" |]
                        && r.Generic.Form = ""
                        && r.Generic.Brand = ""
                    )
                    |> Expect.isTrue "a reversed row recovers the GPK narrowing, with no form/brand"
                }

                test "categorical fields are preserved on every reversed row" {
                    let rev = roundTrip [| DP.formRow |> withSubst "citalopram" |]

                    rev |> Array.isEmpty |> Expect.isFalse "produces at least one row"

                    rev
                    |> Array.forall (fun r ->
                        r.Route = "ORAAL"
                        && r.Indication = "test"
                        && r.Source = "FTK"
                        && r.ScheduleData.DoseType = "once"
                        && r.ScheduleData.DoseLimitData.Component = "citalopram"
                    )
                    |> Expect.isTrue "route/indication/source/dosetype/component are kept"
                }

                test "a substance limit reverses to a substance row (CmpBased = false)" {
                    let rev = roundTrip [| DP.mkRow "citalopram" "citalopram" (Some 20) |]

                    rev
                    |> Array.exists (fun r ->
                        let dl = r.ScheduleData.DoseLimitData
                        dl.Substance = "citalopram" && (dl.CmpBased |> not)
                    )
                    |> Expect.isTrue "reversed row carries the substance with CmpBased = false"
                }
            ]


    let tests = testList "DoseRule data" [ roundTripTests; ColumnContract.tests ]


/// Full DoseRule round-trip on OFFLINE fixtures (no network/cache/env).
/// Fixtures (doserules/routemappings/products .json) are generated once by
/// Scripts/DownloadFixtures.fsx from the DEMO data and committed; the .fsproj
/// copies them next to the test dll. forward = DoseRuleLoader.fromData (fr = [||],
/// since FormLimit is not part of the reverse); reverse = DoseRule.toData.
module FormularyProductTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract


    let parse values = CC.parseFormulary [ values ]


    let parseOne values =
        match parse values with
        | Ok [| fp |] -> fp
        | Ok fps -> failtest $"expected one product, got %i{fps.Length}"
        | Error msgs -> failtest $"parse failed: %A{msgs}"


    let flags (fp: FormularyProduct) =
        [ fp.CanBeUsedAsAdditive; fp.CanBeUsedAsDiluent; fp.CanBeUsedAsSolvent ]


    let flagColumns = [ "IsAdditive"; "IsDiluent"; "IsSolvent" ]


    let flagValues =
        [
            "x", true
            "X", true
            "TRUE", true
            "true", true
            "FALSE", false
            "false", false
            "", false
        ]


    let tests =
        testList
            "FormularyProduct"
            [
                testList
                    "AltName"
                    [
                        test "an empty cell gives no alternative name" {
                            (parseOne [ ("GPKODE", "19100") ]).AltName |> Expect.isNone "no AltName"
                        }

                        test "the name is taken as written, mixed case kept" {
                            (parseOne [ "GPKODE", "19100"; "AltName", "NaCl 0,9%" ]).AltName
                            |> Expect.equal "AltName as written" (Some "NaCl 0,9%")
                        }
                    ]

                testList
                    "flags"
                    [
                        for col in flagColumns do
                            for value, expected in flagValues do
                                test $"%s{col} = '%s{value}' sets only its own flag to %b{expected}" {
                                    parseOne [ "GPKODE", "88730"; col, value ]
                                    |> flags
                                    |> Expect.equal
                                        "the flag of the column"
                                        (flagColumns |> List.map (fun c -> c = col && expected))
                                }

                            test $"%s{col} = 'yes' fails the parse" {
                                parse [ "GPKODE", "88730"; col, "yes" ]
                                |> Expect.isError "an unknown value is an error"
                            }

                        test "the error names the column, the value and the GPKODE" {
                            match parse [ "GPKODE", "88730"; "IsDiluent", "yes" ] with
                            | Error msgs ->
                                let text = $"%A{msgs}"

                                [ "IsDiluent"; "'yes'"; "88730" ]
                                |> List.forall text.Contains
                                |> Expect.isTrue $"the message names all three: %s{text}"
                            | Ok _ -> failtest "expected an error"
                        }
                    ]

                testList
                    "UseGenName"
                    [
                        for value, expected in flagValues do
                            test $"UseGenName = '%s{value}' gives %b{expected}" {
                                (parseOne [ "GPKODE", "88730"; "UseGenName", value ]).UseGenName
                                |> Expect.equal "UseGenName read as a flag" expected
                            }

                        test "UseGenName = 'yes' fails the parse with the column, the value and the GPKODE" {
                            match parse [ "GPKODE", "88730"; "UseGenName", "yes" ] with
                            | Error msgs ->
                                let text = $"%A{msgs}"

                                [ "UseGenName"; "'yes'"; "88730" ]
                                |> List.forall text.Contains
                                |> Expect.isTrue $"the message names all three: %s{text}"
                            | Ok _ -> failtest "expected an error"
                        }
                    ]
            ]


module FormRouteTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract


    // the FormRoute row with the Totals cell, the dose unit set so that the parser reads every column
    let totalsOf cell =
        [
            "Route"
            "Form"
            "Unit"
            "DoseUnit"
            "MinDoseQty"
            "MaxDoseQty"
            "MinDoseQtyKg"
            "MaxDoseQtyKg"
            "Divisible"
            "Timed"
            "Reconstitute"
            "IsSolution"
            "Totals"
        ]
        |> CC.mkSheet
            [
                "Route", "intraveneus"
                "Form", "infuus"
                "Unit", "mg"
                "DoseUnit", "mg"
                "Totals", cell
            ]
        |> Mapping.parseSheet (Mapping.formRouteRow CC.unitMappingFixture)
        |> Result.map (Array.map _.Totals)


    let tests =
        testList
            "the Totals column of the FormRoute sheet"
            [
                test "TRUE marks the form and route for the totals" {
                    totalsOf "TRUE" |> Expect.equal "true" (Ok [| true |])
                }

                test "FALSE does not mark the form and route" {
                    totalsOf "FALSE" |> Expect.equal "false" (Ok [| false |])
                }

                test "an empty cell does not mark the form and route" {
                    totalsOf "" |> Expect.equal "false" (Ok [| false |])
                }
            ]


module ReconstitutionTests =


    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract


    let row =
        [
            "GPK", "135569"
            "Route", "iv"
            "Loc", "UMCU"
            "Dep", "ICK"
            "MinAge", "30"
            "MaxAge", "6574"
            "MinWeight", "3000"
            "MaxWeight", "50000"
            "SolventVol", "5"
            "ExpansionVol", "1"
            "Solvent", "NaCl 0,9%"
            "ShelfLife", "1440"
            "Notes", "langzaam oplossen"
        ]


    let parse cells =
        CC.reconstitutionColumns
        |> CC.mkSheet cells
        |> Product.Reconstitution.parseReconstitution


    let mL = ValueUnit.singleWithUnit Units.Volume.milliLiter


    let minutes = ValueUnit.singleWithUnit Units.Time.minute


    let tests =
        testList
            "Reconstitution rows"
            [
                test "a row with all columns parses into its fields" {
                    match row |> parse with
                    | Ok [| r |] ->
                        r.GPK |> Expect.equal "GPK" "135569"
                        r.Location |> Expect.equal "Loc" (Some "UMCU")
                        r.Department |> Expect.equal "Dep" (Some "ICK")
                        (r.MinAge, r.MaxAge) |> Expect.equal "age in days" (Some 30N, Some 6574N)
                        (r.MinWeight, r.MaxWeight)
                        |> Expect.equal "weight in grams" (Some 3000N, Some 50000N)
                        r.SolventVolume |> Expect.equal "solvent volume" (5N |> mL)
                        r.ExpansionVolume |> Expect.equal "expansion volume" (1N |> mL |> Some)
                        r.Solvent |> Expect.equal "solvent" "NaCl 0,9%"
                        r.ShelfLife |> Expect.equal "shelf life in minutes" (1440N |> minutes |> Some)
                        r.Notes |> Expect.equal "notes" (Some "langzaam oplossen")
                    | other -> failtest $"expected one row, got %A{other}"
                }

                test "empty age, weight, expansion volume, shelf life and notes cells give None" {
                    match [ "SolventVol", "5"; "Solvent", "NaCl 0,9%" ] |> parse with
                    | Ok [| r |] ->
                        [ r.MinAge; r.MaxAge; r.MinWeight; r.MaxWeight ]
                        |> Expect.allEqual "no limits" None
                        r.ExpansionVolume |> Expect.isNone "no expansion volume"
                        r.ShelfLife |> Expect.isNone "no shelf life"
                        r.Notes |> Expect.isNone "no notes"
                    | other -> failtest $"expected one row, got %A{other}"
                }

                test "a row without a solvent is left out" {
                    ("Solvent", " ") :: row |> parse |> Expect.equal "no rows" (Ok [||])
                }

                test "a row without a solvent volume is left out" {
                    ("SolventVol", "") :: row |> parse |> Expect.equal "no rows" (Ok [||])
                }

                test "a row with a solvent volume of 0 mL or less is left out" {
                    [ "0"; "-2" ]
                    |> List.map (fun vol -> ("SolventVol", vol) :: row |> parse)
                    |> Expect.equal "no rows" [ Ok [||]; Ok [||] ]
                }

                test "a shelf life of 0 stays 0 minutes" {
                    match ("ShelfLife", "0") :: row |> parse with
                    | Ok [| r |] -> r.ShelfLife |> Expect.equal "0 minutes" (0N |> minutes |> Some)
                    | other -> failtest $"expected one row, got %A{other}"
                }
            ]


module PredilutionTests =


    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract


    let row =
        [
            "GPK", "2526"
            "Route", "iv"
            "Indication", "sedatie"
            "Loc", "UMCU"
            "Dep", "NICU"
            "MinAge", "0"
            "MaxAge", "28"
            "MinWeight", "500"
            "MaxWeight", "5000"
            "MedVol", "1"
            "DiluentVol", "9"
            "Diluent", "NaCl 0,9%"
        ]


    let parse cells =
        CC.predilutionColumns
        |> CC.mkSheet cells
        |> Product.Predilution.parsePredilution


    let mL = ValueUnit.singleWithUnit Units.Volume.milliLiter


    let tests =
        testList
            "Predilution rules"
            [
                test "a rule with all columns parses into its fields" {
                    match row |> parse with
                    | Ok [| r |] ->
                        r.GPK |> Expect.equal "GPK" "2526"
                        r.Route |> Expect.equal "Route" "iv"
                        r.Indication |> Expect.equal "Indication" (Some "sedatie")
                        r.Location |> Expect.equal "Loc" (Some "UMCU")
                        r.Department |> Expect.equal "Dep" (Some "NICU")
                        (r.MinAge, r.MaxAge) |> Expect.equal "age in days" (Some 0N, Some 28N)
                        (r.MinWeight, r.MaxWeight)
                        |> Expect.equal "weight in grams" (Some 500N, Some 5000N)
                        r.MedVolume |> Expect.equal "product volume" (1N |> mL)
                        r.DiluentVolume |> Expect.equal "diluent volume" (9N |> mL)
                        r.Diluent |> Expect.equal "diluent" "NaCl 0,9%"
                    | other -> failtest $"expected one rule, got %A{other}"
                }

                test "empty indication, location, department, age and weight cells give None" {
                    match [ "MedVol", "1"; "DiluentVol", "9"; "Diluent", "NaCl 0,9%" ] |> parse with
                    | Ok [| r |] ->
                        [ r.Indication; r.Location; r.Department ] |> Expect.allEqual "no text" None
                        [ r.MinAge; r.MaxAge; r.MinWeight; r.MaxWeight ]
                        |> Expect.allEqual "no limits" None
                    | other -> failtest $"expected one rule, got %A{other}"
                }

                test "a rule without a diluent is left out" {
                    ("Diluent", " ") :: row |> parse |> Expect.equal "no rules" (Ok [||])
                }

                test "a rule without a diluent volume is left out" {
                    ("DiluentVol", "") :: row |> parse |> Expect.equal "no rules" (Ok [||])
                }

                test "a rule without a product volume is left out" {
                    ("MedVol", "") :: row |> parse |> Expect.equal "no rules" (Ok [||])
                }

                test "a rule with a product volume of 0 mL or less is left out" {
                    [ "0"; "-1" ]
                    |> List.map (fun vol -> ("MedVol", vol) :: row |> parse)
                    |> Expect.equal "no rules" [ Ok [||]; Ok [||] ]
                }

                test "a rule with a diluent volume of 0 mL or less is left out" {
                    [ "0"; "-2" ]
                    |> List.map (fun vol -> ("DiluentVol", vol) :: row |> parse)
                    |> Expect.equal "no rules" [ Ok [||]; Ok [||] ]
                }

                test "an empty table gives no rules" {
                    [||]
                    |> Product.Predilution.parsePredilution
                    |> Expect.equal "no rules" (Ok [||])
                }

                test "a table without the DiluentVol column is an error" {
                    CC.predilutionColumns
                    |> List.except [ "DiluentVol" ]
                    |> CC.mkSheet row
                    |> Product.Predilution.parsePredilution
                    |> Result.isError
                    |> Expect.isTrue "an error"
                }

                test "a table without another required column is an error" {
                    CC.predilutionColumns
                    |> List.except [ "Route" ]
                    |> CC.mkSheet row
                    |> Product.Predilution.parsePredilution
                    |> Result.isError
                    |> Expect.isTrue "an error"
                }
            ]


module ProductNameTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract
    module Z = Informedica.ZIndex.Lib.Types


    let logger = Informedica.Logging.Lib.Logging.noOp


    let unitMapping: UnitMapping[] =
        [|
            {
                Long = "MILLIGRAM"
                Short = "mg"
                MV = "mg"
                Group = "Mass"
            }
            {
                Long = "MILLILITER"
                Short = "mL"
                MV = "mL"
                Group = "Volume"
            }
            {
                Long = "MILLIMOL"
                Short = "mmol"
                MV = "mmol"
                Group = "Molar"
            }
        |]


    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
            {
                Long = "INTRA-ARTERIEEL"
                Short = "ia"
            }
        |]


    let infusionConcentrate = "CONCENTRAAT VOOR OPLOSSING VOOR INFUSIE"


    let substance name quantity : Z.ProductSubstance =
        {
            SubstanceId = 1
            SortOrder = 1
            SubstanceName = name
            SubstanceQuantity = quantity
            SubstanceUnit = "MILLIGRAM"
            GenericId = 1
            GenericName = name
            GenericQuantity = quantity
            GenericUnit = "MILLIGRAM"
            FormUnit = "MILLILITER"
            IsAdditional = false
        }


    let genericProduct id name label subst quantity : Z.GenericProduct =
        {
            Id = id
            Name = name
            Label = label
            ATC = ""
            ATCName = ""
            Form = infusionConcentrate
            Route = [| "INTRAVENEUS" |]
            Substances = [| substance subst quantity |]
            PrescriptionProducts =
                [|
                    ({
                        Id = id
                        Name = name
                        Label = label
                        Quantity = 20.
                        Unit = "MILLILITER"
                        Container = ""
                        TradeProducts = [||]
                    }
                    : Z.PrescriptionProduct)
                |]
        }


    let genPresProduct (gp: Z.GenericProduct) : Z.GenPresProduct =
        {
            Name = gp.Name
            Form = gp.Form
            Routes = gp.Route
            PharmacologicalGroups = [||]
            GenericProducts = [| gp |]
            DisplayName = gp.Name
            Unit = ""
            Synonyms = [||]
        }


    let abelcet =
        genericProduct
            106488
            "AMFOTERICINE B LIPIDENCOMPLEX INFOPL CONC 5MG/ML"
            "AMFOTERICINE B 5MG/ML LIPIDENCOMPLEX"
            "AMFOTERICINE B"
            5.


    let kcl =
        genericProduct
            48232
            "KALIUMCHLORIDE INFCONC  74,6MG/ML (1MMOL/ML)"
            "KCL 74,6MG/ML INFCONC"
            "KALIUMCHLORIDE"
            74.6


    /// Formulary products parsed from rows given as column and value pairs.
    let formulary rows =
        CC.parseFormulary rows
        |> function
            | Ok fps -> fps
            | Error msgs -> failtest $"%A{msgs}"


    let abelcetRow altName =
        [
            "GPKODE", "106488"
            "Type", "medication"
            "Generic", "AMFOTERICINE B LIPIDENCOMPLEX"
            "GStand", "AMFOTERICINE B"
            "AltName", altName
        ]


    let kclRow altName =
        [
            "GPKODE", "48232"
            "Type", "medication"
            "Generic", "KALIUMCHLORIDE"
            "GStand", "KALIUMCHLORIDE"
            "Mmol", "1"
            "AltName", altName
        ]


    let kclVirtualRow =
        [
            "GPKODE", "KCl 7,4%"
            "Type", "parenteral"
            "Generic", "KCl 7,4%"
            "Form", "INFUSIEVLOEISTOF"
            "Routes", "INTRAVENEUS"
        ]


    /// The products built from the GenPresProducts with the given form routes and Formulary rows.
    let buildFrom formRoutes rows gpps =
        gpps
        |> Product.fromGenPresProducts
            logger
            unitMapping
            routeMapping
            [| infusionConcentrate |]
            formRoutes
            [||]
            [||]
            [||]
            (formulary rows)


    let build rows gps = gps |> Array.map genPresProduct |> buildFrom [||] rows


    let single (ps: ProductComponent[]) =
        match ps with
        | [| p |] -> p
        | _ -> failtest $"expected one product, got %i{ps.Length}"


    /// The GPKs of the Abelcet fixture that the prefilter keeps for the given dose rule.
    let prefilter rows rule =
        [| abelcet |> genPresProduct |]
        |> Product.filterGenPresProductsByData
            routeMapping
            (formulary rows)
            [| DoseRuleProductTests.mkData rule "iv" "" "" [||] [||] |]
        |> Array.collect (fun (gpp: Z.GenPresProduct) -> gpp.GenericProducts)
        |> Array.map _.Id


    let lipidComplex = "amfotericine b lipidencomplex"


    /// The KCl fixture, filtered for a dose rule for kaliumchloride on the route, with the given Formulary rows.
    let filterKcl rows route =
        [| kcl |> genPresProduct |]
        |> Product.filterGenPresProductsByData
            routeMapping
            (formulary rows)
            [| DoseRuleProductTests.mkData "kaliumchloride" route "" "" [||] [||] |]


    /// The GPKs of the KCl fixture that the prefilter keeps for a dose rule for kaliumchloride on the route.
    let prefilterKcl rows route =
        filterKcl rows route |> Array.collect _.GenericProducts |> Array.map _.Id


    /// The Formulary row of the KCl fixture with the route INTRA-ARTERIEEL added.
    let kclArterialRow = kclRow "" @ [ ("Routes", "INTRA-ARTERIEEL") ]


    /// A form route that requires reconstitution of the form of the KCl fixture on the route INTRA-ARTERIEEL only.
    let arterialReconstitution: FormRoute =
        {
            Route = "INTRA-ARTERIEEL"
            Form = infusionConcentrate
            Unit = Units.Volume.milliLiter
            DoseUnit = Units.Volume.milliLiter
            MinDoseQty = None
            MaxDoseQty = None
            MinDoseQtyPerKg = None
            MaxDoseQtyPerKg = None
            Divisibility = None
            Timed = false
            Reconstitute = true
            IsSolution = false
            Totals = false
        }


    let tests =
        testList
            "the AltName names the product"
            [
                testList
                    "fromGenPresProducts"
                    [
                        test "a row with an AltName gives the product that name" {
                            (build [ abelcetRow lipidComplex ] [| abelcet |] |> single).Generic
                            |> Expect.equal "named by AltName" lipidComplex
                        }

                        test "a row without an AltName is named after GStand" {
                            (build [ abelcetRow "" ] [| abelcet |] |> single).Generic
                            |> Expect.equal "named by GStand" "amfotericine b"
                        }

                        test "the AltName is taken as written" {
                            (build [ kclRow "KCl 7,4%" ] [| kcl |] |> single).Generic
                            |> Expect.equal "mixed case kept" "KCl 7,4%"
                        }

                        for altName in [ "KCl 7,4%"; "kcl 7,4%" ] do
                            test $"the AltName %s{altName} names the virtual product KCl 7,4%%, so it is not used" {
                                build [ kclRow altName; kclVirtualRow ] [| kcl |]
                                |> Array.filter (fun p -> p.GPK = "48232")
                                |> single
                                |> _.Generic
                                |> Expect.equal "named by GStand" "kaliumchloride"
                            }

                        test "a product without a Formulary row keeps the name of the generic product" {
                            (build [] [| kcl |] |> single).Generic
                            |> Expect.equal "the ZIndex name" kcl.Name
                        }

                        test "the Mmol column still applies with an AltName" {
                            (build [ kclRow "KCl 7,4%" ] [| kcl |] |> single).Substances
                            |> Array.map _.MolarConcentration
                            |> Array.exists Option.isSome
                            |> Expect.isTrue "the substance has a molar concentration"
                        }

                        test "the Routes of a medication row are added to the routes of the G-Standaard" {
                            (build [ kclArterialRow ] [| kcl |] |> single).Routes
                            |> Expect.equal "both routes" [| "INTRAVENEUS"; "INTRA-ARTERIEEL" |]
                        }

                        test "a route of a medication row that the G-Standaard has already is listed once" {
                            (build [ kclRow "" @ [ ("Routes", "INTRAVENEUS") ] ] [| kcl |] |> single).Routes
                            |> Expect.equal "the route once" [| "INTRAVENEUS" |]
                        }

                        test "a route of a medication row that the route mapping does not know is left out" {
                            (build [ kclRow "" @ [ ("Routes", "ONBEKEND") ] ] [| kcl |] |> single).Routes
                            |> Expect.equal "the G-Standaard route" [| "INTRAVENEUS" |]
                        }

                        test "a Formulary route that requires reconstitution makes the product require it" {
                            [| kcl |> genPresProduct |]
                            |> buildFrom [| arterialReconstitution |] [ kclArterialRow ]
                            |> single
                            |> _.RequiresReconstitution
                            |> Expect.isTrue "requires reconstitution"
                        }

                        test "without the Formulary route, that form route does not apply to the product" {
                            [| kcl |> genPresProduct |]
                            |> buildFrom [| arterialReconstitution |] [ kclRow "" ]
                            |> single
                            |> _.RequiresReconstitution
                            |> Expect.isFalse "no reconstitution"
                        }

                        test "only the name changes: the rest is the same as without the AltName" {
                            let withAlt = build [ kclRow "KCl 7,4%" ] [| kcl |] |> single
                            let without = build [ kclRow "" ] [| kcl |] |> single

                            { withAlt with Generic = without.Generic }
                            |> Expect.equal "the rest of the product" without
                        }
                    ]

                testList
                    "filterGenPresProductsByData"
                    [
                        test "with the AltName, the dose rule for the lipid complex keeps Abelcet" {
                            prefilter [ abelcetRow lipidComplex ] lipidComplex
                            |> Expect.equal "Abelcet kept" [| 106488 |]
                        }

                        test "without the AltName, the dose rule for the lipid complex drops Abelcet" {
                            prefilter [ abelcetRow "" ] lipidComplex |> Expect.isEmpty "Abelcet dropped"
                        }

                        test "an AltName that names a virtual product is not used by the prefilter" {
                            let virtualRow =
                                [
                                    "GPKODE", lipidComplex
                                    "Type", "parenteral"
                                    "Generic", lipidComplex
                                    "Form", "INFUSIEVLOEISTOF"
                                    "Routes", "INTRAVENEUS"
                                ]

                            prefilter [ abelcetRow lipidComplex; virtualRow ] lipidComplex
                            |> Expect.isEmpty "Abelcet is named by GStand"
                        }

                        test "a dose rule for plain amfotericine b no longer keeps Abelcet" {
                            prefilter [ abelcetRow lipidComplex ] "amfotericine b"
                            |> Expect.isEmpty "the AltName replaces the GStand name"
                        }

                        test "a dose rule on a route that only the Formulary row adds keeps the product" {
                            prefilterKcl [ kclArterialRow ] "ia" |> Expect.equal "KCl kept" [| 48232 |]
                        }

                        test "without the Formulary route, a dose rule on that route drops the product" {
                            prefilterKcl [ kclRow "" ] "ia" |> Expect.isEmpty "KCl dropped"
                        }

                        test "a product kept on a Formulary route is built with that route" {
                            filterKcl [ kclArterialRow ] "ia"
                            |> buildFrom [||] [ kclArterialRow ]
                            |> single
                            |> _.Routes
                            |> Expect.equal "both routes" [| "INTRAVENEUS"; "INTRA-ARTERIEEL" |]
                        }
                    ]
            ]


module VirtualProductTests =


    open Expecto
    open Expecto.Flip
    open Informedica.GenForm.Lib

    module CC = DoseRuleToDataTests.ColumnContract


    let logger = Informedica.Logging.Lib.Logging.noOp


    let unitMapping: UnitMapping[] =
        [|
            {
                Long = "gram"
                Short = "g"
                MV = "g"
                Group = "Mass"
            }
        |]


    let routeMapping: RouteMapping[] =
        [|
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
            {
                Long = "ORAAL"
                Short = "or"
            }
        |]


    let parseOk rows =
        match CC.parseFormulary rows with
        | Ok fps -> fps
        | Error msgs -> failtest $"parse failed: %A{msgs}"


    let first rows = rows |> parseOk |> Array.head


    let water =
        [
            "GPKODE", "water"
            "Type", "parenteral"
            "Generic", "water"
            "Form", "INFUSIEVLOEISTOF"
            "Routes", "INTRAVENEUS;ORAAL"
            "Unit", "mL"
        ]


    let glucose =
        [
            "GPKODE", "gluc 10%"
            "Type", "parenteral"
            "Generic", "gluc 10%"
            "Form", "INFUSIEVLOEISTOF"
            "Routes", "INTRAVENEUS"
            "Unit", "mL"
            "Carb g", "0.1"
        ]


    let feed =
        [
            "GPKODE", "Fantomalt pdr"
            "Type", "enteral"
            "Generic", "Fantomalt pdr"
            "Form", "poeder voor drank"
            "Routes", "ORAAL"
            "Unit", "g"
            "Carb g", "0.95"
        ]


    let medication = [ "GPKODE", "19100"; "Type", "medication"; "Generic", "NATRIUMCHLORIDE" ]


    let without col row = row |> List.filter (fst >> (<>) col)


    let tests =
        testList
            "the virtual products take their form and routes from the sheet"
            [
                testList
                    "parseFormularyProducts"
                    [
                        test "Routes are split on ; and each route is trimmed" {
                            (first [ water ]).Routes
                            |> Expect.equal "two routes" [| "INTRAVENEUS"; "ORAAL" |]
                        }

                        test "spaces around a route are trimmed and an empty part is dropped" {
                            (first [ ("Routes", " INTRAVENEUS ; ;ORAAL") :: water ]).Routes
                            |> Expect.equal "two routes" [| "INTRAVENEUS"; "ORAAL" |]
                        }

                        for routes in [ "; ;"; ";" ] do
                            test $"a virtual Routes cell '%s{routes}' gives no route, so it fails the parse" {
                                match CC.parseFormulary [ ("Routes", routes) :: water ] with
                                | Ok _ -> failtest "expected an error"
                                | Error msgs ->
                                    let text = $"%A{msgs}"

                                    [ "Routes"; "water" ]
                                    |> List.forall text.Contains
                                    |> Expect.isTrue $"the message names both: %s{text}"
                            }

                        test "a medication row with only separators in Routes parses, with no routes" {
                            (first [ ("Routes", ";") :: medication ]).Routes |> Expect.isEmpty "no routes"
                        }

                        test "a medication row needs no Form or Routes" {
                            (first [ medication ]).Routes |> Expect.isEmpty "no routes"
                        }

                        for row, kind in [ water, "parenteral"; feed, "enteral" ] do
                            for col in [ "Form"; "Routes" ] do
                                test
                                    $"an %s{kind} row without %s{col} fails the parse, naming the column and the Generic" {
                                    match CC.parseFormulary [ row |> without col ] with
                                    | Ok _ -> failtest "expected an error"
                                    | Error msgs ->
                                        let text = $"%A{msgs}"
                                        let generic = row |> List.find (fst >> (=) "Generic") |> snd

                                        [ col; generic ]
                                        |> List.forall text.Contains
                                        |> Expect.isTrue $"the message names both: %s{text}"
                                }
                    ]

                testList
                    "Parenteral.get"
                    [
                        test "the form is the Form of the row, lowercased" {
                            (parseOk [ glucose ]
                             |> Product.Parenteral.get logger unitMapping routeMapping
                             |> Array.head)
                                .Form
                            |> Expect.equal "the sheet form" "infusievloeistof"
                        }

                        test "the routes are the Routes of the row" {
                            parseOk [ water; glucose ]
                            |> Product.Parenteral.get logger unitMapping routeMapping
                            |> Array.map (fun p -> p.Generic, p.Routes)
                            |> Expect.equal
                                "the sheet routes"
                                [| "water", [| "INTRAVENEUS"; "ORAAL" |]; "gluc 10%", [| "INTRAVENEUS" |] |]
                        }

                        test "a short route name maps to the ZIndex name" {
                            (parseOk [ ("Routes", "iv;or") :: glucose ]
                             |> Product.Parenteral.get logger unitMapping routeMapping
                             |> Array.head)
                                .Routes
                            |> Expect.equal "mapped" [| "INTRAVENEUS"; "ORAAL" |]
                        }

                        test "an unknown route fails, naming the route and the Generic" {
                            (fun () ->
                                parseOk [ ("Routes", "INTRAVENEUS;xyz") :: glucose ]
                                |> Product.Parenteral.get logger unitMapping routeMapping
                                |> ignore
                            )
                            |> Expect.throwsC (fun exn ->
                                [ "xyz"; "gluc 10%" ]
                                |> List.forall exn.Message.Contains
                                |> Expect.isTrue $"the message names both: %s{exn.Message}"
                            )
                        }
                    ]

                testList
                    "Enteral.get"
                    [
                        test "the form and routes come from the row" {
                            parseOk [ feed ]
                            |> Product.Enteral.get logger unitMapping routeMapping
                            |> Array.map (fun p -> p.Form, p.Routes)
                            |> Expect.equal "the sheet form and routes" [| "poeder voor drank", [| "ORAAL" |] |]
                        }

                        test "an unknown route of an enteral row fails too" {
                            (fun () ->
                                parseOk [ ("Routes", "MOND") :: feed ]
                                |> Product.Enteral.get logger unitMapping routeMapping
                                |> ignore
                            )
                            |> Expect.throws "the enteral row fails"
                        }
                    ]
            ]


module DoseRuleRoundtripTests =


    open System
    open System.IO
    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip
    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenForm.Lib


    // BigRational fixture JSON lives in the shared FixtureJson module
    // (FixtureJson.fs), used by both this test and Scripts/DownloadFixtures.fsx.


    let load<'T> name =
        Path.Combine(AppContext.BaseDirectory, "fixtures", name)
        |> File.ReadAllText
        |> FixtureJson.deSerialize<'T>

    // `lazy`, not plain values: a module-level binding runs in this module's static
    // constructor, i.e. during Expecto's test discovery. Anything that throws there
    // takes down the whole assembly, which then reports zero tests instead of one
    // failure — exactly how a red build once hid behind "0 failed". Lazy is
    // thread-safe by default, so each is still computed at most once even though
    // Expecto runs tests in parallel.
    let data = lazy (load<DoseRuleData[]> "doserules.json")
    let rm = lazy (load<RouteMapping[]> "routemappings.json")
    let prods = lazy (load<ProductComponent[]> "products.json")

    // fr = [||]: fromData uses FormRoute only for FormLimit, which toData does not
    // emit and the round-trip does not compare (as DoseRuleProductTests do).
    let private forward (d: DoseRuleData[]) = DoseRuleLoader.fromData rm.Value [||] prods.Value [||] d |> fst


    // ---- comparison machinery ----
    let private unitStr (u: Unit) = u |> Units.toStringEngShortWithoutGroup

    let private brStr (br: BigRational option) = br |> Option.map _.ToString() |> Option.defaultValue ""

    let private genKey (g: GenericData) =
        [
            g.Name
            g.Form
            g.Brand
            g.GPKs |> Array.sort |> String.concat ","
            g.HPKs |> Array.sort |> String.concat ","
        ]
        |> String.concat "~"

    let private limTok (lim: Limit option) = lim |> Option.map Limit.toToken

    let private doseLeaves (d: DoseRuleData) : Map<string, string> =
        DoseRule.getDoseLimits [| d |]
        |> Array.collect (fun dl ->
            [|
                "qty.min", limTok dl.Quantity.Min
                "qty.max", limTok dl.Quantity.Max
                "qtyAdj.min", limTok dl.QuantityAdjust.Min
                "qtyAdj.max", limTok dl.QuantityAdjust.Max
                "perTime.min", limTok dl.PerTime.Min
                "perTime.max", limTok dl.PerTime.Max
                "perTimeAdj.min", limTok dl.PerTimeAdjust.Min
                "perTimeAdj.max", limTok dl.PerTimeAdjust.Max
                "rate.min", limTok dl.Rate.Min
                "rate.max", limTok dl.Rate.Max
                "rateAdj.min", limTok dl.RateAdjust.Min
                "rateAdj.max", limTok dl.RateAdjust.Max
            |]
        )
        |> Array.choose (fun (k, v) -> v |> Option.map (fun t -> k, t))
        |> Map.ofArray

    let private timeTok (b: BigRational option) (us: string) =
        match b, (us |> Utils.Units.timeUnit) with
        | Some v, Some u -> ValueUnit.singleWithUnit u v |> ValueUnit.toToken |> Some
        | Some v, None -> $"%s{string v} %s{us |> String.trim}" |> Some
        | None, _ -> None

    let private schedLeaves (d: DoseRuleData) : Map<string, string> =
        let s = d.ScheduleData

        [
            "admin.min", timeTok s.MinTime s.TimeUnit
            "admin.max", timeTok s.MaxTime s.TimeUnit
            "int.min", timeTok s.MinInt s.IntUnit
            "int.max", timeTok s.MaxInt s.IntUnit
            "dur.min", timeTok s.MinDur s.DurUnit
            "dur.max", timeTok s.MaxDur s.DurUnit
        ]
        |> List.choose (fun (k, v) -> v |> Option.map (fun t -> k, t))
        |> Map.ofList

    let private freqSet (d: DoseRuleData) : Set<string> =
        let s = d.ScheduleData

        match s.FreqUnit |> Utils.Units.freqUnit with
        | Some u ->
            s.Freqs
            |> Array.map (fun f -> [| f |] |> ValueUnit.withUnit u |> ValueUnit.toToken)
            |> Set.ofArray
        | None ->
            s.Freqs
            |> Array.map (fun f -> $"%s{string f}/%s{s.FreqUnit |> String.trim}")
            |> Set.ofArray

    let private idKey (d: DoseRuleData) =
        [
            d.Source
            d.SourceText
            d.Indication
            d.Route
            d.PatientText
            d.ScheduleText
            genKey d.Generic
            Analyze.patKey d.Patient
            d.ScheduleData.DoseType |> String.toLower
            d.ScheduleData.DoseText
            d.ScheduleData.DoseLimitData.Component
            d.ScheduleData.DoseLimitData.Substance
            string d.ScheduleData.DoseLimitData.CmpBased
        ]
        |> String.concat "||"

    let private rowKey (d: DoseRuleData) =
        let m2s (m: Map<string, string>) =
            m |> Map.toList |> List.map (fun (k, v) -> k + "=" + v) |> String.concat ";"

        [
            idKey d
            doseLeaves d |> m2s
            schedLeaves d |> m2s
            freqSet d |> Set.toList |> String.concat ","
        ]
        |> String.concat "##"

    let private subMap (om: Map<string, string>) (gm: Map<string, string>) =
        om
        |> Map.forall (fun k v ->
            match gm.TryFind k with
            | Some gv -> gv = v
            | None -> false
        )

    let private containedIn (gen: DoseRuleData) (orig: DoseRuleData) =
        subMap (doseLeaves orig) (doseLeaves gen)
        && subMap (schedLeaves orig) (schedLeaves gen)
        && Set.isSubset (freqSet orig) (freqSet gen)

    /// reverse-of-forward, deduped
    let private generate (rows: DoseRuleData[]) =
        rows |> forward |> Array.collect DoseRule.toData |> Array.distinctBy rowKey

    /// input rows not contained in any same-identity generated row
    let private missing (input: DoseRuleData[]) (gen: DoseRuleData[]) =
        let byId = gen |> Array.groupBy idKey |> dict

        input
        |> Analyze.surviving (forward input)
        |> Array.filter (fun o ->
            match byId.TryGetValue(idKey o) with
            | true, gs -> gs |> Array.exists (fun g -> containedIn g o) |> not
            | _ -> true
        )

    // Computed once, on first use rather than at test-discovery time (see the note
    // on the fixture bindings above).
    let private g1 = lazy (generate data.Value)
    let private g2 = lazy (generate g1.Value)


    // NOTE: the literal counts below (206/52/299/202) are INTENTIONAL snapshot
    // values frozen against the committed fixtures (doserules/products .json).
    // They are a tripwire that flags unexpected drift in the source data, NOT
    // part of the round-trip invariant — that is carried entirely by the
    // `missing ... = 0` containment checks in PASS 1/PASS 2, which hold for any
    // fixture. If you regenerate the fixtures via Scripts/DownloadFixtures.fsx
    // (e.g. after a data-source update), update these counts to match; a count
    // change alone does not indicate a round-trip regression.
    let tests =
        testList
            "DoseRule round-trip (offline fixtures)"
            [
                test "fixtures load and forward builds rules" {
                    data.Value.Length |> Expect.equal "subset dose-rule rows" 206
                    prods.Value.Length |> Expect.equal "subset products" 52

                    (data.Value |> forward |> Array.length)
                    |> Expect.equal "PASS 1 forward rules" 299
                }

                test "PASS 1 round-trips the source-derived fixture (frozen counts)" {
                    g1.Value.Length |> Expect.equal "PASS 1 generated (distinct)" 202
                    (missing data.Value g1.Value).Length |> Expect.equal "PASS 1 missing" 0
                }

                test "PASS 2 is a 100% containment fixpoint" {
                    (missing g1.Value g2.Value).Length
                    |> Expect.equal "PASS 2 missing (every input contained)" 0
                }
            ]


/// A dose rule row with IsAdult and an age gets the age range, with a warning.
module AdultAgeTests =

    open Expecto
    open Expecto.Flip
    open Informedica.Utils.Lib.BCL
    open Informedica.GenForm.Lib

    module Fixtures = DoseRuleProductTests


    let adult = { Fixtures.emptyPat with IsAdult = true }

    /// 65 years in days.
    let adult65 = { adult with MinAge = Some 23725N }


    let ageRange minAge =
        (Some minAge, None)
        |> DoseRule.fromTupleInclExcl (Some Utils.Units.day)
        |> AbsoluteAge


    /// A paracetamol row with the patient columns p, with its hash ids, as the load gives them.
    let row p =
        { Fixtures.mkData "paracetamol" "ORAAL" "" "" [||] [||] with Patient = p }
        |> DoseRuleData.setDataHashIds


    let tests =
        testList
            "a dose rule for adults with an age"
            [
                test "a row with IsAdult and no age is a rule for adults" {
                    (adult |> DoseRule.patientCategory).Age |> Expect.equal "adults" IsAdult
                }

                test "a row with IsAdult and a minimum age of 65 years gets the age range" {
                    (adult65 |> DoseRule.patientCategory).Age
                    |> Expect.equal "from 65 years" (ageRange 23725N)
                }

                test "a row with IsAdult and a maximum age gets the age range" {
                    ({ adult with MaxAge = Some 23725N } |> DoseRule.patientCategory).Age
                    |> Expect.notEqual "not adults" IsAdult
                }

                test "a row without IsAdult keeps its age range" {
                    ({ Fixtures.emptyPat with MinAge = Some 23725N } |> DoseRule.patientCategory).Age
                    |> Expect.equal "from 65 years" (ageRange 23725N)
                }

                test "a row with IsAdult and an age gives one warning" {
                    [| row adult65; row adult65; row adult; row Fixtures.emptyPat |]
                    |> DoseRuleData.adultRowsWithAge
                    |> Array.length
                    |> Expect.equal "one warning" 1
                }

                test "two rules that differ only in their minimum age give two warnings" {
                    [| row adult65; row { adult with MinAge = Some 27375N } |]
                    |> DoseRuleData.adultRowsWithAge
                    |> Array.length
                    |> Expect.equal "two warnings" 2
                }

                test "the warning names the age in days" {
                    [| row adult65 |]
                    |> DoseRuleData.adultRowsWithAge
                    |> Array.exactlyOne
                    |> _.Detail
                    |> Expect.stringContains "the age" "the minimum age 23725 days"
                }

                test "the export key of a row is the key of the row the rule maps back to" {
                    for p in
                        [
                            adult
                            adult65
                            Fixtures.emptyPat
                            { Fixtures.emptyPat with MinAge = Some 23725N }
                        ] do
                        p
                        |> DoseRule.patientCategory
                        |> DoseRule.reversePatient
                        |> Analyze.patKey
                        |> Expect.equal $"%A{p.IsAdult}, %A{p.MinAge}" (Analyze.patKey p)
                }
            ]


module Tests =


    open Informedica.Utils.Lib.BCL
    open Expecto
    open Expecto.Flip

    open Informedica.GenCore.Lib.Ranges
    open Informedica.GenUnits.Lib
    open Informedica.GenForm.Lib

    module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData
    module CoreWeight = Informedica.GenCore.Lib.Patients.Weight
    module CoreHeight = Informedica.GenCore.Lib.Patients.Height

    type CoreGender = Informedica.GenCore.Lib.Patients.Gender
    type CoreAccess = Informedica.GenCore.Lib.Patients.Access
    type CoreRenalFunction = Informedica.GenCore.Lib.Patients.RenalFunction
    type EGFRBand = Informedica.GenCore.Lib.Patients.EGFRBand
    type PatientDataError = Informedica.GenCore.Lib.Patients.PatientDataError


    /// The units the tests use most.
    module TestUnits =

        let kg = Units.Weight.kiloGram
        let m2 = Units.BSA.m2
        let mg = Units.Mass.milliGram
        let mL = Units.Volume.milliLiter


    open TestUnits


    /// Builds the patient data of the tests. Each function sets one value of a patient.
    module TestPatient =

        open System
        open Informedica.GenCore.Lib
        open Informedica.GenCore.Lib.Patients

        /// The date the patient data Dto is read on. The weights and heights have no date, so the date
        /// checks nothing.
        let readAt = DateTime(2026, 1, 1)

        /// A patient with nothing known.
        let unknown = CorePatientData.unknown

        /// Writes the patient data to its Dto and reads it back, so that PatientData.Dto.fromDto calculates
        /// the post-menstrual age and the body surface area. A gestational age is removed without an age or
        /// from 1 year. Fails the test when the Dto does not read.
        let throughDto pat =
            pat
            |> CorePatientData.Dto.toDto
            |> CorePatientData.Dto.fromDto readAt None
            |> Expect.wantOk "the patient data Dto reads"

        /// Sets the age from a time value. The age is rounded down to whole days.
        let withAge age (pat: PatientData) =
            { pat with Age = age |> AgeValue.fromValueUnit |> Some } |> throughDto

        /// Sets the age in days.
        let withAgeInDays days (pat: PatientData) =
            { pat with Age = days * 1<day> |> AgeValue.fromDays |> Some } |> throughDto

        /// Sets an undated weight in kg. The source is Measured or Estimated.
        let withWeightFrom source kg (pat: PatientData) =
            let weight = kg |> BigRational.toDecimal |> WeightValue.weightInKg |> WeightAtDate.undated

            { pat with Weight = Weight.create [] None [] (Some(source weight)) }
            |> throughDto

        /// Sets a measured weight in kg.
        let withWeightInKg kg = withWeightFrom Measured kg

        /// Sets an estimated weight in kg.
        let withEstimatedWeightInKg kg = withWeightFrom Estimated kg

        /// Sets the body surface area in m2. The body surface area is not calculated again from the weight and
        /// the height.
        let withBsa bsa (pat: PatientData) =
            { pat with BodySurfaceArea = Some(LanguagePrimitives.DecimalWithMeasure bsa) }

        /// Sets an undated height in cm. The source is Measured or Estimated.
        let withHeightFrom source cm (pat: PatientData) =
            let height = cm |> BigRational.toDecimal |> HeightValue.heightInCm |> HeightAtDate.undated

            { pat with Height = Height.create [] None (Some(source height)) } |> throughDto

        /// Sets a measured height in cm.
        let withHeightInCm cm = withHeightFrom Measured cm

        /// Sets an estimated height in cm.
        let withEstimatedHeightInCm cm = withHeightFrom Estimated cm

        /// Sets the gestational age in days. The patient data keeps it only with an age under 1 year, so set
        /// the age first.
        let withGestationalAgeInDays days (pat: PatientData) =
            { pat with GestationalAge = days * 1<day> |> AgeWeeksDays.fromDays |> Some }
            |> throughDto

        /// Sets the department by name. Without a name the department is unknown.
        let withDepartment name (pat: PatientData) =
            { pat with
                Department =
                    name
                    |> Option.map Department.otherDepartment
                    |> Option.defaultValue Department.unknown
            }
            |> throughDto

        /// Sets the gender.
        let withGender gender (pat: PatientData) = { pat with Gender = gender } |> throughDto

        /// Sets the access devices.
        let withAccess access (pat: PatientData) = { pat with Access = access } |> throughDto

        /// Sets the renal function.
        let withRenalFunction renalFunction (pat: PatientData) =
            { pat with RenalFunction = Some renalFunction } |> throughDto

        /// Marks the patient as an adult.
        let markedAsAdult (pat: PatientData) =
            { pat with AdultMark = AdultMark.MarkableAdult true } |> throughDto


    module DoseLimitTests =

        open Informedica.Utils.Lib.BCL
        open Informedica.GenForm.Lib.Utils

        let tests =
            testList
                "Dose limit printing and norm dose"
                [

                    test "a maximum read from the text 0.57 is 57/100, so a dose of 57/100 is not over it" {
                        match "0.57" |> BigRational.toBrs with
                        | [| max |] ->
                            max |> Expect.equal "the maximum" (57N / 100N)
                            57N / 100N > max |> Expect.isFalse "the dose is not over the maximum"
                        | brs -> brs |> failtestf "expected one maximum, got %A"
                    }

                    test "printMinMaxDose with empty MinMax returns empty string" {
                        DoseLimit.printMinMaxDose "/dosis" MinMax.empty
                        |> Expect.equal "should be empty" ""
                    }

                    test "printMinMaxDose writes a range with the perDose suffix" {
                        {
                            Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 10N))
                            Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 20N))
                        }
                        |> DoseLimit.printMinMaxDose "/dosis"
                        |> Expect.equal "the range" "10 - 20 mg/dosis"
                    }

                    test "printMinMaxDose with an empty perDose writes no suffix" {
                        {
                            Min = None
                            Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 20N))
                        }
                        |> DoseLimit.printMinMaxDose ""
                        |> Expect.equal "the maximum" "max 20 mg"
                    }

                    test "printMinMaxDose with norm dose (min equals max) returns single value" {
                        {
                            Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                            Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                        }
                        |> DoseLimit.printMinMaxDose "/dosis"
                        |> Expect.equal "the single value" "15 mg/dosis"
                    }

                    test "isNormDose returns true when min equals max" {
                        let minMax =
                            {
                                Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                                Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                            }

                        minMax |> DoseLimit.isNormDose |> Expect.isTrue "should be norm dose"
                    }

                    test "isNormDose returns false when min differs from max" {
                        let minMax =
                            {
                                Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 10N))
                                Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 20N))
                            }

                        minMax |> DoseLimit.isNormDose |> Expect.isFalse "should not be norm dose"
                    }

                    test "getNormDose returns Some when min equals max" {
                        let minMax =
                            {
                                Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                                Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 15N))
                            }

                        minMax |> DoseLimit.getNormDose |> Expect.isSome "should return Some"
                    }

                    test "getNormDose returns None when min differs from max" {
                        let minMax =
                            {
                                Min = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 10N))
                                Max = Some(Limit.Inclusive(ValueUnit.singleWithUnit Units.Mass.milliGram 20N))
                            }

                        minMax |> DoseLimit.getNormDose |> Expect.isNone "should return None"
                    }
                ]


    module AdjustDoseLimitTests =

        let mkLimit v u = Limit.Inclusive(ValueUnit.singleWithUnit u v)

        let mgPerKg = Units.Mass.milliGram |> ValueUnit.per Units.Weight.kiloGram
        let day = Units.Time.day
        let mgPerDay = mg |> ValueUnit.per day
        let mgPerKgPerDay = mgPerKg |> ValueUnit.per day
        let perDay = Units.Count.times |> ValueUnit.per day

        let pat15kg = TestPatient.unknown |> TestPatient.withWeightInKg 15N

        let pat24kg = TestPatient.unknown |> TestPatient.withWeightInKg 24N

        /// A frequency ValueUnit set (per day) from a list of frequencies.
        let freqSet (vs: bigint list) =
            vs
            |> List.map BigRational.fromBigInt
            |> List.toArray
            |> ValueUnit.withUnit perDay

        let tests =
            testList
                "adjustDoseLimitToPatient tests"
                [
                    test "no change when adjust min * adj < absolute max" {
                        let dl =
                            { DoseLimit.limit with
                                AdjustUnit = Some kg
                                DoseUnit = mg
                                Quantity =
                                    {
                                        Min = None
                                        Max = Some(mkLimit 100N mg)
                                    }
                                QuantityAdjust =
                                    {
                                        Min = Some(mkLimit 1N mgPerKg)
                                        Max = None
                                    }
                            }

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat15kg

                        result.QuantityAdjust
                        |> Expect.notEqual "adjust should be preserved" MinMax.empty
                    }

                    test "pins to max when adjust min * adj >= absolute max" {
                        let dl =
                            { DoseLimit.limit with
                                AdjustUnit = Some kg
                                DoseUnit = mg
                                Quantity =
                                    {
                                        Min = None
                                        Max = Some(mkLimit 10N mg)
                                    }
                                QuantityAdjust =
                                    {
                                        Min = Some(mkLimit 1N mgPerKg)
                                        Max = None
                                    }
                            }

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat15kg

                        result.QuantityAdjust |> Expect.equal "adjust should be cleared" MinMax.empty

                        result.Quantity.Min
                        |> Expect.equal "min should be pinned to max" result.Quantity.Max
                    }

                    test "no change when adjust max * adj > absolute min" {
                        let dl =
                            { DoseLimit.limit with
                                AdjustUnit = Some kg
                                DoseUnit = mg
                                Quantity =
                                    {
                                        Min = Some(mkLimit 10N mg)
                                        Max = None
                                    }
                                QuantityAdjust =
                                    {
                                        Min = None
                                        Max = Some(mkLimit 1N mgPerKg)
                                    }
                            }

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat15kg

                        result.QuantityAdjust
                        |> Expect.notEqual "adjust should be preserved" MinMax.empty
                    }

                    test "pins to min when adjust max * adj <= absolute min" {
                        let dl =
                            { DoseLimit.limit with
                                AdjustUnit = Some kg
                                DoseUnit = mg
                                Quantity =
                                    {
                                        Min = Some(mkLimit 20N mg)
                                        Max = None
                                    }
                                QuantityAdjust =
                                    {
                                        Min = None
                                        Max = Some(mkLimit 1N mgPerKg)
                                    }
                            }

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat15kg

                        result.QuantityAdjust |> Expect.equal "adjust should be cleared" MinMax.empty

                        result.Quantity.Max
                        |> Expect.equal "max should be pinned to min" result.Quantity.Min
                    }

                    test "no change when no adjust unit" {
                        let dl =
                            { DoseLimit.limit with
                                DoseUnit = mg
                                Quantity =
                                    {
                                        Min = Some(mkLimit 10N mg)
                                        Max = Some(mkLimit 100N mg)
                                    }
                            }

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat15kg

                        result |> Expect.equal "should be unchanged" dl
                    }

                    // Regression tests for the frequency-based reconciliation of an
                    // adjusted per-time target against an absolute quantity cap.
                    // See ceftriaxon 24 kg: 100 mg/kg/day, qty max 2000 mg, freqs {1;2}.

                    // The ceftriaxon 24 kg DoseLimit: adjusted per-time target of
                    // 100 mg/kg/day, absolute per-time max 4000 mg/day and an
                    // absolute quantity cap.
                    let ceftriaxonLike qtyMax =
                        { DoseLimit.limit with
                            AdjustUnit = Some kg
                            DoseUnit = mg
                            Quantity =
                                {
                                    Min = None
                                    Max = Some(mkLimit qtyMax mg)
                                }
                            PerTime =
                                {
                                    Min = None
                                    Max = Some(mkLimit 4000N mgPerDay)
                                }
                            PerTimeAdjust =
                                {
                                    Min = Some(mkLimit 100N mgPerKgPerDay)
                                    Max = Some(mkLimit 100N mgPerKgPerDay)
                                }
                        }

                    test "keeps target and does not pin quantity when reachable at a higher frequency" {
                        // 100 mg/kg/day * 24 kg = 2400 mg/day. Unreachable in one dose
                        // (>2000 cap) but reachable at freq 2 (1200 mg x2 = 2400 mg/day).
                        let dl = ceftriaxonLike 2000N

                        let result =
                            dl
                            |> PrescriptionRule.adjustDoseLimitToPatient (Some(freqSet [ 1I; 2I ])) pat24kg

                        result.Quantity.Min
                        |> Expect.isNone "quantity should not be pinned when target is reachable"

                        result.PerTimeAdjust
                        |> Expect.notEqual "adjusted per-time target should be preserved" MinMax.empty
                    }

                    test "pins quantity to max and clears per-time adjust when unreachable at any frequency" {
                        // qty cap 500 mg: even at freq 2 the needed per-dose is
                        // 2400/2 = 1200 mg > 500, so the absolute cap must win.
                        let dl = ceftriaxonLike 500N

                        let result =
                            dl
                            |> PrescriptionRule.adjustDoseLimitToPatient (Some(freqSet [ 1I; 2I ])) pat24kg

                        result.Quantity.Min
                        |> Expect.equal "quantity min should be pinned to max" result.Quantity.Max

                        result.PerTimeAdjust
                        |> Expect.equal "adjusted per-time target should be cleared" MinMax.empty
                    }

                    test "frequency blocks are skipped when no frequencies are given" {
                        // With no frequency set neither maxFreq nor minFreq exist,
                        // so the freq-based reconciliation must not fire.
                        let dl = ceftriaxonLike 2000N

                        let result = dl |> PrescriptionRule.adjustDoseLimitToPatient None pat24kg

                        result.Quantity.Min |> Expect.isNone "quantity should be untouched"

                        result.PerTimeAdjust
                        |> Expect.notEqual "adjusted per-time target should be preserved" MinMax.empty
                    }
                ]


    /// Data-driven regression over real NKF dose rules that are bounded by an
    /// absolute MaxQty and also carry an adjusted dose limit. Each rule is run,
    /// through the real parse -> getDoseLimits -> adjustDoseLimitToPatient
    /// pipeline, with a patient adjustment sized to conflict with the adjusted
    /// limit. The resolved DoseLimit must always leave at least one feasible
    /// frequency (otherwise the solver fails with an empty frequency set).
    module MaxQtyConflictTests =


        // --- build DoseRuleData rows programmatically, by column NAME ---

        let headerCols =
            [|
                "Id"
                "RowId"
                "RowNo"
                "RuleId"
                "GrpId"
                "GrpNo"
                "Source"
                "Generic"
                "Form"
                "Brand"
                "Route"
                "GPKs"
                "HPKs"
                "Indication"
                "SourceText"
                "PatientText"
                "ScheduleText"
                "Loc"
                "Dep"
                "IsAdult"
                "Gender"
                "MinAge"
                "MaxAge"
                "MinWeight"
                "MaxWeight"
                "MinBSA"
                "MaxBSA"
                "MinGestAge"
                "MaxGestAge"
                "MinPMAge"
                "MaxPMAge"
                "DoseType"
                "DoseText"
                "CmpBased"
                "Component"
                "Substance"
                "Freqs"
                "DoseUnit"
                "AdjustUnit"
                "FreqUnit"
                "RateUnit"
                "MinTime"
                "MaxTime"
                "TimeUnit"
                "MinInt"
                "MaxInt"
                "IntUnit"
                "MinDur"
                "MaxDur"
                "DurUnit"
                "MinQty"
                "MaxQty"
                "MinQtyAdj"
                "MaxQtyAdj"
                "MinPerTime"
                "MaxPerTime"
                "MinPerTimeAdj"
                "MaxPerTimeAdj"
                "MinRate"
                "MaxRate"
                "MinRateAdj"
                "MaxRateAdj"
                "Validated"
                "FreqCheck"
                "DoseCheck"
            |]

        let mkRow (fields: (string * string) list) =
            let m = Map.ofList fields
            headerCols |> Array.map (fun h -> m |> Map.tryFind h |> Option.defaultValue "")

        let baseFields gen route dose freqs du au fu =
            [
                "Source", "NKF"
                "Generic", gen
                "Route", route
                "DoseType", dose
                "Component", gen
                "Substance", gen
                "Freqs", freqs
                "DoseUnit", du
                "AdjustUnit", au
                "FreqUnit", fu
            ]

        // Only MaxQty-bounded rules with an adjusted dose limit.
        // Note: rules whose adjusted target only conflicts at a physically
        // unreachable body size are intentionally excluded — e.g. aciclovir
        // (1000 mg/m2/day, max 2000 mg/dose, 3x/day) would need a BSA of ~6 m2
        // to conflict, so it cannot induce a realistic adjusted-vs-MaxQty
        // conflict and is not a meaningful test case.
        let cases: (string * (string * string) list) list =
            [
                // PerTimeAdjust vs MaxQty (exercises the fixed freq block)
                "bupropion",
                baseFields "bupropion" "ORAAL" "discontinuous" "1;2" "mg" "kg" "dag"
                @ [ "MaxQty", "150"; "MaxPerTime", "300"; "MinPerTimeAdj", "3" ]
                "carbamazepine",
                baseFields "carbamazepine" "ORAAL" "discontinuous" "2;3" "mg" "kg" "dag"
                @ [
                    "MaxQty", "1000"
                    "MaxPerTime", "1000"
                    "MinPerTimeAdj", "10"
                    "MaxPerTimeAdj", "10"
                ]
                "ceftaroline<12",
                baseFields "ceftaroline" "INTRAVENEUS" "timed" "3" "mg" "kg" "dag"
                @ [ "MaxQty", "400"; "MinPerTimeAdj", "36"; "MaxPerTimeAdj", "36" ]
                "ceftaroline>12",
                baseFields "ceftaroline" "INTRAVENEUS" "timed" "3" "mg" "kg" "dag"
                @ [
                    "MaxQty", "400"
                    "MaxPerTime", "1800"
                    "MinPerTimeAdj", "36"
                    "MaxPerTimeAdj", "36"
                ]
                "dasatinib",
                baseFields "dasatinib" "ORAAL" "discontinuous" "1" "mg" "m2" "dag"
                @ [ "MaxQty", "110"; "MinPerTimeAdj", "65"; "MaxPerTimeAdj", "65" ]
                "fluconazol",
                baseFields "fluconazol" "ORAAL" "discontinuous" "1" "mg" "kg" "dag"
                @ [
                    "MaxQty", "800"
                    "MaxPerTime", "800"
                    "MinPerTimeAdj", "25"
                    "MaxPerTimeAdj", "25"
                ]
                "fytomenadion",
                baseFields "fytomenadion" "INTRAVENEUS" "discontinuous" "1" "mL" "kg" "dag"
                @ [
                    "MaxQty", "10"
                    "MaxPerTime", "10"
                    "MinPerTimeAdj", "1"
                    "MaxPerTimeAdj", "1"
                ]
                "methylprednisolon",
                baseFields "methylprednisolon" "INTRAVENEUS" "timed" "1" "mg" "kg" "dag"
                @ [ "MaxQty", "1000"; "MinPerTimeAdj", "10"; "MaxPerTimeAdj", "10" ]
                "natriumfosfaat",
                baseFields "natriumfosfaat" "RECTAAL" "discontinuous" "1" "mL" "kg" "dag"
                @ [ "MaxQty", "133"; "MinPerTimeAdj", "2.5"; "MaxPerTimeAdj", "2.5" ]
                "posaconazol",
                baseFields "posaconazol" "INTRAVENEUS" "discontinuous" "2" "mg" "kg" "dag"
                @ [ "MaxQty", "300"; "MinPerTimeAdj", "12"; "MaxPerTimeAdj", "12" ]
                "rifampicine",
                baseFields "rifampicine" "ORAAL" "discontinuous" "1" "mg" "kg" "dag"
                @ [ "MaxQty", "600"; "MinPerTimeAdj", "20"; "MaxPerTimeAdj", "20" ]

                // QuantityAdjust vs MaxQty (regression: already-correct block)
                "adenosine",
                baseFields "adenosine" "INTRAVENEUS" "once" "" "microg" "kg" ""
                @ [ "MaxQty", "6000"; "MinQtyAdj", "100"; "MaxQtyAdj", "100" ]
                "albendazol",
                baseFields "albendazol" "ORAAL" "once" "" "mg" "kg" ""
                @ [ "MaxQty", "400"; "MinQtyAdj", "15"; "MaxQtyAdj", "15" ]
                "alimemazine",
                baseFields "alimemazine" "ORAAL" "discontinuous" "1" "mg" "kg" "dag"
                @ [ "MaxQty", "50"; "MinQtyAdj", "2"; "MaxQtyAdj", "4" ]
                "amiodaron-1",
                baseFields "amiodaron" "INTRAVENEUS" "onceTimed" "" "mg" "kg" ""
                @ [ "MaxQty", "300"; "MinQtyAdj", "5"; "MaxQtyAdj", "5" ]
                "amiodaron-2",
                baseFields "amiodaron" "INTRAVENEUS" "onceTimed" "" "mg" "kg" ""
                @ [ "MaxQty", "150"; "MinQtyAdj", "5"; "MaxQtyAdj", "5" ]
                "diclofenac",
                baseFields "diclofenac" "INTRAVENEUS" "discontinuous" "1;2;3;4" "mg" "kg" "dag"
                @ [ "MaxQty", "37.5"; "MinQtyAdj", "0.3"; "MaxQtyAdj", "0.5" ]
                "fysostigmine",
                baseFields "fysostigmine" "INTRAVENEUS" "discontinuous" "1;2;3;4" "mg" "kg" "dag"
                @ [ "MaxQty", "0.5"; "MinQtyAdj", "0.02"; "MaxQtyAdj", "0.02"; "MaxPerTime", "2" ]
                "mepivacaine",
                baseFields "mepivacaine" "EPIDURAAL" "once" "" "mg" "kg" ""
                @ [ "MaxQty", "400"; "MinQtyAdj", "10" ]
                "metamizol",
                baseFields "metamizol" "INTRAVENEUS" "discontinuous" "1;2;3;4" "mg" "kg" "dag"
                @ [ "MaxQty", "1000"; "MinQtyAdj", "8"; "MaxQtyAdj", "16"; "MaxPerTime", "4000" ]
                "midazolam",
                baseFields "midazolam" "OROMUCOSAAL" "once" "" "mg" "kg" ""
                @ [ "MaxQty", "10"; "MinQtyAdj", "0.2"; "MaxQtyAdj", "0.5" ]
                "pembrolizumab",
                baseFields "pembrolizumab" "INTRAVENEUS" "timed" "1" "mg" "kg" "week"
                @ [ "MaxQty", "200"; "MinQtyAdj", "2"; "MaxQtyAdj", "2" ]
                "tocilizumab",
                baseFields "tocilizumab" "INTRAVENEUS" "once" "" "mg" "kg" ""
                @ [ "MaxQty", "800"; "MinQtyAdj", "12"; "MaxQtyAdj", "12" ]
                "tramadol",
                baseFields "tramadol" "ORAAL" "discontinuous" "1;2;3;4" "mg" "kg" "dag"
                @ [
                    "MaxQty", "100"
                    "MinQtyAdj", "1"
                    "MaxQtyAdj", "2"
                    "MaxPerTime", "400"
                    "MaxPerTimeAdj", "8"
                ]
                "ibuprofen",
                baseFields "ibuprofen" "INTRAVENEUS" "discontinuous" "1;2;3;4" "mg" "kg" "dag"
                @ [ "MaxQty", "400"; "MinQtyAdj", "10"; "MaxQtyAdj", "10"; "MaxPerTimeAdj", "40" ]
            ]

        let data =
            cases
            |> List.map (snd >> mkRow)
            |> List.toArray
            |> Array.append [| headerCols |]

        let parseResult = DoseRuleData.parseDoseRuleData data

        let parsed =
            match parseResult with
            | Ok ds -> ds
            | Error _ -> [||]

        let doseLimits = parsed |> DoseRule.getDoseLimits

        // --- helpers (mirror the exploratory MaxQtyConflicts.fsx script) ---

        let scale (r: BigRational) vu = vu |> ValueUnit.applyToValue (Array.map (fun x -> x * r))

        /// The adjust value (kg or m2) that just pushes the adjusted dose past
        /// MaxQty at the lowest frequency. For multi-frequency rules this lands
        /// in the "reachable at a higher frequency" window.
        let conflictingAdj (dl: DoseLimit) (minFreq: ValueUnit option) =
            match dl.AdjustUnit, dl.Quantity.Max |> Option.map Limit.getValueUnit with
            | Some _, Some qmax ->
                match dl.QuantityAdjust.Min |> Option.map Limit.getValueUnit with
                | Some qadjMin -> qmax / qadjMin |> scale (11N / 10N) |> Some
                | None ->
                    match dl.PerTimeAdjust.Min |> Option.map Limit.getValueUnit, minFreq with
                    | Some ptmMin, Some f -> qmax * f / ptmMin |> scale (11N / 10N) |> Some
                    | _ -> None
            | _ -> None

        let bsaOf w h =
            TestPatient.unknown
            |> TestPatient.withWeightInKg w
            |> TestPatient.withHeightInCm h
            |> CorePatientData.bodySurfaceArea

        /// A patient whose weight (kg) or BSA (m2) equals the target adjust value.
        let patientFor (dl: DoseLimit) (adjVU: ValueUnit) =
            if dl.AdjustUnit.Value |> Units.eqsUnit kg then
                TestPatient.unknown
                |> TestPatient.withWeightInKg (adjVU |> ValueUnit.convertTo kg |> ValueUnit.getValue |> Array.head)
                |> TestPatient.withHeightInCm 150N
            else
                let h = 175N
                let mutable w = 1
                let mutable found = None

                while found.IsNone && w <= 400 do
                    let wv = BigRational.fromInt w

                    match bsaOf wv h with
                    | Some b when (b >? adjVU) || b = adjVU -> found <- Some wv
                    | _ -> ()

                    w <- w + 1

                match found with
                | Some wv ->
                    TestPatient.unknown
                    |> TestPatient.withWeightInKg wv
                    |> TestPatient.withHeightInCm h
                | None ->
                    // fail loudly rather than fall back to a size that does not
                    // actually conflict, which would make the test vacuous
                    failtestf
                        "patientFor: BSA %s is unreachable within 400 kg; this rule cannot induce a realistic adjusted-vs-MaxQty conflict"
                        (adjVU |> ValueUnit.toStringDecimalDutchShortWithPrec 2)

        let freqOf (d: DoseRuleData) =
            if d.ScheduleData.Freqs |> Array.isEmpty then
                None
            else
                d.ScheduleData.FreqUnit
                |> Utils.Units.freqUnit
                |> Option.map (fun fu -> d.ScheduleData.Freqs |> ValueUnit.withUnit fu)

        /// Model of the solver step: is there a frequency in the rule's set for
        /// which a valid quantity satisfies the surviving PerTimeAdjust bounds and
        /// the absolute PerTime cap? Returns false when no frequency works (the
        /// reported empty-frequency-set crash).
        ///
        /// - Pinned quantity: each frequency gives one adjusted per-time value that
        ///   must sit within both PerTimeAdjust bounds.
        /// - Unpinned quantity: the dose is free in (0, qmax], so upper bounds are
        ///   always satisfiable by a smaller dose; feasibility hinges on reaching
        ///   the lower target at the maximum quantity, and on the absolute PerTime
        ///   cap admitting that adjusted target.
        let isSolvable (dl: DoseLimit) pat (freqVU: ValueUnit option) =
            match dl.AdjustUnit, freqVU, dl.Quantity.Max |> Option.map Limit.getValueUnit with
            | Some au, Some fvu, Some qmax ->
                let adj =
                    (if au |> Units.eqsUnit kg then
                         pat |> CorePatientData.weightInKg
                     else
                         pat |> CorePatientData.bodySurfaceArea)
                    |> Option.get

                let pinned =
                    match dl.Quantity.Min |> Option.map Limit.getValueUnit with
                    | Some qmin -> qmin = qmax
                    | None -> false

                let fu = fvu |> ValueUnit.getUnit

                let ge v l = v >? Limit.getValueUnit l || v = Limit.getValueUnit l

                let le v l = v <? Limit.getValueUnit l || v = Limit.getValueUnit l

                // the absolute PerTime cap must be able to admit the lower adjusted
                // target (an unpinned quantity can otherwise not both reach the
                // adjusted minimum and stay under the absolute maximum)
                let capAdmitsTarget =
                    match dl.PerTimeAdjust.Min, dl.PerTime.Max with
                    | Some pm, Some cap -> le (Limit.getValueUnit pm * adj) cap
                    | _ -> true

                capAdmitsTarget
                && (fvu
                    |> ValueUnit.getValue
                    |> Array.exists (fun fv ->
                        // adjusted per-time at the maximum allowed quantity
                        let ptmAtMax = (qmax / adj) * ValueUnit.singleWithUnit fu fv
                        let geMin = dl.PerTimeAdjust.Min |> Option.forall (ge ptmAtMax)
                        // pinned: the single value must also respect the upper bound;
                        // unpinned: a smaller dose always can, so no upper check
                        let leMax =
                            if pinned then
                                dl.PerTimeAdjust.Max |> Option.forall (le ptmAtMax)
                            else
                                true

                        geMin && leMax
                    ))
            | _ -> true

        /// Resolve one rule with a conflict-inducing patient. None when no
        /// adjusted-vs-MaxQty conflict is possible for the rule.
        let resolveConflict (d: DoseRuleData) (dl: DoseLimit) =
            let freqVU = freqOf d
            let minFreq = freqVU |> Option.bind ValueUnit.minValue

            conflictingAdj dl minFreq
            |> Option.map (fun adjVU ->
                let pat = patientFor dl adjVU
                dl |> PrescriptionRule.adjustDoseLimitToPatient freqVU pat, pat, freqVU
            )

        /// The label of each case, in the order of the parsed rows.
        let labels = cases |> List.map fst |> List.toArray


        let byLabel =
            Array.zip3 labels parsed doseLimits
            |> Array.map (fun (label, d, dl) -> label, (d, dl))
            |> Map.ofArray

        let tests =
            testList
                "MaxQty adjusted-dose conflicts"
                [
                    test "fixture parses and maps one dose limit per rule" {
                        parseResult |> Result.isOk |> Expect.isTrue "fixture should parse"

                        doseLimits.Length |> Expect.equal "one dose limit per rule" cases.Length
                    }

                    // one test per MaxQty-bounded rule: the resolved DoseLimit must
                    // leave at least one feasible frequency (no empty-set crash)
                    for label, d, dl in Array.zip3 labels parsed doseLimits do
                        test $"%s{label}: adjusted-vs-MaxQty conflict resolves to a solvable dose limit" {
                            match resolveConflict d dl with
                            | None -> failtestf "%s: expected an adjusted-vs-MaxQty conflict to test" label
                            | Some(res, pat, freqVU) ->
                                isSolvable res pat freqVU
                                |> Expect.isTrue $"%s{label} should have a feasible frequency after adjustment"
                        }

                    // explicit branch coverage
                    test "multi-frequency rule (bupropion) preserves the adjusted target" {
                        let d, dl = byLabel |> Map.find "bupropion"

                        match resolveConflict d dl with
                        | None -> failtest "bupropion: expected a conflict"
                        | Some(res, _, _) ->
                            res.Quantity.Min |> Expect.isNone "quantity should not be pinned"

                            res.PerTimeAdjust
                            |> Expect.notEqual "adjusted target should be preserved" MinMax.empty
                    }

                    test "single-frequency rule (rifampicine) pins to max and clears the adjusted target" {
                        let d, dl = byLabel |> Map.find "rifampicine"

                        match resolveConflict d dl with
                        | None -> failtest "rifampicine: expected a conflict"
                        | Some(res, _, _) ->
                            res.Quantity.Min |> Expect.equal "quantity min pinned to max" res.Quantity.Max

                            res.PerTimeAdjust |> Expect.equal "adjusted target cleared" MinMax.empty
                    }
                ]


    module RulesReadPatientDataTests =

        open Expecto
        open Expecto.Flip
        open Informedica.Utils.Lib.BCL
        open Informedica.GenUnits.Lib
        open Informedica.GenCore.Lib.Ranges
        open Informedica.GenCore.Lib.Patients

        module FormData = Informedica.GenForm.Lib.PatientData
        module FormGender = Informedica.GenForm.Lib.Gender
        module FormRenalFunction = Informedica.GenForm.Lib.RenalFunction
        module Core = Informedica.GenCore.Lib.Patients.PatientData

        type CoreData = Informedica.GenCore.Lib.Patients.PatientData

        /// A child of ten years, 32 kg and 140 cm, both measured.
        let child =
            TestPatient.unknown
            |> TestPatient.withAgeInDays 3650
            |> TestPatient.withWeightInKg 32N
            |> TestPatient.withHeightInCm 140N

        /// The patients of the tests, each with a name.
        let patients: (string * CoreData) list =
            [
                "nothing known", Core.unknown
                "a child of ten years", child
                "a child with estimates",
                child
                |> TestPatient.withEstimatedWeightInKg 30N
                |> TestPatient.withEstimatedHeightInCm 138N
                "an age alone", Core.unknown |> TestPatient.withAgeInDays 3650
                "a weight alone", Core.unknown |> TestPatient.withWeightInKg (345N / 100N)
                "a boy", { child with Gender = Male }
                "a girl", { child with Gender = Female }
                "a department alone", { Core.unknown with Department = Department.otherDepartment "ICK" }
                "a child on the ICK", { child with Department = Department.pediatricICU "ICK" }
                "a child on the NICU", { child with Department = Department.otherDepartment "NICU" }
                "a child at a location", { child with Location = Some "OK" }
                "a child with a central line", { child with Access = [ CVL ] }
                "a child with a peripheral line and a tube", { child with Access = [ PVL; EnteralTube ] }
                "a term newborn of 3 days",
                Core.unknown
                |> TestPatient.withAgeInDays 3
                |> TestPatient.withWeightInKg (35N / 10N)
                |> TestPatient.withHeightInCm 51N
                |> TestPatient.withGestationalAgeInDays (40 * 7)
                "a preterm newborn of 10 days",
                Core.unknown
                |> TestPatient.withAgeInDays 10
                |> TestPatient.withWeightInKg (12N / 10N)
                |> TestPatient.withGestationalAgeInDays (30 * 7 + 2)
                "an infant of 100 days with a gestational age",
                Core.unknown
                |> TestPatient.withAgeInDays 100
                |> TestPatient.withEstimatedWeightInKg (56N / 10N)
                |> TestPatient.withGestationalAgeInDays (38 * 7)
                "15 years, marked as an adult",
                child |> TestPatient.withAgeInDays (15 * 365) |> TestPatient.markedAsAdult
                "16 years", child |> TestPatient.withAgeInDays (16 * 365)
                "16 years, marked as an adult",
                child |> TestPatient.withAgeInDays (16 * 365) |> TestPatient.markedAsAdult
                "18 years", child |> TestPatient.withAgeInDays (18 * 365)
                "40 years, 80 kg and 180 cm",
                Core.unknown
                |> TestPatient.withAgeInDays (40 * 365)
                |> TestPatient.withWeightInKg 80N
                |> TestPatient.withHeightInCm 180N
                "no age, marked as an adult", Core.unknown |> TestPatient.markedAsAdult
                "no age, marked as an adult, with a weight",
                Core.unknown |> TestPatient.markedAsAdult |> TestPatient.withWeightInKg 70N
            ]

        let days (n: int) = BigRational.fromInt n |> ValueUnit.singleWithUnit Units.Time.day

        let range unit (min: decimal option) (max: decimal option) : MinMax =
            let limit = BigRational.fromDecimal >> ValueUnit.singleWithUnit unit >> Limit.Inclusive

            {
                Min = min |> Option.map limit
                Max = max |> Option.map limit
            }

        let ageRange min max =
            range Units.Time.day (min |> Option.map decimal) (max |> Option.map decimal)

        /// The patient categories the patients are matched with.
        let categories: (string * PatientCategory) list =
            let empty = PatientCategory.empty

            [
                "all patients", empty
                "adults", { empty with Age = IsAdult }
                "from 18 years, by days", { empty with Age = AbsoluteAge(ageRange (Some(18 * 365)) None) }
                "from 16 to 30 years", { empty with Age = AbsoluteAge(ageRange (Some(16 * 365)) (Some(30 * 365))) }
                "1 month to 18 years", { empty with Age = AbsoluteAge(ageRange (Some 30) (Some(18 * 365))) }
                "up to 28 days", { empty with Age = AbsoluteAge(ageRange None (Some 28)) }
                "10 to 40 kg", { empty with Weight = range Units.Weight.kiloGram (Some 10m) (Some 40m) }
                "under 2 kg", { empty with Weight = range Units.Weight.kiloGram None (Some 2m) }
                "body surface area 1 to 1.5 m2", { empty with BSA = range Units.BSA.m2 (Some 1m) (Some 1.5m) }
                "gestational age under 32 weeks", { empty with GestAge = ageRange None (Some(32 * 7)) }
                "gestational age from 37 weeks", { empty with GestAge = ageRange (Some(37 * 7)) None }
                "post-menstrual age under 37 weeks", { empty with PMAge = ageRange None (Some(37 * 7)) }
                "department ICK", { empty with Department = Some "ICK" }
                "department NICU", { empty with Department = Some "NICU" }
                "location OK", { empty with Location = Some "OK" }
                "location ward", { empty with Location = Some "ward" }
                "boys", { empty with Gender = Types.Male }
                "girls", { empty with Gender = Types.Female }
                "central line", { empty with Access = Types.CVL }
                "peripheral line", { empty with Access = Types.PVL }
                "boys of 1 month to 18 years on the ICK",
                { empty with
                    Gender = Types.Male
                    Department = Some "ICK"
                    Age = AbsoluteAge(ageRange (Some 30) (Some(18 * 365)))
                }
            ]


        /// The expected results of the rule functions for one patient.
        type Expected =
            {
                /// The patient is an adult.
                IsAdult: bool
                /// The patient is matched as an adult.
                MatchedAsAdult: bool
                /// The weight in kg. This is the adjust value per kg.
                WeightInKg: BigRational option
                /// The body surface area in m2. This is the adjust value per m2.
                BsaInM2: BigRational option
                /// The patient as text.
                Text: string
                /// The categories that match when location and gender are not checked.
                Matches: string list
                /// The categories in Matches that fail on the location or the gender.
                NoMatchByLocationOrGender: string list
            }

        /// The expected results by the name of the patient.
        let expected =
            [
                "nothing known",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = None
                    BsaInM2 = None
                    Text = ""
                    Matches =
                        [
                            "all patients"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a child of ten years",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a child with estimates",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 30N
                    BsaInM2 = Some(11N / 10N)
                    Text = "10 jaar, gewicht 30 kg, lengte 138 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "an age alone",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = None
                    BsaInM2 = None
                    Text = "10 jaar"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a weight alone",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some(69N / 20N)
                    BsaInM2 = None
                    Text = "gewicht 3.45 kg"
                    Matches =
                        [
                            "all patients"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a boy",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "man, 10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "girls" ]
                }
                "a girl",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "vrouw, 10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys" ]
                }
                "a department alone",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = None
                    BsaInM2 = None
                    Text = "ICK"
                    Matches =
                        [
                            "all patients"
                            "department ICK"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a child on the ICK",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "ICK, 10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "department ICK"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                            "boys of 1 month to 18 years on the ICK"
                        ]
                    NoMatchByLocationOrGender =
                        [
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "boys of 1 month to 18 years on the ICK"
                        ]
                }
                "a child on the NICU",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "NICU, 10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "department NICU"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a child at a location",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location ward"; "boys"; "girls" ]
                }
                "a child with a central line",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a child with a peripheral line and a tube",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "10 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a term newborn of 3 days",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some(7N / 2N)
                    BsaInM2 = Some(21N / 100N)
                    Text =
                        "3 dagen, neonaten postconceptie leeftijd 40 weken, gewicht 3.5 kg, lengte 51 cm, BSA 0,21 m2"
                    Matches =
                        [
                            "all patients"
                            "up to 28 days"
                            "gestational age from 37 weeks"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "a preterm newborn of 10 days",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some(6N / 5N)
                    BsaInM2 = None
                    Text = "1 week, prematuren postconceptie leeftijd 31 weken, gewicht 1.2 kg"
                    Matches =
                        [
                            "all patients"
                            "gestational age under 32 weeks"
                            "post-menstrual age under 37 weeks"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = []
                }
                "an infant of 100 days with a gestational age",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some(28N / 5N)
                    BsaInM2 = None
                    Text = "3 maanden, neonaten postconceptie leeftijd 52 weken, gewicht 5.6 kg"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "gestational age from 37 weeks"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "15 years, marked as an adult",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "15 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "16 years",
                {
                    IsAdult = false
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "16 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "from 16 to 30 years"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "16 years, marked as an adult",
                {
                    IsAdult = true
                    MatchedAsAdult = true
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "16 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "adults"
                            "from 18 years, by days"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "18 years",
                {
                    IsAdult = true
                    MatchedAsAdult = false
                    WeightInKg = Some 32N
                    BsaInM2 = Some(11N / 10N)
                    Text = "18 jaar, gewicht 32 kg, lengte 140 cm, BSA 1,1 m2"
                    Matches =
                        [
                            "all patients"
                            "adults"
                            "from 18 years, by days"
                            "from 16 to 30 years"
                            "1 month to 18 years"
                            "10 to 40 kg"
                            "body surface area 1 to 1.5 m2"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "40 years, 80 kg and 180 cm",
                {
                    IsAdult = true
                    MatchedAsAdult = false
                    WeightInKg = Some 80N
                    BsaInM2 = Some 2N
                    Text = "40 jaar, gewicht 80 kg, lengte 180 cm, BSA 2 m2"
                    Matches =
                        [
                            "all patients"
                            "adults"
                            "from 18 years, by days"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "no age, marked as an adult",
                {
                    IsAdult = true
                    MatchedAsAdult = true
                    WeightInKg = None
                    BsaInM2 = None
                    Text = ""
                    Matches =
                        [
                            "all patients"
                            "adults"
                            "from 18 years, by days"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
                "no age, marked as an adult, with a weight",
                {
                    IsAdult = true
                    MatchedAsAdult = true
                    WeightInKg = Some 70N
                    BsaInM2 = None
                    Text = "gewicht 70 kg"
                    Matches =
                        [
                            "all patients"
                            "adults"
                            "from 18 years, by days"
                            "location OK"
                            "location ward"
                            "boys"
                            "girls"
                            "central line"
                            "peripheral line"
                        ]
                    NoMatchByLocationOrGender = [ "location OK"; "location ward"; "boys"; "girls" ]
                }
            ]
            |> Map.ofList


        let tests =
            testList
                "the rules read the GenCORE patient data"
                [
                    testList
                        "the results for each patient"
                        [
                            for name, dat in patients do
                                let exp = expected |> Map.find name

                                test $"is an adult: %s{name}" {
                                    dat |> FormData.isAdult |> Expect.equal "is adult" exp.IsAdult
                                }

                                test $"is matched as an adult: %s{name}" {
                                    dat
                                    |> FormData.matchedAsAdult
                                    |> Expect.equal "matched as adult" exp.MatchedAsAdult
                                }

                                test $"the patient as an adult: %s{name}" {
                                    let adult = dat |> FormData.asAdult

                                    (adult |> Core.ageInDays, adult.GestationalAge, adult.PostMenstrualAge)
                                    |> Expect.equal
                                        "18 years of 365 days, no gestational age, no post-menstrual age"
                                        (Some(days 6570), None, None)

                                    { adult with
                                        Age = dat.Age
                                        GestationalAge = dat.GestationalAge
                                        PostMenstrualAge = dat.PostMenstrualAge
                                    }
                                    |> Expect.equal "the other values stay" dat
                                }

                                test $"the adjust value: %s{name}" {
                                    FormData.adjustValue dat None |> Expect.isNone "no adjust unit"

                                    FormData.adjustValue dat (Some Units.Weight.kiloGram)
                                    |> Expect.equal
                                        "per kg"
                                        (exp.WeightInKg |> Option.map (ValueUnit.singleWithUnit Units.Weight.kiloGram))

                                    FormData.adjustValue dat (Some Units.BSA.m2)
                                    |> Expect.equal
                                        "per m2"
                                        (exp.BsaInM2 |> Option.map (ValueUnit.singleWithUnit Units.BSA.m2))
                                }

                                test $"the text: %s{name}" { dat |> FormData.toString |> Expect.equal "text" exp.Text }

                                for catName, patCat in categories do
                                    test $"the match of %s{name} with the category %s{catName}" {
                                        let matches = exp.Matches |> List.contains catName

                                        FormData.matchesCategoryWithoutLocationAndGender dat patCat
                                        |> Expect.equal "without location and gender" matches

                                        FormData.matchesCategory dat patCat
                                        |> Expect.equal
                                            "with location and gender"
                                            (matches && exp.NoMatchByLocationOrGender |> List.contains catName |> not)
                                    }
                        ]

                    test "a patient without data, or with a department alone, has no data besides the department" {
                        for dat in
                            [
                                Core.unknown
                                { Core.unknown with Department = Department.otherDepartment "ICK" }
                            ] do
                            dat |> FormData.hasDataBesidesDepartment |> Expect.isFalse "no data"
                    }

                    test "a patient with any other value has data besides the department" {
                        for dat in
                            [
                                child
                                { Core.unknown with Location = Some "OK" }
                                { Core.unknown with Gender = Male }
                                { Core.unknown with AdultMark = AdultMark.MarkableAdult true }
                                { Core.unknown with Access = [ CVL ] }
                            ] do
                            dat |> FormData.hasDataBesidesDepartment |> Expect.isTrue "data"
                    }

                    test "the values of the patient as the rules name them" {
                        let dat =
                            { child with
                                Department = Department.pediatricICU "ICK"
                                Gender = Female
                                Access = [ CVL; EnteralTube ]
                                RenalFunction = Some(RenalFunction.EGFR From30To50)
                            }

                        (dat |> FormData.department,
                         dat |> FormData.gender,
                         dat |> FormData.access,
                         dat |> FormData.renalFunction)
                        |> Expect.equal
                            "as the rules name them"
                            (Some "ICK",
                             Types.Female,
                             [ Types.CVL; Types.EnteralTube ],
                             Some(Types.RenalFunction.EGFR(Some 30, Some 50)))
                    }

                    test "every access of a patient is the access of the same name" {
                        [ PVL; CVL; EnteralTube ]
                        |> List.map AccessDevice.ofPatient
                        |> Expect.equal "the three accesses" [ Types.PVL; Types.CVL; Types.EnteralTube ]
                    }

                    test "an eGFR band is the pair of its bounds" {
                        [ Above50; From30To50; From10To30; UpTo10 ]
                        |> List.map (EGFR >> FormRenalFunction.ofPatient)
                        |> Expect.equal
                            "the four bands"
                            [
                                Types.EGFR(Some 50, None)
                                Types.EGFR(Some 30, Some 50)
                                Types.EGFR(Some 10, Some 30)
                                Types.EGFR(None, Some 10)
                            ]
                    }

                    test "a kind of dialysis is the kind of the same name" {
                        [ IntermittentHemodialysis; ContinuousHemodialysis; PeritonealDialysis ]
                        |> List.map FormRenalFunction.ofPatient
                        |> Expect.equal
                            "the three kinds"
                            [
                                Types.IntermittentHemodialysis
                                Types.ContinuousHemodialysis
                                Types.PeritonealDialysis
                            ]
                    }

                    test "a patient without a known gender matches the rules for any gender" {
                        [ Male; Female; UnknownGender ]
                        |> List.map FormGender.ofPatient
                        |> Expect.equal "the three genders" [ Types.Male; Types.Female; Types.AnyGender ]
                    }
                ]


    module PatientTests =

        open Expecto
        open Expecto.Flip
        open Informedica.Utils.Lib.BCL
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib

        let tests =
            testList
                "Patient"
                [
                    test "a patient has data besides the department only when more than the department is set" {
                        [
                            TestPatient.unknown
                            TestPatient.unknown |> TestPatient.withDepartment (Some "ICK")
                            TestPatient.unknown |> TestPatient.withWeightInKg 5N
                            TestPatient.unknown
                            |> TestPatient.withDepartment (Some "ICK")
                            |> TestPatient.withGender CoreGender.Male
                        ]
                        |> List.map PatientData.hasDataBesidesDepartment
                        |> Expect.equal "none, none, a weight, a gender" [ false; false; true; true ]
                    }
                ]


    module PatientDtoTests =

        open Expecto
        open Expecto.Flip
        open Informedica.Utils.Lib.BCL
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib


        module Fixtures =

            /// A ten-year-old, weight and height measured, on a PVL.
            let child =
                TestPatient.unknown
                |> TestPatient.withDepartment (Some "ICK")
                |> TestPatient.withGender CoreGender.Male
                |> TestPatient.withAgeInDays 3650
                |> TestPatient.withWeightInKg 32N
                |> TestPatient.withHeightInCm 140N
                |> TestPatient.withAccess [ CoreAccess.PVL ]

            /// No age, but a measured weight and height.
            let measuredOnly =
                TestPatient.unknown
                |> TestPatient.withWeightInKg 70N
                |> TestPatient.withHeightInCm 175N


        let tests =
            testList
                "Patient minimum data and string forms"
                [
                    testList
                        "the minimum data"
                        [
                            test "an age alone is a patient" {
                                TestPatient.unknown
                                |> TestPatient.withAgeInDays 3650
                                |> CorePatientData.checkMinimumData
                                |> Result.isOk
                                |> Expect.isTrue "a patient"
                            }

                            test "a measured weight and height without an age is a patient" {
                                Fixtures.measuredOnly
                                |> CorePatientData.checkMinimumData
                                |> Result.isOk
                                |> Expect.isTrue "a patient"
                            }

                            test "an estimated weight without an age is no patient" {
                                Fixtures.measuredOnly
                                |> TestPatient.withEstimatedWeightInKg 70N
                                |> CorePatientData.checkMinimumData
                                |> Expect.equal
                                    "below the minimum data"
                                    (Error PatientDataError.NoAgeOrMeasuredWeightAndHeight)
                            }

                            test "the empty patient is no patient" {
                                TestPatient.unknown
                                |> CorePatientData.checkMinimumData
                                |> Expect.equal
                                    "below the minimum data"
                                    (Error PatientDataError.NoAgeOrMeasuredWeightAndHeight)
                            }
                        ]
                ]


    /// An enteral tube as an access device: a patient's rules do not change by it, and the
    /// string forms carry it.
    module AccessDeviceTests =

        open Expecto
        open Expecto.Flip
        open Informedica.Utils.Lib.BCL
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib


        let tests =
            testList
                "an enteral tube as access"
                [
                    test "the check on every venous row: any access takes all, no access takes all, else among" {
                        for rule in [ PVL; CVL ] do
                            VenousAccess.check rule [] |> Expect.isTrue $"{rule}: no access recorded"
                            VenousAccess.check rule [ rule ] |> Expect.isTrue $"{rule}: the same"
                            VenousAccess.check rule [ PVL; CVL ] |> Expect.isTrue $"{rule}: among both"

                        VenousAccess.check PVL [ CVL ] |> Expect.isFalse "a PVL rule, CVL only"
                        VenousAccess.check CVL [ PVL ] |> Expect.isFalse "a CVL rule, PVL only"

                        for patient in [ []; [ PVL ]; [ CVL ]; [ PVL; CVL ] ] do
                            VenousAccess.check AnyAccess patient
                            |> Expect.isTrue $"any access for {patient}"
                    }

                    test "a tube on the patient matches what a venous access matched, and no venous rule by itself" {
                        VenousAccess.check PVL [ PVL; EnteralTube ]
                        |> Expect.isTrue "a PVL rule, PVL and tube"

                        VenousAccess.check CVL [ PVL; EnteralTube ]
                        |> Expect.isFalse "a CVL rule, PVL and tube"

                        VenousAccess.check PVL [ EnteralTube ] |> Expect.isFalse "a PVL rule, tube only"
                        VenousAccess.check CVL [ EnteralTube ] |> Expect.isFalse "a CVL rule, tube only"

                        VenousAccess.check AnyAccess [ EnteralTube ]
                        |> Expect.isTrue "any access, tube only"
                    }

                    test "a PVL patient matches the same categories with a tube as without" {
                        let categories =
                            [
                                { PatientCategory.empty with Access = PVL }
                                { PatientCategory.empty with Access = CVL }
                                { PatientCategory.empty with Access = AnyAccess }
                            ]

                        let matches access =
                            let pat = PatientDtoTests.Fixtures.child |> TestPatient.withAccess access

                            categories |> List.map (PatientData.matchesCategoryWithoutLocationAndGender pat)

                        matches [ CoreAccess.PVL ]
                        |> Expect.equal "PVL: the PVL and any categories" [ true; false; true ]

                        matches [ CoreAccess.PVL; CoreAccess.EnteralTube ]
                        |> Expect.equal "PVL and a tube: the same" [ true; false; true ]

                        matches [ CoreAccess.EnteralTube ]
                        |> Expect.equal "a tube only: the any category" [ false; false; true ]
                    }

                    test "the condition of a solution rule names its access, the tube included" {
                        let rule access : SolutionRule =
                            {
                                Id = HashId.empty
                                DataId = RuleDataId.empty
                                SourceText = ""
                                GPKs = [||]
                                HPKs = [||]
                                ShelfLife = None
                                StorageCondition = ""
                                MinPh = None
                                MaxPh = None
                                SameLine = [||]
                                NotSameLine = [||]
                                Notes = ""
                                PrepText = ""
                                AdminText = ""
                                Generic = "paracetamol"
                                Form = None
                                Route = "iv"
                                Indication = None
                                DoseType = NoDoseType
                                PatientCategory = { PatientCategory.empty with Access = access }
                                Dose = MinMax.empty
                                AdjustUnit = None
                                Diluents = [||]
                                SolutionLimit = SolutionRule.SolutionLimit.empty
                                DilutionLimits = [||]
                            }

                        let condition access = rule access |> SolutionRule.Print.condition false

                        condition EnteralTube |> Expect.equal "a tube" "sonde"
                        condition CVL |> Expect.equal "central" "centraal"
                        condition PVL |> Expect.equal "peripheral" "perifeer"
                        condition AnyAccess |> Expect.equal "any access, no word" ""
                    }

                    test "the string forms round-trip, the tube included" {
                        for a in [ PVL; CVL; EnteralTube; AnyAccess ] do
                            a
                            |> AccessDevice.toString
                            |> AccessDevice.tryFromString
                            |> Expect.equal $"{a} for the Dto" (Some a)

                        "tube" |> AccessDevice.tryFromString |> Expect.equal "not the Dto's word" None
                    }
                ]


    /// The department in the dose filter: a patient without one takes a rule of any
    /// department, a patient with one takes its department's rules and the rules for any.
    module DepartmentTests =

        open Expecto
        open Expecto.Flip
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib


        let filterFor department : DoseFilter =
            {
                Indication = None
                Generic = None
                Form = None
                Route = None
                DoseType = None
                Diluent = None
                Components = ComponentSelection.AllComponents
                PatientData = PatientDtoTests.Fixtures.child |> TestPatient.withDepartment department
            }


        let patientFor department =
            PatientDtoTests.Fixtures.child |> TestPatient.withDepartment department


        let categories =
            [
                "ICK", { PatientCategory.empty with Department = Some "ICK" }
                "NICU", { PatientCategory.empty with Department = Some "NICU" }
                "any", PatientCategory.empty
            ]


        let reconstitutionFor department : Reconstitution =
            {
                GPK = "1"
                Route = "iv"
                Location = None
                Department = department
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                SolventVolume = Units.Volume.milliLiter |> ValueUnit.singleWithValue 10N
                ExpansionVolume = None
                Solvent = "NaCl 0,9%"
                ShelfLife = None
                Notes = None
            }


        let reconstitutions = categories |> List.map (fun (_, cat) -> reconstitutionFor cat.Department)


        /// The four patient-side matchers, each over the three categories for a patient's
        /// department: ICK, NICU, any.
        let matchers =
            [
                "PatientData.matchesCategory",
                fun dep ->
                    categories
                    |> List.map (fun (_, cat) -> cat |> PatientData.matchesCategory (patientFor dep))
                "PatientData.matchesCategoryWithoutLocationAndGender",
                fun dep ->
                    categories
                    |> List.map (fun (_, cat) ->
                        cat |> PatientData.matchesCategoryWithoutLocationAndGender (patientFor dep)
                    )
                "Reconstitution.matches",
                fun dep -> reconstitutions |> List.map (Product.Reconstitution.matches [||] None dep None)
            ]


        let tests =
            testList
                "the department"
                [
                    testList
                        "the predicate"
                        [
                            test "a rule that names no department is a rule for everybody" {
                                PatientCategory.departmentMatches None None |> Expect.isTrue "no department"
                                PatientCategory.departmentMatches None (Some "ICK") |> Expect.isTrue "ICK"
                            }

                            test "a patient with no department matches no rule that names one" {
                                PatientCategory.departmentMatches (Some "ICK") None |> Expect.isFalse "ICK"
                            }

                            test "a patient with a department matches the rules that name it, apart from capitals" {
                                PatientCategory.departmentMatches (Some "ICK") (Some "ICK")
                                |> Expect.isTrue "ICK"
                                PatientCategory.departmentMatches (Some "ICK") (Some "NEO")
                                |> Expect.isFalse "NEO"
                                PatientCategory.departmentMatches (Some "ICK") (Some "ick")
                                |> Expect.isTrue "ick"
                            }

                            test "two categories share a patient when the departments are equal apart from capitals" {
                                let category dep = { PatientCategory.empty with Department = dep }

                                PatientCategory.canShare (category (Some "ICK")) (category (Some "ick"))
                                |> Expect.isTrue "ICK and ick"
                                PatientCategory.canShare (category (Some "ICK")) (category (Some "NEO"))
                                |> Expect.isFalse "ICK and NEO"
                                PatientCategory.canShare (category (Some "ICK")) (category None)
                                |> Expect.isTrue "ICK and none"
                            }
                        ]

                    testList
                        "the four matchers follow it"
                        [
                            for name, matches in matchers do
                                testList
                                    name
                                    [
                                        test
                                            "a patient without a department matches the rules for any, and no rule that names one" {
                                            matches None |> Expect.equal "any alone" [ false; false; true ]
                                        }

                                        test "a patient with a department matches its own and the rules for any" {
                                            matches (Some "ICK")
                                            |> Expect.equal "ICK and any, not NICU" [ true; false; true ]

                                            matches (Some "NICU")
                                            |> Expect.equal "NICU and any, not ICK" [ false; true; true ]
                                        }
                                    ]
                        ]

                    testList
                        "what is left as it is"
                        [
                            test "a reconstitution still asks for the route when one is given" {
                                reconstitutionFor None
                                |> Product.Reconstitution.matches [||] None None (Some "oraal")
                                |> Expect.isFalse "iv is not oraal"
                            }
                        ]
                ]


    /// The location: a rule that names no location is a rule for every patient, a rule that names one is a
    /// rule for the patients at that location only.
    module LocationTests =

        open Expecto
        open Expecto.Flip
        open Informedica.GenForm.Lib


        let locations = [ None; Some "UMCU"; Some "AMC" ]


        let patientAt location = { TestPatient.unknown with Location = location }


        let tests =
            testList
                "the location"
                [
                    test "a rule that names no location is a rule for every patient" {
                        locations
                        |> List.map (PatientCategory.locationMatches None)
                        |> Expect.equal "every patient" [ true; true; true ]
                    }

                    test "a rule that names a location is a rule for the patients at that location only" {
                        locations
                        |> List.map (PatientCategory.locationMatches (Some "UMCU"))
                        |> Expect.equal "UMCU only" [ false; true; false ]
                    }

                    test "a dose rule that names a location matches the patients at that location only" {
                        locations
                        |> List.map (fun loc ->
                            { PatientCategory.empty with Location = Some "UMCU" }
                            |> PatientData.matchesCategory (patientAt loc)
                        )
                        |> Expect.equal "UMCU only" [ false; true; false ]
                    }

                    test "a location is compared apart from capitals and surrounding spaces" {
                        [ Some "UMCU"; Some "umcu"; Some " UMCU "; Some "AMC" ]
                        |> List.map (PatientCategory.locationMatches (Some "UMCU"))
                        |> Expect.equal "UMCU, umcu and UMCU with spaces, not AMC" [ true; true; true; false ]
                    }

                    test "a reconstitution that names a location applies at that location only" {
                        locations
                        |> List.map (fun loc -> Product.matchesSetting [||] loc None None "iv" (Some "UMCU") None)
                        |> Expect.equal "UMCU only" [ false; true; false ]
                    }
                ]


    /// The age and weight ranges of a reconstitution, matched against the patient.
    module ReconstitutionPatientTests =

        open Expecto
        open Expecto.Flip
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib


        let mL = Units.Volume.milliLiter


        let mmolPerMl = Units.Molar.milliMole |> ValueUnit.per mL


        let mgPerMl = Units.Mass.milliGram |> ValueUnit.per mL


        let unknown = TestPatient.unknown


        let neonate = unknown |> TestPatient.withAgeInDays 10


        /// A patient of 17 years, about 6300 days, marked as an adult.
        let markedSeventeen = unknown |> TestPatient.withAgeInDays 6300 |> TestPatient.markedAsAdult


        /// A reconstitution with 10 mL water for every patient.
        let reconstitution: Reconstitution =
            {
                GPK = "1"
                Route = "iv"
                Location = None
                Department = None
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                SolventVolume = 10N |> ValueUnit.singleWithUnit mL
                ExpansionVolume = None
                Solvent = "water"
                ShelfLife = None
                Notes = None
            }


        /// A reconstitution for a patient younger than 28 days.
        let forNeonate = { reconstitution with MaxAge = Some 28N }


        /// A reconstitution from a weight of 1000 g up to 3000 g.
        let lowWeight =
            { reconstitution with
                MinWeight = Some 1000N
                MaxWeight = Some 3000N
            }


        /// A powder of 100 mg/mL with 1 mmol/mL sodium, reconstituted in 10 mL before 28 days and in 5 mL from
        /// 28 days.
        let powder: ProductComponent =
            {
                GPK = "1"
                ATC = ""
                MainGroup = ""
                SubGroup = ""
                Generic = "antibioticum"
                TallMan = ""
                Synonyms = [||]
                ProductLabels = []
                Label = "antibioticum"
                Form = "poeder voor injectievloeistof"
                Routes = [| "iv" |]
                FormQuantities = 1N |> ValueUnit.singleWithUnit mL
                FormUnit = mL
                RequiresReconstitution = true
                Reconstitution =
                    [|
                        forNeonate
                        { reconstitution with
                            MinAge = Some 28N
                            SolventVolume = 5N |> ValueUnit.singleWithUnit mL
                        }
                    |]
                    |> Array.map (Product.ProductReconstitution.create [||])
                Predilution = None
                Divisible = None
                Substances =
                    [|
                        {
                            Name = "antibioticum"
                            Concentration = 100N |> ValueUnit.singleWithUnit mgPerMl |> Some
                            MolarConcentration = None
                        }
                        {
                            Name = "natrium"
                            Concentration = None
                            MolarConcentration = 1N |> ValueUnit.singleWithUnit mmolPerMl |> Some
                        }
                    |]
                TradeProducts = []
            }


        /// Reconstitutes the powder for the patient; the empty route is not checked.
        let reconstituteFor pat =
            powder
            |> Product.reconstitute [||] None None (Product.Reconstitution.matchesPatient pat) ""


        let tests =
            testList
                "a reconstitution for the patient"
                [
                    testList
                        "Reconstitution.matchesPatient"
                        [
                            test "a reconstitution without ranges applies to a patient with nothing known" {
                                reconstitution
                                |> Product.Reconstitution.matchesPatient unknown
                                |> Expect.isTrue "applies"
                            }

                            test "a neonate of 10 days is in the age range" {
                                forNeonate
                                |> Product.Reconstitution.matchesPatient neonate
                                |> Expect.isTrue "applies"
                            }

                            test "a patient of 28 days is not in the age range, the maximum is exclusive" {
                                forNeonate
                                |> Product.Reconstitution.matchesPatient (unknown |> TestPatient.withAgeInDays 28)
                                |> Expect.isFalse "does not apply"
                            }

                            test "a patient without an age does not match an age range" {
                                forNeonate
                                |> Product.Reconstitution.matchesPatient unknown
                                |> Expect.isFalse "does not apply"
                            }

                            test "a patient of 2 kg is in the weight range of 1000 g up to 3000 g" {
                                lowWeight
                                |> Product.Reconstitution.matchesPatient (unknown |> TestPatient.withWeightInKg 2N)
                                |> Expect.isTrue "applies"
                            }

                            test "a patient of 3 kg is not in the weight range of 1000 g up to 3000 g" {
                                lowWeight
                                |> Product.Reconstitution.matchesPatient (unknown |> TestPatient.withWeightInKg 3N)
                                |> Expect.isFalse "does not apply"
                            }

                            test "a patient without a weight does not match a weight range" {
                                lowWeight
                                |> Product.Reconstitution.matchesPatient unknown
                                |> Expect.isFalse "does not apply"
                            }

                            test "a marked patient of 17 years matches a range from 6400 days as an adult" {
                                { reconstitution with MinAge = Some 6400N }
                                |> Product.Reconstitution.matchesPatient markedSeventeen
                                |> Expect.isTrue "applies"
                            }

                            test "a marked patient of 17 years does not match a range with a maximum age" {
                                { reconstitution with MaxAge = Some 6574N }
                                |> Product.Reconstitution.matchesPatient markedSeventeen
                                |> Expect.isFalse "does not apply"
                            }

                            test "a marked patient without an age matches a range from 6400 days as an adult" {
                                { reconstitution with MinAge = Some 6400N }
                                |> Product.Reconstitution.matchesPatient (unknown |> TestPatient.markedAsAdult)
                                |> Expect.isTrue "applies"
                            }
                        ]

                    testList
                        "Product.reconstitute"
                        [
                            test "a neonate gets the reconstitution in 10 mL" {
                                reconstituteFor neonate
                                |> fst
                                |> Array.map _.FormQuantities
                                |> Expect.equal "10 mL" [| 10N |> ValueUnit.singleWithUnit mL |]
                            }

                            test "a patient of 1 year gets the reconstitution in 5 mL" {
                                reconstituteFor (unknown |> TestPatient.withAgeInDays 365)
                                |> fst
                                |> Array.map _.FormQuantities
                                |> Expect.equal "5 mL" [| 5N |> ValueUnit.singleWithUnit mL |]
                            }

                            test "a patient without an age gets no reconstitution and a warning" {
                                let prods, warns = reconstituteFor unknown

                                prods |> Expect.isEmpty "no products"
                                warns |> Expect.isNonEmpty "a warning"
                            }

                            test "the concentration and the molar concentration are divided by 10 mL" {
                                reconstituteFor neonate
                                |> fst
                                |> Array.collect _.Substances
                                |> Array.map (fun s -> s.Concentration, s.MolarConcentration)
                                |> Expect.equal
                                    "10 mg/mL and 1/10 mmol/mL"
                                    [|
                                        10N |> ValueUnit.singleWithUnit mgPerMl |> Some, None
                                        None, 1N / 10N |> ValueUnit.singleWithUnit mmolPerMl |> Some
                                    |]
                            }
                        ]
                ]


    /// The substances of the solvent, added to a reconstituted product.
    module SolventSubstanceTests =

        open Expecto
        open Expecto.Flip
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib
        open ReconstitutionPatientTests


        let mmol n = n |> ValueUnit.singleWithUnit mmolPerMl |> Some


        /// A substance in mmol/mL, with the same concentration and molar concentration, as the Formulary
        /// gives it.
        let molar name n : SubstanceItem =
            {
                Name = name
                Concentration = mmol n
                MolarConcentration = mmol n
            }


        /// The parenteral products water, without substances, and NaCl 0,9%, with 0.155 mmol/mL natrium and
        /// chloor.
        let parenterals =
            [|
                { powder with
                    Generic = "water"
                    Substances = [||]
                }
                { powder with
                    Generic = "NaCl 0,9%"
                    Substances = [| molar "natrium" (155N / 1000N); molar "chloor" (155N / 1000N) |]
                }
            |]


        let antibiotic = powder.Substances[0]


        /// The powder with the substances, reconstituted in 10 mL of the solvent for every patient.
        let reconstituted substs solvent (expansion: ValueUnit option) =
            let r =
                { reconstitution with
                    Solvent = solvent
                    ExpansionVolume = expansion
                }

            { powder with
                Substances = substs
                Reconstitution = [| r |] |> Array.map (Product.ProductReconstitution.create parenterals)
            }
            |> Product.reconstitute [||] None None (fun _ -> true) ""
            |> fst
            |> Array.collect _.Substances
            |> Array.map (fun s -> s.Name, s.Concentration, s.MolarConcentration)


        let onlyNatrium = Array.filter (fun (n, _, _) -> n = "natrium")


        let tests =
            testList
                "the substances of the solvent"
                [
                    test "ProductReconstitution.create finds NaCl 0,9% ignoring case" {
                        { reconstitution with Solvent = "nacl 0,9%" }
                        |> Product.ProductReconstitution.create parenterals
                        |> _.SolventSubstances
                        |> Array.map _.Name
                        |> Expect.equal "natrium and chloor" [| "natrium"; "chloor" |]
                    }

                    test "ProductReconstitution.create gives no substances for an unknown solvent" {
                        { reconstitution with Solvent = "unknown" }
                        |> Product.ProductReconstitution.create parenterals
                        |> _.SolventSubstances
                        |> Expect.isEmpty "no substances"
                    }

                    test "ProductReconstitution.create keeps the rule" {
                        let rule = { reconstitution with Solvent = "NaCl 0,9%" }

                        rule
                        |> Product.ProductReconstitution.create parenterals
                        |> _.Rule
                        |> Expect.equal "the rule" rule
                    }

                    test "each reconstituted product holds only the reconstitution it was made with" {
                        { powder with
                            Reconstitution =
                                [| reconstitution; { reconstitution with Solvent = "NaCl 0,9%" } |]
                                |> Array.map (Product.ProductReconstitution.create parenterals)
                        }
                        |> Product.reconstitute [||] None None (fun _ -> true) ""
                        |> fst
                        |> Array.map (_.Reconstitution >> Array.map _.Rule.Solvent)
                        |> Expect.equal "water and NaCl 0,9%" [| [| "water" |]; [| "NaCl 0,9%" |] |]
                    }

                    test "a product that requires no reconstitution is returned unchanged" {
                        let prod = { powder with RequiresReconstitution = false }

                        prod
                        |> Product.reconstitute [||] None None (fun _ -> true) ""
                        |> fst
                        |> Expect.equal "the product" [| prod |]
                    }

                    test "water adds no substances" {
                        reconstituted [| antibiotic |] "water" None
                        |> Array.map (fun (n, _, _) -> n)
                        |> Expect.equal "the antibiotic only" [| "antibioticum" |]
                    }

                    test "10 mL NaCl 0,9% without expansion gives 0.155 mmol/mL natrium and chloor" {
                        reconstituted [| antibiotic |] "NaCl 0,9%" None
                        |> Expect.equal
                            "the antibiotic, natrium and chloor"
                            [|
                                "antibioticum", 10N |> ValueUnit.singleWithUnit mgPerMl |> Some, None
                                "natrium", mmol (155N / 1000N), mmol (155N / 1000N)
                                "chloor", mmol (155N / 1000N), mmol (155N / 1000N)
                            |]
                    }

                    test "an expansion volume of 2 mL divides the solvent substances by 12 mL" {
                        reconstituted [| antibiotic |] "NaCl 0,9%" (2N |> ValueUnit.singleWithUnit mL |> Some)
                        |> onlyNatrium
                        |> Expect.equal
                            "0.155 * 10 / 12 mmol/mL"
                            [| "natrium", mmol (155N / 1200N), mmol (155N / 1200N) |]
                    }

                    test "a natrium in mg/mL of the product is not added to the natrium in mmol/mL of the solvent" {
                        let mgNatrium =
                            { molar "natrium" 1N with
                                Concentration = 23N |> ValueUnit.singleWithUnit mgPerMl |> Some
                                MolarConcentration = None
                            }

                        // 23 mg in 10 mL gives 2.3 mg/mL; the molar concentration comes from the solvent only
                        reconstituted [| antibiotic; mgNatrium |] "NaCl 0,9%" None
                        |> onlyNatrium
                        |> Expect.equal
                            "2.3 mg/mL and 0.155 mmol/mL"
                            [|
                                "natrium", 23N / 10N |> ValueUnit.singleWithUnit mgPerMl |> Some, mmol (155N / 1000N)
                            |]
                    }

                    test "the natrium of the product and of the solvent are added up" {
                        // 1 mmol natrium in the vial, in 10 mL, gives 0.1 mmol/mL, plus 0.155 mmol/mL
                        reconstituted [| antibiotic; molar "natrium" 1N |] "NaCl 0,9%" None
                        |> onlyNatrium
                        |> Expect.equal "0.255 mmol/mL" [| "natrium", mmol (255N / 1000N), mmol (255N / 1000N) |]
                    }
                ]


    /// The filter options of a set of prescription rules, and the warning when no rule matches a dose filter.
    module FilterOptionsTests =


        let doseRules =
            lazy (DoseRuleProductTests.buildRules [| DoseRuleProductTests.formRow; DoseRuleProductTests.brandRow |])


        let prescriptionRules () =
            doseRules.Value
            |> Array.map (fun dr ->
                {
                    PatientData = PatientDtoTests.Fixtures.child
                    DoseRule = dr
                    SolutionRules = [||]
                    RenalRules = [||]
                }
            )


        let tests =
            testList
                "FilterOptions"
                [
                    test "no prescription rules give no options" {
                        [||]
                        |> PrescriptionRule.filterOptions
                        |> Expect.equal "all five options are empty" PrescriptionRule.emptyFilterOptions
                    }

                    test "the options are the projections of the rules" {
                        let prs = prescriptionRules ()
                        let opts = prs |> PrescriptionRule.filterOptions

                        opts.Generics |> Expect.isNonEmpty "the fixture rules have generics"
                        opts.Indications
                        |> Expect.equal "indications" (prs |> PrescriptionRule.indications)
                        opts.Generics |> Expect.equal "generics" (prs |> PrescriptionRule.generics)
                        opts.Routes |> Expect.equal "routes" (prs |> PrescriptionRule.routes)
                        opts.Forms |> Expect.equal "forms" (prs |> PrescriptionRule.forms)
                        opts.DoseTypes |> Expect.equal "dose types" (prs |> PrescriptionRule.doseTypes)
                    }

                    test "the warning names generic, route and form, and a dash for each one not set" {
                        { DepartmentTests.filterFor None with Generic = Some "paracetamol" }
                        |> Api.noRulesWarning
                        |> Expect.equal
                            "generic named, route and form not set"
                            (Warning(
                                MessageContent.create MessageKind.NoPrescriptionRules [ "paracetamol"; "-"; "-" ] ""
                            ))
                    }
                ]


    module PatientCategoryTests =


        let tests =
            testList
                "PatientCategory"
                [
                    let filter = Filter.doseFilter

                    let patCat =
                        {
                            Location = None
                            Department = None
                            Gender = AnyGender
                            Age = MinMax.empty |> AbsoluteAge
                            Weight = MinMax.empty
                            BSA = MinMax.empty
                            GestAge = MinMax.empty
                            PMAge = MinMax.empty
                            Access = AnyAccess
                        }

                    test "an empty filter and empty patient category" {
                        patCat
                        |> PatientData.matchesCategory filter.PatientData
                        |> Expect.isTrue "should return true"
                    }

                    test "an empty filter and patient category with female gender" {
                        { patCat with Gender = Female }
                        |> PatientData.matchesCategory filter.PatientData
                        |> Expect.isFalse "should return false"
                    }

                    test "a filter with female gender and patient category with female gender" {
                        { patCat with Gender = Female }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withGender CoreGender.Female)
                        |> Expect.isTrue "should return true"
                    }

                    test "a filter with female gender and patient category with no gender" {
                        { patCat with Gender = AnyGender }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withGender CoreGender.Female)
                        |> Expect.isTrue "should return true"
                    }

                    let years n = n |> ValueUnit.singleWithUnit Units.Time.year

                    let adults = { patCat with Age = IsAdult }

                    let aged age =
                        match age with
                        | Some age -> TestPatient.unknown |> TestPatient.withAge age
                        | None -> TestPatient.unknown

                    test "the adult threshold is the domain's eighteen years, in days as a patient's age is written" {
                        Utils.ValueUnit.ageAdult
                        |> ValueUnit.convertTo Units.Time.day
                        |> ValueUnit.getValue
                        |> Expect.equal "eighteen times 365" [| 6570N |]
                    }

                    let inDays n =
                        n |> BigRational.fromInt |> ValueUnit.singleWithUnit Units.Time.day

                    // The post-menstrual age is the age plus the gestational age.
                    let neonate age gestAge =
                        let set f value pat =
                            value |> Option.map (fun v -> pat |> f v) |> Option.defaultValue pat

                        TestPatient.unknown
                        |> set TestPatient.withAgeInDays age
                        |> set TestPatient.withGestationalAgeInDays gestAge

                    let pmaRule =
                        { patCat with
                            PMAge =
                                { MinMax.empty with
                                    Min = Some(Inclusive(inDays 214))
                                    Max = Some(Exclusive(inDays 220))
                                }
                        }

                    let matches rule pat = rule |> PatientData.matchesCategory pat

                    test "a post-menstrual age rule matches the patient's exact post-menstrual age" {
                        [ neonate (Some 14) (Some 201); neonate (Some 14) (Some 199) ]
                        |> List.map (matches pmaRule)
                        |> Expect.equal "215 days in, 213 days out" [ true; false ]
                    }

                    test "a patient without a post-menstrual age matches no post-menstrual age rule" {
                        neonate (Some 14) None
                        |> matches pmaRule
                        |> Expect.isFalse "no post-menstrual age, no match"
                    }

                    test "a patient without a gestational age matches no gestational age rule" {
                        let gestRule = { patCat with GestAge = { MinMax.empty with Min = Some(Inclusive(inDays 259)) } }

                        [ neonate (Some 14) None; neonate (Some 14) (Some 266) ]
                        |> List.map (matches gestRule)
                        |> Expect.equal "no gestational age out, 38 weeks in" [ false; true ]
                    }

                    test "a patient without an age matches no gestational or post-menstrual age rule, in both filters" {
                        let gestRule = { patCat with GestAge = { MinMax.empty with Min = Some(Inclusive(inDays 259)) } }

                        let noAge = neonate None None

                        [
                            noAge |> matches gestRule
                            noAge |> matches pmaRule
                            PatientData.matchesCategoryWithoutLocationAndGender noAge gestRule
                            PatientData.matchesCategoryWithoutLocationAndGender noAge pmaRule
                        ]
                        |> Expect.allEqual "no match" false
                    }

                    test "a patient without a post-menstrual age matches a rule without a post-menstrual age range" {
                        let neonatal =
                            { patCat with Age = { MinMax.empty with Max = Some(Inclusive(inDays 28)) } |> AbsoluteAge }

                        neonate (Some 14) None |> matches neonatal |> Expect.isTrue "matches"
                    }

                    test "printAge prints an age in days in its largest unit" {
                        [ 1; 13; 60; 400 ]
                        |> List.map (inDays >> PatientCategory.printAge)
                        |> Expect.equal "day, weeks, months, year" [ "1 dag"; "1 week"; "2 maanden"; "1 jaar" ]
                    }

                    test "printDaysToWeeks prints whole weeks" {
                        inDays 265
                        |> PatientCategory.printDaysToWeeks
                        |> Expect.equal "37 weeks" "37 weken"
                    }

                    test
                        "a patient entered as eighteen, 6570 days by the contract model, is an adult; a day less is not" {
                        let days n = n |> ValueUnit.singleWithUnit Units.Time.day

                        (adults |> PatientData.matchesCategory (aged (Some(days 6570N))),
                         adults |> PatientData.matchesCategory (aged (Some(days 6569N))))
                        |> Expect.equal "the threshold day in, the day before out" (true, false)
                    }

                    test "an adult rule matches a patient of eighteen and over" {
                        [ 18N; 40N; 90N ]
                        |> List.map (fun y -> adults |> PatientData.matchesCategory (aged (Some(years y))))
                        |> Expect.allEqual "all adults" true
                    }

                    test "an adult rule matches no child" {
                        [ 0N; 1N; 10N; 17N ]
                        |> List.map (fun y -> adults |> PatientData.matchesCategory (aged (Some(years y))))
                        |> Expect.allEqual "no child" false
                    }

                    test "an adult rule does not match a patient with no age" {
                        adults
                        |> PatientData.matchesCategory (aged None)
                        |> Expect.isFalse "unknown is not an adult"
                    }

                    test "a rule with no age bound still matches a patient with no age" {
                        patCat |> PatientData.matchesCategory (aged None) |> Expect.isTrue "everyone"
                    }

                    test "an adult rule and a children's rule ending at the threshold never both match one patient" {
                        // whether the two overlap is the sheet's to decide: a children's rule
                        // whose top is the threshold day, exclusive, hands over on that day, and
                        // one whose top is written in the year unit reaches four days past it
                        let children =
                            { patCat with
                                Age =
                                    { MinMax.empty with
                                        Min = Some(Inclusive(years 0N))
                                        Max = Some(Exclusive Utils.ValueUnit.ageAdult)
                                    }
                                    |> AbsoluteAge
                            }

                        let days n = n |> ValueUnit.singleWithUnit Units.Time.day

                        let both age =
                            let f = aged (Some age)
                            adults |> PatientData.matchesCategory f, children |> PatientData.matchesCategory f

                        [ years 0N; years 5N; years 17N; days 6569N; days 6570N; days 6571N; years 30N ]
                        |> List.map both
                        |> Expect.equal
                            "one of the two, never both, never neither"
                            [
                                false, true
                                false, true
                                false, true
                                false, true
                                true, false
                                true, false
                                true, false
                            ]
                    }

                    test "an adult rule prints as adults, and one with no age bound as nothing" {
                        adults |> PatientCategory.toString |> Expect.equal "volwassenen" "volwassenen"
                        patCat |> PatientCategory.toString |> Expect.equal "nothing" ""
                    }

                    test "an empty filter and a patient category with a max age of 7" {
                        { patCat with
                            Age =
                                { MinMax.empty with
                                    Max = 7N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory filter.PatientData
                        |> Expect.isFalse "should return false"
                    }

                    test "a filter with age 5 and a patient category with a max age of 7" {
                        { patCat with
                            Age =
                                { MinMax.empty with
                                    Max = 7N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withAgeInDays 5)
                        |> Expect.isTrue "should return true"
                    }

                    test "a filter with age 5 and a patient category with a min age of 1 week" {
                        { patCat with
                            Age =
                                { MinMax.empty with
                                    Min = 1N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withAgeInDays 5)
                        |> Expect.isFalse "should return false"
                    }

                    test "a filter with age 5 and a patient category with a min age of 3 and max age of 7" {
                        { patCat with
                            Age =
                                {
                                    Min = 5N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 7N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withAgeInDays 5)
                        |> Expect.isTrue "should return true"
                    }

                    test
                        "a filter with age 5 with a patient category with a min age of 3 and max age of 7 and gender female" {
                        { patCat with
                            Gender = Female
                            Age =
                                {
                                    Min = 5N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 7N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (TestPatient.unknown |> TestPatient.withAgeInDays 5)
                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 5, gender female with a patient category with a min age of 3 and max age of 7 and gender female" {
                        { patCat with
                            Gender = Female
                            Age =
                                {
                                    Min = 5N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 7N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withGender CoreGender.Female
                            |> TestPatient.withAgeInDays 5
                        )
                        |> Expect.isTrue "should return true"
                    }

                    test "a filter with age 0 and gestational age 30 weeks with an empty patient category" {
                        patCat
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (30 * 7)
                        )
                        |> Expect.isTrue "should return true"
                    }

                    test "a filter with age 0 and gestational age 30 weeks with a patient category with min age = 0" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = None
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (30 * 7)
                        )
                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 0 and gestational age 28 weeks, weight = 1.15 kg, height = 46 cm, with a patient category with min age = 0" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = None
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (28 * 7)
                            |> TestPatient.withWeightInKg (115N / 100N)
                            |> TestPatient.withHeightInCm 45N
                        )
                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 0 and gestational age 30 weeks with a patient category with a min age of 0 and max age of 28 and gestational age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            GestAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (30 * 7)
                        )
                        |> Expect.isTrue "should return true"
                    }

                    test
                        "a filter with age 0 and gestational age 37 weeks with a patient category with a min age of 0 and max age of 28 and gestational age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            GestAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (33 * 7)
                        )
                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 8 and gestational age 27 weeks with a patient category with a min age of 0 and max age of 28 and gestational age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            GestAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 8
                            |> TestPatient.withGestationalAgeInDays (27 * 7)
                        )
                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 0 and gestational age 30 weeks with a patient category with a min age of 0 and max age of 28 and pm age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            PMAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (30 * 7)
                        )

                        |> Expect.isTrue "should return true"
                    }

                    test
                        "a filter with age 0 and gestational age 37 weeks with a patient category with a min age of 0 and max age of 28 and pm age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            PMAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withGestationalAgeInDays (37 * 7)
                        )

                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 8 and gestational age 27 weeks with a patient category with a min age of 0 and max age of 28 and pm age min 28 and max 32 weeks" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            PMAge =
                                {
                                    Min = 28N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 32N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 8
                            |> TestPatient.withGestationalAgeInDays (27 * 7)
                        )
                        |> Expect.isTrue "should return true"
                    }

                    test
                        "a filter with age 0, ga = 32 and weight 1.45 with a patient category with max age = 30 and max gest 37 and max weight 1.5" {
                        { patCat with
                            Age =
                                { MinMax.empty with
                                    Max = 30N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            Weight =
                                { patCat.Weight with
                                    Max =
                                        1.5m
                                        |> BigRational.FromDecimal
                                        |> ValueUnit.singleWithUnit Units.Weight.kiloGram
                                        |> Limit.Inclusive
                                        |> Some
                                }
                            GestAge.Max = 37N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withWeightInKg (145N / 100N)
                            |> TestPatient.withGestationalAgeInDays (32 * 7)
                        )

                        |> Expect.isTrue "should return true"
                    }

                    test
                        "a filter with age 0, ga = 32 and weight 1.45 with a patient category with min age = 30 and max age = 720" {
                        { patCat with
                            Age =
                                {
                                    Min = 30N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 720N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withWeightInKg (145N / 10N)
                            |> TestPatient.withGestationalAgeInDays (32 * 7)
                        )

                        |> Expect.isFalse "should return false"
                    }

                    test
                        "a filter with age 0, ga = None and weight 3500 gram with a patient category with pm age = 36 and max age = 37" {
                        { patCat with
                            Age =
                                {
                                    Min = 0N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                    Max = 28N |> ValueUnit.singleWithUnit Units.Time.day |> Limit.Inclusive |> Some
                                }
                                |> AbsoluteAge
                            PMAge =
                                {
                                    Min = 36N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Inclusive |> Some
                                    Max = 37N |> ValueUnit.singleWithUnit Units.Time.week |> Limit.Exclusive |> Some
                                }
                        }
                        |> PatientData.matchesCategory (
                            TestPatient.unknown
                            |> TestPatient.withAgeInDays 0
                            |> TestPatient.withWeightInKg (3500N / 1000N)
                        )

                        |> Expect.isFalse "should return false"
                    }
                ]


    module AdultTests =

        open System
        open System.IO


        let days n = n |> ValueUnit.singleWithUnit Units.Time.day

        let years n = n * 365N |> days

        let kg n = n |> ValueUnit.singleWithUnit Units.Weight.kiloGram

        let aged age =
            match age with
            | Some age -> TestPatient.unknown |> TestPatient.withAge age
            | None -> TestPatient.unknown

        let marked = TestPatient.markedAsAdult

        let ageRange min max : MinMax =
            {
                Min = min |> Option.map Inclusive
                Max = max |> Option.map Exclusive
            }

        let category age weight =
            { PatientCategory.empty with
                Age = age
                Weight = weight
            }

        let adults = category IsAdult MinMax.empty

        let allAges = category (MinMax.empty |> AbsoluteAge) MinMax.empty

        let fromEighteen = category (ageRange (Some(years 18N)) None |> AbsoluteAge) MinMax.empty

        let twelveToTwentyFive =
            category (ageRange (Some(years 12N)) (Some(years 25N)) |> AbsoluteAge) MinMax.empty

        let childrenOneToEighteen =
            category (ageRange (Some(years 1N)) (Some(years 18N)) |> AbsoluteAge) MinMax.empty

        let private load<'T> name =
            Path.Combine(AppContext.BaseDirectory, "fixtures", name)
            |> File.ReadAllText
            |> FixtureJson.deSerialize<'T>

        // lazy for the same reason as the fixtures of DoseRuleRoundtripTests
        let private demoCategories =
            lazy
                (DoseRuleLoader.fromData
                    (load<RouteMapping[]> "routemappings.json")
                    [||]
                    (load<ProductComponent[]> "products.json")
                    [||]
                    (load<DoseRuleData[]> "doserules.json")
                 |> fst
                 |> Array.map _.PatientCategory
                 |> Array.distinct)

        /// Patients of every age group, with and without a weight and a height.
        let demoPatients =
            [
                for age in
                    [
                        None
                        Some(days 1N)
                        Some(days 200N)
                        Some(years 2N)
                        Some(years 17N)
                        Some(years 40N)
                    ] do
                    for weight in [ None; Some 3N; Some 60N ] do
                        match weight with
                        | Some kg -> aged age |> TestPatient.withWeightInKg kg |> TestPatient.withHeightInCm 150N
                        | None -> aged age
            ]


        let tests =
            testList
                "Adult"
                [
                    testList
                        "PatientData.isAdult"
                        [
                            test "a patient of 18 years without the mark is an adult" {
                                aged (Some(years 18N)) |> PatientData.isAdult |> Expect.isTrue "adult"
                            }

                            test "a patient of 17 years with the mark is an adult" {
                                aged (Some(years 17N)) |> marked |> PatientData.isAdult |> Expect.isTrue "adult"
                            }

                            test "a patient without an age with the mark is an adult" {
                                aged None |> marked |> PatientData.isAdult |> Expect.isTrue "adult"
                            }

                            test "a patient of 17 years without the mark is not an adult" {
                                aged (Some(years 17N)) |> PatientData.isAdult |> Expect.isFalse "not an adult"
                            }

                            test "a patient of exactly 16 years with the mark is an adult" {
                                aged (Some(years 16N)) |> marked |> PatientData.isAdult |> Expect.isTrue "adult"
                            }

                            test "a patient of 16 years less one day with the mark is not an adult and is accepted" {
                                let pat = aged (Some(days 5839N)) |> marked

                                pat |> PatientData.isAdult |> Expect.isFalse "not an adult"

                                pat |> CorePatientData.checkMinimumData |> Expect.isOk "the mark is ignored"
                            }
                        ]

                    testList
                        "the minimum data"
                        [
                            test "a marked patient without an age has the minimum data" {
                                aged None
                                |> marked
                                |> CorePatientData.checkMinimumData
                                |> Expect.isOk "accepted"
                            }

                            test "an unmarked patient without an age is refused as before" {
                                aged None
                                |> CorePatientData.checkMinimumData
                                |> Expect.equal
                                    "no minimum data"
                                    (Error PatientDataError.NoAgeOrMeasuredWeightAndHeight)
                            }
                        ]

                    testList
                        "the patient category"
                        [
                            for name, pat in [ "without an age", aged None; "of 17 years", aged (Some(years 17N)) ] do
                                let pat = pat |> marked

                                test $"a marked patient %s{name} matches the adult, the all-age and the from-18 rules" {
                                    [ adults; allAges; fromEighteen ]
                                    |> List.map (PatientData.matchesCategory pat)
                                    |> Expect.allEqual "matches" true

                                    [ adults; allAges; fromEighteen ]
                                    |> List.map (PatientData.matchesCategoryWithoutLocationAndGender pat)
                                    |> Expect.allEqual "matches without location and gender" true
                                }

                                test $"a marked patient %s{name} does not match a rule of 12 to 25 years" {
                                    twelveToTwentyFive
                                    |> PatientData.matchesCategory pat
                                    |> Expect.isFalse "does not match"

                                    twelveToTwentyFive
                                    |> PatientData.matchesCategoryWithoutLocationAndGender pat
                                    |> Expect.isFalse "does not match without location and gender"
                                }

                            test
                                "a marked patient of 17 with a weight matches the adult rules and not a rule for children" {
                                let pat = aged (Some(years 17N)) |> TestPatient.withWeightInKg 60N |> marked

                                [ adults; childrenOneToEighteen ]
                                |> List.map (PatientData.matchesCategory pat)
                                |> Expect.equal "the adult rule only" [ true; false ]

                                [ adults; childrenOneToEighteen ]
                                |> List.map (PatientData.matchesCategoryWithoutLocationAndGender pat)
                                |> Expect.equal "the adult rule only" [ true; false ]
                            }

                            test "a marked patient without a weight does not match a rule with a weight range" {
                                let byWeight = category IsAdult { MinMax.empty with Min = Some(Inclusive(kg 50N)) }

                                byWeight
                                |> PatientData.matchesCategory (aged None |> marked)
                                |> Expect.isFalse "no weight, no match"
                            }

                            test "a marked patient of 18 years and over matches every demo rule as an unmarked one" {
                                let cats = demoCategories.Value
                                cats |> Array.isEmpty |> Expect.isFalse "the fixtures hold dose rules"

                                for pat in demoPatients |> List.filter PatientData.isAdult do
                                    for cat in cats do
                                        cat
                                        |> PatientData.matchesCategory (pat |> marked)
                                        |> Expect.equal
                                            "the mark changes nothing"
                                            (cat |> PatientData.matchesCategory pat)
                            }
                        ]

                    testList
                        "the renal rules"
                        [
                            let renalRule age =
                                {
                                    Generic = ""
                                    Route = ""
                                    Indication = ""
                                    Source = ""
                                    Age = age
                                    RenalFunction = EGFR(Some 10, Some 30)
                                    DoseType = NoDoseType
                                    Frequencies = None
                                    IntervalTime = MinMax.empty
                                    RenalLimits = [||]
                                }

                            let allAgesRenal = renalRule MinMax.empty
                            let adultRenal = renalRule (ageRange (Some(years 18N)) None)
                            let twelveToTwentyFiveRenal = renalRule (ageRange (Some(years 12N)) (Some(years 25N)))

                            let reduced = TestPatient.withRenalFunction (CoreRenalFunction.EGFR EGFRBand.From10To30)

                            let selected pat rule =
                                [| rule |] |> RenalRule.forPatient (reduced pat) |> Array.isEmpty |> not

                            for name, pat in [ "without an age", aged None; "of 17 years", aged (Some(years 17N)) ] do
                                let pat = pat |> marked

                                test $"a marked patient %s{name} gets the all-age and the adult renal rules" {
                                    [ allAgesRenal; adultRenal ]
                                    |> List.map (selected pat)
                                    |> Expect.allEqual "selected" true
                                }

                                test $"a marked patient %s{name} does not get a renal rule of 12 to 25 years" {
                                    twelveToTwentyFiveRenal |> selected pat |> Expect.isFalse "not selected"
                                }

                            test "a patient without an age and without the mark gets only the all-age renal rules" {
                                [ allAgesRenal; adultRenal; twelveToTwentyFiveRenal ]
                                |> List.map (selected (aged None))
                                |> Expect.equal "the all-age rule only" [ true; false; false ]
                            }

                            test "an unmarked patient of 17 years gets the renal rules for the age held" {
                                [ allAgesRenal; adultRenal; twelveToTwentyFiveRenal ]
                                |> List.map (selected (aged (Some(years 17N))))
                                |> Expect.equal "not the adult rule" [ true; false; true ]
                            }

                            test "a patient younger than 28 days gets no renal rule" {
                                allAgesRenal |> selected (aged (Some(days 27N))) |> Expect.isFalse "too young"
                            }
                        ]
                ]


    module RenalReductionTests =

        open System
        open System.IO


        let gram = Units.Mass.gram
        let day = Units.Time.day
        let perDay u = u |> ValueUnit.per day
        let perKg u = u |> ValueUnit.per kg

        let range u min max =
            {
                Min = min |> Option.map (ValueUnit.singleWithUnit u >> Inclusive)
                Max = max |> Option.map (ValueUnit.singleWithUnit u >> Inclusive)
            }

        // the minimum and the maximum of a range as values in a unit
        let valuesIn u (mm: MinMax) =
            let value = Option.map (Limit.getValueUnit >> ValueUnit.convertTo u >> ValueUnit.getValue >> Array.head)

            mm.Min |> value, mm.Max |> value

        let target = SubstanceLimitTarget "paracetamol"

        let doseLimit =
            { DoseLimit.limit with
                DoseLimitTarget = target
                DoseUnit = mg
                AdjustUnit = Some kg
            }

        let renalLimit reduction =
            RenalRule.Limit.create
                target
                reduction
                MinMax.empty
                MinMax.empty
                MinMax.empty
                MinMax.empty
                MinMax.empty
                MinMax.empty

        let renalRule rf limit : RenalRule =
            {
                Generic = "paracetamol"
                Route = ""
                Indication = ""
                Source = "test"
                Age = MinMax.empty
                RenalFunction = rf
                DoseType = NoDoseType
                Frequencies = None
                IntervalTime = MinMax.empty
                RenalLimits = [| limit |]
            }

        let reducedRule = renalRule (EGFR(Some 10, Some 30))

        let patient weight =
            match weight with
            | Some kg -> TestPatient.unknown |> TestPatient.withWeightInKg kg
            | None -> TestPatient.unknown

        let adjust weight rl dl =
            dl |> RenalRule.adjustDoseLimit (patient weight) (reducedRule rl)

        let replace = renalLimit Replace

        // a dose per day of the dose rule against a renal dose per day, both in gram, as values in mg.
        let perDayCase dose renal =
            { doseLimit with PerTime = dose ||> range (gram |> perDay) }
            |> adjust None { replace with PerTime = renal ||> range (gram |> perDay) }
            |> _.PerTime
            |> valuesIn (mg |> perDay)

        let private fixture<'T> name =
            Path.Combine(AppContext.BaseDirectory, "fixtures", name)
            |> File.ReadAllText
            |> FixtureJson.deSerialize<'T>

        // lazy for the same reason as the fixtures of DoseRuleRoundtripTests
        let private sampleDoseRule =
            lazy
                (DoseRuleLoader.fromData
                    (fixture<RouteMapping[]> "routemappings.json")
                    [||]
                    (fixture<ProductComponent[]> "products.json")
                    [||]
                    (fixture<DoseRuleData[]> "doserules.json")
                 |> fst
                 |> Array.head)

        let private routeMappings = lazy (fixture<RouteMapping[]> "routemappings.json")

        // the sample dose rule with a single substance limit
        let withLimit dl =
            let dr = sampleDoseRule.Value

            { dr with
                ComponentLimits =
                    dr.ComponentLimits
                    |> Array.truncate 1
                    |> Array.map (fun cl -> { cl with SubstanceLimits = [| dl |] })
            }

        // a renal rule for the generic of a dose rule
        let renalFor (dr: DoseRule) rf rl =
            { renalRule rf rl with Generic = dr.Generic |> Generic.genericName }


        let tests =
            testList
                "under a replacing renal reduction the renal bounds win"
                [
                    // 500 to 1,000 mg 4 times a day: a minimum of 500 mg per administration kept beside a renal
                    // maximum of 1 g per day would ask for at least 2 g per day, and no dose would be possible
                    test "a renal maximum per day keeps the maximum per administration and drops the minimum" {
                        let dl =
                            { doseLimit with
                                Quantity = range mg (Some 500N) (Some 1000N)
                                PerTime = range (gram |> perDay) None (Some 4N)
                            }
                            |> adjust None { replace with PerTime = range (gram |> perDay) None (Some 1N) }

                        dl.Quantity |> valuesIn mg |> Expect.equal "at most 1,000 mg" (None, Some 1000N)
                        dl.PerTime
                        |> valuesIn (mg |> perDay)
                        |> Expect.equal "at most 1 g per day" (None, Some 1000N)
                    }

                    test "a renal minimum per day only keeps the dose rule's maximum per day" {
                        perDayCase (Some(1N / 2N), Some 2N) (Some 1N, None)
                        |> Expect.equal "1 to 2 g per day" (Some 1000N, Some 2000N)
                    }

                    test "2 to 4 g per day with a renal maximum of 1 g gives exactly 1 g" {
                        perDayCase (Some 2N, Some 4N) (None, Some 1N)
                        |> Expect.equal "exactly 1 g per day" (Some 1000N, Some 1000N)
                    }

                    test "0.5 to 4 g per day with a renal maximum of 1 g gives 0.5 to 1 g" {
                        perDayCase (Some(1N / 2N), Some 4N) (None, Some 1N)
                        |> Expect.equal "0.5 to 1 g per day" (Some 500N, Some 1000N)
                    }

                    test "0.5 to 1 g per day with a renal minimum of 2 g gives exactly 2 g" {
                        perDayCase (Some(1N / 2N), Some 1N) (Some 2N, None)
                        |> Expect.equal "exactly 2 g per day" (Some 2000N, Some 2000N)
                    }

                    test "a reduction with both bounds replaces the dose rule's bounds" {
                        perDayCase (Some 2N, Some 4N) (Some(1N / 2N), Some 1N)
                        |> Expect.equal "0.5 to 1 g per day" (Some 500N, Some 1000N)
                    }

                    test "hyper clearance with both bounds raises the dose" {
                        perDayCase (Some(1N / 2N), Some 1N) (Some 2N, Some 3N)
                        |> Expect.equal "2 to 3 g per day" (Some 2000N, Some 3000N)
                    }

                    test "a renal range wider than the dose rule's widens the dose" {
                        perDayCase (Some 1N, Some 2N) (Some(1N / 2N), Some 3N)
                        |> Expect.equal "0.5 to 3 g per day" (Some 500N, Some 3000N)
                    }

                    test "an absolute renal range replaces the per kg maximum of the same dose" {
                        let dl =
                            { doseLimit with
                                Quantity = range mg (Some 500N) (Some 1000N)
                                QuantityAdjust = range (mg |> perKg) None (Some 20N)
                            }
                            |> adjust (Some 30N) { replace with Quantity = range mg (Some 700N) (Some 800N) }

                        dl.Quantity
                        |> valuesIn mg
                        |> Expect.equal "700 to 800 mg" (Some 700N, Some 800N)
                        dl.QuantityAdjust |> Expect.equal "no per kg bound" MinMax.empty
                    }

                    // without a weight the per kg maximum, which the renal rule does not give per kg, stays
                    for weight, expected in
                        [
                            Some 150N, (Some(20N / 3N), None)
                            Some 50N, (Some 10N, None)
                            None, (Some 10N, Some 20N)
                        ] do
                        test $"a per kg range against an absolute renal maximum is compared at a weight of %A{weight}" {
                            { doseLimit with PerTimeAdjust = range (mg |> perKg |> perDay) (Some 10N) (Some 20N) }
                            |> adjust weight { replace with PerTime = range (gram |> perDay) None (Some 1N) }
                            |> _.PerTimeAdjust
                            |> valuesIn (mg |> perKg |> perDay)
                            |> Expect.equal "the per kg range" expected
                        }

                    test "an absolute maximum is raised to a per kg renal minimum at the weight" {
                        let dl =
                            { doseLimit with Quantity = range mg (Some 250N) (Some 500N) }
                            |> adjust (Some 30N) { replace with QuantityAdjust = range (mg |> perKg) (Some 20N) None }

                        dl.Quantity |> valuesIn mg |> Expect.equal "at most 600 mg" (None, Some 600N)
                        dl.QuantityAdjust
                        |> valuesIn (mg |> perKg)
                        |> Expect.equal "at least 20 mg/kg" (Some 20N, None)

                        dl.QuantityAdjust.Min
                        |> Option.map (Limit.getValueUnit >> (fun vu -> vu * ValueUnit.singleWithUnit kg 30N))
                        |> Option.map (ValueUnit.convertTo mg >> ValueUnit.getValue >> Array.head)
                        |> Expect.equal "the minimum at 30 kg equals the maximum" (Some 600N)
                    }

                    test "a dose limit without an adjust unit is compared at the weight of a per kg renal bound" {
                        { doseLimit with
                            AdjustUnit = None
                            Quantity = range mg (Some 250N) (Some 500N)
                        }
                        |> adjust (Some 30N) { replace with QuantityAdjust = range (mg |> perKg) (Some 20N) None }
                        |> _.Quantity
                        |> valuesIn mg
                        |> Expect.equal "at most 600 mg" (None, Some 600N)
                    }

                    test "a per m2 renal maximum on a per kg dose limit is applied at the BSA" {
                        let m2 = Units.BSA.m2

                        let pat = patient (Some 30N) |> TestPatient.withHeightInCm 130N

                        let bsa =
                            pat
                            |> CorePatientData.bodySurfaceArea
                            |> Option.get
                            |> ValueUnit.getValue
                            |> Array.head

                        let dl =
                            { doseLimit with
                                Quantity = range mg (Some 250N) (Some 500N)
                                QuantityAdjust = range (mg |> perKg) None (Some 20N)
                            }
                            |> RenalRule.adjustDoseLimit
                                pat
                                (reducedRule
                                    { replace with QuantityAdjust = range (mg |> ValueUnit.per m2) None (Some 300N) })

                        dl.Quantity
                        |> valuesIn mg
                        |> Expect.equal "the renal maximum at the BSA" (Some 250N, Some(300N * bsa))

                        dl.QuantityAdjust |> Expect.equal "no per kg bound" MinMax.empty
                    }

                    test "a converted per m2 renal maximum below the absolute renal maximum wins" {
                        let pat = patient (Some 30N) |> TestPatient.withHeightInCm 130N

                        let bsa =
                            pat
                            |> CorePatientData.bodySurfaceArea
                            |> Option.get
                            |> ValueUnit.getValue
                            |> Array.head

                        let renal maxMg =
                            { replace with
                                Quantity = range mg None (Some maxMg)
                                QuantityAdjust = range (mg |> ValueUnit.per Units.BSA.m2) None (Some 300N)
                            }

                        let maxOf rl =
                            { doseLimit with Quantity = range mg (Some 100N) (Some 2000N) }
                            |> RenalRule.adjustDoseLimit pat (reducedRule rl)
                            |> _.Quantity
                            |> valuesIn mg
                            |> snd

                        renal 1000N |> maxOf |> Expect.equal "300 mg/m2 at the BSA" (Some(300N * bsa))
                        renal 100N |> maxOf |> Expect.equal "the absolute 100 mg" (Some 100N)
                    }

                    test "a per m2 renal maximum on a per kg dose limit is left out without a BSA" {
                        { doseLimit with Quantity = range mg (Some 250N) (Some 500N) }
                        |> adjust
                            (Some 30N)
                            { replace with QuantityAdjust = range (mg |> ValueUnit.per Units.BSA.m2) None (Some 300N) }
                        |> _.Quantity
                        |> valuesIn mg
                        |> Expect.equal "the dose rule's maximum without its minimum" (None, Some 500N)
                    }

                    test "the renal rule parser reads every renal limit as inclusive" {
                        let columns =
                            [
                                "Generic", "paracetamol"
                                "Route", "iv"
                                "Indication", ""
                                "Source", "test"
                                "MinAge", ""
                                "MaxAge", ""
                                "IntDial", ""
                                "ContDial", ""
                                "PerDial", ""
                                "MinGFR", "10"
                                "MaxGFR", "30"
                                "DoseType", "onderhoud"
                                "DoseText", ""
                                "Freqs", "4"
                                "DoseRed", "abs"
                                "DoseUnit", "mg[Mass]"
                                "AdjustUnit", "kg"
                                "FreqUnit", "dag"
                                "RateUnit", "uur[Time]"
                                "MinInt", ""
                                "MaxInt", ""
                                "IntUnit", ""
                                "Substance", "paracetamol"
                                "MinQty", "1"
                                "MaxQty", "2"
                                "MinQtyAdj", "1"
                                "MaxQtyAdj", "2"
                                "MinPerTime", "1"
                                "MaxPerTime", "2"
                                "MinPerTimeAdj", "1"
                                "MaxPerTimeAdj", "2"
                                "MinRate", "1"
                                "MaxRate", "2"
                                "MinRateAdj", "1"
                                "MaxRateAdj", "2"
                            ]

                        let limits =
                            [|
                                columns |> List.map fst |> List.toArray
                                columns |> List.map snd |> List.toArray
                            |]
                            |> RenalRule.parseRenalRuleData
                            |> Result.bind (RenalRule.map Informedica.Logging.Lib.Logging.noOp)
                            |> Result.defaultValue [||]
                            |> Array.collect _.RenalLimits

                        limits |> Array.isEmpty |> Expect.isFalse "the row gives a renal limit"

                        [
                            for rl in limits do
                                for mm in
                                    [
                                        rl.Quantity
                                        rl.QuantityAdjust
                                        rl.PerTime
                                        rl.PerTimeAdjust
                                        rl.Rate
                                        rl.RateAdjust
                                    ] do
                                    mm.Min
                                    mm.Max
                        ]
                        |> List.forall (
                            function
                            | Some(Inclusive _) -> true
                            | _ -> false
                        )
                        |> Expect.isTrue "every bound is inclusive"
                    }

                    test "a relative reduction multiplies the dose rule's bounds" {
                        let dl =
                            { doseLimit with
                                Quantity = range mg (Some 250N) (Some 500N)
                                PerTime = range (gram |> perDay) (Some 1N) (Some 2N)
                            }
                            |> adjust
                                (Some 30N)
                                { renalLimit Relative with
                                    PerTime = range Units.Count.times (Some(1N / 2N)) (Some(1N / 2N))
                                }

                        dl.Quantity
                        |> valuesIn mg
                        |> Expect.equal "250 to 500 mg" (Some 250N, Some 500N)
                        dl.PerTime
                        |> valuesIn (mg |> perDay)
                        |> Expect.equal "0.5 to 1 g per day" (Some 500N, Some 1000N)
                    }

                    test "no reduction leaves the dose limit as it is" {
                        let dl =
                            { doseLimit with
                                Quantity = range mg (Some 250N) (Some 500N)
                                PerTime = range (gram |> perDay) (Some 1N) (Some 2N)
                            }

                        dl
                        |> adjust
                            (Some 30N)
                            { renalLimit NoReduction with PerTime = range (gram |> perDay) None (Some 1N) }
                        |> Expect.equal "unchanged" dl
                    }

                    test "a renal rule for a reduced function that raises a maximum is reported" {
                        let dr = withLimit { doseLimit with PerTime = range (gram |> perDay) (Some 1N) (Some 2N) }

                        let renal rf =
                            { replace with PerTime = range (gram |> perDay) (Some(1N / 2N)) (Some 3N) }
                            |> renalFor dr rf

                        dr.ComponentLimits[0].SubstanceLimits[0]
                        |> RenalRule.adjustDoseLimit (patient None) (renal (EGFR(Some 10, Some 30)))
                        |> _.PerTime
                        |> valuesIn (mg |> perDay)
                        |> Expect.equal "0.5 to 3 g per day" (Some 500N, Some 3000N)

                        [| renal (EGFR(Some 10, Some 30)) |]
                        |> RenalRule.doseRuleWarnings [||] [| dr |]
                        |> List.length
                        |> Expect.equal "one message" 1

                        [| renal (EGFR(Some 130, None)) |]
                        |> RenalRule.doseRuleWarnings [||] [| dr |]
                        |> Expect.isEmpty "no message for hyper clearance"
                    }

                    test "the warning names the source of the dose rule" {
                        let dr = withLimit { doseLimit with PerTime = range (gram |> perDay) (Some 1N) (Some 2N) }

                        [|
                            { replace with PerTime = range (gram |> perDay) None (Some 3N) }
                            |> renalFor dr (EGFR(Some 10, Some 30))
                        |]
                        |> RenalRule.doseRuleWarnings [||] [| dr |]
                        |> List.choose (
                            function
                            | Warning c -> c.Subject |> List.tryLast
                            | _ -> None
                        )
                        |> Expect.equal "the source last" [ dr.Source |> Source.toString ]
                    }

                    test "a renal rule for dialysis that raises a maximum is reported" {
                        let dr = withLimit { doseLimit with PerTime = range (gram |> perDay) (Some 1N) (Some 2N) }

                        [| IntermittentHemodialysis; ContinuousHemodialysis; PeritonealDialysis |]
                        |> Array.map (fun rf ->
                            { replace with PerTime = range (gram |> perDay) None (Some 3N) }
                            |> renalFor dr rf
                        )
                        |> RenalRule.doseRuleWarnings [||] [| dr |]
                        |> List.length
                        |> Expect.equal "one message for each dialysis" 3
                    }

                    test "the warning compares a per kg maximum only with a per kg maximum" {
                        let dr =
                            withLimit { doseLimit with PerTimeAdjust = range (mg |> perKg |> perDay) None (Some 20N) }

                        let reported rl =
                            [| rl |> renalFor dr (EGFR(Some 10, Some 30)) |]
                            |> RenalRule.doseRuleWarnings [||] [| dr |]
                            |> List.length

                        { replace with PerTimeAdjust = range (mg |> perKg |> perDay) None (Some 30N) }
                        |> reported
                        |> Expect.equal "30 mg/kg against 20 mg/kg is reported" 1

                        { replace with PerTime = range (gram |> perDay) None (Some 3N) }
                        |> reported
                        |> Expect.equal "3 g against 20 mg/kg is not compared" 0
                    }

                    test "a renal bound in another measurement than the dose rule is reported" {
                        let dr = withLimit { doseLimit with QuantityAdjust = range (mg |> perKg) None (Some 20N) }

                        [| EGFR(Some 10, Some 30); EGFR(Some 130, None) |]
                        |> Array.map (fun rf ->
                            { replace with QuantityAdjust = range (mg |> ValueUnit.per Units.BSA.m2) None (Some 300N) }
                            |> renalFor dr rf
                        )
                        |> RenalRule.doseRuleWarnings [||] [| dr |]
                        |> List.length
                        |> Expect.equal "one message for each renal function" 2
                    }

                    test "a renal rule for another route than the dose rule gives no message" {
                        let dr = withLimit { doseLimit with PerTime = range (gram |> perDay) (Some 1N) (Some 2N) }
                        let rm = routeMappings.Value
                        let mapped = Mapping.mapRoute rm

                        let otherRoute = rm |> Array.find (fun r -> mapped r.Long <> mapped dr.Route) |> _.Long

                        let reported route =
                            let rr =
                                { replace with PerTime = range (gram |> perDay) None (Some 3N) }
                                |> renalFor dr (EGFR(Some 10, Some 30))

                            [| { rr with Route = route } |]
                            |> RenalRule.doseRuleWarnings rm [| dr |]
                            |> List.length

                        dr.Route |> reported |> Expect.equal "the same route is reported" 1
                        otherRoute |> reported |> Expect.equal "another route is not" 0
                    }
                ]


    module DoseTypeTests =


        let tests =
            testList
                "DoseType"
                [

                    test "sortBy Once = 0" { DoseType.sortBy (Once "") |> Expect.equal "Once should sort first" 0 }

                    test "sortBy OnceTimed = 0" {
                        DoseType.sortBy (OnceTimed "") |> Expect.equal "OnceTimed should sort first" 0
                    }

                    test "sortBy Discontinuous = 3" {
                        DoseType.sortBy (Discontinuous "")
                        |> Expect.equal "Discontinuous should sort at 3" 3
                    }

                    test "sortBy Timed = 3" { DoseType.sortBy (Timed "") |> Expect.equal "Timed should sort at 3" 3 }

                    test "sortBy Continuous = 4" {
                        DoseType.sortBy (Continuous "") |> Expect.equal "Continuous should sort at 4" 4
                    }

                    test "sortBy NoDoseType = 100" {
                        DoseType.sortBy NoDoseType |> Expect.equal "NoDoseType should sort last" 100
                    }

                    test "fromString 'once' produces Once constructor" {
                        let dt = DoseType.fromString "once" "eenmalig"

                        match dt with
                        | Once _ -> ()
                        | other -> failtest $"expected Once, got %A{other}"
                    }

                    test "fromString 'continuous' produces Continuous constructor" {
                        let dt = DoseType.fromString "continuous" "continu"

                        match dt with
                        | Continuous _ -> ()
                        | other -> failtest $"expected Continuous, got %A{other}"
                    }

                    test "fromString unknown input produces NoDoseType" {
                        DoseType.fromString "unknown" ""
                        |> Expect.equal "unknown type should give NoDoseType" NoDoseType
                    }

                    test "toString returns type for Once with empty text" {
                        DoseType.toString (Once "") |> Expect.equal "should be 'once'" "once"
                    }

                    test "toString returns type and text for Timed with text" {
                        DoseType.toString (Timed "onderhoud")
                        |> Expect.equal "should be 'timed onderhoud'" "timed onderhoud"
                    }

                    test "getText returns payload for Discontinuous" {
                        DoseType.getText (Discontinuous "onderhoud")
                        |> Expect.equal "should return 'onderhoud'" "onderhoud"
                    }

                    test "getText returns empty string for NoDoseType" {
                        DoseType.getText NoDoseType |> Expect.equal "NoDoseType → empty" ""
                    }

                    test "toDescription returns Dutch fallback for Once with empty text" {
                        DoseType.toDescription (Once "")
                        |> Expect.equal "Once fallback should be 'eenmalig'" "eenmalig"
                    }

                    test "toDescription returns Dutch fallback for Continuous with empty text" {
                        DoseType.toDescription (Continuous "")
                        |> Expect.equal "Continuous fallback should be 'continu'" "continu"
                    }

                    test "toDescription returns text when set" {
                        DoseType.toDescription (Once "special")
                        |> Expect.equal "explicit text should be returned" "special"
                    }

                    test "eqs is true for same constructor same text case-insensitive" {
                        DoseType.eqs (Once "A") (Once "a")
                        |> Expect.isTrue "case-insensitive eqs should match"
                    }

                    test "eqs is false for different constructors" {
                        DoseType.eqs (Once "a") (Continuous "a")
                        |> Expect.isFalse "different constructors should not be equal"
                    }

                    test "eqsType is true for same constructor different text" {
                        DoseType.eqsType (Once "A") (Once "B")
                        |> Expect.isTrue "same type regardless of text"
                    }

                    test "eqsType is false for different constructors" {
                        DoseType.eqsType (Once "") (Timed "")
                        |> Expect.isFalse "different constructors → false"
                    }

                    test "setDescription replaces text payload" {
                        DoseType.setDescription "new" (Once "old")
                        |> DoseType.getText
                        |> Expect.equal "payload should be replaced" "new"
                    }

                    test "setDescription preserves constructor" {
                        let dt = DoseType.setDescription "x" (Discontinuous "old")

                        match dt with
                        | Discontinuous _ -> ()
                        | other -> failtest $"constructor changed: %A{other}"
                    }
                ]


    module LimitTargetTests =


        let tests =
            testList
                "LimitTarget"
                [

                    test "toString NoLimitTarget returns empty string" {
                        LimitTarget.toString NoLimitTarget |> Expect.equal "should be empty" ""
                    }

                    test "toString OrderableLimitTarget returns empty string" {
                        LimitTarget.toString OrderableLimitTarget |> Expect.equal "should be empty" ""
                    }

                    test "toString SubstanceLimitTarget returns label" {
                        LimitTarget.toString (SubstanceLimitTarget "paracetamol")
                        |> Expect.equal "should return label" "paracetamol"
                    }

                    test "toString ComponentLimitTarget returns label" {
                        LimitTarget.toString (ComponentLimitTarget "comp1")
                        |> Expect.equal "should return label" "comp1"
                    }

                    test "isComponentTarget true for ComponentLimitTarget" {
                        LimitTarget.isComponentTarget (ComponentLimitTarget "c")
                        |> Expect.isTrue "ComponentLimitTarget should match"
                    }

                    test "isSubstanceTarget true for SubstanceLimitTarget" {
                        LimitTarget.isSubstanceTarget (SubstanceLimitTarget "s")
                        |> Expect.isTrue "SubstanceLimitTarget should match"
                    }

                    test "isSubstanceTarget false for ComponentLimitTarget" {
                        LimitTarget.isSubstanceTarget (ComponentLimitTarget "c")
                        |> Expect.isFalse "ComponentLimitTarget is not substance target"
                    }

                    test "componentTargetToString returns label for ComponentLimitTarget" {
                        LimitTarget.componentTargetToString (ComponentLimitTarget "comp")
                        |> Expect.equal "should return label" "comp"
                    }

                    test "componentTargetToString returns empty for SubstanceLimitTarget" {
                        LimitTarget.componentTargetToString (SubstanceLimitTarget "s")
                        |> Expect.equal "non-component → empty" ""
                    }

                    test "substanceTargetToString returns label for SubstanceLimitTarget" {
                        LimitTarget.substanceTargetToString (SubstanceLimitTarget "sub")
                        |> Expect.equal "should return label" "sub"
                    }

                    test "substanceTargetToString returns empty for ComponentLimitTarget" {
                        LimitTarget.substanceTargetToString (ComponentLimitTarget "c")
                        |> Expect.equal "non-substance → empty" ""
                    }

                    test "DoseLimit.isSubstanceLimit true when SubstanceLimitTarget is set" {
                        let dl = { DoseLimit.limit with DoseLimitTarget = SubstanceLimitTarget "paracetamol" }

                        dl
                        |> DoseLimit.isSubstanceLimit
                        |> Expect.isTrue "should detect substance limit"
                    }

                    test "DoseLimit.isComponentLimit true when ComponentLimitTarget is set" {
                        let dl = { DoseLimit.limit with DoseLimitTarget = ComponentLimitTarget "comp" }

                        dl
                        |> DoseLimit.isComponentLimit
                        |> Expect.isTrue "should detect component limit"
                    }
                ]


    /// IR Doseringscontrole V-5-0-1 conformance fixes (see code review
    /// docs/code-reviews/genform-check-vs-ir-doseringscontrole-v5-0-1.md).
    module CheckTests =

        open FsCheck
        open Informedica.Utils.Lib.BCL

        module ZFDR = Informedica.ZForm.Lib.DoseRule
        module ZFT = Informedica.ZForm.Lib.Types
        module ZFPatientCategory = Informedica.ZForm.Lib.PatientCategory

        let private maxVal (mm: MinMax) =
            mm.Max
            |> Option.map (Limit.getValueUnit >> ValueUnit.getValue >> Array.map BigRational.toDouble)

        let private mk v u = v |> ValueUnit.singleWithUnit u |> Limit.inclusive

        let private mmOf vmin vmax u =
            {
                Min = Some(mk vmin u)
                Max = Some(mk vmax u)
            }

        let month v = v |> ValueUnit.singleWithUnit Units.Time.month

        let day v = v |> ValueUnit.singleWithUnit Units.Time.day

        let limitValues (lim: Limit option) = lim |> Option.map (Limit.getValueUnit >> ValueUnit.getValue)

        /// A ZForm patient dosage with an age from min months, inclusive, to max months, exclusive.
        let zformAge min max : ZFT.PatientDosage =
            {
                Patient =
                    { ZFPatientCategory.empty with
                        Age =
                            {
                                Min = min |> Option.map (month >> Limit.inclusive)
                                Max = max |> Option.map (month >> Limit.exclusive)
                            }
                    }
                FormDosage = ZFDR.Dosage.empty
                SubstanceDosages = []
            }

        /// A GenFORM patient category with an age from min days, inclusive, to max days, exclusive.
        let ageCategory min max =
            { PatientCategory.empty with
                Age =
                    {
                        Min = min |> Option.map (day >> Limit.inclusive)
                        Max = max |> Option.map (day >> Limit.exclusive)
                    }
                    |> AbsoluteAge
            }

        let private adjUnitStr (mm: MinMax) =
            match mm.Min |> Option.map Limit.getValueUnit with
            | Some vu -> vu |> ValueUnit.getUnit |> Check.unitToString
            | None -> "<empty>"

        let private convKg = Check.setAdjustAndOrTimeUnit (Some Units.Weight.kiloGram) None
        let private convM2 = Check.setAdjustAndOrTimeUnit (Some Units.BSA.m2) None

        let private mkMgMax (v: BigRational) =
            { MinMax.empty with Max = v |> ValueUnit.singleWithUnit Units.Mass.milliGram |> Limit.inclusive |> Some }

        let private mkDosage normMax absMax : ZFT.Dosage =
            { ZFDR.Dosage.empty with
                SingleDosage =
                    { ZFDR.DoseRange.empty with
                        Norm = mkMgMax normMax
                        Abs = mkMgMax absMax
                    }
            }

        let private mkRiskDosage highRisk : ZFT.Dosage = { mkDosage 1N 1N with HighRisk = highRisk }

        // DI seam: one real DoseRule from the OFFLINE fixtures, so the injected-
        // provider test can exercise checkDoseRuleWithProvider without GStand IO.
        let private fixture<'T> name =
            System.IO.Path.Combine(System.AppContext.BaseDirectory, "fixtures", name)
            |> System.IO.File.ReadAllText
            |> FixtureJson.deSerialize<'T>

        // `lazy` for the same reason as DoseRuleRoundtripTests' fixtures: as a plain
        // value this reads three files and runs the loader in this module's static
        // constructor, during test discovery, where a throw costs the whole assembly
        // its results rather than failing the one test that needs this.
        let private fixtureDoseRules =
            lazy
                (let data = fixture<DoseRuleData[]> "doserules.json"
                 let rm = fixture<RouteMapping[]> "routemappings.json"
                 let prods = fixture<ProductComponent[]> "products.json"
                 DoseRuleLoader.fromData rm [||] prods [||] data |> fst)

        let private sampleDoseRule = lazy (fixtureDoseRules.Value |> Array.head)

        /// The furosemide IV continuous dose rule of the fixtures, at most 2 mg/kg per day.
        let private furosemideCont =
            lazy
                (fixtureDoseRules.Value
                 |> Array.find (fun dr ->
                     dr.Generic |> Generic.toString = "furosemide"
                     && dr.DoseType |> DoseType.eqsType (Continuous "")
                 ))

        /// A range with an inclusive minimum and maximum, each a value with its unit.
        let private range (min: (BigRational * Unit) option) (max: (BigRational * Unit) option) : MinMax =
            let limit (v, u) = v |> ValueUnit.singleWithUnit u |> Limit.inclusive

            {
                Min = min |> Option.map limit
                Max = max |> Option.map limit
            }

        /// A G-Standaard dosage of amoxicillin, the substance of the sample dose rule.
        let private amoxDosage (single: ZFT.DoseRange) : ZFT.Dosage =
            { ZFDR.Dosage.empty with
                Name = "amoxicilline"
                SingleDosage = single
            }

        /// A G-Standaard provider that gives the dosages of a generic for a route.
        let private providerFor generic route (dosages: ZFT.Dosage list) : Check.GStandProvider =
            fun _ _ _ _ ->
                let pd: ZFT.PatientDosage =
                    { ZFDR.PatientDosage.create ZFPatientCategory.empty with SubstanceDosages = dosages }

                let fd: ZFT.FormDosage =
                    {
                        Form = [ "poeder" ]
                        GenericProducts = []
                        TradeProducts = []
                        PatientDosages = [ pd ]
                    }

                let rd: ZFT.RouteDosage =
                    {
                        Route = route
                        FormDosages = [ fd ]
                    }

                let id: ZFT.IndicationDosage =
                    {
                        Indications = []
                        RouteDosages = [ rd ]
                    }

                seq { { ZFDR.create generic [] "" "" "" "" "" [] with IndicationsDosages = [ id ] } }

        /// A G-Standaard provider that gives the dosages for the sample dose rule, amoxicillin IV.
        let private providerOf dosages = dosages |> providerFor "amoxicilline" sampleDoseRule.Value.Route

        /// The severities of the signals the check of the sample dose rule, amoxicillin IV at most
        /// 50 mg/kg per dose, gives for the dosages.
        let private severitiesOf dosages =
            (Check.checkDoseRuleWithProvider (providerOf dosages) TestPatient.unknown sampleDoseRule.Value).signals
            |> Array.map fst
            |> Array.distinct

        /// The signals of the check of the sample dose rule, a norm dose of exactly 50 mg/kg per dose, against a
        /// G-Standaard dosage with a norm range and an absolute range in mg/kg per dose, each an optional minimum
        /// and maximum, marked high risk when highRisk is true.
        let private signalsIn highRisk (normMin, normMax) (absMin, absMax) =
            let mgPerKg min max =
                let mg = Option.map (fun v -> v, Units.Mass.milliGram)
                range (mg min) (mg max), Units.Weight.kiloGram

            let dosage =
                { amoxDosage
                      { ZFDR.DoseRange.empty with
                          NormWeight = mgPerKg normMin normMax
                          AbsWeight = mgPerKg absMin absMax
                      } with
                    HighRisk = highRisk
                }

            (Check.checkDoseRuleWithProvider (providerOf [ dosage ]) TestPatient.unknown sampleDoseRule.Value).signals

        /// The severities of the signals of signalsIn.
        let private severitiesIn highRisk norm abs = signalsIn highRisk norm abs |> Array.map fst |> Set.ofArray

        /// The messages of the signals of signalsIn.
        let private messagesIn highRisk norm abs = signalsIn highRisk norm abs |> Array.map snd

        /// The signals of signalsIn against a norm maximum and an absolute maximum only.
        let private signalsAt highRisk normMax absMax = signalsIn highRisk (None, Some normMax) (None, Some absMax)

        /// The severities of the signals of signalsAt.
        let private severitiesAt highRisk normMax absMax =
            signalsAt highRisk normMax absMax |> Array.map fst |> Set.ofArray

        /// The messages of the signals of signalsAt.
        let private messagesAt highRisk normMax absMax = signalsAt highRisk normMax absMax |> Array.map snd

        /// The severities of the check of the furosemide continuous dose rule against a G-Standaard rate with a
        /// norm maximum normMax in mg/kg per day, marked high risk when highRisk is true.
        let private rateSeveritiesAt highRisk normMax =
            let rate =
                { ZFDR.DoseRange.empty with
                    NormWeight = range None (Some(normMax, Units.Mass.milliGram)), Units.Weight.kiloGram
                }

            let dosage =
                { ZFDR.Dosage.empty with
                    Name = "furosemide"
                    HighRisk = highRisk
                    RateDosage = rate, Units.Time.day
                }

            let dr = furosemideCont.Value

            (Check.checkDoseRuleWithProvider (providerFor "furosemide" dr.Route [ dosage ]) TestPatient.unknown dr)
                .signals
            |> Array.map fst
            |> Set.ofArray

        // a norm range per kg whose minimum is in mg and maximum in IU: it passes the unit guard,
        // which reads one unit, and the comparison with the maximum throws
        let private normThrows =
            range (Some(10N, Units.Mass.milliGram)) (Some(20N, Units.InterNational.iu)), Units.Weight.kiloGram

        let tests =
            testList
                "Check IR-doseringscontrole fixes"
                [
                    test "MEDIUM-1 pickAdjust prefers BSA when both present" {
                        Check.pickAdjust
                            (mmOf 5N 10N Units.Mass.milliGram)
                            (mmOf 50N 100N Units.Mass.milliGram)
                            convKg
                            convM2
                        |> adjUnitStr
                        |> Expect.equal "BSA wins" "mg/m2"
                    }

                    test "MEDIUM-1 pickAdjust weight only falls back to kg" {
                        Check.pickAdjust (mmOf 5N 10N Units.Mass.milliGram) MinMax.empty convKg convM2
                        |> adjUnitStr
                        |> Expect.equal "kg" "mg/kg"
                    }

                    test "MEDIUM-1 pickAdjust neither yields empty" {
                        Check.pickAdjust MinMax.empty MinMax.empty convKg convM2
                        |> Expect.equal "empty" MinMax.empty
                    }

                    testList
                        "ageInMonths, the age the G-Standaard rules are looked up with"
                        [
                            for d, months in [ 6570N, 216.; 6569N, 215.99; 365N, 12.; 364N, 11.99 ] do
                                test $"%s{d |> BigRational.toString} days is %.2f{months} months" {
                                    TestPatient.unknown
                                    |> TestPatient.withAge (day d)
                                    |> Check.ageInMonths
                                    |> Expect.equal "months" (Some months)
                                }

                            test "a patient without an age has no age in months" {
                                TestPatient.unknown |> Check.ageInMonths |> Expect.isNone "none"
                            }
                        ]

                    test "monthsMinMaxToDays converts the limits at 12 months to a year, in days" {
                        let mm = Check.monthsMinMaxToDays (mmOf 12N 216N Units.Time.month)

                        mm.Min |> limitValues |> Expect.equal "12 months" (Some [| 365N |])
                        mm.Max |> limitValues |> Expect.equal "216 months" (Some [| 6570N |])

                        mm.Min
                        |> Option.map (Limit.getValueUnit >> ValueUnit.getUnit)
                        |> Expect.equal "day" (Some Units.Time.day)
                    }

                    test "monthsMinMaxToDays keeps each limit inclusive or exclusive" {
                        let mm =
                            {
                                Min = 1N |> month |> Limit.inclusive |> Some
                                Max = 216N |> month |> Limit.exclusive |> Some
                            }
                            |> Check.monthsMinMaxToDays

                        mm.Min
                        |> Option.map Limit.isInclusive
                        |> Expect.equal "the minimum inclusive" (Some true)
                        mm.Max
                        |> Option.map Limit.isInclusive
                        |> Expect.equal "the maximum exclusive" (Some false)
                    }

                    test "monthsMinMaxToDays keeps an age without limits without limits" {
                        MinMax.empty |> Check.monthsMinMaxToDays |> Expect.equal "empty" MinMax.empty
                    }

                    testList
                        "filterPatient at the age bounds in months"
                        [
                            test "a G-Standaard adult rule from 216 months matches an adult category from 6,570 days" {
                                zformAge (Some 216N) None
                                |> Check.filterPatient (ageCategory (Some 6570N) None)
                                |> Expect.isTrue "the adult rule matches"
                            }

                            test "a G-Standaard child rule up to 216 months does not match an adult category" {
                                zformAge (Some 1N) (Some 216N)
                                |> Check.filterPatient (ageCategory (Some 6570N) None)
                                |> Expect.isFalse "the child rule does not match"
                            }

                            test "a G-Standaard adult rule from 216 months does not match a category up to 18 years" {
                                zformAge (Some 216N) None
                                |> Check.filterPatient (ageCategory (Some 30N) (Some 6570N))
                                |> Expect.isFalse "the adult rule does not match"
                            }

                            test "a G-Standaard child rule up to 216 months matches a category of 17 years" {
                                zformAge (Some 1N) (Some 216N)
                                |> Check.filterPatient (ageCategory (Some(17N * 365N)) (Some 6570N))
                                |> Expect.isTrue "the child rule matches"
                            }

                            test "a G-Standaard rule from 1 year matches a category from 365 days" {
                                zformAge (Some 12N) (Some 24N)
                                |> Check.filterPatient (ageCategory (Some 365N) (Some 730N))
                                |> Expect.isTrue "the rule from 1 year matches"
                            }

                            test "a G-Standaard rule up to 1 year does not match a category from 365 days" {
                                zformAge (Some 1N) (Some 12N)
                                |> Check.filterPatient (ageCategory (Some 365N) (Some 730N))
                                |> Expect.isFalse "the rule up to 1 year does not match"
                            }
                        ]

                    test "LOW-3 interchangeable frequency time units" {
                        Check.interchangeable "per maand" "per 4 weken"
                        |> Expect.isTrue "maand ~ 4 weken"

                        Check.interchangeable "per 12 weken" "per 3 maanden"
                        |> Expect.isFalse "12 weken != 3 maanden"
                    }

                    test "LOW-4 freqMsg granularity (human description, no IR text code)" {
                        Check.freqMsg true false |> Expect.equal "aantal" "aantal verschilt"

                        Check.freqMsg false true |> Expect.equal "eenheid" "tijdseenheid verschilt"

                        Check.freqMsg true true
                        |> Expect.equal "beide" "aantal en/of tijdseenheid verschilt"
                    }

                    // Regression: the rule's frequency set must be a SUBSET of the
                    // G-Standaard reference (genform ⊆ gstand). The arguments to
                    // ValueUnit.isSubset were once reversed, falsely flagging a rule
                    // that prescribes a subset of the allowed frequencies.
                    test "freqWithinReference checks rule ⊆ reference (not reversed)" {
                        let perDay (vs: BigRational[]) =
                            vs |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per Units.Time.day)

                        let rule = perDay [| 1N |]
                        let reference = perDay [| 1N; 2N; 3N |]

                        // unitsInterchangeable=false, aantalDiff=true => decision is the subset test only
                        Check.freqWithinReference false true rule reference
                        |> Expect.isTrue "1 x/dag is within the allowed {1,2,3} x/dag"

                        Check.freqWithinReference false true reference rule
                        |> Expect.isFalse "{1,2,3} x/dag is NOT within {1} x/dag"
                    }

                    test "HIGH-2 rateScopeLabel labels or drops" {
                        Check.rateScopeLabel Check.LabelRateChecksOutOfScope "x"
                        |> Expect.equal "label" (Some "[buiten G-Standaard doseringscontrole] x")

                        Check.rateScopeLabel Check.DropRateChecks "x" |> Expect.equal "drop" None
                    }

                    test "BUG-B maximizeDosages merges Abs from Abs (not Norm)" {
                        [ mkDosage 3N 5N; mkDosage 3N 9N ]
                        |> Check.maximizeDosages
                        |> Option.bind _.SingleDosage.Abs.Max
                        |> Option.map (Limit.getValueUnit >> ValueUnit.getValue >> Array.map BigRational.toDouble)
                        |> Expect.equal "Abs.Max 9 (was 3)" (Some [| 9.0 |])
                    }

                    test "BUG-A per-m2 absolute single-dose limit is picked up" {
                        // mirrors createMapping.quantityAdjustAbs: both ranges from
                        // SingleDosage (the m2 branch previously read StartDosage).
                        let single = { ZFDR.DoseRange.empty with AbsBSA = (mkMgMax 100N, Units.BSA.m2) }

                        Check.pickAdjust (single.AbsWeight |> fst) (single.AbsBSA |> fst) convKg convM2
                        |> maxVal
                        |> Expect.equal "picks m2 abs" (Some [| 100.0 |])
                    }

                    test "HIGH-1 maximizeDosages ORs HighRisk across merged dosages" {
                        // First dosage not high risk, a later one is: the merge must
                        // stay high risk so the margin is suppressed (HIGH-1 safety).
                        [ mkRiskDosage false; mkRiskDosage true ]
                        |> Check.maximizeDosages
                        |> Option.map _.HighRisk
                        |> Expect.equal "merged stays high risk" (Some true)
                    }

                    test "UNIT-GUARD rangesComparable true for same unit group (mg/kg/day)" {
                        let perKgDay u =
                            u |> ValueUnit.per Units.Weight.kiloGram |> ValueUnit.per Units.Time.day

                        Check.rangesComparable
                            (mmOf 1N 5N (Units.Mass.milliGram |> perKgDay))
                            (mmOf 2N 3N (Units.Mass.milliGram |> perKgDay))
                        |> Expect.isTrue "same group comparable"
                    }

                    test "UNIT-GUARD rangesComparable false for Count/kg/day vs IU/kg/week" {
                        let perKg u = u |> ValueUnit.per Units.Weight.kiloGram

                        let countKgDay = Units.Count.times |> perKg |> ValueUnit.per Units.Time.day
                        let iuKgWeek = Units.InterNational.iu |> perKg |> ValueUnit.per Units.Time.week

                        Check.rangesComparable (mmOf 50N 50N countKgDay) (mmOf 150N 150N iuKgWeek)
                        |> Expect.isFalse "different groups not comparable"
                    }

                    test "UNIT-GUARD rangesComparable false for droplet vs mg" {
                        Check.rangesComparable (mmOf 1N 1N Units.Volume.droplet) (mmOf 1N 1N Units.Mass.milliGram)
                        |> Expect.isFalse "droplet vs mass not comparable"
                    }

                    test "UNIT-GUARD rangesComparable true when a range is empty" {
                        Check.rangesComparable MinMax.empty (mmOf 1N 5N Units.Mass.milliGram)
                        |> Expect.isTrue "empty ref treated as comparable (empty short-circuit applies)"
                    }

                    test "UNIT-GUARD rangeUnit None on empty, Some on populated" {
                        Check.rangeUnit MinMax.empty |> Expect.isNone "empty"
                        Check.rangeUnit (mmOf 1N 5N Units.Mass.milliGram) |> Expect.isSome "populated"
                    }

                    test "DI checkDoseRuleWithProvider uses the injected provider (no GStand IO)" {
                        // A fake GStandProvider returning no dosages proves the dose
                        // check runs purely off its injected dependency: the seam is
                        // exercised (call count > 0) and no real data access occurs.
                        let mutable calls = 0

                        let fakeProvider: Check.GStandProvider =
                            fun _ _ _ _ ->
                                calls <- calls + 1
                                Seq.empty

                        let result =
                            Check.checkDoseRuleWithProvider fakeProvider TestPatient.unknown sampleDoseRule.Value

                        calls > 0 |> Expect.isTrue "injected provider was invoked"

                        result.didNotPass
                        |> Array.isEmpty
                        |> Expect.isTrue "empty provider data yields no dose-check signals"
                    }

                    testList
                        "a dose check that cannot be done"
                        [
                            let mg = Units.Mass.milliGram
                            let iu = Units.InterNational.iu
                            let kg = Units.Weight.kiloGram

                            test "ranges whose units cannot be compared cannot be checked" {
                                Check.compareRanges None "" (range None (Some(20N, iu))) (range None (Some(10N, mg)))
                                |> Expect.equal "cannot check" Check.Comparison.CannotCheck
                            }

                            test "an empty range does not apply" {
                                Check.compareRanges None "" MinMax.empty (range None (Some(10N, mg)))
                                |> Expect.equal "not applicable" Check.Comparison.NotApplicable
                            }

                            test "a range in units of another group cannot be checked" {
                                Check.compareRanges
                                    None
                                    ""
                                    (range (Some(10N, iu)) (Some(20N, iu)))
                                    (range None (Some(10N, mg)))
                                |> Expect.equal "cannot check" Check.Comparison.CannotCheck
                            }

                            test "a range in the reference range is in range" {
                                match
                                    Check.compareRanges
                                        None
                                        ""
                                        (range None (Some(20N, mg)))
                                        (range None (Some(10N, mg)))
                                with
                                | Check.Comparison.InRange _ -> ()
                                | c -> failtest $"10 mg is in a range up to 20 mg, not %A{c}"
                            }

                            test "a range over the reference range is over" {
                                match
                                    Check.compareRanges
                                        None
                                        ""
                                        (range None (Some(20N, mg)))
                                        (range None (Some(30N, mg)))
                                with
                                | Check.Comparison.Over _ -> ()
                                | c -> failtest $"30 mg is over a range up to 20 mg, not %A{c}"
                            }

                            let over = Check.Comparison.Over "over"
                            let under = Check.Comparison.Under "under"
                            let both = Check.Comparison.OverAndUnder("over", "under")
                            let within = Check.Comparison.InRange "within"
                            let cannot = Check.Comparison.CannotCheck
                            let na = Check.Comparison.NotApplicable

                            for norm, abs, expected in
                                [
                                    cannot, over, [ Check.OverAbsolute ]
                                    over, over, [ Check.OverAbsolute ]
                                    cannot, within, [ Check.IncomparableUnits ]
                                    within, cannot, [ Check.IncomparableUnits ]
                                    over, cannot, [ Check.IncomparableUnits ]
                                    cannot, cannot, [ Check.IncomparableUnits ]
                                    cannot, na, [ Check.IncomparableUnits ]
                                    na, na, []
                                    within, within, [ Check.Within ]
                                    na, within, [ Check.Within ]
                                    within, na, [ Check.Within ]
                                    over, within, [ Check.AdvisoryOverNorm ]
                                    over, na, [ Check.AdvisoryOverNorm ]
                                    under, within, [ Check.UnderNorm ]
                                    under, na, [ Check.UnderNorm ]
                                    both, within, [ Check.AdvisoryOverNorm; Check.UnderNorm ]
                                    under, over, [ Check.OverAbsolute; Check.UnderNorm ]
                                    both, over, [ Check.OverAbsolute; Check.UnderNorm ]
                                    under, cannot, [ Check.IncomparableUnits ]
                                ] do
                                test $"norm %A{norm} and absolute %A{abs} grade as %A{expected}" {
                                    Check.gradeComparisons "cannot check" norm abs
                                    |> Array.choose fst
                                    |> Array.toList
                                    |> Expect.equal "the severities" expected
                                }

                            test "a norm range that cannot be checked is blue, not green" {
                                [
                                    amoxDosage
                                        { ZFDR.DoseRange.empty with
                                            NormWeight = normThrows
                                            AbsWeight = range None (Some(100N, mg)), kg
                                        }
                                ]
                                |> severitiesOf
                                |> Expect.equal "cannot be checked" [| Check.IncomparableUnits |]
                            }

                            test "a dose over the absolute maximum is red when the norm range cannot be checked" {
                                [
                                    amoxDosage
                                        { ZFDR.DoseRange.empty with
                                            NormWeight = normThrows
                                            AbsWeight = range None (Some(30N, mg)), kg
                                        }
                                ]
                                |> severitiesOf
                                |> Expect.equal "over the absolute maximum" [| Check.OverAbsolute |]
                            }

                            test "a dose over the absolute maximum is red when the norm range is in other units" {
                                [
                                    amoxDosage
                                        { ZFDR.DoseRange.empty with
                                            NormWeight = range (Some(10N, iu)) (Some(20N, iu)), kg
                                            AbsWeight = range None (Some(30N, mg)), kg
                                        }
                                ]
                                |> severitiesOf
                                |> Expect.equal "over the absolute maximum" [| Check.OverAbsolute |]
                            }

                            test "a norm range in other units is blue when the dose is within the absolute maximum" {
                                [
                                    amoxDosage
                                        { ZFDR.DoseRange.empty with
                                            NormWeight = range (Some(10N, iu)) (Some(20N, iu)), kg
                                            AbsWeight = range None (Some(100N, mg)), kg
                                        }
                                ]
                                |> severitiesOf
                                |> Expect.equal "cannot be checked" [| Check.IncomparableUnits |]
                            }

                            test "dosages that cannot be merged are blue, not left out" {
                                [
                                    amoxDosage { ZFDR.DoseRange.empty with Norm = range None (Some(10N, mg)) }
                                    amoxDosage { ZFDR.DoseRange.empty with Norm = range None (Some(10N, iu)) }
                                ]
                                |> severitiesOf
                                |> Expect.equal "cannot be checked" [| Check.IncomparableUnits |]
                            }

                            test "a dose in the norm range is still green" {
                                [
                                    amoxDosage
                                        { ZFDR.DoseRange.empty with
                                            NormWeight = range None (Some(60N, mg)), kg
                                            AbsWeight = range None (Some(100N, mg)), kg
                                        }
                                ]
                                |> severitiesOf
                                |> Expect.equal "within" [| Check.Within |]
                            }
                        ]

                    testList
                        "the dose check margin"
                        [
                            let mg v = v |> ValueUnit.singleWithUnit Units.Mass.milliGram
                            let limitValue = Option.map (Limit.getValueUnit >> ValueUnit.getValue)

                            // The message of a comparison, both messages when it is over and under.
                            let messageOf =
                                function
                                | Check.Comparison.InRange msg
                                | Check.Comparison.Over msg
                                | Check.Comparison.Under msg -> msg
                                | Check.Comparison.OverAndUnder(over, under) -> $"%s{over} %s{under}"
                                | Check.Comparison.NotApplicable
                                | Check.Comparison.CannotCheck -> ""

                            test "a norm dose is tested from 0.9 to 1.1 times the dose" {
                                let mm = mg 100N |> Some |> Check.normDoseRange

                                mm.Min |> limitValue |> Expect.equal "the minimum" (Some [| 90N |])
                                mm.Max |> limitValue |> Expect.equal "the maximum" (Some [| 110N |])
                            }

                            test "no norm dose gives an empty range" {
                                None |> Check.normDoseRange |> Expect.equal "empty" MinMax.empty
                            }

                            test "the margin raises the maximum and keeps the minimum" {
                                let mm =
                                    {
                                        Min = mg 10N |> Limit.inclusive |> Some
                                        Max = mg 100N |> Limit.exclusive |> Some
                                    }
                                    |> Check.withMargin (12N / 10N)

                                mm.Min |> limitValue |> Expect.equal "the minimum" (Some [| 10N |])
                                mm.Max |> limitValue |> Expect.equal "the maximum" (Some [| 120N |])
                                mm.Max
                                |> Option.map Limit.isInclusive
                                |> Expect.equal "still exclusive" (Some false)
                            }

                            test "a range without a maximum shows no margin" {
                                Check.checkInRangeOf
                                    (Some(12N / 10N))
                                    ""
                                    {
                                        Min = mg 10N |> Limit.inclusive |> Some
                                        Max = None
                                    }
                                    {
                                        Min = mg 5N |> Limit.inclusive |> Some
                                        Max = mg 5N |> Limit.inclusive |> Some
                                    }
                                |> messageOf
                                |> String.contains "(+"
                                |> Expect.isFalse "no margin text"
                            }

                            test "a range with a maximum shows the margin" {
                                Check.checkInRangeOf
                                    (Some(12N / 10N))
                                    ""
                                    {
                                        Min = None
                                        Max = mg 10N |> Limit.inclusive |> Some
                                    }
                                    {
                                        Min = mg 11N |> Limit.inclusive |> Some
                                        Max = mg 11N |> Limit.inclusive |> Some
                                    }
                                |> messageOf
                                |> Expect.stringContains "the margin text" "max 10 mg (+20%)"
                            }

                            test "no margin shows no margin" {
                                Check.checkInRangeOf
                                    None
                                    ""
                                    {
                                        Min = None
                                        Max = mg 10N |> Limit.inclusive |> Some
                                    }
                                    {
                                        Min = mg 11N |> Limit.inclusive |> Some
                                        Max = mg 11N |> Limit.inclusive |> Some
                                    }
                                |> messageOf
                                |> String.contains "(+"
                                |> Expect.isFalse "no margin text"
                            }

                            test "a margin of 1.2 is shown as +20%" {
                                Check.marginText (12N / 10N) |> Expect.equal "the text" " (+20%)"
                            }

                            test "the message shows the G-Standaard maximum and the margin" {
                                messagesAt false 45N 100N
                                |> Array.exists (String.contains "max 55 mg/kg boven max 45 mg/kg (+20%)")
                                |> Expect.isTrue "the G-Standaard maximum with the margin"
                            }

                            test "the message of a high-risk substance shows no margin" {
                                messagesAt true 45N 100N
                                |> Array.exists (String.contains "(+")
                                |> Expect.isFalse "no margin"
                            }

                            // The rule rate of at most 2 mg/kg per day is under 1.2 * 1.8 = 2.16, so with a margin
                            // it would be green.
                            test "a rate gets no margin" {
                                rateSeveritiesAt false (18N / 10N)
                                |> Expect.equal "over the norm" (set [ Check.AdvisoryOverNorm ])
                            }

                            test "a rate within the norm maximum is green" {
                                rateSeveritiesAt false 2N |> Expect.equal "within" (set [ Check.Within ])
                            }

                            // The sample dose rule is a norm dose of 50 mg/kg, so an order of it takes 45 to 55
                            // mg/kg. With the margin, a maximum of m mg/kg is tested as 1.2 m.
                            testList
                                "a substance that is not high risk"
                                [
                                    test "a norm dose on the norm maximum is green" {
                                        severitiesAt false 50N 100N |> Expect.equal "within" (set [ Check.Within ])
                                    }

                                    test "a norm dose whose order can reach over 1.2 times the norm maximum is orange" {
                                        // 55 > 1.2 * 45 = 54
                                        severitiesAt false 45N 100N
                                        |> Expect.equal "over the norm" (set [ Check.Within; Check.AdvisoryOverNorm ])
                                    }

                                    test "a norm dose on the absolute maximum is orange, not red" {
                                        // 55 <= 1.2 * 50 = 60
                                        severitiesAt false 40N 50N
                                        |> Expect.equal "over the norm" (set [ Check.AdvisoryOverNorm ])
                                    }

                                    test "a norm dose whose order can reach over 1.2 times the absolute maximum is red" {
                                        // 55 > 1.2 * 45 = 54
                                        severitiesAt false 40N 45N
                                        |> Expect.equal
                                            "over the absolute maximum"
                                            (set [ Check.AdvisoryOverNorm; Check.OverAbsolute ])
                                    }
                                ]

                            testList
                                "a high-risk substance"
                                [
                                    test "a norm dose whose order can reach over the norm maximum is orange" {
                                        // 55 > 50
                                        severitiesAt true 50N 100N
                                        |> Expect.equal "over the norm" (set [ Check.Within; Check.AdvisoryOverNorm ])
                                    }

                                    test "a norm dose whose order stays within the norm maximum is green" {
                                        severitiesAt true 55N 100N |> Expect.equal "within" (set [ Check.Within ])
                                    }

                                    test "a norm dose whose order can reach over the absolute maximum is red" {
                                        // 55 > 52
                                        severitiesAt true 40N 52N
                                        |> Expect.equal
                                            "over the absolute maximum"
                                            (set [ Check.AdvisoryOverNorm; Check.OverAbsolute ])
                                    }
                                ]

                            // extra and the n / (n + 1) amounts put a maximum just above or just below the limit
                            // that an order of 55 mg/kg reaches: 55 for a high-risk substance and 55 / 1.2 for
                            // another substance.
                            let limitOf highRisk = if highRisk then 55N else 55N / (12N / 10N)

                            testProperty
                                "a norm dose whose order stays within the norm maximum is green"
                                (fun (highRisk: bool) (extra: NonNegativeInt) (abs: NonNegativeInt) ->
                                    let normMax = limitOf highRisk + BigRational.fromInt extra.Get
                                    let absMax = normMax + BigRational.fromInt abs.Get

                                    severitiesAt highRisk normMax absMax = set [ Check.Within ]
                                )

                            testProperty
                                "a norm dose whose order can reach over the norm maximum is orange"
                                (fun (highRisk: bool) (under: PositiveInt) ->
                                    let n = BigRational.fromInt under.Get
                                    let normMax = limitOf highRisk - n / (n + 1N)

                                    severitiesAt highRisk normMax 100N |> Set.contains Check.AdvisoryOverNorm
                                )

                            testProperty
                                "a norm dose whose order can reach over the absolute maximum is always red"
                                (fun (highRisk: bool) (under: PositiveInt) ->
                                    let n = BigRational.fromInt under.Get
                                    let absMax = limitOf highRisk - n / (n + 1N)

                                    severitiesAt highRisk (absMax / 2N) absMax |> Set.contains Check.OverAbsolute
                                )
                        ]

                    testList
                        "a dose below the norm minimum"
                        [
                            let mg = Units.Mass.milliGram

                            let compare refRange testRange = Check.compareRanges None "" refRange testRange

                            test "a range under the minimum is under, and says so" {
                                match
                                    compare
                                        (range (Some(10N, mg)) (Some(20N, mg)))
                                        (range (Some(5N, mg)) (Some(15N, mg)))
                                with
                                | Check.Comparison.Under msg ->
                                    msg |> Expect.stringContains "the message" "min 5 mg onder min 10 mg"
                                | c -> failtest $"5 mg is under a minimum of 10 mg, not %A{c}"
                            }

                            test "a range over the maximum says so" {
                                match compare (range None (Some(20N, mg))) (range None (Some(30N, mg))) with
                                | Check.Comparison.Over msg ->
                                    msg |> Expect.stringContains "the message" "max 30 mg boven max 20 mg"
                                | c -> failtest $"30 mg is over a maximum of 20 mg, not %A{c}"
                            }

                            test "a range over the maximum and under the minimum is both" {
                                match
                                    compare
                                        (range (Some(10N, mg)) (Some(20N, mg)))
                                        (range (Some(5N, mg)) (Some(30N, mg)))
                                with
                                | Check.Comparison.OverAndUnder(over, under) ->
                                    over |> Expect.stringContains "the top" "max 30 mg boven max 20 mg"
                                    under |> Expect.stringContains "the bottom" "min 5 mg onder min 10 mg"
                                | c -> failtest $"5 to 30 mg is under 10 and over 20 mg, not %A{c}"
                            }

                            test "a minimum alone over the maximum is over" {
                                match compare (range None (Some(20N, mg))) (range (Some(30N, mg)) None) with
                                | Check.Comparison.Over _ -> ()
                                | c -> failtest $"at least 30 mg is over a maximum of 20 mg, not %A{c}"
                            }

                            // The sample dose rule is a norm dose of 50 mg/kg, so an order of it takes 45 to 55 mg/kg.
                            test "a norm dose whose order can go below the norm minimum is under the norm" {
                                // 45 < 50
                                severitiesIn false (Some 50N, Some 100N) (None, Some 200N)
                                |> Expect.equal "under the norm" (set [ Check.Within; Check.UnderNorm ])
                            }

                            test "the message says the dose is below the norm minimum" {
                                messagesIn false (Some 50N, Some 100N) (None, Some 200N)
                                |> Array.exists (String.contains "min 45 mg/kg onder min 50 mg/kg")
                                |> Expect.isTrue "under the norm minimum"
                            }

                            test "a norm dose whose order stays on the norm minimum is green" {
                                severitiesIn false (Some 45N, Some 100N) (None, Some 200N)
                                |> Expect.equal "within" (set [ Check.Within ])
                            }

                            test "a dose below an absolute minimum gives no signal" {
                                severitiesIn false (Some 40N, Some 100N) (Some 60N, Some 200N)
                                |> Expect.equal "within" (set [ Check.Within ])
                            }

                            test
                                "a norm dose whose order can go over the norm maximum and below the norm minimum gives both" {
                                // high risk, no margin: 45 < 48 and 55 > 52
                                severitiesIn true (Some 48N, Some 52N) (None, Some 200N)
                                |> Expect.equal
                                    "both sides"
                                    (set [ Check.Within; Check.AdvisoryOverNorm; Check.UnderNorm ])
                            }

                            test "a dose under the norm minimum and over the absolute maximum gives both" {
                                // high risk, no margin: 45 < 48 and 55 > 54; over the absolute maximum replaces over
                                // the norm
                                severitiesIn true (Some 48N, Some 52N) (None, Some 54N)
                                |> Expect.equal "both sides" (set [ Check.Within; Check.OverAbsolute; Check.UnderNorm ])
                            }

                            // The margin raises only a maximum, so the minimum is the same for both kinds of
                            // substance. 45 * n / (n + 1) is below 45 and 45 + n / (n + 1) is above it.
                            testProperty
                                "a norm dose whose order stays above the norm minimum is green"
                                (fun (highRisk: bool) (under: PositiveInt) ->
                                    let n = BigRational.fromInt under.Get
                                    let normMin = 45N * n / (n + 1N)

                                    severitiesIn highRisk (Some normMin, Some 100N) (None, Some 200N) =
                                        set [ Check.Within ]
                                )

                            testProperty
                                "a norm dose whose order can go below the norm minimum is always under the norm"
                                (fun (highRisk: bool) (over: PositiveInt) ->
                                    let n = BigRational.fromInt over.Get
                                    let normMin = 45N + n / (n + 1N)

                                    severitiesIn highRisk (Some normMin, Some 100N) (None, Some 200N)
                                    = set [ Check.Within; Check.UnderNorm ]
                                )

                            testProperty
                                "an absolute minimum never gives a signal"
                                (fun (highRisk: bool) (extra: NonNegativeInt) ->
                                    let absMin = 45N + BigRational.fromInt extra.Get

                                    severitiesIn highRisk (Some 40N, Some 100N) (Some absMin, Some 200N)
                                    = set [ Check.Within ]
                                )
                        ]
                ]


    /// External formulary links: `Source.getLink` is pure over an NKF index
    /// that may be empty, and `SourceLoader` is the IO leaf that must fail as a `Result`.
    module SourceLinkTests =

        let private ftk = Source.identified "FTK"
        let private nkf = Source.identified "NKF"
        let private label = GenericLabel.fromShorthand

        let private meds: Source.NKFMedication list =
            [
                {
                    Generic = "paracetamol"
                    Id = "123"
                }
                {
                    Generic = "amoxicilline + clavulaanzuur"
                    Id = "456"
                }
            ]

        let tests =
            testList
                "Source links"
                [
                    testList
                        "Source.name"
                        [
                            for source, expected in
                                [
                                    nkf, "Kinderformularium"
                                    ftk, "Farmacotherapeutisch Kompas"
                                    Source.other "Lareb", "Lareb"
                                    Source.other "", "Lokaal"
                                    Source.other " ", "Lokaal"
                                ] do
                                test $"%A{source} is %s{expected}" {
                                    source |> Source.name |> Expect.equal "the name" expected
                                }
                        ]

                    test "FTK link files the generic under its first letter" {
                        // Verified live: .../preparaatteksten/n/paracetamol is a 404,
                        // .../preparaatteksten/p/paracetamol is the monograph.
                        let exp =
                            "[Farmacotherapeutisch Kompas](https://www.farmacotherapeutischkompas.nl/bladeren/preparaatteksten/p/paracetamol#doseringen)"

                        Source.getLink Set.empty [] ftk "ORAAL" (label "paracetamol")
                        |> Expect.equal $"FTK link should be {exp}" (Some exp)
                    }

                    test "FTK link is lower case and slugs '/' to '-'" {
                        let exp =
                            "[Farmacotherapeutisch Kompas](https://www.farmacotherapeutischkompas.nl/bladeren/preparaatteksten/a/amoxicilline-clavulaanzuur#doseringen)"

                        Source.getLink Set.empty meds ftk "ORAAL" (label "Amoxicilline/Clavulaanzuur")
                        |> Expect.equal $"FTK link should be {exp}" (Some exp)
                    }

                    test "brand- and form-qualified labels link on the base generic" {
                        let ftkExp =
                            "[Farmacotherapeutisch Kompas](https://www.farmacotherapeutischkompas.nl/bladeren/preparaatteksten/p/paracetamol#doseringen)"

                        let nkfExp =
                            "[Kinderformularium](https://www.kinderformularium.nl/geneesmiddel/123/paracetamol)"

                        let brand = GenericLabel.fromGenericBrand "paracetamol" "Panadol"
                        let form = GenericLabel.fromGenericForm "paracetamol" "zetpil"

                        Source.getLink Set.empty meds ftk "ORAAL" brand
                        |> Expect.equal "FTK, brand qualified" (Some ftkExp)
                        Source.getLink Set.empty meds ftk "ORAAL" form
                        |> Expect.equal "FTK, form qualified" (Some ftkExp)

                        Source.getLink Set.empty meds nkf "ORAAL" brand
                        |> Expect.equal "NKF, brand qualified" (Some nkfExp)

                        Source.getLink Set.empty meds nkf "ORAAL" form
                        |> Expect.equal "NKF, form qualified" (Some nkfExp)
                    }

                    test "FTK link does not need the NKF index" {
                        Source.getLink Set.empty [] ftk "ORAAL" (label "paracetamol")
                        |> Expect.equal
                            "same link with and without index"
                            (Source.getLink Set.empty meds ftk "ORAAL" (label "paracetamol"))
                    }

                    test "FTK link is None for an empty label" {
                        Source.getLink Set.empty [] ftk "ORAAL" (label "")
                        |> Expect.isNone "no page for an empty generic"
                    }

                    test "the source FK gets no link" {
                        Source.getLink Set.empty meds (Source.identified "FK") "ORAAL" (label "paracetamol")
                        |> Expect.isNone "no link"
                    }

                    test "NKF link is None when the index is empty" {
                        Source.getLink Set.empty [] nkf "ORAAL" (label "paracetamol")
                        |> Expect.isNone "empty index (site unreachable) drops NKF links"
                    }

                    test "NKF link is built from the index id and the slugged label" {
                        let exp =
                            "[Kinderformularium](https://www.kinderformularium.nl/geneesmiddel/456/amoxicilline-clavulaanzuur)"

                        Source.getLink Set.empty meds nkf "ORAAL" (label "amoxicilline/clavulaanzuur")
                        |> Expect.equal $"NKF link should be {exp}" (Some exp)
                    }

                    test "NKF index match is case-insensitive" {
                        Source.getLink Set.empty meds nkf "ORAAL" (label "Paracetamol")
                        |> Option.map (String.contains "/geneesmiddel/123/")
                        |> Expect.equal "matched entry 123" (Some true)
                    }

                    test "NKF link is None when the generic is not in the index" {
                        Source.getLink Set.empty meds nkf "ORAAL" (label "ibuprofen")
                        |> Expect.isNone "not indexed"
                    }

                    test "other sources have no link" {
                        Source.getLink Set.empty meds (Source.other "Lokaal") "ORAAL" (label "paracetamol")
                        |> Expect.isNone "no external formulary"
                    }

                    testList
                        "an NKF name with an addition in parentheses"
                        [
                            // The NKF index entries as the loader stores them: trimmed and in lower case.
                            let meds: Source.NKFMedication list =
                                [
                                    "paracetamol", "123"
                                    "adrenaline (epinefrine)", "441"
                                    "(fos)aprepitant", "500"
                                    "beclometason+formoterol (combinatiepreparaat)", "600"
                                    "ibuprofen", "700"
                                    "ibuprofen (neonataal)", "701"
                                    "aciclovir (cutaan)", "801"
                                    "aciclovir (oculair)", "802"
                                    "aciclovir (oraal en intraveneus)", "803"
                                    "hydroxocobalamine (antidotum)", "901"
                                    "hydroxocobalamine (vitamine b12)", "902"
                                ]
                                |> List.map (fun (generic, id) ->
                                    {
                                        Generic = generic
                                        Id = id
                                    }
                                )

                            let nkfLink id slug =
                                Some
                                    $"[Kinderformularium](https://www.kinderformularium.nl/geneesmiddel/%s{id}/%s{slug})"

                            test "a generic that equals the whole NKF name links that entry" {
                                Source.getLink Set.empty meds nkf "ORAAL" (label "paracetamol")
                                |> Expect.equal "the link" (nkfLink "123" "paracetamol")
                            }

                            test "a generic that equals the NKF name without its addition links that entry" {
                                Source.getLink Set.empty meds nkf "INTRAVENEUS" (label "adrenaline")
                                |> Expect.equal "the link" (nkfLink "441" "adrenaline")
                            }

                            test "an addition in front of the name is left out too" {
                                Source.getLink Set.empty meds nkf "ORAAL" (label "aprepitant")
                                |> Expect.equal "the link" (nkfLink "500" "aprepitant")
                            }

                            test "a combination with an addition links on the generics joined by a slash" {
                                Source.getLink Set.empty meds nkf "INHALATIE" (label "beclometason/formoterol")
                                |> Expect.equal "the link" (nkfLink "600" "beclometason-formoterol")
                            }

                            test "an entry with the whole name goes before an entry with an addition" {
                                Source.getLink Set.empty meds nkf "INTRAVENEUS" (label "ibuprofen")
                                |> Expect.equal "the link" (nkfLink "700" "ibuprofen")
                            }

                            for route, id in [ "CUTAAN", "801"; "OCULAIR", "802"; "ORAAL", "803"; "INTRAVENEUS", "803" ] do
                                test $"the route %s{route} chooses entry %s{id} of the entries with the same name" {
                                    Source.getLink Set.empty meds nkf route (label "aciclovir")
                                    |> Expect.equal "the link" (nkfLink id "aciclovir")
                                }

                            test "a route that is in no addition gives no link" {
                                Source.getLink Set.empty meds nkf "RECTAAL" (label "aciclovir")
                                |> Expect.isNone "no link"
                            }

                            test "additions that are not routes give no link" {
                                Source.getLink Set.empty meds nkf "INTRAMUSCULAIR" (label "hydroxocobalamine")
                                |> Expect.isNone "no link"
                            }

                            test "a generic that is not in the index gives no link" {
                                Source.getLink Set.empty meds nkf "ORAAL" (label "epinefrine")
                                |> Expect.isNone "no link"
                            }

                            test "the FTK link does not use the route" {
                                Source.getLink Set.empty meds ftk "" (label "aciclovir")
                                |> Expect.equal
                                    "the same link"
                                    (Source.getLink Set.empty meds ftk "OCULAIR" (label "aciclovir"))
                            }
                        ]

                    testList
                        "Source.tryFindNKFMedication with the route words of the dose rules"
                        [
                            // The route words as the resources build them from the routes of the dose rules.
                            let routeWords =
                                [| "INTRAVENEUS"; "NASAAL"; "OCULAIR"; "Cutaan"; "TRANSDERMAAL" |]
                                |> Array.map String.toLower
                                |> Set.ofArray

                            // The NKF index entries as the loader stores them: trimmed and in lower case.
                            let meds: Source.NKFMedication list =
                                [
                                    "adrenaline (epinefrine)", "441"
                                    "ferricarboxymaltose (ijzer parenteraal)", "450"
                                    "fentanyl (transdermaal en nasaal)", "3"
                                    "fentanyl  parenteraal", "543"
                                    "aciclovir (cutaan)", "801"
                                    "aciclovir (oculair)", "802"
                                    "aciclovir (oraal en intraveneus)", "803"
                                ]
                                |> List.map (fun (generic, id) ->
                                    {
                                        Generic = generic
                                        Id = id
                                    }
                                )

                            let idOf route gen =
                                gen |> Source.tryFindNKFMedication routeWords meds route |> Option.map _.Id

                            test "a single entry with an addition without a route word links" {
                                "adrenaline" |> idOf "INTRAVENEUS" |> Expect.equal "the entry" (Some "441")
                            }

                            test "an addition that is not a route word, as parenteraal, links" {
                                "ferricarboxymaltose"
                                |> idOf "INTRAVENEUS"
                                |> Expect.equal "the entry" (Some "450")
                            }

                            test "a single entry with the route of the rule in its addition links" {
                                "fentanyl" |> idOf "NASAAL" |> Expect.equal "the entry" (Some "3")
                            }

                            test "a single entry with another route in its addition gives no link" {
                                "fentanyl" |> idOf "INTRAVENEUS" |> Expect.isNone "no link"
                            }

                            test "a word that is a route of no dose rule does not block the link" {
                                "fentanyl"
                                |> Source.tryFindNKFMedication Set.empty meds "INTRAVENEUS"
                                |> Option.map _.Id
                                |> Expect.equal "the entry" (Some "3")
                            }

                            test "the route still chooses between entries with the same name" {
                                "aciclovir" |> idOf "OCULAIR" |> Expect.equal "the entry" (Some "802")
                            }

                            test "getLink passes the route words on" {
                                Source.getLink routeWords meds nkf "INTRAVENEUS" (label "fentanyl")
                                |> Expect.isNone "no link"
                            }
                        ]

                    test "noLinks never finds a link" {
                        Source.noLinks ftk "ORAAL" (label "paracetamol") |> Expect.isNone "FTK"
                        Source.noLinks nkf "ORAAL" (label "paracetamol") |> Expect.isNone "NKF"
                    }

                    test "fetchNKFMedicationsFrom returns Error, not an exception, when unreachable" {
                        // Port 9 (discard) on the loopback: refused immediately, no DNS.
                        let url = "http://127.0.0.1:9/geneesmiddelen.json"

                        match SourceLoader.fetchNKFMedicationsFrom url with
                        | Ok _ -> failtest "expected Error"
                        | Error [ ErrorMsg(content, Some _) ] ->
                            let text = content |> MessageContent.toText
                            text |> String.contains url |> Expect.isTrue "message names the url"

                            text
                            |> String.contains "could not fetch"
                            |> Expect.isTrue "message says what failed"
                        | Error msgs -> failtest $"expected one ErrorMsg with the exception, got %A{msgs}"
                    }
                ]


    module DoseRulePrintTests =

        let doseRule patientText scheduleText =
            {
                Id = HashId.ofFields [ "1" ]
                DataId = RuleDataId.empty
                GrpNo = 0
                Source = Other ""
                SourceText = ""
                Indication = "Milde pijn en koorts"
                Generic =
                    {
                        Label = Shorthand "paracetamol"
                        Form = Solid "tablet"
                        Products = []
                    }
                Route = "ORAAL"
                PatientText = patientText
                PatientCategory = PatientCategory.empty
                ScheduleText = scheduleText
                DoseType = Discontinuous ""
                AdjustUnit = None
                Frequencies = None
                AdministrationTime = MinMax.empty
                IntervalTime = MinMax.empty
                Duration = MinMax.empty
                FormLimit = None
                ComponentLimits = [||]
                RenalRuleSource = None
                Validated = None
                Check =
                    {
                        FreqCheck = None
                        DoseCheck = None
                    }
            }


        let noLink: Source.LinkProvider = fun _ _ _ -> None


        let patient = "Kinderen 1 tot 18 jaar"


        let schedule = "10 mg/kg/dosis 4 dd"


        let tests =
            testList
                "Formulary print"
                [
                    test "prints the patient text after the link and the schedule text on the next line" {
                        [| doseRule patient schedule |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> Expect.stringContains "patient and schedule" $"\n\n*Lokaal*: %s{patient}  \n%s{schedule}"
                    }

                    test "prints only the schedule text when the patient text is empty" {
                        [| doseRule "" schedule |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> Expect.stringContains "schedule only" $"\n\n*Lokaal*: %s{schedule}"
                    }

                    test "prints only the patient text when the schedule text is empty" {
                        [| doseRule patient "" |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> fun md ->
                            md |> Expect.stringContains "patient" $"\n\n*Lokaal*: %s{patient}"
                            md |> String.contains $"%s{patient}  \n" |> Expect.isFalse "no line break"
                    }

                    test "leaves out the patient text when the rules have different patient texts" {
                        [| doseRule patient schedule; doseRule "Kinderen 1 tot 6 jaar" schedule |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> fun md ->
                            md |> Expect.stringContains "schedule only" $"\n\n*Lokaal*: %s{schedule}"
                            md |> String.contains patient |> Expect.isFalse "no patient text"
                    }

                    test "leaves out the schedule text when the rules have different schedule texts" {
                        [| doseRule patient schedule; doseRule patient "15 mg/kg/dosis 3 dd" |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> fun md ->
                            md |> Expect.stringContains "patient only" $"\n\n*Lokaal*: %s{patient}"
                            md |> String.contains schedule |> Expect.isFalse "no schedule text"
                    }

                    test "prints no source line when the rules have different patient and schedule texts" {
                        [| doseRule patient schedule; doseRule "" "15 mg/kg/dosis 3 dd" |]
                        |> DoseRule.Print.toMarkdown noLink
                        |> String.contains "*Lokaal*"
                        |> Expect.isFalse "no source line"
                    }

                    testList
                        "a source without a link is written by its name in italics"
                        [
                            for source, expected in
                                [
                                    Source.identified "NKF", "*Kinderformularium*"
                                    Source.identified "FTK", "*Farmacotherapeutisch Kompas*"
                                    Source.other "Lareb", "*Lareb*"
                                    Source.other "", "*Lokaal*"
                                ] do
                                test $"%A{source} gives %s{expected}" {
                                    [| { doseRule patient "" with Source = source } |]
                                    |> DoseRule.Print.toMarkdown noLink
                                    |> Expect.stringContains "the source line" $"\n\n%s{expected}: %s{patient}"
                                }
                        ]

                    test "prints the formulary link of the source" {
                        let link: Source.LinkProvider = fun _ _ _ -> Some "[Kinderformularium](https://example.org)"

                        [| doseRule patient schedule |]
                        |> DoseRule.Print.toMarkdown link
                        |> Expect.stringContains
                            "link"
                            $"\n\n[Kinderformularium](https://example.org): %s{patient}  \n%s{schedule}"
                    }
                ]


    /// The Id of a dose rule: dose rules that differ in a field of their patient category or in the unit group of
    /// their products have different Ids.
    module DoseRuleIdTests =

        open Informedica.GenCore.Lib.Ranges


        let rule = DoseRulePrintTests.doseRule "" ""


        let idOf patientCategory =
            { rule with PatientCategory = patientCategory }
            |> DoseRule.setDoseRuleHashId MassGroup


        let empty = PatientCategory.empty


        let range u min max =
            {
                Min = min |> Option.map (ValueUnit.singleWithUnit u >> Inclusive)
                Max = max |> Option.map (ValueUnit.singleWithUnit u >> Exclusive)
            }


        let tests =
            testList
                "DoseRule.Id"
                [
                    test "the same patient category gives the same Id" {
                        empty |> idOf |> Expect.equal "the same Id" (empty |> idOf)
                    }

                    testList
                        "another value of a field gives another Id"
                        [
                            let m2 = Units.BSA.m2
                            let kg = Units.Weight.kiloGram
                            let day = Units.Time.day

                            for field, category in
                                [
                                    "location", { empty with Location = Some "UMCU" }
                                    "department", { empty with Department = Some "ICK" }
                                    "gender", { empty with Gender = Male }
                                    "adult", { empty with Age = IsAdult }
                                    "age", { empty with Age = range day (Some 30N) None |> AbsoluteAge }
                                    "weight", { empty with Weight = range kg None (Some 10N) }
                                    "BSA", { empty with BSA = range m2 None (Some(3N / 5N)) }
                                    "gestational age", { empty with GestAge = range day None (Some 259N) }
                                    "postmenstrual age", { empty with PMAge = range day (Some 259N) None }
                                ] do
                                test $"%s{field}" { category |> idOf |> Expect.notEqual "another Id" (empty |> idOf) }
                        ]

                    test "another unit group gives another Id" {
                        rule
                        |> DoseRule.setDoseRuleHashId MassGroup
                        |> Expect.notEqual "another Id" (rule |> DoseRule.setDoseRuleHashId VolumeGroup)
                    }

                    test "general unit groups with different units give two Ids" {
                        rule
                        |> DoseRule.setDoseRuleHashId (GeneralGroup "dosis")
                        |> Expect.notEqual "another Id" (rule |> DoseRule.setDoseRuleHashId (GeneralGroup "stuk"))
                    }

                    test "the same general unit group gives the same Id" {
                        rule
                        |> DoseRule.setDoseRuleHashId (GeneralGroup "dosis")
                        |> Expect.equal "the same Id" (rule |> DoseRule.setDoseRuleHashId (GeneralGroup "dosis"))
                    }

                    test "two locations give two Ids" {
                        { empty with Location = Some "UMCU" }
                        |> idOf
                        |> Expect.notEqual "another Id" ({ empty with Location = Some "AMC" } |> idOf)
                    }

                    test "a minimum and a maximum of the same value give two Ids" {
                        { empty with BSA = range Units.BSA.m2 (Some(3N / 5N)) None }
                        |> idOf
                        |> Expect.notEqual
                            "another Id"
                            ({ empty with BSA = range Units.BSA.m2 None (Some(3N / 5N)) } |> idOf)
                    }

                    test "limits that differ past three decimals give two Ids" {
                        let upTo max = { empty with BSA = range Units.BSA.m2 None (Some max) } |> idOf

                        upTo (6001N / 10000N) |> Expect.notEqual "another Id" (upTo (6002N / 10000N))
                    }

                    test "an inclusive and an exclusive limit of the same value give two Ids" {
                        let upTo limit =
                            { empty with
                                Weight =
                                    {
                                        Min = None
                                        Max = 10N |> ValueUnit.singleWithUnit Units.Weight.kiloGram |> limit |> Some
                                    }
                            }
                            |> idOf

                        upTo Inclusive |> Expect.notEqual "another Id" (upTo Exclusive)
                    }
                ]


    /// The boxed resource registry engine (approach a) + GStand as a
    /// function-valued resource. Engine validated in Scripts/ResourcesRegistryImpl.fsx
    /// (incl. live load parity); these are the in-CI unit checks.
    module DepartmentsTests =

        open Informedica.Utils.Lib
        open Expecto
        open Expecto.Flip
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib
        open Informedica.GenForm.Lib.Resources


        let reconstitutionOf location dep : Reconstitution =
            {
                GPK = "1"
                Route = "iv"
                Location = location
                Department = dep
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                SolventVolume = Units.Volume.milliLiter |> ValueUnit.singleWithValue 10N
                ExpansionVolume = None
                Solvent = "NaCl 0,9%"
                ShelfLife = None
                Notes = None
            }


        let solutionRowOf location dep : SolutionRuleData =
            {
                Id = HashId.empty
                RowId = HashId.empty
                RowNo = 0
                RuleId = HashId.empty
                GPKs = [||]
                HPKs = [||]
                SourceText = ""
                ShelfLife = None
                ShelfTemp = ""
                MinPh = None
                MaxPh = None
                CombY = []
                NonCombY = []
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = "paracetamol"
                Form = ""
                Route = "iv"
                Indication = ""
                Location = location
                Department = dep
                CVL = ""
                PVL = ""
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                MinGestAge = None
                MaxGestAge = None
                MinDose = None
                MaxDose = None
                DoseType = ""
                DoseText = ""
                Diluents = []
                Div = None
                Volumes = [||]
                MinVol = None
                MaxVol = None
                MinVolAdj = None
                MaxVolAdj = None
                AdjustUnit = ""
                MinPerc = None
                MaxPerc = None
                Component = ""
                Substance = ""
                Unit = ""
                Quantities = [||]
                MinQty = None
                MaxQty = None
                MinQtyAdj = None
                MaxQtyAdj = None
                MinDrip = None
                MaxDrip = None
                MinConc = None
                MaxConc = None
            }


        let doseRowOf location dep =
            let d = DoseRuleProductTests.mkData "paracetamol" "oral" "" "" [||] [||]

            { d with
                Patient =
                    { d.Patient with
                        Location = location
                        Dep = dep
                    }
            }


        let tests =
            testList
                "the departments"
                [
                    test "the names are what the rules name, distinct and sorted, blanks ignored" {
                        [ Some "NEO"; Some "ICC"; None; Some "NEO"; Some " "; Some "ICC" ]
                        |> distinctNames
                        |> Expect.equal "ICC, NEO" [| "ICC"; "NEO" |]
                    }

                    test "the names come from the dose rules, the solution rules and the reconstitutions" {
                        Departments.ofRules
                            [| doseRowOf "" "PICU" |]
                            [| solutionRowOf None (Some "ICC") |]
                            [| reconstitutionOf None (Some "NEO") |]
                        |> Expect.equal "ICC, NEO, PICU" [| "ICC"; "NEO"; "PICU" |]
                    }

                    test "the locations come from the dose rules, the solution rules and the reconstitutions" {
                        Locations.ofRules
                            [| doseRowOf "UMCU" ""; doseRowOf " UMCU " ""; doseRowOf " " "" |]
                            [| solutionRowOf (Some "AMC") None; solutionRowOf None None |]
                            [| reconstitutionOf (Some "UZA") None; reconstitutionOf None None |]
                        |> Expect.equal "AMC, UMCU, UZA" [| "AMC"; "UMCU"; "UZA" |]
                    }

                    test "a department is known when a rule names it" {
                        let deps = distinctNames [ Some "NEO" ]
                        "NEO" |> Departments.isKnown deps |> Expect.isTrue "NEO"
                        "ICU" |> Departments.isKnown deps |> Expect.isFalse "ICU"
                    }

                    test "a provider whose rules did not load answers no departments" {
                        let provider: IResourceProvider =
                            CachedResourceProvider(
                                Informedica.Logging.Lib.Logging.noOp,
                                (fun () ->
                                    Error
                                        [ ErrorMsg(MessageContent.create MessageKind.LoadFailed [] "no sheet", None) ]
                                ),
                                None
                            )

                        provider.GetDepartments() |> Expect.isEmpty "no departments"
                        provider.GetLocations() |> Expect.isEmpty "no locations"
                    }

                    test "the normal-value rows and tables are registered resources over the four sheets" {
                        let registry = defaultRegistry Informedica.Logging.Lib.Logging.noOp (Workbook.Source.UrlId "")

                        [ Keys.normalValueRows.Name; Keys.normalValueTables.Name ]
                        |> List.forall (fun name -> registry |> Map.containsKey name)
                        |> Expect.isTrue "registered"

                        Informedica.GenCore.Lib.Patients.NormalValueTables.sheets
                        |> Expect.equal
                            "the four sheets"
                            [ "norm_weight"; "norm_height"; "norm_weight_neo"; "norm_height_neo" ]
                    }

                    test "normal-value rows that parse give the tables, without a warning" {
                        let header = [| "sex"; "age"; "p3"; "mean"; "p97" |]

                        Map.ofList
                            [
                                "norm_weight", [| header; [| "M"; "2"; "10"; "12"; "14" |] |]
                                "norm_height", [| header; [| "M"; "2"; "80"; "87"; "94" |] |]
                                "norm_weight_neo", [| header |]
                                "norm_height_neo", [| header |]
                            ]
                        |> normalValueTablesOf
                        |> fun (tables, msgs) -> tables |> Option.map _.Weights.Length, msgs
                        |> Expect.equal "one weight row, no warning" (Some 1, [])
                    }

                    test "normal-value rows that do not parse give no tables, and a warning for every error" {
                        let header = [| "sex"; "age"; "p3"; "mean"; "p97" |]

                        Map.ofList
                            [
                                "norm_weight", [| header; [| "B"; "2"; "x"; "12"; "14" |] |]
                                "norm_height", [| header |]
                                "norm_weight_neo", [| header |]
                            ]
                        |> normalValueTablesOf
                        |> Expect.equal
                            "none, three warnings"
                            (None,
                             [
                                 Warning(
                                     MessageContent.create
                                         MessageKind.NormalValues
                                         [ "norm_weight"; "row 2" ]
                                         "the sex 'B' is not M or F"
                                 )
                                 Warning(
                                     MessageContent.create
                                         MessageKind.NormalValues
                                         [ "norm_weight"; "row 2" ]
                                         "no number in p3"
                                 )
                                 Warning(MessageContent.create MessageKind.NormalValues [ "norm_height_neo" ] "missing")
                             ])
                    }

                    test "no normal-value rows give no tables and no second warning" {
                        Map.empty |> normalValueTablesOf |> Expect.equal "none, no warning" (None, [])
                    }

                    test "the calculation weights and heights are a registered resource over two sheets" {
                        defaultRegistry Informedica.Logging.Lib.Logging.noOp (Workbook.Source.UrlId "")
                        |> Map.containsKey Keys.calculationWeightsAndHeights.Name
                        |> Expect.isTrue "registered"

                        Informedica.GenCore.Lib.Patients.CalculationWeightsAndHeights.sheets
                        |> Expect.equal "the two sheets" [ "calc_weight"; "calc_height" ]
                    }

                    test "calculation weight and height rows give them with a warning for each correction" {
                        Map.ofList
                            [
                                "calc_weight", [| [| "WeightKg" |]; [| "1" |]; [| "1" |] |]
                                "calc_height", [| [| "HeightCm" |]; [| "50" |] |]
                            ]
                        |> calculationWeightsAndHeightsOf
                        |> Result.map (fun (calc, msgs) -> calc.Weights.Length, msgs)
                        |> Expect.equal
                            "one weight, one warning"
                            (Ok(
                                1,
                                [
                                    Warning(
                                        MessageContent.create
                                            MessageKind.CalculationWeightsAndHeights
                                            [ "calc_weight"; "row 3" ]
                                            "a value a row above it holds, the value is used once"
                                    )
                                ]
                            ))
                    }

                    test "the eGFR band rows and options are registered resources" {
                        let registry = defaultRegistry Informedica.Logging.Lib.Logging.noOp (Workbook.Source.UrlId "")

                        [ Keys.egfrBandRows.Name; Keys.egfrBandOptions.Name ]
                        |> List.forall (fun name -> registry |> Map.containsKey name)
                        |> Expect.isTrue "registered"
                    }

                    test "eGFR band rows give the options with a warning for each problem" {
                        [|
                            [| "MinEGFR"; "MaxEGFR"; "Band" |]
                            [| "50"; ""; "> 50" |]
                            [| "30"; "50"; "30 - 50" |]
                            [| "10"; "30"; "10 - 30" |]
                        |]
                        |> egfrBandOptionsOf
                        |> fun (options, msgs) -> options.Length, msgs
                        |> Expect.equal
                            "three options, one warning"
                            (3,
                             [
                                 Warning(
                                     MessageContent.create
                                         MessageKind.EGFRBands
                                         [ "egfr_bands" ]
                                         "no row with MinEGFR '' and MaxEGFR '10'"
                                 )
                             ])
                    }

                    test "no eGFR band rows give no options and no second warning" {
                        [||] |> egfrBandOptionsOf |> Expect.equal "nothing" ([], [])
                    }

                    test "a calculation weight that rounds to 0 is named with its row and value" {
                        CoreNormalValueSheetError.RoundsToZero("calc_weight", 2, "0.0004")
                        |> normalValueSheetError
                        |> Expect.equal
                            "the content"
                            (MessageContent.create
                                MessageKind.CalculationWeightsAndHeights
                                [ "calc_weight"; "row 2" ]
                                "'0.0004' rounds to 0")
                    }

                    test "calculation weight and height rows that hold an error give an error for each" {
                        Map.ofList [ ("calc_weight", [| [| "WeightKg" |]; [| "x" |] |]) ]
                        |> calculationWeightsAndHeightsOf
                        |> Result.mapError (List.map FormLogging.formatMessage)
                        |> Expect.equal
                            "two errors"
                            (Error
                                [
                                    "Calculation weights and heights: calc_weight, row 2: 'x' is not a positive number"
                                    "Calculation weights and heights: calc_height: missing"
                                ])
                    }

                    test
                        "the registry derives it from the dose-rule rows, the solution-rule rows and the reconstitutions, once" {
                        let mutable loads = 0
                        let defaults = defaultRegistry Informedica.Logging.Lib.Logging.noOp (Workbook.Source.UrlId "")

                        let registry =
                            Map
                                [
                                    Keys.doseRuleData.Name, ofResult (fun () -> Ok([||]: DoseRuleData[]))
                                    Keys.solutionRuleData.Name, ofResult (fun () -> Ok([||]: SolutionRuleData[]))
                                    Keys.reconstitution.Name,
                                    ofResult (fun () ->
                                        loads <- loads + 1

                                        Ok
                                            [|
                                                reconstitutionOf None (Some "NEO")
                                                reconstitutionOf None None
                                                reconstitutionOf None (Some "ICC")
                                            |]
                                    )
                                    Keys.departments.Name, defaults[Keys.departments.Name]
                                ]

                        let engine = LoadEngine registry
                        let deps = engine.Resolve Keys.departments
                        engine.Resolve Keys.departments |> ignore

                        deps |> Expect.equal "ICC, NEO" [| "ICC"; "NEO" |]
                        loads |> Expect.equal "the reconstitutions loaded once" 1
                    }
                ]


    module SolutionRuleFilterTests =

        open Informedica.GenForm.Lib.Types


        let day = Units.Time.day


        let range u min max =
            MinMax.createInclIncl (min |> ValueUnit.singleWithUnit u) (max |> ValueUnit.singleWithUnit u)


        /// A paracetamol iv solution rule for a patient category, named by its indication.
        let rule name patCat : SolutionRule =
            {
                Id = HashId.empty
                DataId = RuleDataId.empty
                SourceText = ""
                GPKs = [||]
                HPKs = [||]
                ShelfLife = None
                StorageCondition = ""
                MinPh = None
                MaxPh = None
                SameLine = [||]
                NotSameLine = [||]
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = "paracetamol"
                Form = None
                Route = "iv"
                Indication = Some name
                DoseType = NoDoseType
                PatientCategory = patCat
                Dose = MinMax.empty
                AdjustUnit = None
                Diluents = [||]
                SolutionLimit = SolutionRule.SolutionLimit.empty
                DilutionLimits = [||]
            }


        let rules =
            [|
                rule "any" PatientCategory.empty
                rule "neonate" { PatientCategory.empty with Age = range day 0N 28N |> AbsoluteAge }
                rule "under 10 kg" { PatientCategory.empty with Weight = range kg 0N 10N }
                rule "ICK" { PatientCategory.empty with Department = Some "ICK" }
                rule
                    "NEO neonate"
                    { PatientCategory.empty with
                        Department = Some "NEO"
                        Age = range day 0N 28N |> AbsoluteAge
                    }
            |]


        /// A child of 10 years, 32 kg and 140 cm, on the ICK.
        let child =
            TestPatient.unknown
            |> TestPatient.withDepartment (Some "ICK")
            |> TestPatient.withGender CoreGender.Male
            |> TestPatient.withAgeInDays 3650
            |> TestPatient.withWeightInKg 32N
            |> TestPatient.withHeightInCm 140N
            |> TestPatient.withAccess [ CoreAccess.PVL ]


        /// The indications of the rules a lookup for the patient finds.
        let matched pat =
            { Filter.solutionFilter with
                Generic = Some "paracetamol"
                PatientData = pat
            }
            |> fun filter -> rules |> SolutionRule.filter [||] filter
            |> Array.choose (fun (sr: SolutionRule) -> sr.Indication)


        /// A rule for any patient, a rule for UMCU, a rule for AMC and a rule for a female patient.
        let locationRules =
            [|
                rule "any" PatientCategory.empty
                rule "UMCU" { PatientCategory.empty with Location = Some "UMCU" }
                rule "AMC" { PatientCategory.empty with Location = Some "AMC" }
                rule "female" { PatientCategory.empty with Gender = Female }
            |]


        /// The indications of the location rules a lookup for the patient finds.
        let matchedByLocation pat =
            { Filter.solutionFilter with
                Generic = Some "paracetamol"
                PatientData = pat
            }
            |> fun filter -> locationRules |> SolutionRule.filter [||] filter
            |> Array.choose (fun (sr: SolutionRule) -> sr.Indication)


        let patientAt location = { TestPatient.unknown with Location = location }


        let tests =
            testList
                "SolutionRule.filter"
                [
                    test
                        "a lookup without a patient returns every solution rule, also those with an age or weight range" {
                        TestPatient.unknown
                        |> matched
                        |> Expect.equal "all five" [| "any"; "neonate"; "under 10 kg"; "ICK"; "NEO neonate" |]
                    }

                    test "a department alone selects the rules for that department and the rules for any" {
                        TestPatient.unknown
                        |> TestPatient.withDepartment (Some "NEO")
                        |> matched
                        |> Expect.equal "any, the ranges and NEO" [| "any"; "neonate"; "under 10 kg"; "NEO neonate" |]
                    }

                    test "the child gets the rule for any and the rule for its department" {
                        child |> matched |> Expect.equal "any and ICK" [| "any"; "ICK" |]
                    }

                    test "a child without a department gets only the rule for any" {
                        child
                        |> TestPatient.withDepartment None
                        |> matched
                        |> Expect.equal "any" [| "any" |]
                    }

                    test "a neonate on the NEO gets the rule for any, the ranges and the NEO rule" {
                        child
                        |> TestPatient.withDepartment (Some "NEO")
                        |> TestPatient.withAgeInDays 10
                        |> TestPatient.withWeightInKg 3N
                        |> matched
                        |> Expect.equal "any, the ranges and NEO" [| "any"; "neonate"; "under 10 kg"; "NEO neonate" |]
                    }

                    test "a patient with only a weight gets the rule for any and the weight range" {
                        TestPatient.unknown
                        |> TestPatient.withWeightInKg 5N
                        |> matched
                        |> Expect.equal "any and under 10 kg" [| "any"; "under 10 kg" |]
                    }

                    test "a lookup without a patient returns every solution rule, also those with a location" {
                        TestPatient.unknown
                        |> matchedByLocation
                        |> Expect.equal "all four" [| "any"; "UMCU"; "AMC"; "female" |]
                    }

                    test "a patient at a location gets the rules for that location and the rules without one" {
                        Some "UMCU"
                        |> patientAt
                        |> matchedByLocation
                        |> Expect.equal "no AMC" [| "any"; "UMCU"; "female" |]
                    }

                    test "the location of a rule matches apart from capitals and surrounding spaces" {
                        Some " umcu "
                        |> patientAt
                        |> matchedByLocation
                        |> Expect.equal "UMCU" [| "any"; "UMCU"; "female" |]
                    }

                    test "a patient with data but without a location gets no rule with a location" {
                        TestPatient.unknown
                        |> TestPatient.withGender CoreGender.Male
                        |> matchedByLocation
                        |> Expect.equal "no UMCU or AMC" [| "any"; "female" |]
                    }

                    test "the gender of a solution rule is not checked" {
                        { patientAt (Some "AMC") with Gender = CoreGender.Male }
                        |> matchedByLocation
                        |> Expect.contains "female" "female"
                    }
                ]


    module SolutionRuleLookupTests =

        open Informedica.GenForm.Lib.Types
        open Informedica.GenForm.Lib.Resources


        /// A solution rule for any patient with a generic, a form and a route.
        let rule generic form route : SolutionRule =
            {
                Id = HashId.empty
                DataId = RuleDataId.empty
                SourceText = ""
                GPKs = [||]
                HPKs = [||]
                ShelfLife = None
                StorageCondition = ""
                MinPh = None
                MaxPh = None
                SameLine = [||]
                NotSameLine = [||]
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = generic
                Form = form
                Route = route
                Indication = None
                DoseType = NoDoseType
                PatientCategory = PatientCategory.empty
                Dose = MinMax.empty
                AdjustUnit = None
                Diluents = [||]
                SolutionLimit = SolutionRule.SolutionLimit.empty
                DilutionLimits = [||]
            }


        let mapping: RouteMapping[] =
            [|
                {
                    Long = "INTRAVENEUS"
                    Short = "iv"
                }
                {
                    Long = "ORAAL"
                    Short = "or"
                }
            |]


        let rules =
            [|
                rule "paracetamol" (Some "infusievloeistof") "INTRAVENEUS"
                rule "paracetamol" None "ORAAL"
                rule "morfine" None "iv"
                rule "noradrenaline" (Some "concentraat") "INTRAVENEUS"
            |]


        let generics (rs: SolutionRule[]) = rs |> Array.map _.Generic


        /// The rules that a filter on an optional generic, form and route finds.
        let lookup generic form route =
            rules
            |> SolutionRule.filter
                mapping
                { Filter.solutionFilter with
                    Generic = generic
                    Form = form
                    Route = route
                }


        /// A provider that holds only the solution rules and the route mappings above.
        let provider =
            let notUsed () = raise (System.NotImplementedException "not used by the test")

            { new IResourceProvider with
                member _.Get _ = notUsed ()
                member _.GetData() = notUsed ()
                member _.GetUnitMappings() = notUsed ()
                member _.GetRouteMappings() = mapping
                member _.GetValidForms() = notUsed ()
                member _.GetFormRoutes() = notUsed ()
                member _.GetFormularyProducts() = notUsed ()
                member _.GetReconstitution() = notUsed ()
                member _.GetParenteralMeds() = notUsed ()
                member _.GetEnteralFeeding() = notUsed ()
                member _.GetProducts() = notUsed ()
                member _.GetDoseRules() = notUsed ()
                member _.GetSolutionRules() = rules
                member _.GetRenalRules() = notUsed ()
                member _.GetTotals() = notUsed ()
                member _.GetGStandProvider() = notUsed ()
                member _.GetDepartments() = notUsed ()
                member _.GetLocations() = notUsed ()
                member _.GetResourceInfo() = notUsed ()
            }


        let tests =
            testList
                "solution rules with an optional generic"
                [
                    test "a filter without criteria returns every rule" {
                        lookup None None None
                        |> generics
                        |> Expect.equal "all rules" (rules |> generics)
                    }

                    test "a generic is matched ignoring case" {
                        lookup (Some "Paracetamol") None None
                        |> generics
                        |> Expect.equal "both paracetamol rules" [| "paracetamol"; "paracetamol" |]
                    }

                    test "a rule without a form matches any form" {
                        lookup (Some "paracetamol") (Some "zetpil") None
                        |> Array.map _.Route
                        |> Expect.equal "the oral rule without a form" [| "ORAAL" |]
                    }

                    test "a form is matched ignoring case" {
                        lookup None (Some "Concentraat") None
                        |> generics
                        |> Expect.equal
                            "the rules with that form or without a form"
                            [| "paracetamol"; "morfine"; "noradrenaline" |]
                    }

                    test "a short route matches the long route of a rule through the route mapping" {
                        lookup None None (Some "iv")
                        |> generics
                        |> Expect.equal "the intravenous rules" [| "paracetamol"; "morfine"; "noradrenaline" |]
                    }

                    test "a long route matches the short route of a rule through the route mapping" {
                        lookup (Some "morfine") None (Some "INTRAVENEUS")
                        |> generics
                        |> Expect.equal "the morfine rule" [| "morfine" |]
                    }

                    test "a route that is not in the route mapping finds no rule" {
                        lookup None None (Some "rectaal") |> Expect.isEmpty "no rules"
                    }

                    test "a filter with a generic still checks the indication" {
                        [| { rule "paracetamol" None "INTRAVENEUS" with Indication = Some "pijn" } |]
                        |> SolutionRule.filter
                            mapping
                            { Filter.solutionFilter with
                                Generic = Some "paracetamol"
                                Indication = Some "koorts"
                            }
                        |> Expect.isEmpty "another indication"
                    }

                    test "Api.filterSolutionRules filters with the route mapping of the provider" {
                        Api.getSolutionRules provider
                        |> Api.filterSolutionRules provider { Filter.solutionFilter with Route = Some "or" }
                        |> generics
                        |> Expect.equal "the oral rule" [| "paracetamol" |]
                    }
                ]


    module ResourceRegistryTests =

        open Informedica.GenForm.Lib.Resources

        let private kInt name = ResourceKey.create<int> name

        let tests =
            testList
                "Resource registry (boxed engine)"
                [
                    test "typed round-trip: Resolve returns the registered value at 'T" {
                        let k = ResourceKey.create<string[]> "rt"
                        let reg = Map [ (k.Name, ofResult (fun () -> Ok [| "a"; "b" |])) ]
                        let v: string[] = LoadEngine(reg).Resolve k
                        v |> Expect.equal "round-trips" [| "a"; "b" |]
                    }

                    test "memoisation: a shared dependency loads once" {
                        let mutable n = 0
                        let leaf = kInt "leaf"
                        let a = kInt "a"
                        let b = kInt "b"

                        let reg =
                            Map
                                [
                                    leaf.Name,
                                    ofResult (fun () ->
                                        n <- n + 1
                                        Ok 1
                                    )
                                    a.Name, derive (fun r -> r.Get leaf + 1)
                                    b.Name, derive (fun r -> r.Get leaf + 2)
                                ]

                        let eng = LoadEngine reg
                        eng.Resolve a |> ignore
                        eng.Resolve b |> ignore
                        n |> Expect.equal "leaf loaded once" 1
                    }

                    test "cycle is detected" {
                        let a = kInt "ca"
                        let b = kInt "cb"

                        let reg = Map [ a.Name, derive (fun r -> r.Get b); b.Name, derive (fun r -> r.Get a) ]

                        let threw =
                            try
                                LoadEngine(reg).Resolve a |> ignore
                                false
                            with ResourceLoadError _ ->
                                true

                        threw |> Expect.isTrue "cyclic dependency raises"
                    }

                    test "fatal leaf error aborts the load" {
                        let k = kInt "bad"
                        let reg =
                            Map
                                [
                                    (k.Name,
                                     (fun _ ->
                                         Error
                                             [ ErrorMsg(MessageContent.create MessageKind.LoadFailed [] "boom", None) ]
                                     ))
                                ]

                        let threw =
                            try
                                LoadEngine(reg).Resolve k |> ignore
                                false
                            with ResourceLoadError es ->
                                es = [ ErrorMsg(MessageContent.create MessageKind.LoadFailed [] "boom", None) ]

                        threw |> Expect.isTrue "fatal error raises ResourceLoadError"
                    }

                    test "GStand is a function-valued resource (no ZIndex IO)" {
                        let mutable called = false

                        let fake: Check.GStandProvider =
                            fun _ _ _ _ ->
                                called <- true
                                []

                        let reg = Map [ (Keys.gStandProvider.Name, derive (fun _ -> fake)) ]
                        let gstand: Check.GStandProvider = LoadEngine(reg).Resolve Keys.gStandProvider
                        let out = gstand TestPatient.unknown "paracetamol" "tablet" "iv"

                        out |> Seq.isEmpty |> Expect.isTrue "fake provider returns empty"
                        called |> Expect.isTrue "function-valued resource was invoked"
                    }

                    test "ofResultOrDefault: Ok passes the value through without warnings" {
                        let k = kInt "opt-ok"
                        let reg = Map [ (k.Name, ofResultOrDefault "note" -1 (fun () -> Ok 42)) ]
                        let eng = LoadEngine reg

                        eng.Resolve k |> Expect.equal "value" 42
                        eng.Warnings |> Expect.equal "no warnings" []
                    }

                    test "ofResultOrDefault: Error yields the fallback and a prefixed Warning per error" {
                        let k = kInt "opt-err"

                        let reg =
                            Map
                                [
                                    (k.Name,
                                     ofResultOrDefault
                                         "not loaded"
                                         -1
                                         (fun () ->
                                             Error
                                                 [
                                                     ErrorMsg(
                                                         MessageContent.create MessageKind.LoadFailed [] "boom",
                                                         None
                                                     )
                                                     Warning(
                                                         MessageContent.create
                                                             MessageKind.DataNotRead
                                                             [ "Formulary" ]
                                                             "meh"
                                                     )
                                                 ]
                                         ))
                                ]

                        let eng = LoadEngine reg

                        eng.Resolve k |> Expect.equal "fallback served" -1

                        eng.Warnings
                        |> Expect.equal
                            "each error is a Warning with the note as the subject"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.ResourceNotLoaded
                                        [ "not loaded" ]
                                        "Loads that failed: boom"
                                )
                                Warning(
                                    MessageContent.create
                                        MessageKind.ResourceNotLoaded
                                        [ "not loaded" ]
                                        "Data not read: Formulary: meh"
                                )
                            ]
                    }

                    test "nkfLinkProvider degrades to FTK-only links when the fetch fails" {
                        // Mirrors the defaultRegistry entries, with the fetch replaced and no route words.
                        let reg =
                            Map
                                [
                                    Keys.nkfMedications.Name,
                                    ofResultOrDefault
                                        "NKF links not loaded"
                                        ([]: Source.NKFMedication list)
                                        (fun () ->
                                            Error
                                                [
                                                    ErrorMsg(
                                                        MessageContent.create
                                                            MessageKind.LoadFailed
                                                            []
                                                            "kinderformularium.nl down",
                                                        None
                                                    )
                                                ]
                                        )
                                    Keys.nkfLinkProvider.Name,
                                    derive (fun r ->
                                        (Source.getLink Set.empty (r.Get Keys.nkfMedications): Source.LinkProvider)
                                    )
                                ]

                        let eng = LoadEngine reg
                        let getLink: Source.LinkProvider = eng.Resolve Keys.nkfLinkProvider
                        let label = GenericLabel.fromShorthand "paracetamol"

                        getLink (Source.identified "FTK") "ORAAL" label
                        |> Expect.isSome "FTK link survives"

                        getLink (Source.identified "NKF") "ORAAL" label
                        |> Expect.isNone "NKF link is lost"

                        eng.Warnings
                        |> Expect.equal
                            "outage surfaces as a Warning"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.ResourceNotLoaded
                                        [ "NKF links not loaded" ]
                                        "Loads that failed: kinderformularium.nl down"
                                )
                            ]
                    }
                ]


    module SourceOnlyLoadTests =

        open System
        open System.IO
        open System.IO.Compression
        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources

        module Logging = Informedica.Logging.Lib.Logging


        /// The rules workbook of the browser tests.
        let rulesWorkbook =
            Path.Combine(__SOURCE_DIRECTORY__, "..", "Informedica.GenPRES.Browser.Tests", "Share", "rules.xlsx")


        /// Loads the workbook at path without the G-Standaard products.
        let load path = Workbook.Source.Path path |> loadSourceOnly Logging.noOp


        /// Runs the test with the path of a new file, and deletes the file afterwards.
        let withFile run =
            let path = Path.Combine(Path.GetTempPath(), $"genpres-%s{Guid.NewGuid().ToString()}.xlsx")

            try
                run path
            finally
                File.Delete path


        /// Renames a sheet of the workbook at path, so the load does not find the sheet.
        let renameSheet name path =
            use zip = ZipFile.Open(path, ZipArchiveMode.Update)
            let entry = zip.GetEntry "xl/workbook.xml"

            let xml =
                use reader = new StreamReader(entry.Open())
                reader.ReadToEnd()

            entry.Delete()
            use writer = new StreamWriter(zip.CreateEntry("xl/workbook.xml").Open())
            writer.Write(xml.Replace($"name=\"%s{name}\"", "name=\"Renamed\""))


        /// Returns the messages as one text.
        let textOf msgs = msgs |> Seq.map FormLogging.formatMessage |> String.concat "\n"


        let tests =
            testList
                "loadSourceOnly"
                [
                    test "a valid workbook loads without the G-Standaard products" {
                        match load rulesWorkbook with
                        | Error msgs -> failtest $"expected a load, got %A{msgs}"
                        | Ok loaded ->
                            loaded.State.Data.GenPresProducts |> Expect.isEmpty "no products are read"
                            loaded.State.Data.DoseRuleData |> Expect.isNonEmpty "the dose rules are read"

                            let provider: IResourceProvider = ResourceProvider loaded
                            provider.Get Keys.nkfMedications |> Expect.isEmpty "the index is empty"

                            // a failed fetch gives an empty index too, with this warning
                            loaded.State.Messages
                            |> Array.map FormLogging.formatMessage
                            |> Array.exists _.Contains("NKF links not loaded")
                            |> Expect.isFalse "the index is not fetched"
                    }

                    test "the error for a file that is not a workbook gives the reason" {
                        withFile (fun path ->
                            File.WriteAllText(path, "no workbook")

                            match load path with
                            | Ok _ -> failtest "expected an error"
                            | Error msgs ->
                                msgs
                                |> textOf
                                |> Expect.stringContains "the reason" "The bytes are not an xlsx workbook"
                        )
                    }

                    for sheet in
                        [
                            "DoseRules"
                            "SolutionRules"
                            "RenalRules"
                            "Reconstitution"
                            "Predilution"
                            "Formulary"
                            "Units"
                            "Routes"
                            "ValidForms"
                            "FormRoute"
                            "RuleSets"
                            "LinkRules"
                            "calc_weight"
                        ] do
                        test $"the error for a workbook without the sheet %s{sheet} names the sheet" {
                            withFile (fun path ->
                                File.Copy(rulesWorkbook, path)
                                path |> renameSheet sheet

                                match load path with
                                | Ok _ -> failtest "expected an error"
                                | Error msgs ->
                                    msgs
                                    |> textOf
                                    |> Expect.stringContains "the name" $"The workbook has no sheet '%s{sheet}'"
                            )
                        }

                    test "a workbook without the sheet Totals loads with a warning that names the sheet" {
                        withFile (fun path ->
                            File.Copy(rulesWorkbook, path)
                            path |> renameSheet "Totals"

                            match load path with
                            | Error msgs -> failtest $"expected a load, got %s{textOf msgs}"
                            | Ok loaded ->
                                loaded.State.Messages
                                |> textOf
                                |> Expect.stringContains "the name" "The workbook has no sheet 'Totals'"
                        )
                    }
                ]


    module CachedProviderTests =

        open System
        open System.IO
        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources

        module Logging = Informedica.Logging.Lib.Logging


        let tests =
            testList
                "getCachedProviderFrom"
                [
                    test "a reload asks for the source again" {
                        let mutable asked = 0

                        // the file does not exist, so each load fails
                        let getSource () =
                            asked <- asked + 1

                            Path.Combine(Path.GetTempPath(), $"genpres-%s{Guid.NewGuid().ToString()}.xlsx")
                            |> Workbook.Source.Path

                        let provider = Api.getCachedProviderFrom Logging.noOp getSource
                        asked |> Expect.equal "the first load" 1

                        match provider with
                        | :? CachedResourceProvider as cached -> cached.ReloadCache()
                        | _ -> failtest "expected a CachedResourceProvider"

                        asked |> Expect.equal "the reload" 2
                    }
                ]


    module LoadTimeTests =

        open System
        open Informedica.GenForm.Lib.Resources

        let private ms (n: float) = TimeSpan.FromMilliseconds n

        let private kInt name = ResourceKey.create<int> name

        // A clock that a loader moves forward, so a test sets the time each resource takes.
        type private FakeClock() =
            let mutable now = TimeSpan.Zero
            member _.Elapsed() = now
            member _.Advance t = now <- now + t

        let tests =
            testList
                "Resource load times"
                [
                    testList
                        "LoadEngine.Timings"
                        [
                            test "a resource without dependencies gets the time its loader takes" {
                                let clock = FakeClock()
                                let a = kInt "a"

                                let load () =
                                    clock.Advance(ms 100.)
                                    Ok 1

                                let reg = Map.empty |> Map.add a.Name (ofResult load)
                                let eng = LoadEngine(reg, clock.Elapsed)
                                eng.ForceAll()
                                eng.Timings |> Expect.equal "own time" [ ("a", ms 100.) ]
                            }

                            test "the own time of a resource leaves out its dependencies" {
                                let clock = FakeClock()
                                let leaf = kInt "leaf"
                                let mid = kInt "mid"
                                let top = kInt "top"

                                let reg =
                                    Map
                                        [
                                            leaf.Name,
                                            ofResult (fun () ->
                                                clock.Advance(ms 1000.)
                                                Ok 1
                                            )
                                            mid.Name,
                                            derive (fun r ->
                                                clock.Advance(ms 10.)
                                                let v = r.Get leaf
                                                clock.Advance(ms 20.)
                                                v + 1
                                            )
                                            top.Name,
                                            derive (fun r ->
                                                let v = r.Get mid
                                                clock.Advance(ms 300.)
                                                v + 1
                                            )
                                        ]

                                let eng = LoadEngine(reg, clock.Elapsed)
                                eng.Resolve top |> ignore

                                eng.Timings
                                |> Map.ofList
                                |> Expect.equal "own times" (Map [ "leaf", ms 1000.; "mid", ms 30.; "top", ms 300. ])
                            }

                            test "a dependency from the cache adds no time" {
                                let clock = FakeClock()
                                let leaf = kInt "leaf"
                                let a = kInt "a"
                                let b = kInt "b"

                                let reg =
                                    Map
                                        [
                                            leaf.Name,
                                            ofResult (fun () ->
                                                clock.Advance(ms 500.)
                                                Ok 1
                                            )
                                            a.Name, derive (fun r -> r.Get leaf + 1)
                                            b.Name,
                                            derive (fun r ->
                                                clock.Advance(ms 5.)
                                                r.Get leaf + 2
                                            )
                                        ]

                                let eng = LoadEngine(reg, clock.Elapsed)
                                eng.Resolve a |> ignore
                                eng.Resolve b |> ignore

                                eng.Timings
                                |> Map.ofList
                                |> Expect.equal "own times" (Map [ "leaf", ms 500.; "a", ms 0.; "b", ms 5. ])
                            }

                            test "a failing loader still gets a timing and raises" {
                                let clock = FakeClock()
                                let bad = kInt "bad"

                                let load _ =
                                    clock.Advance(ms 7.)
                                    Error [ ErrorMsg(MessageContent.create MessageKind.LoadFailed [] "boom", None) ]

                                let reg = Map.empty |> Map.add bad.Name load
                                let eng = LoadEngine(reg, clock.Elapsed)
                                (fun () -> eng.ForceAll()) |> Expect.throws "the load fails"
                                eng.Timings |> Expect.equal "own time" [ ("bad", ms 7.) ]
                            }

                            test "an engine without a clock gives zero times" {
                                let a = kInt "a"
                                let reg = Map.empty |> Map.add a.Name (ofResult (fun () -> Ok 1))
                                let eng = LoadEngine reg
                                eng.ForceAll()
                                eng.Timings |> Expect.equal "zero" [ ("a", TimeSpan.Zero) ]
                            }
                        ]

                    testList
                        "slowTimings"
                        [
                            test "keeps the timings of at least the time, the slowest first" {
                                [ "a", ms 100.; "b", ms 250.; "c", ms 900.; "d", ms 249.9 ]
                                |> slowTimings slowResourceTime
                                |> Expect.equal "slow ones" [ "c", ms 900.; "b", ms 250. ]
                            }

                            test "an empty list gives an empty list" {
                                [] |> slowTimings slowResourceTime |> Expect.isEmpty "empty"
                            }
                        ]
                ]


    module RuleUnitTests =

        module Fixtures = DoseRuleRoundtripTests

        let private doseRuleData = Fixtures.data

        let private fromData data =
            DoseRuleLoader.fromData Fixtures.rm.Value [||] Fixtures.prods.Value [||] data

        let private hasWarning (text: string) msgs =
            msgs
            |> List.exists (
                function
                | Warning w -> (w |> MessageContent.toText).Contains text
                | _ -> false
            )

        let private hasWarningOf kind (detail: string) msgs =
            msgs
            |> List.exists (
                function
                | Warning w -> w.Kind = kind && w.Detail.Contains detail
                | _ -> false
            )

        let private withLimit f (r: DoseRuleData) =
            { r with ScheduleData = { r.ScheduleData with DoseLimitData = r.ScheduleData.DoseLimitData |> f } }

        let private withAdjust u (r: DoseRuleData) = { r with ScheduleData = { r.ScheduleData with AdjustUnit = u } }

        let private withSchedule f (r: DoseRuleData) = { r with ScheduleData = r.ScheduleData |> f }

        let private absoluteOnly =
            withLimit (fun l ->
                { l with
                    MinQtyAdj = None
                    MaxQtyAdj = None
                    MinPerTimeAdj = None
                    MaxPerTimeAdj = None
                    MinRateAdj = None
                    MaxRateAdj = None
                    MaxQty = Some 500N
                }
            )

        /// A demo row of amoxicillin IV with a per kg dose (50 mg/kg, at most 2,000 mg).
        let private perKgRow =
            lazy
                (doseRuleData.Value
                 |> Array.find (fun r ->
                     r.Generic.Name = "amoxicilline"
                     && r.Route = "INTRAVENEUS"
                     && r.ScheduleData.AdjustUnit = "kg"
                     && r.ScheduleData.DoseLimitData.MaxQtyAdj.IsSome
                 ))

        /// The rows of one rule: the per kg row, and an absolute row for clavulanic acid with the
        /// given adjust unit.
        let private twoRows adjOfSecond =
            [|
                perKgRow.Value
                perKgRow.Value
                |> withLimit (fun l -> { l with Substance = "clavulaanzuur" })
                |> absoluteOnly
                |> withAdjust adjOfSecond
            |]

        /// The per kg row without a dose unit.
        let private noDoseUnit = lazy (perKgRow.Value |> withLimit (fun l -> { l with DoseUnit = "" }))

        /// The per kg row with a per kg per time value, with the frequency unit given.
        let private perTime freqUnit =
            perKgRow.Value
            |> withLimit (fun l ->
                { l with
                    MinPerTimeAdj = Some 100N
                    MaxPerTimeAdj = Some 200N
                }
            )
            |> withSchedule (fun s -> { s with FreqUnit = freqUnit })

        /// The per kg row with a rate value, with the rate unit given.
        let private rate rateUnit =
            perKgRow.Value
            |> withLimit (fun l -> { l with MaxRate = Some 10N })
            |> withSchedule (fun s -> { s with RateUnit = rateUnit })

        let private m2 n = n |> ValueUnit.singleWithUnit Units.BSA.m2

        let private patient weight height =
            let set f value pat =
                value |> Option.map (fun v -> pat |> f v) |> Option.defaultValue pat

            TestPatient.unknown
            |> set TestPatient.withWeightInKg weight
            |> set TestPatient.withHeightInCm height

        let private noWeight = patient None None
        let private weightOnly = patient (Some 70N) None
        let private measured = patient (Some 70N) (Some 175N)

        let private oneToTwo =
            { PatientCategory.empty with
                BSA =
                    {
                        Min = Some(Inclusive(m2 1N))
                        Max = Some(Exclusive(m2 2N))
                    }
            }

        let private both pat (cat: PatientCategory) =
            cat |> PatientData.matchesCategoryWithoutLocationAndGender pat, cat |> PatientData.matchesCategory pat


        let tests =
            testList
                "Rule units"
                [
                    test "a rule whose rows mix kg and m2 is left out at load, with its message" {
                        let drs, msgs = twoRows "m2" |> fromData

                        drs |> Expect.isEmpty "left out"
                        msgs
                        |> hasWarning "different adjust units (kg, m2)"
                        |> Expect.isTrue "with a message"

                        msgs
                        |> hasWarning "give every row of the rule the rule's adjust unit"
                        |> Expect.isTrue "telling the author what to do"
                    }

                    test "a rule whose first row is absolute and a later row per m2 is left out" {
                        let drs, msgs = [| (twoRows "")[1]; perKgRow.Value |> withAdjust "m2" |] |> fromData

                        drs |> Expect.isEmpty "left out"
                        msgs
                        |> hasWarning "different adjust units (none, m2)"
                        |> Expect.isTrue "with a message"
                    }

                    test "a per kg row and an absolute row that also says kg, as amoxicillin/clavulanic acid, is loaded" {
                        let drs, msgs = twoRows "kg" |> fromData

                        drs |> Expect.isNonEmpty "loaded"
                        msgs
                        |> hasWarningOf MessageKind.DoseRuleLeftOut ""
                        |> Expect.isFalse "no refusal"
                        msgs
                        |> hasWarningOf MessageKind.AdjustUnitWithoutValue ""
                        |> Expect.isFalse "no warning"
                    }

                    test
                        "with the absolute row's adjust unit empty the rule is left out, whatever the order of the rows" {
                        for rows in [ twoRows ""; twoRows "" |> Array.rev ] do
                            let drs, msgs = rows |> fromData

                            drs |> Expect.isEmpty "left out"
                            msgs |> hasWarning "different adjust units" |> Expect.isTrue "with a message"
                    }

                    test "a rule with a per kg value without an adjust unit is left out, with a message naming the row" {
                        let row = perKgRow.Value |> withAdjust ""

                        let drs, msgs = [| row |] |> fromData

                        drs |> Expect.isEmpty "left out"

                        msgs
                        |> hasWarning "the row for amoxicilline has a per kg or per m2 value without an adjust unit"
                        |> Expect.isTrue "the row named"
                    }

                    test "a rule with an adjust unit and only absolute limits gives a warning, and is loaded" {
                        let drs, msgs = [| perKgRow.Value |> absoluteOnly |] |> fromData

                        drs |> Expect.isNonEmpty "loaded"

                        msgs
                        |> hasWarningOf MessageKind.AdjustUnitWithoutValue "adjust unit kg"
                        |> Expect.isTrue "warned"
                    }

                    test "a rule with a value and no dose unit is left out, with a message naming the row" {
                        let drs, msgs = [| noDoseUnit.Value |] |> fromData

                        drs |> Expect.isEmpty "left out"

                        msgs
                        |> hasWarning "the row for amoxicilline has a value without a dose unit"
                        |> Expect.isTrue "the row named"
                    }

                    test "a discontinuous rule with a per time value and no frequency unit is left out, with a message" {
                        let drs, msgs =
                            [|
                                perTime ""
                                |> withSchedule (fun s ->
                                    { s with
                                        DoseType = "discontinuous"
                                        Freqs = [| 4N |]
                                    }
                                )
                            |]
                            |> fromData

                        drs |> Expect.isEmpty "left out"
                        msgs
                        |> hasWarningOf MessageKind.MissingScheduleValue "FreqUnit"
                        |> Expect.isTrue "with a message"
                    }

                    test
                        "a onceTimed rule with a rate value and no rate unit is left out, with a message naming the row" {
                        let drs, msgs =
                            [|
                                rate ""
                                |> withSchedule (fun s ->
                                    { s with
                                        DoseType = "onceTimed"
                                        TimeUnit = "min"
                                        MaxTime = Some 30N
                                    }
                                )
                            |]
                            |> fromData

                        drs |> Expect.isEmpty "left out"

                        msgs
                        |> hasWarning "the row for amoxicilline has a rate value without a rate unit"
                        |> Expect.isTrue "the row named"
                    }

                    test "the per time and rate values of a once rule are ignored, with a message naming the columns" {
                        for row, columns in [ perTime "", "MinPerTimeAdj, MaxPerTimeAdj"; rate "", "MaxRate" ] do
                            let drs, msgs = [| row |] |> fromData

                            drs |> Expect.isNonEmpty "loaded"

                            msgs
                            |> hasWarningOf MessageKind.UnusedDoseTypeColumns columns
                            |> Expect.isTrue "the columns named"
                    }

                    test "the same rows with their units are loaded" {
                        for row in [ perTime "dag"; rate "uur" ] do
                            let drs, msgs = [| row |] |> fromData

                            drs |> Expect.isNonEmpty "loaded"
                            msgs
                            |> hasWarningOf MessageKind.DoseRuleLeftOut ""
                            |> Expect.isFalse "not refused"
                    }

                    test "a row without values needs no units" {
                        let noValues =
                            perKgRow.Value
                            |> withLimit (fun l ->
                                { l with
                                    DoseUnit = ""
                                    MaxQty = None
                                    MinQtyAdj = None
                                    MaxQtyAdj = None
                                }
                            )

                        [| noValues |]
                        |> DoseRuleData.missingUnitRefusals
                        |> Expect.isEmpty "nothing to refuse"
                    }

                    test "the demo rules load with no rule refused" {
                        let drs, msgs = doseRuleData.Value |> fromData

                        drs |> Expect.isNonEmpty "loaded"
                        msgs
                        |> hasWarningOf MessageKind.DoseRuleLeftOut ""
                        |> Expect.isFalse "none refused"
                    }

                    test "a rule with a BSA range is not selected without a height" {
                        [ noWeight; weightOnly; measured ]
                        |> List.map (fun pat -> oneToTwo |> both pat)
                        |> Expect.equal "only with a BSA" [ false, false; false, false; true, true ]
                    }

                    test "two BSA bands, as for dexamethasone, are not both selected without a BSA" {
                        let band min max =
                            { PatientCategory.empty with
                                BSA =
                                    {
                                        Min = min |> Option.map (m2 >> Inclusive)
                                        Max = max |> Option.map (m2 >> Exclusive)
                                    }
                            }

                        [ band None (Some(3N / 5N)); band (Some(3N / 5N)) None ]
                        |> List.map (both weightOnly)
                        |> Expect.equal "neither" [ false, false; false, false ]
                    }

                    test "with a weight and a height the BSA decides" {
                        let small = patient (Some 10N) (Some 80N)

                        [ small; measured ]
                        |> List.map (fun pat -> oneToTwo |> both pat, PatientCategory.empty |> both pat)
                        |> Expect.equal
                            "below the range, in the range, and no range"
                            [ (false, false), (true, true); (true, true), (true, true) ]
                    }
                ]


    module RenalUnitTests =

        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources


        module Fixtures = DoseRuleRoundtripTests

        let private mg = Units.Mass.milliGram
        let private kg = Units.Weight.kiloGram
        let private m2 = Units.BSA.m2
        let private perKg u = u |> ValueUnit.per kg
        let private perM2 u = u |> ValueUnit.per m2
        let private perDay u = u |> ValueUnit.per Units.Time.day

        let private range u min max =
            {
                Min = min |> Option.map (ValueUnit.singleWithUnit u >> Inclusive)
                Max = max |> Option.map (ValueUnit.singleWithUnit u >> Inclusive)
            }

        let private measured =
            TestPatient.unknown
            |> TestPatient.withWeightInKg 70N
            |> TestPatient.withHeightInCm 175N

        let private noLogger = Informedica.Logging.Lib.Logging.noOp

        let private doseRules =
            lazy
                (DoseRuleLoader.fromData Fixtures.rm.Value [||] Fixtures.prods.Value [||] Fixtures.data.Value
                 |> fst)

        let private isAmoxIV (dr: DoseRule) =
            dr.Generic |> Generic.genericName = "amoxicilline" && dr.Route = "INTRAVENEUS"

        let private substanceLimits (dr: DoseRule) = dr.ComponentLimits |> Array.collect _.SubstanceLimits

        let private maxOf (mm: MinMax) = mm.Max |> Option.map Limit.getValueUnit

        let private minOf (mm: MinMax) = mm.Min |> Option.map Limit.getValueUnit

        /// A renal row for amoxicillin IV at an eGFR of 10 to 30, with a replacing reduction to at
        /// most 25 mg/kg.
        let renalRow: RenalRuleData =
            {
                Generic = "amoxicilline"
                Route = "INTRAVENEUS"
                Indication = ""
                Source = "test"
                MinAge = None
                MaxAge = None
                ContDial = ""
                IntDial = ""
                PerDial = ""
                MinGFR = Some 10N
                MaxGFR = Some 30N
                DoseType = ""
                DoseText = ""
                Frequencies = [||]
                MinInterval = None
                MaxInterval = None
                IntervalUnit = ""
                Substance = "amoxicilline"
                DoseRed = "repl"
                DoseUnit = "mg"
                AdjustUnit = "kg"
                FreqUnit = ""
                RateUnit = ""
                MinQty = None
                MaxQty = None
                MinQtyAdj = None
                MaxQtyAdj = Some 25N
                MinPerTime = None
                MaxPerTime = None
                MinPerTimeAdj = None
                MaxPerTimeAdj = None
                MinRate = None
                MaxRate = None
                MinRateAdj = None
                MaxRateAdj = None
            }

        let private renalLimit qtyAdj perTimeAdj : RenalLimit =
            {
                DoseLimitTarget = SubstanceLimitTarget "paracetamol"
                DoseReduction = Replace
                Quantity = MinMax.empty
                QuantityAdjust = qtyAdj
                PerTime = MinMax.empty
                PerTimeAdjust = perTimeAdj
                Rate = MinMax.empty
                RateAdjust = MinMax.empty
            }

        let private renalRule limit : RenalRule =
            {
                Generic = "paracetamol"
                Route = ""
                Indication = ""
                Source = "test"
                Age = MinMax.empty
                RenalFunction = EGFR(Some 10, Some 30)
                DoseType = NoDoseType
                Frequencies = None
                IntervalTime = MinMax.empty
                RenalLimits = [| limit |]
            }

        /// A demo dose rule with a single paracetamol substance limit and the given adjust unit.
        let private doseRuleWith adjustUnit (dl: DoseLimit) =
            let dr = doseRules.Value |> Array.head

            { dr with
                AdjustUnit = adjustUnit
                ComponentLimits =
                    [|
                        { dr.ComponentLimits[0] with
                            Limit = None
                            SubstanceLimits =
                                [|
                                    { dl with
                                        DoseLimitTarget = SubstanceLimitTarget "paracetamol"
                                        DoseUnit = mg
                                        AdjustUnit = adjustUnit
                                    }
                                |]
                        }
                    |]
            }

        let private refusedMessage n =
            List.filter (
                function
                | Warning w -> w.Detail.Contains $"%i{n} dose rules of amoxicilline are left out with it"
                | _ -> false
            )


        let tests =
            testList
                "Renal rule units"
                [
                    test "a renal rule with both kg and m2 bounds is refused, with its reason" {
                        let rows =
                            [|
                                renalRow
                                { renalRow with
                                    Substance = "other"
                                    AdjustUnit = "m2"
                                }
                            |]

                        rows
                        |> RenalRule.refused noLogger
                        |> Array.map snd
                        |> Expect.equal "refused" [| [ "it has both per kg and per m2 bounds" ] |]

                        rows |> RenalRule.map noLogger |> Expect.equal "not mapped" (Ok [||])
                    }

                    test "a replacing renal row with a per kg value and no adjust unit is refused" {
                        [| { renalRow with AdjustUnit = "" } |]
                        |> RenalRule.refused noLogger
                        |> Array.map snd
                        |> Expect.equal
                            "refused"
                            [|
                                [
                                    "the row for amoxicilline has a per kg or per m2 value without an adjust unit"
                                ]
                            |]
                    }

                    test "repl and abs in any case read as the replacing reduction, rel as relative" {
                        [ "repl"; "abs"; "REPL"; "Abs"; "rel" ]
                        |> List.map (RenalRule.DoseReduction.fromString noLogger)
                        |> Expect.equal "four replacing, one relative" [ Replace; Replace; Replace; Replace; Relative ]
                    }

                    test "an unknown reduction reads as no reduction" {
                        "replace"
                        |> RenalRule.DoseReduction.fromString noLogger
                        |> Expect.equal "no reduction" NoReduction
                    }

                    test "the replacing reduction is written as repl and read back" {
                        let s = Replace |> RenalRule.DoseReduction.toString
                        s |> Expect.equal "repl" "repl"
                        s
                        |> RenalRule.DoseReduction.fromString noLogger
                        |> Expect.equal "read back" Replace
                    }

                    test "a renal rule with the old value abs that mixes per kg and per m2 is refused, as with repl" {
                        let reasons doseRed =
                            [|
                                { renalRow with DoseRed = doseRed }
                                { renalRow with
                                    DoseRed = doseRed
                                    Substance = "other"
                                    AdjustUnit = "m2"
                                }
                            |]
                            |> RenalRule.refused noLogger
                            |> Array.map snd

                        reasons "abs"
                        |> Expect.equal "refused with abs" [| [ "it has both per kg and per m2 bounds" ] |]

                        reasons "abs" |> Expect.equal "as with repl" (reasons "repl")
                    }

                    test "a relative renal rule is not refused" {
                        let rows =
                            [|
                                { renalRow with
                                    DoseRed = "rel"
                                    AdjustUnit = ""
                                    MaxQtyAdj = Some(1N / 2N)
                                }
                            |]

                        rows |> RenalRule.refused noLogger |> Expect.isEmpty "not refused"

                        rows
                        |> RenalRule.map noLogger
                        |> Result.map Array.length
                        |> Expect.equal "mapped" (Ok 1)
                    }

                    test "a renal rule with kg bounds only is mapped, and not refused" {
                        [| renalRow |] |> RenalRule.refused noLogger |> Expect.isEmpty "not refused"

                        [| renalRow |]
                        |> RenalRule.map noLogger
                        |> Result.map (Array.map (_.RenalLimits >> Array.map _.QuantityAdjust))
                        |> Expect.equal "at most 25 mg/kg" (Ok [| [| range (perKg mg) None (Some 25N) |] |])
                    }

                    test "a refused renal rule leaves out the dose rules of its generic and route, with one message" {
                        let refused = [| { renalRow with AdjustUnit = "" } |] |> RenalRule.refused noLogger
                        let rr = refused |> Array.head |> fst
                        let n = doseRules.Value |> Array.filter isAmoxIV |> Array.length
                        n > 0 |> Expect.isTrue "the demo has amoxicillin IV"

                        let kept, msgs = doseRules.Value |> RenalRule.withoutRefused Fixtures.rm.Value refused

                        kept
                        |> Array.exists isAmoxIV
                        |> Expect.isFalse "amoxicillin IV is left out for every patient"

                        kept
                        |> Array.length
                        |> Expect.equal "every other dose rule stays" (doseRules.Value.Length - n)

                        msgs
                        |> Expect.equal
                            "one message"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RenalRuleLeftOut
                                        (rr |> RenalRule.subject)
                                        $"the row for amoxicilline has a per kg or per m2 value without an adjust unit; %i{n} dose rules of amoxicilline are left out with it, until the sheet is fixed"
                                )
                            ]
                    }

                    test "a dose rule of the same generic on another route stays" {
                        let refused =
                            [|
                                { renalRow with
                                    AdjustUnit = ""
                                    Route = "ORAAL"
                                }
                            |]
                            |> RenalRule.refused noLogger

                        doseRules.Value
                        |> RenalRule.withoutRefused Fixtures.rm.Value refused
                        |> fst
                        |> Array.exists isAmoxIV
                        |> Expect.isTrue "amoxicillin IV stays"
                    }

                    test "the matching of a renal rule to dose rules, for the route, the indication and the dose type" {
                        let dr = doseRules.Value |> Array.find isAmoxIV

                        let rr = { renalRule (renalLimit MinMax.empty MinMax.empty) with Generic = "amoxicilline" }

                        let applies rr = RenalRule.appliesToDoseRule Fixtures.rm.Value rr dr

                        applies rr |> Expect.isTrue "naming none takes every dose rule of the generic"
                        applies { rr with Route = dr.Route } |> Expect.isTrue "the named route"
                        applies { rr with Route = "RECTAAL" } |> Expect.isFalse "another route"
                        applies { rr with Indication = dr.Indication }
                        |> Expect.isTrue "the named indication"
                        applies { rr with Indication = "another" }
                        |> Expect.isFalse "another indication"
                        applies { rr with DoseType = dr.DoseType }
                        |> Expect.isTrue "the named dose type"
                        applies { rr with DoseType = Continuous "other" }
                        |> Expect.isFalse "another dose type"
                    }

                    test "a renal sheet that fails to load fails the whole load" {
                        // only the renal key: the load must fail on the renal sheet alone, without the network
                        let reg =
                            Map
                                [
                                    (Keys.renalRuleData.Name,
                                     renalRuleDataLoader (fun () ->
                                         Error
                                             [
                                                 ErrorMsg(
                                                     MessageContent.create
                                                         MessageKind.LoadFailed
                                                         []
                                                         "the renal sheet is offline",
                                                     None
                                                 )
                                             ]
                                     ))
                                ]

                        (fun () -> LoadEngine(reg).ForceAll()) |> Expect.throws "the load fails"
                    }

                    test
                        "through the registry a refused renal rule is gone from the renal and the dose rules, with one message" {
                        let valid =
                            { renalRow with
                                MinGFR = Some 30N
                                MaxGFR = Some 50N
                            }

                        let wrong = { renalRow with AdjustUnit = "" }
                        let defaults = defaultRegistry noLogger (Workbook.Source.UrlId "")

                        let reg =
                            Map
                                [
                                    Keys.routeMappings.Name, ofResult (fun () -> Ok Fixtures.rm.Value)
                                    Keys.formRoutes.Name, ofResult (fun () -> Ok([||]: FormRoute[]))
                                    Keys.refusedFormRoutes.Name,
                                    ofResult (fun () -> Ok([||]: (FormRoute * string list)[]))
                                    Keys.products.Name, ofResult (fun () -> Ok Fixtures.prods.Value)
                                    Keys.doseRuleData.Name, ofResult (fun () -> Ok Fixtures.data.Value)
                                    Keys.solutionRules.Name, ofResult (fun () -> Ok([||]: SolutionRule[]))
                                    Keys.refusedSolutionRules.Name,
                                    ofResult (fun () -> Ok([||]: (SolutionRule * string list)[]))
                                    Keys.renalRuleData.Name, renalRuleDataLoader (fun () -> Ok [| valid; wrong |])
                                    for key in
                                        [
                                            Keys.refusedRenalRules.Name
                                            Keys.renalRules.Name
                                            Keys.doseRules.Name
                                            Keys.renalRuleChecks.Name
                                        ] do
                                        key, defaults[key]
                                ]

                        let eng = LoadEngine reg
                        eng.ForceAll()

                        eng.Resolve Keys.doseRules
                        |> Array.exists isAmoxIV
                        |> Expect.isFalse "no amoxicillin IV dose rule"

                        eng.Resolve Keys.renalRules
                        |> Array.map _.RenalFunction
                        |> Expect.equal "only the valid renal rule" [| EGFR(Some 30, Some 50) |]

                        let n = doseRules.Value |> Array.filter isAmoxIV |> Array.length

                        eng.Warnings |> refusedMessage n |> List.length |> Expect.equal "one message" 1
                    }

                    test "a renal per m2 bound on a dose rule without an adjust unit gives the rule m2" {
                        let dl = { DoseLimit.limit with Quantity = range mg (Some 500N) (Some 1000N) }

                        let rr = renalRule (renalLimit (range (perM2 mg) None (Some 400N)) MinMax.empty)

                        let dr = doseRuleWith None dl |> RenalRule.adjustDoseRule measured rr
                        let dl = dr |> substanceLimits |> Array.head

                        dr.AdjustUnit |> Expect.equal "the rule" (Some m2)
                        dl.AdjustUnit |> Expect.equal "the limit" (Some m2)

                        dl.Quantity
                        |> minOf
                        |> Expect.equal "at least 500 mg" (Some(ValueUnit.singleWithUnit mg 500N))

                        dl.Quantity |> maxOf |> Expect.isNone "the 1,000 mg goes"

                        dl.QuantityAdjust
                        |> maxOf
                        |> Expect.equal "at most 400 mg/m2" (Some(ValueUnit.singleWithUnit (perM2 mg) 400N))
                    }

                    test "a renal per m2 bound per day on a per kg rule gives the absolute maximum, and kg stays" {
                        let dl = { DoseLimit.limit with PerTimeAdjust = range (perDay (perKg mg)) None (Some 30N) }

                        let rr = renalRule (renalLimit MinMax.empty (range (perDay (perM2 mg)) None (Some 600N)))

                        let dr = doseRuleWith (Some kg) dl |> RenalRule.adjustDoseRule measured rr
                        let dl = dr |> substanceLimits |> Array.head
                        let bsa = CorePatientData.bodySurfaceArea measured |> Option.get

                        dr.AdjustUnit |> Expect.equal "the rule keeps kg" (Some kg)
                        dl.AdjustUnit |> Expect.equal "the limit keeps kg" (Some kg)

                        dl.PerTime
                        |> maxOf
                        |> Option.map (ValueUnit.convertTo (perDay mg))
                        |> Expect.equal
                            "600 mg/m2 at the BSA"
                            (ValueUnit.singleWithUnit (perDay (perM2 mg)) 600N * bsa
                             |> ValueUnit.convertTo (perDay mg)
                             |> Some)
                    }
                ]


        /// A relative renal row for amoxicillin IV, with a factor of at most 1/2 on the quantity.
        let private relRow =
            { renalRow with
                DoseRed = "rel"
                AdjustUnit = ""
                MaxQtyAdj = None
                MaxQty = Some(1N / 2N)
            }

        let private reasons rows = rows |> RenalRule.refused noLogger |> Array.map snd

        let private mapped rows = rows |> RenalRule.map noLogger |> Result.map Array.length


        let rangeTests =
            testList
                "Renal rule ranges"
                [
                    for name, row, expected in
                        [
                            ("a negative value in a replacing row",
                             { renalRow with MinQtyAdj = Some -1N },
                             "the row for amoxicilline has the negative value -1 in MinQtyAdj")
                            ("a Max of 0 in a replacing row",
                             { renalRow with MaxQtyAdj = Some 0N },
                             "the row for amoxicilline has the value 0 in MaxQtyAdj")
                            ("a Min above the Max in a replacing row",
                             { renalRow with MinQtyAdj = Some 30N },
                             "the row for amoxicilline has MinQtyAdj 30 greater than MaxQtyAdj 25")
                            ("a negative value in a relative row",
                             { relRow with MinQty = Some -1N },
                             "the row for amoxicilline has the negative value -1 in MinQty")
                            ("a Max of 0 in a relative row",
                             { relRow with MaxQty = Some 0N },
                             "the row for amoxicilline has the value 0 in MaxQty")
                            ("a Min above the Max in a relative row",
                             { relRow with MinQty = Some 1N },
                             "the row for amoxicilline has MinQty 1 greater than MaxQty 1/2")
                            ("a Max of 0 in the GFR",
                             { renalRow with
                                 MinGFR = None
                                 MaxGFR = Some 0N
                             },
                             "the rule has the value 0 in MaxGFR")
                            ("a Min above the Max in the age",
                             { renalRow with
                                 MinAge = Some 30N
                                 MaxAge = Some 10N
                             },
                             "the rule has MinAge 30 greater than MaxAge 10")
                            ("a Max of 0 in the interval",
                             { renalRow with
                                 MaxInterval = Some 0N
                                 IntervalUnit = "uur"
                             },
                             "the rule has the value 0 in MaxInt")
                            ("a negative value in Freqs",
                             { renalRow with
                                 Frequencies = [| -1N; 2N |]
                                 FreqUnit = "dag"
                             },
                             "the rule has the negative value -1 in Freqs")
                        ] do
                        test $"a renal rule with %s{name} is refused, with its reason" {
                            [| row |] |> reasons |> Expect.equal "refused" [| [ expected ] |]
                            [| row |] |> mapped |> Expect.equal "not mapped" (Ok 0)
                        }

                    test "a range problem is checked for each row of a rule" {
                        [|
                            renalRow
                            { renalRow with
                                Substance = "other"
                                MaxQtyAdj = Some 0N
                            }
                        |]
                        |> reasons
                        |> Expect.equal "refused" [| [ "the row for other has the value 0 in MaxQtyAdj" ] |]
                    }

                    test "the unit and the range reasons are given together" {
                        [|
                            { renalRow with
                                AdjustUnit = ""
                                MaxQtyAdj = Some 0N
                            }
                        |]
                        |> reasons
                        |> Expect.equal
                            "both reasons"
                            [|
                                [
                                    "the row for amoxicilline has a per kg or per m2 value without an adjust unit"
                                    "the row for amoxicilline has the value 0 in MaxQtyAdj"
                                ]
                            |]
                    }

                    for name, row in
                        [
                            "a Min of 0", { renalRow with MinQtyAdj = Some 0N }
                            "a Min equal to the Max", { renalRow with MinQtyAdj = Some 25N }
                            "a Min of 0 in a relative row", { relRow with MinQty = Some 0N }
                            "a Min of 0 in the GFR", { renalRow with MinGFR = Some 0N }
                        ] do
                        test $"a renal rule with %s{name} loads" {
                            [| row |] |> reasons |> Expect.isEmpty "not refused"
                            [| row |] |> mapped |> Expect.equal "mapped" (Ok 1)
                        }

                    for name, wrong, expected in
                        [
                            ("Int without an interval unit",
                             { renalRow with
                                 Substance = "other"
                                 MaxInterval = Some 0N
                             },
                             "the rule has the value 0 in MaxInt")
                            ("Freqs without a frequency unit",
                             { renalRow with
                                 Substance = "other"
                                 Frequencies = [| -1N |]
                             },
                             "the rule has the negative value -1 in Freqs")
                        ] do
                        test $"a problem in %s{name} of the second row refuses the rule, in either order" {
                            [| renalRow; wrong |] |> reasons |> Expect.equal "second row" [| [ expected ] |]
                            [| wrong; renalRow |] |> reasons |> Expect.equal "first row" [| [ expected ] |]
                        }

                    test "a rule range that every row shares gives a single reason" {
                        let row =
                            { renalRow with
                                MinGFR = None
                                MaxGFR = Some 0N
                            }

                        [| row; { row with Substance = "other" } |]
                        |> reasons
                        |> Expect.equal "one reason" [| [ "the rule has the value 0 in MaxGFR" ] |]
                    }

                    test "a renal rule refused for its range leaves out the dose rules of its generic and route" {
                        let refused = [| { renalRow with MaxQtyAdj = Some 0N } |] |> RenalRule.refused noLogger
                        let n = doseRules.Value |> Array.filter isAmoxIV |> Array.length
                        n > 0 |> Expect.isTrue "the demo has amoxicillin IV"

                        let kept, msgs = doseRules.Value |> RenalRule.withoutRefused Fixtures.rm.Value refused

                        kept |> Array.exists isAmoxIV |> Expect.isFalse "amoxicillin IV is left out"
                        msgs |> refusedMessage n |> List.length |> Expect.equal "one message" 1
                    }
                ]


    /// Dose rule rows for a test, given as cells by column name.
    module DoseRuleRows =

        /// The columns of the DoseRules sheet, in the order of dataToCsv.
        let columns =
            DoseRuleData.headers
            |> List.head
            |> String.split "\t"
            |> List.map String.trim
            |> List.toArray

        /// Parses the rows, each given as its cells by column name, with the DoseRules parser. A column without a
        /// cell is empty.
        let parse (rows: (string * string) list list) =
            [|
                columns
                for cells in rows do
                    let m = cells |> Map.ofList
                    columns |> Array.map (fun c -> m |> Map.tryFind c |> Option.defaultValue "")
            |]
            |> DoseRuleData.parseDoseRuleData
            |> Result.defaultWith (fun msgs -> failtest $"the rows do not parse: %A{msgs}")


    /// The checks of checkRules besides the unit checks: the adjust unit, the ranges, the generic, the route and the
    /// patient values against the limits for a patient.
    module RuleRefusalTests =

        /// A paracetamol row: oral, discontinuous 4 times a day, at most 500 mg per dose.
        let private baseRow =
            [
                "Source", "NKF"
                "Generic", "paracetamol"
                "Route", "ORAAL"
                "Indication", "pijn"
                "DoseType", "discontinuous"
                "Freqs", "4"
                "FreqUnit", "dag"
                "Component", "paracetamol"
                "Substance", "paracetamol"
                "DoseUnit", "mg"
                "MaxQty", "500"
            ]

        /// The base row with the given cells replaced.
        let private rowWith cells =
            let m = cells |> Map.ofList
            baseRow |> List.filter (fst >> m.ContainsKey >> not) |> List.append cells

        /// Parses the rows, each the base row with the given cells replaced, and sets their ids.
        let private parse rows =
            rows
            |> List.map rowWith
            |> DoseRuleRows.parse
            |> Array.map DoseRuleData.setDataHashIds

        /// The rows that checkRules keeps and its messages, for rows that are each the base row with the given cells
        /// replaced.
        let private checkRows rows =
            rows
            |> parse
            |> DoseRuleData.checkRules
            |> fun (rows, warnings) -> rows, warnings |> Array.map MessageContent.toText

        /// The rows that checkRules keeps and its messages, for the base row with the given cells replaced.
        let private check cells = [ cells ] |> checkRows


        let tests =
            testList
                "Rule refusals"
                [
                    testList
                        "a dose rule is left out, with a message that gives the reason"
                        [
                            for name, cells, reason in
                                [
                                    "for a negative MinAge", [ ("MinAge", "-1") ], "the negative value -1 in MinAge"
                                    "for a negative MaxQty", [ ("MaxQty", "-500") ], "the negative value -500 in MaxQty"
                                    "for a negative MinInt", [ ("MinInt", "-1") ], "the negative value -1 in MinInt"
                                    "for MaxWeight 0", [ ("MaxWeight", "0") ], "the value 0 in MaxWeight"
                                    "for MaxQty 0", [ ("MaxQty", "0") ], "the value 0 in MaxQty"
                                    "for MaxDur 0", [ ("MaxDur", "0") ], "the value 0 in MaxDur"
                                    "for MinAge greater than MaxAge",
                                    [ "MinAge", "365"; "MaxAge", "30" ],
                                    "MinAge 365 greater than MaxAge 30"
                                    "for MinQty greater than MaxQty",
                                    [ ("MinQty", "600") ],
                                    "MinQty 600 greater than MaxQty 500"
                                    "for MinInt greater than MaxInt",
                                    [ "MinInt", "8"; "MaxInt", "4" ],
                                    "MinInt 8 greater than MaxInt 4"
                                    "for the adjust unit lb",
                                    [ ("AdjustUnit", "lb") ],
                                    "has the adjust unit lb, which is not kg or m2"
                                    "for an empty generic",
                                    [ ("Generic", "") ],
                                    "the row for paracetamol has no generic"
                                    "for an empty route", [ ("Route", "") ], "the row for paracetamol has no route"
                                ] do
                                test name {
                                    let rows, msgs = cells |> check

                                    rows |> Expect.isEmpty "left out"

                                    msgs
                                    |> Array.map (fun msg ->
                                        msg |> String.contains "left out", msg |> String.contains reason
                                    )
                                    |> Expect.equal "one message with the reason" [| true, true |]
                                }
                        ]

                    testList
                        "a dose rule is kept"
                        [
                            for name, cells in
                                [
                                    "for the base row", []
                                    "for MinWeight 0", [ ("MinWeight", "0") ]
                                    "for MinQty 0", [ ("MinQty", "0") ]
                                    "for MinAge equal to MaxAge", [ "MinAge", "30"; "MaxAge", "30" ]
                                    "for the adjust unit KG", [ "AdjustUnit", "KG"; "MaxQty", ""; "MaxQtyAdj", "15" ]
                                    "for the adjust unit m2", [ "AdjustUnit", "m2"; "MaxQty", ""; "MaxQtyAdj", "15" ]
                                ] do
                                test name {
                                    let rows, msgs = cells |> check

                                    rows |> Expect.hasLength "kept" 1
                                    msgs |> Expect.isEmpty "no message"
                                }
                        ]

                    test "a dose rule with more than one reason gets one message with all reasons" {
                        let _, msgs = [ "MaxQty", "0"; "AdjustUnit", "lb"; "Route", "" ] |> check

                        msgs
                        |> Array.map (fun msg ->
                            [ "the value 0 in MaxQty"; "the adjust unit lb"; "has no route" ]
                            |> List.map (fun reason -> msg |> String.contains reason)
                        )
                        |> Expect.equal "one message with the three reasons" [| [ true; true; true ] |]
                    }

                    test "an adjust unit that is not kg or m2 on a row with a per kg value gives only that reason" {
                        let _, msgs = [ "AdjustUnit", "lb"; "MaxQty", ""; "MaxQtyAdj", "15" ] |> check

                        msgs
                        |> Array.map (fun msg ->
                            msg |> String.contains "has the adjust unit lb, which is not kg or m2",
                            msg |> String.contains "without an adjust unit"
                        )
                        |> Expect.equal "the adjust unit named, not reported as missing" [| true, false |]
                    }

                    test "rows with the adjust units kg and lb are named as they are written" {
                        let _, msgs =
                            [
                                [ "AdjustUnit", "kg"; "MaxQty", ""; "MaxQtyAdj", "15" ]
                                [ "Substance", "codeine"; "AdjustUnit", "lb"; "MaxQty", ""; "MaxQtyAdj", "1" ]
                            ]
                            |> checkRows

                        msgs
                        |> Array.map (String.contains "its rows have different adjust units (kg, lb)")
                        |> Expect.equal "one message with both units" [| true |]
                    }

                    test "a patient range with a problem is reported once for a dose rule with two rows" {
                        let _, msgs =
                            [ [ ("MinAge", "-1") ]; [ "Substance", "codeine"; "MinAge", "-1" ] ]
                            |> checkRows

                        msgs
                        |> Array.map (String.split "the rule has the negative value -1 in MinAge" >> List.length)
                        |> Expect.equal "one message with the reason once" [| 2 |]
                    }

                    testList
                        "a patient value outside the limits for a patient gives a warning, and the dose rule is kept"
                        [
                            for name, cells, value in
                                [
                                    "for MaxAge 50000 days", [ ("MaxAge", "50000") ], "MaxAge 50000 (0 to 43800)"
                                    "for MinWeight 100 g", [ ("MinWeight", "100") ], "MinWeight 100 (200 to 250000)"
                                    "for MaxWeight 300000 g",
                                    [ ("MaxWeight", "300000") ],
                                    "MaxWeight 300000 (200 to 250000)"
                                    "for MinGestAge 100 days", [ ("MinGestAge", "100") ], "MinGestAge 100 (140 to 370)"
                                    "for MaxGestAge 400 days", [ ("MaxGestAge", "400") ], "MaxGestAge 400 (140 to 370)"
                                ] do
                                test name {
                                    let rows, msgs = cells |> check

                                    rows |> Expect.hasLength "kept" 1

                                    msgs
                                    |> Array.map (String.contains $"outside the limits for a patient: ")
                                    |> Expect.equal "one warning" [| true |]

                                    msgs
                                    |> Array.map (String.contains value)
                                    |> Expect.equal "one warning with the value" [| true |]
                                }
                        ]

                    testList
                        "a patient value within the limits for a patient gives no warning"
                        [
                            for name, cells in
                                [
                                    "for MinWeight 0", [ ("MinWeight", "0") ]
                                    "for MinGestAge 0", [ ("MinGestAge", "0") ]
                                    "for MinWeight 200 g", [ ("MinWeight", "200") ]
                                    "for MaxWeight 250000 g", [ ("MaxWeight", "250000") ]
                                    "for MaxAge 43800 days", [ ("MaxAge", "43800") ]
                                    "for MinGestAge 140 days", [ ("MinGestAge", "140") ]
                                    "for MaxGestAge 370 days", [ ("MaxGestAge", "370") ]
                                    "for MaxBSA 5, which has no limit", [ ("MaxBSA", "5") ]
                                    "for MaxPMAge 5000, which has no limit", [ ("MaxPMAge", "5000") ]
                                ] do
                                test name { cells |> check |> snd |> Expect.isEmpty "no warning" }
                        ]

                    test "a patient value outside the limits is reported once for a dose rule with two rows" {
                        [ [ ("MaxAge", "50000") ]; [ "Substance", "codeine"; "MaxAge", "50000" ] ]
                        |> checkRows
                        |> snd
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a dose rule with a reason is left out through the load, with the message" {
                        let rules, msgs =
                            [ [ ("MaxQty", "0") ] ] |> parse |> DoseRuleLoader.fromData [||] [||] [||] [||]

                        rules |> Expect.isEmpty "left out"

                        msgs
                        |> List.filter (fun msg -> $"%A{msg}" |> String.contains "the value 0 in MaxQty")
                        |> Expect.hasLength "one message" 1
                    }
                ]


    module DoseTypeValueTests =

        /// A paracetamol row with only the generic, the route and the substance.
        let private baseRow =
            [
                "Source", "NKF"
                "Generic", "paracetamol"
                "Route", "INTRAVENEUS"
                "Component", "paracetamol"
                "Substance", "paracetamol"
                "DoseUnit", "mg"
            ]

        /// Parses a row of the base row with the given cells added, with the DoseRules parser.
        let private parse cells = [ baseRow @ cells ] |> DoseRuleRows.parse |> Array.exactlyOne

        /// Every value of a row: the frequencies, the times and the dose limits.
        let private allValues =
            [
                "Freqs", "4"
                "FreqUnit", "dag"
                "MinTime", "10"
                "MaxTime", "30"
                "TimeUnit", "min"
                "RateUnit", "uur"
                "AdjustUnit", "kg"
                "MinQty", "1"
                "MaxQty", "2"
                "MinQtyAdj", "3"
                "MaxQtyAdj", "4"
                "MinPerTime", "5"
                "MaxPerTime", "6"
                "MinPerTimeAdj", "7"
                "MaxPerTimeAdj", "8"
                "MinRate", "9"
                "MaxRate", "10"
                "MinRateAdj", "11"
                "MaxRateAdj", "12"
            ]

        let private time = [ "MinTime"; "MaxTime" ]

        let private quantity = [ "MinQty"; "MaxQty"; "MinQtyAdj"; "MaxQtyAdj" ]

        let private perTime = [ "MinPerTime"; "MaxPerTime"; "MinPerTimeAdj"; "MaxPerTimeAdj" ]

        let private rate = [ "MinRate"; "MaxRate"; "MinRateAdj"; "MaxRateAdj" ]

        /// The columns of a row with every value that still have a value after ignoreValuesNotForDoseType, for a dose
        /// type, with the warning.
        let private kept doseType =
            let d, warning =
                ("DoseType", doseType) :: allValues
                |> parse
                |> DoseRuleData.ignoreValuesNotForDoseType
            let s = d.ScheduleData
            let l = s.DoseLimitData

            [
                "Freqs", s.Freqs |> Array.isEmpty |> not
                "MinTime", s.MinTime.IsSome
                "MaxTime", s.MaxTime.IsSome
                "MinQty", l.MinQty.IsSome
                "MaxQty", l.MaxQty.IsSome
                "MinQtyAdj", l.MinQtyAdj.IsSome
                "MaxQtyAdj", l.MaxQtyAdj.IsSome
                "MinPerTime", l.MinPerTime.IsSome
                "MaxPerTime", l.MaxPerTime.IsSome
                "MinPerTimeAdj", l.MinPerTimeAdj.IsSome
                "MaxPerTimeAdj", l.MaxPerTimeAdj.IsSome
                "MinRate", l.MinRate.IsSome
                "MaxRate", l.MaxRate.IsSome
                "MinRateAdj", l.MinRateAdj.IsSome
                "MaxRateAdj", l.MaxRateAdj.IsSome
            ]
            |> List.filter snd
            |> List.map fst,
            warning


        let tests =
            testList
                "Dose type values"
                [
                    testList
                        "ignoreValuesNotForDoseType keeps the values the dose type uses and names the other columns"
                        [
                            for doseType, expected, removed in
                                [
                                    "once", quantity, "Freqs" :: time @ perTime @ rate
                                    "onceTimed", time @ quantity @ rate, "Freqs" :: perTime
                                    "discontinuous", "Freqs" :: quantity @ perTime, time @ rate
                                    "continuous", time @ rate, "Freqs" :: quantity @ perTime
                                ] do
                                test doseType {
                                    let columns, warning = doseType |> kept
                                    let removed = removed |> String.concat ", "

                                    columns |> Expect.equal "the columns with a value" expected

                                    warning
                                    |> Option.map (_.Detail >> String.contains removed)
                                    |> Expect.equal "the warning names the other columns" (Some true)
                                }

                            test "timed" {
                                "timed"
                                |> kept
                                |> Expect.equal
                                    "every column, without a warning"
                                    ("Freqs" :: time @ quantity @ perTime @ rate, None)
                            }
                        ]

                    test "a continuous row with a per time value gives a warning that names the columns" {
                        [ "DoseType", "continuous"; "MinPerTime", "3"; "MaxPerTime", "4" ]
                        |> parse
                        |> DoseRuleData.ignoreValuesNotForDoseType
                        |> snd
                        |> Option.map (_.Detail >> String.contains "MinPerTime, MaxPerTime")
                        |> Expect.equal "a warning with the columns" (Some true)
                    }

                    test "a row with only the values its dose type uses gives no warning" {
                        [ "DoseType", "continuous"; "RateUnit", "uur"; "MaxRate", "6" ]
                        |> parse
                        |> DoseRuleData.ignoreValuesNotForDoseType
                        |> snd
                        |> Expect.isNone "no warning"
                    }
                ]


    /// The maximum administration time that validateData wants for a once timed and a timed row.
    module MaxTimeTests =

        /// Parses a paracetamol row with the given cells, with the DoseRules parser.
        let private row cells =
            [
                [
                    "Source", "NKF"
                    "Generic", "paracetamol"
                    "Route", "INTRAVENEUS"
                    "Component", "paracetamol"
                    "Substance", "paracetamol"
                    "DoseUnit", "mg"
                ]
                @ cells
            ]
            |> DoseRuleRows.parse
            |> Array.exactlyOne


        let tests =
            testList
                "Maximum administration time"
                [
                    testList
                        "validateData needs a MaxTime for onceTimed and timed"
                        [
                            for doseType in [ "onceTimed"; "timed" ] do
                                let schedule =
                                    [ "DoseType", doseType; "Freqs", "4"; "FreqUnit", "dag"; "TimeUnit", "min" ]

                                test $"%s{doseType} without a time range is invalid" {
                                    schedule
                                    |> row
                                    |> DoseRuleData.validateData
                                    |> List.filter (_.Detail >> (=) "MaxTime")
                                    |> Expect.hasLength "MaxTime is missing" 1
                                }

                                test $"%s{doseType} with only a MinTime is invalid" {
                                    ("MinTime", "10") :: schedule
                                    |> row
                                    |> DoseRuleData.validateData
                                    |> List.filter (_.Detail >> (=) "MaxTime")
                                    |> Expect.hasLength "MaxTime is missing" 1
                                }

                                test $"%s{doseType} with only a MaxTime is valid" {
                                    ("MaxTime", "30") :: schedule
                                    |> row
                                    |> DoseRuleData.validateData
                                    |> Expect.isEmpty "valid"
                                }
                        ]

                    test "a onceTimed row without a MaxTime is left out through the load, with the message" {
                        let rules, msgs =
                            [|
                                [ "DoseType", "onceTimed"; "TimeUnit", "min"; "MinTime", "10"; "MaxQty", "500" ]
                                |> row
                            |]
                            |> DoseRuleLoader.fromData [||] [||] [||] [||]

                        rules |> Expect.isEmpty "left out"

                        msgs
                        |> List.filter (
                            function
                            | Warning c -> c.Kind = MessageKind.MissingScheduleValue && c.Detail = "MaxTime"
                            | _ -> false
                        )
                        |> Expect.hasLength "one message" 1
                    }

                    test "a continuous row without a time range is valid" {
                        [ "DoseType", "continuous"; "RateUnit", "uur"; "MaxRate", "6" ]
                        |> row
                        |> DoseRuleData.validateData
                        |> Expect.isEmpty "valid"
                    }
                ]


    module PrescribableTests =


        module Fixtures = DoseRuleRoundtripTests

        module RR = RenalReductionTests

        let private perM2 u = u |> ValueUnit.per m2

        let private years n = ValueUnit.singleWithUnit RR.day (n * 365N)

        let private patient weight height =
            let set f value pat =
                value |> Option.map (fun v -> pat |> f v) |> Option.defaultValue pat

            TestPatient.unknown
            |> TestPatient.withAge (years 5N)
            |> set TestPatient.withWeightInKg weight
            |> set TestPatient.withHeightInCm height

        let private noWeight = patient None None
        let private weightOnly = patient (Some 30N) None
        let private measured = patient (Some 70N) (Some 175N)

        let private demoRules =
            lazy
                (DoseRuleLoader.fromData Fixtures.rm.Value [||] Fixtures.prods.Value [||] Fixtures.data.Value
                 |> fst)

        let private filterFor pat = { Filter.doseFilter with PatientData = pat }

        let private doseLimit adjustUnit = { RR.doseLimit with AdjustUnit = adjustUnit }

        let private absoluteLimit = { doseLimit None with Quantity = RR.range mg (Some 500N) (Some 1000N) }

        let private perKgLimit =
            { doseLimit (Some kg) with QuantityAdjust = RR.range (RR.perKg mg) (Some 10N) (Some 20N) }

        let private perM2Limit =
            { doseLimit (Some m2) with PerTimeAdjust = RR.range (mg |> perM2 |> RR.perDay) None (Some 500N) }

        /// A demo dose rule of paracetamol for a child of 5 years, whatever the weight.
        let private paracetamol =
            lazy
                (demoRules.Value
                 |> Array.find (fun dr ->
                     dr.Generic |> Generic.genericName = "paracetamol"
                     && dr.PatientCategory
                        |> PatientData.matchesCategoryWithoutLocationAndGender noWeight
                 ))

        /// The demo prescription rule of paracetamol with the given substance limit, for the patient.
        let private ruleWith pat (dl: DoseLimit) : PrescriptionRule =
            let dr = paracetamol.Value

            {
                PatientData = pat
                DoseRule =
                    { dr with
                        AdjustUnit = dl.AdjustUnit
                        ComponentLimits =
                            [|
                                { dr.ComponentLimits[0] with
                                    Limit = None
                                    SubstanceLimits = [| dl |]
                                }
                            |]
                    }
                SolutionRules = [||]
                RenalRules = [||]
            }

        let private solutionRule volumeAdjust : SolutionRule =
            {
                Id = HashId.empty
                DataId = RuleDataId.empty
                SourceText = ""
                GPKs = [||]
                HPKs = [||]
                ShelfLife = None
                StorageCondition = ""
                MinPh = None
                MaxPh = None
                SameLine = [||]
                NotSameLine = [||]
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = "paracetamol"
                Form = None
                Route = ""
                Indication = None
                DoseType = NoDoseType
                PatientCategory = PatientCategory.empty
                Dose = MinMax.empty
                AdjustUnit = None
                Diluents = [||]
                SolutionLimit =
                    { SolutionRule.SolutionLimit.empty with
                        Volume = RR.range mL None (Some 500N)
                        VolumeAdjust = volumeAdjust
                    }
                DilutionLimits = [||]
            }

        let private renalLimit qty qtyAdj =
            { RR.renalLimit Replace with
                Quantity = qty
                QuantityAdjust = qtyAdj
            }

        /// A renal sheet row for the generic, route and substance of a dose rule, at an eGFR of 10 to 30.
        let private renalRow (dr: DoseRule) : RenalRuleData =
            let dl = dr |> DoseRule.allLimits |> Array.head

            { RenalUnitTests.renalRow with
                Generic = dr.Generic |> Generic.genericName
                Route = dr.Route
                Substance =
                    match dl.DoseLimitTarget with
                    | SubstanceLimitTarget s -> s
                    | _ -> ""
                DoseUnit = dl.DoseUnit |> DoseRule.unitStr
                AdjustUnit = ""
                MaxQtyAdj = None
            }

        let private noLogger = Informedica.Logging.Lib.Logging.noOp


        /// The dose rule with the GPK on all its products.
        let withGpk gpk (dr: DoseRule) =
            { dr with
                ComponentLimits =
                    dr.ComponentLimits
                    |> Array.map (fun cl ->
                        { cl with Products = cl.Products |> Array.map (fun p -> { p with GPK = gpk }) }
                    )
            }


        /// The number of solution rules of each prescription rule of the demo paracetamol dose rule with the
        /// products of GPK A and with the products of GPK B, for a solution rule with the GPKs, by GPK.
        let solutionRuleCounts gpks =
            let dr = paracetamol.Value

            let prs =
                { filterFor noWeight with
                    Generic = Some "paracetamol"
                    Route = Some dr.Route
                }
                |> PrescriptionRule.filter
                    (fun _ -> false)
                    [| dr |> withGpk "A"; dr |> withGpk "B" |]
                    [|
                        { solutionRule MinMax.empty with
                            Route = dr.Route
                            GPKs = gpks
                        }
                    |]
                    [||]
                    [||]
                    Fixtures.rm.Value
                |> Result.defaultValue [||]

            let countsOf gpk =
                prs
                |> Array.filter (
                    _.DoseRule.ComponentLimits
                    >> Array.collect _.Products
                    >> Array.forall (_.GPK >> (=) gpk)
                )
                |> Array.map (_.SolutionRules >> Array.length)

            countsOf "A", countsOf "B"


        let tests =
            testList
                "whether a rule can be prescribed"
                [
                    test "a limit needs a measurement only for a per kg or per m2 bound" {
                        [
                            absoluteLimit
                            { absoluteLimit with AdjustUnit = Some kg }
                            perKgLimit
                            perM2Limit
                        ]
                        |> List.map PrescriptionRule.doseLimitMeasures
                        |> Expect.equal
                            "absolute, an adjust unit with absolute bounds, per kg, per m2"
                            [ []; []; [ kg ]; [ m2 ] ]
                    }

                    test "a limit with an adjust unit and only absolute bounds is unchanged without a weight" {
                        let dl = { absoluteLimit with AdjustUnit = Some kg }

                        dl
                        |> PrescriptionRule.adjustDoseLimitToPatient None noWeight
                        |> Expect.equal "unchanged" dl
                    }

                    test "a per kg limit is adjusted with a weight and unchanged without one" {
                        // 10 to 20 mg/kg with at most 200 mg: at 30 kg the per kg minimum, 300 mg, conflicts
                        let dl = { perKgLimit with Quantity = RR.range mg None (Some 200N) }

                        dl
                        |> PrescriptionRule.adjustDoseLimitToPatient None noWeight
                        |> Expect.equal "unchanged without a weight" dl

                        let adjusted = dl |> PrescriptionRule.adjustDoseLimitToPatient None weightOnly
                        adjusted.QuantityAdjust
                        |> Expect.equal "the per kg range is pinned" MinMax.empty
                        adjusted.Quantity
                        |> Expect.equal "to 200 mg" (RR.range mg (Some 200N) (Some 200N))
                    }

                    test "a per m2 limit is unchanged for a patient with a weight and no height" {
                        let dl = { perM2Limit with PerTime = RR.range (RR.perDay mg) None (Some 100N) }

                        dl
                        |> PrescriptionRule.adjustDoseLimitToPatient None weightOnly
                        |> Expect.equal "unchanged" dl
                    }

                    test "the check: per kg needs a weight, per m2 a weight and a height, absolute nothing" {
                        [ absoluteLimit; perKgLimit; perM2Limit ]
                        |> List.map (fun dl ->
                            [ noWeight; weightOnly; measured ]
                            |> List.map (fun pat -> dl |> ruleWith pat |> PrescriptionRule.isPrescribable pat)
                        )
                        |> Expect.equal
                            "absolute, per kg, per m2; without a weight, a weight only, both"
                            [ [ true; true; true ]; [ false; true; true ]; [ false; false; true ] ]
                    }

                    test "a form limit with a per kg bound makes the rule need a weight" {
                        let formLimit =
                            { DoseLimit.limit with
                                DoseLimitTarget = OrderableLimitTarget
                                DoseUnit = mL
                                QuantityAdjust = RR.range (RR.perKg mL) None (Some(1N / 2N))
                            }

                        let rule = ruleWith noWeight absoluteLimit

                        let withForm = { rule with DoseRule = { rule.DoseRule with FormLimit = Some formLimit } }

                        [
                            withForm |> PrescriptionRule.isPrescribable noWeight
                            withForm |> PrescriptionRule.isPrescribable weightOnly
                            rule |> PrescriptionRule.isPrescribable noWeight
                        ]
                        |> Expect.equal
                            "with the form limit without and with a weight, without it"
                            [ false; true; true ]
                    }

                    test "a solution rule with a per kg volume makes the rule need a weight" {
                        let withSolution volumeAdjust =
                            { ruleWith noWeight absoluteLimit with SolutionRules = [| solutionRule volumeAdjust |] }

                        [
                            withSolution (RR.range (RR.perKg mL) None (Some 10N))
                            |> PrescriptionRule.isPrescribable noWeight
                            withSolution (RR.range (RR.perKg mL) None (Some 10N))
                            |> PrescriptionRule.isPrescribable weightOnly
                            withSolution MinMax.empty |> PrescriptionRule.isPrescribable noWeight
                        ]
                        |> Expect.equal "per kg without and with a weight, absolute without" [ false; true; true ]
                    }

                    test "a renal rule with a per kg bound makes the rule need a weight, an absolute one does not" {
                        let withRenal limit =
                            { ruleWith noWeight absoluteLimit with RenalRules = [| RR.reducedRule limit |] }

                        [
                            withRenal (renalLimit MinMax.empty (RR.range (RR.perKg mg) None (Some 10N)))
                            |> PrescriptionRule.isPrescribable noWeight
                            withRenal (renalLimit MinMax.empty (RR.range (RR.perKg mg) None (Some 10N)))
                            |> PrescriptionRule.isPrescribable weightOnly
                            withRenal (renalLimit (RR.range mg None (Some 500N)) MinMax.empty)
                            |> PrescriptionRule.isPrescribable noWeight
                        ]
                        |> Expect.equal "per kg without and with a weight, absolute without" [ false; true; true ]
                    }

                    test "strict: a replacing renal rule keeps the per kg bounds of the dose rule without a weight" {
                        let rr = RR.reducedRule (renalLimit (RR.range mg (Some 500N) (Some 750N)) MinMax.empty)

                        // the prescription rule of the patient after the renal step
                        let adjusted pat =
                            let pr = { ruleWith pat perKgLimit with RenalRules = [| rr |] }
                            { pr with DoseRule = pr.DoseRule |> RenalRule.adjustDoseRule pat rr }

                        let dl pat = (adjusted pat).DoseRule |> DoseRule.allLimits |> Array.head

                        let noWeightLimit = dl noWeight
                        noWeightLimit.Quantity
                        |> Expect.equal "500 to 750 mg" (RR.range mg (Some 500N) (Some 750N))
                        noWeightLimit.QuantityAdjust
                        |> Expect.equal "10 to 20 mg/kg stays" perKgLimit.QuantityAdjust

                        adjusted noWeight
                        |> PrescriptionRule.isPrescribable noWeight
                        |> Expect.isFalse "cannot be prescribed"

                        let weightLimit = dl weightOnly
                        weightLimit.Quantity
                        |> Expect.equal "500 to 750 mg at 30 kg" (RR.range mg (Some 500N) (Some 750N))
                        weightLimit.QuantityAdjust |> Expect.equal "the per kg range goes" MinMax.empty
                    }

                    test "strict: a per kg minimum stays without a weight when the renal rule limits another kind" {
                        let rr =
                            RR.reducedRule
                                { renalLimit MinMax.empty MinMax.empty with
                                    PerTime = RR.range (RR.perDay mg) None (Some 2000N)
                                }

                        let dl = (ruleWith noWeight perKgLimit).DoseRule |> RenalRule.adjustDoseRule noWeight rr

                        (dl |> DoseRule.allLimits |> Array.head).QuantityAdjust
                        |> Expect.equal "10 to 20 mg/kg" perKgLimit.QuantityAdjust
                    }

                    test "an absolute dose rule under a replacing renal rule takes the renal maximum" {
                        let rr =
                            RR.reducedRule
                                { renalLimit MinMax.empty MinMax.empty with
                                    PerTime = RR.range (RR.perDay mg) None (Some 2000N)
                                }

                        let dr =
                            (ruleWith
                                noWeight
                                { absoluteLimit with PerTime = RR.range (RR.perDay mg) (Some 1000N) (Some 4000N) })
                                .DoseRule

                        for pat in [ noWeight; measured ] do
                            let dl = dr |> RenalRule.adjustDoseRule pat rr |> DoseRule.allLimits |> Array.head

                            dl.PerTime
                            |> Expect.equal "1,000 to 2,000 mg/day" (RR.range (RR.perDay mg) (Some 1000N) (Some 2000N))
                            dl.PerTimeAdjust |> Expect.equal "no per kg range" MinMax.empty
                    }

                    test "each prescription rule keeps only the renal rule applied to it" {
                        let dr = paracetamol.Value

                        let renalRules =
                            [| renalRow dr; { renalRow dr with Source = "other" } |]
                            |> RenalRule.map noLogger
                            |> Result.defaultValue [||]

                        let pat =
                            measured
                            |> TestPatient.withRenalFunction (CoreRenalFunction.EGFR EGFRBand.From10To30)

                        let prs =
                            { filterFor pat with
                                Generic = Some "paracetamol"
                                Route = Some dr.Route
                            }
                            |> PrescriptionRule.filter
                                (fun _ -> false)
                                demoRules.Value
                                [||]
                                renalRules
                                [||]
                                Fixtures.rm.Value
                            |> Result.defaultValue [||]

                        prs |> Array.isEmpty |> Expect.isFalse "paracetamol is selected"

                        prs
                        |> Array.map (_.RenalRules >> Array.length)
                        |> Array.distinct
                        |> Expect.equal "one renal rule each" [| 1 |]

                        prs
                        |> Array.map (_.RenalRules >> Array.map _.Source)
                        |> Array.concat
                        |> Array.distinct
                        |> Array.sort
                        |> Expect.equal "both renal rules are applied" [| "other"; "test" |]
                    }

                    testList
                        "the components a selection can leave out"
                        [
                            let cl = (ruleWith noWeight absoluteLimit).DoseRule.ComponentLimits[0]

                            let cmp name gpk =
                                { cl with
                                    Name = name
                                    Products = cl.Products |> Array.map (fun p -> { p with GPK = gpk })
                                }

                            // the main component, a glucose that is not an additive, and two additives
                            let cls = [| cmp "main" "main"; cmp "gluc" "gluc"; cmp "NaCl" "NaCl"; cmp "KCl" "KCl" |]

                            let isAdditive gpk = [ "main"; "NaCl"; "KCl" ] |> List.contains gpk
                            let names (cls: ComponentLimit[]) = cls |> Array.map _.Name

                            test "a component is an additive by the GPK of its products" {
                                [ cmp "NaCl" "NaCl"; cmp "gluc" "gluc" ]
                                |> List.map (PrescriptionRule.isAdditiveComponent isAdditive)
                                |> Expect.equal "NaCl is, gluc is not" [ true; false ]
                            }

                            test "the optional components are the additives after the first" {
                                cls
                                |> PrescriptionRule.optionalComponents isAdditive
                                |> Expect.equal
                                    "not the main one, also an additive, not the glucose"
                                    [| "NaCl"; "KCl" |]
                            }

                            test "no components have no optional components" {
                                [||] |> PrescriptionRule.optionalComponents isAdditive |> Expect.isEmpty "none"
                            }

                            test "a selection keeps the first, the components that are not additives and the selected" {
                                cls
                                |> PrescriptionRule.selectComponents isAdditive (ComponentSelection.Selected [ "NaCl" ])
                                |> names
                                |> Expect.equal "KCl left out" [| "main"; "gluc"; "NaCl" |]
                            }

                            test "a selection keeps the first whatever is selected" {
                                cls
                                |> PrescriptionRule.selectComponents
                                    isAdditive
                                    (ComponentSelection.Selected [ "none of them" ])
                                |> names
                                |> Expect.equal "the main one and the glucose" [| "main"; "gluc" |]
                            }

                            test "an empty selection keeps only the components that are not additives" {
                                cls
                                |> PrescriptionRule.selectComponents isAdditive (ComponentSelection.Selected [])
                                |> names
                                |> Expect.equal "no additive" [| "main"; "gluc" |]
                            }

                            test "no selection keeps every component" {
                                cls
                                |> PrescriptionRule.selectComponents isAdditive ComponentSelection.AllComponents
                                |> names
                                |> Expect.equal "all" (cls |> names)
                            }

                            test "the filter keeps a component that is not an additive when another is picked" {
                                let rule = ruleWith noWeight absoluteLimit
                                let dr = { rule.DoseRule with ComponentLimits = cls }

                                { filterFor noWeight with
                                    Generic = Some "paracetamol"
                                    Route = Some dr.Route
                                    Components = ComponentSelection.Selected [ "NaCl" ]
                                }
                                |> PrescriptionRule.filter isAdditive [| dr |] [||] [||] [||] Fixtures.rm.Value
                                |> Result.defaultValue [||]
                                |> Array.map (_.DoseRule.ComponentLimits >> names)
                                |> Expect.equal "the glucose kept" [| [| "main"; "gluc"; "NaCl" |] |]
                            }
                        ]

                    test "the component pick applies without a weight, and a per kg additive not picked does not count" {
                        let rule = ruleWith noWeight absoluteLimit
                        let cl = rule.DoseRule.ComponentLimits[0]

                        let dr =
                            { rule.DoseRule with
                                ComponentLimits =
                                    [|
                                        cl
                                        { cl with
                                            Name = "other"
                                            SubstanceLimits = [| perKgLimit |]
                                            Products = cl.Products |> Array.map (fun p -> { p with GPK = "other" })
                                        }
                                    |]
                            }

                        let prs components =
                            { filterFor noWeight with
                                Generic = Some "paracetamol"
                                Route = Some dr.Route
                                Components = components
                            }
                            // the product of the component "other" is an additive, so a pick can leave it out
                            |> PrescriptionRule.filter ((=) "other") [| dr |] [||] [||] [||] Fixtures.rm.Value
                            |> Result.defaultValue [||]

                        let pr components =
                            match prs components with
                            | [| pr |] -> pr
                            | prs -> failtest $"expected one rule, got %i{prs.Length}"

                        (pr (ComponentSelection.Selected [ cl.Name ])).DoseRule.ComponentLimits
                        |> Array.map _.Name
                        |> Expect.equal "only the picked component" [| cl.Name |]

                        [
                            ComponentSelection.Selected [ cl.Name ]
                            ComponentSelection.Selected [ cl.Name; "other" ]
                            ComponentSelection.Selected []
                            ComponentSelection.AllComponents
                        ]
                        |> List.map (pr >> PrescriptionRule.isPrescribable noWeight)
                        |> Expect.equal
                            "picked alone, with the per kg one, no additive, no selection"
                            [ true; false; true; false ]
                    }

                    test "a solution rule whose diluent is a component of the dose rule is left out" {
                        let dr = paracetamol.Value
                        let cl = dr.ComponentLimits[0]

                        let prs diluent (diluents: ProductComponent[]) =
                            { filterFor noWeight with
                                Generic = Some "paracetamol"
                                Route = Some dr.Route
                                Diluent = diluent
                            }
                            |> PrescriptionRule.filter
                                (fun _ -> false)
                                [| dr |]
                                [|
                                    { solutionRule MinMax.empty with
                                        Route = dr.Route
                                        Diluents = diluents
                                    }
                                |]
                                [||]
                                [||]
                                Fixtures.rm.Value
                            |> Result.defaultValue [||]
                            |> Array.collect _.SolutionRules
                            |> Array.length

                        let asComponent = { cl.Products[0] with Generic = cl.Name }
                        let other = { cl.Products[0] with Generic = "NaCl 0,9%" }

                        [
                            prs None [| other |]
                            prs None [| asComponent |]
                            prs (Some "NaCl 0,9%") [| asComponent; other |]
                        ]
                        |> Expect.equal
                            "kept with another diluent, left out with the component, also when the other is chosen"
                            [ 1; 0; 0 ]
                    }

                    test "a lookup with the empty patient gets every dose rule of the generic, per kg ones included" {
                        let prs =
                            { Filter.doseFilter with Generic = Some "paracetamol" }
                            |> PrescriptionRule.filter (fun _ -> false) demoRules.Value [||] [||] [||] Fixtures.rm.Value
                            |> Result.defaultValue [||]

                        // the count of the demo fixture's paracetamol rules before the check existed
                        prs |> Array.length |> Expect.equal "45 rules" 45

                        prs
                        |> Array.exists (
                            _.DoseRule
                            >> DoseRule.allLimits
                            >> Array.exists (PrescriptionRule.doseLimitMeasures >> List.isEmpty >> not)
                        )
                        |> Expect.isTrue "per kg rules included"
                    }

                    test "with a weight and a height every selected rule can be prescribed" {
                        let drs = demoRules.Value

                        let generics = drs |> Array.distinctBy (fun dr -> dr.Generic |> Generic.genericName, dr.Route)

                        let solutionRules =
                            generics
                            |> Array.collect (fun dr ->
                                let sr = solutionRule (RR.range (RR.perKg mL) None (Some 10N))

                                let sr =
                                    { sr with
                                        Generic = dr.Generic |> Generic.genericName
                                        Route = dr.Route
                                    }

                                [|
                                    sr
                                    { sr with
                                        SolutionLimit =
                                            { sr.SolutionLimit with
                                                VolumeAdjust = MinMax.empty
                                                Volume = RR.range mL None (Some 250N)
                                            }
                                    }
                                |]
                            )

                        let renalRules =
                            generics
                            |> Array.filter (DoseRule.allLimits >> Array.isEmpty >> not)
                            |> Array.collect (fun dr ->
                                let row = renalRow dr

                                [|
                                    { row with MaxQty = Some 100N }
                                    { row with
                                        Source = "per kg"
                                        AdjustUnit = "kg"
                                        MaxQtyAdj = Some 5N
                                    }
                                    { row with
                                        Source = "relative"
                                        DoseRed = "rel"
                                        MaxQty = Some(1N / 2N)
                                    }
                                |]
                            )
                            |> RenalRule.map noLogger
                            |> Result.defaultValue [||]

                        renalRules
                        |> Array.isEmpty
                        |> Expect.isFalse "renal rules for the demo generics"

                        for weight, height, age in [ 3N, 50N, 1N / 10N; 20N, 115N, 6N; 70N, 175N, 30N ] do
                            let pat =
                                patient (Some weight) (Some height)
                                |> TestPatient.withAge (years age)
                                |> TestPatient.withRenalFunction (CoreRenalFunction.EGFR EGFRBand.From10To30)

                            let prs =
                                filterFor pat
                                |> PrescriptionRule.filter
                                    (fun _ -> false)
                                    drs
                                    solutionRules
                                    renalRules
                                    [||]
                                    Fixtures.rm.Value

                            prs |> Result.map Array.isEmpty |> Expect.equal "rules are selected" (Ok false)

                            prs
                            |> Result.map (Array.forall (PrescriptionRule.isPrescribable pat))
                            |> Expect.equal "every selected rule can be prescribed" (Ok true)
                    }

                    testList
                        "the solution rules of a dose rule with products of one GPK"
                        [
                            test "a solution rule without GPKs stays with the dose rules of every GPK" {
                                solutionRuleCounts [||]
                                |> Expect.equal "both keep the solution rule" ([| 1 |], [| 1 |])
                            }

                            test
                                "a solution rule with a GPK stays only with the dose rule that has a product with the GPK" {
                                solutionRuleCounts [| "A" |]
                                |> Expect.equal
                                    "the dose rule of GPK B stays, without solution rules"
                                    ([| 1 |], [| 0 |])
                            }
                        ]
                ]


    module RuleCheckTests =

        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources


        let mgPerMl = Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter


        let range u min max =
            MinMax.createInclIncl (min |> ValueUnit.singleWithUnit u) (max |> ValueUnit.singleWithUnit u)


        let substanceLimit name qty =
            { DoseLimit.limit with
                DoseLimitTarget = SubstanceLimitTarget name
                DoseUnit = mg
                Quantity = qty
            }


        let doseRule generic limits =
            {
                Id = HashId.ofFields [ "1" ]
                DataId = RuleDataId.empty
                GrpNo = 0
                Source = Other "test"
                SourceText = ""
                Indication = "Milde pijn en koorts"
                Generic =
                    {
                        Label = Shorthand generic
                        Form = Solid "tablet"
                        Products = []
                    }
                Route = "ORAAL"
                PatientText = ""
                PatientCategory = { PatientCategory.empty with Age = IsAdult }
                ScheduleText = ""
                DoseType = Discontinuous ""
                AdjustUnit = None
                Frequencies = None
                AdministrationTime = MinMax.empty
                IntervalTime = MinMax.empty
                Duration = MinMax.empty
                FormLimit = None
                ComponentLimits =
                    [|
                        {
                            Name = generic
                            ProductIds = [||]
                            Limit = None
                            Products = [||]
                            SubstanceLimits = limits
                        }
                    |]
                RenalRuleSource = None
                Validated = None
                Check =
                    {
                        FreqCheck = None
                        DoseCheck = None
                    }
            }


        let solutionRule generic conc =
            {
                Id = HashId.empty
                DataId = RuleDataId.empty
                SourceText = ""
                GPKs = [||]
                HPKs = [||]
                ShelfLife = None
                StorageCondition = ""
                MinPh = None
                MaxPh = None
                SameLine = [||]
                NotSameLine = [||]
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = generic
                Form = None
                Route = "INTRAVENEUS"
                Indication = None
                DoseType = NoDoseType
                PatientCategory = PatientCategory.empty
                Dose = MinMax.empty
                AdjustUnit = None
                Diluents = [||]
                SolutionLimit = SolutionRule.SolutionLimit.empty
                DilutionLimits =
                    [|
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Substance generic) with
                            Concentration = conc
                        }
                    |]
            }


        let times n =
            n |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some


        let bounds min max =
            { MinMax.empty with
                Min = min
                Max = max
            }


        /// A dose fraction from min to max, each optional, as times.
        let fraction min max = bounds (min |> Option.bind times) (max |> Option.bind times)


        let doseFractionRule doseFraction =
            { solutionRule "vancomycine" MinMax.empty with
                DilutionLimits = [||]
                SolutionLimit = { SolutionRule.SolutionLimit.empty with DoseFraction = doseFraction }
            }


        /// A solution rule with a maximum dose fraction and nothing that bounds the preparation.
        let unboundedRule = bounds None (times 1N) |> doseFractionRule


        let maxConc n =
            { MinMax.empty with Max = n |> ValueUnit.singleWithUnit mgPerMl |> Limit.inclusive |> Some }


        let substance name conc : SubstanceItem =
            {
                Name = name
                Concentration = conc
                MolarConcentration = None
            }


        // an intravenous product of the generic with the substances
        let product generic subs : ProductComponent =
            {
                GPK = generic
                ATC = ""
                MainGroup = ""
                SubGroup = ""
                Generic = generic
                TallMan = ""
                Synonyms = [||]
                ProductLabels = []
                Label = generic
                Form = "injectievloeistof"
                Routes = [| "INTRAVENEUS" |]
                FormQuantities = 1N |> ValueUnit.singleWithUnit mL
                FormUnit = mL
                RequiresReconstitution = false
                Reconstitution = [||]
                Predilution = None
                Divisible = None
                Substances = subs
                TradeProducts = []
            }


        // a liquid at n mg/mL
        let liquid generic n =
            product generic [| substance generic (n |> ValueUnit.singleWithUnit mgPerMl |> Some) |]


        // a vial of n mg, dissolved in vol mL for the department; the product cache holds a powder per mL
        let powder generic n vol dep =
            { liquid generic n with
                Form = "poeder voor injectievloeistof"
                RequiresReconstitution = true
                Reconstitution =
                    [|
                        {
                            GPK = generic
                            Route = "INTRAVENEUS"
                            Location = None
                            Department = dep
                            MinAge = None
                            MaxAge = None
                            MinWeight = None
                            MaxWeight = None
                            SolventVolume = vol |> ValueUnit.singleWithUnit mL
                            ExpansionVolume = None
                            Solvent = "water"
                            ShelfLife = None
                            Notes = None
                        }
                    |]
                    |> Array.map (Product.ProductReconstitution.create [||])
            }


        // an intravenous dose rule of the generic in the form, with one component that holds the products
        let ivDoseRule generic form products =
            let dr = doseRule generic [||]

            { dr with
                Generic = { dr.Generic with Form = form }
                Route = "INTRAVENEUS"
                ComponentLimits = [| { dr.ComponentLimits[0] with Products = products } |]
            }


        let ivRouteMapping: RouteMapping[] =
            [|
                {
                    Long = "INTRAVENEUS"
                    Short = "iv"
                }
            |]


        let parenteral generic : ProductComponent =
            {
                GPK = ""
                ATC = ""
                MainGroup = ""
                SubGroup = ""
                Generic = generic
                TallMan = ""
                Synonyms = [||]
                ProductLabels = []
                Label = generic
                Form = "vloeistof"
                Routes = [| "INTRAVENEUS" |]
                FormQuantities = 10N |> ValueUnit.singleWithUnit Units.Volume.milliLiter
                FormUnit = Units.Volume.milliLiter
                RequiresReconstitution = false
                Reconstitution = [||]
                Predilution = None
                Divisible = None
                Substances = [||]
                TradeProducts = []
            }


        let solutionRow generic diluents : SolutionRuleData =
            {
                Id = HashId.empty
                RowId = HashId.empty
                RowNo = 0
                RuleId = HashId.empty
                GPKs = [||]
                HPKs = [||]
                SourceText = ""
                ShelfLife = None
                ShelfTemp = ""
                MinPh = None
                MaxPh = None
                CombY = []
                NonCombY = []
                Notes = ""
                PrepText = ""
                AdminText = ""
                Generic = generic
                Form = ""
                Route = "INTRAVENEUS"
                Indication = ""
                Location = None
                Department = None
                CVL = ""
                PVL = ""
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                MinGestAge = None
                MaxGestAge = None
                MinDose = None
                MaxDose = None
                DoseType = ""
                DoseText = ""
                Diluents = diluents
                Div = None
                Volumes = [||]
                MinVol = None
                MaxVol = None
                MinVolAdj = None
                MaxVolAdj = None
                AdjustUnit = ""
                MinPerc = None
                MaxPerc = None
                Component = ""
                Substance = generic
                Unit = "mg"
                Quantities = [||]
                MinQty = None
                MaxQty = None
                MinQtyAdj = None
                MaxQtyAdj = None
                MinDrip = None
                MaxDrip = None
                MinConc = Some(1N / 10N)
                MaxConc = Some(1N / 2N)
            }


        // the weights from the minimum up to, not including, the maximum, as the sheet reads them
        let weights min max =
            {
                Min = min |> ValueUnit.singleWithUnit Units.Weight.gram |> Limit.inclusive |> Some
                Max = max |> ValueUnit.singleWithUnit Units.Weight.gram |> Limit.exclusive |> Some
            }


        let withPatient f (sr: SolutionRule) = { sr with PatientCategory = sr.PatientCategory |> f }


        let withWeight mm = withPatient (fun pc -> { pc with Weight = mm })


        let warningText =
            function
            | Warning w -> w |> MessageContent.toText
            | m -> $"%A{m}"


        let single ws =
            match ws with
            | [ s ] -> s
            | ws -> ws |> failtestf "expected one warning, got %A"


        /// Runs the rule checks entry of the default registry on hand-built G-Standaard products, dose rules,
        /// solution rules and solution rule rows, and returns the texts of the warnings.
        let ruleCheckWarningsWith
            (genPresProducts: Informedica.ZIndex.Lib.Types.GenPresProduct[])
            (doseRules: DoseRule[])
            (solutionRules: SolutionRule[])
            (rows: SolutionRuleData[])
            =
            let reg =
                Map
                    [
                        Keys.ruleChecks.Name,
                        (Resources.defaultRegistry FormLogging.noOp (Workbook.Source.UrlId ""))[Keys.ruleChecks.Name]
                        Keys.parenteralMeds.Name, ofResult (fun () -> Ok(Array.empty<ProductComponent>))
                        Keys.solutionRuleData.Name, ofResult (fun () -> Ok rows)
                        Keys.genPresProducts.Name, ofResult (fun () -> Ok genPresProducts)
                        Keys.formularyProducts.Name, ofResult (fun () -> Ok(Array.empty<FormularyProduct>))
                        Keys.doseRules.Name, ofResult (fun () -> Ok doseRules)
                        Keys.solutionRules.Name, ofResult (fun () -> Ok solutionRules)
                        Keys.routeMappings.Name, ofResult (fun () -> Ok ivRouteMapping)
                    ]

            let eng = LoadEngine reg
            eng.Resolve Keys.ruleChecks
            eng.Warnings |> List.map warningText


        // The entry of the default registry, run on hand-built dose rules and solution rules.
        let ruleCheckWarnings doseRules solutionRules rows = ruleCheckWarningsWith [||] doseRules solutionRules rows


        let divisibleProduct gpk formUnit div : ProductComponent =
            { ProductFilterTests.baseProd with
                GPK = gpk
                Label = $"product %s{gpk}"
                Form = "form"
                FormUnit = formUnit
                Divisible = div
            }


        let pieceProduct gpk div = divisibleProduct gpk Units.Count.times div
        let volumeProduct gpk div = divisibleProduct gpk Units.Volume.milliLiter div


        let withProducts prods =
            let dr = doseRule "gen" [||]

            { dr with ComponentLimits = dr.ComponentLimits |> Array.map (fun cl -> { cl with Products = prods }) }


        let divisibleWarnings prods =
            [| prods |> withProducts |]
            |> DoseRule.divisibleWarnings
            |> List.map warningText


        let tests =
            testList
                "Rule checks"
                [
                    testList
                        "an inverted range"
                        [
                            test "a minimum above the maximum is reported with both limits" {
                                [ ("quantity", range mg 500N 100N) ]
                                |> Utils.MinMax.invertedRanges
                                |> Expect.equal "one text" [ "quantity Min Incl 500 mg > Max Incl 100 mg" ]
                            }

                            test "a minimum below the maximum is not reported" {
                                [ ("quantity", range mg 100N 500N) ]
                                |> Utils.MinMax.invertedRanges
                                |> Expect.isEmpty "none"
                            }

                            test "a minimum equal to an inclusive maximum is not reported" {
                                [ ("quantity", range mg 100N 100N) ]
                                |> Utils.MinMax.invertedRanges
                                |> Expect.isEmpty "none"
                            }

                            test "an inclusive minimum equal to an exclusive maximum is reported, no value fits" {
                                let mm =
                                    { range mg 100N 100N with
                                        Max = 100N |> ValueUnit.singleWithUnit mg |> Limit.exclusive |> Some
                                    }

                                [ ("quantity", mm) ]
                                |> Utils.MinMax.invertedRanges
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a minimum above the maximum in another unit of the same group is reported" {
                                let mm =
                                    {
                                        Min = 2N |> ValueUnit.singleWithUnit Units.Mass.gram |> Limit.inclusive |> Some
                                        Max = 100N |> ValueUnit.singleWithUnit mg |> Limit.inclusive |> Some
                                    }

                                [ ("quantity", mm) ]
                                |> Utils.MinMax.invertedRanges
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a range with only a minimum or no limits is not reported" {
                                let minOnly =
                                    { MinMax.empty with
                                        Min = 500N |> ValueUnit.singleWithUnit mg |> Limit.inclusive |> Some
                                    }

                                [ "a", minOnly; "b", MinMax.empty ]
                                |> Utils.MinMax.invertedRanges
                                |> Expect.isEmpty "none"
                            }
                        ]

                    testList
                        "dose rules"
                        [
                            test "the paracetamol quantity of the paracetamol/coffeine rule is reported, coffeine not" {
                                let s =
                                    [|
                                        doseRule
                                            "paracetamol/coffeine"
                                            [|
                                                substanceLimit "paracetamol" (range mg 500N 100N)
                                                substanceLimit "coffeine" (range mg 50N 100N)
                                            |]
                                    |]
                                    |> DoseRule.invertedRanges
                                    |> List.map warningText
                                    |> single

                                s |> Expect.stringContains "names the generic" "paracetamol/coffeine"
                                s |> Expect.stringContains "names the route" "ORAAL"
                                s
                                |> Expect.stringContains "names the range" "paracetamol quantity Min Incl 500 mg"
                            }

                            test "a rule with no inverted range gives no warning" {
                                [|
                                    doseRule "paracetamol" [| substanceLimit "paracetamol" (range mg 100N 500N) |]
                                |]
                                |> DoseRule.invertedRanges
                                |> Expect.isEmpty "none"
                            }

                            test "the same rule expanded for two forms gives one warning" {
                                let dr = doseRule "paracetamol" [| substanceLimit "paracetamol" (range mg 500N 100N) |]

                                [| dr; { dr with Id = HashId.ofFields [ "2" ] } |]
                                |> DoseRule.invertedRanges
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "an inverted form limit and an inverted patient weight are reported" {
                                let dr =
                                    { doseRule "paracetamol" [||] with
                                        FormLimit = Some { DoseLimit.limit with PerTime = range mg 4000N 1000N }
                                        PatientCategory =
                                            { PatientCategory.empty with
                                                Weight = range Units.Weight.gram 50000N 10000N
                                            }
                                    }

                                let ws = [| dr |] |> DoseRule.invertedRanges |> List.map warningText
                                ws |> List.length |> Expect.equal "two" 2
                                ws
                                |> List.exists (String.contains "form per time")
                                |> Expect.isTrue "form per time"
                                ws |> List.exists (String.contains "weight") |> Expect.isTrue "weight"
                            }
                        ]

                    testList
                        "a fixed administration time"
                        [
                            let hour = Units.Time.hour

                            let withAdminTime mm = { doseRule "vancomycine" [||] with AdministrationTime = mm }

                            test
                                "a minimum equal to the maximum is reported with the generic, the route and both limits" {
                                [| range hour 2N 2N |> withAdminTime |]
                                |> DoseRule.fixedAdministrationTimes
                                |> List.map warningText
                                |> single
                                |> fun s ->
                                    s |> Expect.stringContains "names the generic" "vancomycine"
                                    s |> Expect.stringContains "names the route" "ORAAL"
                                    s |> Expect.stringContains "names the range" "administration time Min Incl 2"
                            }

                            test "a minimum equal to the maximum in another unit of the same group is reported" {
                                {
                                    Min = 120N |> ValueUnit.singleWithUnit Units.Time.minute |> Limit.inclusive |> Some
                                    Max = 2N |> ValueUnit.singleWithUnit hour |> Limit.inclusive |> Some
                                }
                                |> withAdminTime
                                |> Array.singleton
                                |> DoseRule.fixedAdministrationTimes
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a minimum below the maximum is not reported" {
                                [| range hour 1N 2N |> withAdminTime |]
                                |> DoseRule.fixedAdministrationTimes
                                |> Expect.isEmpty "none"
                            }

                            test "a minimum above the maximum is left to the inverted range check" {
                                [| range hour 3N 2N |> withAdminTime |]
                                |> DoseRule.fixedAdministrationTimes
                                |> Expect.isEmpty "none"
                            }

                            test "an exclusive limit equal to the other limit is left to the inverted range check" {
                                { range hour 2N 2N with
                                    Max = 2N |> ValueUnit.singleWithUnit hour |> Limit.exclusive |> Some
                                }
                                |> withAdminTime
                                |> Array.singleton
                                |> DoseRule.fixedAdministrationTimes
                                |> Expect.isEmpty "none"
                            }

                            test "an administration time with only a minimum or no limits is not reported" {
                                let minOnly =
                                    { MinMax.empty with
                                        Min = 2N |> ValueUnit.singleWithUnit hour |> Limit.inclusive |> Some
                                    }

                                [| minOnly |> withAdminTime; MinMax.empty |> withAdminTime |]
                                |> DoseRule.fixedAdministrationTimes
                                |> Expect.isEmpty "none"
                            }

                            test "an equal minimum and maximum of the interval time is not reported" {
                                [| { doseRule "vancomycine" [||] with IntervalTime = range hour 8N 8N } |]
                                |> DoseRule.fixedAdministrationTimes
                                |> Expect.isEmpty "none"
                            }

                            test "the same rule expanded for two forms gives one warning" {
                                let dr = range hour 2N 2N |> withAdminTime

                                [| dr; { dr with Id = HashId.ofFields [ "2" ] } |]
                                |> DoseRule.fixedAdministrationTimes
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "the rule checks report a fixed administration time" {
                                ruleCheckWarnings [| range hour 2N 2N |> withAdminTime |] [||] [||]
                                |> List.exists (String.contains "administration time whose minimum equals the maximum")
                                |> Expect.isTrue "reported"
                            }
                        ]

                    testList
                        "the Divisible of the products"
                        [
                            test "products with the same Divisible give no warning" {
                                [| pieceProduct "1" (Some 2N); pieceProduct "2" (Some 2N) |]
                                |> divisibleWarnings
                                |> Expect.isEmpty "none"
                            }

                            testList
                                "a product without a Divisible is reported, whatever its form"
                                [
                                    for name, p in
                                        [ "a piece", pieceProduct "1" None; "a volume", volumeProduct "1" None ] do
                                        test $"%s{name}" {
                                            [| p |]
                                            |> divisibleWarnings
                                            |> single
                                            |> Expect.stringContains "names the GPK" "GPK 1,"
                                        }
                                ]

                            test "a product without a GPK is left out, also beside a product without a Divisible" {
                                [| pieceProduct "" None; pieceProduct "" None; pieceProduct "1" None |]
                                |> withProducts
                                |> Array.singleton
                                |> DoseRule.missingDivisibles
                                |> List.length
                                |> Expect.equal "only the product with a GPK" 1
                            }

                            test "a product in two dose rules is reported once" {
                                let dr = withProducts [| pieceProduct "1" None |]

                                [| dr; { dr with Route = "RECTAAL" } |]
                                |> DoseRule.missingDivisibles
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a component limit that mixes products with and without a Divisible is reported" {
                                let s =
                                    [| pieceProduct "1" (Some 2N); pieceProduct "2" None |]
                                    |> divisibleWarnings
                                    |> List.filter (String.contains "Components with products without Divisible")
                                    |> single

                                s |> Expect.stringContains "names the product" "product 2"
                                s |> Expect.stringContains "names the route" "ORAAL"
                            }

                            test "only products without a Divisible is no mix" {
                                [| pieceProduct "1" None; pieceProduct "2" None |]
                                |> withProducts
                                |> Array.singleton
                                |> DoseRule.mixedDivisibles
                                |> Expect.isEmpty "none"
                            }

                            test "products in mL that disagree are reported with their values" {
                                let s =
                                    [| volumeProduct "1" (Some 10N); volumeProduct "2" (Some 1N) |]
                                    |> divisibleWarnings
                                    |> single

                                s |> Expect.stringContains "first" "product 1: 10"
                                s |> Expect.stringContains "second" "product 2: 1"
                            }

                            test "products in pieces that disagree are not reported" {
                                [| pieceProduct "1" (Some 4N); pieceProduct "2" (Some 1N) |]
                                |> divisibleWarnings
                                |> Expect.isEmpty "the split handles these"
                            }

                            test "a volume product is not compared with a product in pieces" {
                                [| volumeProduct "1" (Some 10N); pieceProduct "2" (Some 1N) |]
                                |> divisibleWarnings
                                |> Expect.isEmpty "only one value in a volume unit"
                            }

                            test "the same warning from a rule expanded for two forms is given once" {
                                let dr = withProducts [| volumeProduct "1" (Some 10N); volumeProduct "2" (Some 1N) |]

                                [| dr; { dr with Id = HashId.ofFields [ "2" ] } |]
                                |> DoseRule.disagreeingDivisibles
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a component with the name of the generic is left out of the subject" {
                                let lastField name =
                                    let dr =
                                        withProducts [| volumeProduct "1" (Some 10N); volumeProduct "2" (Some 1N) |]

                                    [|
                                        { dr with
                                            ComponentLimits =
                                                dr.ComponentLimits |> Array.map (fun cl -> { cl with Name = name dr })
                                        }
                                    |]
                                    |> DoseRule.disagreeingDivisibles
                                    |> List.choose (
                                        function
                                        | Warning c -> c.Subject |> List.tryLast
                                        | _ -> None
                                    )

                                (lastField (_.Generic >> Generic.toString), lastField (fun _ -> "other"))
                                |> Expect.equal
                                    "no field for the generic, the field for another name"
                                    ([ "" ], [ "other" ])
                            }

                            test "no dose rules give no warnings" {
                                [||] |> DoseRule.divisibleWarnings |> Expect.isEmpty "none"
                            }
                        ]

                    testList
                        "missing diluents"
                        [
                            let parenteral = [| parenteral "NaCl 0,9%"; parenteral "glucose 5%" |]

                            test "diluents that match a parenteral product give no warning" {
                                [| solutionRow "granisetron" [ "NaCl 0,9%" ] |]
                                |> SolutionRule.missingDiluents parenteral
                                |> Expect.isEmpty "none"
                            }

                            test "the match ignores case" {
                                [| solutionRow "granisetron" [ "nacl 0,9%" ] |]
                                |> SolutionRule.missingDiluents parenteral
                                |> Expect.isEmpty "none"
                            }

                            test "diluents that match no parenteral product give one warning naming them" {
                                let s =
                                    [| solutionRow "granisetron" [ "NaCl 0,45%"; "glucose 10%" ] |]
                                    |> SolutionRule.missingDiluents parenteral
                                    |> List.map warningText
                                    |> single

                                s |> Expect.stringContains "names the generic" "granisetron"
                                s |> Expect.stringContains "names the diluents" "NaCl 0,45%|glucose 10%"
                            }

                            test "one matching solution among several is enough" {
                                [| solutionRow "granisetron" [ "NaCl 0,45%"; "glucose 5%" ] |]
                                |> SolutionRule.missingDiluents parenteral
                                |> Expect.isEmpty "none"
                            }

                            test "an empty Diluents column gives no warning" {
                                [| solutionRow "granisetron" []; solutionRow "granisetron" [ "" ] |]
                                |> SolutionRule.missingDiluents parenteral
                                |> Expect.isEmpty "none"
                            }

                            test "with no parenteral products at all, a rule asking for diluents is reported" {
                                [| solutionRow "granisetron" [ "NaCl 0,9%" ] |]
                                |> SolutionRule.missingDiluents [||]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "two rows of one rule, one per substance, give one warning" {
                                [|
                                    { solutionRow "a/b" [ "NaCl 0,45%" ] with Substance = "a" }
                                    { solutionRow "a/b" [ "NaCl 0,45%" ] with Substance = "b" }
                                |]
                                |> SolutionRule.missingDiluents parenteral
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "two rules for two departments give two warnings" {
                                [|
                                    { solutionRow "granisetron" [ "NaCl 0,45%" ] with Department = Some "ICK" }
                                    { solutionRow "granisetron" [ "NaCl 0,45%" ] with Department = Some "NEO" }
                                |]
                                |> SolutionRule.missingDiluents parenteral
                                |> List.length
                                |> Expect.equal "two" 2
                            }

                            // rows with the same rule key fields and a dose range in different units map to two
                            // solution rules, but are grouped as one
                            test "two rows with a dose range in different units give one warning" {
                                [|
                                    { solutionRow "gen" [ "NaCl 0,45%" ] with
                                        MinDose = Some 1N
                                        MaxDose = Some 2N
                                        Substance = "a"
                                        Unit = "mg"
                                    }
                                    { solutionRow "gen" [ "NaCl 0,45%" ] with
                                        MinDose = Some 1N
                                        MaxDose = Some 2N
                                        Substance = "b"
                                        Unit = "mmol"
                                    }
                                |]
                                |> SolutionRule.missingDiluents parenteral
                                |> Expect.hasLength "one warning" 1
                            }
                        ]

                    testList
                        "substances without an allowed strength"
                        [
                            test "a limit below the only strength reports the substance" {
                                solutionRule "zidovudine" (maxConc (5N / 2N))
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "zidovudine" 10N |]
                                |> Expect.equal "zidovudine" [| "zidovudine" |]
                            }

                            test "a limit that allows one of two strengths reports nothing" {
                                solutionRule "midazolam" (maxConc 5N)
                                |> SolutionRule.substancesWithoutAllowedStrength
                                    [| liquid "midazolam" 1N; liquid "midazolam" 5N |]
                                |> Expect.isEmpty "none"
                            }

                            test "a limit below both of two strengths reports the substance" {
                                solutionRule "teicoplanine" (maxConc 10N)
                                |> SolutionRule.substancesWithoutAllowedStrength
                                    [| liquid "teicoplanine" 64N; liquid "teicoplanine" 127N |]
                                |> Expect.equal "teicoplanine" [| "teicoplanine" |]
                            }

                            test "a strength equal to an inclusive maximum is allowed" {
                                solutionRule "tigecycline" (maxConc 1N)
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "tigecycline" 1N |]
                                |> Expect.isEmpty "none"
                            }

                            test "a limit of 10 to 10 mg/mL allows 10 mg/mL" {
                                solutionRule "voriconazol" (range mgPerMl 10N 10N)
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "voriconazol" 10N |]
                                |> Expect.isEmpty "none"
                            }

                            test "a limit of 10 to 10 mg/mL does not allow 10.5 mg/mL" {
                                solutionRule "voriconazol" (range mgPerMl 10N 10N)
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "voriconazol" (21N / 2N) |]
                                |> Expect.equal "voriconazol" [| "voriconazol" |]
                            }

                            test "a strength in grams per mL is compared in the same unit group" {
                                let gPerMl = Units.Mass.gram |> ValueUnit.per mL

                                solutionRule "tigecycline" (maxConc 1N)
                                |> SolutionRule.substancesWithoutAllowedStrength
                                    [|
                                        product
                                            "tigecycline"
                                            [|
                                                substance
                                                    "tigecycline"
                                                    ((1N / 100N) |> ValueUnit.singleWithUnit gPerMl |> Some)
                                            |]
                                    |]
                                |> Expect.equal "10 mg/mL is above 1 mg/mL" [| "tigecycline" |]
                            }

                            test "a strength per piece is not compared, so nothing is reported" {
                                let mgPerVial = mg |> ValueUnit.per (Units.General.general "flacon")

                                solutionRule "teicoplanine" (maxConc 10N)
                                |> SolutionRule.substancesWithoutAllowedStrength
                                    [|
                                        product
                                            "teicoplanine"
                                            [|
                                                substance
                                                    "teicoplanine"
                                                    (400N |> ValueUnit.singleWithUnit mgPerVial |> Some)
                                            |]
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "a product without the substance reports nothing" {
                                solutionRule "zidovudine" (maxConc (5N / 2N))
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "esmolol" 10N |]
                                |> Expect.isEmpty "none"
                            }

                            test "no products report nothing" {
                                solutionRule "zidovudine" (maxConc (5N / 2N))
                                |> SolutionRule.substancesWithoutAllowedStrength [||]
                                |> Expect.isEmpty "none"
                            }

                            test "a rule without a concentration limit reports nothing" {
                                solutionRule "zidovudine" MinMax.empty
                                |> SolutionRule.substancesWithoutAllowedStrength [| liquid "zidovudine" 10N |]
                                |> Expect.isEmpty "none"
                            }
                        ]

                    testList
                        "undiluted rules without allowed strength"
                        [
                            let injection = Solution "injectievloeistof"
                            let zidovudine = [| ivDoseRule "zidovudine" injection [| liquid "zidovudine" 10N |] |]
                            let undilutedWithoutAllowedStrength =
                                SolutionRule.undilutedRulesWithoutAllowedStrength ivRouteMapping
                            let ick = { PatientCategory.empty with Department = Some "ICK" }

                            // a teicoplanine dose rule with a powder of 400 mg in 3 mL, reconstituted only at
                            // the location
                            let teicoplanineAt location =
                                let p = powder "teicoplanine" 400N 3N None

                                ivDoseRule
                                    "teicoplanine"
                                    (Solid "poeder voor injectievloeistof")
                                    [|
                                        { p with
                                            Reconstitution =
                                                p.Reconstitution
                                                |> Array.map (fun r -> { r with Rule.Location = location })
                                        }
                                    |]

                            test "a rule without diluents whose limit allows no strength gives one warning" {
                                let s =
                                    [| solutionRule "zidovudine" (maxConc (5N / 2N)) |]
                                    |> undilutedWithoutAllowedStrength zidovudine
                                    |> List.map warningText
                                    |> single

                                s |> Expect.stringContains "names the generic" "zidovudine"

                                s
                                |> Expect.stringContains
                                    "says why"
                                    "Solution rules given undiluted whose concentration limit allows no strength of their products: zidovudine"

                                s
                                |> String.contains "no diluent"
                                |> Expect.isFalse "does not say a diluent is missing"
                            }

                            test "a single substance with the name of the generic is left out of the detail" {
                                [| solutionRule "zidovudine" (maxConc (5N / 2N)) |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> List.choose (
                                    function
                                    | Warning c -> Some c.Detail
                                    | _ -> None
                                )
                                |> Expect.equal "an empty detail" [ "" ]
                            }

                            test "a rule with a diluent gives no warning" {
                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with
                                        Diluents = [| liquid "glucose 5%" 50N |]
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> Expect.isEmpty "none"
                            }

                            test "a rule whose limit allows the strength gives no warning" {
                                [| solutionRule "zidovudine" (maxConc 10N) |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule with two components gives no warning, the second can dilute" {
                                let dr = zidovudine[0]

                                let dr =
                                    { dr with
                                        ComponentLimits =
                                            Array.append
                                                dr.ComponentLimits
                                                [| { dr.ComponentLimits[0] with Name = "glucose 5%" } |]
                                    }

                                [| solutionRule "zidovudine" (maxConc (5N / 2N)) |]
                                |> undilutedWithoutAllowedStrength [| dr |]
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule of another generic gives no warning" {
                                [| solutionRule "zidovudine" (maxConc (5N / 2N)) |]
                                |> undilutedWithoutAllowedStrength
                                    [| ivDoseRule "esmolol" injection [| liquid "zidovudine" 10N |] |]
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule of another indication gives no warning" {
                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with
                                        Indication = Some "HIV profylaxe"
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule of another dose type gives no warning" {
                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with DoseType = Continuous "" }
                                |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> Expect.isEmpty "none"
                            }

                            test "a powder is compared at the strength it has once dissolved for the department" {
                                // 400 mg in 3 mL is about 133 mg/mL
                                [| { solutionRule "teicoplanine" (maxConc 10N) with PatientCategory = ick } |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| powder "teicoplanine" 400N 3N (Some "ICK") |]
                                    |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a powder dissolved to a strength within the limit gives no warning" {
                                // 400 mg in 40 mL is 10 mg/mL
                                [| { solutionRule "teicoplanine" (maxConc 10N) with PatientCategory = ick } |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| powder "teicoplanine" 400N 40N (Some "ICK") |]
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "a powder dose rule that fails next to a liquid dose rule that fits gives one warning" {
                                [| { solutionRule "teicoplanine" (maxConc 10N) with PatientCategory = ick } |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solution "infusievloeistof")
                                            [| liquid "teicoplanine" 4N |]
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| powder "teicoplanine" 400N 3N (Some "ICK") |]
                                    |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a dose rule for another department gives no warning" {
                                let dr = zidovudine[0]

                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with PatientCategory = ick }
                                |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        { dr with
                                            PatientCategory = { dr.PatientCategory with Department = Some "NEO" }
                                        }
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule for another location gives no warning" {
                                let dr = zidovudine[0]

                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with
                                        PatientCategory = { PatientCategory.empty with Location = Some "UMCU" }
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        { dr with PatientCategory = { dr.PatientCategory with Location = Some "AMC" } }
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule for the same department gives the warning" {
                                let dr = zidovudine[0]

                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with PatientCategory = ick }
                                |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        { dr with
                                            PatientCategory = { dr.PatientCategory with Department = Some "ICK" }
                                        }
                                    |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a rule without a department checks a powder for the department of its reconstitution" {
                                // 400 mg in 3 mL is about 133 mg/mL, reconstituted only for ICK
                                [| solutionRule "teicoplanine" (maxConc 10N) |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| powder "teicoplanine" 400N 3N (Some "ICK") |]
                                    |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a rule without a location checks a powder for the location of its reconstitution" {
                                // 400 mg in 3 mL is about 133 mg/mL, reconstituted only at UMCU
                                [| solutionRule "teicoplanine" (maxConc 10N) |]
                                |> undilutedWithoutAllowedStrength [| teicoplanineAt (Some "UMCU") |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a rule at the location of the reconstitution checks the powder" {
                                [|
                                    { solutionRule "teicoplanine" (maxConc 10N) with
                                        PatientCategory = { PatientCategory.empty with Location = Some "UMCU" }
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength [| teicoplanineAt (Some "UMCU") |]
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "a rule at another location than the reconstitution does not check the powder" {
                                [|
                                    { solutionRule "teicoplanine" (maxConc 10N) with
                                        PatientCategory = { PatientCategory.empty with Location = Some "AMC" }
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength [| teicoplanineAt (Some "UMCU") |]
                                |> Expect.isEmpty "none"
                            }

                            test "a rule from 1 year gives no warning for a powder reconstituted only for a neonate" {
                                // 400 mg in 3 mL is about 133 mg/mL, reconstituted only before 28 days
                                let neonatePowder =
                                    let p = powder "teicoplanine" 400N 3N None

                                    { p with
                                        Reconstitution =
                                            p.Reconstitution |> Array.map (fun r -> { r with Rule.MaxAge = Some 28N })
                                    }

                                let fromOneYear =
                                    { PatientCategory.empty with
                                        Age =
                                            { MinMax.empty with
                                                Min =
                                                    365N
                                                    |> ValueUnit.singleWithUnit Units.Time.day
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                            |> AbsoluteAge
                                    }

                                [|
                                    { solutionRule "teicoplanine" (maxConc 10N) with PatientCategory = fromOneYear }
                                |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| neonatePowder |]
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "a dose rule from 1 year gives no warning for a solution rule before 28 days" {
                                let age min max =
                                    { PatientCategory.empty with
                                        Age =
                                            MinMax.empty
                                            |> fun mm ->
                                                { mm with
                                                    Min =
                                                        min
                                                        |> Option.map (
                                                            ValueUnit.singleWithUnit Units.Time.day >> Limit.inclusive
                                                        )
                                                    Max =
                                                        max
                                                        |> Option.map (
                                                            ValueUnit.singleWithUnit Units.Time.day >> Limit.exclusive
                                                        )
                                                }
                                            |> AbsoluteAge
                                    }

                                let dr = zidovudine[0]

                                [|
                                    { solutionRule "zidovudine" (maxConc (5N / 2N)) with
                                        PatientCategory = age None (Some 28N)
                                    }
                                |]
                                |> undilutedWithoutAllowedStrength
                                    [| { dr with PatientCategory = age (Some 365N) None } |]
                                |> Expect.isEmpty "none"
                            }

                            test "a rule without a department gives no warning when the powder fits in that department" {
                                // 400 mg in 40 mL is 10 mg/mL, reconstituted only for ICK
                                [| solutionRule "teicoplanine" (maxConc 10N) |]
                                |> undilutedWithoutAllowedStrength
                                    [|
                                        ivDoseRule
                                            "teicoplanine"
                                            (Solid "poeder voor injectievloeistof")
                                            [| powder "teicoplanine" 400N 40N (Some "ICK") |]
                                    |]
                                |> Expect.isEmpty "none"
                            }

                            test "two equal rules give one warning" {
                                [|
                                    solutionRule "zidovudine" (maxConc (5N / 2N))
                                    solutionRule "zidovudine" (maxConc (5N / 2N))
                                |]
                                |> undilutedWithoutAllowedStrength zidovudine
                                |> List.length
                                |> Expect.equal "one" 1
                            }

                            test "the rule checks at load report a product without a Divisible" {
                                ruleCheckWarnings [| withProducts [| pieceProduct "1" None |] |] [||] [||]
                                |> List.exists (String.contains "without Divisible")
                                |> Expect.isTrue "reported"
                            }

                            test "the rule checks at load report the rule" {
                                ruleCheckWarnings zidovudine [| solutionRule "zidovudine" (maxConc (5N / 2N)) |] [||]
                                |> List.exists (String.contains "given undiluted")
                                |> Expect.isTrue "reported"
                            }
                        ]

                    testList
                        "competing solution rules"
                        [
                            let day1 = Timed "dag 1"
                            let day2 = Timed "dag 2"
                            let injection = Solution "injectievloeistof"

                            let rule doseType =
                                { solutionRule "samenstelling c" MinMax.empty with DoseType = doseType }

                            let withAccess access = withPatient (fun pc -> { pc with Access = access })
                            let withDepartment dep = withPatient (fun pc -> { pc with Department = Some dep })

                            let competing rules =
                                let dr = ivDoseRule "samenstelling c" injection [||]

                                rules
                                |> SolutionRule.competingRules ivRouteMapping [| { dr with DoseType = day1 } |]

                            test "a rule without a dose type competes with a rule of the dose type" {
                                [| rule NoDoseType; rule day1 |]
                                |> competing
                                |> List.map warningText
                                |> single
                                |> Expect.stringContains "says what is wrong" "one dose rule and one patient"
                            }

                            test "rules that overlap outside the weights of the dose rule do not compete" {
                                let dr = ivDoseRule "samenstelling c" injection [||]

                                let dr =
                                    { dr with
                                        DoseType = day1
                                        PatientCategory = { dr.PatientCategory with Weight = weights 1000N 5000N }
                                    }

                                [|
                                    rule day1 |> withWeight (weights 10000N 20000N)
                                    rule day1 |> withWeight (weights 10000N 20000N)
                                |]
                                |> SolutionRule.competingRules ivRouteMapping [| dr |]
                                |> Expect.isEmpty "no patient of the dose rule reaches them"
                            }

                            test "two spellings of one generic compete" {
                                [| rule NoDoseType; { rule day1 with Generic = "Samenstelling C" } |]
                                |> competing
                                |> Expect.hasLength "the matching ignores the case" 1
                            }

                            test "a rule for adults and a rule for infants do not compete" {
                                let anyPatient =
                                    { ivDoseRule "samenstelling c" injection [||] with
                                        DoseType = day1
                                        PatientCategory = PatientCategory.empty
                                    }

                                let days n =
                                    n |> ValueUnit.singleWithUnit Units.Time.day |> Limit.exclusive |> Some

                                [|
                                    rule day1 |> withPatient (fun pc -> { pc with Age = IsAdult })
                                    rule day1
                                    |> withPatient (fun pc ->
                                        { pc with Age = AbsoluteAge { MinMax.empty with Max = days 365N } }
                                    )
                                |]
                                |> SolutionRule.competingRules ivRouteMapping [| anyPatient |]
                                |> Expect.isEmpty "no patient is both"
                            }

                            test "rules of another dose text do not compete" {
                                [| rule day1; rule day2 |] |> competing |> Expect.isEmpty "one rule per day"
                            }

                            test "rules for weights that touch do not compete" {
                                [|
                                    rule day1 |> withWeight (weights 7000N 10000N)
                                    rule day1 |> withWeight (weights 10000N 16000N)
                                |]
                                |> competing
                                |> Expect.isEmpty "10 kg is in the second rule only"
                            }

                            test "rules for weights that overlap compete" {
                                [|
                                    rule day1 |> withWeight (weights 7000N 11000N)
                                    rule day1 |> withWeight (weights 10000N 16000N)
                                |]
                                |> competing
                                |> Expect.hasLength "from 10 to 11 kg" 1
                            }

                            test "a rule without a weight competes with a rule with a weight" {
                                [| rule day1; rule day1 |> withWeight (weights 7000N 10000N) |]
                                |> competing
                                |> Expect.hasLength "no weight restricts nothing" 1
                            }

                            test "rules of two departments do not compete" {
                                [| rule day1 |> withDepartment "ICK"; rule day1 |> withDepartment "ICC" |]
                                |> competing
                                |> Expect.isEmpty "a patient is in one department"
                            }

                            test "a rule without a department competes with a rule of a department" {
                                [| rule day1; rule day1 |> withDepartment "ICK" |]
                                |> competing
                                |> Expect.hasLength "both reach a patient on the ICK" 1
                            }

                            test "a CVL rule and a PVL rule do not compete" {
                                [| rule day1 |> withAccess CVL; rule day1 |> withAccess PVL |]
                                |> competing
                                |> Expect.isEmpty "the access device picks"
                            }

                            test "a rule for any access competes with a CVL rule" {
                                [| rule day1; rule day1 |> withAccess CVL |]
                                |> competing
                                |> Expect.hasLength "both reach a patient with a CVL" 1
                            }

                            test "rules without a shared dose rule do not compete" {
                                [| rule NoDoseType; rule day1 |]
                                |> SolutionRule.competingRules ivRouteMapping [||]
                                |> Expect.isEmpty "no dose rule"
                            }

                            test "a single rule does not compete" {
                                [| rule day1 |] |> competing |> Expect.isEmpty "one rule"
                            }

                            let withDose max (sr: SolutionRule) =
                                { sr with
                                    Dose =
                                        { MinMax.empty with
                                            Max =
                                                max
                                                |> ValueUnit.singleWithUnit Units.Mass.milliGram
                                                |> Limit.inclusive
                                                |> Some
                                        }
                                }

                            let withId id (sr: SolutionRule) = { sr with Id = HashId.create id }

                            test "rules with different dose ranges show their dose ranges and no rule ids" {
                                [|
                                    rule day1 |> withDose 10N |> withId "aaaaaaaaaaaa"
                                    rule day1 |> withDose 20N |> withId "bbbbbbbbbbbb"
                                |]
                                |> competing
                                |> List.map warningText
                                |> single
                                |> fun text ->
                                    (text.Contains "10 mg", text.Contains "20 mg", text.Contains "id ")
                                    |> Expect.equal "both dose ranges, no ids" (true, true, false)
                            }

                            test "rules with equal dose ranges and other weights show no rule ids" {
                                [|
                                    rule day1 |> withWeight (weights 7000N 11000N) |> withId "aaaaaaaaaaaa"
                                    rule day1 |> withWeight (weights 10000N 16000N) |> withId "bbbbbbbbbbbb"
                                |]
                                |> competing
                                |> List.map warningText
                                |> single
                                |> String.contains "id "
                                |> Expect.isFalse "the weights tell them apart"
                            }

                            test "rules that read the same show their rule ids" {
                                let a = rule day1 |> withDose 10N |> withId "aaaaaaaaaaaa"
                                let b = rule day1 |> withDose 10N |> withId "bbbbbbbbbbbb"

                                [| a; b |]
                                |> competing
                                |> List.map warningText
                                |> single
                                |> fun text ->
                                    (text.Contains(HashId.toString a.Id), text.Contains(HashId.toString b.Id))
                                    |> Expect.equal "both ids" (true, true)
                            }

                            test "pairs that would give the same warning show their rule ids" {
                                let a = rule day1 |> withDose 10N |> withId "aaaaaaaaaaaa"
                                let b = rule day1 |> withDose 20N |> withId "bbbbbbbbbbbb"
                                let c = rule day1 |> withDose 20N |> withId "cccccccccccc"

                                [| a; b; c |]
                                |> competing
                                |> List.map warningText
                                |> fun texts ->
                                    (texts |> List.forall (String.contains "id "), texts |> List.distinct |> List.length)
                                    |> Expect.equal "every warning has ids and its own text" (true, 3)
                            }

                            test "three rules that compete give each pair once" {
                                [|
                                    rule day1 |> withWeight (weights 1000N 5000N)
                                    rule day1 |> withWeight (weights 2000N 6000N)
                                    rule NoDoseType
                                |]
                                |> competing
                                |> Expect.hasLength "three pairs" 3
                            }

                            test "the rule checks at load report the pair" {
                                let dr = ivDoseRule "samenstelling c" injection [||]

                                ruleCheckWarnings
                                    [| { dr with DoseType = day1 } |]
                                    [| rule NoDoseType; rule day1 |]
                                    [||]
                                |> List.exists (String.contains "one dose rule and one patient")
                                |> Expect.isTrue "reported"
                            }
                        ]

                    testList
                        "the diluents of a solution rule"
                        [
                            let gluc = [| parenteral "gluc 20%"; parenteral "gluc 30%" |]

                            let diluentRow cell =
                                { solutionRow "samenstelling c" cell with
                                    Component = "diluent"
                                    Substance = ""
                                    Unit = "mL"
                                    MinConc = None
                                    MaxConc = None
                                    AdjustUnit = "kg"
                                    MinQtyAdj = Some 36N
                                    MaxQtyAdj = Some 44N
                                }

                            let mapped rows =
                                match rows |> SolutionRule.map ivRouteMapping gluc [||] with
                                | Ok [| solRule |] -> solRule
                                | res -> failtest $"expected one solution rule, got %A{res}"

                            let targets (solRule: SolutionRule) =
                                solRule.DilutionLimits
                                |> Array.map (_.DilutionLimitTarget >> SolutionRule.DilutionTarget.toString)

                            test "keep the order of the Diluents cell" {
                                [| solutionRow "samenstelling c" [ "gluc 30%"; "gluc 20%" ] |]
                                |> mapped
                                |> _.Diluents
                                |> Array.map _.Generic
                                |> Expect.equal "gluc 30% first, as in the cell" [| "gluc 30%"; "gluc 20%" |]
                            }

                            test "a diluent row gives one component limit per diluent, named after the diluent" {
                                let cell = [ "gluc 20%"; "gluc 30%" ]
                                // every row of a rule repeats the adjust unit of the diluent row
                                let substanceRow = { solutionRow "samenstelling c" cell with AdjustUnit = "kg" }
                                let solRule = [| substanceRow; diluentRow cell |] |> mapped

                                solRule
                                |> targets
                                |> Expect.equal
                                    "the substance, then each diluent"
                                    [| "samenstelling c"; "gluc 20%"; "gluc 30%" |]

                                solRule.DilutionLimits[1..]
                                |> Array.map _.QuantityAdjust
                                |> Array.distinct
                                |> Expect.hasLength "the limit of the diluent row for both diluents" 1
                            }

                            test "a diluent row limits a diluent as a row named after the diluent does" {
                                let cell = [ "gluc 30%" ]
                                let byDiluent = [| diluentRow cell |] |> mapped
                                let byName = [| { diluentRow cell with Component = "gluc 30%" } |] |> mapped

                                byDiluent.DilutionLimits |> Expect.equal "the same limits" byName.DilutionLimits
                            }

                            test "the Component diluent is matched in any case" {
                                [| { diluentRow [ "gluc 30%" ] with Component = "Diluent" } |]
                                |> mapped
                                |> targets
                                |> Expect.equal "the diluent" [| "gluc 30%" |]
                            }

                            test "a diluent row of a rule without diluents gives no limit" {
                                [| diluentRow [] |]
                                |> SolutionRule.map ivRouteMapping gluc [||]
                                |> Result.map (Array.collect _.DilutionLimits)
                                |> Expect.equal "no limit" (Ok [||])
                            }

                            test "a diluent row in a rule with an empty cell gives a warning" {
                                [| diluentRow [] |]
                                |> SolutionRule.diluentRowsWithoutDiluent gluc
                                |> List.map warningText
                                |> single
                                |> Expect.stringContains "names the cause" "a diluent row but no diluent"
                            }

                            test "a diluent row in a rule whose cell names no parenteral product gives a warning" {
                                [| diluentRow [ "gluc 11%" ] |]
                                |> SolutionRule.diluentRowsWithoutDiluent gluc
                                |> Expect.hasLength "one warning" 1
                            }

                            test "a diluent row in a rule with a diluent gives no warning" {
                                [| diluentRow [ "gluc 20%" ] |]
                                |> SolutionRule.diluentRowsWithoutDiluent gluc
                                |> Expect.isEmpty "no warning"
                            }

                            test "a rule without a diluent row gives no warning" {
                                [| solutionRow "samenstelling c" [] |]
                                |> SolutionRule.diluentRowsWithoutDiluent gluc
                                |> Expect.isEmpty "no warning"
                            }

                            test "a diluent row with a substance is a substance limit" {
                                [| { diluentRow [ "gluc 30%" ] with Substance = "glucose" } |]
                                |> mapped
                                |> targets
                                |> Expect.equal "the substance" [| "glucose" |]
                            }
                        ]

                    testList
                        "a diluent that is also a component of the dose rule"
                        [
                            let injection = Solution "injectievloeistof"

                            let withGlucose =
                                let dr = ivDoseRule "samenstelling c" injection [||]
                                let cl = dr.ComponentLimits[0]
                                { dr with ComponentLimits = [| cl; { cl with Name = "gluc 30%" } |] }

                            let withDiluent dil =
                                { solutionRule "samenstelling c" MinMax.empty with Diluents = [| parenteral dil |] }

                            test "is found" {
                                withDiluent "gluc 30%"
                                |> SolutionRule.componentDiluents withGlucose
                                |> Expect.equal "gluc 30%" [| "gluc 30%" |]
                            }

                            test "matches the name in any case" {
                                withDiluent "Gluc 30%"
                                |> SolutionRule.componentDiluents withGlucose
                                |> Expect.hasLength "found" 1
                            }

                            test "another diluent is not" {
                                withDiluent "gluc 20%"
                                |> SolutionRule.componentDiluents withGlucose
                                |> Expect.isEmpty "not found"
                            }

                            test "gives one warning that names the diluent" {
                                [| withDiluent "gluc 30%" |]
                                |> SolutionRule.diluentsThatAreComponents ivRouteMapping [| withGlucose |]
                                |> List.map warningText
                                |> single
                                |> Expect.stringEnds "names the diluent" ": gluc 30%"
                            }

                            test "names the generic of the dose rule" {
                                [| withDiluent "gluc 30%" |]
                                |> SolutionRule.diluentsThatAreComponents ivRouteMapping [| withGlucose |]
                                |> List.choose (
                                    function
                                    | Warning c -> c.Subject |> List.tryLast
                                    | _ -> None
                                )
                                |> Expect.equal "the generic last" [ withGlucose.Generic |> Generic.toString ]
                            }

                            test "gives no warning for rules that cannot meet the same patient" {
                                let solRule = withDiluent "gluc 30%" |> withWeight (weights 10000N 16000N)

                                let dr =
                                    { withGlucose with
                                        PatientCategory =
                                            { withGlucose.PatientCategory with Weight = weights 7000N 10000N }
                                    }

                                [| solRule |]
                                |> SolutionRule.diluentsThatAreComponents ivRouteMapping [| dr |]
                                |> Expect.isEmpty "no patient meets both"
                            }

                            test "the rule checks at load report the pair" {
                                ruleCheckWarnings [| withGlucose |] [| withDiluent "gluc 30%" |] [||]
                                |> List.exists (String.contains "also a component of a dose rule")
                                |> Expect.isTrue "reported"
                            }
                        ]

                    testList
                        "a diluent not marked IsDiluent"
                        [
                            let formulary isDiluent =
                                [|
                                    FormularyProductTests.parseOne
                                        [
                                            "GPKODE", "gluc 10%"
                                            "Type", "parenteral"
                                            "Generic", "gluc 10%"
                                            "Form", "INFUSIEVLOEISTOF"
                                            "Routes", "INTRAVENEUS"
                                            "IsDiluent", (if isDiluent then "x" else "")
                                        ]
                                |]

                            test "is reported with the diluent and the generic" {
                                [| solutionRow "NICU mix" [ "gluc 10%" ] |]
                                |> SolutionRule.unmarkedDiluents (formulary false)
                                |> List.map warningText
                                |> single
                                |> Expect.equal
                                    "the warning"
                                    "Diluents not marked IsDiluent in the Formulary: gluc 10%: named by NICU mix"
                            }

                            test "gives one warning for the spellings of one diluent" {
                                [|
                                    solutionRow "NICU mix" [ "gluc 10%" ]
                                    solutionRow "Primene" [ "Gluc 10%" ]
                                |]
                                |> SolutionRule.unmarkedDiluents (formulary false)
                                |> List.map warningText
                                |> single
                                |> Expect.stringContains "both generics" "named by NICU mix, Primene"
                            }

                            test "gives one warning per diluent, listing every generic that names it" {
                                [|
                                    solutionRow "NICU mix" [ "gluc 10%" ]
                                    solutionRow "Primene" [ "gluc 10%" ]
                                |]
                                |> SolutionRule.unmarkedDiluents (formulary false)
                                |> List.map warningText
                                |> single
                                |> Expect.stringContains "both generics" "named by NICU mix, Primene"
                            }

                            test "a marked diluent is not reported" {
                                [| solutionRow "NICU mix" [ "gluc 10%" ] |]
                                |> SolutionRule.unmarkedDiluents (formulary true)
                                |> Expect.isEmpty "none"
                            }

                            test "a G-Standaard row of the same name does not count" {
                                let gStandaard =
                                    FormularyProductTests.parseOne [ "GPKODE", "61913"; "Generic", "gluc 10%" ]

                                [| solutionRow "NICU mix" [ "gluc 10%" ] |]
                                |> SolutionRule.unmarkedDiluents (Array.append (formulary true) [| gStandaard |])
                                |> Expect.isEmpty "none"
                            }

                            test "a diluent without a parenteral product is not reported here" {
                                [| solutionRow "NICU mix" [ "gluc 11%" ] |]
                                |> SolutionRule.unmarkedDiluents (formulary false)
                                |> Expect.isEmpty "missingDiluents reports it"
                            }

                            test "rows of one rule give one warning" {
                                [|
                                    solutionRow "NICU mix" [ "gluc 10%" ]
                                    solutionRow "NICU mix" [ "gluc 10%" ]
                                |]
                                |> SolutionRule.unmarkedDiluents (formulary false)
                                |> Expect.hasLength "one" 1
                            }
                        ]

                    testList
                        "the additive lookup"
                        [
                            let formulary isAdditive =
                                [|
                                    FormularyProductTests.parseOne
                                        [
                                            "GPKODE", "NaCl 3%"
                                            "Type", "parenteral"
                                            "Generic", "NaCl 3%"
                                            "Form", "INFUSIEVLOEISTOF"
                                            "Routes", "INTRAVENEUS"
                                            "IsAdditive", (if isAdditive then "x" else "")
                                        ]
                                |]

                            // the entry of the default registry, run on a hand-built Formulary
                            let lookup formulary =
                                let defaults = Resources.defaultRegistry FormLogging.noOp (Workbook.Source.UrlId "")

                                let reg =
                                    Map
                                        [
                                            Keys.isAdditive.Name, defaults[Keys.isAdditive.Name]
                                            Keys.formularyProducts.Name, ofResult (fun () -> Ok formulary)
                                        ]

                                (LoadEngine reg).Resolve Keys.isAdditive

                            test "tells by GPK that a product marked IsAdditive is an additive" {
                                "NaCl 3%" |> lookup (formulary true) |> Expect.isTrue "an additive"
                            }

                            test "a product not marked IsAdditive is not an additive" {
                                "NaCl 3%" |> lookup (formulary false) |> Expect.isFalse "not an additive"
                            }

                            test "a GPK not in the Formulary is not an additive" {
                                "KCl 7,4%" |> lookup (formulary true) |> Expect.isFalse "not an additive"
                            }

                            test "a provider whose load failed answers no additives" {
                                let provider: IResourceProvider =
                                    CachedResourceProvider(
                                        Informedica.Logging.Lib.Logging.noOp,
                                        (fun () ->
                                            Error
                                                [
                                                    ErrorMsg(
                                                        MessageContent.create MessageKind.LoadFailed [] "no sheet",
                                                        None
                                                    )
                                                ]
                                        ),
                                        None
                                    )

                                "NaCl 3%" |> provider.Get Keys.isAdditive |> Expect.isFalse "no additives"
                            }
                        ]

                    testList
                        "open dose counts"
                        [
                            let volume n = n |> ValueUnit.singleWithUnit mL |> Limit.inclusive |> Some

                            let warns sr = [| sr |] |> SolutionRule.openDoseCounts |> List.length

                            test "a maximum dose fraction alone gives a warning that names the rule" {
                                [| unboundedRule |]
                                |> SolutionRule.openDoseCounts
                                |> List.map warningText
                                |> Expect.equal
                                    "one warning"
                                    [
                                        "Solution rules with a maximum dose fraction without a minimum and no maximum volume: "
                                        + "vancomycine, INTRAVENEUS"
                                    ]
                            }

                            test "a maximum volume bounds the preparation" {
                                { unboundedRule with
                                    SolutionLimit =
                                        { unboundedRule.SolutionLimit with Volume = bounds None (volume 50N) }
                                }
                                |> warns
                                |> Expect.equal "no warning" 0
                            }

                            test "a minimum volume alone does not bound the preparation" {
                                { unboundedRule with
                                    SolutionLimit =
                                        { unboundedRule.SolutionLimit with Volume = bounds (volume 10N) None }
                                }
                                |> warns
                                |> Expect.equal "a warning" 1
                            }

                            test "a list of volumes bounds the preparation" {
                                { unboundedRule with
                                    SolutionLimit =
                                        { unboundedRule.SolutionLimit with
                                            Volumes = [| 10N; 20N |] |> ValueUnit.withUnit mL |> Some
                                        }
                                }
                                |> warns
                                |> Expect.equal "no warning" 0
                            }

                            test "a maximum volume per kg bounds the preparation" {
                                let mLPerKg = mL |> ValueUnit.per Units.Weight.kiloGram

                                { unboundedRule with
                                    SolutionLimit =
                                        { unboundedRule.SolutionLimit with
                                            VolumeAdjust =
                                                bounds
                                                    None
                                                    (10N |> ValueUnit.singleWithUnit mLPerKg |> Limit.inclusive |> Some)
                                        }
                                }
                                |> warns
                                |> Expect.equal "no warning" 0
                            }

                            test "a minimum and a maximum dose fraction bound the dose count" {
                                bounds (times (1N / 2N)) (times 1N)
                                |> doseFractionRule
                                |> warns
                                |> Expect.equal "no warning" 0
                            }

                            test "a minimum dose fraction alone bounds the dose count" {
                                bounds (times (1N / 2N)) None
                                |> doseFractionRule
                                |> warns
                                |> Expect.equal "no warning" 0
                            }

                            test "both dose fractions empty give no warning" {
                                MinMax.empty |> doseFractionRule |> warns |> Expect.equal "no warning" 0
                            }

                            test "a minimum dose fraction of 0 counts as empty" {
                                bounds (times 0N) (times 1N)
                                |> doseFractionRule
                                |> warns
                                |> Expect.equal "a warning" 1
                            }

                            testList
                                "a dilution limit"
                                [
                                    let mgPerKg = mg |> ValueUnit.per Units.Weight.kiloGram
                                    let limit u n = n |> ValueUnit.singleWithUnit u |> Limit.inclusive |> Some
                                    let qtyMax = bounds None (limit mg 100N)
                                    let qtyAdjMax = bounds None (limit mgPerKg 10N)
                                    let cncMin = bounds (limit mgPerMl 1N) None

                                    let withLimit qty qtyAdj cnc =
                                        { unboundedRule with
                                            DilutionLimits =
                                                [|
                                                    { SolutionRule.DilutionLimit.create (
                                                          DilutionTarget.Substance "vancomycine"
                                                      ) with
                                                        Quantity = qty
                                                        QuantityAdjust = qtyAdj
                                                        Concentration = cnc
                                                    }
                                                |]
                                        }

                                    test "with a maximum quantity and a minimum concentration bounds the preparation" {
                                        withLimit qtyMax MinMax.empty cncMin |> warns |> Expect.equal "no warning" 0
                                    }

                                    test "with a maximum quantity per kg and a minimum concentration bounds it" {
                                        withLimit MinMax.empty qtyAdjMax cncMin |> warns |> Expect.equal "no warning" 0
                                    }

                                    test "with a maximum quantity and no minimum concentration does not bound it" {
                                        withLimit qtyMax MinMax.empty MinMax.empty
                                        |> warns
                                        |> Expect.equal "a warning" 1
                                    }

                                    test "with a minimum concentration and no maximum quantity does not bound it" {
                                        withLimit MinMax.empty MinMax.empty cncMin
                                        |> warns
                                        |> Expect.equal "a warning" 1
                                    }

                                    test "with a minimum concentration of 0 does not bound it" {
                                        withLimit qtyMax MinMax.empty (bounds (limit mgPerMl 0N) None)
                                        |> warns
                                        |> Expect.equal "a warning" 1
                                    }

                                    test "with a negative minimum concentration does not bound it" {
                                        withLimit qtyMax MinMax.empty (bounds (limit mgPerMl -1N) None)
                                        |> warns
                                        |> Expect.equal "a warning" 1
                                    }

                                    test "with a minimum quantity and a minimum concentration does not bound it" {
                                        withLimit (bounds (limit mg 100N) None) MinMax.empty cncMin
                                        |> warns
                                        |> Expect.equal "a warning" 1
                                    }
                                ]

                            test "two rules that differ only in the dose give one warning" {
                                [| unboundedRule; { unboundedRule with Dose = range mg 1N 2N } |]
                                |> SolutionRule.openDoseCounts
                                |> List.length
                                |> Expect.equal "one warning" 1
                            }

                            test "a maximum dose fraction of 0 counts as empty" {
                                bounds None (times 0N)
                                |> doseFractionRule
                                |> warns
                                |> Expect.equal "no warning" 0
                            }
                        ]

                    testList
                        "the rule checks registry entry"
                        [
                            // The entry of the default registry, run on hand-built dependencies.
                            let warnings (doseRules: DoseRule[]) (solutionRules: SolutionRule[]) rows =
                                let defaults = Resources.defaultRegistry FormLogging.noOp (Workbook.Source.UrlId "")

                                let reg =
                                    Map
                                        [
                                            Keys.ruleChecks.Name, defaults[Keys.ruleChecks.Name]
                                            Keys.parenteralMeds.Name,
                                            ofResult (fun () -> Ok [| parenteral "NaCl 0,9%" |])
                                            Keys.solutionRuleData.Name, ofResult (fun () -> Ok rows)
                                            Keys.genPresProducts.Name,
                                            ofResult (fun () ->
                                                Ok(Array.empty<Informedica.ZIndex.Lib.Types.GenPresProduct>)
                                            )
                                            Keys.formularyProducts.Name,
                                            ofResult (fun () -> Ok(Array.empty<FormularyProduct>))
                                            Keys.doseRules.Name, ofResult (fun () -> Ok doseRules)
                                            Keys.solutionRules.Name, ofResult (fun () -> Ok solutionRules)
                                            Keys.routeMappings.Name, ofResult (fun () -> Ok(Array.empty<RouteMapping>))
                                        ]

                                let eng = LoadEngine reg
                                eng.Resolve Keys.ruleChecks
                                eng.Warnings |> List.map warningText

                            test "gives a warning for a rule without diluents and for an inverted dose rule range" {
                                let ws =
                                    [| solutionRow "granisetron" [ "NaCl 0,45%" ] |]
                                    |> warnings
                                        [|
                                            doseRule
                                                "paracetamol/coffeine"
                                                [| substanceLimit "paracetamol" (range mg 500N 100N) |]
                                        |]
                                        [||]

                                ws |> List.length |> Expect.equal "two warnings" 2
                                ws
                                |> List.exists (String.contains "no parenteral product")
                                |> Expect.isTrue "diluents"
                                ws
                                |> List.exists (String.contains "paracetamol quantity")
                                |> Expect.isTrue "dose rule"
                            }

                            test "gives a warning for a dose count without a maximum" {
                                Array.empty<SolutionRuleData>
                                |> warnings [||] [| unboundedRule |]
                                |> List.exists (String.contains "maximum dose fraction")
                                |> Expect.isTrue "reported"
                            }

                            test "gives a warning for a diluent row without a diluent" {
                                [|
                                    { solutionRow "granisetron" [] with
                                        Component = "diluent"
                                        Substance = ""
                                    }
                                |]
                                |> warnings [||] [||]
                                |> List.exists (String.contains "a diluent row but no diluent")
                                |> Expect.isTrue "reported"
                            }

                            test "gives no warning for sound rules" {
                                [| solutionRow "granisetron" [ "NaCl 0,9%" ] |]
                                |> warnings [||] [||]
                                |> Expect.isEmpty "none"
                            }
                        ]
                ]


    module RuleSetTests =

        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources

        module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData
        module CoreDepartment = Informedica.GenCore.Lib.Patients.Department


        let row category label indication generic : RuleSetData =
            {
                RuleSetData.Category = category
                RuleSetData.Label = label
                RuleSetData.Indication = indication
                RuleSetData.Generic = generic
                RuleSetData.Location = None
                RuleSetData.Department = None
            }


        let sheet (rows: string list list) = rows |> List.map List.toArray |> List.toArray


        let doseRules =
            [|
                "Enterale voeding", "MM", "MM", "ORAAL"
                "Enterale voeding", "Nutrilon Pepti 1", "Nutrilon Pepti 1", "ORAAL"
                "Neonatale Parenterale Voeding", "Primene", "Primene", "INTRAVENEUS"
                "Neonatale Parenterale Voeding", "Primene", "CaCl2 10%", "INTRAVENEUS"
                "Pijn", "paracetamol", "paracetamol", "ORAAL"
            |]
            |> Array.map (fun (i, g, c, r) ->
                {
                    RuleSet.DoseRuleNames.Indication = i
                    RuleSet.DoseRuleNames.Generic = g
                    // a dose rule without a form or a brand offers the generic by its name
                    RuleSet.DoseRuleNames.Label = g
                    RuleSet.DoseRuleNames.Component = c
                    RuleSet.DoseRuleNames.Route = r
                    RuleSet.DoseRuleNames.Form = ""
                    RuleSet.DoseRuleNames.Brand = ""
                    RuleSet.DoseRuleNames.GPKs = [||]
                    RuleSet.DoseRuleNames.HPKs = [||]
                    RuleSet.DoseRuleNames.DoseType = NoDoseType
                }
            )


        /// A dose rule under "Enterale voeding", its label as the dose rules build it from the form
        /// and the brand.
        let namesOf generic form brand : RuleSet.DoseRuleNames =
            {
                Indication = "Enterale voeding"
                Generic = generic
                Label = GenericLabel.toLabel generic form brand |> GenericLabel.toString
                Component = generic
                Route = "ORAAL"
                Form = form
                Brand = ""
                GPKs = [||]
                HPKs = [||]
                DoseType = NoDoseType
            }


        let restricted =
            [|
                namesOf "MM" "" ""
                namesOf "Nutrini" "" "Nutricia"
                namesOf "Infatrini" "poeder" ""
            |]


        /// Finds a product for a dose rule when its route is the route and its component one of the components.
        let hasProductOn route components (d: RuleSet.DoseRuleNames) =
            d.Route = route && components |> List.contains d.Component


        /// Finds a product for the oral feedings and paracetamol and for intravenous Primene.
        let hasDemoProduct d =
            hasProductOn "ORAAL" [ "MM"; "Nutrilon Pepti 1"; "paracetamol" ] d
            || hasProductOn "INTRAVENEUS" [ "Primene" ] d


        /// A continuous flush dose rule: the generic arterielijn heparine with the component heparine on the route.
        let flush route : RuleSet.DoseRuleNames =
            {
                Indication = "Arterielijn"
                Generic = "arterielijn heparine"
                Label = "arterielijn heparine"
                Component = "heparine"
                Route = route
                Form = ""
                Brand = ""
                GPKs = [||]
                HPKs = [||]
                DoseType = NoDoseType
            }


        let flushRow = row "ContinuousFlush" "Spoelen" "Arterielijn" ""


        /// The rule set check on dose rule data, with the products and the route mapping of the demo.
        let checkDemo data rows =
            rows
            |> RuleSet.checkData DoseRuleRoundtripTests.rm.Value data DoseRuleRoundtripTests.prods.Value


        let tests =
            testList
                "Rule sets"
                [
                    test "a row maps by column name, whatever the order of the columns" {
                        sheet
                            [
                                [ "Dep"; "Generic"; "Indication"; "Loc"; "Label"; "Category" ]
                                [ ""; "MM"; "Enterale voeding"; ""; "Enterale Voeding"; "EnteralFeeding" ]
                            ]
                        |> Mapping.parseSheet Mapping.ruleSetRow
                        |> Expect.equal
                            "the row"
                            (Ok [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM" |])
                    }

                    test "the cells are trimmed and an empty generic stays empty" {
                        sheet
                            [
                                [ "Category"; "Label"; "Indication"; "Generic"; "Loc"; "Dep" ]
                                [
                                    " TPN "
                                    "Totale Parenterale Voeding"
                                    " Neonatale Parenterale Voeding "
                                    ""
                                    ""
                                    ""
                                ]
                            ]
                        |> Mapping.parseSheet Mapping.ruleSetRow
                        |> Expect.equal
                            "trimmed"
                            (Ok [| row "TPN" "Totale Parenterale Voeding" "Neonatale Parenterale Voeding" "" |])
                    }

                    test "a Loc or Dep is trimmed, and an empty Loc or Dep is no location or department" {
                        sheet
                            [
                                [ "Category"; "Label"; "Indication"; "Generic"; "Loc"; "Dep" ]
                                [ "EmergencyList"; "Noodlijst"; "Intubatie"; ""; " UMCU "; "" ]
                            ]
                        |> Mapping.parseSheet Mapping.ruleSetRow
                        |> Expect.equal
                            "UMCU, every department"
                            (Ok
                                [|
                                    { row "EmergencyList" "Noodlijst" "Intubatie" "" with
                                        RuleSetData.Location = Some "UMCU"
                                    }
                                |])
                    }

                    test "a row without a location applies to every patient, a row with a location only there" {
                        let set =
                            {
                                Kind = RuleSetKind.EmergencyList
                                Label = "Noodlijst"
                                Rows =
                                    [|
                                        row "EmergencyList" "Noodlijst" "Intubatie" "fentanyl"
                                        { row "EmergencyList" "Noodlijst" "Intubatie" "propofol" with
                                            RuleSetData.Location = Some "UMCU"
                                        }
                                    |]
                            }

                        [ None; Some "UMCU"; Some "AMC" ]
                        |> List.map (fun loc ->
                            set
                            |> RuleSet.forPatient { CorePatientData.unknown with Location = loc }
                            |> _.Rows
                            |> Array.length
                        )
                        |> Expect.equal "1 without a location, 2 at UMCU, 1 at AMC" [ 1; 2; 1 ]
                    }

                    test "a row with a department applies only to a patient of that department" {
                        let set =
                            {
                                Kind = RuleSetKind.Nutrition NutritionCategory.EnteralFeeding
                                Label = "Enterale Voeding"
                                Rows =
                                    [|
                                        row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM"
                                        { row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "Nutrini" with
                                            RuleSetData.Department = Some "ICK"
                                        }
                                    |]
                            }

                        [ None; Some "ICK"; Some "NEO" ]
                        |> List.map (fun dep ->
                            let pat =
                                { CorePatientData.unknown with
                                    Department =
                                        dep
                                        |> Option.map CoreDepartment.otherDepartment
                                        |> Option.defaultValue CoreDepartment.unknown
                                }

                            set |> RuleSet.forPatient pat |> _.Rows |> Array.length
                        )
                        |> Expect.equal "1 without a department, 2 at ICK, 1 at NEO" [ 1; 2; 1 ]
                    }

                    test "an empty list of a rule set allows any name, a list compares without case" {
                        [
                            RuleSet.allows [||] "x"
                            RuleSet.allows [| "Nutrini" |] "NUTRINI"
                            RuleSet.allows [| "Nutrini" |] "Infatrini"
                        ]
                        |> Expect.equal "allowed, allowed, not" [ true; true; false ]
                    }

                    test "every rule set kind is read back from its category name" {
                        let nutritionCases =
                            Microsoft.FSharp.Reflection.FSharpType.GetUnionCases typeof<NutritionCategory>
                            |> Array.length

                        RuleSet.categories
                        |> Array.length
                        |> Expect.equal "every nutrition category is listed" nutritionCases

                        RuleSet.kinds
                        |> Array.map (RuleSet.kindName >> RuleSet.kindOfName)
                        |> Expect.equal "every kind round-trips" (RuleSet.kinds |> Array.map Some)
                    }

                    test "the flush category names map to the flush rule set kinds" {
                        [ "ContinuousFlush"; "DiscontinuousFlush" ]
                        |> List.map RuleSet.kindOfName
                        |> Expect.equal
                            "the flush kinds"
                            [
                                Some(RuleSetKind.Nutrition NutritionCategory.ContinuousFlush)
                                Some(RuleSetKind.Nutrition NutritionCategory.DiscontinuousFlush)
                            ]
                    }

                    test "a name that is not a rule set category maps to no rule set kind" {
                        [ "Enteral"; "tpn"; "" ]
                        |> List.map RuleSet.kindOfName
                        |> Expect.equal "none" [ None; None; None ]
                    }

                    test "the rules of a category are one rule set with its rules in their order" {
                        let intubation =
                            { row "EmergencyList" "Noodlijst" "Intubatie" "propofol" with
                                RuleSetData.Location = Some "UMCU"
                            }

                        let lipid = row "Lipid" "Vetten" "Parenterale vetten" ""
                        let icp = row "EmergencyList" "Noodlijst" "Verhoogde ICP" "NaCl 3%"

                        [| intubation; lipid; icp |]
                        |> RuleSet.ofData
                        |> Expect.equal
                            "two sets"
                            [|
                                {
                                    Kind = RuleSetKind.EmergencyList
                                    Label = "Noodlijst"
                                    Rows = [| intubation; icp |]
                                }
                                {
                                    Kind = RuleSetKind.Nutrition NutritionCategory.Lipid
                                    Label = "Vetten"
                                    Rows = [| lipid |]
                                }
                            |]
                    }

                    test "the rules of a category that is not a rule set category are left out" {
                        [|
                            row "Enteral" "x" "Enterale voeding" "MM"
                            row "Enteral" "x" "Enterale voeding" "Infatrini"
                            row "TPN" "Totale Parenterale Voeding" "Neonatale Parenterale Voeding" "Primene"
                        |]
                        |> RuleSet.ofData
                        |> Array.map _.Kind
                        |> Expect.equal "only the TPN set" [| RuleSetKind.Nutrition NutritionCategory.TPN |]
                    }

                    test "each category that is not a rule set category, once, in its order" {
                        [|
                            row "Enteral" "x" "Enterale voeding" ""
                            row "TPN" "Totale Parenterale Voeding" "Totale Parenterale Voeding" ""
                            row "Supplement" "x" "Enterale toevoeging" ""
                            row "Enteral" "x" "Enterale voeding" ""
                        |]
                        |> RuleSet.unknownCategories
                        |> Expect.equal "two names" [| "Enteral"; "Supplement" |]
                    }

                    test "rules of rule set categories give no category that is not a rule set category" {
                        [|
                            row "Lipid" "Vetten" "Parenterale vetten" ""
                            row "EmergencyList" "Noodlijst" "Intubatie" ""
                        |]
                        |> RuleSet.unknownCategories
                        |> Expect.isEmpty "none"
                    }

                    test "a rule set without rules is not found with rules" {
                        let feeding = [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM" |]

                        [ feeding; [||] ]
                        |> List.map (fun rows ->
                            [|
                                {
                                    Kind = RuleSetKind.Nutrition NutritionCategory.EnteralFeeding
                                    Label = "Enterale Voeding"
                                    Rows = rows
                                }
                            |]
                            |> RuleSet.tryFindWithRows NutritionCategory.EnteralFeeding
                            |> Option.isSome
                        )
                        |> Expect.equal "found with a rule, not found without" [ true; false ]
                    }

                    test "the nutrition category of an indication and a generic the rule set names" {
                        let sets =
                            [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM" |]
                            |> RuleSet.ofData

                        [
                            RuleSet.nutritionCategoryOf sets (Some "enterale VOEDING") (Some "mm")
                            RuleSet.nutritionCategoryOf sets (Some "Enterale voeding") (Some "Infatrini")
                            RuleSet.nutritionCategoryOf sets None (Some "MM")
                            RuleSet.nutritionCategoryOf sets (Some "Enterale voeding") None
                        ]
                        |> Expect.equal
                            "the feeding without regard to case, none for another generic or a missing name"
                            [ Some NutritionCategory.EnteralFeeding; None; None; None ]
                    }

                    test "the flush categories of an indication and a generic the flush rule sets name" {
                        let sets =
                            [|
                                row "ContinuousFlush" "Continue Flush" "Spoelen arteriele lijn" "heparine"
                                row "DiscontinuousFlush" "Discontinue Flush" "Spoelen perifere lijn" "NaCl 0,9%"
                            |]
                            |> RuleSet.ofData

                        [
                            RuleSet.nutritionCategoryOf sets (Some "Spoelen arteriele lijn") (Some "heparine")
                            RuleSet.nutritionCategoryOf sets (Some "Spoelen perifere lijn") (Some "NaCl 0,9%")
                        ]
                        |> Expect.equal
                            "the continuous and the discontinuous flush"
                            [
                                Some NutritionCategory.ContinuousFlush
                                Some NutritionCategory.DiscontinuousFlush
                            ]
                    }

                    test "a sheet without its columns is refused" {
                        sheet [ [ "Category"; "Label" ]; [ "TPN"; "TPN" ] ]
                        |> Mapping.parseSheet Mapping.ruleSetRow
                        |> Result.isError
                        |> Expect.isTrue "no Indication column"
                    }

                    test "rows that match the dose rules give no warning" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM" |]
                        |> RuleSet.check hasDemoProduct doseRules
                        |> Expect.isEmpty "nothing to warn"
                    }

                    test "an indication no dose rule has is a warning" {
                        [| row "ElectrolyteGlucose" "Elektrolyten/Glucose" "Parenterale suppletie" "" |]
                        |> RuleSet.check hasDemoProduct doseRules
                        |> Expect.equal
                            "the indication"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetUnknownIndication
                                        [ "ElectrolyteGlucose"; "Parenterale suppletie" ]
                                        ""
                                )
                            ]
                    }

                    test "a generic no dose rule has under its indication is a warning" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "Moedermelk" |]
                        |> RuleSet.check hasDemoProduct doseRules
                        |> Expect.equal
                            "the generic"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetUnknownGeneric
                                        [ "EnteralFeeding"; "Enterale voeding"; "Moedermelk" ]
                                        ""
                                )
                            ]
                    }

                    test "a component under the indication without a product on its route is a warning" {
                        [| row "TPN" "Totale Parenterale Voeding" "Neonatale Parenterale Voeding" "" |]
                        |> RuleSet.check hasDemoProduct doseRules
                        |> Expect.equal
                            "the component"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "TPN"; "Neonatale Parenterale Voeding"; "CaCl2 10%" ]
                                        "no product for the route INTRAVENEUS"
                                )
                            ]
                    }

                    test "a category with more than one label is a warning" {
                        [|
                            row "TPN" "Totale Parenterale Voeding" "Neonatale Parenterale Voeding" "Primene"
                            row "TPN" "TPN" "Neonatale Parenterale Voeding" "Primene"
                        |]
                        |> RuleSet.check (hasProductOn "INTRAVENEUS" [ "Primene"; "CaCl2 10%" ]) doseRules
                        |> Expect.equal
                            "the labels"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetMultipleLabels
                                        [ "TPN" ]
                                        "Totale Parenterale Voeding, TPN"
                                )
                            ]
                    }

                    test "a dose rule under another indication is not checked" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "" |]
                        |> RuleSet.check (hasProductOn "ORAAL" [ "MM"; "Nutrilon Pepti 1" ]) doseRules
                        |> Expect.isEmpty "paracetamol and Primene are not looked at"
                    }

                    test "a row without a generic becomes a row per generic under its indication" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "" |]
                        |> RuleSet.expand doseRules
                        |> Array.map _.Generic
                        |> Expect.equal "the generics, once each" [| "MM"; "Nutrilon Pepti 1" |]
                    }

                    test "a row without a generic is filled in with the generics as the dose rules offer them" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "" |]
                        |> RuleSet.expand restricted
                        |> Array.map _.Generic
                        |> Expect.equal "the labels" [| "MM"; "Nutrini (Nutricia)"; "Infatrini (poeder)" |]
                    }

                    test "a generic in the sheet written as its label gives no warning" {
                        [|
                            row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "Nutrini (Nutricia)"
                        |]
                        |> RuleSet.check (hasProductOn "ORAAL" [ "MM"; "Nutrini"; "Infatrini" ]) restricted
                        |> Expect.isEmpty "known"
                    }

                    test "a generic in the sheet written by its name where a dose rule has a label warns with the label" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "Nutrini" |]
                        |> RuleSet.check (hasProductOn "ORAAL" [ "MM"; "Nutrini"; "Infatrini" ]) restricted
                        |> Expect.equal
                            "the label to write"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetOtherLabel
                                        [ "EnteralFeeding"; "Enterale voeding"; "Nutrini" ]
                                        "Nutrini (Nutricia)"
                                )
                            ]
                    }

                    test "the products are looked up by the component, not the label" {
                        [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "" |]
                        |> RuleSet.check (hasProductOn "ORAAL" [ "MM"; "Infatrini" ]) restricted
                        |> Expect.equal
                            "only Nutrini"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "EnteralFeeding"; "Enterale voeding"; "Nutrini" ]
                                        "no product for the route ORAAL"
                                )
                            ]
                    }

                    test "a dose rule is checked through its component, not its generic name" {
                        [| flushRow |]
                        |> RuleSet.check (hasProductOn "INTRA-ARTERIEEL" [ "heparine" ]) [| flush "INTRA-ARTERIEEL" |]
                        |> Expect.isEmpty "nothing to warn"
                    }

                    test "a component without a product on the route of its dose rule names the component and the route" {
                        [| flushRow |]
                        |> RuleSet.check (hasProductOn "INTRAVENEUS" [ "heparine" ]) [| flush "INTRA-ARTERIEEL" |]
                        |> Expect.equal
                            "the component and the route"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "ContinuousFlush"; "Arterielijn"; "heparine" ]
                                        "no product for the route INTRA-ARTERIEEL"
                                )
                            ]
                    }

                    test "a dose rule with a form names the form in the warning" {
                        [| flushRow |]
                        |> RuleSet.check
                            (fun _ -> false)
                            [| { flush "INTRA-ARTERIEEL" with Form = "injectievloeistof" } |]
                        |> Expect.equal
                            "the route and the form"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "ContinuousFlush"; "Arterielijn"; "heparine" ]
                                        "no product for the route INTRA-ARTERIEEL in the form injectievloeistof"
                                )
                            ]
                    }

                    test
                        "with the products, a component with a product on its route gives no warning, whatever the case" {
                        let data = { DoseRuleProductTests.mkRow "PARACETAMOL" "" None with Indication = "Pijn" }

                        [| row "Pain" "Pijn" "Pijn" "" |]
                        |> checkDemo [| data |]
                        |> List.filter (
                            function
                            | Warning m -> m.Kind = MessageKind.RuleSetNoProduct
                            | _ -> false
                        )
                        |> Expect.isEmpty "a product on the route"
                    }

                    test "with the products, a component without a product on the route of its dose rule is a warning" {
                        let data =
                            { DoseRuleProductTests.mkRow "paracetamol" "" None with
                                Indication = "Pijn"
                                Route = "INTRA-ARTERIEEL"
                            }

                        [| row "Pain" "Pijn" "Pijn" "" |]
                        |> checkDemo [| data |]
                        |> Expect.equal
                            "the component and the route"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "Pain"; "Pijn"; "paracetamol" ]
                                        "no product for the route INTRA-ARTERIEEL"
                                )
                            ]
                    }

                    test
                        "with the products, a product whose name differs from the component only by a slash or a plus is no product" {
                        let data = { DoseRuleProductTests.mkRow "paracetamol/codeine" "" None with Indication = "Pijn" }

                        let products =
                            DoseRuleRoundtripTests.prods.Value
                            |> Array.filter (_.Generic >> String.equalsCapInsens "paracetamol")
                            |> Array.map (fun p -> { p with Generic = "paracetamol+codeine" })

                        [| row "Pain" "Pijn" "Pijn" "" |]
                        |> RuleSet.checkData DoseRuleRoundtripTests.rm.Value [| data |] products
                        |> Expect.equal
                            "the component and the route"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "Pain"; "Pijn"; "paracetamol/codeine" ]
                                        "no product for the route ORAAL"
                                )
                            ]
                    }

                    test "with the products, a component without a product of the brand of its dose rule is a warning" {
                        let data =
                            let r = DoseRuleProductTests.mkRow "paracetamol" "" None

                            { r with
                                Indication = "Pijn"
                                Generic = { r.Generic with Brand = "Onbekend" }
                            }

                        [| row "Pain" "Pijn" "Pijn" "" |]
                        |> checkDemo [| data |]
                        |> Expect.equal
                            "the component, the route and the brand"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "Pain"; "Pijn"; "paracetamol" ]
                                        "no product for the route ORAAL of the brand Onbekend"
                                )
                            ]
                    }

                    test "a dose rule with GPKs names the GPKs in the warning" {
                        [| flushRow |]
                        |> RuleSet.check (fun _ -> false) [| { flush "INTRA-ARTERIEEL" with GPKs = [| "1"; "2" |] } |]
                        |> Expect.equal
                            "the route and the GPKs"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "ContinuousFlush"; "Arterielijn"; "heparine" ]
                                        "no product for the route INTRA-ARTERIEEL with the GPKs 1, 2"
                                )
                            ]
                    }

                    test "a dose rule with HPKs names the HPKs in the warning" {
                        [| flushRow |]
                        |> RuleSet.check (fun _ -> false) [| { flush "INTRA-ARTERIEEL" with HPKs = [| "3" |] } |]
                        |> Expect.equal
                            "the route and the HPKs"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetNoProduct
                                        [ "ContinuousFlush"; "Arterielijn"; "heparine" ]
                                        "no product for the route INTRA-ARTERIEEL with the HPKs 3"
                                )
                            ]
                    }

                    test
                        "on the demo, the check reports the components that the loader gives only a placeholder product" {
                        let data = DoseRuleRoundtripTests.data.Value

                        let reported =
                            data
                            |> Array.map _.Indication
                            |> Array.distinct
                            |> Array.map (fun i -> row "TPN" "TPN" i "")
                            |> checkDemo data
                            |> List.choose (
                                function
                                | Warning m when m.Kind = MessageKind.RuleSetNoProduct ->
                                    Some(m.Subject[1], m.Subject[2], m.Detail)
                                | _ -> None
                            )
                            |> Set.ofList

                        // a component limit whose products have no GPK has only the placeholder product
                        let placeholders =
                            DoseRuleLoader.fromData
                                DoseRuleRoundtripTests.rm.Value
                                [||]
                                DoseRuleRoundtripTests.prods.Value
                                [||]
                                data
                            |> fst
                            |> Array.collect (fun dr ->
                                dr.ComponentLimits
                                |> Array.filter (_.Products >> Array.forall (_.GPK >> String.isNullOrWhiteSpace))
                                |> Array.map (fun cl ->
                                    dr.Indication, cl.Name, $"no product for the route %s{dr.Route}"
                                )
                            )
                            |> Set.ofArray

                        reported
                        |> Set.isEmpty
                        |> Expect.isFalse "the demo has components without a product on the route"
                        reported |> Expect.equal "the same components" placeholders
                    }

                    test "the label of a dose rule is built from its brand or its form as the dose rules build it" {
                        let rowOf name brand form =
                            let r = DoseRuleProductTests.mkRow name name None

                            { r with
                                Indication = "Enterale voeding"
                                Generic =
                                    { r.Generic with
                                        Brand = brand
                                        Form = form
                                    }
                            }

                        [| rowOf "Nutrini" "Nutricia" ""; rowOf "Infatrini" "" "poeder" |]
                        |> RuleSet.DoseRuleNames.ofData
                        |> Array.map _.Label
                        |> Expect.equal "with the brand and the form" [| "Nutrini (Nutricia)"; "Infatrini (poeder)" |]
                    }

                    test "a row with a generic stays as it is" {
                        let rows = [| row "EnteralFeeding" "Enterale Voeding" "Enterale voeding" "MM" |]
                        rows |> RuleSet.expand doseRules |> Expect.equal "unchanged" rows
                    }

                    test "a row whose indication no dose rule has stays as it is, so the check still warns" {
                        let rows = [| row "Lipid" "Vetten" "Parenterale vetten" "" |]
                        let expanded = rows |> RuleSet.expand doseRules

                        expanded |> Expect.equal "unchanged" rows

                        expanded
                        |> RuleSet.check hasDemoProduct doseRules
                        |> Expect.equal
                            "the warning"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetUnknownIndication
                                        [ "Lipid"; "Parenterale vetten" ]
                                        ""
                                )
                            ]
                    }

                    test "the rule set rows, their expansion and their check are registered resources" {
                        let registry = defaultRegistry FormLogging.noOp (Workbook.Source.UrlId "")
                        registry |> Map.containsKey Keys.ruleSetRows.Name |> Expect.isTrue "the rows"
                        registry
                        |> Map.containsKey Keys.ruleSetData.Name
                        |> Expect.isTrue "the rows expanded"
                        registry |> Map.containsKey Keys.ruleSetChecks.Name |> Expect.isTrue "the check"
                    }

                    test "the check of the registry gives the warnings over the rows" {
                        let rows = [| row "TPN" "Totale Parenterale Voeding" "Neonatale Parenterale Voeding" "" |]
                        let defaults = defaultRegistry FormLogging.noOp (Workbook.Source.UrlId "")

                        let eng =
                            Map
                                [
                                    Keys.doseRuleData.Name, ofResult (fun () -> Ok([||]: DoseRuleData[]))
                                    Keys.routeMappings.Name, ofResult (fun () -> Ok([||]: RouteMapping[]))
                                    Keys.products.Name, ofResult (fun () -> Ok([||]: ProductComponent[]))
                                    Keys.ruleSetRows.Name, ofResult (fun () -> Ok rows)
                                    Keys.ruleSetChecks.Name, defaults[Keys.ruleSetChecks.Name]
                                ]
                            |> LoadEngine

                        eng.Resolve Keys.ruleSetChecks

                        eng.Warnings
                        |> Expect.equal
                            "the indication"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.RuleSetUnknownIndication
                                        [ "TPN"; "Neonatale Parenterale Voeding" ]
                                        ""
                                )
                            ]
                    }
                ]


    module LinkRuleTests =

        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources


        let row: LinkRuleData =
            {
                LinkRuleData.Generic = "Fantomalt pdr"
                LinkRuleData.Route = ""
                LinkRuleData.Indication = "Enterale toevoeging"
                LinkRuleData.DoseType = "discontinuous"
                LinkRuleData.DoseText = ""
                LinkRuleData.MainGeneric = ""
                LinkRuleData.MainRoute = ""
                LinkRuleData.MainIndication = "Enterale voeding"
                LinkRuleData.MainDoseType = "discontinuous"
                LinkRuleData.MainDoseText = ""
                LinkRuleData.Required = "yes"
            }


        let ataluren: LinkRuleData =
            {
                LinkRuleData.Generic = "ataluren"
                LinkRuleData.Route = "ORAAL"
                LinkRuleData.Indication = "Duchenne"
                LinkRuleData.DoseType = "discontinuous"
                LinkRuleData.DoseText = "avond"
                LinkRuleData.MainGeneric = "ataluren"
                LinkRuleData.MainRoute = "ORAAL"
                LinkRuleData.MainIndication = "Duchenne"
                LinkRuleData.MainDoseType = "discontinuous"
                LinkRuleData.MainDoseText = "ochtend middag"
                LinkRuleData.Required = "yes"
            }


        let hydrocortison: LinkRuleData =
            {
                LinkRuleData.Generic = "hydrocortison"
                LinkRuleData.Route = "ORAAL"
                LinkRuleData.Indication = "Afbouwschema week 1"
                LinkRuleData.DoseType = "discontinuous"
                LinkRuleData.DoseText = ""
                LinkRuleData.MainGeneric = "hydrocortison"
                LinkRuleData.MainRoute = "ORAAL"
                LinkRuleData.MainIndication = "Afbouwschema week 1"
                LinkRuleData.MainDoseType = "discontinuous"
                LinkRuleData.MainDoseText = "week 1 7:00 uur"
                LinkRuleData.Required = "yes"
            }


        let blank: LinkRuleData =
            { row with
                Generic = ""
                Indication = ""
                DoseType = ""
                MainIndication = ""
                MainDoseType = ""
                Required = ""
            }


        let rules =
            [| row; ataluren |]
            |> LinkRule.ofRows
            |> Result.defaultWith (fun e -> failtest $"%A{e}")


        let routes: RouteMapping[] =
            [|
                {
                    Long = "ORAAL"
                    Short = "or"
                }
                {
                    Long = "RECTAAL"
                    Short = "rect"
                }
                {
                    Long = "INTRAVENEUS"
                    Short = "iv"
                }
            |]


        let keys ind label gen rte dt : RuleSet.DoseRuleNames =
            {
                Indication = ind
                Label = label
                Generic = gen
                Component = gen
                Route = rte
                Form = ""
                Brand = ""
                GPKs = [||]
                HPKs = [||]
                DoseType = dt
            }


        let doseRules =
            [|
                keys "Enterale voeding" "Nutrini (Nutricia)" "Nutrini" "ORAAL" (Discontinuous "")
                keys "Enterale toevoeging" "Fantomalt pdr" "Fantomalt pdr" "ORAAL" (Discontinuous "")
                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "ochtend middag")
                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "avond")
                keys "Afbouwschema week 1" "hydrocortison" "hydrocortison" "ORAAL" (Discontinuous "week 1 7:00 uur")
                keys "Afbouwschema week 1" "hydrocortison" "hydrocortison" "ORAAL" (Discontinuous "week 1 13:00 uur")
                keys "Afbouwschema week 1" "hydrocortison" "hydrocortison" "ORAAL" (Discontinuous "week 1 18:00 uur")
            |]


        let tests =
            testList
                "LinkRule"
                [
                    test "a row reads into its two sides and its requirement" {
                        row
                        |> LinkRule.ofData
                        |> Expect.equal
                            "the rule"
                            (Ok
                                {
                                    LinkRule.Linked =
                                        {
                                            LinkSide.Generic = "Fantomalt pdr"
                                            LinkSide.Route = ""
                                            LinkSide.Indication = "Enterale toevoeging"
                                            LinkSide.DoseType = Discontinuous ""
                                        }
                                    LinkRule.Main =
                                        {
                                            LinkSide.Generic = ""
                                            LinkSide.Route = ""
                                            LinkSide.Indication = "Enterale voeding"
                                            LinkSide.DoseType = Discontinuous ""
                                        }
                                    LinkRule.Requirement = LinkRequirement.Required
                                })
                    }

                    test "the dose text goes with the dose type" {
                        ataluren
                        |> LinkRule.ofData
                        |> Result.map (fun r -> r.Linked.DoseType, r.Main.DoseType)
                        |> Expect.equal "both texts" (Ok(Discontinuous "avond", Discontinuous "ochtend middag"))
                    }

                    test "an empty dose type is refused, on either side" {
                        { row with DoseType = "" }
                        |> LinkRule.ofData
                        |> Expect.equal "linked" (Error [ "DoseType: the dose type is empty" ])

                        { row with MainDoseType = "" }
                        |> LinkRule.ofData
                        |> Expect.equal "main" (Error [ "MainDoseType: the dose type is empty" ])
                    }

                    test "an unknown dose type is refused with the warning of the parse" {
                        { row with DoseType = "daily" }
                        |> LinkRule.ofData
                        |> Expect.equal "unknown" (Error [ "DoseType: daily is not a valid dose type!" ])
                    }

                    for dt in [ "once"; "oncetimed" ] do
                        test $"a %s{dt} dose is refused, on either side" {
                            { row with
                                DoseType = dt
                                MainDoseType = dt
                            }
                            |> LinkRule.ofData
                            |> Expect.equal
                                "both sides"
                                (Error
                                    [
                                        "DoseType: a once dose is never linked"
                                        "MainDoseType: a once dose is never linked"
                                    ])
                        }

                    for dt in [ "timed"; "continuous"; "Discontinuous" ] do
                        test $"a %s{dt} dose is read" {
                            { row with
                                DoseType = dt
                                MainDoseType = dt
                            }
                            |> LinkRule.ofData
                            |> Expect.isOk "read"
                        }

                    for s, expected in
                        [
                            "yes", LinkRequirement.Required
                            "Yes", LinkRequirement.Required
                            "no", LinkRequirement.Optional
                            "", LinkRequirement.Optional
                        ] do
                        test $"Required %s{s} reads as %A{expected}" {
                            { row with Required = s }
                            |> LinkRule.ofData
                            |> Result.map _.Requirement
                            |> Expect.equal "the requirement" (Ok expected)
                        }

                    test "any other Required is refused" {
                        { row with Required = "maybe" }
                        |> LinkRule.ofData
                        |> Expect.equal "refused" (Error [ "Required: maybe is not yes or no" ])
                    }

                    test "one refused row refuses the sheet, naming every refused row by its number" {
                        [|
                            row
                            { row with DoseType = "" }
                            blank
                            ataluren
                            { row with MainDoseType = "once" }
                        |]
                        |> LinkRule.ofRows
                        |> Expect.equal
                            "rows 3 and 6, the blank row counted"
                            (Error
                                [
                                    ErrorMsg(
                                        MessageContent.create
                                            MessageKind.InvalidLinkRule
                                            [ "row 3" ]
                                            "DoseType: the dose type is empty",
                                        None
                                    )
                                    ErrorMsg(
                                        MessageContent.create
                                            MessageKind.InvalidLinkRule
                                            [ "row 6" ]
                                            "MainDoseType: a once dose is never linked",
                                        None
                                    )
                                ])
                    }

                    test "a row without dose types is blank, whatever its other cells hold" {
                        [|
                            row
                            { blank with
                                Generic = "Fantomalt pdr"
                                Required = "yes"
                            }
                            ataluren
                        |]
                        |> LinkRule.ofRows
                        |> Result.map Array.length
                        |> Expect.equal "two rules" (Ok 2)
                    }

                    test "the blank rows are left out of the rules" {
                        [| row; blank; ataluren |]
                        |> LinkRule.ofRows
                        |> Result.map Array.length
                        |> Expect.equal "two rules" (Ok 2)
                    }

                    test "the sheet is read by column name with every cell trimmed" {
                        [|
                            [|
                                "Required"
                                "Generic"
                                "Route"
                                "Indication"
                                "DoseType"
                                "DoseText"
                                "MainGeneric"
                                "MainRoute"
                                "MainIndication"
                                "MainDoseType"
                                "MainDoseText"
                            |]
                            [|
                                "yes"
                                " Fantomalt pdr "
                                ""
                                "Enterale toevoeging"
                                "discontinuous"
                                ""
                                ""
                                ""
                                "Enterale voeding"
                                "discontinuous"
                                ""
                            |]
                        |]
                        |> Mapping.parseSheet Mapping.linkRuleRow
                        |> Expect.equal "the row" (Ok [| row |])
                    }

                    test "rules whose sides match dose rules give no warning" {
                        [| row; ataluren |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "a side that matches no dose rule is reported with its row" {
                        [| row; { row with MainIndication = "Parenterale voeding" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.equal
                            "the main side"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.LinkRuleNoMatch
                                        [ "row 3"; "main"; row.MainGeneric ]
                                        ""
                                )
                            ]
                    }

                    test "a generic written by its name where the dose rule offers a label is told the label" {
                        [| { row with MainGeneric = "Nutrini" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.equal
                            "the label"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.LinkRuleOtherLabel
                                        [ "row 2"; "main"; "Nutrini" ]
                                        "Nutrini (Nutricia)"
                                )
                            ]
                    }

                    test "a dose text the dose rules do not have is reported" {
                        [| { ataluren with DoseText = "nacht" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.equal
                            "the linked side"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.LinkRuleNoMatch
                                        [ "row 2"; "linked"; ataluren.Generic ]
                                        ""
                                )
                            ]
                    }

                    test "a refused row is left to the read" {
                        [| { row with DoseType = "" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warning"
                    }

                    test "a required linked side that matches more than one dose type is reported with its row" {
                        [| row; hydrocortison |]
                        |> LinkRule.check routes doseRules
                        |> Expect.equal
                            "the linked side"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.LinkRuleAmbiguous
                                        [ "row 3"; "hydrocortison"; "ORAAL"; "Afbouwschema week 1" ]
                                        "discontinuous week 1 7:00 uur, discontinuous week 1 13:00 uur, discontinuous week 1 18:00 uur"
                                )
                            ]
                    }

                    test "dose rules that differ in case or in the route name are one generic, indication and route" {
                        let doseRules =
                            [|
                                keys
                                    "Afbouwschema week 1"
                                    "hydrocortison"
                                    "hydrocortison"
                                    "ORAAL"
                                    (Discontinuous "week 1 7:00 uur")
                                keys
                                    "afbouwschema week 1"
                                    "Hydrocortison"
                                    "hydrocortison"
                                    "or"
                                    (Discontinuous "week 1 13:00 uur")
                            |]

                        [| hydrocortison |]
                        |> LinkRule.check routes doseRules
                        |> Expect.equal
                            "the linked side"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.LinkRuleAmbiguous
                                        [ "row 2"; "hydrocortison"; "ORAAL"; "Afbouwschema week 1" ]
                                        "discontinuous week 1 7:00 uur, discontinuous week 1 13:00 uur"
                                )
                            ]
                    }

                    test "an optional linked side that matches more than one dose type is not reported" {
                        [| { hydrocortison with Required = "no" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "a required linked side with a dose text that matches one dose type is not reported" {
                        [| { hydrocortison with DoseText = "week 1 13:00 uur" } |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "a main side that matches more than one dose type is not reported" {
                        [|
                            { hydrocortison with
                                DoseText = "week 1 13:00 uur"
                                MainDoseText = ""
                            }
                        |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "one dose type under each of two indications is not reported" {
                        let doseRules =
                            [|
                                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Continuous "avond")
                                keys "Becker" "ataluren" "ataluren" "ORAAL" (Continuous "nacht")
                                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "ochtend middag")
                            |]

                        [|
                            { ataluren with
                                Indication = ""
                                DoseType = "continuous"
                                DoseText = ""
                            }
                        |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "two dose rules with the same dose type are not reported" {
                        let doseRules =
                            [|
                                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "avond")
                                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "avond")
                                keys "Duchenne" "ataluren" "ataluren" "ORAAL" (Discontinuous "ochtend middag")
                            |]

                        [| ataluren |]
                        |> LinkRule.check routes doseRules
                        |> Expect.isEmpty "no warnings"
                    }

                    test "empty fields match any value, names without regard to case" {
                        LinkRule.matches
                            routes
                            rules[0].Main
                            "enterale VOEDING"
                            "anything"
                            "RECTAAL"
                            (Discontinuous "x")
                        |> Expect.isTrue "matches"
                    }

                    test "a side with a dose text matches that text only" {
                        LinkRule.matches
                            routes
                            rules[1].Main
                            "Duchenne"
                            "ataluren"
                            "oraal"
                            (Discontinuous "ochtend middag")
                        |> Expect.isTrue "the morning"

                        LinkRule.matches routes rules[1].Main "Duchenne" "ataluren" "oraal" (Discontinuous "avond")
                        |> Expect.isFalse "not the evening"
                    }

                    test "a route matches by its long and its short name" {
                        let side = { rules[1].Main with LinkSide.Route = "or" }

                        LinkRule.matches routes side "Duchenne" "ataluren" "ORAAL" (Discontinuous "ochtend middag")
                        |> Expect.isTrue "the short name"

                        LinkRule.matches routes side "Duchenne" "ataluren" "iv" (Discontinuous "ochtend middag")
                        |> Expect.isFalse "another route"
                    }

                    test "another dose type never matches" {
                        LinkRule.matches routes rules[0].Main "Enterale voeding" "Nutrini" "ORAAL" (Continuous "")
                        |> Expect.isFalse "continuous"
                    }

                    test "the link rule rows, the rules and their check are registered resources" {
                        let registry = defaultRegistry FormLogging.noOp (Workbook.Source.UrlId "")
                        registry |> Map.containsKey Keys.linkRuleRows.Name |> Expect.isTrue "the rows"
                        registry |> Map.containsKey Keys.linkRules.Name |> Expect.isTrue "the rules"
                        registry
                        |> Map.containsKey Keys.linkRuleChecks.Name
                        |> Expect.isTrue "the check"
                    }

                    test "a refused row fails the load of the link rules" {
                        let eng =
                            Map
                                [
                                    Keys.linkRuleRows.Name, ofResult (fun () -> Ok [| { row with DoseType = "" } |])
                                    Keys.linkRules.Name,
                                    (defaultRegistry FormLogging.noOp (Workbook.Source.UrlId ""))[Keys.linkRules.Name]
                                ]
                            |> LoadEngine

                        Expect.throws "the load fails" (fun () -> eng.Resolve Keys.linkRules |> ignore)
                    }

                    test "the link rules resolve from the rows" {
                        let eng =
                            Map
                                [
                                    Keys.linkRuleRows.Name, ofResult (fun () -> Ok [| row; blank; ataluren |])
                                    Keys.linkRules.Name,
                                    (defaultRegistry FormLogging.noOp (Workbook.Source.UrlId ""))[Keys.linkRules.Name]
                                ]
                            |> LoadEngine

                        eng.Resolve Keys.linkRules |> Expect.equal "the rules" rules
                    }
                ]


    /// A dose rule with components without a limit, which only a solution rule of the patient limits.
    module LimitingSolutionRuleTests =

        open RuleCheckTests


        let componentLimit name limit : ComponentLimit =
            {
                Name = name
                ProductIds = [||]
                Limit = limit
                Products = [| parenteral name |]
                SubstanceLimits = [||]
            }


        let doseLimit name max =
            { DoseLimit.limit with
                DoseLimitTarget = ComponentLimitTarget name
                DoseUnit = mL
                Quantity = range mL 0N max
            }


        /// The electrolyte and glucose mixture as the production sheet holds it: a timed rule with
        /// components without limits.
        let doseRule components =
            { ivDoseRule "electrolyt/glucose mengsel" (Solution "vloeistof") [||] with
                Indication = "Parenterale suppletie"
                PatientCategory = PatientCategory.empty
                DoseType = Timed ""
                ComponentLimits = components
            }


        let withoutLimits = doseRule [| componentLimit "NaCl 3%" None; componentLimit "KCl 7,4%" None |]


        let dilutionLimit name quantity quantityAdjust quantities =
            { SolutionRule.DilutionLimit.create (DilutionTarget.Component name) with
                Quantity = quantity
                QuantityAdjust = quantityAdjust
                Quantities = quantities
            }


        let solutionRule limits =
            { RuleCheckTests.solutionRule "electrolyt/glucose mengsel" MinMax.empty with
                SolutionLimit = { SolutionRule.SolutionLimit.empty with DoseFraction = fraction None (Some 1N) }
                DilutionLimits = limits
            }


        /// A solution rule that limits both components with a quantity.
        let limitsBoth =
            solutionRule
                [|
                    dilutionLimit "NaCl 3%" (range mL 0N 60N) MinMax.empty None
                    dilutionLimit "KCl 7,4%" (range mL 0N 20N) MinMax.empty None
                |]


        /// A solution rule with the adjust unit kg that limits both components per kg only, as the production
        /// sheet does.
        let limitsBothPerKg =
            { solutionRule
                  [|
                      dilutionLimit "NaCl 3%" MinMax.empty (range (mL |> ValueUnit.per kg) 0N 6N) None
                      dilutionLimit "KCl 7,4%" MinMax.empty (range (mL |> ValueUnit.per kg) 0N 2N) None
                  |] with
                AdjustUnit = Some kg
            }


        let limitsNone = solutionRule [||]


        /// A substance limit with a maximum concentration in mg/mL, with a product of the component that holds the
        /// substance.
        let concentrationLimit substance componentName max =
            let product =
                { parenteral componentName with
                    Substances =
                        [|
                            {
                                Name = substance
                                Concentration = None
                                MolarConcentration = None
                            }
                        |]
                }

            { SolutionRule.DilutionLimit.create (DilutionTarget.Substance substance) with
                Concentration = range (mg |> ValueUnit.per mL) 0N max
                Products = [| product |]
            }


        /// A solution rule that limits each component only by the concentration of a substance of it, with the
        /// volume as given.
        let limitsBothByConcentration volume =
            { solutionRule
                  [|
                      concentrationLimit "natrium" "NaCl 3%" 30N
                      concentrationLimit "kalium" "KCl 7,4%" 40N
                  |] with
                SolutionLimit = { (solutionRule [||]).SolutionLimit with Volume = volume }
            }


        /// The dose rule without limits as a continuous dose rule.
        let continuousWithoutLimits = { withoutLimits with DoseType = Continuous "" }


        /// The solution rule with a maximum drip rate of 1 mL per hour.
        let withDripRate (solRule: SolutionRule) =
            { solRule with
                SolutionLimit =
                    { solRule.SolutionLimit with DripRate = range (mL |> ValueUnit.per Units.Time.hour) 0N 1N }
            }


        let prescriptionRule dr solRules : PrescriptionRule =
            {
                PatientData = TestPatient.unknown
                DoseRule = dr
                SolutionRules = solRules
                RenalRules = [||]
            }


        let patient weight =
            match weight with
            | Some kg -> TestPatient.unknown |> TestPatient.withWeightInKg kg
            | None -> TestPatient.unknown


        let filterFor weight solRules =
            { Filter.doseFilter with PatientData = patient weight }
            |> PrescriptionRule.filter (fun _ -> false) [| withoutLimits |] solRules [||] [||] ivRouteMapping


        let tests =
            testList
                "a dose rule without limits"
                [
                    testList
                        "withLimitingSolutionRules"
                        [
                            test "a rule whose components all have a limit is kept as it is" {
                                let pr =
                                    prescriptionRule
                                        (doseRule [| componentLimit "NaCl 3%" (Some(doseLimit "NaCl 3%" 6N)) |])
                                        [| limitsNone |]

                                pr
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.equal "the same" (Some pr)
                            }

                            test "a component with only substance limits counts as limited" {
                                let cl =
                                    { componentLimit "NaCl 3%" None with
                                        SubstanceLimits =
                                            [|
                                                { DoseLimit.limit with
                                                    DoseLimitTarget = SubstanceLimitTarget "natrium"
                                                    DoseUnit = mg
                                                    Quantity = range mg 0N 10N
                                                }
                                            |]
                                    }

                                let pr = prescriptionRule (doseRule [| cl |]) [||]

                                pr
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.equal "the same" (Some pr)
                            }

                            test "a rule without limits and without a solution rule is dropped" {
                                prescriptionRule withoutLimits [||]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "a rule without limits is kept with a solution rule that limits every component" {
                                prescriptionRule withoutLimits [| limitsBoth |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Option.map _.SolutionRules
                                |> Expect.equal "the solution rule" (Some [| limitsBoth |])
                            }

                            test "only the solution rules that limit every component are kept" {
                                prescriptionRule withoutLimits [| limitsNone; limitsBoth |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Option.map _.SolutionRules
                                |> Expect.equal "the limiting solution rule" (Some [| limitsBoth |])
                            }

                            test "a solution rule that limits one of two components does not keep the rule" {
                                let onlyNaCl =
                                    solutionRule [| dilutionLimit "NaCl 3%" (range mL 0N 60N) MinMax.empty None |]

                                prescriptionRule withoutLimits [| onlyNaCl |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "a list of quantities limits a component" {
                                let qts = [| 10N; 20N |] |> ValueUnit.withUnit mL |> Some

                                let listed =
                                    solutionRule
                                        [|
                                            dilutionLimit "NaCl 3%" MinMax.empty MinMax.empty qts
                                            dilutionLimit "KCl 7,4%" MinMax.empty MinMax.empty qts
                                        |]

                                prescriptionRule withoutLimits [| listed |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isSome "kept"
                            }

                            test "a quantity with only a minimum does not limit" {
                                let atLeast =
                                    bounds (10N |> ValueUnit.singleWithUnit mL |> Limit.inclusive |> Some) None

                                let minOnly =
                                    solutionRule
                                        [|
                                            dilutionLimit "NaCl 3%" atLeast MinMax.empty None
                                            dilutionLimit "KCl 7,4%" atLeast MinMax.empty None
                                        |]

                                prescriptionRule withoutLimits [| minOnly |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "only the first dilution limit of a component counts, as in the order" {
                                let atLeast =
                                    bounds (10N |> ValueUnit.singleWithUnit mL |> Limit.inclusive |> Some) None

                                let minFirst =
                                    solutionRule
                                        [|
                                            dilutionLimit "NaCl 3%" atLeast MinMax.empty None
                                            dilutionLimit "NaCl 3%" (range mL 0N 60N) MinMax.empty None
                                            dilutionLimit "KCl 7,4%" (range mL 0N 20N) MinMax.empty None
                                        |]

                                prescriptionRule withoutLimits [| minFirst |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "a quantity per kg does not limit for a patient without a weight" {
                                prescriptionRule withoutLimits [| limitsBothPerKg |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "the component names match in any case" {
                                let upper =
                                    solutionRule
                                        [|
                                            dilutionLimit "NACL 3%" (range mL 0N 60N) MinMax.empty None
                                            dilutionLimit "kcl 7,4%" (range mL 0N 20N) MinMax.empty None
                                        |]

                                prescriptionRule withoutLimits [| upper |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isSome "kept"
                            }

                            test "a substance concentration in a bounded volume limits a component" {
                                prescriptionRule withoutLimits [| limitsBothByConcentration (range mL 0N 24N) |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isSome "kept"
                            }

                            test "a substance concentration without a bounded volume does not limit" {
                                prescriptionRule withoutLimits [| limitsBothByConcentration MinMax.empty |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "a list of volumes bounds the volume for a substance concentration" {
                                let solRule =
                                    let r = limitsBothByConcentration MinMax.empty

                                    { r with
                                        SolutionLimit =
                                            { r.SolutionLimit with
                                                Volumes = [| 24N |] |> ValueUnit.withUnit mL |> Some
                                            }
                                    }

                                prescriptionRule withoutLimits [| solRule |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isSome "kept"
                            }

                            test "a substance concentration of another component does not limit the component" {
                                let solRule =
                                    { limitsBothByConcentration (range mL 0N 24N) with
                                        DilutionLimits =
                                            [|
                                                concentrationLimit "natrium" "NaCl 3%" 30N
                                                concentrationLimit "kalium" "NaCl 3%" 40N
                                            |]
                                    }

                                prescriptionRule withoutLimits [| solRule |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "a substance that no product of the component holds does not limit the component" {
                                let misspelled =
                                    { concentrationLimit "natrium" "NaCl 3%" 30N with
                                        DilutionLimitTarget = DilutionTarget.Substance "natrim"
                                    }

                                let solRule =
                                    { limitsBothByConcentration (range mL 0N 24N) with
                                        DilutionLimits = [| misspelled; concentrationLimit "kalium" "KCl 7,4%" 40N |]
                                    }

                                prescriptionRule withoutLimits [| solRule |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            test "the load keeps a dose rule a substance concentration in a bounded volume limits" {
                                [| withoutLimits |]
                                |> DoseRule.removeEmptyLimits (
                                    SolutionRule.anyLimitsDoseRule
                                        ivRouteMapping
                                        [| limitsBothByConcentration (range mL 0N 24N) |]
                                )
                                |> Expect.equal "the dose rule" [| withoutLimits |]
                            }

                            test "a drip rate does not count for a dose rule that is not continuous" {
                                prescriptionRule
                                    withoutLimits
                                    [| limitsBothByConcentration MinMax.empty |> withDripRate |]
                                |> PrescriptionRule.withLimitingSolutionRules
                                |> Expect.isNone "dropped"
                            }

                            testList
                                "a continuous dose"
                                [
                                    test "a substance concentration with a maximum drip rate determines the dose" {
                                        prescriptionRule
                                            continuousWithoutLimits
                                            [| limitsBothByConcentration MinMax.empty |> withDripRate |]
                                        |> PrescriptionRule.withLimitingSolutionRules
                                        |> Expect.isSome "kept"
                                    }

                                    test "a substance concentration in a bounded volume without a drip rate does not" {
                                        prescriptionRule
                                            continuousWithoutLimits
                                            [| limitsBothByConcentration (range mL 0N 24N) |]
                                        |> PrescriptionRule.withLimitingSolutionRules
                                        |> Expect.isNone "dropped"
                                    }

                                    test "a component quantity without a drip rate does not determine the dose" {
                                        prescriptionRule continuousWithoutLimits [| limitsBoth |]
                                        |> PrescriptionRule.withLimitingSolutionRules
                                        |> Expect.isNone "dropped"
                                    }

                                    test "a component quantity with a maximum drip rate determines the dose" {
                                        prescriptionRule continuousWithoutLimits [| limitsBoth |> withDripRate |]
                                        |> PrescriptionRule.withLimitingSolutionRules
                                        |> Expect.isSome "kept"
                                    }

                                    test
                                        "the load keeps a continuous dose rule a concentration and a drip rate determine" {
                                        [| continuousWithoutLimits |]
                                        |> DoseRule.removeEmptyLimits (
                                            SolutionRule.anyLimitsDoseRule
                                                ivRouteMapping
                                                [| limitsBothByConcentration MinMax.empty |> withDripRate |]
                                        )
                                        |> Expect.equal "the dose rule" [| continuousWithoutLimits |]
                                    }

                                    test
                                        "the load drops a continuous dose rule without a drip rate in its solution rule" {
                                        [| continuousWithoutLimits |]
                                        |> DoseRule.removeEmptyLimits (
                                            SolutionRule.anyLimitsDoseRule
                                                ivRouteMapping
                                                [| limitsBothByConcentration (range mL 0N 24N); limitsBoth |]
                                        )
                                        |> Expect.isEmpty "no dose rule"
                                    }
                                ]

                            testList
                                "the dose count"
                                [
                                    for min, max, kept in
                                        [
                                            None, None, true
                                            None, Some 1N, true
                                            Some 1N, Some 1N, true
                                            Some(1N / 2N), Some 1N, true
                                            Some 1N, None, true
                                            None, Some 2N, false
                                            Some 2N, None, false
                                            Some 2N, Some 2N, false
                                        ] do
                                        test $"a dose fraction of %A{min} to %A{max} keeps the rule: %b{kept}" {
                                            let solRule =
                                                { limitsBoth with
                                                    SolutionLimit =
                                                        { limitsBoth.SolutionLimit with
                                                            DoseFraction = fraction min max
                                                        }
                                                }

                                            prescriptionRule withoutLimits [| solRule |]
                                            |> PrescriptionRule.withLimitingSolutionRules
                                            |> Option.isSome
                                            |> Expect.equal "kept" kept
                                        }
                                ]
                        ]

                    testList
                        "limitsComponentDose"
                        [
                            let m2 = Units.BSA.m2
                            let withWeightAndBsa = patient (Some 10N) |> TestPatient.withBsa 0.5m

                            let limits pat au =
                                PrescriptionRule.limitsComponentDose
                                    pat
                                    withoutLimits.DoseType
                                    { limitsBothPerKg with AdjustUnit = Some au }
                                    "NaCl 3%"

                            for name, pat, au in
                                [
                                    "a patient with a weight and a rule per kg", patient (Some 10N), kg
                                    "a patient with a body surface area and a rule per m2", withWeightAndBsa, m2
                                ] do
                                test $"%s{name}: the component is limited" { limits pat au |> Expect.isTrue "limited" }

                            for name, pat, au in
                                [
                                    "a patient without a weight and a rule per kg", patient None, kg
                                    "a patient with only a weight and a rule per m2", patient (Some 10N), m2
                                ] do
                                test $"%s{name}: the component is not limited" {
                                    limits pat au |> Expect.isFalse "not limited"
                                }
                        ]

                    testList
                        "filter"
                        [
                            test "the filter passes the solution rule per kg on unchanged" {
                                let limits (sr: SolutionRule) =
                                    sr.SolutionLimit,
                                    sr.DilutionLimits |> Array.map (fun dl -> dl.Quantity, dl.QuantityAdjust)

                                filterFor (Some 10N) [| limitsBothPerKg |]
                                |> Result.map (Array.collect _.SolutionRules >> Array.map limits)
                                |> Expect.equal "the limits per kg" (Ok [| limitsBothPerKg |> limits |])
                            }

                            test "the rules are not the same when the products of a component differ" {
                                match filterFor (Some 10N) [| limitsBothPerKg |] with
                                | Ok at10 ->
                                    let withPowder (pr: PrescriptionRule) =
                                        { pr with
                                            DoseRule =
                                                { pr.DoseRule with
                                                    ComponentLimits =
                                                        pr.DoseRule.ComponentLimits
                                                        |> Array.map (fun cl ->
                                                            { cl with
                                                                Products =
                                                                    cl.Products
                                                                    |> Array.append
                                                                        [| ReconstitutionPatientTests.powder |]
                                                            }
                                                        )
                                                }
                                        }

                                    PrescriptionRule.sameRules
                                        SolutionRuleComparison.Counted
                                        at10
                                        (at10 |> Array.map withPowder)
                                    |> Expect.isFalse "not the same"
                                | other -> failtest $"no rules: %A{other}"
                            }

                            test "the rules with a solution rule per kg are the same at 10 kg and at 20 kg" {
                                match
                                    filterFor (Some 10N) [| limitsBothPerKg |],
                                    filterFor (Some 20N) [| limitsBothPerKg |]
                                with
                                | Ok at10, Ok at20 ->
                                    PrescriptionRule.sameRules SolutionRuleComparison.Counted at10 at20
                                    |> Expect.isTrue "the same"
                                | other -> failtest $"no rules: %A{other}"
                            }

                            test "a patient with a weight gets the rule with a solution rule per kg" {
                                filterFor (Some 10N) [| limitsBothPerKg |]
                                |> Result.map (Array.map _.SolutionRules.Length)
                                |> Expect.equal "one rule, one solution rule" (Ok [| 1 |])
                            }

                            test "a patient without a weight does not get the rule with a solution rule per kg" {
                                filterFor None [| limitsBothPerKg |]
                                |> Result.map Array.length
                                |> Expect.equal "no rule" (Ok 0)
                            }

                            test "a patient does not get the rule without a solution rule" {
                                filterFor (Some 10N) [||]
                                |> Result.map Array.length
                                |> Expect.equal "no rule" (Ok 0)
                            }
                        ]
                ]


    /// The renal rules narrowed to the patient, and the solution rules narrowed to the generic of a dose rule,
    /// before the prescription rules are made.
    module NarrowingTests =

        let years n = n * 365


        let patient ageInDays renalFunction =
            TestPatient.unknown
            |> TestPatient.withAgeInDays ageInDays
            |> TestPatient.withWeightInKg 30N
            |> fun pat ->
                match renalFunction with
                | Some rf -> pat |> TestPatient.withRenalFunction rf
                | None -> pat


        let ageRange min max =
            let days n =
                n
                |> BigRational.fromInt
                |> ValueUnit.singleWithUnit Units.Time.day
                |> Limit.inclusive

            { MinMax.empty with
                Min = min |> Option.map days
                Max = max |> Option.map days
            }


        let renalRuleFor generic route renalFunction age : RenalRule =
            {
                Generic = generic
                Route = route
                Indication = ""
                Source = "test"
                Age = age
                RenalFunction = renalFunction
                DoseType = NoDoseType
                Frequencies = None
                IntervalTime = MinMax.empty
                RenalLimits = [||]
            }


        let egfr10To30 = EGFR(Some 10, Some 30)


        let upToTwelve = ageRange None (Some(years 12))


        /// Renal rules of two generics, two routes, two renal functions and three age ranges.
        let renalRules =
            [|
                for generic in [ "paracetamol"; "amoxicilline" ] do
                    for route in [ ""; "INTRAVENEUS" ] do
                        for rf in [ egfr10To30; EGFR(Some 30, Some 50) ] do
                            for age in [ MinMax.empty; ageRange (Some(years 18)) None; upToTwelve ] do
                                renalRuleFor generic route rf age
            |]


        /// A 5-year-old of 30 kg with an eGFR from 10 to 30.
        let reducedChild = patient (years 5) (Some(CoreRenalFunction.EGFR EGFRBand.From10To30))


        /// The prescription rules of the reduced child for the electrolyte mixture without limits, with a solution
        /// rule that limits it and these renal rules.
        let prescriptionRulesWithRenal renalRules =
            Filter.doseFilter
            |> Filter.setPatientData reducedChild
            |> PrescriptionRule.filter
                (fun _ -> false)
                [| LimitingSolutionRuleTests.withoutLimits |]
                [| LimitingSolutionRuleTests.limitsBoth |]
                renalRules
                [||]
                RuleCheckTests.ivRouteMapping


        /// The prescription rules of a 10 kg patient for the electrolyte mixture without limits, with these
        /// solution rules.
        let prescriptionRulesWith solRules =
            { Filter.doseFilter with PatientData = LimitingSolutionRuleTests.patient (Some 10N) }
            |> PrescriptionRule.filter
                (fun _ -> false)
                [| LimitingSolutionRuleTests.withoutLimits |]
                solRules
                [||]
                [||]
                RuleCheckTests.ivRouteMapping


        let withGeneric generic (sr: SolutionRule) = { sr with Generic = generic }


        let tests =
            testList
                "narrowing the rules"
                [
                    testList
                        "RenalRule.forPatient"
                        [
                            test "a patient without a renal function gets no renal rule" {
                                renalRules
                                |> RenalRule.forPatient (patient (years 40) None)
                                |> Expect.isEmpty "no renal rule"
                            }

                            test "a patient gets the renal rules of the renal function and the age of the patient" {
                                renalRules
                                |> RenalRule.forPatient reducedChild
                                |> Expect.equal
                                    "eGFR 10 to 30, for all ages and up to 12 years, of both generics and both routes"
                                    [|
                                        renalRuleFor "paracetamol" "" egfr10To30 MinMax.empty
                                        renalRuleFor "paracetamol" "" egfr10To30 upToTwelve
                                        renalRuleFor "paracetamol" "INTRAVENEUS" egfr10To30 MinMax.empty
                                        renalRuleFor "paracetamol" "INTRAVENEUS" egfr10To30 upToTwelve
                                        renalRuleFor "amoxicilline" "" egfr10To30 MinMax.empty
                                        renalRuleFor "amoxicilline" "" egfr10To30 upToTwelve
                                        renalRuleFor "amoxicilline" "INTRAVENEUS" egfr10To30 MinMax.empty
                                        renalRuleFor "amoxicilline" "INTRAVENEUS" egfr10To30 upToTwelve
                                    |]
                            }

                            test "a patient younger than 28 days gets no renal rule" {
                                renalRules
                                |> RenalRule.forPatient (patient 10 (Some(CoreRenalFunction.EGFR EGFRBand.From10To30)))
                                |> Expect.isEmpty "no renal rule"
                            }
                        ]

                    testList
                        "PrescriptionRule.filter, the renal rules per dose rule"
                        [
                            test
                                "only the renal rules of the generic and the route of the dose rule reach the prescription rule" {
                                let applies =
                                    renalRuleFor "electrolyt/glucose mengsel" "INTRAVENEUS" egfr10To30 MinMax.empty

                                prescriptionRulesWithRenal
                                    [|
                                        applies
                                        renalRuleFor "paracetamol" "INTRAVENEUS" egfr10To30 MinMax.empty
                                        renalRuleFor "electrolyt/glucose mengsel" "ORAAL" egfr10To30 MinMax.empty
                                    |]
                                |> Result.map (Array.map _.RenalRules)
                                |> Expect.equal "the renal rule of the generic and the route" (Ok [| [| applies |] |])
                            }
                        ]

                    testList
                        "PrescriptionRule.filter, the solution rules per generic"
                        [
                            test "a solution rule of the generic limits the dose rule" {
                                prescriptionRulesWith [| LimitingSolutionRuleTests.limitsBoth |]
                                |> Result.map (Array.map (_.SolutionRules >> Array.length))
                                |> Expect.equal "one rule with one solution rule" (Ok [| 1 |])
                            }

                            test "the generic of a solution rule matches regardless of case and surrounding spaces" {
                                prescriptionRulesWith
                                    [|
                                        LimitingSolutionRuleTests.limitsBoth
                                        |> withGeneric "  Electrolyt/Glucose Mengsel "
                                    |]
                                |> Result.map (Array.map (_.SolutionRules >> Array.length))
                                |> Expect.equal "one rule with one solution rule" (Ok [| 1 |])
                            }

                            test "a solution rule of another generic does not limit the dose rule" {
                                prescriptionRulesWith
                                    [| LimitingSolutionRuleTests.limitsBoth |> withGeneric "glucose 10%" |]
                                |> Expect.equal "no rule left" (Ok [||])
                            }

                            test "only the solution rules of the generic reach the prescription rule" {
                                prescriptionRulesWith
                                    [|
                                        LimitingSolutionRuleTests.limitsBoth
                                        LimitingSolutionRuleTests.limitsBoth |> withGeneric "glucose 10%"
                                    |]
                                |> Result.map (Array.collect _.SolutionRules >> Array.map _.Generic)
                                |> Expect.equal
                                    "the solution rule of the generic"
                                    (Ok [| "electrolyt/glucose mengsel" |])
                            }
                        ]

                    testList
                        "PrescriptionRule.solutionRulesByGeneric"
                        [
                            test "a generic without solution rules gets none" {
                                "morfine"
                                |> PrescriptionRule.solutionRulesByGeneric [| LimitingSolutionRuleTests.limitsBoth |]
                                |> Expect.isEmpty "no solution rule"
                            }

                            test "the solution rules of a generic keep their order" {
                                let first = LimitingSolutionRuleTests.limitsBoth
                                let second = LimitingSolutionRuleTests.limitsBothPerKg

                                "electrolyt/glucose mengsel"
                                |> PrescriptionRule.solutionRulesByGeneric
                                    [|
                                        first
                                        LimitingSolutionRuleTests.limitsBoth |> withGeneric "glucose 10%"
                                        second
                                    |]
                                |> Expect.equal "both, in order" [| first; second |]
                            }
                        ]
                ]


    /// The prescription rules of a patient, cached per load of the resources.
    module PrescriptionRuleCacheTests =

        open Informedica.GenForm.Lib.Resources

        module Limiting = LimitingSolutionRuleTests


        /// A registry with one dose rule, one solution rule that limits it, no renal rules and the IV route
        /// mapping. Every load builds new arrays, as a reload of the sheets does. withCache adds the cache.
        let registry withCache : ResourceRegistry =
            let empty (key: ResourceKey<'T[]>) = key.Name, ofResult (fun () -> Ok Array.empty<'T>)

            Map
                [
                    // the resources the loaded state reads, empty
                    empty Keys.unitMappings
                    empty Keys.validForms
                    empty Keys.formRoutes
                    empty Keys.formularyProducts
                    empty Keys.genPresProducts
                    empty Keys.doseRuleData
                    empty Keys.solutionRuleData
                    empty Keys.renalRuleData
                    empty Keys.totalsData
                    empty Keys.reconstitution
                    empty Keys.productPredilutions
                    empty Keys.parenteralMeds
                    empty Keys.enteralFeeding
                    empty Keys.products
                    // the resources the prescription rules are built from; in parentheses, because without them
                    // Fantomas joins the multi-line tuples into one expression that does not compile
                    (Keys.doseRules.Name, ofResult (fun () -> Ok [| Limiting.withoutLimits |]))
                    // a separate array with the same dose rule, so that a test can tell the two arrays of the load
                    // apart
                    (Keys.standAloneDoseRules.Name, ofResult (fun () -> Ok [| Limiting.withoutLimits |]))
                    (Keys.solutionRules.Name, ofResult (fun () -> Ok [| Limiting.limitsBoth |]))
                    (Keys.renalRules.Name, ofResult (fun () -> Ok Array.empty<RenalRule>))
                    (Keys.routeMappings.Name, ofResult (fun () -> Ok RuleCheckTests.ivRouteMapping))
                    (Keys.departments.Name, ofResult (fun () -> Ok(distinctNames [])))
                    (Keys.isAdditive.Name, derive (fun _ -> fun (_: string) -> false))
                ]
            |> fun reg ->
                if withCache then
                    reg |> Map.add Keys.prescriptionRuleCache.Name prescriptionRuleCacheLoader
                else
                    reg


        let provider withCache =
            match LoadEngine(registry withCache) |> loadWithEngine with
            | Ok loaded -> ResourceProvider(loaded) :> IResourceProvider
            | Error msgs -> invalidOp $"the test registry does not load: %A{msgs}"


        let cachedProvider () =
            CachedResourceProvider(
                Informedica.Logging.Lib.Logging.noOp,
                (fun () -> LoadEngine(registry true) |> loadWithEngine),
                None
            )


        /// Wraps the provider as the server does with withDoseRulesOf: doseRules and solutionRules replace the
        /// rules of the provider, every other member passes through.
        let wrapped
            (doseRules: unit -> DoseRule[])
            (solutionRules: unit -> SolutionRule[])
            (provider: IResourceProvider)
            =
            { new IResourceProvider with
                member _.Get key = provider.Get key
                member _.GetData() = provider.GetData()
                member _.GetUnitMappings() = provider.GetUnitMappings()
                member _.GetRouteMappings() = provider.GetRouteMappings()
                member _.GetValidForms() = provider.GetValidForms()
                member _.GetFormRoutes() = provider.GetFormRoutes()
                member _.GetFormularyProducts() = provider.GetFormularyProducts()
                member _.GetReconstitution() = provider.GetReconstitution()
                member _.GetParenteralMeds() = provider.GetParenteralMeds()
                member _.GetEnteralFeeding() = provider.GetEnteralFeeding()
                member _.GetProducts() = provider.GetProducts()
                member _.GetDoseRules() = doseRules ()
                member _.GetSolutionRules() = solutionRules ()
                member _.GetRenalRules() = provider.GetRenalRules()
                member _.GetTotals() = provider.GetTotals()
                member _.GetGStandProvider() = provider.GetGStandProvider()
                member _.GetDepartments() = provider.GetDepartments()
                member _.GetLocations() = provider.GetLocations()
                member _.GetResourceInfo() = provider.GetResourceInfo()
            }


        /// Wraps the provider so that the product predilutions replace those of the provider; every other
        /// member passes through.
        let withProductPredilutions (preds: ProductPredilution[]) (provider: IResourceProvider) =
            { new IResourceProvider with
                member _.Get(key: ResourceKey<'T>) : 'T =
                    if key.Name = Keys.productPredilutions.Name then
                        box preds :?> 'T
                    else
                        provider.Get key

                member _.GetData() = provider.GetData()
                member _.GetUnitMappings() = provider.GetUnitMappings()
                member _.GetRouteMappings() = provider.GetRouteMappings()
                member _.GetValidForms() = provider.GetValidForms()
                member _.GetFormRoutes() = provider.GetFormRoutes()
                member _.GetFormularyProducts() = provider.GetFormularyProducts()
                member _.GetReconstitution() = provider.GetReconstitution()
                member _.GetParenteralMeds() = provider.GetParenteralMeds()
                member _.GetEnteralFeeding() = provider.GetEnteralFeeding()
                member _.GetProducts() = provider.GetProducts()
                member _.GetDoseRules() = provider.GetDoseRules()
                member _.GetSolutionRules() = provider.GetSolutionRules()
                member _.GetRenalRules() = provider.GetRenalRules()
                member _.GetTotals() = provider.GetTotals()
                member _.GetGStandProvider() = provider.GetGStandProvider()
                member _.GetDepartments() = provider.GetDepartments()
                member _.GetLocations() = provider.GetLocations()
                member _.GetResourceInfo() = provider.GetResourceInfo()
            }


        /// A predilution of 1 mL with 9 mL NaCl 0,9% of the electrolyte components, which have the GPK "".
        let electrolytePredilution: ProductPredilution =
            {
                Rule =
                    {
                        GPK = ""
                        Route = "iv"
                        Indication = None
                        Location = None
                        Department = None
                        MinAge = None
                        MaxAge = None
                        MinWeight = None
                        MaxWeight = None
                        MedVolume = Units.Volume.milliLiter |> ValueUnit.singleWithValue 1N
                        DiluentVolume = Units.Volume.milliLiter |> ValueUnit.singleWithValue 9N
                        Diluent = "NaCl 0,9%"
                    }
                DiluentSubstances = [||]
            }


        /// A patient of 10 kg, for whom the solution rule limits the dose rule.
        let patient () = Limiting.patient (Some 10N)


        /// The rules of the Ok result; a failed or an empty result fails the test. An empty result is the
        /// shared empty array, which would pass every check of the same array.
        let rulesOf =
            function
            | Ok(prs: PrescriptionRule[]) when prs |> Array.isEmpty |> not -> prs
            | Ok _ -> failtest "no prescription rules"
            | Error msgs -> failtest $"no prescription rules: %A{msgs}"


        let countOf (result: Result<PrescriptionRule[], Message list>) = result |> Result.map Array.length


        let tests =
            testList
                "the prescription rule cache"
                [
                    test "the cached rules equal the rules computed without the cache" {
                        let cached = patient () |> Api.getPrescriptionRules (provider true) |> rulesOf
                        let uncached = patient () |> Api.getPrescriptionRules (provider false) |> rulesOf

                        cached |> Expect.equal "the same rules" uncached
                    }

                    test "the rules of a patient are built once per load" {
                        let prov = provider true
                        let pat = patient ()
                        let first = pat |> Api.getPrescriptionRules prov |> rulesOf
                        let second = pat |> Api.getPrescriptionRules prov |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isTrue "the same array"
                    }

                    test "equal patient data built twice share one entry" {
                        let prov = provider true
                        let first = patient () |> Api.getPrescriptionRules prov |> rulesOf
                        let second = patient () |> Api.getPrescriptionRules prov |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isTrue "the same array"
                    }

                    test "another patient gets its own rules" {
                        let prov = provider true
                        let first = patient () |> Api.getPrescriptionRules prov
                        let other = Limiting.patient (Some 20N) |> Api.getPrescriptionRules prov

                        obj.ReferenceEquals(first, other) |> Expect.isFalse "not the same result"
                    }

                    test "a reload drops the cached rules" {
                        let cached = cachedProvider ()
                        let prov = cached :> IResourceProvider
                        let before = patient () |> Api.getPrescriptionRules prov |> rulesOf

                        cached.ReloadCache()

                        let after = patient () |> Api.getPrescriptionRules prov |> rulesOf

                        obj.ReferenceEquals(before, after)
                        |> Expect.isFalse "built again after the reload"
                        after |> Expect.equal "the same rules" before
                    }

                    test "resources without the cache compute the rules on every call" {
                        let prov = provider false
                        let first = patient () |> Api.getPrescriptionRules prov |> rulesOf
                        let second = patient () |> Api.getPrescriptionRules prov |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isFalse "built on every call"
                        second |> Expect.equal "the same rules" first
                    }

                    test "a provider that replaces the dose rules gets the rules of its own dose rules" {
                        let prov = provider true

                        // fill the cache with the dose rules of the load
                        patient () |> Api.getPrescriptionRules prov |> rulesOf |> ignore

                        let noDoseRules = prov |> wrapped (fun () -> Array.empty) prov.GetSolutionRules

                        patient ()
                        |> Api.getPrescriptionRules noDoseRules
                        |> countOf
                        |> Expect.equal "no dose rules give no prescription rules" (Ok 0)
                    }

                    test "the stand-alone dose rules of the load use the cache" {
                        let prov = provider true
                        let standAlone = prov.Get Keys.standAloneDoseRules
                        let standAloneOnly = prov |> wrapped (fun () -> standAlone) prov.GetSolutionRules

                        let first = patient () |> Api.getPrescriptionRules standAloneOnly |> rulesOf
                        let second = patient () |> Api.getPrescriptionRules standAloneOnly |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isTrue "the same array"

                        patient ()
                        |> Api.getPrescriptionRules prov
                        |> rulesOf
                        |> Expect.equal "the same rules as the dose rules of the load" first
                    }

                    test "a stable dose rule array that is not of the load does not use the cache" {
                        let prov = provider true
                        let doseRules = [| Limiting.withoutLimits |]
                        let otherDoseRules = prov |> wrapped (fun () -> doseRules) prov.GetSolutionRules

                        let first = patient () |> Api.getPrescriptionRules otherDoseRules |> rulesOf
                        let second = patient () |> Api.getPrescriptionRules otherDoseRules |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isFalse "built on every call"
                        second |> Expect.equal "the same rules" first
                    }

                    test "solution rules of another load do not use the cache" {
                        let prov = provider true
                        let otherLoad = provider true
                        let first = patient () |> Api.getPrescriptionRules prov |> rulesOf

                        let mixed = prov |> wrapped prov.GetDoseRules otherLoad.GetSolutionRules
                        let second = patient () |> Api.getPrescriptionRules mixed |> rulesOf

                        obj.ReferenceEquals(first, second) |> Expect.isFalse "not from the cache"
                        second |> Expect.equal "the same rules" first
                    }

                    test "a provider that replaces the solution rules does not use the cache" {
                        let prov = provider true

                        // fill the cache with the solution rules of the load
                        patient () |> Api.getPrescriptionRules prov |> rulesOf |> ignore

                        let noSolutionRules = prov |> wrapped prov.GetDoseRules (fun () -> Array.empty)

                        patient ()
                        |> Api.getPrescriptionRules noSolutionRules
                        |> countOf
                        |> Expect.equal "without a limiting solution rule no prescription rule" (Ok 0)
                    }

                    test "a provider with other product predilutions does not use the cache" {
                        let prov = provider true

                        // fill the cache with the product predilutions of the load, which are none
                        patient () |> Api.getPrescriptionRules prov |> rulesOf |> ignore

                        patient ()
                        |> Api.getPrescriptionRules (prov |> withProductPredilutions [| electrolytePredilution |])
                        |> rulesOf
                        |> Array.collect (_.DoseRule.ComponentLimits >> Array.collect _.Products)
                        |> Array.choose (_.Predilution >> Option.map _.Rule.Diluent)
                        |> Expect.equal "a pre-diluted product per component" [| "NaCl 0,9%"; "NaCl 0,9%" |]
                    }
                ]


    /// Loading a dose rule without limits, which a solution rule limits.
    module LoadWithoutLimitsTests =

        open RuleCheckTests


        let prods = [| parenteral "NaCl 3%"; parenteral "KCl 7,4%" |]


        /// A row of the electrolyte and glucose mixture as the production sheet holds it, 3 to 7 kg:
        /// timed, once a day, 20 to 24 hours, in mL per kg, without dose values.
        let row cmp (maxQtyAdj: BigRational option) : DoseRuleData =
            {
                Id = HashId.empty
                RowId = HashId.empty
                RowNo = 0
                RuleId = HashId.empty
                GrpId = HashId.empty
                GrpNo = 0
                Source = "test"
                SourceText = ""
                Generic =
                    {
                        Name = "electrolyt/glucose mengsel"
                        Form = ""
                        Brand = ""
                        GPKs = [||]
                        HPKs = [||]
                    }
                Indication = "Parenterale suppletie"
                Route = "INTRAVENEUS"
                PatientText = ""
                Patient =
                    { DoseRuleProductTests.emptyPat with
                        MinWeight = Some 3000N
                        MaxWeight = Some 7000N
                    }
                ScheduleText = ""
                ScheduleData =
                    {
                        DoseType = "timed"
                        DoseText = ""
                        Freqs = [| 1N |]
                        AdjustUnit = "kg"
                        FreqUnit = "dag"
                        RateUnit = ""
                        MinTime = Some 20N
                        MaxTime = Some 24N
                        TimeUnit = "uur"
                        MinInt = None
                        MaxInt = None
                        IntUnit = ""
                        MinDur = None
                        MaxDur = None
                        DurUnit = ""
                        DoseLimitData =
                            { DoseRuleProductTests.emptyDL with
                                Component = cmp
                                DoseUnit = "mL"
                                MaxQtyAdj = maxQtyAdj
                            }
                    }
                Validated = None
                FreqCheck = None
                DoseCheck = None
            }
            |> DoseRuleData.setDataHashIds


        let rowsWithoutLimits = [| row "NaCl 3%" None; row "KCl 7,4%" None |]


        let dilutionLimit name quantityAdjust =
            { SolutionRule.DilutionLimit.create (DilutionTarget.Component name) with QuantityAdjust = quantityAdjust }


        let perKg max = range (mL |> ValueUnit.per kg) 0N max


        let solutionRule limits =
            { RuleCheckTests.solutionRule "electrolyt/glucose mengsel" MinMax.empty with
                Indication = Some "Parenterale suppletie"
                PatientCategory = { PatientCategory.empty with Department = Some "ICK" }
                AdjustUnit = Some kg
                SolutionLimit = { SolutionRule.SolutionLimit.empty with DoseFraction = fraction None (Some 1N) }
                DilutionLimits = limits
            }


        /// The solution rule of the production sheet for 3 to 7 kg: at most 6 and 1.5 mL per kg.
        let limitsBoth =
            solutionRule
                [|
                    dilutionLimit "NaCl 3%" (perKg 6N)
                    dilutionLimit "KCl 7,4%" (perKg (3N / 2N))
                |]


        let limitsNaClOnly = solutionRule [| dilutionLimit "NaCl 3%" (perKg 6N) |]


        let load solRules rows =
            rows |> DoseRuleLoader.fromData ivRouteMapping [||] prods solRules


        let patient weight =
            let onICK = TestPatient.unknown |> TestPatient.withDepartment (Some "ICK")

            match weight with
            | Some gram -> onICK |> TestPatient.withWeightInKg (gram / 1000N)
            | None -> onICK


        let tests =
            testList
                "loading a dose rule without limits"
                [
                    test "without a solution rule the rule is dropped without a warning" {
                        let rules, msgs = rowsWithoutLimits |> load [||]

                        rules |> Expect.isEmpty "dropped"
                        msgs |> Expect.isEmpty "no warning"
                    }

                    test "a solution rule that limits every component keeps the rule with its components" {
                        let rules, msgs = rowsWithoutLimits |> load [| limitsBoth |]

                        rules
                        |> Array.map (_.ComponentLimits >> Array.map _.Name)
                        |> Expect.equal "the rule and both components" [| [| "NaCl 3%"; "KCl 7,4%" |] |]

                        msgs |> Expect.isEmpty "no warning"
                    }

                    test "a solution rule that limits one component drops the rule with a warning" {
                        let rules, msgs = rowsWithoutLimits |> load [| limitsNaClOnly |]

                        rules |> Expect.isEmpty "dropped"
                        msgs |> Expect.hasLength "one warning" 1
                    }

                    test "a solution rule with a dose count below 1 drops the rule with a warning" {
                        let rules, msgs =
                            rowsWithoutLimits
                            |> load
                                [|
                                    { limitsBoth with
                                        SolutionLimit =
                                            { limitsBoth.SolutionLimit with DoseFraction = fraction None (Some 2N) }
                                    }
                                |]

                        rules |> Expect.isEmpty "dropped"
                        msgs |> Expect.hasLength "one warning" 1
                    }

                    test "a solution rule with a minimum only drops the rule with a warning" {
                        let atLeast = { perKg 1N with Max = None }

                        let minOnly =
                            solutionRule [| dilutionLimit "NaCl 3%" atLeast; dilutionLimit "KCl 7,4%" atLeast |]

                        let rules, msgs = rowsWithoutLimits |> load [| minOnly |]

                        rules |> Expect.isEmpty "dropped"
                        msgs |> Expect.hasLength "one warning" 1
                    }

                    test "a solution rule of another generic does not keep the rule and gives no warning" {
                        let rules, msgs = rowsWithoutLimits |> load [| { limitsBoth with Generic = "paracetamol" } |]

                        rules |> Expect.isEmpty "dropped"
                        msgs |> Expect.isEmpty "no warning"
                    }

                    test "a rule without any dose value gets no unit warning" {
                        rowsWithoutLimits
                        |> Array.map DoseRuleData.setDataHashIds
                        |> DoseRuleData.checkRules
                        |> snd
                        |> Expect.isEmpty "no warning"
                    }

                    test "a rule with an absolute value and an adjust unit still gets the unit warning" {
                        let absolute =
                            let r = row "NaCl 3%" None

                            { r with
                                ScheduleData =
                                    { r.ScheduleData with
                                        DoseLimitData = { r.ScheduleData.DoseLimitData with MaxQty = Some 60N }
                                    }
                            }

                        [| absolute |]
                        |> Array.map DoseRuleData.setDataHashIds
                        |> DoseRuleData.checkRules
                        |> snd
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a rule with limits loads the same with or without a solution rule" {
                        let rows = [| row "NaCl 3%" (Some 6N); row "KCl 7,4%" (Some(3N / 2N)) |]

                        rows
                        |> load [| limitsNaClOnly |]
                        |> fst
                        |> Expect.equal "the same rules" (rows |> load [||] |> fst)
                    }

                    test "a kept rule keeps its place among the other rules" {
                        // the 7 to 16 kg rule of the sheet, with limits
                        let heavier (r: DoseRuleData) =
                            { r with
                                Patient =
                                    { r.Patient with
                                        MinWeight = Some 7000N
                                        MaxWeight = Some 16000N
                                    }
                            }
                            |> DoseRuleData.setDataHashIds

                        let withLimits = [| row "NaCl 3%" (Some 6N); row "KCl 7,4%" (Some 2N) |] |> Array.map heavier

                        Array.append rowsWithoutLimits withLimits
                        |> load [| limitsBoth |]
                        |> fst
                        |> Array.map DoseRule.hasNoLimits
                        |> Expect.equal "the kept rule first, as in the rows" [| true; false |]
                    }

                    test "a kept rule survives a round trip through its rows" {
                        let rules = rowsWithoutLimits |> load [| limitsBoth |] |> fst

                        rules
                        |> Array.collect DoseRule.toData
                        |> load [| limitsBoth |]
                        |> fst
                        |> Array.map (_.ComponentLimits >> Array.map _.Name)
                        |> Expect.equal "the rule and both components" [| [| "NaCl 3%"; "KCl 7,4%" |] |]
                    }

                    test "the round-trip check counts the rows of a kept rule and finds them all" {
                        let pass = rowsWithoutLimits |> Analyze.runPass (load [| limitsBoth |] >> fst) "kept"

                        pass.SurvivingDataCount |> Expect.equal "both rows count" 2
                        pass.Missing |> Expect.isEmpty "no row missing"
                    }

                    test "the round-trip check counts only the rows of the kept rule of a group" {
                        // day 1 and day 2 form one group of rules; only day 1 has a solution rule
                        let onDay day (r: DoseRuleData) =
                            { r with ScheduleData = { r.ScheduleData with DoseText = day } }
                            |> DoseRuleData.setDataHashIds

                        let rows =
                            [|
                                yield! rowsWithoutLimits |> Array.map (onDay "dag 1")
                                yield! rowsWithoutLimits |> Array.map (onDay "dag 2")
                            |]

                        let dayOne = { limitsBoth with DoseType = Timed "dag 1" }

                        let pass = rows |> Analyze.runPass (load [| dayOne |] >> fst) "day 1 kept"

                        pass.ForwardDoseRuleCount |> Expect.equal "only day 1 loads" 1
                        pass.SurvivingDataCount |> Expect.equal "the two rows of day 1 count" 2
                        pass.Missing |> Expect.isEmpty "no row missing"
                    }

                    test "the round-trip check does not count the rows of a dropped rule" {
                        let pass = rowsWithoutLimits |> Analyze.runPass (load [||] >> fst) "dropped"

                        pass.SurvivingDataCount |> Expect.equal "no row counts" 0
                    }

                    test "a kept rule reaches a patient with a weight through the filter" {
                        let rules, _ = rowsWithoutLimits |> load [| limitsBoth |]

                        { Filter.doseFilter with PatientData = patient (Some 5000N) }
                        |> PrescriptionRule.filter (fun _ -> false) rules [| limitsBoth |] [||] [||] ivRouteMapping
                        |> Result.map Array.length
                        |> Expect.equal "one prescription rule" (Ok 1)
                    }

                    test "a kept rule does not reach a patient without a weight" {
                        let rules, _ = rowsWithoutLimits |> load [| limitsBoth |]

                        { Filter.doseFilter with PatientData = patient None }
                        |> PrescriptionRule.filter (fun _ -> false) rules [| limitsBoth |] [||] [||] ivRouteMapping
                        |> Result.map Array.length
                        |> Expect.equal "no prescription rule" (Ok 0)
                    }
                ]


    /// A dose rule and a solution rule whose ranges for a component no order can meet.
    module ConflictingLimitTests =

        let mLPerKg = mL |> ValueUnit.per kg


        /// A range in the unit, each bound optional and inclusive.
        let optRange u min max =
            RuleCheckTests.bounds
                (min |> Option.map (ValueUnit.singleWithUnit u >> Limit.inclusive))
                (max |> Option.map (ValueUnit.singleWithUnit u >> Limit.inclusive))


        let fraction = RuleCheckTests.fraction


        /// Samenstelling C, day 2, with a dose per kg for the component.
        let doseRule doseMin doseMax =
            { RuleCheckTests.ivDoseRule "Samenstelling C" (Solution "vloeistof") [||] with
                Indication = "Standaard Totale Parenterale Voeding"
                PatientCategory = PatientCategory.empty
                DoseType = Timed "dag 2"
                AdjustUnit = Some kg
                ComponentLimits =
                    [|
                        {
                            Name = "Samenstelling C"
                            ProductIds = [||]
                            Limit =
                                { DoseLimit.limit with
                                    DoseLimitTarget = ComponentLimitTarget "Samenstelling C"
                                    DoseUnit = mL
                                    AdjustUnit = Some kg
                                    QuantityAdjust = optRange mLPerKg doseMin doseMax
                                }
                                |> Some
                            Products = [||]
                            SubstanceLimits = [||]
                        }
                    |]
            }


        /// The solution rule of Samenstelling C, day 2, with a range per kg for the component and a
        /// dose fraction.
        let solutionRule prepMin prepMax doseFraction =
            { RuleCheckTests.solutionRule "Samenstelling C" MinMax.empty with
                Indication = Some "Standaard Totale Parenterale Voeding"
                DoseType = Timed "dag 2"
                // the limits per kg need the adjust unit kg, as the sheet gives it, and the dose rule per kg
                // then can meet the rule
                AdjustUnit = Some kg
                SolutionLimit = { SolutionRule.SolutionLimit.empty with DoseFraction = doseFraction }
                DilutionLimits =
                    [|
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Component "Samenstelling C") with
                            QuantityAdjust = optRange mLPerKg prepMin prepMax
                        }
                    |]
            }


        let exactlyOne = fraction (Some 1N) (Some 1N)
        let atMostOne = fraction None (Some 1N)


        let times n = n |> ValueUnit.singleWithUnit Units.Count.times
        let incl n = n |> times |> Limit.inclusive |> Some
        let excl n = n |> times |> Limit.exclusive |> Some


        /// The dose count range of a solution rule with the dose fraction.
        let countOf doseFraction =
            { solutionRule None None doseFraction with DilutionLimits = [||] }
            |> SolutionRule.doseCountRange


        let warnings dr solRule =
            [| solRule |]
            |> SolutionRule.conflictingLimits RuleCheckTests.ivRouteMapping [| dr |]


        let mmol = Units.Molar.milliMole
        let mmolPerKg = mmol |> ValueUnit.per kg


        /// A natrium limit of a dose rule, with the dose quantity and the dose quantity per kg.
        let natriumDose qty qtyAdj =
            { DoseLimit.limit with
                DoseLimitTarget = SubstanceLimitTarget "natrium"
                DoseUnit = mmol
                AdjustUnit = Some kg
                Quantity = qty
                QuantityAdjust = qtyAdj
            }


        /// Samenstelling C, day 2, with the substance limits on the component and no component limit.
        let substanceDoseRule substanceLimits =
            let dr = doseRule None None

            { dr with
                ComponentLimits =
                    dr.ComponentLimits
                    |> Array.map (fun cl ->
                        { cl with
                            Limit = None
                            SubstanceLimits = substanceLimits
                        }
                    )
            }


        /// Samenstelling C, day 2, with a natrium dose per kg from doseMin to doseMax.
        let natriumPerKg doseMin doseMax =
            substanceDoseRule [| natriumDose MinMax.empty (optRange mmolPerKg doseMin doseMax) |]


        /// A dilution limit per kg of the substance.
        let substancePrep name prepMin prepMax =
            { SolutionRule.DilutionLimit.create (DilutionTarget.Substance name) with
                QuantityAdjust = optRange mmolPerKg prepMin prepMax
            }


        /// The solution rule of Samenstelling C, day 2, with the dilution limits and a dose fraction.
        let substanceRule dilutionLimits doseFraction =
            { solutionRule None None doseFraction with DilutionLimits = dilutionLimits }


        let tests =
            testList
                "a dose rule and a solution rule that no order can meet"
                [
                    test "the production rule of Samenstelling C, day 2, cuts the range but gives no warning" {
                        solutionRule (Some 18N) (Some 22N) exactlyOne
                        |> warnings (doseRule None (Some 20N))
                        |> Expect.isEmpty "the ranges overlap"
                    }

                    test "a dose maximum below the preparation minimum warns with a dose count of 1" {
                        solutionRule (Some 18N) (Some 22N) exactlyOne
                        |> warnings (doseRule None (Some 10N))
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a dose minimum above the preparation maximum warns with a dose count of 1" {
                        solutionRule (Some 18N) (Some 22N) exactlyOne
                        |> warnings (doseRule (Some 25N) None)
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a partial dose meets a dose maximum below the preparation, so no warning" {
                        // 10 mL/kg in the preparation and at most 5 per dose: a dose count of 2 meets both
                        solutionRule (Some 10N) (Some 10N) atMostOne
                        |> warnings (doseRule None (Some 5N))
                        |> Expect.isEmpty "a dose count of 2"
                    }

                    test "a dose minimum above the preparation maximum warns also with a partial dose" {
                        solutionRule (Some 18N) (Some 22N) atMostOne
                        |> warnings (doseRule (Some 25N) None)
                        |> Expect.hasLength "the dose is never more than the preparation" 1
                    }

                    test "a dose count of 1 to 2 warns when half the preparation minimum is above the dose maximum" {
                        let oneOrTwo = fraction (Some(1N / 2N)) (Some 1N)

                        solutionRule (Some 18N) (Some 22N) oneOrTwo
                        |> warnings (doseRule None (Some 5N))
                        |> Expect.hasLength "18 / 2 is above 5" 1

                        solutionRule (Some 18N) (Some 22N) oneOrTwo
                        |> warnings (doseRule None (Some 10N))
                        |> Expect.isEmpty "18 / 2 is below 10"
                    }

                    test "without a dose fraction the dose count is 1" {
                        solutionRule (Some 18N) (Some 22N) MinMax.empty
                        |> warnings (doseRule None (Some 10N))
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a quantity is not compared with a quantity per kg" {
                        let dr = doseRule None None

                        let absolute =
                            { dr with
                                ComponentLimits =
                                    dr.ComponentLimits
                                    |> Array.map (fun cl ->
                                        { cl with
                                            Limit =
                                                cl.Limit
                                                |> Option.map (fun l ->
                                                    { l with Quantity = optRange mL None (Some 1N) }
                                                )
                                        }
                                    )
                            }

                        solutionRule (Some 18N) (Some 22N) exactlyOne
                        |> warnings absolute
                        |> Expect.isEmpty "no comparison"
                    }

                    test "a solution rule of another generic is not compared" {
                        { solutionRule (Some 18N) (Some 22N) exactlyOne with Generic = "Samenstelling D" }
                        |> warnings (doseRule None (Some 10N))
                        |> Expect.isEmpty "does not apply"
                    }

                    test "the warning names both ranges with min. and max." {
                        let ws =
                            solutionRule (Some 18N) (Some 22N) exactlyOne
                            |> warnings (doseRule None (Some 10N))

                        match ws with
                        | [ Warning c ] ->
                            c.Kind |> Expect.equal "the kind" MessageKind.DoseOutsidePreparation

                            c.Detail
                            |> Expect.stringContains "the dose range" "the dose quantity per kg max. 10"

                            c.Detail
                            |> Expect.stringContains "the preparation range" "in the preparation 18 - 22"
                        | ws -> failtest $"expected one warning, got %A{ws}"
                    }

                    testList
                        "a substance dose and a substance dilution limit"
                        [
                            test "a dose range that overlaps the preparation range gives no warning" {
                                substanceRule [| substancePrep "natrium" (Some 2N) (Some 4N) |] exactlyOne
                                |> warnings (natriumPerKg None (Some 3N))
                                |> Expect.isEmpty "the ranges overlap"
                            }

                            test "a dose maximum below the preparation minimum warns with a dose count of 1" {
                                substanceRule [| substancePrep "natrium" (Some 2N) (Some 4N) |] exactlyOne
                                |> warnings (natriumPerKg None (Some 1N))
                                |> Expect.hasLength "one warning" 1
                            }

                            test "a dose minimum above the preparation maximum warns with a dose count of 1" {
                                substanceRule [| substancePrep "natrium" (Some 2N) (Some 4N) |] exactlyOne
                                |> warnings (natriumPerKg (Some 5N) None)
                                |> Expect.hasLength "one warning" 1
                            }

                            test "a partial dose meets a dose maximum below the preparation, so no warning" {
                                // 4 mmol/kg in the preparation and at most 2 per dose: a dose count of 2 meets both
                                substanceRule [| substancePrep "natrium" (Some 4N) (Some 4N) |] atMostOne
                                |> warnings (natriumPerKg None (Some 2N))
                                |> Expect.isEmpty "a dose count of 2"
                            }

                            test "a dose quantity is compared with a quantity in the preparation" {
                                let dr = substanceDoseRule [| natriumDose (optRange mmol None (Some 1N)) MinMax.empty |]

                                let prep =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Quantity = optRange mmol (Some 5N) None
                                    }

                                substanceRule [| prep |] exactlyOne
                                |> warnings dr
                                |> Expect.hasLength "1 mmol is below 5 mmol" 1
                            }

                            test "substance names are compared without regard to case" {
                                substanceRule [| substancePrep "Natrium" (Some 2N) (Some 4N) |] exactlyOne
                                |> warnings (natriumPerKg None (Some 1N))
                                |> Expect.hasLength "one warning" 1
                            }

                            test "a dilution limit of another substance is not compared" {
                                substanceRule [| substancePrep "kalium" (Some 2N) (Some 4N) |] exactlyOne
                                |> warnings (natriumPerKg None (Some 1N))
                                |> Expect.isEmpty "no comparison"
                            }

                            test "a component dilution limit of the same name is not compared with a substance dose" {
                                let prep =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Component "natrium") with
                                        QuantityAdjust = optRange mmolPerKg (Some 2N) (Some 4N)
                                    }

                                substanceRule [| prep |] exactlyOne
                                |> warnings (natriumPerKg None (Some 1N))
                                |> Expect.isEmpty "no comparison"
                            }

                            test "a substance dilution limit with only a concentration is not compared" {
                                let prep =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Concentration = optRange (mmol |> ValueUnit.per mL) (Some 1N) None
                                    }

                                substanceRule [| prep |] exactlyOne
                                |> warnings (natriumPerKg None (Some 1N))
                                |> Expect.isEmpty "no comparison"
                            }

                            test "the warning names the substance and both ranges" {
                                let ws =
                                    substanceRule [| substancePrep "natrium" (Some 2N) (Some 4N) |] exactlyOne
                                    |> warnings (natriumPerKg None (Some 1N))

                                match ws with
                                | [ Warning c ] ->
                                    c.Kind |> Expect.equal "the kind" MessageKind.DoseOutsidePreparation
                                    c.Subject |> List.last |> Expect.equal "the substance" "natrium"

                                    c.Detail
                                    |> Expect.stringContains "the dose range" "the dose quantity per kg max. 1"

                                    c.Detail
                                    |> Expect.stringContains "the preparation range" "in the preparation 2 - 4"
                                | ws -> failtest $"expected one warning, got %A{ws}"
                            }

                            test "a component limit and a substance limit that both contradict give two warnings" {
                                let dr = doseRule None (Some 10N)

                                let dr =
                                    { dr with
                                        ComponentLimits =
                                            dr.ComponentLimits
                                            |> Array.map (fun cl ->
                                                { cl with
                                                    SubstanceLimits =
                                                        [|
                                                            natriumDose
                                                                MinMax.empty
                                                                (optRange mmolPerKg None (Some 1N))
                                                        |]
                                                }
                                            )
                                    }

                                let solRule = solutionRule (Some 18N) (Some 22N) exactlyOne

                                { solRule with
                                    DilutionLimits =
                                        Array.append
                                            solRule.DilutionLimits
                                            [| substancePrep "natrium" (Some 2N) (Some 4N) |]
                                }
                                |> warnings dr
                                |> List.map (
                                    function
                                    | Warning c -> c.Subject |> List.last
                                    | m -> $"%A{m}"
                                )
                                |> Expect.equal "the component and the substance" [ "Samenstelling C"; "natrium" ]
                            }
                        ]

                    testList
                        "doseCountRange"
                        [
                            test "0.5 to 0.5, half the preparation, is a dose count of exactly 2" {
                                RuleCheckTests.bounds (incl (1N / 2N)) (incl (1N / 2N))
                                |> countOf
                                |> Expect.equal "exactly 2" (RuleCheckTests.bounds (incl 2N) (incl 2N))
                            }

                            test "2 to 2, twice the preparation, is a dose count of exactly 1/2" {
                                RuleCheckTests.bounds (incl 2N) (incl 2N)
                                |> countOf
                                |> Expect.equal "exactly 1/2" (RuleCheckTests.bounds (incl (1N / 2N)) (incl (1N / 2N)))
                            }

                            test "1 to 1 is a dose count of exactly 1" {
                                RuleCheckTests.bounds (incl 1N) (incl 1N)
                                |> countOf
                                |> Expect.equal "exactly 1" (RuleCheckTests.bounds (incl 1N) (incl 1N))
                            }

                            test "an empty minimum and a maximum of 1 is a dose count of at least 1 without a maximum" {
                                RuleCheckTests.bounds None (incl 1N)
                                |> countOf
                                |> Expect.equal "at least 1" (RuleCheckTests.bounds (incl 1N) None)
                            }

                            test "0.25 to 0.5 is a dose count of 2 to 4" {
                                RuleCheckTests.bounds (incl (1N / 4N)) (incl (1N / 2N))
                                |> countOf
                                |> Expect.equal "2 to 4" (RuleCheckTests.bounds (incl 2N) (incl 4N))
                            }

                            test "an exclusive limit stays exclusive on the other side" {
                                RuleCheckTests.bounds (excl (1N / 4N)) (incl (1N / 2N))
                                |> countOf
                                |> Expect.equal "2 to below 4" (RuleCheckTests.bounds (incl 2N) (excl 4N))
                            }

                            test "empty columns are an empty dose count" {
                                MinMax.empty |> countOf |> Expect.equal "empty" MinMax.empty
                            }

                            test "a minimum of 0.5 and an empty maximum is a dose count of 1 to 2" {
                                RuleCheckTests.bounds (incl (1N / 2N)) None
                                |> countOf
                                |> Expect.equal "1 to 2" (RuleCheckTests.bounds (incl 1N) (incl 2N))
                            }

                            test "an empty minimum and a maximum of 0.5 is a dose count of at least 2" {
                                RuleCheckTests.bounds None (incl (1N / 2N))
                                |> countOf
                                |> Expect.equal "at least 2" (RuleCheckTests.bounds (incl 2N) None)
                            }

                            test "a minimum of 0 gives no maximum" {
                                RuleCheckTests.bounds (incl 0N) (incl 1N)
                                |> countOf
                                |> Expect.equal "at least 1" (RuleCheckTests.bounds (incl 1N) None)
                            }

                            test "a maximum of 0 counts as empty, so the dose count is at least 1" {
                                RuleCheckTests.bounds (incl (1N / 2N)) (incl 0N)
                                |> countOf
                                |> Expect.equal "1 to 2" (RuleCheckTests.bounds (incl 1N) (incl 2N))
                            }

                            test "both 0 are an empty dose count" {
                                RuleCheckTests.bounds (incl 0N) (incl 0N)
                                |> countOf
                                |> Expect.equal "empty" MinMax.empty
                            }

                            test "a minimum of 2 and an empty maximum is a dose count of at most 1/2 without a minimum" {
                                RuleCheckTests.bounds (incl 2N) None
                                |> countOf
                                |> Expect.equal "at most 1/2" (RuleCheckTests.bounds None (incl (1N / 2N)))
                            }

                            test "a minimum of 1 and an empty maximum is a dose count of exactly 1" {
                                RuleCheckTests.bounds (incl 1N) None
                                |> countOf
                                |> Expect.equal "exactly 1" (RuleCheckTests.bounds (incl 1N) (incl 1N))
                            }

                            // the minimum comes from the default of 1 and the maximum from 1 / 0.5
                            test "both limits of the dose count have the unit times" {
                                let count = RuleCheckTests.bounds (incl (1N / 2N)) None |> countOf
                                let unitOf = Option.map (Limit.getValueUnit >> ValueUnit.getUnit)

                                (count.Min |> unitOf, count.Max |> unitOf)
                                |> Expect.equal "times" (Some Units.Count.times, Some Units.Count.times)
                            }
                        ]
                ]


    module RepeatedTargetTests =

        let dilutionLimit target =
            { SolutionRule.DilutionLimit.create target with
                Concentration = RuleCheckTests.range RuleCheckTests.mgPerMl 0N 5N
            }


        let solutionRule generic limits =
            { RuleCheckTests.solutionRule generic MinMax.empty with DilutionLimits = limits }


        let warningTexts rules =
            rules |> SolutionRule.repeatedTargets |> List.map RuleCheckTests.warningText


        let tests =
            testList
                "a solution rule with more than one dilution limit for the same target"
                [
                    test "two limits for the same substance give one warning" {
                        [|
                            solutionRule
                                "erytromycine"
                                [|
                                    dilutionLimit (DilutionTarget.Substance "erytromycine")
                                    dilutionLimit (DilutionTarget.Substance "erytromycine")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.equal
                            "one warning"
                            [
                                "Solution rules with more than one dilution limit, an order takes the first: "
                                + "erytromycine, INTRAVENEUS: 2 dilution limits for the substance erytromycine"
                            ]
                    }

                    test "two limits for the same component give one warning" {
                        [|
                            solutionRule
                                "Samenstelling C"
                                [|
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.hasLength "one warning" 1
                    }

                    test "three limits for the same target give one warning that counts three" {
                        [|
                            solutionRule
                                "erytromycine"
                                [|
                                    for _ in 1..3 do
                                        dilutionLimit (DilutionTarget.Substance "erytromycine")
                                |]
                        |]
                        |> warningTexts
                        |> List.exactlyOne
                        |> Expect.stringContains "three" "3 dilution limits"
                    }

                    test "names that differ only in case are the same target" {
                        [|
                            solutionRule
                                "Samenstelling C"
                                [|
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                    dilutionLimit (DilutionTarget.Component "NACL 3%")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.hasLength "one warning" 1
                    }

                    test "a component and a substance with the same name are different targets" {
                        [|
                            solutionRule
                                "kaliumchloride"
                                [|
                                    dilutionLimit (DilutionTarget.Component "kaliumchloride")
                                    dilutionLimit (DilutionTarget.Substance "kaliumchloride")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.isEmpty "no warning"
                    }

                    test "limits for different targets give no warning" {
                        [|
                            solutionRule
                                "Samenstelling C"
                                [|
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                    dilutionLimit (DilutionTarget.Component "KCl 7,4%")
                                    dilutionLimit (DilutionTarget.Substance "natrium")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.isEmpty "no warning"
                    }

                    test "one limit each in two solution rules gives no warning" {
                        [|
                            solutionRule "erytromycine" [| dilutionLimit (DilutionTarget.Substance "erytromycine") |]
                            { solutionRule "erytromycine" [| dilutionLimit (DilutionTarget.Substance "erytromycine") |] with
                                SolutionLimit =
                                    { SolutionRule.SolutionLimit.empty with
                                        Volume = RuleCheckTests.range Units.Volume.milliLiter 5N 10N
                                    }
                            }
                        |]
                        |> warningTexts
                        |> Expect.isEmpty "no warning"
                    }

                    test "a repeated component and a repeated substance in one rule give two warnings" {
                        [|
                            solutionRule
                                "Samenstelling C"
                                [|
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                    dilutionLimit (DilutionTarget.Substance "natrium")
                                    dilutionLimit (DilutionTarget.Component "NaCl 3%")
                                    dilutionLimit (DilutionTarget.Substance "natrium")
                                |]
                        |]
                        |> warningTexts
                        |> Expect.hasLength "two warnings" 2
                    }
                ]


    module SolutionRuleAdjustUnitTests =

        module ColumnContract = DoseRuleToDataTests.ColumnContract


        /// A solution rule row with the adjust unit cell, a volume per adjust and a quantity per adjust.
        let adjustRow cell =
            { RuleCheckTests.solutionRow "gen" [] with
                AdjustUnit = cell
                MaxVolAdj = Some 10N
                MaxQtyAdj = Some 5N
            }


        /// The units of the maximum volume per adjust and the maximum quantity per adjust of a solution rule.
        let unitsPerAdjust (solRule: SolutionRule) =
            [
                solRule.SolutionLimit.VolumeAdjust.Max
                yield! solRule.DilutionLimits |> Array.map _.QuantityAdjust.Max
            ]
            |> List.map (Option.map (Limit.getValueUnit >> ValueUnit.getUnit))


        /// Maps the rows into solution rules.
        let rules rows = rows |> SolutionRule.map [||] [||] [||]


        let tests =
            testList
                "the AdjustUnit of a solution rule"
                [
                    test "parseSolutionRuleData reads the AdjustUnit column" {
                        let _, columns, _, overrides, _ =
                            ColumnContract.sheets
                            |> List.find (fun (name, _, _, _, _) -> name = "SolutionRules")

                        columns
                        |> ColumnContract.mkSheet (("AdjustUnit", "kg") :: overrides)
                        |> SolutionRule.parseSolutionRuleData
                        |> Result.map (Array.map _.AdjustUnit)
                        |> Expect.equal "the cell is read" (Ok [| "kg" |])
                    }

                    testList
                        "map"
                        [
                            for cell, expected in
                                [ "kg", Some Units.Weight.kiloGram; "m2", Some Units.BSA.m2; "", None ] do
                                test $"the adjust unit cell '%s{cell}' gives %A{expected}" {
                                    [| adjustRow cell |]
                                    |> rules
                                    |> Result.map (Array.map _.AdjustUnit)
                                    |> Expect.equal "the rule has the adjust unit" (Ok [| expected |])
                                }

                            for cell, adj in [ "kg", Units.Weight.kiloGram; "m2", Units.BSA.m2 ] do
                                test
                                    $"the limits per adjust of a rule with the adjust unit cell '%s{cell}' are per %s{cell}" {
                                    [| adjustRow cell |]
                                    |> rules
                                    |> Result.map (Array.map unitsPerAdjust)
                                    |> Expect.equal
                                        "mL and mg per adjust unit"
                                        (Ok
                                            [|
                                                [
                                                    Some(Units.Volume.milliLiter |> ValueUnit.per adj)
                                                    Some(Units.Mass.milliGram |> ValueUnit.per adj)
                                                ]
                                            |])
                                }

                            test "a rule without an adjust unit has no limits per adjust" {
                                [| adjustRow "" |]
                                |> rules
                                |> Result.map (Array.map unitsPerAdjust)
                                |> Expect.equal "no limits per adjust" (Ok [| [ None; None ] |])
                            }

                            test "the rows of one rule with the same adjust unit give one rule" {
                                [| adjustRow "kg"; adjustRow "kg" |]
                                |> rules
                                |> Result.map Array.length
                                |> Expect.equal "one rule" (Ok 1)
                            }

                            test "the rows of one rule with different adjust units give two rules" {
                                [| adjustRow "kg"; adjustRow "" |]
                                |> rules
                                |> Result.map Array.length
                                |> Expect.equal "two rules" (Ok 2)
                            }
                        ]
                ]


    module SolutionRuleRangeTests =

        module Fixtures = DoseRuleRoundtripTests


        let private doseRules =
            lazy
                (DoseRuleLoader.fromData Fixtures.rm.Value [||] Fixtures.prods.Value [||] Fixtures.data.Value
                 |> fst)


        /// A solution rule row for amoxicillin IV with a concentration of 1/10 to 1/2 mg/mL.
        let private row = RuleCheckTests.solutionRow "amoxicilline" []


        let private isAmox route (dr: DoseRule) =
            dr.Generic |> Generic.genericName = "amoxicilline" && dr.Route = route


        let private reasons rows =
            match rows |> SolutionRule.refused [||] [||] [||] with
            | Ok refused -> refused |> Array.map snd
            | Error msgs -> failtest $"%A{msgs}"


        let private mapped rows =
            rows |> SolutionRule.map [||] [||] [||] |> Result.map Array.length


        let private refusedMessage n =
            List.filter (
                function
                | Warning w -> w.Detail.Contains $"%i{n} dose rules of amoxicilline are left out with it"
                | _ -> false
            )


        let tests =
            testList
                "Solution rule ranges"
                [
                    for name, row, expected in
                        [
                            ("a negative value in the age",
                             { row with MinAge = Some -1N },
                             "the rule has the negative value -1 in MinAge")
                            ("a Max of 0 in the weight",
                             { row with MaxWeight = Some 0N },
                             "the rule has the value 0 in MaxWeight")
                            ("a Min above the Max in the gestational age",
                             { row with
                                 MinGestAge = Some 200N
                                 MaxGestAge = Some 100N
                             },
                             "the rule has MinGestAge 200 greater than MaxGestAge 100")
                            ("a Max of 0 in the dose",
                             { row with MaxDose = Some 0N },
                             "the rule has the value 0 in MaxDose")
                            ("a negative value in the volume",
                             { row with MinVol = Some -1N },
                             "the rule has the negative value -1 in MinVol")
                            ("a Max of 0 in the volume per adjust",
                             { row with MaxVolAdj = Some 0N },
                             "the rule has the value 0 in MaxVolAdj")
                            ("a Min above the Max in the dose fraction",
                             { row with
                                 MinPerc = Some 2N
                                 MaxPerc = Some 1N
                             },
                             "the rule has MinPerc 2 greater than MaxPerc 1")
                            ("a Max of 0 in the drip rate",
                             { row with MaxDrip = Some 0N },
                             "the rule has the value 0 in MaxDrip")
                            ("a negative value in Volumes",
                             { row with Volumes = [| -5N; 50N |] },
                             "the rule has the negative value -5 in Volumes")
                            ("a Max of 0 in the quantity",
                             { row with MaxQty = Some 0N },
                             "the row for amoxicilline has the value 0 in MaxQty")
                            ("a negative value in the quantity per adjust",
                             { row with MinQtyAdj = Some -1N },
                             "the row for amoxicilline has the negative value -1 in MinQtyAdj")
                            ("a Min above the Max in the concentration",
                             { row with MinConc = Some 1N },
                             "the row for amoxicilline has MinConc 1 greater than MaxConc 1/2")
                            ("a negative value in Quantities",
                             { row with Quantities = [| -1N; 2N |] },
                             "the row for amoxicilline has the negative value -1 in Quantities")
                        ] do
                        test $"a solution rule with %s{name} is refused, with its reason" {
                            [| row |] |> reasons |> Expect.equal "refused" [| [ expected ] |]
                            [| row |] |> mapped |> Expect.equal "not mapped" (Ok 0)
                        }

                    test "a dilution limit problem is checked for each row of a rule" {
                        [|
                            row
                            { row with
                                Substance = "other"
                                MinConc = None
                                MaxConc = Some 0N
                            }
                        |]
                        |> reasons
                        |> Expect.equal "refused" [| [ "the row for other has the value 0 in MaxConc" ] |]
                    }

                    test "a rule range that every row shares gives a single reason" {
                        let row = { row with MaxVol = Some 0N }

                        [| row; { row with Substance = "other" } |]
                        |> reasons
                        |> Expect.equal "one reason" [| [ "the rule has the value 0 in MaxVol" ] |]
                    }

                    test "a refused rule leaves the other rules of the sheet" {
                        [| { row with MaxVol = Some 0N }; { row with Route = "ORAAL" } |]
                        |> mapped
                        |> Expect.equal "the other rule is mapped" (Ok 1)
                    }

                    for name, row in
                        [
                            "a Min of 0", { row with MinConc = Some 0N }
                            "a Min equal to the Max", { row with MinConc = Some(1N / 2N) }
                            "a Min of 0 in the volume", { row with MinVol = Some 0N }
                        ] do
                        test $"a solution rule with %s{name} loads" {
                            [| row |] |> reasons |> Expect.isEmpty "not refused"
                            [| row |] |> mapped |> Expect.equal "mapped" (Ok 1)
                        }

                    test "a refused solution rule leaves out the dose rules it applies to, with one message" {
                        let refused =
                            match
                                [| { row with MaxConc = Some 0N } |]
                                |> SolutionRule.refused Fixtures.rm.Value [||] [||]
                            with
                            | Ok refused -> refused
                            | Error msgs -> failtest $"%A{msgs}"

                        let n = doseRules.Value |> Array.filter (isAmox "INTRAVENEUS") |> Array.length
                        n > 0 |> Expect.isTrue "the demo has amoxicillin IV"

                        let kept, msgs = doseRules.Value |> SolutionRule.withoutRefused Fixtures.rm.Value refused

                        kept
                        |> Array.exists (isAmox "INTRAVENEUS")
                        |> Expect.isFalse "amoxicillin IV is left out"
                        kept |> Array.exists (isAmox "ORAAL") |> Expect.isTrue "amoxicillin oral loads"
                        msgs |> refusedMessage n |> List.length |> Expect.equal "one message" 1
                    }

                    test "a refused solution rule leaves out the dose rules of its department in other capitals" {
                        let refused =
                            match
                                [|
                                    { row with
                                        MaxConc = Some 0N
                                        Department = Some " ick "
                                    }
                                |]
                                |> SolutionRule.refused Fixtures.rm.Value [||] [||]
                            with
                            | Ok refused -> refused
                            | Error msgs -> failtest $"%A{msgs}"

                        let withDepartment dep (dr: DoseRule) =
                            { dr with PatientCategory = { dr.PatientCategory with Department = Some dep } }

                        let amoxIV = doseRules.Value |> Array.filter (isAmox "INTRAVENEUS")

                        let kept, _ =
                            [|
                                yield! amoxIV |> Array.map (withDepartment "ICK")
                                yield! amoxIV |> Array.map (withDepartment "NICU")
                            |]
                            |> SolutionRule.withoutRefused Fixtures.rm.Value refused

                        kept
                        |> Array.map _.PatientCategory.Department
                        |> Array.distinct
                        |> Expect.equal "only the other department is kept" [| Some "NICU" |]
                    }
                ]


    module FormRouteRangeTests =

        open Informedica.Utils.Lib
        open Informedica.GenForm.Lib.Resources


        module Fixtures = DoseRuleRoundtripTests

        module CC = DoseRuleToDataTests.ColumnContract


        let private noLogger = Informedica.Logging.Lib.Logging.noOp


        let private doseRules =
            lazy
                (DoseRuleLoader.fromData Fixtures.rm.Value [||] Fixtures.prods.Value [||] Fixtures.data.Value
                 |> fst)


        let private mg = Units.Mass.milliGram
        let private mgPerKg = mg |> ValueUnit.per Units.Weight.kiloGram
        let private mgOf v = Some(v |> ValueUnit.singleWithUnit mg)
        let private mgPerKgOf v = Some(v |> ValueUnit.singleWithUnit mgPerKg)


        let private isOf route form (dr: DoseRule) =
            dr.Route = route && dr.Generic.Form |> PharmaceuticalForm.toString = form


        let private productCount (dr: DoseRule) = dr.ComponentLimits |> Array.collect _.Products |> Array.length


        /// The form unit of the products of the oral tablet dose rules of the demo: stuk.
        let private piece =
            lazy
                (doseRules.Value
                 |> Array.filter (isOf "ORAAL" "tablet")
                 |> Array.collect (_.ComponentLimits >> Array.collect _.Products)
                 |> Array.map _.FormUnit
                 |> Array.distinct
                 |> Array.exactlyOne)


        /// A form route for an oral tablet in stuk, with a dose of 1 to 2 mg.
        let private formRoute: FormRoute =
            {
                Route = "ORAAL"
                Form = "tablet"
                Unit = NoUnit
                DoseUnit = mg
                MinDoseQty = mgOf 1N
                MaxDoseQty = mgOf 2N
                MinDoseQtyPerKg = None
                MaxDoseQtyPerKg = None
                Divisibility = None
                Timed = false
                Reconstitute = false
                IsSolution = false
                Totals = false
            }


        let private tablet () = { formRoute with Unit = piece.Value }


        /// Parses one form route with the given cells and returns its refusals.
        let private parsedRefusals cells =
            [
                "Route"
                "Form"
                "Unit"
                "DoseUnit"
                "MinDoseQty"
                "MaxDoseQty"
                "MinDoseQtyKg"
                "MaxDoseQtyKg"
                "Divisible"
                "Timed"
                "Reconstitute"
                "IsSolution"
                "Totals"
            ]
            |> CC.mkSheet cells
            |> Mapping.parseSheet (Mapping.formRouteRow CC.unitMappingFixture)
            |> Result.map (Array.map Mapping.formRouteRefusals)


        let private leftOut fr =
            doseRules.Value
            |> DoseRule.withoutRefusedFormRoutes Fixtures.rm.Value [| fr, [ "a reason" ] |]


        let tests =
            testList
                "Form route ranges"
                [
                    for name, fr, expected in
                        [
                            ("a negative value in the dose",
                             { formRoute with MinDoseQty = mgOf -1N },
                             "the form route has the negative value -1 in MinDoseQty")
                            ("a Max of 0 in the dose",
                             { formRoute with
                                 MinDoseQty = None
                                 MaxDoseQty = mgOf 0N
                             },
                             "the form route has the value 0 in MaxDoseQty")
                            ("a Min above the Max in the dose",
                             { formRoute with MinDoseQty = mgOf 3N },
                             "the form route has MinDoseQty 3 greater than MaxDoseQty 2")
                            ("a negative value in the dose per kg",
                             { formRoute with MaxDoseQtyPerKg = mgPerKgOf -1N },
                             "the form route has the negative value -1 in MaxDoseQtyKg")
                            ("a Max of 0 in the dose per kg",
                             { formRoute with MaxDoseQtyPerKg = mgPerKgOf 0N },
                             "the form route has the value 0 in MaxDoseQtyKg")
                            ("a Min above the Max in the dose per kg",
                             { formRoute with
                                 MinDoseQtyPerKg = mgPerKgOf (1N / 2N)
                                 MaxDoseQtyPerKg = mgPerKgOf (1N / 4N)
                             },
                             "the form route has MinDoseQtyKg 1/2 greater than MaxDoseQtyKg 1/4")
                        ] do
                        test $"a form route with %s{name} is refused, with its reason" {
                            fr |> Mapping.formRouteRefusals |> Expect.equal "refused" [ expected ]
                        }

                    for name, fr in
                        [
                            "a Min of 0", { formRoute with MinDoseQty = mgOf 0N }
                            "a Min equal to the Max", { formRoute with MinDoseQty = mgOf 2N }
                            "no limits",
                            { formRoute with
                                MinDoseQty = None
                                MaxDoseQty = None
                            }
                        ] do
                        test $"a form route with %s{name} loads" {
                            fr |> Mapping.formRouteRefusals |> Expect.isEmpty "not refused"
                        }

                    test "a parsed form route with a unit but without a dose unit and a bad limit is refused" {
                        [ "Route", "ORAAL"; "Form", "tablet"; "Unit", "mg"; "MaxDoseQty", "0" ]
                        |> parsedRefusals
                        |> Expect.equal "refused" (Ok [| [ "the form route has the value 0 in MaxDoseQty" ] |])
                    }

                    test "a parsed form route with a dose unit and a bad limit per kg is refused" {
                        [ "Route", "ORAAL"; "Form", "tablet"; "DoseUnit", "mg"; "MinDoseQtyKg", "-2" ]
                        |> parsedRefusals
                        |> Expect.equal
                            "refused"
                            (Ok [| [ "the form route has the negative value -2 in MinDoseQtyKg" ] |])
                    }

                    test "a parsed form route with a Min of 0 loads" {
                        [
                            "Route", "ORAAL"
                            "Form", "tablet"
                            "Unit", "mg"
                            "MinDoseQty", "0"
                            "MaxDoseQty", "1"
                        ]
                        |> parsedRefusals
                        |> Expect.equal "not refused" (Ok [| [] |])
                    }

                    test
                        "a refused form route leaves out the dose rules of its route, form and form unit, with one message" {
                        let n = doseRules.Value |> Array.filter (isOf "ORAAL" "tablet") |> Array.length
                        n > 0 |> Expect.isTrue "the demo has oral tablets"

                        let kept, msgs = leftOut (tablet ())

                        kept
                        |> Array.exists (isOf "ORAAL" "tablet")
                        |> Expect.isFalse "the oral tablets are left out"
                        kept |> Array.length |> Expect.equal "only those" (doseRules.Value.Length - n)

                        msgs
                        |> Expect.equal
                            "one message"
                            [
                                Warning(
                                    MessageContent.create
                                        MessageKind.FormRouteLeftOut
                                        [ "ORAAL"; "tablet"; "stuk" ]
                                        $"a reason; %i{n} dose rules are left out with it, until the sheet is fixed"
                                )
                            ]
                    }

                    test "a refused form route leaves the dose rules of another form" {
                        let kept, _ = leftOut (tablet ())

                        kept
                        |> Array.exists (isOf "ORAAL" "tablet met gereguleerde afgifte")
                        |> Expect.isTrue "the oral modified release tablets load"
                    }

                    test "a refused form route leaves the dose rules of another route" {
                        let kept, _ = leftOut { tablet () with Form = "zetpil" }

                        kept
                        |> Array.exists (isOf "RECTAAL" "zetpil")
                        |> Expect.isTrue "the suppositories load"
                    }

                    test "a refused form route in mL leaves every dose rule, also the tablets with several products" {
                        let tablets = doseRules.Value |> Array.filter (isOf "ORAAL" "tablet")

                        tablets
                        |> Array.exists (productCount >> (<) 1)
                        |> Expect.isTrue "the demo has oral tablets with several products"

                        piece.Value
                        |> Units.toStringEngShortWithoutGroup
                        |> Expect.equal "their form unit" "stuk"

                        let kept, _ = leftOut { tablet () with Unit = Units.Volume.milliLiter }

                        kept
                        |> Array.length
                        |> Expect.equal "every dose rule loads" doseRules.Value.Length
                    }

                    test "every oral tablet matches a form route in its form unit and none a form route in mL" {
                        let matches fr dr =
                            dr |> DoseRule.formRoutesOf Fixtures.rm.Value [| fr |] |> Array.isEmpty |> not

                        let tablets = doseRules.Value |> Array.filter (isOf "ORAAL" "tablet")

                        tablets
                        |> Array.forall (matches (tablet ()))
                        |> Expect.isTrue "every tablet matches stuk"

                        tablets
                        |> Array.exists (matches { tablet () with Unit = Units.Volume.milliLiter })
                        |> Expect.isFalse "no tablet matches mL"
                    }

                    test "a dose rule whose products have different form units matches a form route of any unit" {
                        // a tablet with several products, whose first component limit has at least one product
                        let dr =
                            doseRules.Value
                            |> Array.filter (isOf "ORAAL" "tablet")
                            |> Array.find (fun dr ->
                                productCount dr > 1 && dr.ComponentLimits[0].Products |> Array.isEmpty |> not
                            )

                        let inMl (p: ProductComponent) = { p with FormUnit = Units.Volume.milliLiter }

                        let mixed =
                            { dr with
                                ComponentLimits =
                                    dr.ComponentLimits
                                    |> Array.mapi (fun i cl ->
                                        if i > 0 then
                                            cl
                                        else
                                            { cl with
                                                Products =
                                                    cl.Products |> Array.mapi (fun j p -> if j = 0 then inMl p else p)
                                            }
                                    )
                            }

                        mixed
                        |> DoseRule.formRoutesOf Fixtures.rm.Value [| { tablet () with Unit = Units.Mass.gram } |]
                        |> Array.isEmpty
                        |> Expect.isFalse "matches a form route in gram"
                    }

                    test "an oral tablet with several products gets the form limit of the form route in stuk, not in mL" {
                        let inMl =
                            { tablet () with
                                Unit = Units.Volume.milliLiter
                                MinDoseQty = mgOf 3N
                                MaxDoseQty = mgOf 4N
                            }

                        doseRules.Value
                        |> Array.filter (isOf "ORAAL" "tablet")
                        |> Array.find (productCount >> (<) 1)
                        |> DoseRule.addFormLimits Fixtures.rm.Value [| tablet (); inMl |]
                        |> _.FormLimit
                        |> Option.map _.Quantity
                        |> Expect.equal
                            "the limits in stuk"
                            (Some
                                {
                                    Min = mgOf 1N |> Option.map Limit.Inclusive
                                    Max = mgOf 2N |> Option.map Limit.Inclusive
                                })
                    }

                    test "a refused form route leaves out no dose rule without a form" {
                        let kept, _ =
                            leftOut
                                { formRoute with
                                    Route = "INTRAVENEUS"
                                    Form = ""
                                }

                        kept
                        |> Array.exists (isOf "INTRAVENEUS" "")
                        |> Expect.isTrue "the dose rules without a form load"
                    }

                    test "through the registry a refused form route is gone from the form routes and the dose rules" {
                        let refused =
                            { tablet () with
                                MinDoseQty = None
                                MaxDoseQty = mgOf 0N
                            }
                        let valid = { tablet () with Form = "zetpil" }
                        let defaults = defaultRegistry noLogger (Workbook.Source.UrlId "")

                        let reg =
                            Map
                                [
                                    Keys.routeMappings.Name, ofResult (fun () -> Ok Fixtures.rm.Value)
                                    Keys.formRouteData.Name, ofResult (fun () -> Ok [| refused; valid |])
                                    Keys.products.Name, ofResult (fun () -> Ok Fixtures.prods.Value)
                                    Keys.doseRuleData.Name, ofResult (fun () -> Ok Fixtures.data.Value)
                                    Keys.solutionRules.Name, ofResult (fun () -> Ok([||]: SolutionRule[]))
                                    Keys.refusedSolutionRules.Name,
                                    ofResult (fun () -> Ok([||]: (SolutionRule * string list)[]))
                                    Keys.refusedRenalRules.Name,
                                    ofResult (fun () -> Ok([||]: (RenalRule * string list)[]))
                                    for key in
                                        [ Keys.formRoutes.Name; Keys.refusedFormRoutes.Name; Keys.doseRules.Name ] do
                                        key, defaults[key]
                                ]

                        let eng = LoadEngine reg
                        eng.ForceAll()

                        eng.Resolve Keys.formRoutes
                        |> Expect.equal "only the valid form route" [| valid |]

                        eng.Resolve Keys.refusedFormRoutes
                        |> Expect.equal
                            "the refused form route"
                            [| refused, [ "the form route has the value 0 in MaxDoseQty" ] |]

                        eng.Resolve Keys.doseRules
                        |> Array.exists (isOf "ORAAL" "tablet")
                        |> Expect.isFalse "no oral tablet dose rule"
                    }
                ]


    module SolutionRuleColumnTests =

        open Informedica.GenCore.Lib.Measures
        open Informedica.GenForm.Lib.Resources

        module Z = Informedica.ZIndex.Lib.Types

        module ColumnContract = DoseRuleToDataTests.ColumnContract


        /// Parses a SolutionRules sheet with one row that has the given cells.
        let parse cells =
            let _, columns, _, overrides, _ =
                ColumnContract.sheets
                |> List.find (fun (name, _, _, _, _) -> name = "SolutionRules")

            columns
            |> ColumnContract.mkSheet (cells @ overrides)
            |> SolutionRule.parseSolutionRuleData


        /// A solution rule row for morphine.
        let row = RuleCheckTests.solutionRow "morfine" []


        /// Maps the rows into solution rules; fails the test when the rows do not map.
        let rules rows =
            match rows |> SolutionRule.map [||] [||] [||] with
            | Ok rules -> rules
            | Error msgs -> failtest $"%A{msgs}"


        /// An intravenous product of the generic with the GPK and trade products with the HPKs.
        let product generic gpk hpks : ProductComponent =
            { ProductFilterTests.baseProd with
                GPK = gpk
                Generic = generic
                Routes = [| "INTRAVENEUS" |]
                TradeProducts = hpks |> List.map (fun hpk -> ProductFilterTests.trade hpk "" [])
            }


        /// The morphine products: GPK 1 with HPK 11, GPK 2 with HPKs 21 and 22.
        let morfineProducts = [| product "morfine" "1" [ "11" ]; product "morfine" "2" [ "21"; "22" ] |]


        /// A G-Standaard product of morphine with the GPK and trade products with the HPKs.
        let genPresProduct gpk hpks =
            let tradeProduct hpk : Z.TradeProduct =
                {
                    Id = hpk
                    Name = ""
                    Label = ""
                    Brand = ""
                    Company = ""
                    Denominator = 1
                    UnitWeight = 0.
                    Route = [||]
                    Substances = [||]
                    ConsumerProducts = [||]
                }

            let gp = ProductNameTests.genericProduct gpk "MORFINE" "MORFINE" "MORFINE" 10.

            { gp with
                PrescriptionProducts =
                    gp.PrescriptionProducts
                    |> Array.map (fun pp -> { pp with TradeProducts = hpks |> Array.map tradeProduct })
            }
            |> ProductNameTests.genPresProduct


        /// The G-Standaard products of morphine: GPK 1 with HPK 11, GPK 2 with HPKs 21 and 22.
        let morfineGenPresProducts = [| genPresProduct 1 [| 11 |]; genPresProduct 2 [| 21; 22 |] |]


        /// Maps the rows with the products into solution rules and returns the GPK and the HPKs of the products
        /// of each dilution limit.
        let productsOf products rows =
            match rows |> SolutionRule.map RuleCheckTests.ivRouteMapping [||] products with
            | Ok rules ->
                rules
                |> Array.collect _.DilutionLimits
                |> Array.map (
                    _.Products
                    >> Array.map (fun p -> p.GPK, p.TradeProducts |> List.map _.HPK)
                    >> Array.toList
                )
                |> Array.toList
            | Error msgs -> failtest $"%A{msgs}"


        /// Formulary products with the given generics.
        let formulary generics =
            generics
            |> List.map (fun g -> FormularyProductTests.parseOne [ "GPKODE", g; "Type", "medication"; "Generic", g ])
            |> List.toArray


        let tests =
            testList
                "the columns of a solution rule as a whole"
                [
                    testList
                        "parseSolutionRuleData"
                        [
                            test "reads the cells of a row" {
                                parse
                                    [
                                        "HPKs", "111; 222"
                                        "SourceText", "bron"
                                        "ShelfLife", "1440"
                                        "MinPh", "3.5"
                                        "MaxPh", "7"
                                        "CombY", "heparine| naloxon"
                                        "NonCombY", "amiodaron"
                                        "Notes", "tienvoudige verdunning"
                                        "PrepText", "oplossen in 10 mL"
                                        "AdminText", "over 30 min"
                                    ]
                                |> Result.map (
                                    Array.map (fun r ->
                                        (r.HPKs, r.SourceText, r.ShelfLife, r.MinPh, r.MaxPh),
                                        (r.CombY, r.NonCombY, r.Notes, r.PrepText, r.AdminText)
                                    )
                                )
                                |> Expect.equal
                                    "the values of the row"
                                    (Ok
                                        [|
                                            ([| "111"; "222" |], "bron", Some 1440N, Some 3.5m<pH>, Some 7m<pH>),
                                            ([ "heparine"; "naloxon" ],
                                             [ "amiodaron" ],
                                             "tienvoudige verdunning",
                                             "oplossen in 10 mL",
                                             "over 30 min")
                                        |])
                            }

                            test "empty cells give empty values" {
                                parse []
                                |> Result.map (
                                    Array.map (fun r ->
                                        (r.HPKs, r.SourceText, r.ShelfLife, r.MinPh, r.MaxPh),
                                        (r.CombY, r.NonCombY, r.Notes, r.PrepText, r.AdminText)
                                    )
                                )
                                |> Expect.equal
                                    "no values"
                                    (Ok [| ([||], "", None, None, None), ([], [], "", "", "") |])
                            }

                            test "reads the cell of the column ShelfTemp without the spaces around it" {
                                parse [ ("ShelfTemp", " koelkast ") ]
                                |> Result.map (Array.map _.ShelfTemp)
                                |> Expect.equal "the storage condition" (Ok [| "koelkast" |])
                            }

                            test "an empty cell of the column ShelfTemp gives no storage condition" {
                                parse []
                                |> Result.map (Array.map _.ShelfTemp)
                                |> Expect.equal "empty" (Ok [| "" |])
                            }

                            test "an empty cell of the column Diluents gives no diluents" {
                                parse []
                                |> Result.map (Array.map _.Diluents)
                                |> Expect.equal "no diluents" (Ok [| [] |])
                            }

                            test "reads the cell of the column GPKs" {
                                parse [ ("GPKs", "12345; 67890") ]
                                |> Result.map (Array.map _.GPKs)
                                |> Expect.equal "the GPKs of the row" (Ok [| [| "12345"; "67890" |] |])
                            }

                            test "reads the cell of the column Id as a cleaned hash" {
                                parse [ ("Id", " '0687555379E8 ") ]
                                |> Result.map (Array.map (_.Id >> HashId.toString))
                                |> Expect.equal "the id of the row" (Ok [| "0687555379e8" |])
                            }

                            test "an empty cell of the column Id gives an empty id" {
                                parse []
                                |> Result.map (Array.map _.Id)
                                |> Expect.equal "no id" (Ok [| HashId.empty |])
                            }

                            test "reads the cells of the columns RowId, RowNo and RuleId" {
                                parse [ "RowId", "aaaaaaaaaaaa"; "RowNo", "7"; "RuleId", "bbbbbbbbbbbb" ]
                                |> Result.map (
                                    Array.map (fun r ->
                                        r.RowId |> HashId.toString, r.RuleId |> HashId.toString, r.RowNo
                                    )
                                )
                                |> Expect.equal
                                    "the ids and the row number of the row"
                                    (Ok [| "aaaaaaaaaaaa", "bbbbbbbbbbbb", 7 |])
                            }

                            test "empty cells of the columns RowId, RowNo and RuleId give empty ids and the number 0" {
                                parse []
                                |> Result.map (Array.map (fun r -> r.RowId, r.RuleId, r.RowNo))
                                |> Expect.equal "no ids and the number 0" (Ok [| HashId.empty, HashId.empty, 0 |])
                            }
                        ]

                    testList
                        "map"
                        [
                            test "a rule has the values of its rows" {
                                let solRule =
                                    [|
                                        { row with
                                            GPKs = [| "12345" |]
                                            HPKs = [| "111" |]
                                            SourceText = "bron"
                                            ShelfLife = Some 1440N
                                            MinPh = Some 3m<pH>
                                            MaxPh = Some 7m<pH>
                                            CombY = [ "heparine" ]
                                            NonCombY = [ "amiodaron" ]
                                            Notes = "let op"
                                            PrepText = "oplossen in 10 mL"
                                            AdminText = "over 30 min"
                                        }
                                    |]
                                    |> rules
                                    |> Array.exactlyOne

                                solRule.GPKs |> Expect.equal "the GPKs" [| "12345" |]

                                (solRule.HPKs, solRule.SourceText, solRule.SameLine, solRule.NotSameLine)
                                |> Expect.equal
                                    "the products, the source text and the generics for the same line"
                                    ([| "111" |], "bron", [| "heparine" |], [| "amiodaron" |])

                                (solRule.Notes, solRule.PrepText, solRule.AdminText)
                                |> Expect.equal
                                    "the note, the preparation and the administration"
                                    ("let op", "oplossen in 10 mL", "over 30 min")

                                solRule.ShelfLife
                                |> Expect.equal
                                    "the shelf life in minutes"
                                    (Some(Units.Time.minute |> ValueUnit.singleWithValue 1440N))

                                (solRule.MinPh, solRule.MaxPh)
                                |> Expect.equal "the lowest and the highest pH" (Some 3m<pH>, Some 7m<pH>)
                            }

                            test "a rule has the storage condition of its rows" {
                                [| { row with ShelfTemp = "KT" } |]
                                |> rules
                                |> Array.exactlyOne
                                |> _.StorageCondition
                                |> Expect.equal "the storage condition" "KT"
                            }

                            test "another storage condition gives another rule id and row id" {
                                let ids r =
                                    [| r |] |> SolutionRule.setDataHashIds |> Array.map (fun r -> r.RuleId, r.RowId)

                                { row with ShelfTemp = "KT" } |> ids |> Expect.notEqual "other ids" (ids row)
                            }

                            test "a rule without a shelf life and a pH has none" {
                                let solRule = [| row |] |> rules |> Array.exactlyOne

                                (solRule.ShelfLife, solRule.MinPh, solRule.MaxPh)
                                |> Expect.equal "no shelf life and no pH" (None, None, None)
                            }
                        ]

                    testList
                        "the ids"
                        [
                            test "the rows of one rule give one rule with the RuleId of the rows" {
                                let data =
                                    [|
                                        { row with
                                            Component = "morfine"
                                            Substance = "morfine"
                                            MaxConc = Some 1N
                                        }
                                        { row with
                                            Component = "diluent"
                                            Unit = "mL"
                                            MinConc = Some(1N / 2N)
                                        }
                                    |]

                                data
                                |> rules
                                |> Array.map _.Id
                                |> Expect.equal
                                    "one rule with the RuleId"
                                    (data |> SolutionRule.setDataHashIds |> Array.map _.RuleId |> Array.distinct)
                            }

                            testList
                                "DataId"
                                [
                                    let diluents = [ "NaCl 0,9%"; "glucose 5%" ]

                                    let parenteral =
                                        [|
                                            RuleCheckTests.parenteral "NaCl 0,9%"
                                            RuleCheckTests.parenteral "glucose 5%"
                                        |]

                                    let morfineRow =
                                        { row with
                                            Diluents = diluents
                                            Component = "morfine"
                                            Substance = "morfine"
                                            MaxConc = Some 1N
                                        }

                                    let diluentRow =
                                        { row with
                                            Diluents = diluents
                                            Component = "diluent"
                                            Substance = ""
                                            Unit = "mL"
                                            MinConc = Some(1N / 2N)
                                        }

                                    // the ids of the rows as the data has them
                                    let dataIdOf (rows: SolutionRuleData[]) =
                                        let rows =
                                            rows
                                            |> Array.map SolutionRule.setDataId
                                            |> SolutionRule.setDataHashIds
                                            |> Array.toList

                                        rows
                                        |> List.map (fun r -> r.RowId, r.Id)
                                        |> RuleDataId.create rows.Head.RuleId None

                                    let dataIds parenteral rows =
                                        match rows |> SolutionRule.map [||] parenteral [||] with
                                        | Ok rules -> rules |> Array.map _.DataId
                                        | Error msgs -> failtest $"%A{msgs}"

                                    test "a rule of one row has the ids of the row" {
                                        [| morfineRow |]
                                        |> dataIds [||]
                                        |> Expect.equal "the ids of the row" [| [| morfineRow |] |> dataIdOf |]
                                    }

                                    test "a rule of two rows has the ids of each row in the order of the rows" {
                                        let rows = [| diluentRow; morfineRow |]

                                        rows
                                        |> dataIds [||]
                                        |> Expect.equal "the ids in the order of the rows" [| rows |> dataIdOf |]
                                    }

                                    test "a diluent row for two diluents gives the ids of the diluent row, once" {
                                        let rows = [| morfineRow; diluentRow |]

                                        rows
                                        |> dataIds parenteral
                                        |> Expect.equal "the ids of the two rows of the data" [| rows |> dataIdOf |]
                                    }

                                    test "a row that is left out for a diluent of a diluent row is not in the DataId" {
                                        // the same dilution target as the diluent row gives for NaCl 0,9%
                                        let leftOut = { diluentRow with Component = "NaCl 0,9%" }

                                        [| morfineRow; diluentRow; leftOut |]
                                        |> dataIds parenteral
                                        |> Expect.equal
                                            "only the ids of the rows that are used"
                                            [| [| morfineRow; diluentRow |] |> dataIdOf |]
                                    }

                                    test "a row that is left out for a row with the same RowId is not in the DataId" {
                                        let leftOut = { morfineRow with MaxConc = Some 2N }

                                        [| morfineRow; leftOut |]
                                        |> dataIds [||]
                                        |> Expect.equal
                                            "only the ids of the first row"
                                            [| [| morfineRow |] |> dataIdOf |]
                                    }

                                    test "a change of a dilution limit changes the FullIds and keeps the other ids" {
                                        let dataId maxConc =
                                            [| { morfineRow with MaxConc = Some maxConc } |]
                                            |> dataIds [||]
                                            |> Array.exactlyOne

                                        let id1 = dataId 1N
                                        let id2 = dataId 2N

                                        { id2 with FullIds = [] }
                                        |> Expect.equal "the same RuleId and RowIds" { id1 with FullIds = [] }

                                        id2.FullIds |> Expect.notEqual "other FullIds" id1.FullIds
                                    }

                                    test "a solution rule has no rule group" {
                                        [| morfineRow |]
                                        |> dataIds [||]
                                        |> Array.map _.GroupId
                                        |> Expect.equal "no GroupId" [| None |]
                                    }
                                ]

                            test "the Id of a solution rule is a hash" {
                                [| row |]
                                |> rules
                                |> Array.map (_.Id >> HashId.toString >> HashId.isHash)
                                |> Expect.equal "a hash" [| true |]
                            }

                            test "the ids are hashes of 12 characters" {
                                [| row |]
                                |> SolutionRule.setDataHashIds
                                |> Array.map (fun r ->
                                    r.RowId |> HashId.toString |> String.length,
                                    r.RuleId |> HashId.toString |> String.length
                                )
                                |> Expect.equal "two hashes of 12 characters" [| 12, 12 |]
                            }

                            test "setDataHashIds numbers the rows of a rule from 0, in the order of the rows" {
                                [|
                                    row
                                    { row with Generic = "fentanyl" }
                                    { row with Component = "diluent" }
                                    { row with Component = "water" }
                                |]
                                |> SolutionRule.setDataHashIds
                                |> Array.map (fun r -> r.Generic, r.RowNo)
                                |> Expect.equal
                                    "the place in the rule"
                                    [| "morfine", 0; "fentanyl", 0; "morfine", 1; "morfine", 2 |]
                            }

                            test "setDataHashIds replaces the ids and the row number of a row" {
                                [|
                                    { row with
                                        RowId = HashId.ofFields [ "a" ]
                                        RuleId = HashId.ofFields [ "b" ]
                                        RowNo = 7
                                    }
                                |]
                                |> SolutionRule.setDataHashIds
                                |> Expect.equal "the calculated ids" ([| row |] |> SolutionRule.setDataHashIds)
                            }

                            testList
                                "a field of the rule gives another RuleId and another RowId"
                                [
                                    for name, other in
                                        [
                                            "Generic", { row with Generic = "fentanyl" }
                                            "Form", { row with Form = "injectievloeistof" }
                                            "Route", { row with Route = "EPIDURAAL" }
                                            "Indication", { row with Indication = "pijn" }
                                            "GPKs", { row with GPKs = [| "12345" |] }
                                            "HPKs", { row with HPKs = [| "111" |] }
                                            "DoseType", { row with DoseType = "timed" }
                                            "DoseText", { row with DoseText = "bolus" }
                                            "Loc", { row with Location = Some "UMCU" }
                                            "Dep", { row with Department = Some "NEO" }
                                            "CVL", { row with CVL = "x" }
                                            "PVL", { row with PVL = "x" }
                                            "MinAge", { row with MinAge = Some 28N }
                                            "MaxAge", { row with MaxAge = Some 365N }
                                            "MinWeight", { row with MinWeight = Some 3000N }
                                            "MaxWeight", { row with MaxWeight = Some 10000N }
                                            "MinGestAge", { row with MinGestAge = Some 259N }
                                            "MaxGestAge", { row with MaxGestAge = Some 259N }
                                            "MinDose", { row with MinDose = Some 1N }
                                            "MaxDose", { row with MaxDose = Some 10N }
                                            "Diluents", { row with Diluents = [ "NaCl 0,9%" ] }
                                            "AdjustUnit", { row with AdjustUnit = "kg" }
                                            "Div", { row with Div = Some 10N }
                                            "Volumes", { row with Volumes = [| 50N |] }
                                            "MinVol", { row with MinVol = Some 10N }
                                            "MaxVol", { row with MaxVol = Some 50N }
                                            "MinVolAdj", { row with MinVolAdj = Some 1N }
                                            "MaxVolAdj", { row with MaxVolAdj = Some 5N }
                                            "MinDrip", { row with MinDrip = Some 1N }
                                            "MaxDrip", { row with MaxDrip = Some 10N }
                                            "MinPerc", { row with MinPerc = Some(1N / 2N) }
                                            "MaxPerc", { row with MaxPerc = Some 1N }
                                            "ShelfLife", { row with ShelfLife = Some 1440N }
                                            "MinPh", { row with MinPh = Some 3m<pH> }
                                            "MaxPh", { row with MaxPh = Some 7m<pH> }
                                            "CombY", { row with CombY = [ "heparine" ] }
                                            "NonCombY", { row with NonCombY = [ "amiodaron" ] }
                                            "Notes", { row with Notes = "let op" }
                                            "PrepText", { row with PrepText = "oplossen in 10 mL" }
                                            "AdminText", { row with AdminText = "over 30 min" }
                                        ] do
                                        test $"another %s{name}" {
                                            let ids =
                                                [| row; other |]
                                                |> SolutionRule.setDataHashIds
                                                |> Array.map (fun r -> r.RuleId, r.RowId)

                                            ids |> Array.distinctBy fst |> Expect.hasLength "two rules" 2
                                            ids |> Array.distinctBy snd |> Expect.hasLength "two rows" 2
                                        }
                                ]

                            testList
                                "another dilution target gives another RowId with the same RuleId"
                                [
                                    for name, one, other in
                                        [
                                            "Component, without a substance",
                                            { row with
                                                Substance = ""
                                                Component = "morfine"
                                            },
                                            { row with
                                                Substance = ""
                                                Component = "diluent"
                                            }
                                            "Substance", row, { row with Substance = "natrium" }
                                        ] do
                                        test $"another %s{name}" {
                                            let ids =
                                                [| one; other |]
                                                |> SolutionRule.setDataHashIds
                                                |> Array.map (fun r -> r.RuleId, r.RowId)

                                            ids |> Array.distinctBy fst |> Expect.hasLength "one rule" 1
                                            ids |> Array.distinctBy snd |> Expect.hasLength "two rows" 2
                                        }
                                ]

                            test "a component and a substance with the same name have different RowIds" {
                                let comp =
                                    { row with
                                        Component = "morfine"
                                        Substance = ""
                                    }

                                [| row; comp |]
                                |> SolutionRule.setDataHashIds
                                |> SolutionRule.dedupRowsByRowId
                                |> fst
                                |> Array.map (fun r -> r.Component, r.Substance)
                                |> Expect.equal "both rows" [| "", "morfine"; "morfine", "" |]
                            }

                            test "another Component with the same substance keeps the RuleId and the RowId" {
                                [| row; { row with Component = "morfine" } |]
                                |> SolutionRule.setDataHashIds
                                |> Array.distinctBy (fun r -> r.RuleId, r.RowId)
                                |> Expect.hasLength "one rule id and one row id" 1
                            }

                            testList
                                "a dilution limit of the row keeps the RuleId and the RowId"
                                [
                                    for name, other in
                                        [
                                            "Unit", { row with Unit = "mmol" }
                                            "Quantities", { row with Quantities = [| 5N |] }
                                            "MinQty", { row with MinQty = Some 1N }
                                            "MaxQty", { row with MaxQty = Some 10N }
                                            "MinQtyAdj", { row with MinQtyAdj = Some 1N }
                                            "MaxQtyAdj", { row with MaxQtyAdj = Some 10N }
                                            "MinConc", { row with MinConc = Some 1N }
                                            "MaxConc", { row with MaxConc = Some 10N }
                                        ] do
                                        test $"another %s{name}" {
                                            [| row; other |]
                                            |> SolutionRule.setDataHashIds
                                            |> Array.distinctBy (fun r -> r.RuleId, r.RowId)
                                            |> Expect.hasLength "one rule id and one row id" 1
                                        }
                                ]

                            test "setDataId sets a hash of 12 characters" {
                                row
                                |> SolutionRule.setDataId
                                |> _.Id
                                |> HashId.toString
                                |> String.length
                                |> Expect.equal "12 characters" 12
                            }

                            testList
                                "a field of the row gives another Id"
                                [
                                    for name, other in
                                        [
                                            "Generic", { row with Generic = "fentanyl" }
                                            "Form", { row with Form = "injectievloeistof" }
                                            "Route", { row with Route = "EPIDURAAL" }
                                            "Indication", { row with Indication = "pijn" }
                                            "GPKs", { row with GPKs = [| "12345" |] }
                                            "HPKs", { row with HPKs = [| "111" |] }
                                            "DoseType", { row with DoseType = "timed" }
                                            "DoseText", { row with DoseText = "bolus" }
                                            "Loc", { row with Location = Some "UMCU" }
                                            "Dep", { row with Department = Some "NEO" }
                                            "CVL", { row with CVL = "x" }
                                            "PVL", { row with PVL = "x" }
                                            "MinAge", { row with MinAge = Some 28N }
                                            "MaxAge", { row with MaxAge = Some 365N }
                                            "MinWeight", { row with MinWeight = Some 3000N }
                                            "MaxWeight", { row with MaxWeight = Some 10000N }
                                            "MinGestAge", { row with MinGestAge = Some 259N }
                                            "MaxGestAge", { row with MaxGestAge = Some 259N }
                                            "MinDose", { row with MinDose = Some 1N }
                                            "MaxDose", { row with MaxDose = Some 10N }
                                            "Diluents", { row with Diluents = [ "NaCl 0,9%" ] }
                                            "Div", { row with Div = Some 10N }
                                            "Volumes", { row with Volumes = [| 50N |] }
                                            "MinVol", { row with MinVol = Some 10N }
                                            "MaxVol", { row with MaxVol = Some 50N }
                                            "MinVolAdj", { row with MinVolAdj = Some 1N }
                                            "MaxVolAdj", { row with MaxVolAdj = Some 5N }
                                            "MinDrip", { row with MinDrip = Some 1N }
                                            "MaxDrip", { row with MaxDrip = Some 10N }
                                            "MinPerc", { row with MinPerc = Some(1N / 2N) }
                                            "MaxPerc", { row with MaxPerc = Some 1N }
                                            "AdjustUnit", { row with AdjustUnit = "kg" }
                                            "Component", { row with Component = "morfine" }
                                            "Substance", { row with Substance = "natrium" }
                                            "Unit", { row with Unit = "mmol" }
                                            "Quantities", { row with Quantities = [| 5N |] }
                                            "MinQty", { row with MinQty = Some 1N }
                                            "MaxQty", { row with MaxQty = Some 10N }
                                            "MinQtyAdj", { row with MinQtyAdj = Some 1N }
                                            "MaxQtyAdj", { row with MaxQtyAdj = Some 10N }
                                            "MinConc", { row with MinConc = Some 1N }
                                            "MaxConc", { row with MaxConc = Some 10N }
                                            "ShelfLife", { row with ShelfLife = Some 1440N }
                                            "MinPh", { row with MinPh = Some 3m<pH> }
                                            "MaxPh", { row with MaxPh = Some 7m<pH> }
                                            "CombY", { row with CombY = [ "heparine" ] }
                                            "NonCombY", { row with NonCombY = [ "amiodaron" ] }
                                            "PrepText", { row with PrepText = "oplossen in 10 mL" }
                                            "AdminText", { row with AdminText = "over 30 min" }
                                            "Notes", { row with Notes = "let op" }
                                        ] do
                                        test $"another %s{name}" {
                                            [| row; other |]
                                            |> Array.map (SolutionRule.setDataId >> _.Id)
                                            |> Array.distinct
                                            |> Expect.hasLength "two ids" 2
                                        }
                                ]

                            test "the ids and the source text keep the Id" {
                                [|
                                    row
                                    { row with
                                        Id = HashId.ofFields [ "a" ]
                                        RowId = HashId.ofFields [ "b" ]
                                        RowNo = 7
                                        RuleId = HashId.ofFields [ "c" ]
                                        SourceText = "bron"
                                    }
                                |]
                                |> Array.map (SolutionRule.setDataId >> _.Id)
                                |> Array.distinct
                                |> Expect.hasLength "one id" 1
                            }

                            test "the rows of an expanded diluent row keep the Id of the diluent row" {
                                let diluentRow =
                                    { row with
                                        Diluents = [ "NaCl 0,9%"; "glucose 5%" ]
                                        Component = "diluent"
                                        Substance = ""
                                    }

                                let id = (diluentRow |> SolutionRule.setDataId).Id

                                [| diluentRow |]
                                |> SolutionRule.dedupedRows
                                    [|
                                        RuleCheckTests.parenteral "NaCl 0,9%"
                                        RuleCheckTests.parenteral "glucose 5%"
                                    |]
                                |> fst
                                |> Array.map (fun r -> r.Component, r.Id)
                                |> Expect.equal
                                    "two rows with the Id of the diluent row"
                                    [| "NaCl 0,9%", id; "glucose 5%", id |]
                            }

                            testList
                                "dedupRowsByRowId"
                                [
                                    let dedup rows =
                                        rows |> SolutionRule.setDataHashIds |> SolutionRule.dedupRowsByRowId

                                    test "keeps the first of the rows with the same component and substance" {
                                        [| row; { row with MaxConc = Some 1N } |]
                                        |> dedup
                                        |> fst
                                        |> Array.map _.MaxConc
                                        |> Expect.equal "the limit of the first row" [| Some(1N / 2N) |]
                                    }

                                    test "warns when the rows have different dilution limits" {
                                        [| row; { row with MaxConc = Some 1N } |]
                                        |> dedup
                                        |> snd
                                        |> Expect.hasLength "one warning" 1
                                    }

                                    test "does not warn when the rows differ in source text only" {
                                        [| row; { row with SourceText = "bron" } |]
                                        |> dedup
                                        |> fun (rows, warns) -> rows |> Array.length, warns
                                        |> Expect.equal "one row and no warning" (1, [])
                                    }

                                    test "keeps rows for another component or substance in their order" {
                                        [|
                                            row
                                            { row with
                                                Component = "diluent"
                                                Substance = ""
                                            }
                                            { row with MaxConc = Some 1N }
                                            { row with Substance = "natrium" }
                                        |]
                                        |> dedup
                                        |> fst
                                        |> Array.map (fun r -> r.Component, r.Substance)
                                        |> Expect.equal "three rows" [| "", "morfine"; "diluent", ""; "", "natrium" |]
                                    }

                                    test "keeps one row for a substance under two components" {
                                        [|
                                            row
                                            { row with
                                                Component = "morfine"
                                                MaxConc = Some 1N
                                            }
                                        |]
                                        |> dedup
                                        |> fun (rows, warns) -> rows |> Array.map _.MaxConc, warns |> List.length
                                        |> Expect.equal "the first row and one warning" ([| Some(1N / 2N) |], 1)
                                    }

                                    test "compares the component and the substance case-insensitively" {
                                        [|
                                            row
                                            { row with Substance = "Morfine" }
                                            { row with
                                                Component = "NaCl 0,9%"
                                                Substance = ""
                                            }
                                            { row with
                                                Component = "nacl 0,9%"
                                                Substance = ""
                                            }
                                        |]
                                        |> dedup
                                        |> fst
                                        |> Array.map (fun r -> r.Component, r.Substance)
                                        |> Expect.equal "one row for each target" [| "", "morfine"; "NaCl 0,9%", "" |]
                                    }

                                    test "keeps the first row with a dilution limit" {
                                        [|
                                            { row with
                                                MinConc = None
                                                MaxConc = None
                                            }
                                            { row with MaxConc = Some 1N }
                                        |]
                                        |> dedup
                                        |> fun (rows, warns) -> rows |> Array.map _.MaxConc, warns
                                        |> Expect.equal "the row with the limit and no warning" ([| Some 1N |], [])
                                    }

                                    test "gives the row it keeps the source text of the first row" {
                                        [|
                                            { row with
                                                MinConc = None
                                                MaxConc = None
                                                SourceText = "bron"
                                            }
                                            { row with
                                                MaxConc = Some 1N
                                                SourceText = "andere bron"
                                            }
                                        |]
                                        |> dedup
                                        |> fst
                                        |> Array.map (fun r -> r.MaxConc, r.SourceText)
                                        |> Expect.equal
                                            "the limit of the second row, the text of the first"
                                            [| Some 1N, "bron" |]
                                    }

                                    test "keeps rows of another rule" {
                                        [|
                                            row
                                            { row with
                                                Generic = "fentanyl"
                                                Substance = "morfine"
                                            }
                                        |]
                                        |> dedup
                                        |> fst
                                        |> Expect.hasLength "two rows" 2
                                    }
                                ]

                            test "map gives one dilution limit for rows with the same component and substance" {
                                [| row; { row with MaxConc = Some 1N } |]
                                |> rules
                                |> Array.exactlyOne
                                |> _.DilutionLimits
                                |> Expect.hasLength "one dilution limit" 1
                            }

                            testList
                                "a diluent row"
                                [
                                    let nacl = RuleCheckTests.parenteral "NaCl 0,9%"

                                    let diluentRow =
                                        { row with
                                            Diluents = [ "NaCl 0,9%" ]
                                            Component = "diluent"
                                            Substance = ""
                                            Unit = "mL"
                                            MinConc = None
                                            MaxConc = None
                                            MaxQty = Some 50N
                                        }

                                    let naclRow =
                                        { diluentRow with
                                            Component = "NaCl 0,9%"
                                            MaxQty = Some 100N
                                        }

                                    let limitsOf rows =
                                        match rows |> SolutionRule.map [||] [| nacl |] [||] with
                                        | Ok rules ->
                                            rules
                                            |> Array.collect _.DilutionLimits
                                            |> Array.map (fun dl ->
                                                dl.DilutionLimitTarget |> SolutionRule.DilutionTarget.toString,
                                                dl.Quantity.Max |> Option.isSome
                                            )
                                        | Error msgs -> failtest $"%A{msgs}"

                                    test "and a row for its diluent give one dilution limit for the diluent" {
                                        [| diluentRow; naclRow |]
                                        |> limitsOf
                                        |> Expect.equal "one limit for NaCl 0,9%" [| "NaCl 0,9%", true |]
                                    }

                                    test "and a row for its diluent with another limit give a warning" {
                                        [| diluentRow; naclRow |]
                                        |> SolutionRule.duplicateRows [| nacl |]
                                        |> Expect.hasLength "one warning" 1
                                    }

                                    test "without a diluent gives a rule without dilution limits" {
                                        match
                                            [| { diluentRow with Diluents = [] } |]
                                            |> SolutionRule.map [||] [| nacl |] [||]
                                        with
                                        | Ok rules ->
                                            rules
                                            |> Array.map (_.DilutionLimits >> Array.length)
                                            |> Expect.equal "one rule without limits" [| 0 |]
                                        | Error msgs -> failtest $"%A{msgs}"
                                    }
                                ]

                            test "duplicateRows warns once for rows with different dilution limits" {
                                [| row; { row with MaxConc = Some 1N } |]
                                |> SolutionRule.duplicateRows [||]
                                |> Expect.hasLength "one warning" 1
                            }

                            test "another SourceText keeps the RuleId and the RowId" {
                                [| row; { row with SourceText = "bron" } |]
                                |> SolutionRule.setDataHashIds
                                |> Array.distinctBy (fun r -> r.RuleId, r.RowId)
                                |> Expect.hasLength "one rule id and one row id" 1
                            }

                            test "rows that differ in SourceText only give one rule with the first source text" {
                                [| { row with SourceText = "bron" }; { row with SourceText = "andere bron" } |]
                                |> rules
                                |> Array.map _.SourceText
                                |> Expect.equal "one rule with the source text of the first row" [| "bron" |]
                            }

                            test "no rows give no rules" { [||] |> rules |> Expect.isEmpty "no rules" }
                        ]

                    testList
                        "the export"
                        [
                            let fullRow =
                                { row with
                                    GPKs = [| "12345"; "67890" |]
                                    HPKs = [| "111" |]
                                    Form = "injectievloeistof"
                                    Indication = "pijn"
                                    DoseType = "timed"
                                    DoseText = "bolus"
                                    Location = Some "UMCU"
                                    Department = Some "NEO"
                                    SourceText = "bron"
                                    ShelfTemp = "koelkast"
                                    CVL = "x"
                                    MinAge = Some 28N
                                    MaxAge = Some 365N
                                    MinWeight = Some 3000N
                                    MaxWeight = Some 10000N
                                    MinGestAge = Some 259N
                                    MaxGestAge = Some 300N
                                    MinDose = Some 1N
                                    MaxDose = Some 10N
                                    Diluents = [ "NaCl 0,9%"; "glucose 5%" ]
                                    Div = Some 10N
                                    Volumes = [| 50N; 100N |]
                                    MinVol = Some 10N
                                    MaxVol = Some 50N
                                    MinVolAdj = Some 1N
                                    MaxVolAdj = Some 5N
                                    MinDrip = Some 1N
                                    MaxDrip = Some 10N
                                    MinPerc = Some(1N / 2N)
                                    MaxPerc = Some 1N
                                    AdjustUnit = "kg"
                                    Component = "morfine"
                                    Quantities = [| 5N; 10N |]
                                    MinQty = Some 1N
                                    MaxQty = Some 10N
                                    MinQtyAdj = Some(1N / 10N)
                                    MaxQtyAdj = Some 1N
                                    ShelfLife = Some 1440N
                                    MinPh = Some 3.5m<pH>
                                    MaxPh = Some 7m<pH>
                                    CombY = [ "heparine"; "naloxon" ]
                                    NonCombY = [ "amiodaron" ]
                                    PrepText = "oplossen in 10 mL"
                                    AdminText = "over 30 min"
                                    Notes = "let op"
                                }

                            let parseLines (lines: string list) =
                                lines
                                |> List.map (String.split "\t" >> List.toArray)
                                |> List.toArray
                                |> SolutionRule.parseSolutionRuleData

                            test "the header has the columns of the column contract" {
                                let _, columns, _, _, _ =
                                    ColumnContract.sheets
                                    |> List.find (fun (name, _, _, _, _) -> name = "SolutionRules")

                                SolutionRule.headers
                                |> List.exactlyOne
                                |> String.split "\t"
                                |> List.sort
                                |> Expect.equal "the same columns" (columns |> List.sort)
                            }

                            test "the header line comes first, then one line per row" {
                                [| row; fullRow |]
                                |> SolutionRule.dataToCsv
                                |> List.length
                                |> Expect.equal "three lines" 3
                            }

                            test "parsing the export gives the rows back" {
                                let rows = [| row; fullRow |] |> Export.exportSolutionData

                                rows
                                |> SolutionRule.dataToCsv
                                |> parseLines
                                |> Expect.equal "the same rows" (Ok rows)
                            }

                            test "tabs and newlines in a text become spaces" {
                                [|
                                    { row with
                                        Notes = "let\top"
                                        AdminText = "over\n30 min"
                                    }
                                |]
                                |> SolutionRule.dataToCsv
                                |> parseLines
                                |> Result.map (Array.map (fun r -> r.Notes, r.AdminText))
                                |> Expect.equal "the texts with spaces" (Ok [| "let op", "over 30 min" |])
                            }

                            test "exportSolutionData sets the ids and puts the rows of a rule together" {
                                [|
                                    row
                                    { row with Generic = "fentanyl" }
                                    { row with
                                        Component = "diluent"
                                        Substance = ""
                                    }
                                |]
                                |> Export.exportSolutionData
                                |> Array.map (fun r ->
                                    r.Generic, r.RowNo, [ r.Id; r.RowId; r.RuleId ] |> List.forall ((<>) HashId.empty)
                                )
                                |> Expect.equal
                                    "the rows of morfine first, each with its ids"
                                    [| "morfine", 0, true; "morfine", 1, true; "fentanyl", 0, true |]
                            }
                        ]

                    testList
                        "the GPKs and HPKs narrow the products of the generic"
                        [
                            test "without GPKs and HPKs the rule keeps every product" {
                                [| { row with Component = "morfine" } |]
                                |> productsOf morfineProducts
                                |> Expect.equal "both products" [ [ "1", [ "11" ]; "2", [ "21"; "22" ] ] ]
                            }

                            test "the GPKs keep the products with one of the GPKs" {
                                [|
                                    { row with
                                        Component = "morfine"
                                        GPKs = [| "2" |]
                                    }
                                |]
                                |> productsOf morfineProducts
                                |> Expect.equal "the product with GPK 2" [ [ ("2", [ "21"; "22" ]) ] ]
                            }

                            test "the HPKs keep the trade products with one of the HPKs" {
                                [|
                                    { row with
                                        Component = "morfine"
                                        GPKs = [| "1"; "2" |]
                                        HPKs = [| "22" |]
                                    }
                                |]
                                |> productsOf morfineProducts
                                |> Expect.equal "the product with GPK 2 and HPK 22" [ [ ("2", [ "22" ]) ] ]
                            }

                            test "a component other than the generic keeps every product" {
                                [|
                                    { row with
                                        Component = "glucose"
                                        Substance = ""
                                        GPKs = [| "1" |]
                                        HPKs = [| "11" |]
                                    }
                                |]
                                |> productsOf (Array.append morfineProducts [| product "glucose" "9" [ "91" ] |])
                                |> Expect.equal "the glucose product" [ [ ("9", [ "91" ]) ] ]
                            }
                        ]

                    testList
                        "hpksOutsideGpks"
                        [
                            test "an HPK of another GPK gives one warning" {
                                [|
                                    { row with
                                        GPKs = [| "1" |]
                                        HPKs = [| "11"; "21" |]
                                    }
                                |]
                                |> SolutionRule.hpksOutsideGpks morfineGenPresProducts
                                |> Expect.equal
                                    "one warning that names the HPK and the GPKs"
                                    [
                                        Warning(
                                            MessageContent.create
                                                MessageKind.TradeProductNotOfGpk
                                                [ "morfine"; "INTRAVENEUS" ]
                                                "HPKs 21, GPKs 1"
                                        )
                                    ]
                            }

                            test "HPKs of the GPKs give no warning" {
                                [|
                                    { row with
                                        GPKs = [| "1"; "2" |]
                                        HPKs = [| "11"; "22" |]
                                    }
                                |]
                                |> SolutionRule.hpksOutsideGpks morfineGenPresProducts
                                |> Expect.isEmpty "no warning"
                            }

                            test "HPKs without GPKs give no warning" {
                                [| { row with HPKs = [| "99" |] } |]
                                |> SolutionRule.hpksOutsideGpks morfineGenPresProducts
                                |> Expect.isEmpty "no warning"
                            }

                            test "the load checks use the G-Standaard products, also for a GPK no dose rule selects" {
                                let rows =
                                    [|
                                        { row with
                                            GPKs = [| "1"; "2" |]
                                            HPKs = [| "22" |]
                                        }
                                    |]

                                let warnings genPresProducts =
                                    rows
                                    |> RuleCheckTests.ruleCheckWarningsWith genPresProducts [||] [||]
                                    |> List.filter (String.contains "are not trade products")

                                (morfineGenPresProducts |> warnings,
                                 [| genPresProduct 1 [| 11 |] |] |> warnings |> List.length)
                                |> Expect.equal "no warning with GPK 2 in the G-Standaard, one without it" ([], 1)
                            }
                        ]

                    testList
                        "mixedSourceTexts"
                        [
                            test "rows of one rule with different source texts give one warning" {
                                [|
                                    { row with SourceText = "bron" }
                                    { row with SourceText = "andere bron" }
                                    { row with SourceText = "derde bron" }
                                |]
                                |> SolutionRule.mixedSourceTexts
                                |> Expect.equal
                                    "one warning that names the rule"
                                    [
                                        Warning(
                                            MessageContent.create
                                                MessageKind.SolutionRuleSourceTextsDiffer
                                                [ row.Generic; row.Route ]
                                                ""
                                        )
                                    ]
                            }

                            test "rows of one rule with the same source text give no warning" {
                                [| { row with SourceText = "bron" }; { row with SourceText = "bron" } |]
                                |> SolutionRule.mixedSourceTexts
                                |> Expect.isEmpty "no warning"
                            }

                            test "two rules with different source texts give no warning" {
                                [|
                                    { row with SourceText = "bron" }
                                    { row with
                                        DoseType = "timed"
                                        SourceText = "andere bron"
                                    }
                                |]
                                |> SolutionRule.mixedSourceTexts
                                |> Expect.isEmpty "no warning"
                            }
                        ]

                    testList
                        "unknownLineGenerics"
                        [
                            test "a name the Formulary has, in any case, gives no warning" {
                                [|
                                    { row with
                                        CombY = [ "Heparine" ]
                                        NonCombY = [ "amiodaron" ]
                                    }
                                |]
                                |> SolutionRule.unknownLineGenerics (formulary [ "heparine"; "Amiodaron" ])
                                |> Expect.isEmpty "no warning"
                            }

                            test "the unknown names of the rows of a generic give one warning" {
                                [|
                                    { row with
                                        CombY = [ "heparine"; "onbekend" ]
                                        NonCombY = [ "ook onbekend" ]
                                    }
                                    { row with CombY = [ "heparine"; "onbekend" ] }
                                |]
                                |> SolutionRule.unknownLineGenerics (formulary [ "heparine" ])
                                |> Expect.equal
                                    "one warning with each name once"
                                    [
                                        Warning(
                                            MessageContent.create
                                                MessageKind.UnknownCompatibility
                                                [ "morfine" ]
                                                "onbekend, ook onbekend"
                                        )
                                    ]
                            }

                            test "rows without CombY and NonCombY give no warning" {
                                [| row |]
                                |> SolutionRule.unknownLineGenerics [||]
                                |> Expect.isEmpty "no warning"
                            }
                        ]
                ]


    module SolutionRuleAdjustUnitPairTests =


        let range = RuleCheckTests.range


        /// A dose rule with the adjust unit au.
        let doseRule au = { RuleCheckTests.doseRule "gen" [||] with AdjustUnit = au }


        /// A solution rule with the adjust unit au, a volume of 10 to 20 mL per au and a quantity of 1 to 2 mg
        /// per au of the component "gen". Without an adjust unit the rule has no limits per adjust.
        let solutionRule au =
            let perAdjust u min max =
                au
                |> Option.map (fun adj -> range (u |> ValueUnit.per adj) min max)
                |> Option.defaultValue MinMax.empty

            { RuleCheckTests.solutionRule "gen" MinMax.empty with
                AdjustUnit = au
                SolutionLimit = { SolutionRule.SolutionLimit.empty with VolumeAdjust = perAdjust mL 10N 20N }
                DilutionLimits =
                    [|
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Component "gen") with
                            QuantityAdjust = perAdjust mg 1N 2N
                        }
                    |]
            }


        let tests =
            testList
                "the adjust unit of a dose rule and solution rule pair"
                [
                    testList
                        "forDoseRule"
                        [
                            for du, su, kept in
                                [
                                    Some kg, Some kg, true
                                    Some m2, Some m2, true
                                    Some kg, Some m2, false
                                    Some m2, Some kg, false
                                    Some m2, None, true
                                    None, Some m2, true
                                    None, None, true
                                ] do
                                test $"dose rule %A{du} and solution rule %A{su}: kept %b{kept}" {
                                    [| solutionRule su |]
                                    |> SolutionRule.forDoseRule (doseRule du)
                                    |> Array.isEmpty
                                    |> Expect.equal "kept" (not kept)
                                }
                        ]

                    test "the prescription rule filter leaves out a solution rule per kg for a dose rule per m2" {
                        let dr = { LimitingSolutionRuleTests.withoutLimits with AdjustUnit = Some m2 }

                        let patient =
                            TestPatient.unknown
                            |> TestPatient.withWeightInKg 10N
                            |> TestPatient.withBsa 0.5m

                        { Filter.doseFilter with PatientData = patient }
                        |> PrescriptionRule.filter
                            (fun _ -> false)
                            [| dr |]
                            [| LimitingSolutionRuleTests.limitsBothPerKg |]
                            [||]
                            [||]
                            RuleCheckTests.ivRouteMapping
                        |> Result.map Array.length
                        |> Expect.equal "no prescription rule" (Ok 0)
                    }
                ]


    module SolutionRuleAdjustUnitCheckTests =

        open LimitingSolutionRuleTests


        /// The electrolyte mixture dose rule with the adjust unit au.
        let doseRule au = { withoutLimits with AdjustUnit = au }


        /// The electrolyte mixture solution rule without dilution limits, with the adjust unit au.
        let solutionRule au = { limitsNone with AdjustUnit = au }


        /// A solution rule row with the adjust unit cell and a maximum quantity per adjust, or none.
        let row cell maxQtyAdj =
            { RuleCheckTests.solutionRow "gen" [] with
                AdjustUnit = cell
                MaxQtyAdj = maxQtyAdj
            }


        /// A solution rule row as row makes it, with the single diluent dil.
        let rowIn dil cell maxQtyAdj = { row cell maxQtyAdj with Diluents = [ dil ] }


        /// The parenteral products saline and glucose.
        let parenteral =
            [|
                RuleCheckTests.parenteral "NaCl 0,9%"
                RuleCheckTests.parenteral "glucose 5%"
            |]


        /// The texts of the warnings.
        let texts = List.map RuleCheckTests.warningText


        let tests =
            testList
                "the load checks of the adjust unit"
                [
                    testList
                        "canMeetDoseRule"
                        [
                            for du, su, expected in
                                [
                                    Some kg, Some kg, true
                                    Some m2, Some m2, true
                                    Some m2, Some kg, false
                                    Some kg, Some m2, false
                                    Some m2, None, true
                                    None, Some kg, true
                                    None, None, true
                                ] do
                                test $"dose rule %A{du} and solution rule %A{su}: %b{expected}" {
                                    solutionRule su
                                    |> SolutionRule.canMeetDoseRule RuleCheckTests.ivRouteMapping (doseRule du)
                                    |> Expect.equal "can meet" expected
                                }
                        ]

                    testList
                        "adjustUnitMismatches"
                        [
                            test "a solution rule per kg for a dose rule per m2 gives one warning" {
                                [| solutionRule (Some kg) |]
                                |> SolutionRule.adjustUnitMismatches
                                    RuleCheckTests.ivRouteMapping
                                    [| doseRule (Some m2) |]
                                |> texts
                                |> RuleCheckTests.single
                                |> String.contains "kg differs from m2"
                                |> Expect.isTrue "the adjust units in the warning"
                            }

                            test "matching adjust units give no warning" {
                                [| solutionRule (Some kg); solutionRule None |]
                                |> SolutionRule.adjustUnitMismatches
                                    RuleCheckTests.ivRouteMapping
                                    [| doseRule (Some kg); doseRule None |]
                                |> Expect.isEmpty "no warning"
                            }
                        ]

                    testList
                        "missingAdjustUnits"
                        [
                            test "a row with a quantity per adjust and no adjust unit gives one warning" {
                                [| row "" (Some 5N) |]
                                |> SolutionRule.missingAdjustUnits [||]
                                |> texts
                                |> Expect.equal
                                    "one warning"
                                    [
                                        "Solution rules with a value per adjust without an adjust unit, the limit is left out: "
                                        + "gen, INTRAVENEUS"
                                    ]
                            }

                            test "an adjust unit the sheet cannot read counts as none" {
                                [| row "lb" (Some 5N) |]
                                |> SolutionRule.missingAdjustUnits [||]
                                |> Expect.hasLength "one warning" 1
                            }

                            test "rules that differ by diluent give a warning each" {
                                [| rowIn "NaCl 0,9%" "" (Some 5N); rowIn "glucose 5%" "" (Some 5N) |]
                                |> SolutionRule.missingAdjustUnits parenteral
                                |> Expect.hasLength "two warnings" 2
                            }

                            test "a row with an adjust unit, or without a limit per adjust, gives no warning" {
                                [| row "kg" (Some 5N); row "" None |]
                                |> SolutionRule.missingAdjustUnits [||]
                                |> Expect.isEmpty "no warning"
                            }
                        ]

                    testList
                        "mixedAdjustUnits"
                        [
                            test "rows of one rule with kg and none give one warning" {
                                [| row "kg" (Some 5N); row "" None |]
                                |> SolutionRule.mixedAdjustUnits [||]
                                |> texts
                                |> Expect.equal
                                    "one warning"
                                    [
                                        "Solution rules whose rows give different adjust units: gen, INTRAVENEUS: kg, none"
                                    ]
                            }

                            test "rows of one rule with other source texts and adjust units give one warning" {
                                [|
                                    { row "kg" (Some 5N) with SourceText = "a" }
                                    { row "" None with SourceText = "b" }
                                |]
                                |> SolutionRule.mixedAdjustUnits [||]
                                |> Expect.hasLength "one warning" 1
                            }

                            test "rules that differ by diluent may have different adjust units" {
                                [| rowIn "NaCl 0,9%" "kg" (Some 5N); rowIn "glucose 5%" "m2" (Some 5N) |]
                                |> SolutionRule.mixedAdjustUnits parenteral
                                |> Expect.isEmpty "no warning"
                            }

                            test "rows of one rule with the same adjust unit give no warning" {
                                [| row "kg" (Some 5N); row "kg" None |]
                                |> SolutionRule.mixedAdjustUnits [||]
                                |> Expect.isEmpty "no warning"
                            }
                        ]

                    testList
                        "through the rule checks of the resources"
                        [
                            let warns doseRules solutionRules rows =
                                RuleCheckTests.ruleCheckWarnings doseRules solutionRules rows

                            test "a solution rule per kg for a dose rule per m2 gives the mismatch warning" {
                                warns [| doseRule (Some m2) |] [| solutionRule (Some kg) |] [||]
                                |> List.exists (String.contains "kg differs from m2")
                                |> Expect.isTrue "the mismatch warning"
                            }

                            test "a row with a quantity per adjust and no adjust unit gives the missing warning" {
                                warns [||] [||] [| row "" (Some 5N) |]
                                |> List.exists (String.contains "a value per adjust without an adjust unit")
                                |> Expect.isTrue "the missing warning"
                            }

                            test "rows of one rule with kg and none give the mixed warning" {
                                warns [||] [||] [| row "kg" (Some 5N); row "" None |]
                                |> List.exists (String.contains "different adjust units: gen, INTRAVENEUS: kg, none")
                                |> Expect.isTrue "the mixed warning"
                            }
                        ]

                    test "pairConflicts names the adjust unit m2 of the solution rule" {
                        let perM2 = mL |> ValueUnit.per m2

                        let dr =
                            { LimitingSolutionRuleTests.doseRule
                                  [|
                                      componentLimit
                                          "NaCl 3%"
                                          (Some
                                              { doseLimit "NaCl 3%" 10N with
                                                  Quantity = MinMax.empty
                                                  AdjustUnit = Some m2
                                                  QuantityAdjust = RuleCheckTests.range perM2 10N 20N
                                              })
                                  |] with
                                AdjustUnit = Some m2
                            }

                        // at most 2 mL/m2 in a preparation of one dose, for a dose of at least 10 mL/m2
                        let solRule =
                            { LimitingSolutionRuleTests.solutionRule
                                  [|
                                      dilutionLimit "NaCl 3%" MinMax.empty (RuleCheckTests.range perM2 1N 2N) None
                                  |] with
                                AdjustUnit = Some m2
                            }

                        SolutionRule.pairConflicts solRule dr
                        |> List.map _.Detail
                        |> RuleCheckTests.single
                        |> String.contains "the dose quantity per m2"
                        |> Expect.isTrue "per m2"
                    }
                ]


    /// The predilution of a liquid product, after the reconstitution.
    module PredilutionProductTests =

        open Expecto
        open Expecto.Flip
        open Informedica.GenUnits.Lib
        open Informedica.GenForm.Lib
        open ReconstitutionPatientTests


        let neonatalInfusion = "Continue infusie neonatologie"


        let neo = Some "NEO"


        let always _ = true


        /// A predilution of 1 mL of product with 9 mL NaCl 0,9%, on the NEO, for neonatal continuous infusion.
        let predilution: Predilution =
            {
                GPK = "1"
                Route = "iv"
                Indication = Some neonatalInfusion
                Location = None
                Department = neo
                MinAge = None
                MaxAge = None
                MinWeight = None
                MaxWeight = None
                MedVolume = 1N |> ValueUnit.singleWithUnit mL
                DiluentVolume = 9N |> ValueUnit.singleWithUnit mL
                Diluent = "NaCl 0,9%"
            }


        let preds =
            [| predilution |]
            |> Array.map (Product.ProductPredilution.create SolventSubstanceTests.parenterals)


        /// A liquid of 100 mg/mL antibioticum, in vials of 10 mL.
        let liquid =
            { powder with
                RequiresReconstitution = false
                Reconstitution = [||]
                FormQuantities = 10N |> ValueUnit.singleWithUnit mL
                Substances = [| SolventSubstanceTests.antibiotic |]
            }


        /// Pre-dilutes a product for a department, an indication and a patient check; the empty route is not
        /// checked.
        let prediluteWith dep indication fits prod = prod |> Product.predilute [||] None dep fits "" indication preds


        let predilute dep indication prod = prod |> prediluteWith dep indication always


        let concentration name (prod: ProductComponent) =
            prod.Substances
            |> Array.tryFind (fun s -> s.Name = name)
            |> Option.bind _.Concentration


        let molarConcentration name (prod: ProductComponent) =
            prod.Substances
            |> Array.tryFind (fun s -> s.Name = name)
            |> Option.bind _.MolarConcentration


        let mg n = n |> ValueUnit.singleWithUnit mgPerMl |> Some


        let mmol n = n |> ValueUnit.singleWithUnit mmolPerMl |> Some


        let tests =
            testList
                "the predilution of a product"
                [
                    test "a powder is reconstituted to 10 mg/mL, then pre-diluted to 1 mg/mL in 10 mL" {
                        match reconstituteFor neonate |> fst |> Array.collect (predilute neo neonatalInfusion) with
                        | [| recon; pred |] ->
                            (recon |> concentration "antibioticum", recon.FormQuantities)
                            |> Expect.equal "reconstituted" (mg 10N, 10N |> ValueUnit.singleWithUnit mL)
                            (pred |> concentration "antibioticum", pred.FormQuantities)
                            |> Expect.equal "pre-diluted" (mg 1N, 10N |> ValueUnit.singleWithUnit mL)
                        | other -> failtest $"expected two products, got %A{other |> Array.map _.Label}"
                    }

                    test "the natrium of the reconstituted product and of 9 mL NaCl 0,9% in 10 mL add up" {
                        // 0.1 mmol/mL of the product in 1 mL, plus 0.155 mmol/mL of NaCl 0,9% in 9 mL, in 10 mL
                        reconstituteFor neonate
                        |> fst
                        |> Array.collect (predilute neo neonatalInfusion)
                        |> Array.map (molarConcentration "natrium")
                        |> Expect.equal "0.1 then 0.1495 mmol/mL" [| mmol (1N / 10N); mmol (1495N / 10000N) |]
                    }

                    test "the label of a pre-diluted product names the predilution" {
                        liquid
                        |> predilute neo neonatalInfusion
                        |> Array.map _.Label
                        |> Expect.equal "labels" [| "antibioticum"; "antibioticum, 1 mL verdund met 9 mL NaCl 0,9%" |]
                    }

                    test "the liquid of 100 mg/mL stays next to the liquid of 10 mg/mL in 10 mL" {
                        liquid
                        |> predilute neo neonatalInfusion
                        |> Array.map (concentration "antibioticum")
                        |> Expect.equal "undiluted and pre-diluted" [| mg 100N; mg 10N |]
                    }

                    test "another indication gives no pre-diluted product" {
                        liquid
                        |> predilute neo "Acute hypotensie"
                        |> Array.length
                        |> Expect.equal "only the product" 1
                    }

                    test "another department gives no pre-diluted product" {
                        liquid
                        |> predilute (Some "ICK") neonatalInfusion
                        |> Array.length
                        |> Expect.equal "only the product" 1
                    }

                    test "a patient outside the predilution gives no pre-diluted product" {
                        liquid
                        |> prediluteWith neo neonatalInfusion (fun _ -> false)
                        |> Array.length
                        |> Expect.equal "only the product" 1
                    }

                    test "a predilution for route iv matches the route INTRAVENEUS and not ORAAL" {
                        let mapping: RouteMapping[] =
                            [|
                                {
                                    Long = "INTRAVENEUS"
                                    Short = "iv"
                                }
                                {
                                    Long = "ORAAL"
                                    Short = "or"
                                }
                            |]

                        [ Some "INTRAVENEUS"; Some "ORAAL"; None ]
                        |> List.map (fun rte ->
                            predilution |> Product.Predilution.matches mapping None neo rte neonatalInfusion
                        )
                        |> Expect.equal "INTRAVENEUS, not ORAAL, any route when none is asked" [ true; false; true ]
                    }

                    test "a predilution for UMCU matches UMCU only, not another location or no location" {
                        let atUmcu = { predilution with Location = Some "UMCU" }

                        [ Some "UMCU"; Some "AMC"; None ]
                        |> List.map (fun loc ->
                            atUmcu |> Product.Predilution.matches [||] loc neo None neonatalInfusion
                        )
                        |> Expect.equal "UMCU, not AMC, not without a location" [ true; false; false ]
                    }

                    test "3 mL of 100 mg/mL with 7 mL NaCl 0,9% gives 30 mg/mL in 10 mL, labelled with both volumes" {
                        let preds =
                            [|
                                { predilution with
                                    MedVolume = 3N |> ValueUnit.singleWithUnit mL
                                    DiluentVolume = 7N |> ValueUnit.singleWithUnit mL
                                }
                            |]
                            |> Array.map (Product.ProductPredilution.create SolventSubstanceTests.parenterals)

                        match liquid |> Product.predilute [||] None neo always "" neonatalInfusion preds with
                        | [| _; pred |] ->
                            (pred |> concentration "antibioticum", pred.FormQuantities, pred.Label)
                            |> Expect.equal
                                "30 mg/mL in 10 mL"
                                (mg 30N,
                                 10N |> ValueUnit.singleWithUnit mL,
                                 "antibioticum, 3 mL verdund met 7 mL NaCl 0,9%")
                        | other -> failtest $"expected two products, got %A{other |> Array.map _.Label}"
                    }

                    test "the natrium of 3 mL of 1 mmol/mL and 7 mL NaCl 0,9% adds up to 0,4085 mmol/mL" {
                        // 3 x 1 + 7 x 0.155 = 4.085 mmol in 10 mL
                        let preds =
                            [|
                                { predilution with
                                    MedVolume = 3N |> ValueUnit.singleWithUnit mL
                                    DiluentVolume = 7N |> ValueUnit.singleWithUnit mL
                                }
                            |]
                            |> Array.map (Product.ProductPredilution.create SolventSubstanceTests.parenterals)

                        { liquid with Substances = powder.Substances }
                        |> Product.predilute [||] None neo always "" neonatalInfusion preds
                        |> Array.last
                        |> molarConcentration "natrium"
                        |> Expect.equal "0,4085 mmol/mL" (mmol (4085N / 10000N))
                    }

                    test "the undiluted product has no predilution, the pre-diluted product has 9 mL NaCl 0,9%" {
                        liquid
                        |> predilute neo neonatalInfusion
                        |> Array.map (_.Predilution >> Option.map (fun p -> p.Rule.Diluent, p.Rule.DiluentVolume))
                        |> Expect.equal
                            "None, then 9 mL NaCl 0,9%"
                            [| None; Some("NaCl 0,9%", 9N |> ValueUnit.singleWithUnit mL) |]
                    }

                    test "the pre-diluted product holds the predilution with the substances of its diluent" {
                        liquid
                        |> predilute neo neonatalInfusion
                        |> Array.tryLast
                        |> Option.bind _.Predilution
                        |> Option.map (_.DiluentSubstances >> Array.map _.Name)
                        |> Expect.equal "natrium and chloor" (Some [| "natrium"; "chloor" |])
                    }

                    test "a reconstituted and pre-diluted product holds its reconstitution and its predilution" {
                        reconstituteFor neonate
                        |> fst
                        |> Array.collect (predilute neo neonatalInfusion)
                        |> Array.map (fun p ->
                            p.Reconstitution |> Array.map _.Rule.Solvent, p.Predilution |> Option.map _.Rule.Diluent
                        )
                        |> Expect.equal
                            "water, then water and NaCl 0,9%"
                            [| ([| "water" |], None); ([| "water" |], Some "NaCl 0,9%") |]
                    }

                    test "another indication gives no product with a predilution" {
                        liquid
                        |> predilute neo "Acute hypotensie"
                        |> Array.choose _.Predilution
                        |> Expect.isEmpty "no predilution"
                    }

                    test "a diluent without a parenteral product adds no substances" {
                        predilution
                        |> Product.ProductPredilution.create [||]
                        |> _.DiluentSubstances
                        |> Expect.isEmpty "no substances"
                    }

                    test "a neonatal dose rule is reconstituted and then pre-diluted" {
                        let dr =
                            let dr = RuleCheckTests.doseRule "antibioticum" [||]

                            { dr with
                                Indication = neonatalInfusion
                                Route = ""
                                ComponentLimits =
                                    dr.ComponentLimits |> Array.map (fun cl -> { cl with Products = [| powder |] })
                            }

                        dr
                        |> DoseRule.reconstitute [||] None neo (Product.Reconstitution.matchesPatient neonate)
                        |> fst
                        |> DoseRule.predilute [||] None neo always preds
                        |> _.ComponentLimits
                        |> Array.collect _.Products
                        |> Array.map (concentration "antibioticum")
                        |> Expect.equal "reconstituted and pre-diluted" [| mg 10N; mg 1N |]
                    }

                    testList
                        "PrescriptionRule.filter"
                        [
                            // the components of the electrolyte mixture have the GPK "", and the mixture has
                            // another indication and no department
                            let preds =
                                [|
                                    { predilution with
                                        GPK = ""
                                        Indication = None
                                        Department = None
                                    }
                                |]
                                |> Array.map (Product.ProductPredilution.create SolventSubstanceTests.parenterals)

                            let diluents preds =
                                { Filter.doseFilter with PatientData = LimitingSolutionRuleTests.patient (Some 10N) }
                                |> PrescriptionRule.filter
                                    (fun _ -> false)
                                    [| LimitingSolutionRuleTests.withoutLimits |]
                                    [| LimitingSolutionRuleTests.limitsBoth |]
                                    [||]
                                    preds
                                    RuleCheckTests.ivRouteMapping
                                |> Result.map (
                                    Array.collect (
                                        _.DoseRule.ComponentLimits
                                        >> Array.map (
                                            _.Products >> Array.map (_.Predilution >> Option.map _.Rule.Diluent)
                                        )
                                    )
                                )

                            test "pre-dilutes the products of each component next to the undiluted product" {
                                preds
                                |> diluents
                                |> Expect.equal
                                    "undiluted and pre-diluted, per component"
                                    (Ok [| [| None; Some "NaCl 0,9%" |]; [| None; Some "NaCl 0,9%" |] |])
                            }

                            test "without predilutions the products stay undiluted" {
                                [||]
                                |> diluents
                                |> Expect.equal "undiluted, per component" (Ok [| [| None |]; [| None |] |])
                            }
                        ]
                ]


    module SolutionRulePrintTests =

        open Informedica.GenCore.Lib.Measures

        module Fixtures =

            let rule: SolutionRule =
                {
                    Id = HashId.empty
                    DataId = RuleDataId.empty
                    SourceText = ""
                    GPKs = [||]
                    HPKs = [||]
                    ShelfLife = None
                    StorageCondition = ""
                    MinPh = None
                    MaxPh = None
                    SameLine = [||]
                    NotSameLine = [||]
                    Notes = ""
                    PrepText = ""
                    AdminText = ""
                    Generic = "paracetamol"
                    Form = None
                    Route = "iv"
                    Indication = None
                    DoseType = NoDoseType
                    PatientCategory = PatientCategory.empty
                    Dose = MinMax.empty
                    AdjustUnit = None
                    Diluents = [||]
                    SolutionLimit = SolutionRule.SolutionLimit.empty
                    DilutionLimits = [||]
                }


            let mL v = v |> ValueUnit.singleWithUnit Units.Volume.milliLiter


            let minute v = v |> ValueUnit.singleWithUnit Units.Time.minute


            let withVolume v (r: SolutionRule) =
                { r with
                    SolutionLimit =
                        { r.SolutionLimit with Volume = { MinMax.empty with Max = v |> mL |> Inclusive |> Some } }
                }


            let product =
                { Product.create "paracetamol" "" "iv" [||] with
                    GPK = "1"
                    Label = "PARACETAMOL 10MG/ML"
                }


            /// The paracetamol solution rule with the product.
            let withProduct =
                { rule with
                    DilutionLimits =
                        [|
                            { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "paracetamol") with
                                Products = [| product |]
                            }
                        |]
                }


            /// A predilution of 1 mL of the product with 9 mL NaCl 0,9% for every patient.
            let predilution: Predilution =
                {
                    GPK = "1"
                    Route = "iv"
                    Indication = None
                    Location = None
                    Department = None
                    MinAge = None
                    MaxAge = None
                    MinWeight = None
                    MaxWeight = None
                    MedVolume = 1N |> mL
                    DiluentVolume = 9N |> mL
                    Diluent = "NaCl 0,9%"
                }


            let pred r : ProductPredilution =
                {
                    Rule = r
                    DiluentSubstances = [||]
                }


            let neo = { predilution with Department = Some "NEO" } |> pred


            let ick = { predilution with Department = Some "ICK" } |> pred


        let tests =
            testList
                "SolutionRule.Print"
                [
                    test "a rule without diluents gives the title, the route and an undiluted administration" {
                        [| Fixtures.rule |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.equal
                            "title, route and undiluted"
                            "# paracetamol\n\n**Toedieningsweg:** iv\n\n## Bereiden en toedienen\n\n### Alle patiënten\n\n- **Verdunnen:** onverdund toedienen\n"
                    }

                    test "the condition is one line with the department, the patient and the access" {
                        { Fixtures.rule with
                            PatientCategory =
                                { PatientCategory.empty with
                                    Department = Some "AICU"
                                    Access = CVL
                                }
                        }
                        |> SolutionRule.Print.condition false
                        |> Expect.equal "ICC and central" "ICC · centraal"
                    }

                    test "the route is in the condition only when the rules have more routes" {
                        [| Fixtures.rule; { Fixtures.rule with Route = "im" } |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains "a condition per route" "### im"
                    }

                    test "rules with the same condition share one heading" {
                        [|
                            Fixtures.rule |> Fixtures.withVolume 50N
                            Fixtures.rule |> Fixtures.withVolume 100N
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains
                            "one heading, two alternatives"
                            "### Alle patiënten\n\n- **Verdunnen:** in een volume van max. 50 mL\n\n**of**\n\n- **Verdunnen:** in een volume van max. 100 mL"
                    }

                    test "a rule without volume and diluents is given undiluted" {
                        Fixtures.rule
                        |> SolutionRule.Print.dilutionStep ""
                        |> Expect.equal "undiluted" "onverdund toedienen"
                    }

                    test "a dilution is a step with the quantity, the volume and the diluents" {
                        let nacl = Product.create "NaCl 0,9%" "" "iv" [||]
                        let gluc = Product.create "gluc 5%" "" "iv" [||]

                        { Fixtures.rule with Diluents = [| nacl; gluc |] }
                        |> Fixtures.withVolume 50N
                        |> SolutionRule.Print.dilutionStep "80 mg"
                        |> Expect.equal "the step" "verdun 80 mg tot max. 50 mL met NaCl 0,9% of gluc 5%"
                    }

                    test "a product that requires reconstitution without a rule says so" {
                        { Product.create "meropenem" "" "iv" [||] with
                            Label = "MEROPENEM 500MG"
                            RequiresReconstitution = true
                        }
                        |> SolutionRule.Print.reconstitutionLines
                        |> Expect.equal "no dangling text" [ "- **MEROPENEM 500MG:** geen oplosvoorschrift bekend" ]
                    }

                    test "a reconstitution rule without a department makes the line apply to every department" {
                        { Product.create "meropenem" "" "iv" [||] with
                            Label = "MEROPENEM 500MG"
                            RequiresReconstitution = true
                            Reconstitution =
                                [|
                                    ReconstitutionPatientTests.reconstitution
                                    { ReconstitutionPatientTests.reconstitution with Department = Some "ICK" }
                                |]
                                |> Array.map (Product.ProductReconstitution.create [||])
                        }
                        |> SolutionRule.Print.reconstitutionLines
                        |> Expect.equal "no department" [ "- **MEROPENEM 500MG:** los op in 10 mL water (iv)" ]
                    }

                    test "a single dilution target that is not the medication is named" {
                        let limit =
                            { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "amoxicilline") with
                                Quantity =
                                    { MinMax.empty with
                                        Max = 500N |> ValueUnit.singleWithUnit Units.Mass.milliGram |> Inclusive |> Some
                                    }
                            }

                        [|
                            { Fixtures.rule with
                                Generic = "amoxicilline/clavulaanzuur"
                                DilutionLimits = [| limit |]
                            }
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains
                            "the target by name"
                            "- **Hoeveelheid en concentratie:**\n    - amoxicilline: max. 500 mg"
                    }

                    test "reconstitution rules that differ only in the department give one line" {
                        let rule dep : Reconstitution =
                            { ReconstitutionPatientTests.reconstitution with
                                Department = Some dep
                                MinAge = Some 28N
                                MaxAge = Some 365N
                                MinWeight = Some 3000N
                                MaxWeight = Some 10000N
                                ExpansionVolume = Some(1N / 2N |> ValueUnit.singleWithUnit Units.Volume.milliLiter)
                                Notes = Some "voorzichtig zwenken"
                            }

                        { Product.create "meropenem" "" "iv" [||] with
                            Label = "MEROPENEM 500MG"
                            RequiresReconstitution = true
                            Reconstitution =
                                [| rule "ICK"; rule "NEO" |]
                                |> Array.map (Product.ProductReconstitution.create [||])
                        }
                        |> SolutionRule.Print.reconstitutionLines
                        |> Expect.equal
                            "one line with both departments"
                            [
                                "- **MEROPENEM 500MG:** los op in 10 mL water (iv · ICK, NEO · leeftijd 4 weken tot 1 jaar · gewicht 3 kg tot 10 kg)\n    - volumetoename: 0,5 mL\n    - voorzichtig zwenken"
                            ]
                    }

                    test "the sections come in the order of the work" {
                        let md =
                            [|
                                { Fixtures.rule with
                                    ShelfLife = Some(Fixtures.minute 1440N)
                                    MinPh = Some 4.5m<pH>
                                    MaxPh = Some 7m<pH>
                                    SameLine = [| "morfine" |]
                                    Notes = "tienvoudige verdunning"
                                }
                                |> Fixtures.withVolume 50N
                            |]
                            |> SolutionRule.Print.toMarkdown "" [||]

                        [
                            "## Bereiden en toedienen"
                            "## Houdbaarheid"
                            "## pH"
                            "## Via dezelfde lijn"
                            "## Bijzonderheden"
                        ]
                        |> List.map md.IndexOf
                        |> fun ixs -> ixs |> List.forall ((<=) 0) && ixs = List.sort ixs
                        |> Expect.isTrue $"the sections in order in:\n%s{md}"
                    }

                    test "a value that is the same for every rule is given once" {
                        [|
                            { Fixtures.rule with ShelfLife = Some(Fixtures.minute 1440N) }
                            { Fixtures.rule with
                                ShelfLife = Some(Fixtures.minute 1440N)
                                PatientCategory = { PatientCategory.empty with Department = Some "NEO" }
                            }
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains "one line" "## Houdbaarheid na bereiding\n\n- 24 uur\n"
                    }

                    test "a value that differs between rules is given in the instruction of each rule" {
                        [|
                            { Fixtures.rule with
                                ShelfLife = Some(Fixtures.minute 1440N)
                                PatientCategory = { PatientCategory.empty with Department = Some "ICK" }
                            }
                            { Fixtures.rule with
                                ShelfLife = Some(Fixtures.minute 90N)
                                PatientCategory = { PatientCategory.empty with Department = Some "NEO" }
                            }
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> fun md ->
                            md
                            |> Expect.stringContains
                                "ICK"
                                "### ICK\n\n- **Verdunnen:** onverdund toedienen\n- **Houdbaar na bereiding:** 24 uur"
                            md
                            |> Expect.stringContains
                                "NEO"
                                "### NEO\n\n- **Verdunnen:** onverdund toedienen\n- **Houdbaar na bereiding:** 90 minuten"
                            md.Contains "## Houdbaarheid" |> Expect.isFalse "no section"
                    }

                    test "a shelf life of 0 minutes is given as it is" {
                        Fixtures.minute 0N
                        |> SolutionRule.Print.shelfLifeToString
                        |> Expect.equal "0 minuten" "0 minuten"
                    }


                    test "the pH has a decimal comma" {
                        { Fixtures.rule with
                            MinPh = Some 4.5m<pH>
                            MaxPh = Some 4.5m<pH>
                        }
                        |> SolutionRule.Print.phRange
                        |> Expect.equal "one value" "4,5"
                    }

                    testList
                        "the pH range"
                        [
                            for minPh, maxPh, expected in
                                [
                                    Some 4.5m<pH>, Some 7m<pH>, "4,5 - 7"
                                    Some 4.5m<pH>, None, "vanaf 4,5"
                                    None, Some 7m<pH>, "tot 7"
                                ] do
                                test $"is %s{expected}" {
                                    { Fixtures.rule with
                                        MinPh = minPh
                                        MaxPh = maxPh
                                    }
                                    |> SolutionRule.Print.phRange
                                    |> Expect.equal "the range" expected
                                }
                        ]

                    test "the instruction gives the preparation text and the administration text" {
                        [|
                            { Fixtures.rule with
                                PrepText = "oplossen in 10 mL"
                                AdminText = "over 30 min"
                            }
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains
                            "the preparation first, the administration last"
                            "- **Bereiden:** oplossen in 10 mL\n- **Verdunnen:** onverdund toedienen\n- **Toedienen:** over 30 min\n"
                    }

                    test "same line values that every rule gives are a section" {
                        let r =
                            { Fixtures.rule with
                                SameLine = [| "morfine" |]
                                NotSameLine = [| "amiodaron" |]
                            }

                        [|
                            r
                            { r with PatientCategory = { PatientCategory.empty with Department = Some "NEO" } }
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> Expect.stringContains
                            "one section"
                            "## Via dezelfde lijn\n\n- **Wel:** morfine\n- **Niet:** amiodaron\n"
                    }

                    test "same line values that differ between alternatives are given in each alternative" {
                        [|
                            { Fixtures.rule with SameLine = [| "morfine" |] } |> Fixtures.withVolume 50N
                            { Fixtures.rule with NotSameLine = [| "morfine" |] } |> Fixtures.withVolume 100N
                        |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> fun md ->
                            md
                            |> Expect.stringContains
                                "the alternatives with their own line values"
                                "- **Verdunnen:** in een volume van max. 50 mL\n- **Wel via dezelfde lijn:** morfine\n\n**of**\n\n- **Verdunnen:** in een volume van max. 100 mL\n- **Niet via dezelfde lijn:** morfine\n"

                            md.Contains "## Via dezelfde lijn" |> Expect.isFalse "no section"
                    }

                    test "a predilution rule gives a line with the volumes, the diluent and the route" {
                        Fixtures.product
                        |> SolutionRule.Print.predilutionLines [| Fixtures.predilution |> Fixtures.pred |]
                        |> Expect.equal "one line" [ "- **PARACETAMOL 10MG/ML:** verdun 1 mL met 9 mL NaCl 0,9% (iv)" ]
                    }

                    test "a predilution rule that names an indication and a department shows both" {
                        let pred =
                            { Fixtures.predilution with
                                Indication = Some "sepsis"
                                Department = Some "NEO"
                            }
                            |> Fixtures.pred

                        Fixtures.product
                        |> SolutionRule.Print.predilutionLines [| pred |]
                        |> Expect.equal
                            "indication and department"
                            [
                                "- **PARACETAMOL 10MG/ML:** verdun 1 mL met 9 mL NaCl 0,9% (iv · sepsis · NEO)"
                            ]
                    }

                    test "predilution rules that differ only in the department give one line" {
                        Fixtures.product
                        |> SolutionRule.Print.predilutionLines [| Fixtures.neo; Fixtures.ick |]
                        |> Expect.equal
                            "one line"
                            [ "- **PARACETAMOL 10MG/ML:** verdun 1 mL met 9 mL NaCl 0,9% (iv · NEO, ICK)" ]
                    }

                    test "a predilution rule with a location writes it after the route" {
                        Fixtures.product
                        |> SolutionRule.Print.predilutionLines
                            [| { Fixtures.predilution with Location = Some "IC" } |> Fixtures.pred |]
                        |> Expect.equal
                            "the location"
                            [ "- **PARACETAMOL 10MG/ML:** verdun 1 mL met 9 mL NaCl 0,9% (iv · IC)" ]
                    }

                    test "predilution rules that differ only in the location give a line each" {
                        Fixtures.product
                        |> SolutionRule.Print.predilutionLines
                            [|
                                { Fixtures.predilution with Location = Some "IC" } |> Fixtures.pred
                                { Fixtures.predilution with Location = Some "PICU" } |> Fixtures.pred
                            |]
                        |> Expect.hasLength "two lines" 2
                    }

                    test "a reconstitution rule with a location writes it after the route" {
                        { Product.create "meropenem" "" "iv" [||] with
                            Label = "MEROPENEM 500MG"
                            RequiresReconstitution = true
                            Reconstitution =
                                [| { ReconstitutionPatientTests.reconstitution with Location = Some "IC" } |]
                                |> Array.map (Product.ProductReconstitution.create [||])
                        }
                        |> SolutionRule.Print.reconstitutionLines
                        |> Expect.equal "the location" [ "- **MEROPENEM 500MG:** los op in 10 mL water (iv · IC)" ]
                    }

                    test "a predilution rule of another product gives no line" {
                        { Fixtures.product with GPK = "2" }
                        |> SolutionRule.Print.predilutionLines [| Fixtures.neo |]
                        |> Expect.isEmpty "no line"
                    }

                    test "a medication with a predilution rule shows the section Voorverdunnen" {
                        [| Fixtures.withProduct |]
                        |> SolutionRule.Print.toMarkdown "" [| Fixtures.predilution |> Fixtures.pred |]
                        |> Expect.stringContains
                            "the section"
                            "## Voorverdunnen\n\n- **PARACETAMOL 10MG/ML:** verdun 1 mL met 9 mL NaCl 0,9% (iv)\n"
                    }

                    test "a medication without predilution rules shows no section Voorverdunnen" {
                        [| Fixtures.withProduct |]
                        |> SolutionRule.Print.toMarkdown "" [||]
                        |> fun md -> md.Contains "Voorverdunnen"
                        |> Expect.isFalse "no section"
                    }
                ]


    module SolutionRulePredilutionFilterTests =

        module Fixtures = SolutionRulePrintTests.Fixtures


        /// A route mapping with the routes iv and im.
        let routes: RouteMapping[] =
            [|
                {
                    Long = "iv"
                    Short = "iv"
                }
                {
                    Long = "im"
                    Short = "im"
                }
            |]


        let filter pat preds =
            preds |> SolutionRule.filterPredilutions routes pat [| Fixtures.withProduct |]


        let neoPatient = TestPatient.unknown |> TestPatient.withDepartment (Some "NEO")


        let tests =
            testList
                "SolutionRule.filterPredilutions"
                [
                    test "a lookup without patient data keeps every department" {
                        [| Fixtures.neo; Fixtures.ick; Fixtures.predilution |> Fixtures.pred |]
                        |> filter TestPatient.unknown
                        |> Expect.hasLength "all three" 3
                    }

                    test "patient data with an age and without a department keep only the rules for every department" {
                        [| Fixtures.neo; Fixtures.ick; Fixtures.predilution |> Fixtures.pred |]
                        |> filter (TestPatient.unknown |> TestPatient.withAgeInDays 7)
                        |> Array.map _.Rule.Department
                        |> Expect.equal "the rule without a department" [| None |]
                    }

                    test "patient data with a department keep the rules for that department and for any" {
                        [| Fixtures.neo; Fixtures.ick; Fixtures.predilution |> Fixtures.pred |]
                        |> filter neoPatient
                        |> Array.map _.Rule.Department
                        |> Expect.equal "NEO and every department" [| Some "NEO"; None |]
                    }

                    test "a predilution rule for another route is left out" {
                        [| { Fixtures.predilution with Route = "im" } |> Fixtures.pred |]
                        |> filter TestPatient.unknown
                        |> Expect.isEmpty "no im rule for an iv solution rule"
                    }

                    test "patient data with a department and an age keep the rules for both" {
                        let young =
                            { Fixtures.predilution with
                                Department = Some "NEO"
                                MaxAge = Some 28N
                            }
                            |> Fixtures.pred

                        let old =
                            { Fixtures.predilution with
                                Department = Some "NEO"
                                MinAge = Some 365N
                            }
                            |> Fixtures.pred

                        [| young; old; Fixtures.ick |]
                        |> filter (neoPatient |> TestPatient.withAgeInDays 7)
                        |> Expect.equal "the NEO rule up to 28 days" [| young |]
                    }

                    test "the indication is not filtered" {
                        [| { Fixtures.predilution with Indication = Some "sepsis" } |> Fixtures.pred |]
                        |> filter neoPatient
                        |> Expect.hasLength "kept" 1
                    }
                ]


    module SolutionRuleProductTests =

        /// A morfine injection of GPK 148881 with the trade product 1001.
        let injection =
            { ProductFilterTests.baseProd with
                GPK = "148881"
                Generic = "morfine"
                Form = "injectievloeistof"
                TradeProducts = [ ProductFilterTests.trade "1001" "" [] ]
            }


        /// A morfine infusion of GPK 134538 with the trade product 2001.
        let infusion =
            { injection with
                GPK = "134538"
                Form = "infusievloeistof"
                TradeProducts = [ ProductFilterTests.trade "2001" "" [] ]
            }


        /// A solution rule with the GPKs and the HPKs.
        let rule gpks hpks =
            { SolutionRuleFilterTests.rule "any" PatientCategory.empty with
                GPKs = gpks
                HPKs = hpks
            }


        let tests =
            testList
                "SolutionRule.appliesToProducts"
                [
                    test "a rule without GPKs and HPKs applies to every product" {
                        rule [||] [||]
                        |> SolutionRule.appliesToProducts [| infusion |]
                        |> Expect.isTrue "applies"
                    }

                    test "a rule without GPKs and HPKs applies to a dose rule without products" {
                        rule [||] [||] |> SolutionRule.appliesToProducts [||] |> Expect.isTrue "applies"
                    }

                    test "a rule with GPKs applies to a product with one of the GPKs" {
                        rule [| "148881" |] [||]
                        |> SolutionRule.appliesToProducts [| injection |]
                        |> Expect.isTrue "applies"
                    }

                    test "a rule with GPKs does not apply to a product with another GPK" {
                        rule [| "148881" |] [||]
                        |> SolutionRule.appliesToProducts [| infusion |]
                        |> Expect.isFalse "does not apply"
                    }

                    test "a rule with GPKs applies when one of several products has one of the GPKs" {
                        rule [| "148881" |] [||]
                        |> SolutionRule.appliesToProducts [| infusion; injection |]
                        |> Expect.isTrue "applies"
                    }

                    test "a rule with GPKs does not apply to a dose rule without products" {
                        rule [| "148881" |] [||]
                        |> SolutionRule.appliesToProducts [||]
                        |> Expect.isFalse "does not apply"
                    }

                    test "a rule with HPKs applies to a product with a trade product with one of the HPKs" {
                        rule [||] [| "1001" |]
                        |> SolutionRule.appliesToProducts [| injection |]
                        |> Expect.isTrue "applies"
                    }

                    test "a rule with HPKs does not apply to a product without a trade product with one of the HPKs" {
                        rule [||] [| "1001" |]
                        |> SolutionRule.appliesToProducts [| infusion |]
                        |> Expect.isFalse "does not apply"
                    }

                    test "a rule with GPKs and HPKs needs a product with one of the GPKs and one of the HPKs" {
                        rule [| "148881" |] [| "2001" |]
                        |> SolutionRule.appliesToProducts [| injection; infusion |]
                        |> Expect.isFalse "does not apply"
                    }
                ]


    [<Tests>]
    let tests =
        testList
            "GenForm Tests"
            [
                DoseLimitTests.tests
                AdjustDoseLimitTests.tests
                MaxQtyConflictTests.tests
                PatientCategoryTests.tests
                AdultTests.tests
                RenalReductionTests.tests
                PatientTests.tests
                RulesReadPatientDataTests.tests
                PatientDtoTests.tests
                AccessDeviceTests.tests
                DepartmentTests.tests
                LocationTests.tests
                ReconstitutionPatientTests.tests
                SolventSubstanceTests.tests
                PredilutionProductTests.tests
                FilterOptionsTests.tests
                DoseTypeTests.tests
                LimitTargetTests.tests
                GenericLabelTests.tests
                ProductFilterTests.tests
                HashIdTests.tests
                MessageContentTests.tests
                MessageGroupTests.tests
                ProductIdTests.tests
                DoseRuleProductTests.tests
                DoseRuleToDataTests.tests
                FormularyProductTests.tests
                FormRouteTests.tests
                ReconstitutionTests.tests
                PredilutionTests.tests
                ProductNameTests.tests
                VirtualProductTests.tests
                DoseRuleRoundtripTests.tests
                AdultAgeTests.tests
                CheckTests.tests
                SourceLinkTests.tests
                DoseRulePrintTests.tests
                DoseRuleIdTests.tests
                SolutionRuleFilterTests.tests
                SolutionRuleLookupTests.tests
                ResourceRegistryTests.tests
                SourceOnlyLoadTests.tests
                CachedProviderTests.tests
                LoadTimeTests.tests
                DepartmentsTests.tests
                RuleCheckTests.tests
                RuleUnitTests.tests
                RenalUnitTests.tests
                RenalUnitTests.rangeTests
                RuleRefusalTests.tests
                DoseTypeValueTests.tests
                MaxTimeTests.tests
                PrescribableTests.tests
                RuleSetTests.tests
                LinkRuleTests.tests
                LimitingSolutionRuleTests.tests
                NarrowingTests.tests
                PrescriptionRuleCacheTests.tests
                LoadWithoutLimitsTests.tests
                ConflictingLimitTests.tests
                RepeatedTargetTests.tests
                SolutionRuleAdjustUnitTests.tests
                SolutionRuleRangeTests.tests
                FormRouteRangeTests.tests
                SolutionRuleColumnTests.tests
                SolutionRuleAdjustUnitPairTests.tests
                SolutionRuleAdjustUnitCheckTests.tests
                SolutionRulePrintTests.tests
                SolutionRulePredilutionFilterTests.tests
                SolutionRuleProductTests.tests
            ]
