/// What the pages can do with the patient draft, and what they say when it is not enough.
module Informedica.GenPRES.Client.Core.Tests.Policies.PatientReadinessPolicyTests

open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Policies
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared
open Informedica.GenPRES.Shared.Types
open PatientReadinessPolicy


let empty = Models.PatientData.empty


/// Patient data with this age, nothing else.
let withAge (age: Age) = Some { empty with Age = Some age }


/// Options the server sends with patient data; their values do not matter to the readiness.
let options: PatientDataOptions =
    {
        Weights = [||]
        Heights = [||]
        Years = []
        Months = []
        Weeks = []
        Days = []
        GestationalWeeks = []
        GestationalDays = []
        EGFRBands = []
        Dialyses = []
    }


/// An age of five years, nothing else.
let aged = withAge { Models.PatientData.Age.ageZero with Years = 5<year> }


/// The draft with the gestational age the server answers for its age.
let answered ga (p: PatientData option) = p |> Option.map (fun p -> { p with GestationalAge = ga })


/// An age of ten days, nothing else: younger than 28 days, so the server needs the gestational age.
let infant =
    withAge { Models.PatientData.Age.ageZero with Days = 10<day> }
    |> answered (GestationalAge.RequiredGestationalAge None)


/// The patient data, or empty patient data, with a change.
let changed change (p: PatientData option) = p |> Option.defaultValue empty |> change |> Some


let withWeight = changed (fun p -> { p with Weight = { p.Weight with Measured = Some 18000<gram> } })


let withHeight = changed (fun p -> { p with Height = { p.Height with Measured = Some 110<cm> } })


/// A gestational age of 36 weeks, as needed under 28 days.
let withGestationalAge =
    let ga: AgeWeeksDays =
        {
            Weeks = 36<week>
            Days = 0<day>
        }

    changed (fun p -> { p with GestationalAge = GestationalAge.RequiredGestationalAge(Some ga) })


/// The weight and the height estimated, as the server fills them in from the age.
let estimated (p: PatientData option) =
    p
    |> Option.map (fun p ->
        { p with
            Weight = { p.Weight with Estimated = Some 18000<gram> }
            Height = { p.Height with Estimated = Some 110<cm> }
        }
    )


/// The patient data with the server's marks for a weight and a height outside the estimated range.
let outsideRange weight height =
    changed (fun p ->
        { p with
            Weight = { p.Weight with OutsideRange = weight }
            Height = { p.Height with OutsideRange = height }
        }
    )


let needs = [ Needs.Calculation; Needs.PlanMedication ]


