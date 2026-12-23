namespace Informedica.GenOrder.Lib

// The preparation protocol of a continuous medication order.

open System
open FsToolkit.ErrorHandling
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib


/// Makes the preparation protocols of an order plan, one for each continuous medication order: the instructions to
/// prepare the order in a syringe. The pharmacy calls the print a VTGM protocol, short for voor toediening gereed
/// maken.
[<RequireQualifiedAccess>]
module PreparationProtocol =

    module VariableName = Informedica.GenSolver.Lib.Variable.Name
    module Minimum = Informedica.GenSolver.Lib.Variable.ValueRange.Minimum
    module Maximum = Informedica.GenSolver.Lib.Variable.ValueRange.Maximum
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange


    /// A part of a preparation text on the preparation protocol: a line of text, or a step of the bulleted list.
    [<RequireQualifiedAccess>]
    type PreparationPart =
        /// A line of text before the first bullet.
        | Line of string
        /// A step after a bullet, without the bullet.
        | Step of string


    /// A syringe label of the preparation protocol, in the parts the label prints.
    type SyringeLabel =
        {
            /// The date the label is printed, such as "17-9-2026".
            Date: string
            /// The bed of the patient.
            Bed: string
            /// The name and the id of the patient.
            Patient: string
            /// The substance and its quantity in a single syringe, such as "alprostadil 0,1 mg".
            Substance: string
            /// The volume and the diluent of a single syringe, such as "in 24 ml glucose 10%".
            Volume: string
            /// The rate and the dose, such as "0,5 ml/uur = 14 nanog/kg/min".
            Rate: string
            /// The expiry with the storage condition, such as "Exp: 18-09-26 22:00 KT".
            Expiry: string
        }


    /// A reason for the pharmacist to check the order before the syringe is prepared.
    [<RequireQualifiedAccess>]
    type ProtocolWarning =
        /// The dose of a substance or of the product is above the maximum of the dose rule.
        | DoseTooHigh
        /// The dose of a substance or of the product is below the minimum of the dose rule.
        | DoseTooLow
        /// The concentration of a substance in the syringe is outside the limits of the solution rule.
        | ConcentrationOutsideLimits
        /// The order is not calculated for the current patient data.
        | NotRecalculated
        /// The rules the order is made with no longer apply to the patient.
        | RulesNoLongerApply
        /// The order cannot be prepared with the divisibility of the product.
        | NotPreparable


    /// The content of a NICU preparation protocol: the preparation of a single continuous medication order in a
    /// syringe.
    type ProtocolDocument =
        {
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
            /// The generic of the order.
            Generic: string
            /// The substance of the order.
            Substance: string
            /// The quantity of the substance in a single syringe, such as 0,1 for 0,1 mg, rounded to 3 significant
            /// digits.
            Quantity: decimal
            /// The unit of the quantity of the substance, such as "mg".
            QuantityUnit: string
            /// The quantity of the substance in 1 mL of the product, such as 0,5 for 0,5 mg/ml, rounded to 3
            /// significant digits.
            ProductAmount: decimal
            /// The unit of the quantity of the substance in 1 mL of the product, such as "mg" for 0,5 mg/ml. This unit
            /// comes from the product and can differ from the unit of the quantity in the syringe.
            ProductUnit: string
            /// The volume of the product in a single syringe, in mL, rounded to 2 decimals.
            ProductVolume: decimal
            /// The diluent; an empty string for an order without a diluent.
            Diluent: string
            /// The volume of a single syringe, in mL, rounded to 2 decimals.
            TotalVolume: decimal
            /// The rate of the syringe in mL per hour, rounded to 2 decimals.
            Rate: decimal
            /// The dose of the substance, such as "14 nanog/kg/min".
            Dose: string
            /// The dose limits of the substance dose, such as "10 - 200 nanog/kg/min"; an empty string without
            /// limits.
            Advice: string
            /// The G-Standaard name of the product the substance is drawn from.
            Product: string
            /// The G-Standaard name of the product of the diluent; an empty string for an order without a diluent.
            DiluentProduct: string
            /// The number of syringes for 24 hours: 24 hours times the rate divided by the volume, rounded up, at
            /// least 1.
            Syringes: int
            /// The warnings that are printed next to the number of syringes; empty for an order within its rules.
            Warnings: ProtocolWarning list
            /// The preparation instructions of the solution rule.
            PreparationText: string
            /// The time the prepared syringe expires: the time the document is made plus the shelf life; None
            /// without a shelf life.
            ExpiresAt: DateTime option
            /// How the prepared syringe is stored, such as "KT" or "koelkast"; an empty string without a storage
            /// condition.
            StorageCondition: string
        }


    /// Returns the unit of a value unit as Dutch short text; for a combined unit such as mg/mL, the part before the
    /// slash. An empty string when the text of the value unit has no unit.
    let firstUnitOf vu =
        vu
        |> ValueUnit.toStringDecimalDutchShortWithPrec 3
        |> fun s -> s.Split(' ', 2)
        |> Array.tryItem 1
        |> Option.map (fun u -> u.Split('/')[0])
        |> Option.defaultValue ""


    /// Writes the dose limits of the constraints as "min - max unit", "vanaf min unit" or "tot max unit"; an empty
    /// string without limits. With both limits, the minimum is written in the unit of the maximum.
    let adviceOf cs =
        let text = PharmacyDocument.valueUnitText
        let valueOnly = text >> fun s -> s.Split(' ', 2)[0]

        match
            cs |> Constraints.getMin |> Option.map Minimum.toValueUnit,
            cs |> Constraints.getMax |> Option.map Maximum.toValueUnit
        with
        | Some min, Some max ->
            // The minimum and the maximum can be set from different limits, so in different units.
            let min = min |> ValueUnit.convertTo (max |> ValueUnit.getUnit)
            $"%s{valueOnly min} - %s{text max}"
        | Some min, None -> $"vanaf %s{text min}"
        | None, Some max -> $"tot %s{text max}"
        | None, None -> ""


    /// Returns the G-Standaard name of the product of a component: the labels of the products that apply to the
    /// component, joined by " / " when more than one applies. Without a label, the component name and form.
    let productNameOf productLabel (cmp: Component) =
        cmp
        |> Order.Orderable.Component.productsThatApply
        |> List.choose (_.Id >> productLabel)
        |> List.distinct
        |> function
            | [] -> $"%s{cmp.Name |> VariableName.toString} %s{cmp.Form}"
            | labels -> labels |> String.concat " / "


    /// Returns the number of syringes of the volume that the rate needs for 24 hours, rounded up and at least 1.
    /// None when the rate or the volume has no single value, or when the volume is 0.
    let syringesOf rate volume =
        let valueIn u vu =
            match vu |> ValueUnit.convertTo u |> ValueUnit.getValue with
            | [| v |] -> Some v
            | _ -> None

        match rate |> valueIn PharmacyDocument.mLPerHour, volume |> valueIn PharmacyDocument.mL with
        | Some r, Some v when v > 0N ->
            24N * r / v
            |> BigRational.toMinMultipleOf 1N
            |> max 1N
            |> BigRational.ToInt32
            |> Some
        | _ -> None


    /// Returns whether the highest value of an order variable is above the maximum of its constraints; false without
    /// a value or a maximum.
    let isAboveMax ovar =
        Option.map2
            Maximum.maxGTmax
            (ovar |> OrderVariable.getConstraints |> Constraints.getMax)
            (ovar.Variable.Values |> ValueRange.getMax)
        |> Option.defaultValue false


    /// Returns the warnings of an order. Checks the dose of the product, and the dose and the concentration of every
    /// substance in the product, and adds the notices of the scenario.
    let warningsOf (product: Component) (sc: OrderScenario) =
        let isOutside = OrderVariable.isWithinConstraints false >> not

        let doses =
            product.Dose :: (product.Items |> List.map _.Dose)
            |> List.collect (fun dose ->
                [
                    dose.Rate |> OrderVariable.Rate.toOrdVar
                    dose.RateAdjust |> OrderVariable.RateAdjust.toOrdVar
                ]
            )

        let concentrations =
            product.Items
            |> List.map (_.OrderableConcentration >> OrderVariable.Concentration.toOrdVar)

        [
            if doses |> List.exists isAboveMax then
                ProtocolWarning.DoseTooHigh
            elif doses |> List.exists isOutside then
                ProtocolWarning.DoseTooLow

            if concentrations |> List.exists isOutside then
                ProtocolWarning.ConcentrationOutsideLimits

            if sc.NotRecalculated then
                ProtocolWarning.NotRecalculated

            if sc.RulesNoLongerApply then
                ProtocolWarning.RulesNoLongerApply

            if sc.FitsOnlyWithoutDivisible then
                ProtocolWarning.NotPreparable
        ]


    /// Returns the diluent volume of the preparation: the syringe volume less the product volume.
    let preparedDiluentVolume doc = doc.TotalVolume - doc.ProductVolume


    /// Splits a preparation text into the lines before the first bullet and a step after each bullet. A line break
    /// inside a step becomes a space; empty lines and empty steps are left out.
    let preparationParts (text: string) =
        let parts = text.Replace("\r", "").Split '•'

        let lines =
            parts[0].Split '\n'
            |> Array.map String.trim
            |> Array.filter String.notEmpty
            |> Array.map PreparationPart.Line

        let steps =
            parts[1..]
            |> Array.map (fun s -> s.Replace('\n', ' ') |> String.trim)
            |> Array.filter String.notEmpty
            |> Array.map PreparationPart.Step

        Array.append lines steps |> Array.toList


    /// Makes the label of a syringe. Without a storage condition, the expiry ends with the time.
    let labelOf doc =
        // The numbers of the document are already rounded, so they are written in full.
        let f = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision -1

        {
            Date = doc.PrintedAt |> PharmacyDocument.labelDate
            Bed = doc.Bed
            Patient = $"%s{doc.Identity.Name} %s{doc.Identity.Id}"
            Substance = $"%s{doc.Substance} %s{f doc.Quantity} %s{doc.QuantityUnit}"
            Volume = $"in %s{f doc.TotalVolume} ml %s{doc.Diluent}"
            Rate = $"%s{f doc.Rate} ml/uur = %s{doc.Dose}"
            Expiry =
                match doc.ExpiresAt with
                | Some d ->
                    let time = d.ToString("dd-MM-yy HH:mm", PharmacyDocument.dutch)
                    $"Exp: %s{time} %s{doc.StorageCondition}" |> String.trim
                | None -> "Exp:"
        }


    /// Returns the labels of the syringes: two spare labels and one for each syringe.
    let labelsOf doc = doc |> labelOf |> List.replicate (2 + doc.Syringes)


    /// Makes the preparation protocol of a solved continuous medication order. The first component holds the
    /// substance, the other components are the diluent. Refused with MissingValue for the first value the order lacks.
    let ofScenario productLabel printedAt identity bed patientData versionNo prescriber signedAt (sc: OrderScenario) =
        let ord = sc.Order
        let require what = PharmacyDocument.require sc.Name what

        let dose (itm: Item) =
            if sc.UseAdjust then
                itm.Dose.RateAdjust |> OrderVariable.RateAdjust.toOrdVar
            else
                itm.Dose.Rate |> OrderVariable.Rate.toOrdVar

        result {
            let! product, diluents =
                match ord.Orderable.Components with
                | [] -> None
                | product :: diluents -> Some(product, diluents)
                |> require DocumentValue.Component

            let! itm =
                product.Items
                |> List.tryFind (fun i -> sc.Item |> Option.forall ((=) (i.Name |> VariableName.toString)))
                |> require DocumentValue.Substance

            let totalVar = ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar
            let rateVar = ord.Orderable.Dose.Rate |> OrderVariable.Rate.toOrdVar

            let! total =
                totalVar
                |> PharmacyDocument.decimalIn PharmacyDocument.mL
                |> require DocumentValue.Volume
            let! rate =
                rateVar
                |> PharmacyDocument.decimalIn PharmacyDocument.mLPerHour
                |> require DocumentValue.Rate

            let! syringes =
                Option.map2
                    syringesOf
                    (rateVar |> PharmacyDocument.singleValue)
                    (totalVar |> PharmacyDocument.singleValue)
                |> Option.flatten
                |> require DocumentValue.Volume

            let! productVolume =
                product.OrderableQuantity
                |> OrderVariable.Quantity.toOrdVar
                |> PharmacyDocument.decimalIn PharmacyDocument.mL
                |> require DocumentValue.ProductVolume

            let! quantity =
                itm.OrderableQuantity
                |> OrderVariable.Quantity.toOrdVar
                |> PharmacyDocument.singleValue
                |> require DocumentValue.SubstanceQuantity

            let! concentration =
                itm.ComponentConcentration
                |> OrderVariable.Concentration.toOrdVar
                |> PharmacyDocument.singleValue
                |> require DocumentValue.ProductConcentration

            let! productAmount =
                concentration
                |> PharmacyDocument.toDecimal
                |> require DocumentValue.ProductConcentration

            let! doseText = itm |> dose |> PharmacyDocument.textOf |> require DocumentValue.Dose

            let! quantityValue =
                quantity
                |> PharmacyDocument.toDecimal
                |> require DocumentValue.SubstanceQuantity

            return
                {
                    Identity = identity
                    PatientData = patientData
                    Bed = bed
                    Prescriber = prescriber
                    PrintedAt = printedAt
                    VersionNo = versionNo
                    SignedAt = signedAt
                    Generic = sc.Name
                    Substance = itm.Name |> VariableName.toString
                    Quantity = quantityValue
                    QuantityUnit = quantity |> firstUnitOf
                    ProductAmount = productAmount
                    ProductUnit = concentration |> firstUnitOf
                    ProductVolume = productVolume
                    Diluent = diluents |> List.map (_.Name >> VariableName.toString) |> String.concat " + "
                    TotalVolume = total
                    Rate = rate
                    Dose = doseText
                    Advice = itm |> dose |> OrderVariable.getConstraints |> adviceOf
                    Product = product |> productNameOf productLabel
                    DiluentProduct = diluents |> List.map (productNameOf productLabel) |> String.concat " + "
                    Syringes = syringes
                    Warnings = sc |> warningsOf product
                    PreparationText = sc.PreparationText
                    ExpiresAt =
                        sc.ShelfLife
                        |> Option.map (ValueUnit.convertTo Units.Time.minute)
                        |> Option.bind PharmacyDocument.decimalOf
                        |> Option.map (fun m -> printedAt.AddMinutes(float m))
                    StorageCondition = sc.StorageCondition
                }
        }


    /// Makes the preparation protocols of an order plan at the time printedAt, one for each continuous medication
    /// order, for the patient with the identity and the version with the number versionNo, signed by the prescriber at
    /// signedAt. The productLabel lookup gives the G-Standaard name of a product by its GPK. Refused with NoOrders for
    /// a plan without continuous medication, with IncompleteOrders for an order that is not solved, and with
    /// MissingValue for an order without a value the protocol needs.
    /// The bed is an empty string when it is not known.
    let create productLabel printedAt identity bed versionNo prescriber signedAt (plan: OrderPlan) =
        let ofScenario =
            ofScenario productLabel printedAt identity bed plan.PatientData versionNo prescriber signedAt

        plan
        |> PharmacyDocument.scenariosOf PharmacyDocumentKind.ContinuousMedication
        |> Result.bind (Array.toList >> List.traverseResultM ofScenario >> Result.map List.toArray)
