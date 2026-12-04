/// The patient mapper: the contract model's patient to the domain's Dto and back, and what a
/// patient without a department matches before and after the default went.
module Informedica.GenPRES.Server.Tests.MappersPatientTests

open Expecto
open Expecto.Flip
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib
open Informedica.GenOrder.Lib.Patient.AgeParts
// after GenForm, so that the contract model's cases win unqualified
open Informedica.GenPRES.Shared.Types
// the units of an age in GenCORE's measures, after the contract model's
open Informedica.GenCore.Lib
open Informedica.GenCore.Tests.CalculationWeightsAndHeightsFixture


module Lib = Informedica.GenForm.Lib.Types
module GA = Informedica.GenPRES.Shared.Models.GestationalAge
module ContractPatientData = Informedica.GenPRES.Shared.Models.PatientData
module Measures = Informedica.GenPRES.Shared.Measures
module CorePatientData = Informedica.GenCore.Lib.Patients.PatientData
module CoreAgeValue = Informedica.GenCore.Lib.Patients.AgeValue
module CoreAgeWeeksDays = Informedica.GenCore.Lib.Patients.AgeWeeksDays
module CoreWeight = Informedica.GenCore.Lib.Patients.Weight
module CoreHeight = Informedica.GenCore.Lib.Patients.Height
module CorePatientDataOptions = Informedica.GenCore.Lib.Patients.PatientDataOptions
module CoreEGFRBandOptions = Informedica.GenCore.Lib.Patients.EGFRBandOptions

type CoreDepartment = Informedica.GenCore.Lib.Patients.Department
type CoreSource<'v> = Informedica.GenCore.Lib.Patients.Source<'v>
type CoreGender = Informedica.GenCore.Lib.Patients.Gender
type CoreAccess = Informedica.GenCore.Lib.Patients.Access
type CoreError = Informedica.GenCore.Lib.Patients.PatientDataError
type CoreAdultMark = Informedica.GenCore.Lib.Patients.AdultMark
type CoreNeed = Informedica.GenCore.Lib.Patients.GestationalAgeNeed
type CoreDto = Informedica.GenCore.Lib.Patients.PatientData.Dto.Dto


open Informedica.GenPRES.Server.Tests.TestDates


let stub = ServerApi.StubEhrPatient.contractPatient


/// The contract patient completed by GenCORE on the date of reading, with the resources when they are given.
let completedWith resources model =
    model
    |> ServerApi.Patient.complete readAt resources
    |> Result.defaultWith (fun errs -> failtest $"not completed: %A{errs}")


/// The contract patient completed by GenCORE without the resources.
let completed model = model |> completedWith None

/// Every field the mapping carries, in the shape the contract model gives back: a patient of 20
/// days, so that the gestational age is needed.
let full: Informedica.GenPRES.Shared.Types.PatientData =
    { stub with
        Age = Some(ServerApi.Age.ofDays 20)
        Gender = Female
        Access = [ PVL; EnteralTube ]
        RenalFunction = Some(EGFR(Some 30, Some 50))
        GestationalAge =
            GestationalAge.RequiredGestationalAge(
                Some(
                    {
                        Weeks = Informedica.GenPRES.Shared.Measures.toWeek 36
                        Days = Informedica.GenPRES.Shared.Measures.toDay 3
                    }
                    : AgeWeeksDays
                )
            )
        Location = Some "UMCU"
        Department = Some "ICK"
    }
    |> completed


/// The patient the Formulary filter is made for.
let formularyPatient model =
    { Informedica.GenPRES.Shared.Models.Formulary.empty with PatientData = model }
    |> ServerApi.FormularyService.mapFormularyToFilter readAt
    |> Result.map _.PatientData
    |> Result.defaultWith (fun errs -> failtest $"no filter: %A{errs}")


let domain model =
    model
    |> ServerApi.Patient.parse readAt
    |> Result.defaultWith (fun e -> failtest $"no patient: %A{e}")


/// The single value of a value with a unit.
let singleValue vu = vu |> ValueUnit.getValue |> Array.tryExactlyOne


/// The weight in kg as a number.
let weightKg pat = pat |> CorePatientData.weightInKg |> Option.bind singleValue


/// The height in cm as a number.
let heightCm pat = pat |> CorePatientData.heightInCm |> Option.bind singleValue


/// An age in weeks and days of the contract in days.
let weeksDaysInDays (awd: AgeWeeksDays) = int awd.Weeks * 7 + int awd.Days


/// An age of the contract in days, as GenCORE counts it.
let ageInDays age =
    age |> ServerApi.Age.ageValue |> CoreAgeValue.getAgeInDays |> int


/// The post-menstrual age of a Dto in days.
let pmaDays (dto: CoreDto) =
    dto.PostMenstrualAge |> Option.map (fun pma -> pma.Weeks * 7 + pma.Days)


