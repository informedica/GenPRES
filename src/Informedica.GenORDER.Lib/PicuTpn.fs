namespace Informedica.GenOrder.Lib

// The PICU TPN letter: the forms with their fixed rows, and the advice from the solution rules.

open System
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenCore.Lib.Ranges
open Informedica.GenForm.Lib


/// The PICU TPN letter to the pharmacy. The letter is printed on one of five forms, which follows from the protein
/// solution of the TPN or from the weight of the patient. The glucose rows and the advice for each day, which is the
/// normal quantity to prepare, come from the solution rules; the other rows of a form are fixed.
[<RequireQualifiedAccess>]
module PicuTpn =

    /// The form of the letter: one of the four BAXA forms, or the adult form.
    [<RequireQualifiedAccess>]
    type PicuForm =
        /// The form for a patient of 2 to 6 kg.
        | Baxa1
        /// The form for a patient of 7 to 15 kg.
        | Baxa2
        /// The form for a patient of 16 to 30 kg.
        | Baxa3
        /// The form for a patient of 31 to 50 kg.
        | Baxa4
        /// The form for a patient above 50 kg.
        | Adult


    /// The advice of a row for each day column; an empty string for a day without advice.
    type PicuAdvice =
        {
            /// The advice for day 1.
            Day1: string
            /// The advice for day 2.
            Day2: string
            /// The advice for day 3 and later.
            Day3: string
        }


    /// A row of the letter.
    type PicuRow =
        {
            /// The component as the letter names it; an empty string for an empty row.
            Label: string
            /// The advice.
            Advice: PicuAdvice
            /// The volume of the component in the prepared solution, in mL, rounded to 2 decimals; 0 when the
            /// component is not prescribed.
            Volume: decimal
        }


    /// A part of a block of the letter: the rows of a single pump.
    type PicuPart =
        {
            /// The rate in mL per hour, rounded up to 1 decimal; None for a part without an order.
            Rate: decimal option
            /// The fixed rows, followed by the spare rows.
            Rows: PicuRow list
            /// The sum of the volumes of the rows, in mL.
            Total: decimal
        }


    /// The content of a PICU TPN letter.
    type PicuTpnDocument =
        {
            /// The form of the letter.
            Form: PicuForm
            /// The patient of the order plan.
            Identity: PharmacyDocument.PatientIdentity
            /// The patient data the order plan is calculated with.
            PatientData: PatientData
            /// The bed of the patient; an empty string without a bed.
            Bed: string
            /// The name of the prescriber who signed the version of the order plan.
            Prescriber: string
            /// The time the document is made.
            PrintedAt: DateTime
            /// The number of the signed version of the order plan.
            VersionNo: int
            /// The time the prescriber signed the version of the order plan.
            SignedAt: DateTime
            /// The total fluid intake in 24 hours, in mL: the TPN, the lipids and the electrolyte and glucose
            /// solutions.
            TotalVolume: decimal
            /// Block A: the TPN with a protein solution. The adult form has two parts.
            Nutrition: PicuPart list
            /// Block B: the lipids.
            Lipids: PicuPart list
            /// Block C: the electrolyte and glucose solutions, and a TPN without a protein solution.
            Electrolytes: PicuPart list
        }


    /// A fixed row of a form.
    type PicuRowTemplate =
        {
            /// The label; None for a row that prints the name of the prescribed component.
            Label: string option
            /// The names of the components that are printed on the row.
            Names: string list
            /// The advice.
            Advice: PicuAdvice
        }


    /// The fixed rows of a part of a form.
    type PicuPartTemplate =
        {
            /// The fixed rows.
            Rows: PicuRowTemplate list
            /// The number of spare rows below the fixed rows.
            Spare: int
        }


    /// Returns the names of the protein solutions that belong to a form.
    let proteinsOf form =
        match form with
        | PicuForm.Baxa1 -> [ "NICU mix"; "Samenstelling B" ]
        | PicuForm.Baxa2 -> [ "Samenstelling C" ]
        | PicuForm.Baxa3 -> [ "Samenstelling D" ]
        | PicuForm.Baxa4 -> [ "Samenstelling E" ]
        | PicuForm.Adult -> [ "Nutriflex 70/240" ]


    /// Returns the form of a protein solution by the name of the component; None for a component that is not a
    /// protein solution. Upper and lower case are the same.
    let formOfProtein name =
        [
            PicuForm.Baxa1
            PicuForm.Baxa2
            PicuForm.Baxa3
            PicuForm.Baxa4
            PicuForm.Adult
        ]
        |> List.tryFind (proteinsOf >> List.exists (String.equalsCapInsens name))


    /// Returns the form for a weight in kg.
    let formOfWeight kg =
        if kg < 7m then PicuForm.Baxa1
        elif kg < 16m then PicuForm.Baxa2
        elif kg < 31m then PicuForm.Baxa3
        elif kg <= 50m then PicuForm.Baxa4
        else PicuForm.Adult


    /// Returns the title of a form.
    let title form =
        match form with
        | PicuForm.Baxa1 -> "Patienten 2-6 kg: BAXA 1"
        | PicuForm.Baxa2 -> "Patienten 7-15 kg: BAXA 2"
        | PicuForm.Baxa3 -> "Patienten 16-30 kg: BAXA 3"
        | PicuForm.Baxa4 -> "Patienten 31-50 kg: BAXA 4"
        | PicuForm.Adult -> "Patienten > 50 kg Volwassen schema"


    /// Makes the advice with the text that textOf gives for day 1, 2 and 3.
    let adviceOfDays textOf =
        {
            Day1 = textOf 1
            Day2 = textOf 2
            Day3 = textOf 3
        }


    /// Writes a range of volumes in the unit u: the normal value for a range from 10% below to 10% above it, such as
    /// "10 ml", and otherwise the range itself, such as "65 - 80 ml" or "max 15 ml". An empty string for an empty
    /// range.
    let rangeText u (range: MinMax) =
        let text vu =
            vu
            |> ValueUnit.convertTo u
            |> PharmacyDocument.decimalOf
            |> Option.map Decimal.toStringNumberNLWithoutTrailingZeros
            |> Option.defaultValue ""

        let textMl vu = $"%s{text vu} ml"

        match range.Min |> Option.map Limit.getValueUnit, range.Max |> Option.map Limit.getValueUnit with
        | Some min, Some max when min * DoseLimit.normMaxFactor =? max * DoseLimit.normMinFactor ->
            min / DoseLimit.normMinFactor |> textMl
        | _ -> range |> MinMax.toString textMl text "min " "min " "max " "max "


    /// Writes the quantity per kg of a dilution limit, followed by the quantity that does not depend on the weight,
    /// such as "max 1 ml/kg; max 15 ml".
    let limitText (limit: DilutionLimit) =
        let perKg =
            match
                limit.QuantityAdjust
                |> rangeText (PharmacyDocument.mL |> ValueUnit.per Units.Weight.kiloGram)
            with
            | "" -> ""
            | text -> $"%s{text}/kg"

        [ perKg; limit.Quantity |> rangeText PharmacyDocument.mL ]
        |> List.filter String.notEmpty
        |> String.concat "; "


    /// Returns the solution rules with a dose text for the day, such as "dag 3" or "dag 3 en verder" for day 3.
    let rulesOfDay day (rules: SolutionRule[]) =
        rules
        |> Array.filter (fun rule ->
            let text = rule.DoseType |> DoseType.getText

            text |> String.equalsCapInsens $"dag %i{day}"
            || text |> String.startsWithCapsInsensitive $"dag %i{day} "
        )


    /// Returns the solution rules of the generics with the names.
    let rulesOf names (rules: SolutionRule[]) =
        rules
        |> Array.filter (fun rule -> names |> List.exists (String.equalsCapInsens rule.Generic))


    /// Makes a fixed row for the components with the names. The advice for a day is the limit of the first of the
    /// components that a solution rule for the day limits.
    let row label names rules =
        {
            Label = label
            Names = names
            Advice =
                adviceOfDays (fun day ->
                    rules
                    |> rulesOfDay day
                    |> Array.tryPick (fun rule ->
                        names |> List.tryPick (fun name -> rule |> SolutionRule.componentLimit name)
                    )
                    |> Option.map limitText
                    |> Option.defaultValue ""
                )
        }


    /// Makes a row for each glucose that is the first diluent of a solution rule for day 1, 2 or 3. Days with the same
    /// glucose share a row.
    let glucoseRows rules =
        let glucoseOf (rule: SolutionRule) = rule.Diluents |> Array.tryHead |> Option.map _.Generic

        [ 1; 2; 3 ]
        |> List.collect (fun day -> rules |> rulesOfDay day |> Array.toList)
        |> List.choose glucoseOf
        |> List.distinct
        |> List.map (fun name ->
            rules
            |> Array.filter (glucoseOf >> (=) (Some name))
            |> row (name |> String.replace "gluc " "glucose " |> Some) [ name ]
        )


    /// Returns the fixed parts of block A, the TPN, of a form, with the advice of the solution rules for the patient.
    let nutritionTemplate form rules =
        let rules = rules |> rulesOf (proteinsOf form)

        let nacl = rules |> row (Some "NaCl 3% (0,5 mmol/ml)") [ "NaCl 3%" ]
        let kcl = rules |> row (Some "KCl 7,4 % (1 mmol/ml)") [ "KCl 7,4%" ]
        let protein = rules |> row None (proteinsOf form)
        let peditrace = rules |> row (Some "Peditrace") [ "Peditrace" ]

        match form with
        | PicuForm.Baxa1
        | PicuForm.Baxa2 ->
            [
                {
                    Rows = [ nacl; kcl; protein ] @ glucoseRows rules
                    Spare = 2
                }
            ]
        | PicuForm.Baxa3
        | PicuForm.Baxa4 ->
            [
                {
                    Rows = [ nacl; kcl; protein; peditrace ] @ glucoseRows rules
                    Spare = 2
                }
            ]
        | PicuForm.Adult ->
            [
                {
                    Rows = [ { protein with Label = Some "Nutriflex 70/240 speciaal" } ]
                    Spare = 1
                }
                {
                    Rows = [ peditrace; rules |> row (Some "glucose 10%") [ "gluc 10%" ] ]
                    Spare = 1
                }
            ]


    /// Returns the fixed part of block B, the lipids, of a form, with the advice of the solution rules for the
    /// patient.
    let lipidTemplate form rules =
        let names =
            [
                "Intralipid 20%"
                "Intralipid 20% (incl vitintra)"
                "SMOF 20%"
                "SMOF 20% (incl vitintra)"
            ]

        let rules = rules |> rulesOf names
        let lipid = rules |> row None names
        let vitintra = rules |> row (Some "Vitintra Infant") [ "Vitintra Infant" ]
        let soluvit = rules |> row (Some "Soluvit N") [ "Soluvit"; "Soluvit N" ]

        {
            Rows =
                match form with
                | PicuForm.Baxa1 -> [ lipid; vitintra ]
                | _ -> [ lipid; vitintra; soluvit ]
            Spare = 0
        }


    /// The fixed part of block C, the electrolyte and glucose solution. Every form has the same rows, without advice.
    let electrolyteTemplate =
        {
            Rows =
                [
                    [||] |> row (Some "NaCl 3% (0,5 mmol/ml)") [ "NaCl 3%" ]
                    [||] |> row (Some "KCl  (7,4%) (1 mmol/ml)") [ "KCl 7,4%" ]
                    [||] |> row (Some "CaCl2 3,3% (0,225 mmol/ml)") [ "CaCl2 3,3%" ]
                    [||] |> row (Some "MgCl2 10% (0,5 mmol/ml)") [ "MgCl2 10%" ]
                    [||] |> row (Some "glucose 10%") [ "gluc 10%" ]
                ]
            Spare = 1
        }
