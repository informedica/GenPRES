namespace Informedica.GenUnits.Lib

open Informedica.Utils.Lib.BCL


// Foundational unit types.
//
// Wrapped in an [<AutoOpen>] module so the types AND their DU cases are visible
// unqualified across every file of this namespace and to consumers via
// `open Informedica.GenUnits.Lib`. Union cases of a bare namespace-level type
// are not accessible unqualified from other files in the same namespace, and
// the library uses `Mass`, `Distance`, `NoUnit`, ... unqualified throughout.
//
// The `ValueUnit` type lives with its operations and operators in ValueUnit.fs.

/// Holds the Operator type, the unit types of each quantity and the Unit type combining them.
[<AutoOpen>]
module Types =

    /// An operator that combines two units into a combined unit.
    type Operator =
        /// Multiplication of two units.
        | OpTimes
        /// Division of one unit by another unit.
        | OpPer
        /// Addition of two units.
        | OpPlus
        /// Subtraction of one unit from another unit.
        | OpMinus


    /// A unit that counts the number of times something occurs.
    type CountUnit =
        /// A multiple of the single count.
        | Times of BigRational


    /// A unit of mass.
    type MassUnit =
        /// A multiple of the kilogram.
        | KiloGram of BigRational
        /// A multiple of the gram.
        | Gram of BigRational
        /// A multiple of the milligram.
        | MilliGram of BigRational
        /// A multiple of the microgram.
        | MicroGram of BigRational
        /// A multiple of the nanogram.
        | NanoGram of BigRational


    /// A unit of distance.
    type DistanceUnit =
        /// A multiple of the meter.
        | Meter of BigRational
        /// A multiple of the centimeter.
        | CentiMeter of BigRational
        /// A multiple of the millimeter.
        | MilliMeter of BigRational


    /// A unit of volume.
    type VolumeUnit =
        /// A multiple of the liter.
        | Liter of BigRational
        /// A multiple of the deciliter.
        | DeciLiter of BigRational
        /// A multiple of the milliliter.
        | MilliLiter of BigRational
        /// A multiple of the microliter.
        | MicroLiter of BigRational
        /// droplet has multiplier * droplets per mL
        | Droplet of BigRational * BigRational


    /// A unit of time.
    type TimeUnit =
        /// A multiple of the year.
        | Year of BigRational
        /// A multiple of the month.
        | Month of BigRational
        /// A multiple of the week.
        | Week of BigRational
        /// A multiple of the day.
        | Day of BigRational
        /// A multiple of the hour.
        | Hour of BigRational
        /// A multiple of the minute.
        | Minute of BigRational
        /// A multiple of the second.
        | Second of BigRational


    /// A unit of amount of substance.
    type MolarUnit =
        /// A multiple of the mole.
        | Mole of BigRational
        /// A multiple of the millimole.
        | MilliMole of BigRational
        /// A multiple of the micromole.
        | MicroMole of BigRational


    /// A unit of biological activity.
    type InternationalUnit =
        /// A multiple of the million international units.
        | MIU of BigRational
        /// A multiple of the international unit.
        | IU of BigRational
        /// A multiple of the milli international unit.
        | MilliIU of BigRational


    /// A unit of body weight.
    type WeightUnit =
        /// A multiple of the kilogram of body weight.
        | WeightKiloGram of BigRational
        /// A multiple of the gram of body weight.
        | WeightGram of BigRational


    /// A unit of body height.
    type HeightUnit =
        /// A multiple of the meter of body height.
        | HeightMeter of BigRational
        /// A multiple of the centimeter of body height.
        | HeightCentiMeter of BigRational


    /// A unit of body surface area.
    type BSAUnit =
        /// A multiple of the square meter.
        | M2 of BigRational


    /// A unit of energy.
    type EnergyUnit =
        /// A multiple of the calorie.
        | Calorie of BigRational
        /// A multiple of the kilocalorie.
        | KiloCalorie of BigRational


    /// A unit of any quantity, a combination of units, or no unit.
    type Unit =
        /// A value without a unit.
        | NoUnit
        /// special case to enable efficient min max calculations where
        /// either min or max approaches zero, ZeroUnit means that whatever
        /// the actual unit of the value, the value is zero
        | ZeroUnit
        /// A combination of two units with an operator.
        | CombiUnit of Unit * Operator * Unit
        /// A unit with a free name and a multiplier.
        | General of (string * BigRational)
        /// A count unit.
        | Count of CountUnit
        /// A mass unit.
        | Mass of MassUnit
        /// A distance unit.
        | Distance of DistanceUnit
        /// A volume unit.
        | Volume of VolumeUnit
        /// A time unit.
        | Time of TimeUnit
        /// A unit of amount of substance.
        | Molar of MolarUnit
        /// An international unit.
        | International of InternationalUnit
        /// A body weight unit.
        | Weight of WeightUnit
        /// A body height unit.
        | Height of HeightUnit
        /// A body surface area unit.
        | BSA of BSAUnit
        /// An energy unit.
        | Energy of EnergyUnit