[<Tests>]
let tests =
    testList
        "the patient mapper"
        [
            test "the stub patient parses and comes back as it was" {
                let pat = domain stub
                pat.Age |> Option.isSome |> Expect.isTrue "an age"
                pat.Weight |> CoreWeight.isMeasured |> Expect.isTrue "measured"
                pat |> PatientData.department |> Expect.equal "no department" None

                pat |> ServerApi.Patient.ofPatientData |> Expect.equal "the same model" stub
            }

            test "L3: to the Dto and back is the identity on what the Dto carries" {
                full
                |> ServerApi.Patient.ofModel
                |> ServerApi.Patient.toModel
                |> Expect.equal "measured" full

                let estimated =
                    { stub with
                        Weight =
                            { stub.Weight with
                                Measured = None
                                Estimated = Some(Informedica.GenPRES.Shared.Measures.toGram 32000)
                            }
                        Height =
                            { stub.Height with
                                Measured = None
                                Estimated = Some(Informedica.GenPRES.Shared.Measures.toCm 140)
                            }
                    }

                estimated
                |> ServerApi.Patient.ofModel
                |> ServerApi.Patient.toModel
                |> Expect.equal "estimated" estimated
            }

            test "the weight and height reach the Dto without a date, in gram and in cm" {
                let dto = full |> ServerApi.Patient.ofModel

                (dto.Weight.Calculation
                 |> Option.map (fun w -> w.DateTime, w.WeightValue.Weight, w.WeightValue.WeightInKg),
                 dto.Height.Calculation
                 |> Option.map (fun h -> h.DateTime, h.HeightValue.Height, h.HeightValue.HeightInMeter))
                |> Expect.equal
                    "gram and cm, no date"
                    (full
                     |> ContractPatientData.getWeight
                     |> Option.map (fun g -> None, decimal (int g), false),
                     full
                     |> ContractPatientData.getHeight
                     |> Option.map (fun c -> None, decimal (int c), false))
            }

            test "outside L3: the other estimates are not on the Dto and come back empty" {
                let withP3 =
                    { stub with
                        Weight =
                            { stub.Weight with EstimatedP3 = Some(Informedica.GenPRES.Shared.Measures.toGram 30000) }
                    }

                withP3
                |> ServerApi.Patient.ofModel
                |> ServerApi.Patient.toModel
                |> Expect.equal "the stub" stub
            }

            test "the enteral tube survives, and so does everything else" {
                let pat = domain full
                pat |> PatientData.access |> Expect.equal "both" [ Lib.PVL; Lib.EnteralTube ]
                pat |> PatientData.gender |> Expect.equal "gender" Lib.Female

                pat
                |> PatientData.renalFunction
                |> Expect.equal "renal" (Some(Lib.RenalFunction.EGFR(Some 30, Some 50)))

                pat |> PatientData.department |> Expect.equal "department" (Some "ICK")
                pat.Location |> Expect.equal "location" (Some "UMCU")

                pat
                |> CorePatientData.gestationalAgeInDays
                |> Expect.equal
                    "gestational age"
                    (Some(ValueUnit.singleWithUnit Units.Time.day (BigRational.fromInt 255)))

                pat
                |> CorePatientData.postMenstrualAgeInDays
                |> Expect.equal
                    "the post-menstrual age the server put on the wire"
                    (Some(ValueUnit.singleWithUnit Units.Time.day (BigRational.fromInt 275)))
            }

            test "the Formulary patient has the post-menstrual age the patient mapper gives" {
                (Some full |> formularyPatient).PostMenstrualAge
                |> Expect.equal "the same days" (domain full).PostMenstrualAge
            }

            test "the Formulary patient has no post-menstrual age without a gestational age" {
                // as the server answers the patient change that removed the gestational age
                let withoutGest = { full with GestationalAge = GestationalAge.RequiredGestationalAge None }

                (Some(withoutGest |> completed) |> formularyPatient).PostMenstrualAge
                |> Expect.isNone "none"
            }

            test "the Formulary patient is the patient every request uses, with the enteral tube and the location" {
                let pat = Some full |> formularyPatient

                pat |> Expect.equal "the same patient" (domain full)

                (pat |> PatientData.access, pat.Location)
                |> Expect.equal "the PVL and the enteral tube, and UMCU" ([ Lib.PVL; Lib.EnteralTube ], Some "UMCU")
            }

            test "no patient is the empty Formulary patient" {
                None |> formularyPatient |> Expect.equal "empty" PatientData.unknown
            }

            test "the server's post-menstrual age is the age in days plus the gestational age" {
                let gestOf w : AgeWeeksDays =
                    {
                        Weeks = Informedica.GenPRES.Shared.Measures.toWeek w
                        Days = Informedica.GenPRES.Shared.Measures.toDay 3
                    }

                [
                    for days in 0..200 do
                        for weeks in 24..42 do
                            { stub with
                                Age = Some(ServerApi.Age.ofDays days)
                                GestationalAge = GestationalAge.OptionalGestationalAge(Some(gestOf weeks))
                            }
                ]
                |> List.filter (fun pat ->
                    ((pat |> completed).PostMenstrualAge |> Option.map weeksDaysInDays)
                    <> (pat.Age
                        |> Option.map ageInDays
                        |> Option.map2 (fun ga age -> age + weeksDaysInDays ga) (pat.GestationalAge |> GA.value))
                )
                |> Expect.isEmpty "the same days"
            }

            test "no gestational age, or no age: no post-menstrual age" {
                (({ stub with GestationalAge = GestationalAge.NoGestationalAge } |> completed).PostMenstrualAge,
                 ({ full with Age = None } |> completed).PostMenstrualAge)
                |> Expect.equal "none, none" (None, None)
            }

            test "ofModel reads the post-menstrual age from the wire, not from the age parts" {
                let pma: AgeWeeksDays =
                    {
                        Weeks = Informedica.GenPRES.Shared.Measures.toWeek 30
                        Days = Informedica.GenPRES.Shared.Measures.toDay 0
                    }

                { stub with PostMenstrualAge = Some pma }
                |> ServerApi.Patient.ofModel
                |> pmaDays
                |> Expect.equal "210 days" (Some 210)
            }

            test "toModel puts the body surface area of the Dto on the wire" {
                let dto = stub |> ServerApi.Patient.ofModel
                dto.BodySurfaceArea <- Some 1.1m

                dto
                |> ServerApi.Patient.toModel
                |> _.BodySurfaceArea
                |> Expect.equal "1.1 m2" (Some 1.1m)
            }

            test "the body surface area is the one GenCORE calculates, none without a height or a patient" {
                [
                    stub
                    { stub with AdultMark = AdultMark.MarkableAdult true }
                    { stub with Height = { stub.Height with Measured = None } }
                    ContractPatientData.empty
                ]
                |> List.map (completed >> _.BodySurfaceArea)
                |> Expect.equal
                    "32 kg and 140 cm, also marked as an adult under 16; no height; no patient"
                    [ Some 1.1m; Some 1.1m; None; None ]
            }

            test "toModel puts the post-menstrual age on the wire, and ofModel reads it back" {
                let gest: AgeWeeksDays =
                    {
                        Weeks = Informedica.GenPRES.Shared.Measures.toWeek 26
                        Days = Informedica.GenPRES.Shared.Measures.toDay 0
                    }

                let model =
                    { stub with
                        Age = Some(ServerApi.Age.ofDays 59)
                        GestationalAge = GestationalAge.RequiredGestationalAge(Some gest)
                    }

                let dto = model |> completed |> ServerApi.Patient.ofModel

                let back = dto |> ServerApi.Patient.toModel

                (back.PostMenstrualAge |> Option.map weeksDaysInDays, back |> ServerApi.Patient.ofModel |> pmaDays)
                |> Expect.equal "241 days, 241 days" (Some 241, Some 241)
            }

            test "an empty department stays empty, in the Formulary mapper too" {
                domain stub |> PatientData.department |> Expect.equal "new" None

                Some stub
                |> formularyPatient
                |> PatientData.department
                |> Expect.equal "Formulary" None
            }

            test "golden: which categories a patient without a department matches, before and after" {
                let categories =
                    [
                        { PatientCategory.empty with Department = Some "ICK" }
                        { PatientCategory.empty with Department = Some "NICU" }
                        PatientCategory.empty
                    ]

                let rows pat =
                    categories |> List.map (PatientData.matchesCategoryWithoutLocationAndGender pat)

                Some stub
                |> formularyPatient
                |> rows
                |> Expect.equal "the Formulary mapper: the same" [ false; false; true ]

                // a patient with no department matches the rules that name none and no others,
                // so the mapper's empty department is no longer every department's rules
                domain stub
                |> rows
                |> Expect.equal "after: the rules that name no department, and no others" [ false; false; true ]

                { stub with Department = Some "ICK" }
                |> domain
                |> rows
                |> Expect.equal "a department given: as before" [ true; false; true ]
            }

            test "the refusals keep the server's words" {
                ContractPatientData.empty
                |> ServerApi.Patient.parse readAt
                |> Expect.equal "no patient" (Error [| ServerApi.Patient.noPatient |])

                { ContractPatientData.empty with Age = stub.Age }
                |> ServerApi.Patient.parse readAt
                |> Expect.equal "no weight" (Error [| ServerApi.Patient.noWeight |])
            }
        ]


