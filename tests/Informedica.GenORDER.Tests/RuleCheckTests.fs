/// The rule check on new patient data: the same picks looked up for the patient of the order
/// context and for the current patient; no rule, or other rules, gives the general notice.
module RuleCheckTests

open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Ranges
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData


module Fixture =

    open OrderPlanTests

    let logger = DataUpdateFixtures.logger
    let limit v = Some(BigRational.FromInt v)
    let counted = SolutionRuleComparison.Counted
    let ignored = SolutionRuleComparison.Ignored

    /// Rule A up to 10 kg and rule B from 10 kg, with another maximum dose.
    let rows maxB =
        let row max (cat: PatientCategoryData -> PatientCategoryData) =
            let r = RuleFixtures.row "ICK"

            { r with
                Patient = r.Patient |> cat
                ScheduleData =
                    { r.ScheduleData with DoseLimitData = { r.ScheduleData.DoseLimitData with MaxQty = limit max } }
            }

        [|
            row 100 (fun c -> { c with MaxWeight = Some(BigRational.FromInt 10000) })
            row maxB (fun c -> { c with MinWeight = Some(BigRational.FromInt 10000) })
        |]

    let provider maxB =
        RulesOf(rows maxB |> RuleFixtures.rules) :> Resources.IResourceProvider

    /// One rule of at least 15 mg/kg with a maximum of 1000 mg.
    let perKgWithMaximum () =
        let row =
            RuleFixtures.rowFor
                "koorts"
                "kg"
                (fun dl ->
                    { dl with
                        MaxQty = limit 1000
                        MinQtyAdj = limit 15
                    }
                )
                id

        RulesOf(RuleFixtures.rules [| row |]) :> Resources.IResourceProvider

    let patient = DataUpdateFixtures.patient

    let order = DataUpdateFixtures.order

    let context provider pat =
        { OrderContext.create logger provider pat with Scenarios = [| DataUpdateFixtures.scenario order.Value |] }

    /// The context at 9.5 kg, with the provider of rule A and B.
    let start () =
        let p = provider 200
        p, context p (patient (19N / 2N))

    /// The rules of the context at 9.5 kg.
    let rules () =
        let p, ctx = start ()

        ctx
        |> OrderContext.rulesFor logger p ctx.PatientData
        |> Result.defaultWith (fun msgs -> failtest $"no rules: %A{msgs}")

    /// A solution rule to compare with.
    let solutionRules () =
        (OrderPlanTests.UndilutedVancomycin() :> Resources.IResourceProvider).GetSolutionRules()

    let withSolutionRules rs =
        rs |> Array.map (fun r -> { r with SolutionRules = solutionRules () })

    let renalRule: RenalRule =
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
            RenalLimits = [||]
        }

    /// The order with two doses from one preparation.
    let twoDoses (ord: Order) =
        { ord with
            Order.Orderable.DoseCount =
                ord.Orderable.DoseCount
                |> OrderVariable.Count.setToNonZeroPositive
                |> OrderVariable.Count.toOrdVar
                |> OrderVariable.tryConstrain (2N |> ValueUnit.singleWithUnit Units.Count.times)
                |> Option.get
                |> Count
        }

    /// Whether the rules no longer apply to the order for the current patient.
    let verdict provider current (ctx: OrderContext) =
        let rules pat = ctx |> OrderContext.rulesFor logger provider pat

        OrderContext.rulesVerdict logger order.Value (rules ctx.PatientData) (rules current)

    /// Whether the rules no longer apply after the patient data move from the start patient to the current
    /// patient.
    let checkPatients provider start current = context provider start |> verdict provider current

    let check provider start current = checkPatients provider (patient start) (patient current)

    let onData = DataUpdateFixtures.onData

    /// A provider with two rules of the suppository with the same dose limits. The function a changes the patient
    /// category of the first rule, the function b that of the second rule.
    let twoCategories a b =
        let row cat =
            let r = RuleFixtures.row "ICK"
            { r with Patient = r.Patient |> cat }

        RulesOf([| row a; row b |] |> RuleFixtures.rules) :> Resources.IResourceProvider

    /// A rule below 0.5 m2 and a rule from 0.5 m2.
    let bsaRules () =
        let half = Some(1N / 2N)
        twoCategories (fun c -> { c with MaxBSA = half }) (fun c -> { c with MinBSA = half })

    /// A rule for location A and a rule for location B.
    let locationRules () =
        twoCategories (fun c -> { c with Location = "A" }) (fun c -> { c with Location = "B" })

    /// A patient of 10 kg with the height in cm. At 10 kg, a height of 75 or 80 cm gives a BSA below 0.5 m2,
    /// and a height of 100 cm gives a BSA above 0.5 m2.
    let withHeight cm = RuleFixtures.patient (Some 1N) false (Some 10N) (Some cm)

    /// A patient of 10 kg at the location.
    let atLocation loc = { patient 10N with Location = Some loc }

    /// The number of rules found for the patient.
    let ruleCount provider pat =
        context provider pat
        |> OrderContext.rulesFor logger provider pat
        |> Result.map Array.length


