namespace Informedica.GenPRES.Client.Core.Models

/// Renders patient data as translated text: the age, the gestational age, the weight, the height, the access, the
/// estimated weight or height and the patient line of the patient view.
module PatientText =

    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Models.PatientData
    open Informedica.GenPRES.Shared.Types.PatientData


    /// Returns the English text of a patient term, used when the sheet has no translation or has not
    /// loaded. Passes any other term to RenalFunctionText.english.
    let english term =
        match term with
        | Terms.``Patient Male`` -> "Male"
        | Terms.``Patient Female`` -> "Female"
        | Terms.``Patient Boy`` -> "Boy"
        | Terms.``Patient Girl`` -> "Girl"
        | Terms.``Patient Unknown Gender`` -> "Unknown"
        | Terms.``Patient Age`` -> "Age"
        | Terms.``Patient Weight`` -> "Weight"
        | Terms.``Patient Length`` -> "Length"
        | Terms.``Patient BSA`` -> "BSA"
        | Terms.``Patient GA Age`` -> "Gest. Age"
        | Terms.``Patient Renal Function`` -> "Renal function"
        | Terms.``Patient Age year`` -> "year"
        | Terms.``Patient Age years`` -> "years"
        | Terms.``Patient Age month`` -> "month"
        | Terms.``Patient Age months`` -> "months"
        | Terms.``Patient Age week`` -> "week"
        | Terms.``Patient Age weeks`` -> "weeks"
        | Terms.``Patient Age day`` -> "day"
        | Terms.``Patient Age days`` -> "days"
        | Terms.``Patient Age And`` -> "and"
        | Terms.``Patient Estimated`` -> "estimated"
        | _ -> RenalFunctionText.english term


    /// Returns the translation of a term from the sheet, or the English text when there is none.
    let text terms lang term =
        LocalizationText.getTerm terms lang term |> Option.defaultValue (english term)


    /// Renders an age and a gestational age as translated text in years, months, weeks and days.
    module Age =

        let gestAgeToString terms lang (age: AgeWeeksDays) =
            let text = text terms lang

            $"%i{int age.Weeks} %s{text Terms.``Patient Age weeks``} %i{int age.Days} %s{text Terms.``Patient Age days``}"


        let toString terms lang (age: Age) =
            let text = text terms lang

            let inline plur s1 s2 n = if int n = 1 then $"{int n} {s1}" else $"{int n} {s2}"

            let andWord = text Terms.``Patient Age And``

            let d =
                age.Days
                |> plur (text Terms.``Patient Age day``) (text Terms.``Patient Age days``)

            let w =
                age.Weeks
                |> plur (text Terms.``Patient Age week``) (text Terms.``Patient Age weeks``)

            let m =
                age.Months
                |> plur (text Terms.``Patient Age month``) (text Terms.``Patient Age months``)

            let y =
                age.Years
                |> plur (text Terms.``Patient Age year``) (text Terms.``Patient Age years``)

            match age with
            | _ when age.Years = 0<year> && age.Months = 0<month> && age.Weeks = 0<week> -> $"{d}"
            | _ when age.Years = 0<year> && age.Months = 0<month> ->
                if age.Days = 0<day> then $"{w}" else $"{w} {andWord} {d}"
            | _ when age.Years = 0<year> ->
                match age.Weeks, age.Days with
                | ws, ds when ds > 0<day> && ws > 0<week> -> $"{m}, {w} {andWord} {d}"
                | ws, ds when ds = 0<day> && ws > 0<week> -> $"{m}, {w}"
                | ws, ds when ds > 0<day> && ws = 0<week> -> $"{m}, {d}"
                | _ -> $"{m}"
            | _ ->
                match age.Months, age.Weeks, age.Days with
                | ms, ws, ds when ms = 0<month> && ds > 0<day> && ws > 0<week> -> $"{y}, {w}, {d}"
                | ms, ws, ds when ms = 0<month> && ds = 0<day> && ws > 0<week> -> $"{y}, {w}"
                | ms, ws, ds when ms = 0<month> && ds > 0<day> && ws = 0<week> -> $"{y}, {d}"
                | ms, ws, ds when ms > 0<month> && ds > 0<day> && ws > 0<week> -> $"{y}, {m}, {w}, {d}"
                | ms, ws, ds when ms > 0<month> && ds = 0<day> && ws > 0<week> -> $"{y}, {m}, {w}"
                | ms, ws, ds when ms > 0<month> && ds > 0<day> && ws = 0<week> -> $"{y}, {m}, {d}"
                | ms, ws, ds when ms > 0<month> && ds = 0<day> && ws = 0<week> -> $"{y}, {m}"
                | _ -> $"{y}"


    /// Returns the translated word for the gender and age group, such as Boy or Female. Uses isAdult,
    /// which takes the adult mark into account.
    let genderWord tr (pat: PatientData) =
        let adult = pat |> isAdult

        let term =
            match pat.Gender, adult with
            | Male, true -> Terms.``Patient Male``
            | Male, false -> Terms.``Patient Boy``
            | Female, true -> Terms.``Patient Female``
            | Female, false -> Terms.``Patient Girl``
            | UnknownGender, _ -> Terms.``Patient Unknown Gender``

        tr term


    /// A weight in grams as kilograms.
    let kilograms (g: int<gram>) = float g / 1000.


    /// Formats a number in the language lang with at least 3 significant digits, as the patient line shows it.
    let number lang (f: float) = f |> decimal |> NumberText.ofDecimal lang 3


    /// Formats a weight in grams as a text in kg in the language lang, as the patient line shows it.
    let weightText lang g = $"%s{g |> kilograms |> number lang} kg"


    /// Returns the weight of the patient as a text in the language lang, or the text unknown when the patient has no
    /// weight.
    let weightOrUnknown lang unknown patient =
        patient
        |> Option.bind getWeight
        |> Option.map (weightText lang)
        |> Option.defaultValue unknown


    /// A height in cm in the language lang, as the patient line shows it.
    let heightText lang (h: int<cm>) = $"%s{float h |> number lang} cm"


    /// Returns the label of an access device: CVL, PVL or the given word for an enteral tube.
    let accessText tube access =
        match access with
        | CVL -> "CVL"
        | PVL -> "PVL"
        | EnteralTube -> tube


    /// Formats the estimated weight or height for the summary, in the language lang. Without a measured value it
    /// gives the estimate and the P3 - P97 range when known. Otherwise it gives the range, or the estimate when the
    /// range is unknown. Returns None when there is neither.
    let estimateText lang estimatedWord toNumber unit measured estimated p3 p97 =
        let number v = v |> toNumber |> number lang

        let range =
            match p3, p97 with
            | Some p3, Some p97 -> Some $"(%s{number p3} - %s{number p97} %s{unit})"
            | _ -> None

        match measured, estimated with
        | None, Some est ->
            [ Some $"%s{estimatedWord} %s{number est} %s{unit}"; range ]
            |> List.choose id
            |> String.concat " "
            |> Some
        | _ ->
            range
            |> Option.orElse (estimated |> Option.map (fun est -> $"(%s{number est} %s{unit})"))
            |> Option.map (fun s -> $"%s{estimatedWord}: %s{s}")


    let toString terms lang markDown (pat: PatientData) =
        let bold s = s |> Option.map (fun s -> if markDown then $"**{s}**" else s)

        let italic s = s |> Option.map (fun s -> if markDown then $"*{s}*" else s)

        let text = text terms lang

        let estimatedWord = text Terms.``Patient Estimated``

        [
            pat |> genderWord text |> Some |> bold

            Some $"%s{text Terms.``Patient Age``}:" |> italic

            pat.Age
            |> Option.map (Age.toString terms lang)
            |> bold
            |> Option.defaultValue ""
            |> Some

            Some $"%s{text Terms.``Patient Weight``}:" |> italic

            pat.Weight.Measured |> Option.map (weightText lang) |> bold


            estimateText
                lang
                estimatedWord
                kilograms
                "kg"
                pat.Weight.Measured
                pat.Weight.Estimated
                pat.Weight.EstimatedP3
                pat.Weight.EstimatedP97


            Some $"%s{text Terms.``Patient Length``}:" |> italic

            pat.Height.Measured |> Option.map (heightText lang) |> bold


            estimateText
                lang
                estimatedWord
                float
                "cm"
                pat.Height.Measured
                pat.Height.Estimated
                pat.Height.EstimatedP3
                pat.Height.EstimatedP97


            Some $"%s{text Terms.``Patient BSA``}:" |> italic
            pat.BodySurfaceArea
            |> Option.map (fun bsa -> $"%s{bsa |> NumberText.ofDecimal lang -1} m2")
            |> bold

            if pat.GestationalAge |> GestationalAge.mayBeGiven then
                (Some $", %s{text Terms.``Patient GA Age``}:") |> italic

                pat.GestationalAge
                |> GestationalAge.value
                |> Option.map (Age.gestAgeToString terms lang)
                |> Option.defaultValue ""
                |> Some

            if pat.RenalFunction |> Option.isSome then
                Some $"%s{text Terms.``Patient Renal Function``}:" |> italic
                pat.RenalFunction |> Option.map (RenalFunctionText.term >> text) |> bold

        ]
        |> List.choose id
        |> String.concat " "
        |> String.replace "  " " "