module EstimateFixtures =

    /// Two tables, one row per sex at two years: a boy of two is twelve kilograms and 87
    /// centimetres, a girl eleven and 86.
    let rows: Map<string, string[][]> =
        Map
            [
                "norm_weight",
                [|
                    [| "sex"; "age"; "p3"; "mean"; "p97" |]
                    [| "M"; "2"; "10"; "12"; "14" |]
                    [| "F"; "2"; "9"; "11"; "13" |]
                |]
                "norm_height",
                [|
                    [| "sex"; "age"; "p3"; "mean"; "p97" |]
                    [| "M"; "2"; "80"; "87"; "94" |]
                    [| "F"; "2"; "79"; "86"; "93" |]
                |]
                "norm_weight_neo", [| [| "sex"; "age"; "p3"; "mean"; "p97" |] |]
                "norm_height_neo", [| [| "sex"; "age"; "p3"; "mean"; "p97" |] |]
            ]


    let tables =
        rows
        |> Informedica.GenCore.Lib.Patients.NormalValueTables.ofRows
        |> Result.defaultWith (fun errs -> failtest $"%A{errs}")


    /// The resources over the tables, as the server passes them to GenCORE.
    let resources: Informedica.GenCore.Lib.Patients.PatientDataResources =
        {
            NormalValueTables = tables
            CalculationWeightsAndHeights = calc
            EGFRBandOptions = []
        }


    /// The patient data completed by GenCORE with the resources, as the EHR read completes it.
    let estimated pat =
        pat
        |> CorePatientData.Dto.toDto
        |> ServerApi.Patient.fromOwnDto readAt (Some resources)


open EstimateFixtures