[<Tests>]
let tests =
    testList
        "the patient readiness"
        [
            testList
                "readiness"
                [
                    test "no draft is no data" { None |> readiness |> Expect.equal "nothing entered" Readiness.NoData }

                    test "an empty draft is no data" {
                        Some empty |> readiness |> Expect.equal "nothing entered" Readiness.NoData
                    }

                    test "an empty draft with the options the server sent is no data" {
                        Some { empty with Options = Some options }
                        |> readiness
                        |> Expect.equal "nothing entered" Readiness.NoData
                    }

                    test "a draft with the options and only a gender is no patient" {
                        Some
                            { empty with
                                Options = Some options
                                Gender = Male
                            }
                        |> readiness
                        |> Expect.equal "a gender is no patient" Readiness.NoPatient
                    }

                    test "a draft with only a gender, a department or a renal function is no patient" {
                        for draft in
                            [
                                Some { empty with Gender = Male }
                                Some { empty with Department = Some "ICK" }
                                Some { empty with RenalFunction = Some Types.RenalFunction.PeritonealDialysis }
                            ] do
                            draft |> readiness |> Expect.equal $"%A{draft}" Readiness.NoPatient
                    }

                    test "a draft with a weight only is no patient" {
                        None
                        |> withWeight
                        |> readiness
                        |> Expect.equal "no age, no height" Readiness.NoPatient
                    }

                    test "a draft with a weight and a height and no age is a patient missing the age" {
                        None
                        |> withWeight
                        |> withHeight
                        |> readiness
                        |> Expect.equal "a patient by its measurements" (Readiness.Patient [ Missing.Age ])
                    }

                    test "an age alone misses the weight and the height" {
                        aged
                        |> readiness
                        |> Expect.equal
                            "nothing to estimate from yet"
                            (Readiness.Patient [ Missing.Weight; Missing.Height ])
                    }

                    test "an age with a measured height misses the weight" {
                        aged
                        |> withHeight
                        |> readiness
                        |> Expect.equal "the weight" (Readiness.Patient [ Missing.Weight ])
                    }

                    test "an age with a measured weight misses the height" {
                        aged
                        |> withWeight
                        |> readiness
                        |> Expect.equal "the height" (Readiness.Patient [ Missing.Height ])
                    }

                    test "an age with both estimated is complete" {
                        aged
                        |> estimated
                        |> readiness
                        |> Expect.equal "estimates count" (Readiness.Patient [])
                    }

                    test "an age with both measured is complete" {
                        aged
                        |> withWeight
                        |> withHeight
                        |> readiness
                        |> Expect.equal "measured" (Readiness.Patient [])
                    }

                    test "a patient younger than 28 days misses the gestational age" {
                        infant
                        |> estimated
                        |> readiness
                        |> Expect.equal "ten days, no gestational age" (Readiness.Patient [ Missing.GestationalAge ])
                    }

                    test "a patient younger than 28 days with a gestational age is complete" {
                        infant
                        |> withGestationalAge
                        |> estimated
                        |> readiness
                        |> Expect.equal "complete" (Readiness.Patient [])
                    }

                    test "a patient of 28 days or older needs no gestational age" {
                        for draft in
                            [
                                withAge { Models.PatientData.Age.ageZero with Days = 28<day> }
                                |> answered (GestationalAge.OptionalGestationalAge None)
                                withAge { Models.PatientData.Age.ageZero with Months = 3<month> }
                                |> answered (GestationalAge.OptionalGestationalAge None)
                                aged
                            ] do
                            draft
                            |> estimated
                            |> readiness
                            |> Expect.equal $"%A{draft |> Option.map _.Age}" (Readiness.Patient [])
                    }

                    test "a patient marked as an adult without an age misses no age" {
                        Some { empty with AdultMark = AdultMark.MarkableAdult true }
                        |> readiness
                        |> Expect.equal
                            "the weight and the height"
                            (Readiness.Patient [ Missing.Weight; Missing.Height ])
                    }

                    test "what is missing is said in one order: age, weight, height, gestational age" {
                        infant
                        |> readiness
                        |> Expect.equal
                            "weight, height, then gestational age"
                            (Readiness.Patient [ Missing.Weight; Missing.Height; Missing.GestationalAge ])
                    }
                ]

            testList
                "missing"
                [
                    test "no data asks for the data" {
                        Readiness.NoData
                        |> missing
                        |> Expect.equal "the data" (Some Terms.``Patient enter patient data``)
                    }

                    test "no patient asks for an age, or a weight and a height" {
                        Readiness.NoPatient
                        |> missing
                        |> Expect.equal "the minimum" (Some Terms.``Patient enter age or weight and height``)
                    }

                    test "a patient misses nothing to be one, whatever its calculations miss" {
                        for m in
                            [
                                []
                                [ Missing.Age ]
                                [ Missing.Weight; Missing.Height; Missing.GestationalAge ]
                            ] do
                            Readiness.Patient m |> missing |> Expect.isNone $"%A{m}"
                    }
                ]

            testList
                "notice"
                [
                    test "every page says the same for no data and no patient, then what it needs" {
                        for n in needs do
                            let noData = Readiness.NoData |> notice n |> Option.map List.head
                            let noPatient = Readiness.NoPatient |> notice n |> Option.map List.head

                            noData |> Expect.equal $"%A{n}" (Some Terms.``Patient enter patient data``)

                            noPatient
                            |> Expect.equal $"%A{n}" (Some Terms.``Patient enter age or weight and height``)
                    }

                    test "a page that browses names what needs the patient" {
                        Readiness.NoData
                        |> notice Needs.PlanMedication
                        |> Expect.equal
                            "the plan's medication"
                            (Some
                                [
                                    Terms.``Patient enter patient data``
                                    Terms.``Patient Needed Plan Medication``
                                ])

                        Readiness.NoPatient
                        |> notice Needs.PlanMedication
                        |> Expect.equal
                            "the plan's medication"
                            (Some
                                [
                                    Terms.``Patient enter age or weight and height``
                                    Terms.``Patient Needed Plan Medication``
                                ])
                    }

                    test "a page that browses says nothing once there is a patient, whatever it misses" {
                        for m in [ []; [ Missing.Age ]; [ Missing.Weight; Missing.Height ] ] do
                            Readiness.Patient m |> notice Needs.PlanMedication |> Expect.isNone $"%A{m}"
                    }

                    test "a page that calculates names every missing dimension, weight and height as one" {
                        let cases =
                            [
                                [ Missing.Age ], [ Terms.``Patient Age unknown`` ]
                                [ Missing.Weight; Missing.Height ], [ Terms.``Prescribe Weight and height unknown`` ]
                                [ Missing.Weight ], [ Terms.``Prescribe Weight unknown`` ]
                                [ Missing.Height ], [ Terms.``Prescribe Height unknown`` ]
                                [ Missing.GestationalAge ], [ Terms.``Patient Gestational age unknown`` ]
                                [ Missing.Weight; Missing.Height; Missing.GestationalAge ],
                                [
                                    Terms.``Prescribe Weight and height unknown``
                                    Terms.``Patient Gestational age unknown``
                                ]
                            ]

                        for m, expected in cases do
                            Readiness.Patient m
                            |> notice Needs.Calculation
                            |> Expect.equal $"%A{m}" (Some expected)
                    }

                    test "a complete patient gets no notice on any page" {
                        for n in needs do
                            Readiness.Patient [] |> notice n |> Expect.isNone $"%A{n}"
                    }
                ]

            testList
                "weight and height outside the range"
                [
                    test "the server's mark gives a sentence for the weight and one for the height" {
                        [
                            None, None
                            Some OutsideRange.BelowP3, None
                            Some OutsideRange.AboveP97, None
                            None, Some OutsideRange.BelowP3
                            None, Some OutsideRange.AboveP97
                            Some OutsideRange.BelowP3, Some OutsideRange.AboveP97
                        ]
                        |> List.map (fun (w, h) -> aged |> outsideRange w h |> rangeSentences)
                        |> Expect.equal
                            "none, each case alone, and both"
                            [
                                []
                                [ Terms.``Patient Weight below P3`` ]
                                [ Terms.``Patient Weight above P97`` ]
                                [ Terms.``Patient Height below P3`` ]
                                [ Terms.``Patient Height above P97`` ]
                                [ Terms.``Patient Weight below P3``; Terms.``Patient Height above P97`` ]
                            ]
                    }

                    test "no patient data gives no sentence" { None |> rangeSentences |> Expect.isEmpty "empty" }

                    test "a complete patient with a weight outside the range gets the warning on every page" {
                        let draft =
                            aged
                            |> withWeight
                            |> withHeight
                            |> outsideRange (Some OutsideRange.AboveP97) None

                        for n in needs do
                            draft
                            |> patientNotice n
                            |> Expect.equal $"%A{n}" (Some [ Terms.``Patient Weight above P97`` ])
                    }

                    test "the warning follows the sentences of the data a patient lacks" {
                        aged
                        |> withWeight
                        |> outsideRange (Some OutsideRange.BelowP3) None
                        |> patientNotice Needs.Calculation
                        |> Expect.equal
                            "height unknown, then the weight"
                            (Some [ Terms.``Prescribe Height unknown``; Terms.``Patient Weight below P3`` ])
                    }

                    test "a complete patient inside the range gets no notice" {
                        for n in needs do
                            aged |> withWeight |> withHeight |> patientNotice n |> Expect.isNone $"%A{n}"
                    }

                    test "the notice gives the measured weight and the crossed percentile" {
                        let draft =
                            aged
                            |> withWeight
                            |> withHeight
                            |> changed (fun p ->
                                { p with
                                    Weight =
                                        { p.Weight with
                                            EstimatedP3 = Some 14000<gram>
                                            EstimatedP97 = Some 17000<gram>
                                            OutsideRange = Some OutsideRange.AboveP97
                                        }
                                }
                            )

                        draft
                        |> patientMessage Localization.English english Needs.Calculation
                        |> Expect.equal
                            "18 kg above 17 kg"
                            (Some "Weight 18 kg above P97 (17 kg) for the age: check the weight")
                    }

                    test "a weight under 3 kg is given in gram" {
                        aged
                        |> changed (fun p ->
                            { p with
                                Weight =
                                    { p.Weight with
                                        Measured = Some 1950<gram>
                                        EstimatedP3 = Some 1953<gram>
                                        OutsideRange = Some OutsideRange.BelowP3
                                    }
                            }
                        )
                        |> rangeMessage Localization.English english
                        |> Expect.equal
                            "1 950 g below 1 953 g"
                            (Some "Weight 1\u202F950 g below P3 (1\u202F953 g) for the age: check the weight")
                    }

                    test "every range term has an English sentence" {
                        [
                            Terms.``Patient Weight below P3``
                            Terms.``Patient Weight above P97``
                            Terms.``Patient Height below P3``
                            Terms.``Patient Height above P97``
                        ]
                        |> List.iter (fun term -> term |> english |> Expect.notEqual $"%A{term}" $"{term}")
                    }
                ]

            testList
                "english"
                [
                    test "every term a notice can name has an English sentence" {
                        let allMissing = [ Missing.Age; Missing.Weight; Missing.Height; Missing.GestationalAge ]

                        let terms =
                            [
                                for n in needs do
                                    for r in [ Readiness.NoData; Readiness.NoPatient; Readiness.Patient allMissing ] do
                                        match r |> notice n with
                                        | Some x -> yield! x
                                        | None -> ()
                                yield! sentences [ Missing.Weight ]
                                yield! sentences [ Missing.Height ]
                            ]
                            |> List.distinct

                        for term in terms do
                            term |> english |> Expect.notEqual $"%A{term}" $"{term}"
                    }
                ]
        ]
