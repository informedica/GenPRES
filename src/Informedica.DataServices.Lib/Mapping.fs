namespace Informedica.DataServices.Lib


/// Maps what the source holds for a hospital number to a GenCORE patient. Pure: no database, no clock.
module Mapping =

    open System
    open System.Text.Json
    open FsToolkit.ErrorHandling
    open Informedica.GenCore.Lib
    open Informedica.GenCore.Lib.Patients


    /// How the source maps to GenCORE, read from the mapping file.
    type Settings =
        {
            /// The parameter ids of the signals.
            Parameters: ParameterIds
            /// The name of a logical unit, compared trimmed and without case, to the department with the name the
            /// rules use. A unit not in the list becomes an OtherDepartment with its own name.
            Departments: (string * Department) list
            /// The text of a gender signal, compared trimmed and without case, to the gender. A text not in the list
            /// is an unknown gender.
            Genders: (string * Gender) list
            /// The name of a user type, compared trimmed and without case, to the role of a user of that type. A user
            /// type not in the list gives no role.
            UserTypes: (string * Role) list
            /// The schema of each source.
            Schemas: SourceSchemas
            /// The queries on the source, with their placeholders.
            Queries: SourceQueries
        }


    /// Why the record of a hospital number gives no patient.
    [<RequireQualifiedAccess>]
    type MappingError =
        /// The source has no admission for the hospital number.
        | NoAdmission
        /// Neither a birth date signal nor a birth date column: the patient cannot be identified.
        | NoBirthDate
        /// The birth date is after the date the patient is mapped at.
        | BirthDateAfterNow of DateTime


    /// Why the mapping file gives no settings.
    [<RequireQualifiedAccess>]
    type SettingsError =
        /// The file is not JSON, or a part of it is not the JSON kind the mapping expects; the parser message.
        | InvalidJson of message: string
        /// The field with this name is missing.
        | MissingField of field: string
        /// The field with this name, or a value in it, is not a whole number.
        | NotWholeNumber of field: string
        /// The field with this name is not a text.
        | NotText of field: string
        /// The field with this name is a blank text.
        | BlankText of field: string
        /// The queries file gives no queries.
        | InvalidQueries of Queries.ParseError
        /// The gender of the text with this name is not male or female.
        | UnknownGender of text: string
        /// The department kind is not one of the known kinds.
        | UnknownDepartmentKind of kind: string
        /// The role of the user type with this name is not prescriber or reader.
        | UnknownRole of userType: string
        /// The department of the logical unit with this name is wrong.
        | InvalidDepartment of logicalUnit: string * error: SettingsError


    /// The kinds of department the mapping file names, each with the function that makes a department of that kind.
    let departmentKinds =
        [
            "adultICU", Department.adultICU
            "pediatricICU", Department.pediatricICU
            "neonatalICU", Department.neonatalICU
            "adultDepartment", Department.adultDepartment
            "pediatricDepartment", Department.pediatricDepartment
            "outpatientClinic", Department.outpatientClinic
            "otherDepartment", Department.otherDepartment
        ]


    /// Parses the mapping file json and the queries file sql. The mapping file is a JSON object with the parameter ids,
    /// the genders, the departments, the roles of the user types and the schemas; a key that ends in _comment is
    /// ignored. See Queries.parse for the queries file. Returns the error of the first field or query that is missing
    /// or wrong.
    let parseSettings (json: string) sql =
        let field (name: string) (el: JsonElement) =
            match el.TryGetProperty name with
            | true, value -> Ok value
            | false, _ -> Error(SettingsError.MissingField name)

        let wholeNumber name (el: JsonElement) =
            let notWhole = Error(SettingsError.NotWholeNumber name)

            match el.ValueKind with
            | JsonValueKind.Number ->
                match el.TryGetInt32() with
                | true, i -> Ok i
                | false, _ -> notWhole
            | _ -> notWhole

        let id name el = el |> field name |> Result.bind (wholeNumber name)

        let text name el =
            el
            |> field name
            |> Result.bind (fun value ->
                match value.ValueKind with
                | JsonValueKind.String -> Ok(value.GetString())
                | _ -> Error(SettingsError.NotText name)
            )

        let entries (el: JsonElement) =
            el.EnumerateObject()
            |> Seq.filter (fun p -> not (p.Name.EndsWith "_comment"))
            |> List.ofSeq

        let parameters el : Result<ParameterIds, SettingsError> =
            result {
                let! birthDate = el |> id "birthDate"
                let! birthWeight = el |> id "birthWeight"
                let! weights = el |> field "weights"

                let! weights =
                    weights.EnumerateArray()
                    |> List.ofSeq
                    |> List.traverseResultM (wholeNumber "weights")

                let! height = el |> id "height"
                let! gestationalWeeks = el |> id "gestationalWeeks"
                let! gestationalDays = el |> id "gestationalDays"
                let! gender = el |> id "gender"

                return
                    {
                        BirthDate = birthDate
                        BirthWeight = birthWeight
                        Weights = weights
                        Height = height
                        GestationalWeeks = gestationalWeeks
                        GestationalDays = gestationalDays
                        Gender = gender
                    }
            }

        let gender (p: JsonProperty) =
            let value =
                match p.Value.ValueKind with
                | JsonValueKind.String -> p.Value.GetString()
                | _ -> ""

            match
                [ Gender.male; Gender.female ]
                |> List.tryFind (fun g -> Gender.toString g = value)
            with
            | Some g -> Ok(p.Name, g)
            | None -> Error(SettingsError.UnknownGender p.Name)

        let userType (p: JsonProperty) =
            let value =
                match p.Value.ValueKind with
                | JsonValueKind.String -> p.Value.GetString()
                | _ -> ""

            match value with
            | "prescriber" -> Ok(p.Name, Role.Prescriber)
            | "reader" -> Ok(p.Name, Role.Reader)
            | _ -> Error(SettingsError.UnknownRole p.Name)

        let department (p: JsonProperty) =
            let invalid error = SettingsError.InvalidDepartment(p.Name, error)
            let ofDepartment = Result.mapError invalid

            result {
                let! kind = p.Value |> text "kind" |> ofDepartment
                let! name = p.Value |> text "name" |> ofDepartment

                match departmentKinds |> List.tryFind (fst >> (=) kind) with
                | Some(_, make) -> return p.Name, make name
                | None -> return! Error(invalid (SettingsError.UnknownDepartmentKind kind))
            }

        let schema name el =
            el
            |> text name
            |> Result.bind (fun s ->
                if String.IsNullOrWhiteSpace s then
                    Error(SettingsError.BlankText name)
                else
                    Ok(s.Trim())
            )

        let schemas el =
            result {
                let! mv6 = el |> schema "mv6"
                let! dataPlatform = el |> schema "dataplatform"

                return
                    {
                        Mv6 = mv6
                        DataPlatform = dataPlatform
                    }
            }

        try
            use doc = JsonDocument.Parse json
            let root = doc.RootElement

            result {
                let! parameters = root |> field "parameters" |> Result.bind parameters
                let! genders = root |> field "genders" |> Result.bind (entries >> List.traverseResultM gender)

                let! departments =
                    root
                    |> field "departments"
                    |> Result.bind (entries >> List.traverseResultM department)

                let! userTypes =
                    root
                    |> field "userTypes"
                    |> Result.bind (entries >> List.traverseResultM userType)

                let! schemas = root |> field "schemas" |> Result.bind schemas
                let! queries = sql |> Queries.parse |> Result.mapError SettingsError.InvalidQueries

                return
                    {
                        Parameters = parameters
                        Genders = genders
                        Departments = departments
                        UserTypes = userTypes
                        Schemas = schemas
                        Queries = queries
                    }
            }
        with
        | :? JsonException as e -> Error(SettingsError.InvalidJson e.Message)
        | :? InvalidOperationException as e -> Error(SettingsError.InvalidJson e.Message)


    /// The queries of the settings for a source, with the schema of the source and the parameter ids filled in.
    let queriesOf source settings =
        let schema =
            match source with
            | PatientDataSource.Mv6 _ -> settings.Schemas.Mv6
            | PatientDataSource.DataPlatform _ -> settings.Schemas.DataPlatform

        settings.Queries |> Queries.forSchema schema settings.Parameters


    /// The admission the patient data is taken from: the admission without a discharge date with the latest admission
    /// date, else the admission with the latest admission date. None for no admission.
    let currentAdmission (admissions: AdmissionRow list) =
        let latest adms =
            adms |> List.sortByDescending (fun a -> a.AdmissionDate) |> List.tryHead

        match admissions |> List.filter (fun a -> a.DischargeDate.IsNone) |> latest with
        | Some adm -> Some adm
        | None -> admissions |> latest


    /// Returns a name trimmed and in lower case, so that names compare without spaces around them and without case.
    let normalize (s: string) = s.Trim().ToLowerInvariant()


    /// The department of a logical unit name.
    let department settings (logicalUnit: string option) =
        match logicalUnit |> Option.filter (String.IsNullOrWhiteSpace >> not) with
        | None -> Department.unknown
        | Some lu ->
            settings.Departments
            |> List.tryFind (fun (name, _) -> normalize name = normalize lu)
            |> Option.map snd
            |> Option.defaultValue (lu.Trim() |> Department.otherDepartment)


    /// The name of the bed of an admission, trimmed; None without a bed or with a blank name.
    let bed (adm: AdmissionRow) =
        adm.Bed |> Option.map _.Trim() |> Option.filter (String.IsNullOrEmpty >> not)


    /// The full name: the first name and the last name, trimmed; either may be missing or blank.
    let fullName (firstName: string option) lastName =
        [ firstName; lastName ]
        |> List.choose (Option.map _.Trim())
        |> List.filter (String.IsNullOrWhiteSpace >> not)
        |> String.concat " "


    /// The latest signal of the parameter ids, by time; at the same time the first one read.
    let latest ids (signals: SignalRow list) =
        signals
        |> List.filter (fun s -> ids |> List.contains s.ParameterId)
        |> List.sortByDescending _.Time
        |> List.tryHead


    /// Whether the unit name of a number signal is gram.
    let isGram unit =
        match unit |> Option.map normalize with
        | Some "g"
        | Some "gr"
        | Some "gram" -> true
        | _ -> false


    /// Whether the unit name of a number signal is kg; a signal without a unit name is in kg.
    let isKilogram unit =
        match unit |> Option.map normalize with
        | None
        | Some "kg"
        | Some "kilogram" -> true
        | _ -> false


    /// Whether the unit name of a number signal is meter.
    let isMeter unit =
        match unit |> Option.map normalize with
        | Some "m"
        | Some "meter" -> true
        | _ -> false


    /// Whether the unit name of a number signal is cm; a signal without a unit name is in cm.
    let isCentimeter unit =
        match unit |> Option.map normalize with
        | None
        | Some "cm"
        | Some "centimeter" -> true
        | _ -> false


    /// A weight value from a number signal in kg or in gram. None for a value of zero or less, and for another unit.
    let weightValue (signal: SignalRow) =
        match signal.Value with
        | SignalValue.Number(v, unit) when v > 0m && isGram unit -> v |> WeightValue.weightInGram |> Some
        | SignalValue.Number(v, unit) when v > 0m && isKilogram unit -> v |> WeightValue.weightInKg |> Some
        | _ -> None


    /// A height value from a number signal in cm or in meter. None for a value of zero or less, and for another unit.
    let heightValue (signal: SignalRow) =
        match signal.Value with
        | SignalValue.Number(v, unit) when v > 0m && isMeter unit -> v |> HeightValue.heightInMeter |> Some
        | SignalValue.Number(v, unit) when v > 0m && isCentimeter unit -> v |> HeightValue.heightInCm |> Some
        | _ -> None


    /// The number of a number signal; None for a date or a text signal.
    let number (signal: SignalRow) =
        match signal.Value with
        | SignalValue.Number(v, _) -> Some v
        | SignalValue.Date _
        | SignalValue.Text _ -> None


    /// The birth date: the latest birth date signal, else the birth date column of the admission.
    let birthDate (ids: ParameterIds) (adm: AdmissionRow) (signals: SignalRow list) =
        let fromSignal =
            signals
            |> latest [ ids.BirthDate ]
            |> Option.bind (fun s ->
                match s.Value with
                | SignalValue.Date dt -> Some dt
                | SignalValue.Number _
                | SignalValue.Text _ -> None
            )

        fromSignal |> Option.orElse adm.BirthDate


    /// The gestational age at birth from the latest weeks and days signals; None without a weeks signal.
    let gestationalAge (ids: ParameterIds) (signals: SignalRow list) =
        let weeks = signals |> latest [ ids.GestationalWeeks ] |> Option.bind number
        let days = signals |> latest [ ids.GestationalDays ] |> Option.bind number

        match weeks with
        | Some w when w > 0m ->
            let d = days |> Option.defaultValue 0m

            AgeWeeksDays.create (w |> int |> Conversions.weekFromInt) (d |> int |> Conversions.dayFromInt)
            |> Some
        | _ -> None


    /// The weight: the latest weight signal as the measured calculation weight, and the birth weight.
    let weight (ids: ParameterIds) (signals: SignalRow list) =
        let measured =
            signals
            |> latest ids.Weights
            |> Option.bind (fun s -> s |> weightValue |> Option.map (WeightAtDate.create (Some s.Time.Date)))

        let birth = signals |> latest [ ids.BirthWeight ] |> Option.bind weightValue

        Weight.create (measured |> Option.toList) birth [] (measured |> Option.map Measured)


    /// The height: the latest height signal as the measured calculation height.
    let height (ids: ParameterIds) (signals: SignalRow list) =
        let measured =
            signals
            |> latest [ ids.Height ]
            |> Option.bind (fun s -> s |> heightValue |> Option.map (HeightAtDate.create (Some s.Time.Date)))

        Height.create (measured |> Option.toList) None (measured |> Option.map Measured)


    /// The gender: the text of the latest gender signal, compared trimmed and without case to the genders of the
    /// settings. An unknown gender without a gender signal or for a text not in the settings.
    let gender settings (signals: SignalRow list) =
        signals
        |> latest [ settings.Parameters.Gender ]
        |> Option.bind (fun s ->
            match s.Value with
            | SignalValue.Text t -> Some t
            | SignalValue.Number _
            | SignalValue.Date _ -> None
        )
        |> Option.bind (fun t -> settings.Genders |> List.tryFind (fun (text, _) -> normalize text = normalize t))
        |> Option.map snd
        |> Option.defaultValue UnknownGender


    /// Maps the record of a hospital number to a patient with its ages at now and the bed of the current admission.
    /// The patient id is the hospital number GenPRES was launched with. Diagnoses, accesses and the renal function are
    /// not read: the user enters them.
    let toPatient settings (now: DateTime) (patientId: string) (record: SourceRecord) =
        match record.Admissions |> currentAdmission with
        | None -> Error MappingError.NoAdmission
        | Some adm ->
            let ids = settings.Parameters

            match birthDate ids adm record.Signals with
            | None -> Error MappingError.NoBirthDate
            | Some bd when bd.Date > now.Date -> Error(MappingError.BirthDateAfterNow bd)
            | Some bd ->
                let identity =
                    PatientIdentity.create patientId (fullName adm.FirstName adm.LastName) (BirthDate.fromDate bd)
                    |> Some

                let patient =
                    PatientData.create
                        (department settings adm.LogicalUnit)
                        [||]
                        (gender settings record.Signals)
                        None
                        (weight ids record.Signals)
                        (height ids record.Signals)
                        (gestationalAge ids record.Signals)
                    |> Patient.createAt now identity

                Ok { patient with Bed = adm |> bed }