[<Tests>]
let estimateTests =
    testList
        "the estimate at the platform boundary"
        [
            test "an age alone gets the weight and height the client shows, as estimates without a date" {
                let pat =
                    PatientData.unknown
                    |> SamplePatients.withAge [ Years 2 ]
                    |> SamplePatients.withGender CoreGender.Male
                    |> estimated

                (pat |> weightKg,
                 pat |> heightCm,
                 pat.Weight |> CoreWeight.isMeasured,
                 pat.Height |> CoreHeight.isMeasured)
                |> Expect.equal "twelve kilograms, 87 centimetres, estimated" (Some 12N, Some 87N, false, false)

                match pat.Weight.Calculation, pat.Height.Calculation with
                | Some(CoreSource.Estimated w), Some(CoreSource.Estimated h) ->
                    (w.Date, h.Date) |> Expect.equal "no dates" (None, None)
                | other -> failtest $"no estimated weight and height: %A{other}"
            }

            test "the estimates give the body surface area of the estimated weight and height" {
                PatientData.unknown
                |> SamplePatients.withAge [ Years 2 ]
                |> SamplePatients.withGender CoreGender.Male
                |> estimated
                |> _.BodySurfaceArea
                |> Option.map decimal
                |> Expect.equal "twelve kilograms and 87 centimetres" (Some 0.53m)
            }

            test "a measured weight is untouched, the height estimated beside it" {
                let pat =
                    PatientData.unknown
                    |> SamplePatients.withAge [ Years 2 ]
                    |> SamplePatients.withGender CoreGender.Male
                    |> SamplePatients.withWeightInKg 20m
                    |> estimated

                (pat |> weightKg,
                 pat.Weight |> CoreWeight.isMeasured,
                 pat |> heightCm,
                 pat.Height |> CoreHeight.isMeasured)
                |> Expect.equal "twenty kilograms measured, the height estimated" (Some 20N, true, Some 87N, false)
            }

            test "a measured weight of the EHR keeps its date and its measurements, the height is estimated" {
                let ehr = ServerApi.StubEhrPatient.patient ServerApi.StubEhrPatient.measuredOn "any"

                let noHeight = { ehr with Data.Height = Informedica.GenCore.Lib.Patients.Height.unknown }

                let port = ServerApi.StubEhrPatient.port
                let read = port.patientData noHeight

                let estimated =
                    (port
                     |> ServerApi.Patient.completing (fun () -> readAt) (fun () -> Some resources))
                        .patientData
                        noHeight

                (estimated.Weight, estimated.Height.Calculation.IsSome, estimated.Height |> CoreHeight.isMeasured)
                |> Expect.equal "the weight as read, the height an estimate" (read.Weight, true, false)
            }

            test "a measured weight and height of the EHR on the list are returned as read" {
                let ehr = ServerApi.StubEhrPatient.patient ServerApi.StubEhrPatient.measuredOn "any"
                let port = ServerApi.StubEhrPatient.port
                let read = port.patientData ehr

                (port
                 |> ServerApi.Patient.completing (fun () -> readAt) (fun () -> Some resources))
                    .patientData
                    ehr
                |> fun pat -> pat.Weight, pat.Height
                |> Expect.equal "as read" (read.Weight, read.Height)
            }

            test "the department, the gender, the access devices and the diagnoses survive the round trip" {
                let pat =
                    { PatientData.unknown with
                        Department = CoreDepartment.OtherDepartment "NEO"
                        Access = [ CoreAccess.CVL ]
                        Diagnoses = [| "sepsis" |]
                    }
                    |> SamplePatients.withAge [ Years 2 ]
                    |> SamplePatients.withGender CoreGender.Female
                    |> estimated

                (pat |> PatientData.department, pat |> PatientData.gender, pat |> PatientData.access, pat.Diagnoses)
                |> Expect.equal "kept" (Some "NEO", Lib.Female, [ Lib.CVL ], [| "sepsis" |])
            }

            test "a reading that is no patient gets no weight, height or estimates" {
                PatientData.unknown
                |> estimated
                |> fun pat -> pat.Weight, pat.Height, pat.Estimates
                |> Expect.equal
                    "as it was"
                    (PatientData.unknown.Weight, PatientData.unknown.Height, PatientData.unknown.Estimates)
            }

            test "an identified patient keeps the age, gestational age and post-menstrual age the projection gives" {
                let ehr = ServerApi.StubEhrPatient.patient ServerApi.StubEhrPatient.measuredOn "any"

                // A patient with a gestational age, the ages as GenCORE determines them, and no weight or height.
                let premature =
                    { ehr with
                        Data =
                            { ehr.Data with
                                GestationalAge =
                                    Informedica.GenCore.Lib.Patients.AgeWeeksDays.create 26<week> 0<day> |> Some
                                Weight = CoreWeight.unknown
                                Height = CoreHeight.unknown
                            }
                            |> CorePatientData.determineGestationalAndPostMenstrualAge
                    }

                let port = ServerApi.StubEhrPatient.port
                let projected = port.patientData premature
                let estimated =
                    (port
                     |> ServerApi.Patient.completing (fun () -> readAt) (fun () -> Some resources))
                        .patientData
                        premature

                (estimated.Age,
                 estimated.GestationalAge,
                 estimated.PostMenstrualAge,
                 estimated.Weight.Calculation.IsSome)
                |> Expect.equal
                    "as projected, the weight estimated"
                    (projected.Age, projected.GestationalAge, projected.PostMenstrualAge, true)
            }

            test "the port wrapped: a projection arrives estimated, and unestimated while the tables are not loaded" {
                // the stub patient with its birthdate and no measurement at all
                let ehr = ServerApi.StubEhrPatient.patient ServerApi.StubEhrPatient.measuredOn "any"

                let bare =
                    { ehr with
                        Data.Weight = Informedica.GenCore.Lib.Patients.Weight.unknown
                        Data.Height = Informedica.GenCore.Lib.Patients.Height.unknown
                    }

                let port = ServerApi.StubEhrPatient.port

                (port
                 |> ServerApi.Patient.completing (fun () -> readAt) (fun () -> Some resources))
                    .patientData
                    bare
                |> _.Weight.Calculation.IsSome
                |> Expect.isTrue "estimated"

                (port |> ServerApi.Patient.completing (fun () -> readAt) (fun () -> None)).patientData bare
                |> Expect.equal "as projected" (port.patientData bare)
            }
        ]


/// The draft with an age in days, the mark as an adult as the server sets it for the choice of the
/// user, and the measured weight in kg and height in cm.
let draft days marked weight height : Informedica.GenPRES.Shared.Types.PatientData =
    let empty = ContractPatientData.empty
    let age = days |> Option.map ServerApi.Age.ofDays

    { empty with
        Age = age
        AdultMark = AdultMark.MarkableAdult marked
        Weight =
            { empty.Weight with
                Measured = weight |> Option.map ((*) 1000 >> Informedica.GenPRES.Shared.Measures.toGram)
            }
        Height = { empty.Height with Measured = height |> Option.map Informedica.GenPRES.Shared.Measures.toCm }
    }
    |> completed


