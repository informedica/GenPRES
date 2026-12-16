namespace Informedica.GenOrder.Lib


/// Calculates the totals of the orders per time and per kg per time, each with its state against the norm for the
/// patient. A valid norm that the prescriber sets for a total replaces the norm per kg per time of the Totals sheet.
/// Every total is None without a weight, or when the gestational age is required and not given.
module Totals =

    open Informedica.Utils.Lib.BCL
    open Informedica.GenUnits.Lib
    open Informedica.GenSolver.Lib
    open Informedica.GenOrder.Lib
    open Informedica.GenSolver.Lib.Variable.Operators

    module CoreAgeValue = Informedica.GenCore.Lib.Patients.AgeValue
    module CoreAgeWeeksDays = Informedica.GenCore.Lib.Patients.AgeWeeksDays
    module CoreGestationalAgeNeed = Informedica.GenCore.Lib.Patients.GestationalAgeNeed
    module MinMax = Informedica.GenForm.Lib.Utils.MinMax
    module Mapping = Informedica.GenForm.Lib.Mapping
    module TotalItem = Informedica.GenForm.Lib.Types.TotalItem
    module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange

    type CoreNeed = Informedica.GenCore.Lib.Patients.GestationalAgeNeed
    type Limit = Informedica.GenCore.Lib.Ranges.Limit
    type TotalsData = Informedica.GenForm.Lib.Types.Data.TotalsData
    type FormRoute = Informedica.GenForm.Lib.Types.FormRoute


    /// Totals with every value None, for a plan or a context before an evaluation calculates the totals.
    let empty: Totals =
        {
            Volume = None
            Energy = None
            Protein = None
            Carbohydrate = None
            Fat = None
            Sodium = None
            Potassium = None
            Chloride = None
            Calcium = None
            Phosphate = None
            Magnesium = None
            Iron = None
            VitaminD = None
            Ethanol = None
            Propyleenglycol = None
            BenzylAlcohol = None
            BoricAcid = None
        }


    /// The norm of a total without a norm: no name and no bounds.
    let noNorm =
        {
            Name = ""
            Min = None
            Max = None
        }


    /// Whether a norm is valid: no bound is negative and the minimum does not exceed the maximum. A norm with
    /// only a minimum, only a maximum or no bound is valid.
    let isValidNorm norm =
        let notNegative = Option.forall (fun bound -> bound >= 0N)

        norm.Min |> notNegative
        && norm.Max |> notNegative
        && match norm.Min, norm.Max with
           | Some min, Some max -> min <= max
           | _ -> true


    /// Returns the Totals row with its standard norm per kg per time replaced by the valid norm with the name of
    /// the row, ignoring case. A row without such a norm keeps its standard norm.
    let withNorm norms (row: TotalsData) =
        match
            norms
            |> Array.filter isValidNorm
            |> Array.tryFind (fun norm -> norm.Name |> String.equalsCapInsens row.Name)
        with
        | Some norm ->
            { row with
                MinPerTimeAdj = norm.Min
                MaxPerTimeAdj = norm.Max
            }
        | None -> row


    let isVolume (var: Variable) =
        var
        |> Variable.getUnit
        |> Option.map (fun u -> u |> Units.hasGroup Units.Volume.liter)
        |> Option.defaultValue false


    let getDosePerTime u tu pres (dose: Dose) =
        match pres with
        | Timed _
        | Discontinuous _ ->
            dose.PerTime
            |> OrderVariable.PerTime.apply (OrderVariable.convertFirstUnit u)
            |> OrderVariable.PerTime.apply (OrderVariable.convertTimeUnit tu)
            |> OrderVariable.PerTime.toOrdVar
            |> OrderVariable.getVar
        | Continuous _ ->
            dose.Rate
            |> OrderVariable.Rate.apply (OrderVariable.convertFirstUnit u)
            |> OrderVariable.Rate.apply (OrderVariable.convertTimeUnit tu)
            |> OrderVariable.Rate.toOrdVar
            |> OrderVariable.getVar
        | Once
        | OnceTimed _ ->
            let var =
                dose.Quantity
                |> OrderVariable.Quantity.apply (OrderVariable.convertFirstUnit u)
                |> OrderVariable.Quantity.toOrdVar
                |> OrderVariable.getVar

            let unt = var |> Variable.getUnit |> Option.map (fun u -> u |> ValueUnit.per tu)

            unt
            |> Option.map (fun u -> var |> Variable.setUnit u)
            |> Option.defaultValue var


    /// Returns the volume of a dose in mL per time unit, or None when the dose has no volume.
    let getVolume tu pres (dose: Dose) =
        // TODO this is maybe too simplistic
        if
            dose
            |> Order.Orderable.Dose.toOrdVars
            |> List.map _.Variable
            |> List.exists isVolume
        then
            getDosePerTime Units.Volume.milliLiter tu pres dose |> Some
        else
            None


    /// Calculates the totals of the orders for the total item in the unit fu per time unit tu: for Volume, the total
    /// volume of the orders in mL per time unit tu, for any other item the total of the order items with the name.
    /// Returns the total per time and the total per kg per time, or None without a weight, when no order holds the
    /// item, or when the total has no unit.
    let calc (ords: Order[]) wght item name fu tu =
        match wght with
        | None -> None
        | Some w ->
            let w =
                Name.create [ "wght" ]
                |> Variable.empty
                |> fun var ->
                    var
                    |> Variable.setValueRange (w |> Variable.ValueRange.ValueSet.create |> ValSet)

            [|
                for o in ords do
                    match item with
                    | TotalItem.Volume ->
                        match getVolume tu o.Schedule o.Orderable.Dose with
                        | Some vol -> vol
                        | None -> ()
                    | _ ->
                        for cmp in o.Orderable.Components do
                            for itm in cmp.Items do
                                if itm.Name |> Name.toString = name then
                                    getDosePerTime fu tu o.Schedule itm.Dose
            |]
            |> function
                | [||] -> None
                | tots -> tots |> Array.reduce (@+) |> Some
            |> Option.bind (fun tot ->
                match tot |> Variable.getUnit with
                | None -> None
                | Some u ->
                    let u =
                        u
                        |> ValueUnit.getUnits
                        |> List.head
                        |> ValueUnit.per Units.Weight.kiloGram
                        |> ValueUnit.per tu

                    (tot, tot ^/ w |> Variable.setUnit u) |> Some
            )


    /// Returns the gestational age that selects the Totals rows: the given gestational age, or term when
    /// GenCORE does not require a gestational age for the age. Returns None when the gestational age is
    /// required and not given.
    let gestAgeOrTerm age gestAge =
        match gestAge with
        | Some ga -> Some ga
        | None ->
            match age |> Option.map CoreAgeValue.fromValueUnit |> CoreGestationalAgeNeed.ofAge with
            | CoreNeed.RequiredGestationalAge -> None
            | CoreNeed.OptionalGestationalAge
            | CoreNeed.NoGestationalAge -> CoreAgeWeeksDays.term |> CoreAgeWeeksDays.toValueUnit |> Some


    /// Creates a MinMax in a unit with an inclusive minimum and an exclusive maximum.
    let fromTupleInclExcl = MinMax.fromTuple Limit.Inclusive Limit.Exclusive


    /// Whether a Totals row has no patient bounds: no age, weight or gestational age.
    let isForEveryPatient (t: TotalsData) =
        [ t.MinAge; t.MaxAge; t.MinWeight; t.MaxWeight; t.MinGestAge; t.MaxGestAge ]
        |> List.forall Option.isNone


    /// Whether a Totals row applies to a patient with this age, weight and gestational age. An unknown age
    /// or weight does not limit the rows. A preterm patient matches a row only when the row has gestational
    /// age bounds or no patient bounds at all, the same as for the dose rules.
    let appliesTo age wght gestAge (t: TotalsData) =
        // MinMax.inRange returns false for a missing value, so a missing age or weight passes here.
        let within u bounds vu =
            vu
            |> Option.map (Some >> MinMax.inRange (bounds |> fromTupleInclExcl (Some u)))
            |> Option.defaultValue true

        let hasGestAgeBounds = t.MinGestAge.IsSome || t.MaxGestAge.IsSome

        wght |> within Units.Weight.gram (t.MinWeight, t.MaxWeight)
        && age |> within Units.Time.day (t.MinAge, t.MaxAge)
        && Some gestAge |> within Units.Time.day (t.MinGestAge, t.MaxGestAge)
        && (t |> isForEveryPatient
            || hasGestAgeBounds
            || gestAge |> CoreAgeWeeksDays.isPretermValue |> not)


    /// Returns the unit of a form of a component: the unit of the quantities of its first product, or NoUnit
    /// when the component has no product with quantities.
    let formUnit (cmp: Component) =
        cmp.Products
        |> List.tryHead
        |> Option.bind _.FormQuantities
        |> Option.map ValueUnit.getUnit
        |> Option.defaultValue NoUnit


    /// Whether the product unit of a component fits a FormRoute row: the unit is in the group of the
    /// DoseUnit of the row, or of the Unit of the row when it has no DoseUnit. A reconstituted product is in
    /// mL while its row has the unit before the reconstitution and DoseUnit mL. A component without a product
    /// with quantities fits any row.
    let fitsUnit cmp (row: FormRoute) =
        match cmp |> formUnit with
        | NoUnit -> true
        | u ->
            let rowUnit = if row.DoseUnit = NoUnit then row.Unit else row.DoseUnit
            u |> ValueUnit.Group.eqsGroup rowUnit


    /// Whether an order counts in the totals: the form of one of its components, on the route of the order,
    /// matches a FormRoute row marked Totals whose unit fits the component. An order with an empty route, a
    /// component with an empty form, or a form that has no FormRoute row does not count.
    let isTotalsOrder routeMapping formRoutes (ord: Order) =
        // the order can carry the short route, such as "or", and the sheet the long one, such as "oraal"
        let route = ord.Route |> Mapping.mapRoute routeMapping |> Option.defaultValue ord.Route

        route |> String.isNullOrWhiteSpace |> not
        && ord.Orderable.Components
           |> List.exists (fun cmp ->
               cmp.Form |> String.isNullOrWhiteSpace |> not
               && Mapping.filterFormRoutes routeMapping formRoutes route cmp.Form NoUnit
                  |> Array.exists (fun row -> row.Totals && row |> fitsUnit cmp)
           )


    /// Returns the state of a calculated total against the bounds min and max in the unit u. The total and the
    /// bounds are compared as ValueUnits, so the total may be in another unit of the same group, such as mL/kg/min
    /// against bounds in mL/kg/day. Without a bound the state is NoNorm. A total without a lowest value lies partly
    /// below a minimum, and a total without a highest value lies partly above a maximum.
    let normState u min max total =
        let vr = total |> Variable.getValueRange
        let bound = ValueUnit.singleWithUnit u

        let below =
            match min, vr |> ValueRange.getMin with
            | None, _ -> false
            | Some _, None -> true
            | Some m, Some lo -> ValueUnit.st (lo |> ValueRange.Minimum.toValueUnit) (bound m)

        let above =
            match max, vr |> ValueRange.getMax with
            | None, _ -> false
            | Some _, None -> true
            | Some m, Some hi -> ValueUnit.gt (hi |> ValueRange.Maximum.toValueUnit) (bound m)

        match min, max, below, above with
        | None, None, _, _ -> TotalState.NoNorm
        | _, _, true, true -> TotalState.OutsideNorm
        | _, _, true, false -> TotalState.BelowNorm
        | _, _, false, true -> TotalState.AboveNorm
        | _ -> TotalState.WithinNorm


    /// Combines the states of a total against two norms: a norm without bounds adds nothing, and below one norm
    /// and above the other is outside.
    let combineStates s1 s2 =
        match s1, s2 with
        | TotalState.NoNorm, s
        | s, TotalState.NoNorm -> s
        | TotalState.WithinNorm, s
        | s, TotalState.WithinNorm -> s
        | TotalState.BelowNorm, TotalState.BelowNorm -> TotalState.BelowNorm
        | TotalState.AboveNorm, TotalState.AboveNorm -> TotalState.AboveNorm
        | _ -> TotalState.OutsideNorm


    /// Returns the total with its state against the bounds of its Totals row: the total per kg per time against
    /// MinPerTimeAdj and MaxPerTimeAdj in perKgUnit, and the total per time against MinPerTime and MaxPerTime in
    /// perTimeUnit. The value is a Warning block when the total is below, above or outside the norm; the norm is a
    /// Valid block. The total carries the item, the label and the unit per kg per time of the row, the norm per kg
    /// per time of the row and the source of that norm.
    let toTotal source (row: TotalsData) perTimeUnit perKgUnit perTime perKg value norm =
        let state =
            combineStates
                (perKg |> normState perKgUnit row.MinPerTimeAdj row.MaxPerTimeAdj)
                (perTime |> normState perTimeUnit row.MinPerTime row.MaxPerTime)

        {
            Item = row.Item
            Label = row.Label
            Unit = perKgUnit |> ValueUnit.unitToReadableDutchString
            Norm =
                {
                    Name = row.Name
                    Min = row.MinPerTimeAdj
                    Max = row.MaxPerTimeAdj
                }
            Value =
                match state with
                | TotalState.NoNorm
                | TotalState.WithinNorm -> Valid value
                | TotalState.BelowNorm
                | TotalState.AboveNorm
                | TotalState.OutsideNorm -> Warning value
            NormText = Valid norm
            State = state
            Source = source
        }


    /// Writes a bound of a norm as a Dutch number with a decimal comma, in at least 2 significant digits.
    let boundText bound =
        bound
        |> BigRational.toDouble
        |> Double.toStringNumberNLWithoutTrailingZerosFixPrecision 2


    /// Returns the norm of a total in brackets, "(0,1 - 0,3)" for a minimum and a maximum, "(max 4)" for a
    /// maximum only, "(min 1)" for a minimum only, or None without a bound.
    let normText minAdj maxAdj =
        match minAdj, maxAdj with
        | Some minAdj, Some maxAdj -> Some $"(%s{boundText minAdj} - %s{boundText maxAdj})"
        | None, Some maxAdj -> Some $"(max %s{boundText maxAdj})"
        | Some minAdj, None -> Some $"(min %s{boundText minAdj})"
        | None, None -> None


    /// Returns the highest volume per kg per time of the orders that count in the totals, in perKgUnit. Returns 0
    /// when no order has a volume, and None when the volume has no highest value.
    let highestVolumePerKg routeMapping formRoutes wght fu tu perKgUnit ords =
        let ords = ords |> Array.filter (isTotalsOrder routeMapping formRoutes)

        match calc ords wght TotalItem.Volume "" fu tu with
        | None -> Some 0N
        | Some(_, perKg) ->
            perKg
            |> Variable.convertToUnit perKgUnit
            |> Variable.getValueRange
            |> ValueRange.getMax
            |> Option.map (ValueRange.Maximum.toValueUnit >> ValueUnit.getValue >> Array.max)


    /// Returns the volume row for the patient, with its norm replaced by the valid norm in norms with the name of
    /// the row, and the unit of the row per kg per time. Returns None without a weight, without a volume row for
    /// the patient, and for a row without a unit or a time unit.
    let volumeRow totals norms age wght gestAge =
        let row =
            gestAgeOrTerm age gestAge
            |> Option.bind (fun gestAge ->
                totals
                |> Array.tryFind (fun (row: TotalsData) ->
                    row |> appliesTo age wght gestAge && row.Item = TotalItem.Volume
                )
            )
            |> Option.map (withNorm norms)

        match wght, row with
        | Some _,
          Some({
                   Unit = Some fu
                   TimeUnit = Some tu
               } as row) -> Some(row, fu, tu, fu |> ValueUnit.per Units.Weight.kiloGram |> ValueUnit.per tu)
        | _ -> None


    /// Returns the volume that is left within the volume norm of the patient while the orders are below the
    /// minimum of the norm: each bound of the norm minus the highest volume of the orders. The norm is the valid
    /// norm in norms with the name of the volume row, or else the norm of the Totals row that applies to the patient.
    /// Returns None when the orders reach the minimum of the norm, when the norm has no minimum, when the volume
    /// of the orders has no highest value, without a weight and without a volume row for the patient.
    let remainingVolume routeMapping formRoutes totals norms age wght gestAge ords =
        volumeRow totals norms age wght gestAge
        |> Option.bind (fun (row, fu, tu, perKgUnit) ->
            match ords |> highestVolumePerKg routeMapping formRoutes wght fu tu perKgUnit, row.MinPerTimeAdj with
            | Some used, Some lowest when used < lowest ->
                Some
                    {
                        Name = row.Name
                        Min = Some(lowest - used)
                        Max = row.MaxPerTimeAdj |> Option.map (fun highest -> highest - used)
                    }
            | _ -> None
        )


    /// The lowest percentage of the orderable quantity that a dose is lowered to.
    let minDosePerc = 10


    /// Returns the dose quantity of the order ord that brings the volume of the orders ords within the volume norm
    /// of the patient, with the side on which the nearest value of the dose range is taken. The orders ords include
    /// the order ord.
    /// For a volume above the maximum of the norm the dose is the highest value at most the dose that fits the
    /// maximum. When that value is below minDosePerc percent of the orderable quantity, the dose is the lowest value
    /// at least that percentage, also when the volume then stays above the maximum. For a volume below the minimum
    /// of the norm the dose is the lowest value at least the dose that reaches the minimum, and at most the
    /// orderable quantity, also when the volume then stays below the minimum.
    /// Returns None when the volume is within the norm, when the order adds no volume, when the dose quantity or
    /// the orderable quantity of the order is not a single value, and when the dose does not move in the direction
    /// of the norm, such as a dose that is already the whole orderable quantity.
    let correctedDose routeMapping formRoutes totals norms age wght gestAge (ords: Order[]) (ord: Order) =
        let single ovar =
            ovar
            |> OrderVariable.solvedValue
            |> Option.bind (fun vu ->
                vu
                |> ValueUnit.getBaseValue
                |> Array.tryExactlyOne
                |> Option.map (fun value -> vu, value)
            )

        let highest = highestVolumePerKg routeMapping formRoutes wght

        volumeRow totals norms age wght gestAge
        |> Option.bind (fun (row, fu, tu, perKgUnit) ->
            match
                ords |> highest fu tu perKgUnit,
                [| ord |] |> highest fu tu perKgUnit,
                ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar |> single,
                ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar |> single
            with
            | Some used, Some own, Some(doseVu, dose), Some(_, total) when own > 0N && dose > 0N && total > 0N ->
                // the volume of the order follows its dose, so the dose for a volume is in proportion
                let doseFor volume = dose * (volume - (used - own)) / own

                let toDose value =
                    doseVu |> ValueUnit.applyToValue (Array.map (fun v -> v * value / dose))

                match row.MinPerTimeAdj, row.MaxPerTimeAdj with
                | _, Some highestNorm when used > highestNorm ->
                    let lowest = total * BigRational.fromInt minDosePerc / 100N
                    let fits = doseFor highestNorm

                    // the floor is checked after the dose is rounded to a value of its range
                    if fits |> max lowest < dose then
                        Some(toDose fits, NearestSide.AtMost(toDose lowest))
                    else
                        None
                | Some lowestNorm, _ when used < lowestNorm ->
                    let needed = doseFor lowestNorm |> min total

                    if needed > dose then
                        Some(toDose needed, NearestSide.AtLeast)
                    else
                        None
                | _ -> None
            | _ -> None
        )


    /// Returns a total of 0 in the unit u.
    let zero u =
        Name.create [ "total" ]
        |> Variable.empty
        |> Variable.setValueRange (0N |> ValueUnit.singleWithUnit u |> ValueRange.ValueSet.create |> ValSet)


    /// Returns the place of a total item in the totals: volume, energy, carbohydrate, protein and fat first, then
    /// any other item by the first Totals row with its name.
    let itemOrder (totals: TotalsData[]) item =
        match item with
        | TotalItem.Volume -> 0
        | TotalItem.Energy -> 1
        | TotalItem.Carbohydrate -> 2
        | TotalItem.Protein -> 3
        | TotalItem.Fat -> 4
        | TotalItem.Micronutrient name
        | TotalItem.Excipient name ->
            5
            + (totals
               |> Array.tryFindIndex (fun row -> row.Name |> String.equalsCapInsens name)
               |> Option.defaultValue totals.Length)


    /// Calculates the totals of the orders per kg and per time unit, each checked against the Totals row that
    /// applies to the age, weight and gestational age of the patient: per kg per time against the valid norm in
    /// norms with the name of the row, or else against the standard norm of the row, and per time against the
    /// row. The total has a custom norm when the norm in norms differs from the standard norm.
    /// Only the orders whose route and form are marked Totals in the FormRoute rows count. A total that lies
    /// partly outside the bounds of its Totals row is a Warning block. A macronutrient total is 0 when no order that
    /// counts holds its substance; any other total is left out then. The totals are in the order of itemOrder; the
    /// first Totals row for the patient with a name counts. No totals without a weight, or when the gestational age
    /// is required and not given.
    let ruleTotals routeMapping formRoutes totals norms age wght gestAge ords =
        match gestAgeOrTerm age gestAge with
        | None -> []
        | Some gestAge ->
            let ords = ords |> Array.filter (isTotalsOrder routeMapping formRoutes)
            let calc = calc ords wght

            let toIntakeTotal (row: TotalsData, source, perTimeUnit, perKgUnit, perTime, perKg) =
                let value = perKg |> Variable.getValueRange |> ValueRange.toMarkdown 2
                let norm = normText row.MinPerTimeAdj row.MaxPerTimeAdj |> Option.defaultValue ""

                toTotal source row perTimeUnit perKgUnit perTime perKg value norm

            totals
            |> Array.filter (appliesTo age wght gestAge)
            |> Array.distinctBy (fun row -> row.Name |> String.toLower)
            |> Array.choose (fun row ->
                let t = row |> withNorm norms
                let source = if t = row then NormSource.Standard else NormSource.Custom

                match t.Unit, t.TimeUnit with
                | Some fu, Some tu ->
                    let perTimeUnit = fu |> ValueUnit.per tu
                    let perKgUnit = fu |> ValueUnit.per Units.Weight.kiloGram |> ValueUnit.per tu

                    // calc gives the volume in mL whatever the unit of the volume row, so the totals are
                    // converted to the units of their row
                    match calc t.Item t.Name fu tu with
                    // calc gives nothing when no order that counts holds the substance, so a macronutrient total
                    // is set to 0 to be checked against its norm
                    | None when t.Item |> TotalItem.kind = TotalKind.Macronutrient && wght.IsSome ->
                        Some(t, source, perTimeUnit, perKgUnit, zero perTimeUnit, zero perKgUnit)
                    | None -> None
                    | Some(perTime, perKg) ->
                        Some(
                            t,
                            source,
                            perTimeUnit,
                            perKgUnit,
                            perTime |> Variable.convertToUnit perTimeUnit,
                            perKg |> Variable.convertToUnit perKgUnit
                        )
                | _ -> None
            )
            |> Array.map toIntakeTotal
            |> Array.sortBy (_.Item >> itemOrder totals)
            |> Array.toList


    /// Returns the totals of ruleTotals as the totals record, each field filled with the total of the Totals row
    /// with its name, ignoring case; a field without such a total is None.
    let getTotals routeMapping formRoutes totals norms age wght gestAge ords =
        let intakeTotals = ruleTotals routeMapping formRoutes totals norms age wght gestAge ords

        let get name =
            intakeTotals
            |> List.tryFind (fun total -> total.Norm.Name |> String.equalsCapInsens name)

        {
            Volume = get "volume"
            Energy = get "energie"
            Protein = get "eiwit"
            Carbohydrate = get "koolhydraat"
            Fat = get "vet"
            Sodium = get "natrium"
            Potassium = get "kalium"
            Chloride = get "chloor"
            Calcium = get "calcium"
            Phosphate = get "fosfaat"
            Magnesium = get "magnesium"
            Iron = get "ijzer"
            VitaminD = get "VitD"
            Ethanol = get "ethanol"
            Propyleenglycol = get "propyleenglycol"
            BenzylAlcohol = get "benzylalcohol"
            BoricAcid = get "boorzuur"
        }


    /// Holds the serializable shape of the totals, each total as the text block Dtos of its value and its norm, a
    /// state, a norm and whether the norm is custom, and converts totals to and from the Dto.
    module Dto =

        open FsToolkit.ErrorHandling


        /// A norm with its bounds; a bound is None when absent.
        type NormDto =
            {
                Name: string
                Min: BigRational option
                Max: BigRational option
            }


        /// Maps a norm to its Dto.
        let normToDto (norm: TotalNorm) =
            {
                Name = norm.Name
                Min = norm.Min
                Max = norm.Max
            }


        /// Reads a norm from its Dto. A name that is null after JSON deserialization reads as the empty name.
        let normFromDto (dto: NormDto) : TotalNorm =
            {
                Name = dto.Name |> DtoResult.orBlank
                Min = dto.Min
                Max = dto.Max
            }


        /// A total as its item, label and unit, the text block Dtos of its value and its norm, its state as text, its
        /// norm, and whether the norm is custom.
        type TotalDto =
            {
                /// The item of the total as text, without the name of a micronutrient or an excipient
                Item: string
                /// The name of a micronutrient or an excipient; the empty text for any other item
                Name: string
                /// The label of the Totals row
                Label: string
                /// The unit per kg per time of the value and the norm, such as g/kg/dag
                Unit: string
                /// The value of the total
                Value: TextBlock.Dto.Dto
                /// The norm of the total in brackets; an empty text without a norm
                NormText: TextBlock.Dto.Dto
                State: string
                Norm: NormDto
                /// True for a custom norm, false for the standard norm
                Custom: bool
            }


        /// Returns the text of a total state, as the Dto stores it.
        let stateToString =
            function
            | TotalState.NoNorm -> "noNorm"
            | TotalState.WithinNorm -> "withinNorm"
            | TotalState.BelowNorm -> "belowNorm"
            | TotalState.AboveNorm -> "aboveNorm"
            | TotalState.OutsideNorm -> "outsideNorm"


        /// Returns the total state of its text, or DtoError.UnknownTotalState for an unknown text.
        let stateFromString =
            function
            | "noNorm" -> Ok TotalState.NoNorm
            | "withinNorm" -> Ok TotalState.WithinNorm
            | "belowNorm" -> Ok TotalState.BelowNorm
            | "aboveNorm" -> Ok TotalState.AboveNorm
            | "outsideNorm" -> Ok TotalState.OutsideNorm
            | s -> Error(DtoError.UnknownTotalState s)


        /// Returns the text of a total item, as the Dto stores it, without the name of a micronutrient or an
        /// excipient.
        let itemToString =
            function
            | TotalItem.Volume -> "volume"
            | TotalItem.Energy -> "energy"
            | TotalItem.Carbohydrate -> "carbohydrate"
            | TotalItem.Protein -> "protein"
            | TotalItem.Fat -> "fat"
            | TotalItem.Micronutrient _ -> "micronutrient"
            | TotalItem.Excipient _ -> "excipient"


        /// Returns the name of a micronutrient or an excipient, and the empty text for any other item.
        let itemName =
            function
            | TotalItem.Micronutrient name
            | TotalItem.Excipient name -> name
            | TotalItem.Volume
            | TotalItem.Energy
            | TotalItem.Carbohydrate
            | TotalItem.Protein
            | TotalItem.Fat -> ""


        /// Returns the total item of its text, with the name for a micronutrient or an excipient, or
        /// DtoError.UnknownTotalItem for an unknown text, also for an empty or a null text.
        let itemFromString name =
            function
            | "volume" -> Ok TotalItem.Volume
            | "energy" -> Ok TotalItem.Energy
            | "carbohydrate" -> Ok TotalItem.Carbohydrate
            | "protein" -> Ok TotalItem.Protein
            | "fat" -> Ok TotalItem.Fat
            | "micronutrient" -> Ok(TotalItem.Micronutrient name)
            | "excipient" -> Ok(TotalItem.Excipient name)
            | s -> Error(DtoError.UnknownTotalItem s)


        /// Maps a total to its Dto.
        let totalToDto (t: IntakeTotal) =
            {
                Item = t.Item |> itemToString
                Name = t.Item |> itemName
                Label = t.Label
                Unit = t.Unit
                Value = t.Value |> TextBlock.Dto.toDto
                NormText = t.NormText |> TextBlock.Dto.toDto
                State = t.State |> stateToString
                Norm = t.Norm |> normToDto
                Custom = t.Source = NormSource.Custom
            }


        /// Reads a total from its Dto: UnknownTextKind for a block of an unknown kind, UnknownTotalState for an
        /// unknown state, UnknownTotalItem for an unknown total item. A null name, label or unit reads as the empty
        /// text.
        let totalFromDto (dto: TotalDto) =
            result {
                let! item = dto.Item |> itemFromString (dto.Name |> DtoResult.orBlank)
                let! value = dto.Value |> TextBlock.Dto.fromDto
                let! normText = dto.NormText |> TextBlock.Dto.fromDto
                let! state = dto.State |> stateFromString

                let total: IntakeTotal =
                    {
                        Item = item
                        Label = dto.Label |> DtoResult.orBlank
                        Unit = dto.Unit |> DtoResult.orBlank
                        Norm = dto.Norm |> normFromDto
                        Value = value
                        NormText = normText
                        State = state
                        Source =
                            if dto.Custom then
                                NormSource.Custom
                            else
                                NormSource.Standard
                    }

                return total
            }


        type Dto =
            {
                Volume: TotalDto option
                Energy: TotalDto option
                Protein: TotalDto option
                Carbohydrate: TotalDto option
                Fat: TotalDto option
                Sodium: TotalDto option
                Potassium: TotalDto option
                Chloride: TotalDto option
                Calcium: TotalDto option
                Phosphate: TotalDto option
                Magnesium: TotalDto option
                Iron: TotalDto option
                VitaminD: TotalDto option
                Ethanol: TotalDto option
                Propyleenglycol: TotalDto option
                BenzylAlcohol: TotalDto option
                BoricAcid: TotalDto option
            }


        let toDto (t: Totals) : Dto =
            let block = Option.map totalToDto

            {
                Volume = t.Volume |> block
                Energy = t.Energy |> block
                Protein = t.Protein |> block
                Carbohydrate = t.Carbohydrate |> block
                Fat = t.Fat |> block
                Sodium = t.Sodium |> block
                Potassium = t.Potassium |> block
                Chloride = t.Chloride |> block
                Calcium = t.Calcium |> block
                Phosphate = t.Phosphate |> block
                Magnesium = t.Magnesium |> block
                Iron = t.Iron |> block
                VitaminD = t.VitaminD |> block
                Ethanol = t.Ethanol |> block
                Propyleenglycol = t.Propyleenglycol |> block
                BenzylAlcohol = t.BenzylAlcohol |> block
                BoricAcid = t.BoricAcid |> block
            }


        /// Reads the text block and the state of every total. A Dto that is null after JSON deserialization gives
        /// DtoError.Missing "Totals", a block with an unknown kind gives DtoError.UnknownTextKind, and an unknown
        /// state gives DtoError.UnknownTotalState.
        let fromDto (dto: Dto) : Result<Totals, DtoError list> =
            let block =
                function
                | None -> Ok None
                | Some t -> t |> totalFromDto |> Result.map Some |> Result.mapError List.singleton

            Nested.required
                "Totals"
                dto
                (fun dto ->
                    validation {
                        let! volume = dto.Volume |> block
                        and! energy = dto.Energy |> block
                        and! protein = dto.Protein |> block
                        and! carbohydrate = dto.Carbohydrate |> block
                        and! fat = dto.Fat |> block
                        and! sodium = dto.Sodium |> block
                        and! potassium = dto.Potassium |> block
                        and! chloride = dto.Chloride |> block
                        and! calcium = dto.Calcium |> block
                        and! phosphate = dto.Phosphate |> block
                        and! magnesium = dto.Magnesium |> block
                        and! iron = dto.Iron |> block
                        and! vitaminD = dto.VitaminD |> block
                        and! ethanol = dto.Ethanol |> block
                        and! propyleenglycol = dto.Propyleenglycol |> block
                        and! benzylAlcohol = dto.BenzylAlcohol |> block
                        and! boricAcid = dto.BoricAcid |> block

                        return
                            {
                                Volume = volume
                                Energy = energy
                                Protein = protein
                                Carbohydrate = carbohydrate
                                Fat = fat
                                Sodium = sodium
                                Potassium = potassium
                                Chloride = chloride
                                Calcium = calcium
                                Phosphate = phosphate
                                Magnesium = magnesium
                                Iron = iron
                                VitaminD = vitaminD
                                Ethanol = ethanol
                                Propyleenglycol = propyleenglycol
                                BenzylAlcohol = benzylAlcohol
                                BoricAcid = boricAcid
                            }
                    }
                )
