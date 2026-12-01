namespace Informedica.GenOrder.Lib


/// Creates the medications of a prescription rule, one for each solution rule or a single medication when the rule
/// has no solution rules, each with its product components, substance items and limits, and builds an order from a
/// medication.
module Medication =

    open System
    open Informedica.Utils.Lib
    open Informedica.Utils.Lib.BCL
    open Informedica.GenForm.Lib
    // Opened after GenForm, so ProductComponent is the GenOrder type and not the GenForm type.
    open Informedica.GenOrder.Lib.Types
    // Opened after the GenOrder types, so the Unit and Time cases of GenUnits shadow the GenOrder Time type.
    open Informedica.GenUnits.Lib
    open Informedica.GenCore.Lib.Ranges

    /// Checks that the unit of a dose limit field has the adjust unit and the time unit the field needs.
    module UnitValidation =

        /// Whether a unit is or contains a weight or body surface area unit.
        let rec private isAdjustUnitType (u: Unit) =
            match u with
            | Weight _ -> true
            | BSA _ -> true
            | CombiUnit(ul, _, ur) -> isAdjustUnitType ul || isAdjustUnitType ur
            | _ -> false


        /// Whether a unit is or contains a time unit.
        let rec private isTimeUnitType (u: Unit) =
            match u with
            | Time _ -> true
            | CombiUnit(ul, _, ur) -> isTimeUnitType ul || isTimeUnitType ur
            | _ -> false


        /// Whether a unit has a weight or body surface area unit in the denominator of a Per.
        let rec hasAdjustUnit (u: Unit) =
            match u with
            | CombiUnit(ul, OpPer, ur) -> isAdjustUnitType ur || hasAdjustUnit ul
            | CombiUnit(ul, _, ur) -> hasAdjustUnit ul || hasAdjustUnit ur
            | _ -> false


        /// Whether a unit has a time unit in the denominator of a Per.
        let rec hasTimeUnit (u: Unit) =
            match u with
            | CombiUnit(ul, OpPer, ur) -> isTimeUnitType ur || hasTimeUnit ul
            | CombiUnit(ul, _, ur) -> hasTimeUnit ul || hasTimeUnit ur
            | _ -> false


        /// Checks that a Quantity unit has no adjust unit and no time unit, or returns the error text.
        let validateQuantityUnit (u: Unit) =
            if hasAdjustUnit u then
                Error "Quantity cannot have adjust unit"
            elif hasTimeUnit u then
                Error "Quantity cannot have time unit"
            else
                Ok()


        /// Checks that a QuantityAdjust unit has an adjust unit and no time unit, or returns the error text.
        let validateQuantityAdjustUnit (u: Unit) =
            if not (hasAdjustUnit u) then
                Error "QuantityAdjust must have adjust unit (kg/m2)"
            elif hasTimeUnit u then
                Error "QuantityAdjust cannot have time unit"
            else
                Ok()


        /// Checks that a PerTime unit has no adjust unit and has a time unit, or returns the error text.
        let validatePerTimeUnit (u: Unit) =
            if hasAdjustUnit u then
                Error "PerTime cannot have adjust unit"
            elif not (hasTimeUnit u) then
                Error "PerTime must have time unit"
            else
                Ok()


        /// Checks that a PerTimeAdjust unit has an adjust unit and a time unit, or returns the error text.
        let validatePerTimeAdjustUnit (u: Unit) =
            if not (hasAdjustUnit u) then
                Error "PerTimeAdjust must have adjust unit (kg/m2)"
            elif not (hasTimeUnit u) then
                Error "PerTimeAdjust must have time unit"
            else
                Ok()


        /// Checks that a Rate unit has no adjust unit and has a time unit, or returns the error text.
        let validateRateUnit (u: Unit) =
            if hasAdjustUnit u then
                Error "Rate cannot have adjust unit"
            elif not (hasTimeUnit u) then
                Error "Rate must have time unit"
            else
                Ok()


        /// Checks that a RateAdjust unit has an adjust unit and a time unit, or returns the error text.
        let validateRateAdjustUnit (u: Unit) =
            if not (hasAdjustUnit u) then
                Error "RateAdjust must have adjust unit (kg/m2)"
            elif not (hasTimeUnit u) then
                Error "RateAdjust must have time unit"
            else
                Ok()


    module Limit = Limit


    let private tryHead m = Array.map m >> Array.tryHead >> Option.defaultValue ""


    /// Holds an empty substance item and creates a substance item from its name, quantities, concentrations, dose limit
    /// and dilution limit.
    module SubstanceItem =


        /// An empty Substance Item record.
        let item =
            {
                Name = ""
                Quantities = None
                Concentrations = None
                Dose = None
                Dilution = None
            }


        let create nme qts conc dos dilutionLimit =
            {
                Name = nme
                Quantities = qts
                Concentrations = conc
                Dose = dos
                Dilution = dilutionLimit
            }


    /// Holds an empty product component, creates a product component from its parts and tells whether a product can be
    /// made from given substances.
    module ProductComponent =


        /// An empty Product Component record.
        let cmp =
            {
                Name = ""
                Form = ""
                Quantities = None
                Divisible = None
                Dilution = None
                Dose = None
                Substances = []
                Products = []
            }

        let create nme frm qts div dos dilutionLimit sbs : ProductComponent =
            {
                Name = nme
                Form = frm
                Quantities = qts
                Divisible = div
                Dose = dos
                Dilution = dilutionLimit
                Substances = sbs
                Products = []
            }


        /// A product can be made from the substances when every strength names one of them and
        /// that substance has concentrations in the strength's unit group.
        let madeOf (sis: SubstanceItem list) (p: ComponentProduct) =
            p.Strengths
            |> List.forall (fun ps ->
                sis
                |> List.exists (fun si ->
                    si.Name |> String.equalsCapInsens ps.Substance
                    && si.Concentrations |> Option.exists (ValueUnit.eqsGroup ps.Strength)
                )
            )


    /// Returns the reconstitution a product was made with: the single reconstitution of a product that
    /// requires reconstitution. Returns None for a product that requires no reconstitution, or that does not have
    /// exactly one reconstitution.
    let reconstitutionOf (p: Product) =
        if p.RequiresReconstitution then
            p.Reconstitution
            |> Array.tryExactlyOne
            |> Option.map (fun r ->
                {
                    Solvent = r.Rule.Solvent
                    SolventVolume = r.Rule.SolventVolume
                    ExpansionVolume = r.Rule.ExpansionVolume
                }
            )
        else
            None


    /// Returns the predilution a product was made with; None for a product that is not pre-diluted.
    let predilutionOf (p: Product) =
        p.Predilution
        |> Option.map (fun pd ->
            {
                MedVolume = pd.Rule.MedVolume
                DiluentVolume = pd.Rule.DiluentVolume
                Diluent = pd.Rule.Diluent
            }
        )


    /// An empty medication record.
    let template =
        {
            Id = ""
            Name = ""
            Components = []
            Quantity = MinMax.empty
            QuantityAdjust = MinMax.empty
            Quantities = None
            Route = ""
            OrderType = AnyOrder
            Frequencies = None
            Time = MinMax.empty
            Dose = None
            Div = None
            DoseCount = MinMax.empty
            Adjust = None
        }


    /// Holds the serializable shape of a medication, used for the medication text and its schema, and converts a
    /// medication to and from the Dto. Reading a Dto returns every error with the path of its field.
    ///
    /// A missing value is null or an empty array, and a number is written as its exact text. A limit has no target
    /// field; the target follows from where the limit is placed. The Dto classes allow null, so the serializer can
    /// leave a missing field out of the text.
    module Dto =

        open FsToolkit.ErrorHandling


        /// A value with its unit: the numbers as their exact text.
        [<AllowNullLiteral>]
        type ValueDto() =
            member val Value: string[] = [||] with get, set
            member val Unit: string = null with get, set


        /// A minimum or a maximum: a value with its unit, inclusive or exclusive.
        [<AllowNullLiteral>]
        type LimitDto() =
            member val Value: string[] = [||] with get, set
            member val Unit: string = null with get, set
            member val Inclusive = false with get, set


        /// A range: an optional minimum and maximum.
        [<AllowNullLiteral>]
        type MinMaxDto() =
            member val Min: LimitDto = null with get, set
            member val Max: LimitDto = null with get, set


        /// A dose limit. Its target follows from where it is placed: the medication, a component or a substance.
        [<AllowNullLiteral>]
        type DoseLimitDto() =
            member val DoseUnit: string = null with get, set
            member val AdjustUnit: string = null with get, set
            member val Quantity: MinMaxDto = null with get, set
            member val QuantityAdjust: MinMaxDto = null with get, set
            member val PerTime: MinMaxDto = null with get, set
            member val PerTimeAdjust: MinMaxDto = null with get, set
            member val Rate: MinMaxDto = null with get, set
            member val RateAdjust: MinMaxDto = null with get, set


        /// A dilution limit. Its target follows from where it is placed; it reads back without products.
        [<AllowNullLiteral>]
        type DilutionLimitDto() =
            member val Quantity: MinMaxDto = null with get, set
            member val QuantityAdjust: MinMaxDto = null with get, set
            member val Quantities: ValueDto = null with get, set
            member val Concentration: MinMaxDto = null with get, set


        /// The strength of one substance of a product.
        [<AllowNullLiteral>]
        type StrengthDto() =
            member val Substance: string = null with get, set
            member val Strength: ValueDto = null with get, set


        /// The reconstitution a product was made with.
        [<AllowNullLiteral>]
        type ReconstitutionDto() =
            member val Solvent: string = null with get, set
            member val SolventVolume: ValueDto = null with get, set
            member val ExpansionVolume: ValueDto = null with get, set


        /// The predilution a product was made with.
        [<AllowNullLiteral>]
        type PredilutionDto() =
            member val MedVolume: ValueDto = null with get, set
            member val DiluentVolume: ValueDto = null with get, set
            member val Diluent: string = null with get, set


        /// A product a component can be made of.
        [<AllowNullLiteral>]
        type ProductDto() =
            member val Id: string = null with get, set
            member val FormQuantities: ValueDto = null with get, set
            member val Strengths: StrengthDto[] = [||] with get, set
            member val Reconstitution: ReconstitutionDto = null with get, set
            member val Predilution: PredilutionDto = null with get, set


        /// A substance of a component.
        [<AllowNullLiteral>]
        type SubstanceDto() =
            member val Name: string = null with get, set
            member val Quantities: ValueDto = null with get, set
            member val Concentrations: ValueDto = null with get, set
            member val Dose: DoseLimitDto = null with get, set
            member val Dilution: DilutionLimitDto = null with get, set


        /// A component of the medication.
        [<AllowNullLiteral>]
        type ComponentDto() =
            member val Name: string = null with get, set
            member val Form: string = null with get, set
            member val Quantities: ValueDto = null with get, set
            member val Divisible: string = null with get, set
            member val Dose: DoseLimitDto = null with get, set
            member val Dilution: DilutionLimitDto = null with get, set
            member val Products: ProductDto[] = [||] with get, set
            member val Substances: SubstanceDto[] = [||] with get, set


        /// The medication.
        [<AllowNullLiteral>]
        type Dto() =
            member val Id: string = null with get, set
            member val Name: string = null with get, set
            member val Route: string = null with get, set
            member val OrderType: string = null with get, set
            member val Quantity: MinMaxDto = null with get, set
            member val QuantityAdjust: MinMaxDto = null with get, set
            member val Quantities: ValueDto = null with get, set
            member val Adjust: ValueDto = null with get, set
            member val Frequencies: ValueDto = null with get, set
            member val Time: MinMaxDto = null with get, set
            member val Dose: DoseLimitDto = null with get, set
            member val DoseCount: MinMaxDto = null with get, set
            member val Div: string = null with get, set
            member val Components: ComponentDto[] = [||] with get, set


        let numbersToText vs = vs |> Array.map BigRational.toStringExact


        let numberOptToText br = br |> Option.map BigRational.toStringExact |> Option.toObj


        /// Parses a unit from its text, or returns None. A FormatException of the parser, for an unknown unit
        /// group as in mg[Banana] or a factor of 0 as in 0 IU/ml, also gives None.
        let tryParseUnit s =
            try
                s |> UnitsParse.fromString
            with :? System.FormatException ->
                None


        /// Writes a unit in English short form without its group, or with the group when the form without the
        /// group does not parse back to the same unit.
        let unitToString u =
            let s = u |> Units.toStringEngShortWithoutGroup

            match s |> tryParseUnit with
            | Some back when back = u -> s
            | _ -> u |> Units.toStringEngShort


        let valueToDto vu =
            let v, u = vu |> ValueUnit.get
            ValueDto(Value = (v |> numbersToText), Unit = (u |> unitToString))


        let valueOptToDto vu = vu |> Option.map valueToDto |> Option.toObj


        let limitToDto lim =
            let incl, vu =
                match lim with
                | Inclusive vu -> true, vu
                | Exclusive vu -> false, vu

            let value = vu |> valueToDto
            LimitDto(Value = value.Value, Unit = value.Unit, Inclusive = incl)


        let minMaxToDto (mm: MinMax) =
            if mm = MinMax.empty then
                null
            else
                MinMaxDto(
                    Min = (mm.Min |> Option.map limitToDto |> Option.toObj),
                    Max = (mm.Max |> Option.map limitToDto |> Option.toObj)
                )


        let doseLimitToDto (dl: DoseLimit) =
            DoseLimitDto(
                DoseUnit =
                    (match dl.DoseUnit with
                     | NoUnit -> null
                     | u -> u |> unitToString),
                AdjustUnit = (dl.AdjustUnit |> Option.map unitToString |> Option.toObj),
                Quantity = (dl.Quantity |> minMaxToDto),
                QuantityAdjust = (dl.QuantityAdjust |> minMaxToDto),
                PerTime = (dl.PerTime |> minMaxToDto),
                PerTimeAdjust = (dl.PerTimeAdjust |> minMaxToDto),
                Rate = (dl.Rate |> minMaxToDto),
                RateAdjust = (dl.RateAdjust |> minMaxToDto)
            )


        let dilutionLimitToDto (dilutionLimit: DilutionLimit) =
            DilutionLimitDto(
                Quantity = (dilutionLimit.Quantity |> minMaxToDto),
                QuantityAdjust = (dilutionLimit.QuantityAdjust |> minMaxToDto),
                Quantities = (dilutionLimit.Quantities |> valueOptToDto),
                Concentration = (dilutionLimit.Concentration |> minMaxToDto)
            )


        let strengthToDto (ps: ProductStrength) =
            StrengthDto(Substance = ps.Substance, Strength = (ps.Strength |> valueToDto))


        let reconstitutionToDto (r: ComponentReconstitution) =
            ReconstitutionDto(
                Solvent = r.Solvent,
                SolventVolume = (r.SolventVolume |> valueToDto),
                ExpansionVolume = (r.ExpansionVolume |> valueOptToDto)
            )


        let predilutionToDto (pd: ComponentPredilution) =
            PredilutionDto(
                MedVolume = (pd.MedVolume |> valueToDto),
                DiluentVolume = (pd.DiluentVolume |> valueToDto),
                Diluent = pd.Diluent
            )


        let productToDto (p: ComponentProduct) =
            ProductDto(
                Id = p.Id,
                FormQuantities = (p.FormQuantities |> valueOptToDto),
                Strengths = (p.Strengths |> List.map strengthToDto |> List.toArray),
                Reconstitution = (p.Reconstitution |> Option.map reconstitutionToDto |> Option.toObj),
                Predilution = (p.Predilution |> Option.map predilutionToDto |> Option.toObj)
            )


        let substanceToDto (si: SubstanceItem) =
            SubstanceDto(
                Name = (si.Name |> DtoResult.blankToNull),
                Quantities = (si.Quantities |> valueOptToDto),
                Concentrations = (si.Concentrations |> valueOptToDto),
                Dose = (si.Dose |> Option.map doseLimitToDto |> Option.toObj),
                Dilution = (si.Dilution |> Option.map dilutionLimitToDto |> Option.toObj)
            )


        let componentToDto (pc: ProductComponent) =
            ComponentDto(
                Name = (pc.Name |> DtoResult.blankToNull),
                Form = (pc.Form |> DtoResult.blankToNull),
                Quantities = (pc.Quantities |> valueOptToDto),
                Divisible = (pc.Divisible |> numberOptToText),
                Dose = (pc.Dose |> Option.map doseLimitToDto |> Option.toObj),
                Dilution = (pc.Dilution |> Option.map dilutionLimitToDto |> Option.toObj),
                Products = (pc.Products |> List.map productToDto |> List.toArray),
                Substances = (pc.Substances |> List.map substanceToDto |> List.toArray)
            )


        /// Maps a medication to its Dto. This never fails.
        let toDto (med: Medication) =
            Dto(
                Id = (med.Id |> DtoResult.blankToNull),
                Name = (med.Name |> DtoResult.blankToNull),
                Route = (med.Route |> DtoResult.blankToNull),
                OrderType = (med.OrderType |> Order.OrderType.toString),
                Quantity = (med.Quantity |> minMaxToDto),
                QuantityAdjust = (med.QuantityAdjust |> minMaxToDto),
                Quantities = (med.Quantities |> valueOptToDto),
                Adjust = (med.Adjust |> valueOptToDto),
                Frequencies = (med.Frequencies |> valueOptToDto),
                Time = (med.Time |> minMaxToDto),
                Dose = (med.Dose |> Option.map doseLimitToDto |> Option.toObj),
                DoseCount = (med.DoseCount |> minMaxToDto),
                Div = (med.Div |> numberOptToText),
                Components = (med.Components |> List.map componentToDto |> List.toArray)
            )


        let parseUnit path s =
            match s |> tryParseUnit with
            | Some u -> Ok u
            | None -> Error [ DtoError.UnknownUnit(path, s) ]


        let unitOptFromText path s =
            if isNull s then
                Ok None
            else
                s |> parseUnit path |> Result.map Some


        let numberFromText path s =
            match s |> BigRational.tryParseExact with
            | Some br -> Ok br
            | None -> Error [ DtoError.NotANumber(path, s) ]


        let numberOptFromText path s =
            if isNull s then
                Ok None
            else
                s |> numberFromText path |> Result.map Some


        let valueFromDto path (dto: ValueDto) =
            validation {
                let! u = dto.Unit |> DtoResult.orBlank |> parseUnit $"%s{path}.Unit"
                and! vs = dto.Value |> Nested.items $"%s{path}.Value" numberFromText
                return vs |> List.toArray |> ValueUnit.create u
            }


        let valueOptFromDto path (dto: ValueDto) =
            if isNull dto then
                Ok None
            // The empty value of a placeholder product is written without numbers and without a unit.
            else if
                dto.Value |> DtoResult.orEmpty |> Array.isEmpty
                && dto.Unit |> String.isNullOrWhiteSpace
            then
                Ok(Some ValueUnit.empty)
            else
                dto |> valueFromDto path |> Result.map Some


        let limitFromDto path (dto: LimitDto) =
            if isNull dto then
                Ok None
            else
                ValueDto(Value = dto.Value, Unit = dto.Unit)
                |> valueFromDto path
                |> Result.map (fun vu -> Some(if dto.Inclusive then Inclusive vu else Exclusive vu))


        let minMaxFromDto path (dto: MinMaxDto) =
            if isNull dto then
                Ok MinMax.empty
            else
                validation {
                    let! min = dto.Min |> limitFromDto $"%s{path}.Min"
                    and! max = dto.Max |> limitFromDto $"%s{path}.Max"
                    return
                        {
                            Min = min
                            Max = max
                        }
                }


        /// Reads the range of a dose limit field and checks its units with check. Returns a WrongUnit error for
        /// every distinct failure.
        let doseRangeFromDto check path dto =
            dto
            |> minMaxFromDto path
            |> Result.bind (fun mm ->
                let reasons =
                    [ mm.Min; mm.Max ]
                    |> List.choose id
                    |> List.choose (fun lim ->
                        match lim |> Limit.getValueUnit |> ValueUnit.getUnit |> check with
                        | Error reason -> Some reason
                        | Ok() -> None
                    )
                    |> List.distinct

                if reasons |> List.isEmpty then
                    Ok mm
                else
                    reasons |> List.map (fun r -> DtoError.WrongUnit(path, r)) |> Error
            )


        let doseLimitFromDto target path (dto: DoseLimitDto) =
            if isNull dto then
                Ok None
            else
                let field name = $"%s{path}.%s{name}"

                validation {
                    let! doseUnit = dto.DoseUnit |> unitOptFromText (field "DoseUnit")
                    and! adjustUnit = dto.AdjustUnit |> unitOptFromText (field "AdjustUnit")
                    and! qty =
                        dto.Quantity
                        |> doseRangeFromDto UnitValidation.validateQuantityUnit (field "Quantity")
                    and! qtyAdj =
                        dto.QuantityAdjust
                        |> doseRangeFromDto UnitValidation.validateQuantityAdjustUnit (field "QuantityAdjust")
                    and! perTime =
                        dto.PerTime
                        |> doseRangeFromDto UnitValidation.validatePerTimeUnit (field "PerTime")
                    and! perTimeAdj =
                        dto.PerTimeAdjust
                        |> doseRangeFromDto UnitValidation.validatePerTimeAdjustUnit (field "PerTimeAdjust")
                    and! rate = dto.Rate |> doseRangeFromDto UnitValidation.validateRateUnit (field "Rate")
                    and! rateAdj =
                        dto.RateAdjust
                        |> doseRangeFromDto UnitValidation.validateRateAdjustUnit (field "RateAdjust")

                    return
                        Some
                            {
                                DoseLimitTarget = target
                                AdjustUnit = adjustUnit
                                DoseUnit = doseUnit |> Option.defaultValue NoUnit
                                Quantity = qty
                                QuantityAdjust = qtyAdj
                                PerTime = perTime
                                PerTimeAdjust = perTimeAdj
                                Rate = rate
                                RateAdjust = rateAdj
                            }
                }


        let dilutionLimitFromDto target path (dto: DilutionLimitDto) =
            if isNull dto then
                Ok None
            else
                validation {
                    let! qty = dto.Quantity |> minMaxFromDto $"%s{path}.Quantity"
                    and! qtyAdj = dto.QuantityAdjust |> minMaxFromDto $"%s{path}.QuantityAdjust"
                    and! qts = dto.Quantities |> valueOptFromDto $"%s{path}.Quantities"
                    and! conc = dto.Concentration |> minMaxFromDto $"%s{path}.Concentration"

                    return
                        Some
                            {
                                DilutionLimitTarget = target
                                Quantity = qty
                                QuantityAdjust = qtyAdj
                                Quantities = qts
                                Concentration = conc
                                Products = [||]
                            }
                }


        let strengthFromDto path (dto: StrengthDto) =
            let strengthPath = $"%s{path}.Strength"

            Nested.required strengthPath dto.Strength (valueFromDto strengthPath)
            |> Result.map (fun vu ->
                {
                    Substance = dto.Substance |> DtoResult.orBlank
                    Strength = vu
                }
            )


        /// Reads the reconstitution of a product; a null Dto is a product that is not reconstituted.
        let reconstitutionFromDto path (dto: ReconstitutionDto) =
            if isNull dto then
                Ok None
            else
                validation {
                    let volPath = $"%s{path}.SolventVolume"
                    let! vol = Nested.required volPath dto.SolventVolume (valueFromDto volPath)
                    and! exp = dto.ExpansionVolume |> valueOptFromDto $"%s{path}.ExpansionVolume"

                    return
                        Some
                            {
                                Solvent = dto.Solvent |> DtoResult.orBlank
                                SolventVolume = vol
                                ExpansionVolume = exp
                            }
                }


        /// Reads the predilution of a product; a null Dto is a product that is not pre-diluted.
        let predilutionFromDto path (dto: PredilutionDto) =
            if isNull dto then
                Ok None
            else
                validation {
                    let medPath = $"%s{path}.MedVolume"
                    let dilPath = $"%s{path}.DiluentVolume"
                    let! med = Nested.required medPath dto.MedVolume (valueFromDto medPath)
                    and! dil = Nested.required dilPath dto.DiluentVolume (valueFromDto dilPath)

                    return
                        Some
                            {
                                MedVolume = med
                                DiluentVolume = dil
                                Diluent = dto.Diluent |> DtoResult.orBlank
                            }
                }


        let productFromDto path (dto: ProductDto) =
            validation {
                // A placeholder product, made when no product matches, has no id.
                let! qts = dto.FormQuantities |> valueOptFromDto $"%s{path}.FormQuantities"
                and! strengths = dto.Strengths |> Nested.items $"%s{path}.Strengths" strengthFromDto
                and! recon = dto.Reconstitution |> reconstitutionFromDto $"%s{path}.Reconstitution"
                and! pred = dto.Predilution |> predilutionFromDto $"%s{path}.Predilution"

                return
                    {
                        Id = dto.Id |> DtoResult.orBlank
                        FormQuantities = qts
                        Strengths = strengths
                        Reconstitution = recon
                        Predilution = pred
                    }
            }


        let substanceFromDto path (dto: SubstanceDto) =
            let name = dto.Name |> DtoResult.orBlank
            let target = SubstanceLimitTarget name

            validation {
                let! qts = dto.Quantities |> valueOptFromDto $"%s{path}.Quantities"
                and! concs = dto.Concentrations |> valueOptFromDto $"%s{path}.Concentrations"
                and! dose = dto.Dose |> doseLimitFromDto target $"%s{path}.Dose"
                and! dilutionLimit =
                    dto.Dilution
                    |> dilutionLimitFromDto (DilutionTarget.Substance name) $"%s{path}.Dilution"

                return
                    {
                        Name = name
                        Quantities = qts
                        Concentrations = concs
                        Dose = dose
                        Dilution = dilutionLimit
                    }
            }


        /// Checks that every product can be made of the substances. Returns a NotMadeOf error for every product
        /// that cannot.
        let madeOfSubstances path substances products =
            products
            |> List.mapi (fun i p ->
                if p |> ProductComponent.madeOf substances then
                    Ok p
                else
                    Error [ DtoError.NotMadeOf($"%s{path}.Products[%i{i}]", p.Id) ]
            )
            |> List.sequenceValidationA


        let componentFromDto path (dto: ComponentDto) =
            let name = dto.Name |> DtoResult.orBlank
            let target = ComponentLimitTarget name
            let substances = dto.Substances |> Nested.items $"%s{path}.Substances" substanceFromDto

            let products =
                dto.Products
                |> Nested.items $"%s{path}.Products" productFromDto
                // The products are checked only when the substances read without errors.
                |> Result.bind (fun ps ->
                    match substances with
                    | Ok sis -> ps |> madeOfSubstances path sis
                    | Error _ -> Ok ps
                )

            validation {
                let! qts = dto.Quantities |> valueOptFromDto $"%s{path}.Quantities"
                and! divisible = dto.Divisible |> numberOptFromText $"%s{path}.Divisible"
                and! dose = dto.Dose |> doseLimitFromDto target $"%s{path}.Dose"
                and! dilutionLimit =
                    dto.Dilution
                    |> dilutionLimitFromDto (DilutionTarget.Component name) $"%s{path}.Dilution"
                and! substances = substances
                and! products = products

                return
                    {
                        Name = name
                        Form = dto.Form |> DtoResult.orBlank
                        Quantities = qts
                        Divisible = divisible
                        Dose = dose
                        Dilution = dilutionLimit
                        Substances = substances
                        Products = products
                    }
            }


        let orderTypeFromDto path s =
            Order.OrderType.all
            |> Array.tryFind (Order.OrderType.toString >> (=) s)
            |> function
                | Some ot -> Ok ot
                | None -> Error [ DtoError.UnknownOrderType(path, s) ]


        /// Reads a medication from its Dto. Returns every error, each with the path of its field.
        let fromDto (dto: Dto) =
            validation {
                let! orderType = dto.OrderType |> DtoResult.orBlank |> orderTypeFromDto "OrderType"
                and! qty = dto.Quantity |> minMaxFromDto "Quantity"
                and! qtyAdj = dto.QuantityAdjust |> minMaxFromDto "QuantityAdjust"
                and! qts = dto.Quantities |> valueOptFromDto "Quantities"
                and! adjust = dto.Adjust |> valueOptFromDto "Adjust"
                and! freqs = dto.Frequencies |> valueOptFromDto "Frequencies"
                and! time = dto.Time |> minMaxFromDto "Time"
                and! dose = dto.Dose |> doseLimitFromDto OrderableLimitTarget "Dose"
                and! doseCount = dto.DoseCount |> minMaxFromDto "DoseCount"
                and! div = dto.Div |> numberOptFromText "Div"
                and! components = dto.Components |> Nested.items "Components" componentFromDto

                return
                    {
                        Id = dto.Id |> DtoResult.orBlank
                        Name = dto.Name |> DtoResult.orBlank
                        Components = components
                        Quantity = qty
                        QuantityAdjust = qtyAdj
                        Quantities = qts
                        Route = dto.Route |> DtoResult.orBlank
                        OrderType = orderType
                        Frequencies = freqs
                        Time = time
                        Dose = dose
                        Div = div
                        DoseCount = doseCount
                        Adjust = adjust
                    }
            }


    let productComponent = ProductComponent.cmp


    let substanceItem = SubstanceItem.item


    /// Creates a product component for every component limit, with its dose limit, products and substances.
    /// The values of a list in more than one unit group keep only the largest group, with a warning. A product
    /// that cannot be made of the substances of the component is left out.
    let createComponents logger (limits: ComponentLimit[]) =

        let filterByUnitGroup (context: string) (vus: ValueUnit[]) =
            if vus.Length <= 1 then
                vus
            else
                let grouped = vus |> Array.groupBy ValueUnit.getGroup

                if grouped.Length <= 1 then
                    vus
                else
                    let maxLen = grouped |> Array.map (snd >> Array.length) |> Array.max

                    let winners = grouped |> Array.filter (fun (_, xs) -> xs.Length = maxLen)

                    if winners.Length > 1 then
                        $"{context}: tie between {winners.Length} unit groups of equal size, picking first"
                        |> Events.OrderScenario
                        |> Informedica.GenOrder.Lib.Logging.logWarning logger

                    let _, kept = winners[0]
                    let filtered = vus.Length - kept.Length

                    $"{context}: filtered {filtered} value(s) with incompatible unit group"
                    |> Events.OrderScenario
                    |> Informedica.GenOrder.Lib.Logging.logWarning logger

                    kept

        limits
        |> Array.map (fun lim ->
            // The quantity 1 mL, used for the component and for the form quantities of its products.
            let oneMl = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter

            let qts =
                lim.Products
                |> Array.map _.FormQuantities
                |> filterByUnitGroup $"Component '{lim.Name}' FormQuantities"
                |> ValueUnit.collect

            // a liquid that needs no reconstitution is counted per mL, not per package
            let perMl =
                let isVol =
                    qts
                    |> Option.map (fun vu -> vu |> ValueUnit.eqsGroup oneMl)
                    |> Option.defaultValue false

                let hasReconst = lim.Products |> Array.forall _.RequiresReconstitution

                isVol && hasReconst |> not

            let quantities = if perMl then Some oneMl else qts

            // the dose limit of a substance decides whether its strength is molar
            let substanceLimit n =
                lim.SubstanceLimits
                |> Array.tryFind (fun l ->
                    match l.DoseLimitTarget with
                    | SubstanceLimitTarget s -> s |> String.equalsCapInsens n
                    | _ -> false
                )

            // the strength of a substance: molar when its dose limit doses in moles
            let strengthOf n s =
                match substanceLimit n with
                | Some dl when dl.DoseUnit |> ValueUnit.Group.eqsGroup Units.Molar.mole -> s.MolarConcentration
                | _ -> s.Concentration

            let shape =
                lim.Products
                |> tryHead _.Form
                |> fun s ->
                    if s |> String.isNullOrWhiteSpace then
                        "oplosvloeistof"
                    else
                        s

            {
                Name =
                    if lim.Name |> String.isNullOrWhiteSpace then
                        "oplosvloeistof"
                    else
                        lim.Name
                Form = shape
                Quantities = quantities
                Divisible = lim.Products |> Array.choose _.Divisible |> Array.tryHead
                Dilution = None
                Dose = lim.Limit
                Substances =
                    lim.Products
                    |> Array.collect (fun p -> p.Substances |> Array.map (fun s -> (s, p)))
                    |> Array.groupBy (fst >> _.Name)
                    |> Array.map (fun (n, xs) ->
                        let dl = substanceLimit n

                        {
                            Name = n
                            Quantities =
                                let prods = lim.Products |> Array.filter _.RequiresReconstitution

                                if prods |> Array.isEmpty then
                                    None
                                else
                                    xs
                                    |> Array.choose (fun (s, p) ->
                                        match s.Concentration, p.FormQuantities with
                                        | Some c, q -> c * q |> Some
                                        | _ -> None
                                    )
                                    |> filterByUnitGroup $"Component '{lim.Name}' Substance '{n}' Quantities"
                                    |> ValueUnit.collect
                            Concentrations =
                                xs
                                |> Array.choose (fst >> strengthOf n)
                                |> Array.distinct
                                |> filterByUnitGroup $"Component '{lim.Name}' Substance '{n}' Concentrations"
                                |> ValueUnit.collect
                            Dose = dl
                            Dilution = None
                        }
                    )
                    |> Array.toList
                Products =
                    lim.Products
                    |> Array.map (fun p ->
                        {
                            Id = p.GPK
                            FormQuantities = if perMl then Some oneMl else Some p.FormQuantities
                            Reconstitution = p |> reconstitutionOf
                            Predilution = p |> predilutionOf
                            Strengths =
                                p.Substances
                                |> Array.choose (fun sub ->
                                    sub
                                    |> strengthOf sub.Name
                                    |> Option.map (fun vu ->
                                        {
                                            Substance = sub.Name
                                            Strength = vu
                                        }
                                    )
                                )
                                |> Array.toList
                        }
                    )
                    |> Array.toList
            }
            // A product whose strength the unit group filter left out of its substance can never be made.
            |> fun pc -> { pc with Products = pc.Products |> List.filter (ProductComponent.madeOf pc.Substances) }
        )
        |> Array.toList


    /// Sets on each substance item the dilution limit whose target is that substance.
    let setDilutionLimit (dls: DilutionLimit[]) (items: SubstanceItem list) =
        items
        |> List.map (fun item ->
            match
                dls
                |> Array.tryFind (fun dilutionLimit ->
                    match dilutionLimit.DilutionLimitTarget with
                    | DilutionTarget.Substance s -> s |> String.equalsCapInsens item.Name
                    | DilutionTarget.Component _ -> false
                )
            with
            | None -> item
            | Some dilutionLimit -> { item with Dilution = Some dilutionLimit }
        )


    /// Applies a solution rule, when there is one, to a medication. The medication gets the drip rate as a dose
    /// rate in mL, the volumes, the Div and the dose count of the rule, and a component for the first diluent.
    /// Each substance and component gets its dilution limit.
    let addSolutionRule logger solRule med =
        match solRule with
        | None -> med
        | Some solRule ->
            let sl = solRule.SolutionLimit

            { med with
                Dose =
                    { DoseLimit.limit with
                        Rate = sl.DripRate
                        DoseUnit = Units.Volume.milliLiter
                    }
                    |> Some
                Quantity = sl.Volume
                QuantityAdjust = sl.VolumeAdjust
                Quantities = if sl.Volumes.IsNone then med.Quantities else sl.Volumes
                Div = sl.Div
                DoseCount = solRule |> SolutionRule.doseCountRange
                Components =
                    let ps =
                        med.Components
                        |> List.map (fun pc ->
                            { pc with
                                Form = pc.Form
                                Substances = pc.Substances |> setDilutionLimit solRule.DilutionLimits
                            }
                        )

                    solRule.Diluents
                    |> Array.tryHead
                    |> function
                        | Some p ->
                            [|
                                {
                                    Name = p.Generic
                                    ProductIds = [| p.GPK |> Gpk |]
                                    Limit = None
                                    Products = [| p |]
                                    SubstanceLimits = [||]
                                }
                            |]
                            |> createComponents logger
                            |> List.append ps
                        | None ->
                            "No diluents available"
                            |> Events.OrderScenario
                            |> Informedica.GenOrder.Lib.Logging.logWarning logger

                            ps
                    |> List.map (fun pc -> { pc with Dilution = solRule |> SolutionRule.componentLimit pc.Name })
            }


    /// Creates a medication from the patient data, the dose limit, a dose rule and an optional solution rule.
    /// The medication adjusts by the adjust unit of the dose rule, else that of the solution rule, and not at
    /// all when neither rule has one. Without a solution rule the dose count is 1.
    let create logger (patientData: PatientData) dose (dr: DoseRule) (solRule: SolutionRule option) =
        { template with
            Id = Guid.NewGuid().ToString()
            Name = dr.Generic |> Generic.toString
            Components = dr.ComponentLimits |> createComponents logger
            Quantities = None
            Frequencies = dr.Frequencies
            Time = dr.AdministrationTime
            Route = dr.Route
            DoseCount =
                if solRule.IsSome then
                    MinMax.empty // addSolutionRule sets the dose count
                else
                    // No solution rule, set it to 1
                    let u = Units.Count.times |> Some
                    Utils.MinMax.fromTuple Inclusive Inclusive u (Some 1N, Some 1N)

            OrderType =
                match dr.DoseType with
                | DoseType.Continuous _ -> ContinuousOrder
                | DoseType.OnceTimed _ -> OnceTimedOrder
                | DoseType.Once _ -> OnceOrder
                | DoseType.Discontinuous _ -> DiscontinuousOrder
                | DoseType.Timed _ -> TimedOrder
                | DoseType.NoDoseType -> AnyOrder
            Dose = dose
            Adjust =
                dr.AdjustUnit
                |> Option.orElse (solRule |> Option.bind _.AdjustUnit)
                |> PatientData.adjustValue patientData
        }
        |> addSolutionRule logger solRule


    /// Creates a medication for every solution rule of the prescription rule, or one medication when it has no
    /// solution rules, and logs each medication.
    let fromRule logger (pr: PrescriptionRule) =
        let create = create logger pr.PatientData pr.DoseRule.FormLimit pr.DoseRule

        let meds =
            if pr.SolutionRules |> Array.isEmpty then
                [| create None |]
            else
                pr.SolutionRules |> Array.map Some |> Array.map create

        meds
        |> Array.iter (Events.MedicationCreated >> Informedica.GenOrder.Lib.Logging.logInfo logger)

        meds


    /// Returns the concentrations of a substance that its dilution concentration limit allows, with the bounds
    /// that withItemDilution sets. A substance without concentrations or without a concentration limit keeps
    /// its concentrations. So does a substance with concentrations in another unit group than the limit, such
    /// as a molar concentration against a mass limit, because the bounds are compared on base values.
    let concentrationsWithinDilutionLimit (si: SubstanceItem) =
        match si.Concentrations, si.Dilution with
        | Some vu, Some dilutionLimit when dilutionLimit.Concentration <> MinMax.empty ->
            let comparable =
                [ dilutionLimit.Concentration.Min; dilutionLimit.Concentration.Max ]
                |> List.choose id
                |> List.forall (Limit.getValueUnit >> ValueUnit.eqsGroup vu)

            if comparable then
                let cs =
                    OrderVariable.Constraints.create None None None None
                    |> OrderVariable.Constraints.setMinMax false dilutionLimit.Concentration

                vu
                |> ValueUnit.filter (Informedica.GenSolver.Lib.Variable.ValueRange.isBetweenMinMax cs.Min cs.Max)
                |> Some
            else
                si.Concentrations
        | _ -> si.Concentrations


    /// Returns the substances of a medication given undiluted whose dilution limit allows none of the product
    /// concentrations. Only a medication with one component is given undiluted; with more components the
    /// solver calculates the orderable concentration.
    let undilutedOutsideDilutionLimit (med: Medication) =
        match med.Components with
        | [ pc ] ->
            pc.Substances
            |> List.filter (fun si ->
                si.Concentrations |> Option.exists (ValueUnit.isEmpty >> not)
                && si |> concentrationsWithinDilutionLimit |> Option.exists ValueUnit.isEmpty
            )
        | _ -> []


    /// Whether there are medications and each one is given undiluted while its concentration
    /// limit allows none of its product concentrations.
    let allLackNeededDiluent (meds: Medication[]) =
        meds |> Array.isEmpty |> not
        && meds |> Array.forall (undilutedOutsideDilutionLimit >> List.isEmpty >> not)


    /// Builds an order from a medication: first the structure, then one pass for each kind of constraint, each pass
    /// changing only its own part.
    module OrderBuilder =


        /// Creates the empty schedule for the order type of the medication. Raises a NotSupportedException for
        /// AnyOrder and ProcessOrder, which have no schedule.
        let scheduleOf (med: Medication) =
            match med.OrderType with
            | OnceOrder -> Order.Schedule.once NoUnit NoUnit
            | OnceTimedOrder -> Order.Schedule.onceTimed NoUnit NoUnit
            | ContinuousOrder -> Order.Schedule.continuous NoUnit NoUnit
            | DiscontinuousOrder -> Order.Schedule.discontinuous NoUnit NoUnit
            | TimedOrder -> Order.Schedule.timed NoUnit NoUnit
            | AnyOrder
            | ProcessOrder ->
                $"a medication order cannot have the order type %A{med.OrderType}"
                |> NotSupportedException
                |> raise


        /// Creates an empty order for the medication with its schedule, id, name and route, without components.
        /// The caller gives the start in UTC.
        let newOrder (start: DateTime) (med: Medication) =
            med |> scheduleOf |> Order.createNew start med.Id med.Name <| med.Route


        /// Adds the components of the medication and their items to the order, with empty order variables and
        /// no constraints.
        let withComponents (med: Medication) (ord: Order) =
            let components =
                med.Components
                |> List.map (fun pc ->
                    let cmp = Order.Orderable.Component.createNew med.Id med.Name pc.Name pc.Form

                    { cmp with
                        Items =
                            pc.Substances
                            |> List.map (fun si -> Order.Orderable.Item.createNew med.Id med.Name pc.Name si.Name)
                        Products = pc.Products
                    }
                )

            { ord with Orderable = { ord.Orderable with Components = components } }


        /// Applies f to every substance item of the medication and the order item at the same position. Both
        /// lists come from the same medication, so List.zip raises an exception on a length mismatch, which
        /// stops the build rather than constrain the wrong item.
        let mapItems f (med: Medication) (ord: Order) =
            let components =
                List.zip med.Components ord.Orderable.Components
                |> List.map (fun (pc, cmp) ->
                    { cmp with Items = List.zip pc.Substances cmp.Items |> List.map (fun (si, itm) -> f pc si itm) }
                )

            { ord with Orderable = { ord.Orderable with Components = components } }


        /// Returns a single value in a unit, or None when the unit is NoUnit.
        let singleOrNone u br =
            if u = NoUnit then
                None
            else
                br |> ValueUnit.singleWithUnit u |> Some


        /// Sets the dilution limit on an item: the minimum and maximum of the orderable quantity, of the orderable
        /// quantity per adjust unit and of the orderable concentration.
        let withItemDilution (dilutionLimit: DilutionLimit) (itm: Types.Item) =
            { itm with
                OrderableQuantity =
                    itm.OrderableQuantity
                    |> OrderVariable.Quantity.apply (
                        OrderVariable.mapConstraints (OrderVariable.Constraints.setMinMax false dilutionLimit.Quantity)
                    )
                OrderableQuantityAdjust =
                    itm.OrderableQuantityAdjust
                    |> OrderVariable.QuantityAdjust.apply (
                        OrderVariable.mapConstraints (
                            OrderVariable.Constraints.setMinMax false dilutionLimit.QuantityAdjust
                        )
                    )
                OrderableConcentration =
                    itm.OrderableConcentration
                    |> OrderVariable.Concentration.apply (
                        OrderVariable.mapConstraints (
                            OrderVariable.Constraints.setMinMax false dilutionLimit.Concentration
                        )
                    )
            }


        /// Sets the dilution limit on a component: the values, minimum and maximum of the orderable quantity,
        /// the minimum and maximum of the orderable quantity per adjust unit, and the minimum and maximum of the
        /// orderable concentration. The only component of a medication gets no orderable concentration limit,
        /// because that component is the whole orderable.
        let withComponentDilutionLimit single (dilutionLimit: DilutionLimit) (cmp: Types.Component) =
            let con f = OrderVariable.mapConstraints f

            { cmp with
                OrderableQuantity =
                    cmp.OrderableQuantity
                    |> OrderVariable.Quantity.apply (
                        con (
                            OrderVariable.Constraints.setValues dilutionLimit.Quantities
                            >> OrderVariable.Constraints.setMinMax false dilutionLimit.Quantity
                        )
                    )
                OrderableQuantityAdjust =
                    cmp.OrderableQuantityAdjust
                    |> OrderVariable.QuantityAdjust.apply (
                        con (OrderVariable.Constraints.setMinMax false dilutionLimit.QuantityAdjust)
                    )
                OrderableConcentration =
                    if single then
                        cmp.OrderableConcentration
                    else
                        cmp.OrderableConcentration
                        |> OrderVariable.Concentration.apply (
                            con (OrderVariable.Constraints.setMinMax false dilutionLimit.Concentration)
                        )
            }


        /// Sets the component quantities and concentrations of the substance on an item, then its dilution limit.
        /// With one component the orderable is the component, so the orderable concentration gets only the
        /// concentrations that the dilution limit allows: nothing dilutes the product.
        let withItemQtyConc (med: Medication) (si: SubstanceItem) (itm: Types.Item) =
            let single = med.Components |> List.length = 1
            let setVals vu =
                OrderVariable.mapConstraints (OrderVariable.Constraints.setValues vu)

            { itm with
                ComponentConcentration =
                    itm.ComponentConcentration
                    |> OrderVariable.Concentration.apply (setVals si.Concentrations)
                ComponentQuantity = itm.ComponentQuantity |> OrderVariable.Quantity.apply (setVals si.Quantities)
                OrderableConcentration =
                    if single then
                        itm.OrderableConcentration
                        |> OrderVariable.Concentration.apply (setVals (si |> concentrationsWithinDilutionLimit))
                    else
                        itm.OrderableConcentration
            }
            |> fun itm ->
                match si.Dilution with
                | None -> itm
                | Some dilutionLimit -> itm |> withItemDilution dilutionLimit


        /// Sets the dose limit of the substance on the item dose: the rate for a continuous order, the quantity
        /// and the dose per time for a once or discontinuous order, and both for a once timed or timed order.
        let withItemDose (med: Medication) (si: SubstanceItem) (itm: Types.Item) =
            let con f = OrderVariable.mapConstraints f

            let rate (dl: DoseLimit) (dos: Dose) =
                { dos with
                    Rate =
                        dos.Rate
                        |> OrderVariable.Rate.apply (con (OrderVariable.Constraints.setMinMax false dl.Rate))
                    RateAdjust =
                        dos.RateAdjust
                        |> OrderVariable.RateAdjust.apply (con (OrderVariable.Constraints.setMinMax true dl.RateAdjust))
                }

            let quantity (dl: DoseLimit) (dos: Dose) =
                { dos with
                    Quantity =
                        dos.Quantity
                        |> OrderVariable.Quantity.apply (
                            con (fun cs ->
                                // a dose quantity without a limit still needs a unit, so that
                                // it can be added up with the others
                                if dl.Quantity |> MinMax.isEmpty then
                                    cs |> OrderVariable.Constraints.setMin false (0N |> singleOrNone dl.DoseUnit)
                                else
                                    cs |> OrderVariable.Constraints.setMinMax false dl.Quantity
                            )
                        )
                    QuantityAdjust =
                        dos.QuantityAdjust
                        |> OrderVariable.QuantityAdjust.apply (
                            con (OrderVariable.Constraints.setMinMax true dl.QuantityAdjust)
                        )
                    PerTime =
                        dos.PerTime
                        |> OrderVariable.PerTime.apply (con (OrderVariable.Constraints.setMinMax false dl.PerTime))
                    PerTimeAdjust =
                        dos.PerTimeAdjust
                        |> OrderVariable.PerTimeAdjust.apply (
                            con (OrderVariable.Constraints.setMinMax true dl.PerTimeAdjust)
                        )
                }

            let apply =
                match med.OrderType with
                | AnyOrder
                | ProcessOrder -> fun _ dos -> dos
                | ContinuousOrder -> rate
                | OnceOrder
                | DiscontinuousOrder -> quantity
                | OnceTimedOrder
                | TimedOrder -> fun dl dos -> dos |> rate dl |> quantity dl

            match si.Dose with
            | None -> itm
            | Some dl -> { itm with Dose = itm.Dose |> apply dl }


        /// Every constraint an item carries.
        let withItemConstraints (med: Medication) (ord: Order) =
            ord
            |> mapItems (fun _ si itm -> itm |> withItemQtyConc med si |> withItemDose med si) med


        /// Returns the unit of the orderable, which is the unit of the quantities of the first component.
        let orderableUnit (med: Medication) =
            med.Components
            |> List.tryHead
            |> Option.bind (fun pc -> pc.Quantities |> Option.map ValueUnit.getUnit)


        /// The smallest step a product can be divided into. With a Div on the medication the step
        /// is 1 divided by the Div, in the unit of the orderable. Without a Div the step is the
        /// coarsest of 1 divided by the Divisible of each component in the unit group of the
        /// orderable, compared in base units. A Div or Divisible of zero or less gives no step.
        /// Without a step, the orderable dose quantity and the component orderable quantity take
        /// any value within their limits, and the order has no preparation and says so.
        let divisibility (med: Medication) =
            let stepOf br = if br > 0N then Some(1N / br) else None

            match med |> orderableUnit, med.Div with
            | Some ou, Some br -> br |> stepOf |> Option.bind (singleOrNone ou)
            | Some ou, None ->
                med.Components
                |> List.choose (fun pc ->
                    let pu =
                        pc.Quantities
                        |> Option.map ValueUnit.getUnit
                        |> Option.filter (ValueUnit.Group.eqsGroup ou)

                    match pu, pc.Divisible |> Option.bind stepOf with
                    | Some u, Some step -> step |> singleOrNone u
                    | _ -> None
                )
                |> function
                    | [] -> None
                    | incrs -> incrs |> List.maxBy ValueUnit.toBaseValue |> Some
            | None, _ -> None


        /// The step for a component. A component in another unit group than the step gets no
        /// step. An order of such a medication is refused before it is built, because the
        /// components add up to the orderable.
        let componentDivisibility (pc: ProductComponent) (med: Medication) =
            med
            |> divisibility
            |> Option.filter (fun step -> pc.Quantities |> Option.forall (ValueUnit.eqsGroup step))


        /// Applies f to every component of the medication and the order component at the same position.
        let mapComponents f (med: Medication) (ord: Order) =
            { ord with
                Orderable =
                    { ord.Orderable with
                        Components =
                            List.zip med.Components ord.Orderable.Components
                            |> List.map (fun (pc, cmp) -> f pc cmp)
                    }
            }


        /// Sets the component quantities, the step of the orderable quantity and an orderable concentration of
        /// at most 1 on a component; the only component gets exactly 1 and the step on its dose quantity. Then
        /// sets the dilution limit of the component.
        let withComponentQtyConc (med: Medication) (pc: ProductComponent) (cmp: Types.Component) =
            let single = med.Components |> List.length = 1
            let incr = med |> componentDivisibility pc
            let all = Units.Count.times |> ValueUnit.singleWithValue 1N |> Some
            let con f = OrderVariable.mapConstraints f

            { cmp with
                OrderableConcentration =
                    cmp.OrderableConcentration
                    |> OrderVariable.Concentration.apply (
                        con (fun cs ->
                            cs
                            |> OrderVariable.Constraints.setMax single all
                            |> fun cs ->
                                if single then
                                    cs |> OrderVariable.Constraints.setValues all
                                else
                                    cs
                        )
                    )
                ComponentQuantity =
                    cmp.ComponentQuantity
                    |> OrderVariable.Quantity.apply (con (OrderVariable.Constraints.setValues pc.Quantities))
                OrderableQuantity =
                    cmp.OrderableQuantity
                    |> OrderVariable.Quantity.apply (con (OrderVariable.Constraints.setIncr incr))
                Dose =
                    if single then
                        { cmp.Dose with
                            Quantity =
                                cmp.Dose.Quantity
                                |> OrderVariable.Quantity.apply (con (OrderVariable.Constraints.setIncr incr))
                        }
                    else
                        cmp.Dose
            }
            |> fun cmp ->
                match pc.Dilution with
                | None -> cmp
                | Some dilutionLimit -> cmp |> withComponentDilutionLimit single dilutionLimit


        /// Sets the dose limit of the component on its dose, by order type as withItemDose does. A dose quantity
        /// without a limit still gets a unit, so that it can be added up with the others.
        let withComponentDose (med: Medication) (pc: ProductComponent) (cmp: Types.Component) =
            let con f = OrderVariable.mapConstraints f

            let zero =
                pc.Quantities
                |> Option.map ValueUnit.getUnit
                |> Option.bind (fun u -> 0N |> singleOrNone u)

            let ifGiven (mm: MinMax) f cs = if mm |> MinMax.isEmpty then cs else cs |> f

            let rate (dl: DoseLimit) (dos: Dose) =
                { dos with
                    Rate =
                        dos.Rate
                        |> OrderVariable.Rate.apply (
                            con (ifGiven dl.Rate (OrderVariable.Constraints.setMinMax false dl.Rate))
                        )
                    RateAdjust =
                        dos.RateAdjust
                        |> OrderVariable.RateAdjust.apply (
                            con (ifGiven dl.RateAdjust (OrderVariable.Constraints.setMinMax true dl.RateAdjust))
                        )
                }

            let quantity (dl: DoseLimit) (dos: Dose) =
                { dos with
                    Quantity =
                        dos.Quantity
                        |> OrderVariable.Quantity.apply (
                            con (fun cs ->
                                if dl.Quantity |> MinMax.isEmpty then
                                    cs |> OrderVariable.Constraints.setMin false zero
                                else
                                    cs |> OrderVariable.Constraints.setMinMax false dl.Quantity
                            )
                        )
                    QuantityAdjust =
                        dos.QuantityAdjust
                        |> OrderVariable.QuantityAdjust.apply (
                            con (ifGiven dl.QuantityAdjust (OrderVariable.Constraints.setMinMax true dl.QuantityAdjust))
                        )
                    PerTime =
                        dos.PerTime
                        |> OrderVariable.PerTime.apply (
                            con (ifGiven dl.PerTime (OrderVariable.Constraints.setMinMax false dl.PerTime))
                        )
                    PerTimeAdjust =
                        dos.PerTimeAdjust
                        |> OrderVariable.PerTimeAdjust.apply (
                            con (ifGiven dl.PerTimeAdjust (OrderVariable.Constraints.setMinMax true dl.PerTimeAdjust))
                        )
                }

            let apply =
                match med.OrderType with
                | AnyOrder
                | ProcessOrder -> fun _ dos -> dos
                | ContinuousOrder -> rate
                | OnceOrder
                | DiscontinuousOrder -> quantity
                | OnceTimedOrder
                | TimedOrder -> fun dl dos -> dos |> rate dl |> quantity dl

            match pc.Dose with
            | None -> cmp
            | Some dl -> { cmp with Dose = cmp.Dose |> apply dl }


        /// Every constraint a component carries.
        let withComponentConstraints (med: Medication) (ord: Order) =
            ord
            |> mapComponents (fun pc cmp -> cmp |> withComponentQtyConc med pc |> withComponentDose med pc) med


        /// Returns the values in a unit, or None when the unit is NoUnit.
        let valuesOrNone u brs =
            if u = NoUnit then
                None
            else
                brs |> ValueUnit.withUnit u |> Some


        /// The time unit a frequency is counted over: the denominator of its unit.
        let frequencyTimeUnit (med: Medication) =
            med.Frequencies
            |> Option.map (ValueUnit.getUnit >> ValueUnit.getUnits)
            |> function
                | Some [ _; tu ] -> Some tu
                | _ -> None


        /// Sets the dose count, the orderable quantity and the orderable quantity per adjust unit of the
        /// medication on the orderable. The orderable quantity gets the quantities of the medication when it has
        /// them, otherwise a minimum above zero, and then the quantity range of the medication. The orderable
        /// quantity per adjust unit gets the range per adjust unit of the medication.
        let withOrderableQuantity (med: Medication) (ord: Order) =
            let zero = med |> orderableUnit |> Option.bind (fun u -> 0N |> singleOrNone u)
            let con f = OrderVariable.mapConstraints f

            { ord with
                Orderable =
                    { ord.Orderable with
                        DoseCount =
                            ord.Orderable.DoseCount
                            |> OrderVariable.Count.apply (con (OrderVariable.Constraints.setMinMax false med.DoseCount))
                        OrderableQuantity =
                            ord.Orderable.OrderableQuantity
                            |> OrderVariable.Quantity.apply (
                                con (fun cs ->
                                    (match med.Quantities with
                                     | None -> cs |> OrderVariable.Constraints.setMin false zero
                                     | Some _ -> cs |> OrderVariable.Constraints.setValues med.Quantities)
                                    |> OrderVariable.Constraints.setMinMax false med.Quantity
                                )
                            )
                        OrderableQuantityAdjust =
                            ord.Orderable.OrderableQuantityAdjust
                            |> OrderVariable.QuantityAdjust.apply (
                                con (OrderVariable.Constraints.setMinMax false med.QuantityAdjust)
                            )
                    }
            }


        /// Sets the dose limit of the medication on the orderable dose, by order type. A medication with one
        /// component and no dose limit of its own uses the dose limit of that component. A dose quantity and a
        /// dose per time without a limit still get a unit, so that they can take part in the sums.
        let withOrderableDose (med: Medication) (ord: Order) =
            let ou = med |> orderableUnit
            let rateUnit = ou |> Option.map (ValueUnit.per Units.Time.hour)
            let freqTimeUnit = med |> frequencyTimeUnit
            let incr = med |> divisibility
            let con f = OrderVariable.mapConstraints f

            let rate (dl: DoseLimit option) (dos: Dose) =
                { dos with
                    Rate =
                        dos.Rate
                        |> OrderVariable.Rate.apply (
                            con (fun cs ->
                                // The infusion rate has a step of 1/10 of the orderable unit per hour.
                                cs
                                |> OrderVariable.Constraints.setIncr (
                                    rateUnit |> Option.bind (fun ru -> [| 1N / 10N |] |> valuesOrNone ru)
                                )
                                |> fun cs ->
                                    match dl with
                                    | None -> cs
                                    | Some dl -> cs |> OrderVariable.Constraints.setMinMax false dl.Rate
                            )
                        )
                    RateAdjust =
                        match dl with
                        | None -> dos.RateAdjust
                        | Some dl ->
                            dos.RateAdjust
                            |> OrderVariable.RateAdjust.apply (
                                con (OrderVariable.Constraints.setMinMax true dl.RateAdjust)
                            )
                }

            let quantity isOnce (dl: DoseLimit option) (dos: Dose) =
                let zeroQty = ou |> Option.bind (fun u -> 0N |> singleOrNone u)

                let zeroPerTime =
                    match ou, freqTimeUnit with
                    | Some u, Some tu -> 0N |> singleOrNone (u |> ValueUnit.per tu)
                    | _ -> None

                { dos with
                    Quantity =
                        dos.Quantity
                        |> OrderVariable.Quantity.apply (
                            con (fun cs ->
                                cs
                                |> OrderVariable.Constraints.setIncr incr
                                |> fun cs ->
                                    match dl with
                                    | None -> cs |> OrderVariable.Constraints.setMin false zeroQty
                                    | Some dl ->
                                        cs
                                        |> OrderVariable.Constraints.setMinMax false dl.Quantity
                                        |> fun cs ->
                                            if dl.Quantity |> MinMax.isEmpty then
                                                cs |> OrderVariable.Constraints.setMin false zeroQty
                                            else
                                                cs
                            )
                        )
                    QuantityAdjust =
                        match dl with
                        | None -> dos.QuantityAdjust
                        | Some dl ->
                            dos.QuantityAdjust
                            |> OrderVariable.QuantityAdjust.apply (
                                con (OrderVariable.Constraints.setMinMax true dl.QuantityAdjust)
                            )
                    PerTime =
                        match dl, isOnce with
                        | None, _ ->
                            dos.PerTime
                            |> OrderVariable.PerTime.apply (con (OrderVariable.Constraints.setMin false zeroPerTime))
                        | Some _, true -> dos.PerTime
                        | Some dl, false ->
                            dos.PerTime
                            |> OrderVariable.PerTime.apply (
                                con (fun cs ->
                                    cs
                                    |> OrderVariable.Constraints.setMinMax false dl.PerTime
                                    |> fun cs ->
                                        if dl.PerTime |> MinMax.isEmpty then
                                            cs |> OrderVariable.Constraints.setMin false zeroPerTime
                                        else
                                            cs
                                )
                            )
                    PerTimeAdjust =
                        match dl, isOnce with
                        | Some dl, false ->
                            dos.PerTimeAdjust
                            |> OrderVariable.PerTimeAdjust.apply (
                                con (OrderVariable.Constraints.setMinMax true dl.PerTimeAdjust)
                            )
                        | _ -> dos.PerTimeAdjust
                }

            // A timed order is a solution: a dose quantity or orderable quantity without values gets the
            // coarsest step the products allow.
            let timed (orb: Orderable) =
                let stepUnlessValued cs =
                    if cs.Values |> Option.isSome then
                        cs
                    else
                        cs |> OrderVariable.Constraints.setIncr incr

                { orb with
                    Dose =
                        { orb.Dose with
                            Quantity = orb.Dose.Quantity |> OrderVariable.Quantity.apply (con stepUnlessValued)
                        }
                    OrderableQuantity = orb.OrderableQuantity |> OrderVariable.Quantity.apply (con stepUnlessValued)
                }

            // with one component and no dose of its own, the orderable doses as that component
            let dose =
                match med.Dose, med.Components with
                | None, [ single ] -> single.Dose
                | _ -> med.Dose

            let withDose f (orb: Orderable) = { orb with Dose = orb.Dose |> f }

            let orderable =
                { ord.Orderable with
                    OrderableQuantity =
                        ord.Orderable.OrderableQuantity
                        |> OrderVariable.Quantity.apply (con (OrderVariable.Constraints.setIncr incr))
                }
                |> fun orb ->
                    match med.OrderType with
                    | AnyOrder
                    | ProcessOrder -> orb
                    | ContinuousOrder -> orb |> withDose (rate dose)
                    | OnceOrder -> orb |> withDose (quantity true dose)
                    | OnceTimedOrder -> orb |> withDose (rate dose) |> withDose (quantity true dose)
                    | DiscontinuousOrder -> orb |> withDose (quantity false dose)
                    | TimedOrder -> orb |> timed |> withDose (rate dose) |> withDose (quantity false dose)

            { ord with Orderable = orderable }


        /// Every constraint the orderable carries.
        let withOrderableConstraints (med: Medication) (ord: Order) =
            ord |> withOrderableQuantity med |> withOrderableDose med


        /// Sets the frequencies and the administration time of the medication on the schedule. A once order has
        /// neither, and a continuous order has no frequency.
        let withPrescription (med: Medication) (ord: Order) =
            let con f = OrderVariable.mapConstraints f

            let onFrequency (frq: Frequency) =
                frq
                |> OrderVariable.Frequency.apply (
                    con (fun cs ->
                        cs
                        |> OrderVariable.Constraints.setValues med.Frequencies
                        |> fun cs ->
                            match med.Frequencies with
                            | None -> cs
                            // a frequency is a whole number of times
                            | Some fu ->
                                cs
                                |> OrderVariable.Constraints.setIncr (1N |> singleOrNone (fu |> ValueUnit.getUnit))
                    )
                )

            let onTime (tme: Time) =
                tme
                |> OrderVariable.Time.apply (
                    con (fun cs ->
                        cs
                        // Without a minimum time in the medication, the minimum of the empty order variable stays.
                        |> fun cs ->
                            match med.Time.Min with
                            | None -> cs
                            | Some _ ->
                                cs
                                |> OrderVariable.Constraints.setMin
                                    true
                                    (med.Time.Min |> Option.map Limit.getValueUnit)
                        |> OrderVariable.Constraints.setMax
                            med.Time.Max.IsSome
                            (med.Time.Max |> Option.map Limit.getValueUnit)
                    )
                )

            { ord with
                Schedule =
                    match ord.Schedule with
                    | Once -> Once
                    | OnceTimed tme -> tme |> onTime |> OnceTimed
                    | Continuous tme -> tme |> onTime |> Continuous
                    | Discontinuous frq -> frq |> onFrequency |> Discontinuous
                    | Timed(frq, tme) -> (frq |> onFrequency, tme |> onTime) |> Timed
            }


        /// Sets the adjust value of the medication, the weight or body surface area of the patient, on the order.
        /// A weight is bounded between 0.2 and 150 in its unit, so that a typing error cannot pass for a dose.
        let withAdjustment (med: Medication) (ord: Order) =
            let bounds cs =
                match med.Adjust with
                | None -> cs
                | Some vu ->
                    let u = vu |> ValueUnit.getUnit

                    if u |> ValueUnit.Group.eqsGroup Units.Weight.kiloGram then
                        cs
                        |> OrderVariable.Constraints.setMin false (200N / 1000N |> singleOrNone u)
                        |> OrderVariable.Constraints.setMax false (150N |> singleOrNone u)
                    else
                        cs

            { ord with
                Adjust =
                    ord.Adjust
                    |> OrderVariable.Quantity.apply (
                        OrderVariable.mapConstraints (bounds >> OrderVariable.Constraints.setValues med.Adjust)
                    )
            }


        /// Sets the order count: exactly 1 for a once or once timed order, otherwise a whole number of at least 1.
        /// No rule sets the order count.
        let withOrderCount (med: Medication) (ord: Order) =
            let one = ValueUnit.oneCount |> Some

            let constrain =
                match med.OrderType with
                | OnceOrder
                | OnceTimedOrder -> OrderVariable.Constraints.setValues one
                | _ ->
                    OrderVariable.Constraints.setMin true one
                    >> OrderVariable.Constraints.setIncr one

            { ord with
                Order.Orderable.OrderCount =
                    ord.Orderable.OrderCount
                    |> OrderVariable.Count.apply (OrderVariable.mapConstraints constrain)
            }


        /// Sets the dose count to 1 when the rules give it no constraints, as for a solution rule without a
        /// minimum and a maximum dose fraction. A count is created above 0, which is not a constraint.
        let withDoseCount (ord: Order) =
            if
                ord.Orderable.DoseCount
                |> OrderVariable.Count.toOrdVar
                |> OrderVariable.hasConstraints
            then
                ord
            else
                { ord with
                    Order.Orderable.DoseCount =
                        ord.Orderable.DoseCount
                        |> OrderVariable.Count.apply (
                            OrderVariable.mapConstraints (
                                OrderVariable.Constraints.setValues (ValueUnit.oneCount |> Some)
                            )
                        )
                }


        /// Builds an Order from a Medication: the shape, and then every constraint. The caller gives the start
        /// in UTC.
        let build (start: DateTime) (med: Medication) =
            med
            |> newOrder start
            |> withComponents med
            |> withItemConstraints med
            |> withComponentConstraints med
            |> withOrderableConstraints med
            |> withPrescription med
            |> withAdjustment med
            |> withOrderCount med
            |> withDoseCount


    /// The name and unit of each component with a quantity, when those components are in more than
    /// one unit group, otherwise an empty list.
    let componentsInUnitGroups (med: Medication) =
        let cs =
            med.Components
            |> List.choose (fun pc -> pc.Quantities |> Option.map (fun q -> pc.Name, q |> ValueUnit.getUnit))

        match cs |> List.distinctBy (snd >> ValueUnit.Group.unitToGroup) with
        | []
        | [ _ ] -> []
        | _ -> cs


    /// Builds an Order from a Medication, or returns OrderCouldNotBeCreated with the reason. The caller gives the
    /// start in UTC. A medication given undiluted at a concentration that its dilution limit does not allow is
    /// refused, because no diluent can bring it within the limit. A medication with components in different
    /// unit groups is refused, because the components add up to the orderable.
    let toOrder (start: DateTime) (med: Medication) : Result<Order, Exceptions.Message> =
        let refuse msg =
            msg |> InvalidOperationException :> exn
            |> Exceptions.OrderCouldNotBeCreated
            |> Error

        match med |> undilutedOutsideDilutionLimit, med |> componentsInUnitGroups with
        | [], [] ->
            try
                med |> OrderBuilder.build start |> Ok
            with exn ->
                exn |> Exceptions.OrderCouldNotBeCreated |> Error
        | [], cs ->
            let names =
                cs
                |> List.map (fun (name, u) -> $"%s{name} in %s{u |> Units.toStringEngShortWithoutGroup}")
                |> String.concat ", "

            $"%s{med.Name} cannot be ordered: the components add up to the orderable, so they need one unit "
            + $"group, and %s{names} are in different unit groups"
            |> refuse
        | sis, _ ->
            let names = sis |> List.map _.Name |> String.concat ", "

            $"%s{med.Name} is given undiluted, and its dilution limit allows no concentration of %s{names} "
            + "its product has"
            |> refuse


    /// Converts a Medication to an Order Dto. Raises the exception with the reason when the medication cannot
    /// be ordered; toOrder returns the same failure as a value.
    let toOrderDto (start: DateTime) (med: Medication) =
        match med |> toOrder start with
        | Ok ord -> ord |> Order.Dto.toDto
        | Error(Exceptions.OrderCouldNotBeCreated exn) -> exn |> raise
        | Error msg -> msg |> Exceptions.OrderException |> raise