[<Tests>]
let adultTests =
    testList
        "the patient the rules are looked up for: an adult, or a child with a weight"
        [
            test "Shared and GenFORM agree on who is an adult around the 16th and the 18th birthday" {
                for years in [ 0..20 ] do
                    for d in [ -1; 0; 1 ] do
                        for marked in [ false; true ] do
                            let days = years * 365 + d

                            if days >= 0 then
                                let shared = draft (Some days) marked None None

                                match
                                    shared |> ServerApi.Patient.ofModel |> CorePatientData.Dto.fromDto readAt None
                                with
                                | Ok lib ->
                                    shared
                                    |> ContractPatientData.isAdult
                                    |> Expect.equal $"%i{days} days, marked %b{marked}" (lib |> PatientData.isAdult)
                                | Error errs -> failtest $"%i{days} days, marked %b{marked}: %A{errs}"

                for marked in [ false; true ] do
                    draft None marked None None
                    |> ContractPatientData.isAdult
                    |> Expect.equal $"no age, marked %b{marked}" marked
            }

            test "Shared and GenCORE agree on the minimum data" {
                let libError =
                    function
                    | Informedica.GenPRES.Shared.Models.PatientError.NoAgeOrMeasuredWeightAndHeight ->
                        CoreError.NoAgeOrMeasuredWeightAndHeight

                for age in [ None; Some(16 * 365 - 1); Some(16 * 365); Some(18 * 365); Some(40 * 365) ] do
                    for marked in [ false; true ] do
                        for weight in [ None; Some 70 ] do
                            for height in [ None; Some 175 ] do
                                let shared = draft age marked weight height

                                shared
                                |> ContractPatientData.validate
                                |> Result.map ignore
                                |> Result.mapError libError
                                |> Expect.equal
                                    $"%A{age} %b{marked} %A{weight} %A{height}"
                                    (shared
                                     |> ServerApi.Patient.ofModel
                                     |> CorePatientData.Dto.fromDto readAt None
                                     |> Result.defaultWith (fun errs -> failtest $"%A{errs}")
                                     |> CorePatientData.checkMinimumData
                                     |> Result.map ignore)
            }

            test "an adult without a weight and a height passes the gate, and gets no estimate" {
                let adult = draft (Some(40 * 365)) false None None

                adult |> ServerApi.Patient.patient |> Expect.equal "passes" (Ok adult)

                adult
                |> completedWith (Some resources)
                |> ServerApi.Patient.parse readAt
                |> Result.map (fun p -> p |> Patient.getWeight, p |> Patient.getHeight)
                |> Expect.equal "no weight, no height" (Ok(None, None))
            }

            test "an adult with a weight and no height passes" {
                draft (Some(40 * 365)) false (Some 70) None
                |> ServerApi.Patient.parse readAt
                |> Result.map (fun p -> p.Weight.Calculation.IsSome, p.Height.Calculation.IsSome)
                |> Expect.equal "weight, no height" (Ok(true, false))
            }

            test "a child with a weight and no height passes" {
                let child = draft (Some(10 * 365)) false (Some 30) None

                child |> ServerApi.Patient.patient |> Expect.equal "passes" (Ok child)

                child
                |> ServerApi.Patient.parse readAt
                |> Result.map _.Height.Calculation.IsSome
                |> Expect.equal "no height" (Ok false)
            }

            test "a child without a weight is refused" {
                let child = draft (Some(10 * 365)) false None (Some 140)

                child
                |> ServerApi.Patient.patient
                |> Expect.equal "refused at the gate" (Error [| ServerApi.Patient.noWeight |])

                child
                |> ServerApi.Patient.parse readAt
                |> Expect.equal "refused" (Error [| ServerApi.Patient.noWeight |])
            }

            test "a child of 2 without measures is estimated and passes" {
                draft (Some(2 * 365)) false None None
                |> completedWith (Some resources)
                |> ServerApi.Patient.parse readAt
                |> Result.map (fun p -> p.Weight.Calculation.IsSome, p.Height.Calculation.IsSome)
                |> Expect.equal "both estimated" (Ok(true, true))
            }

            test "the mark is carried into the patient data, and back" {
                let marked = draft (Some(17 * 365)) true None None

                marked
                |> ServerApi.Patient.parse readAt
                |> Result.map (fun p -> p.AdultMark, p |> PatientData.isAdult)
                |> Expect.equal "marked, an adult" (Ok(CoreAdultMark.MarkableAdult true, true))

                marked
                |> ServerApi.Patient.ofModel
                |> ServerApi.Patient.toModel
                |> _.AdultMark
                |> Expect.equal "back" (AdultMark.MarkableAdult true)
            }

            test "the server sets the mark from the age and the choice of the user" {
                [
                    None, true
                    Some(10 * 365), true
                    Some(17 * 365), true
                    Some(17 * 365), false
                    Some(30 * 365), false
                ]
                |> List.map (fun (d, m) -> (draft d m None None).AdultMark)
                |> Expect.equal
                    "the marks"
                    [
                        AdultMark.MarkableAdult true
                        AdultMark.NotAdult
                        AdultMark.MarkableAdult true
                        AdultMark.MarkableAdult false
                        AdultMark.Adult
                    ]
            }

            test "the mark is set by the calendar: 16 years less one day, 16 years, 18 years less one day" {
                [ 5839; 16 * 365; 18 * 365 - 1; 18 * 365 ]
                |> List.map (fun d -> (draft (Some d) true None None).AdultMark)
                |> Expect.equal
                    "the marks"
                    [
                        AdultMark.NotAdult
                        AdultMark.MarkableAdult true
                        AdultMark.MarkableAdult true
                        AdultMark.Adult
                    ]
            }

            test
                "an age in years and months: 15 years 11 months not markable, 16 years markable, 17 years 11 months markable, 18 years an adult" {
                [ 15, 11; 16, 0; 17, 11; 18, 0 ]
                |> List.map (fun (years, months) ->
                    let age =
                        ContractPatientData.Age.create
                            (Informedica.GenPRES.Shared.Measures.toYear years)
                            (Some(Informedica.GenPRES.Shared.Measures.toMonth months))
                            None
                            None

                    ({ ContractPatientData.empty with
                        Age = Some age
                        AdultMark = AdultMark.MarkableAdult true
                     }
                     |> completed)
                        .AdultMark
                )
                |> Expect.equal
                    "the marks"
                    [
                        AdultMark.NotAdult
                        AdultMark.MarkableAdult true
                        AdultMark.MarkableAdult true
                        AdultMark.Adult
                    ]
            }

            test "the server keeps the choice when the age stays markable, and sets it again on a new age" {
                let marked17 = (draft (Some(17 * 365)) true None None).AdultMark
                let mark days m =
                    ({ ContractPatientData.empty with
                        Age = Some(ServerApi.Age.ofDays days)
                        AdultMark = m
                     }
                     |> completed)
                        .AdultMark

                [
                    marked17 |> mark (16 * 365)
                    marked17 |> mark (10 * 365)
                    AdultMark.Adult |> mark (17 * 365)
                ]
                |> Expect.equal
                    "kept from 16 to 18, gone below 16, none after 18"
                    [
                        AdultMark.MarkableAdult true
                        AdultMark.NotAdult
                        AdultMark.MarkableAdult false
                    ]
            }

            test "the Dto keeps the choice of the user as a bool" {
                [
                    draft (Some(10 * 365)) true None None
                    draft (Some(17 * 365)) false None None
                    draft (Some(17 * 365)) true None None
                    draft (Some(40 * 365)) true None None
                ]
                |> List.map (ServerApi.Patient.ofModel >> _.MarkedAdult)
                |> Expect.equal "only a marked patient" [ false; false; true; false ]
            }

            test "the reading of the server carries the mark it sets for the age" {
                [ Some(10 * 365), true; Some(17 * 365), true; Some(40 * 365), false ]
                |> List.map (fun (d, m) ->
                    { PatientData.unknown with
                        Age = d |> Option.map (fun days -> CoreAgeValue.fromDays (days * 1<day>))
                        AdultMark = CoreAdultMark.MarkableAdult m
                    }
                    |> CorePatientData.determineAgeValues
                    |> ServerApi.Patient.ofPatientData
                    |> _.AdultMark
                )
                |> Expect.equal "the marks" [ AdultMark.NotAdult; AdultMark.MarkableAdult true; AdultMark.Adult ]
            }

            test "the server copies the mark and the need for the gestational age from the Dto" {
                let ga = CoreAgeWeeksDays.create 30<week> 0<day>
                let dto = CorePatientData.Dto.dto ()
                dto.AdultMark <- CoreAdultMark.Adult
                dto.GestationalAgeNeed <- CoreNeed.RequiredGestationalAge
                dto.GestationalAge <- ga |> CoreAgeWeeksDays.Dto.toDto |> Some

                dto
                |> ServerApi.Patient.toModel
                |> fun p -> p.AdultMark, p.GestationalAge
                |> Expect.equal
                    "as GenCORE wrote them"
                    (AdultMark.Adult,
                     GestationalAge.RequiredGestationalAge(
                         Some(
                             {
                                 Weeks = Informedica.GenPRES.Shared.Measures.toWeek 30
                                 Days = Informedica.GenPRES.Shared.Measures.toDay 0
                             }
                         )
                     ))
            }

            test "the EHR reading of an adult keeps the weight it has and is an adult without a mark" {
                let reading =
                    draft (Some(40 * 365)) false (Some 70) None
                    |> ServerApi.Patient.parse readAt
                    |> Result.defaultWith (fun _ -> failtest "a patient")

                let estimated = reading |> estimated

                (estimated.Weight, estimated.Height, estimated.AdultMark)
                |> Expect.equal "as read" (reading.Weight, CoreHeight.unknown, CoreAdultMark.Adult)
            }
        ]