[<Tests>]
let tests =
    testList
        "the rule check on new patient data"
        [
            test "the rules are found for both sides of 10 kg" {
                let p, ctx = Fixture.start ()
                let rules w =
                    ctx |> OrderContext.rulesFor Fixture.logger p (Fixture.patient w)

                rules (19N / 2N) |> Result.map Array.length |> Expect.equal "rule A" (Ok 1)
                rules (21N / 2N) |> Result.map Array.length |> Expect.equal "rule B" (Ok 1)
            }

            test "a context gets the same rules from both lookups" {
                let p, ctx = Fixture.start ()
                let _, found = ctx |> OrderContext.getRules Fixture.logger p

                match found, ctx |> OrderContext.rulesFor Fixture.logger p ctx.PatientData with
                | Ok a, Ok b -> PrescriptionRule.sameRules Fixture.counted a b |> Expect.isTrue "the same"
                | other -> failtest $"no rules: %A{other}"
            }

            test "the same rule at another weight gives no notice" {
                Fixture.check (Fixture.provider 200) (19N / 2N) 9N
                |> Expect.equal "rule A at both" (Some false)
            }

            test "9.5 to 10.5 kg crosses into rule B: notice" {
                Fixture.check (Fixture.provider 200) (19N / 2N) (21N / 2N)
                |> Expect.equal "notice" (Some true)
            }

            test "9.5 to 11 kg still has the notice, the context keeps rule A" {
                Fixture.check (Fixture.provider 200) (19N / 2N) 11N
                |> Expect.equal "notice" (Some true)
            }

            test "back to 9.5 kg clears the notice" {
                Fixture.check (Fixture.provider 200) (19N / 2N) (19N / 2N)
                |> Expect.equal "no notice" (Some false)
            }

            test "another rule row with the same limits also gives a notice" {
                Fixture.check (Fixture.provider 100) (19N / 2N) (21N / 2N)
                |> Expect.equal "notice" (Some true)
            }

            test "the BSA rules are found below and above 0.5 m2" {
                let p = Fixture.bsaRules ()

                [ 75N; 80N; 100N ]
                |> List.map (Fixture.withHeight >> Fixture.ruleCount p)
                |> Expect.equal "one rule each" [ Ok 1; Ok 1; Ok 1 ]
            }

            test "the location rules are found at each location" {
                let p = Fixture.locationRules ()

                [ "A"; "B" ]
                |> List.map (Fixture.atLocation >> Fixture.ruleCount p)
                |> Expect.equal "one rule each" [ Ok 1; Ok 1 ]
            }

            test "a BSA that moves into the other BSA range gives a notice" {
                Fixture.checkPatients (Fixture.bsaRules ()) (Fixture.withHeight 80N) (Fixture.withHeight 100N)
                |> Expect.equal "notice" (Some true)
            }

            test "a BSA that changes within one BSA range gives no notice" {
                Fixture.checkPatients (Fixture.bsaRules ()) (Fixture.withHeight 80N) (Fixture.withHeight 75N)
                |> Expect.equal "no notice" (Some false)
            }

            test "a patient who moves to the other location gives a notice" {
                Fixture.checkPatients (Fixture.locationRules ()) (Fixture.atLocation "A") (Fixture.atLocation "B")
                |> Expect.equal "notice" (Some true)
            }

            test "no rule for the current patient gives a notice" {
                let p, ctx = Fixture.start ()

                let other = { Fixture.patient (19N / 2N) with Age = None } |> SamplePatients.withWeight None

                ctx |> Fixture.verdict p other |> Expect.equal "notice" (Some true)
            }

            test "a per kg rule with a maximum gives no notice while the maximum is not reached" {
                Fixture.check (Fixture.perKgWithMaximum ()) 40N 45N
                |> Expect.equal "no notice" (Some false)
            }

            test "a per kg rule rewritten at its maximum is the same rule: no notice" {
                Fixture.check (Fixture.perKgWithMaximum ()) 55N 70N
                |> Expect.equal "no notice" (Some false)
            }

            test "a lookup that fails gives no verdict, whichever lookup it is" {
                let failed =
                    Error
                        [
                            Message.Info(MessageContent.create MessageKind.LoadFailed [] "no rules loaded")
                        ]
                let ok = Ok(Fixture.rules ())
                let verdict = OrderContext.rulesVerdict Fixture.logger Fixture.order.Value

                verdict failed ok |> Expect.isNone "at the context"
                verdict ok failed |> Expect.isNone "for the current patient"
            }

            test "a data update calculates the order and the context keeps its patient" {
                let p, ctx = Fixture.start ()
                let current = ctx.PatientData |> SamplePatients.withWeightInKg 20m
                let after = ctx |> Fixture.onData p current

                after.PatientData |> Expect.equal "the patient of the rules" ctx.PatientData

                after.Scenarios[0].Order
                |> Order.adjustValue
                |> Option.map ValueUnit.getValue
                |> Expect.equal
                    "the order follows"
                    (current |> CorePatientData.weightInKg |> Option.map ValueUnit.getValue)
            }

            test "a data update puts the notice on the order and the text, and a new update takes it off" {
                let p, ctx = Fixture.start ()

                let notice (c: OrderContext) =
                    c.Scenarios[0].RulesNoLongerApply,
                    c.Scenarios[0].Prescription
                    |> Array.exists (Array.contains (OrderScenario.rulesNotice |> Warning))

                let moved = ctx |> Fixture.onData p (Fixture.patient (21N / 2N))

                moved |> notice |> Expect.equal "on" (true, true)

                moved
                |> Fixture.onData p (Fixture.patient (19N / 2N))
                |> notice
                |> Expect.equal "off" (false, false)
            }

            test "the order holds one dose" {
                Fixture.order.Value |> Order.isOneDose |> Expect.isTrue "one"
                Fixture.order.Value
                |> Fixture.twoDoses
                |> Order.isOneDose
                |> Expect.isFalse "two"
            }

            test "with a renal rule the whole rule counts, so another renal band is another rule" {
                let renal =
                    Fixture.rules ()
                    |> Array.map (fun r -> { r with RenalRules = [| Fixture.renalRule |] })

                let band =
                    renal
                    |> Array.map (fun r ->
                        { r with DoseRule = { r.DoseRule with RenalRuleSource = Some "another band" } }
                    )

                PrescriptionRule.sameRules Fixture.ignored renal band
                |> Expect.isFalse "other rules"
            }

            test "a renal rule that starts to apply counts as other rules" {
                let rules = Fixture.rules ()
                let renal = rules |> Array.map (fun r -> { r with RenalRules = [| Fixture.renalRule |] })

                PrescriptionRule.sameRules Fixture.ignored rules renal
                |> Expect.isFalse "other rules"
            }

            testList
                "solution rules"
                [
                    test "count with one dose, as when a central line is removed and its rule goes" {
                        let rules = Fixture.rules ()

                        PrescriptionRule.sameRules Fixture.counted (rules |> Fixture.withSolutionRules) rules
                        |> Expect.isFalse "other rules"
                    }

                    test "are ignored with more doses" {
                        let rules = Fixture.rules ()

                        PrescriptionRule.sameRules Fixture.ignored (rules |> Fixture.withSolutionRules) rules
                        |> Expect.isTrue "the same rules"
                    }
                ]
        ]