[<Tests>]
let gestationalAgeTests =
    let awd w d : AgeWeeksDays =
        {
            Weeks = Informedica.GenPRES.Shared.Measures.toWeek w
            Days = Informedica.GenPRES.Shared.Measures.toDay d
        }

    let ga30 = awd 30 0
    let ofDays = Option.map ServerApi.Age.ofDays

    testList
        "the need for the gestational age"
        [
            test "the server sets the need from the age and keeps the value given while it may be given" {
                [ None; Some 0; Some 27; Some 28; Some 364; Some 365; Some 730 ]
                |> List.map (fun d ->
                    ({ ContractPatientData.empty with
                        Age = ofDays d
                        GestationalAge = GestationalAge.OptionalGestationalAge(Some ga30)
                     }
                     |> completed)
                        .GestationalAge
                )
                |> Expect.equal
                    "the gestational ages"
                    [
                        GestationalAge.NoGestationalAge
                        GestationalAge.RequiredGestationalAge(Some ga30)
                        GestationalAge.RequiredGestationalAge(Some ga30)
                        GestationalAge.OptionalGestationalAge(Some ga30)
                        GestationalAge.OptionalGestationalAge(Some ga30)
                        GestationalAge.NoGestationalAge
                        GestationalAge.NoGestationalAge
                    ]
            }

            test "a patient under 28 days without a gestational age needs one" {
                { ContractPatientData.empty with Age = ofDays (Some 10) }
                |> completed
                |> _.GestationalAge
                |> Expect.equal "needed, none given" (GestationalAge.RequiredGestationalAge None)
            }

            test "the need that GenCORE sets from the age reaches the contract" {
                [ 20; 365 ]
                |> List.map (fun d ->
                    { full with Age = Some(ServerApi.Age.ofDays d) }
                    |> ServerApi.Patient.ofModel
                    |> CorePatientData.Dto.fromDto readAt None
                    |> Result.map (CorePatientData.Dto.toDto >> ServerApi.Patient.toModel >> _.GestationalAge)
                )
                |> Expect.equal
                    "needed under 28 days, none from 1 year"
                    [ Ok full.GestationalAge; Ok GestationalAge.NoGestationalAge ]
            }
        ]


[<Tests>]
let estimatesTests =
    testList
        "the estimates GenCORE gives"
        [
            test "a weight estimate replaced where GenCORE gives one, a height estimate dropped where it gives none" {
                let tables: Informedica.GenCore.Lib.Patients.NormalValueTables =
                    {
                        Weights =
                            [
                                {
                                    Gender = Informedica.GenCore.Lib.Patients.Male
                                    Age = 10.<Informedica.GenCore.Lib.Measures.year>
                                    P3 = 25.<Informedica.GenCore.Lib.Measures.kg>
                                    Mean = 32.<Informedica.GenCore.Lib.Measures.kg>
                                    P97 = 40.<Informedica.GenCore.Lib.Measures.kg>
                                }
                            ]
                        Heights = []
                        NeoWeights = []
                        NeoHeights = []
                    }

                let model =
                    { ContractPatientData.empty with
                        Age = Some(ServerApi.Age.ofDays (10 * 365))
                        Gender = Male
                        Height =
                            { ContractPatientData.empty.Height with
                                Estimated = Some(Informedica.GenPRES.Shared.Measures.toCm 140)
                            }
                    }
                    |> completedWith (Some { resources with NormalValueTables = tables })

                (model.Weight.EstimatedP3, model.Weight.Estimated, model.Weight.EstimatedP97, model.Height.Estimated)
                |> Expect.equal
                    "25 to 40 kg, 32 kg; no height"
                    (Some(Informedica.GenPRES.Shared.Measures.toGram 25000),
                     Some(Informedica.GenPRES.Shared.Measures.toGram 32000),
                     Some(Informedica.GenPRES.Shared.Measures.toGram 40000),
                     None)
            }

            test "a measured weight is rounded to the list, with the estimates of the age beside it" {
                let boyOfTwo =
                    { ContractPatientData.empty with
                        Age = Some(ServerApi.Age.ofDays (2 * 365))
                        Gender = Male
                        Weight =
                            { ContractPatientData.empty.Weight with
                                Measured = Some(Informedica.GenPRES.Shared.Measures.toGram 12340)
                            }
                    }

                (boyOfTwo |> completedWith (Some resources)).Weight
                |> Expect.equal
                    "12.5 kg measured, 10 to 14 kg and 12 kg estimated"
                    {
                        EstimatedP3 = Some(Informedica.GenPRES.Shared.Measures.toGram 10000)
                        Estimated = Some(Informedica.GenPRES.Shared.Measures.toGram 12000)
                        EstimatedP97 = Some(Informedica.GenPRES.Shared.Measures.toGram 14000)
                        Measured = Some(Informedica.GenPRES.Shared.Measures.toGram 12500)
                        OutsideRange = None
                    }

                (boyOfTwo |> completed).Weight
                |> Expect.equal "without the resources, the weight as measured" boyOfTwo.Weight
            }

            test "a measured weight or height outside P3 to P97 of the age is marked below or above" {
                let boyOfTwo weight height =
                    { ContractPatientData.empty with
                        Age = Some(ServerApi.Age.ofDays (2 * 365))
                        Gender = Male
                        Weight =
                            { ContractPatientData.empty.Weight with Measured = weight |> Option.map Measures.toGram }
                        Height = { ContractPatientData.empty.Height with Measured = height |> Option.map Measures.toCm }
                    }
                    |> completedWith (Some resources)

                [
                    boyOfTwo (Some 9000) (Some 79)
                    boyOfTwo (Some 10000) (Some 80)
                    boyOfTwo (Some 12000) (Some 87)
                    boyOfTwo (Some 14000) (Some 94)
                    boyOfTwo (Some 15000) (Some 95)
                    boyOfTwo None None
                ]
                |> List.map (fun p -> p.Weight.OutsideRange, p.Height.OutsideRange)
                |> Expect.equal
                    "below P3, at P3, inside, at P97, above P97, and an estimate is not compared"
                    [
                        Some OutsideRange.BelowP3, Some OutsideRange.BelowP3
                        None, None
                        None, None
                        None, None
                        Some OutsideRange.AboveP97, Some OutsideRange.AboveP97
                        None, None
                    ]
            }

            test "a measured weight and height without an age have no range and are not marked" {
                let model =
                    { ContractPatientData.empty with
                        Weight = { ContractPatientData.empty.Weight with Measured = Some(Measures.toGram 15000) }
                        Height = { ContractPatientData.empty.Height with Measured = Some(Measures.toCm 95) }
                    }
                    |> completedWith (Some resources)

                (model.Weight.OutsideRange, model.Height.OutsideRange)
                |> Expect.equal "not marked" (None, None)
            }

            test "a value GenCORE refuses is answered with its message" {
                { ContractPatientData.empty with
                    Weight =
                        { ContractPatientData.empty.Weight with
                            Measured = Some(Informedica.GenPRES.Shared.Measures.toGram 1_000_000)
                        }
                }
                |> ServerApi.Patient.complete readAt (Some resources)
                |> Result.isError
                |> Expect.isTrue "refused"
            }
        ]


/// An age in weeks and days of the contract model.
let weeksDays ws ds : AgeWeeksDays =
    {
        Weeks = Measures.toWeek ws
        Days = Measures.toDay ds
    }

/// A weight with nothing given.
let noWeight: Weight =
    {
        EstimatedP3 = None
        Estimated = None
        EstimatedP97 = None
        Measured = None
        OutsideRange = None
    }

/// A height with nothing given.
let noHeight: Height =
    {
        EstimatedP3 = None
        Estimated = None
        EstimatedP97 = None
        Measured = None
        OutsideRange = None
    }

[<Tests>]
let coreTests =
    testList
        "the contract patient as GenCORE patient data"
        [
            test "no department name, or a blank one, is an unknown department" {
                for name in [ None; Some ""; Some "  " ] do
                    { stub with Department = name }
                    |> ServerApi.Patient.toCore readAt
                    |> Result.map _.Department
                    |> Expect.equal "unknown" (Ok CoreDepartment.UnknownDepartment)
            }

            test "a blank department name reaches the rules as no department" {
                { stub with Department = Some "" }
                |> ServerApi.Patient.toCore readAt
                |> Result.map PatientData.department
                |> Expect.equal "no department" (Ok None)
            }

            test "the weight and the height have no date" {
                let dat =
                    stub
                    |> ServerApi.Patient.toCore readAt
                    |> Result.defaultWith (fun errs -> failtest $"no patient data: %A{errs}")

                match dat.Weight.Calculation, dat.Height.Calculation with
                | Some(CoreSource.Measured w), Some(CoreSource.Measured h) ->
                    (w.Date, h.Date) |> Expect.equal "no dates" (None, None)
                | other -> failtest $"no measured weight and height: %A{other}"
            }

            test "an estimated weight is an estimate in GenCORE" {
                let dat =
                    { stub with Weight = { noWeight with Estimated = Some(Measures.toGram 32000) } }
                    |> ServerApi.Patient.toCore readAt
                    |> Result.defaultWith (fun errs -> failtest $"no patient data: %A{errs}")

                match dat.Weight.Calculation with
                | Some(CoreSource.Estimated _) -> ()
                | other -> failtest $"no estimate: %A{other}"
            }

            test "a draft without an age and without a measured weight and height is no patient" {
                { stub with
                    Age = None
                    Weight = noWeight
                }
                |> ServerApi.Patient.toCore readAt
                |> Expect.equal "the server's words" (Error [| ServerApi.Patient.noPatient |])
            }

            test "a patient marked as an adult below 16 years is accepted as not an adult" {
                { stub with
                    Age = Some(ServerApi.Age.ofDays (10 * 365))
                    AdultMark = AdultMark.MarkableAdult true
                }
                |> ServerApi.Patient.toCore readAt
                |> Result.map _.AdultMark
                |> Expect.equal "the mark is ignored" (Ok CoreAdultMark.NotAdult)
            }

            test "an eGFR that is no band of GenCORE is refused, in GenCORE's words" {
                { stub with RenalFunction = Some(EGFR(Some 20, Some 40)) }
                |> ServerApi.Patient.toCore readAt
                |> Expect.equal "refused" (Error [| "Renal function is unknown: egfr:20:40" |])
            }

            test "the Formulary filter of a patient GenCORE refuses is that refusal, not an exception" {
                { Informedica.GenPRES.Shared.Models.Formulary.empty with
                    PatientData = Some { stub with RenalFunction = Some(EGFR(Some 20, Some 40)) }
                }
                |> ServerApi.FormularyService.mapFormularyToFilter readAt
                |> Result.map ignore
                |> Expect.equal "refused" (Error [| "Renal function is unknown: egfr:20:40" |])
            }

            test "a weight outside the bounds of GenCORE is refused" {
                { stub with Weight = { noWeight with Measured = Some(Measures.toGram 300000) } }
                |> ServerApi.Patient.toCore readAt
                |> Expect.isError "300 kg"
            }

            test "a child without a weight is refused with the weight named" {
                { stub with
                    Age = Some(ServerApi.Age.ofDays (2 * 365))
                    Weight = noWeight
                    Height = noHeight
                }
                |> ServerApi.Patient.parse readAt
                |> Expect.equal "the weight" (Error [| ServerApi.Patient.noWeight |])
            }
        ]


[<Tests>]
let optionsTests =
    // The four bands of the sheet egfr_bands, as the rules spreadsheet has them.
    let bands =
        [|
            [| "MinEGFR"; "MaxEGFR"; "Band" |]
            [| "50"; ""; "> 50 mL/min/1,73 m2" |]
            [| "30"; "50"; "30 - 50 mL/min/1,73 m2" |]
            [| "10"; "30"; "10 - 30 mL/min/1,73 m2" |]
            [| ""; "10"; "< 10 mL/min/1,73 m2" |]
        |]
        |> CoreEGFRBandOptions.ofRows
        |> fst

    let withBands = { EstimateFixtures.resources with EGFRBandOptions = bands }

    let withResources =
        withBands
        |> CorePatientDataOptions.ofResources
        |> ServerApi.Patient.optionsOfCore

    let withoutResources = CorePatientDataOptions.withoutResources |> ServerApi.Patient.optionsOfCore

    testList
        "the options of the patient data"
        [
            test "the weights and heights of the resources reach the contract in gram and cm" {
                (withResources.Weights |> Array.take 3,
                 withResources.Weights |> Array.last,
                 withResources.Heights |> Array.head,
                 withResources.Heights |> Array.last)
                |> Expect.equal
                    "400, 450, 500 g up to 250 kg, 30 up to 220 cm"
                    ([| Measures.toGram 400; Measures.toGram 450; Measures.toGram 500 |],
                     Measures.toGram 250000,
                     Measures.toCm 30,
                     Measures.toCm 220)
            }

            test "the age options are the ranges GenCORE accepts" {
                (withoutResources.Years |> List.head,
                 withoutResources.Years |> List.last,
                 withoutResources.Months,
                 withoutResources.Weeks,
                 withoutResources.Days,
                 withoutResources.GestationalWeeks |> List.head,
                 withoutResources.GestationalWeeks |> List.last,
                 withoutResources.GestationalDays)
                |> Expect.equal
                    "years 0 to 120, months 0 to 11, weeks 0 to 4, days 0 to 6, gestational weeks 20 to 52"
                    (Measures.toYear 0,
                     Measures.toYear 120,
                     [ 0..11 ] |> List.map Measures.toMonth,
                     [ 0..4 ] |> List.map Measures.toWeek,
                     [ 0..6 ] |> List.map Measures.toDay,
                     Measures.toWeek 20,
                     Measures.toWeek 52,
                     [ 0..6 ] |> List.map Measures.toDay)
            }

            test "an eGFR band becomes its minimum and maximum, with the text of its row" {
                withResources.EGFRBands
                |> Expect.equal
                    "the four bands"
                    [
                        {
                            RenalFunction = EGFR(Some 50, None)
                            Text = "> 50 mL/min/1,73 m2"
                        }
                        {
                            RenalFunction = EGFR(Some 30, Some 50)
                            Text = "30 - 50 mL/min/1,73 m2"
                        }
                        {
                            RenalFunction = EGFR(Some 10, Some 30)
                            Text = "10 - 30 mL/min/1,73 m2"
                        }
                        {
                            RenalFunction = EGFR(None, Some 10)
                            Text = "< 10 mL/min/1,73 m2"
                        }
                    ]
            }

            test "the three kinds of dialysis reach the contract" {
                withoutResources.Dialyses
                |> Expect.equal "the dialyses" [ IntermittentHemodialysis; ContinuousHemodialysis; PeritonealDialysis ]
            }

            test "without the resources there are no weights, heights or eGFR bands" {
                (withoutResources.Weights, withoutResources.Heights, withoutResources.EGFRBands)
                |> Expect.equal "empty" ([||], [||], [])
            }

            test "the contract patient completed with the resources carries the options of the resources" {
                stub
                |> ServerApi.Patient.complete readAt (Some withBands)
                |> Result.map _.Options
                |> Expect.equal "the options" (Ok(Some withResources))
            }

            test "the options are set from the resources, and None without them" {
                [ Some withBands; None ]
                |> List.map (fun resources -> (stub |> ServerApi.Patient.withOptions resources).Options)
                |> Expect.equal "the options, none" [ Some withResources; None ]
            }

            test "patient data mapped without the resources gives no options" {
                PatientData.unknown
                |> ServerApi.Patient.ofPatientData
                |> _.Options
                |> Expect.isNone "none"
            }

            test "a Dto without options gives no options" {
                stub
                |> ServerApi.Patient.ofModel
                |> ServerApi.Patient.toModel
                |> _.Options
                |> Expect.isNone "none"
            }
        ]
