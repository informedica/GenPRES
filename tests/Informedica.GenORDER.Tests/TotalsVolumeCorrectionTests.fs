/// The dose of a parenteral nutrition order that brings the volume total within the volume norm, and the side on
/// which the nearest value of the dose range is taken.
module TotalsVolumeCorrectionTests

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip

open DoseQuantityPercTests.Fixture


// the weight the parenteral nutrition is made for
let weight = Scenarios.tpnComplete.Adjust

let perKgUnit =
    Units.Volume.milliLiter
    |> ValueUnit.per Units.Weight.kiloGram
    |> ValueUnit.per Units.Time.day

let formRoutesOf ord = Scenarios.totalsFormRoutes [| ord |]

// the highest volume of the orders in mL/kg/day
let volumeOf formRoutes ords =
    ords
    |> Totals.highestVolumePerKg [||] formRoutes weight Units.Volume.milliLiter Units.Time.day perKgUnit
    |> Option.defaultWith (fun () -> failtest "the orders have no highest volume")

let volumeRow max =
    { TotalsSeverityTests.Fixtures.volume with MaxPerTimeAdj = Some max }

let raised min ords ord =
    ord
    |> Totals.correctedDose
        [||]
        (formRoutesOf ord)
        [| { TotalsSeverityTests.Fixtures.volume with MinPerTimeAdj = Some min } |]
        [||]
        None
        weight
        None
        ords

let reduced max ords ord =
    ord
    |> Totals.correctedDose [||] (formRoutesOf ord) [| volumeRow max |] [||] None weight None ords


// the single value of an order variable in its base unit
let single ovar =
    ovar
    |> OrderVariable.solvedValue
    |> Option.bind (ValueUnit.getBaseValue >> Array.tryExactlyOne)
    |> Option.defaultWith (fun () -> failtest "not a single value")

let doseOf (ord: Order) = ord |> DoseQuantityPercTests.doseQty |> single

let orderableOf (ord: Order) =
    ord.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar |> single

// the floor of a lowered dose in its base unit
let floorOf ord =
    (ord |> orderableOf) * BigRational.fromInt Totals.minDosePerc / 100N

// the target dose in its base unit, with the floor in its base unit when the dose is lowered
let inBase correction =
    let toBase vu = vu |> ValueUnit.getBaseValue |> Array.exactlyOne

    correction
    |> Option.map (fun (target, side) ->
        let floor =
            match side with
            | NearestSide.AtMost floor -> Some(floor |> toBase)
            | NearestSide.AtLeast
            | NearestSide.Closest -> None

        target |> toBase, floor
    )

// the order with its dose quantity set to the nearest value of the correction
let corrected (target, side) ord =
    ord
    |> run (fun o -> ChangeProperty(o, SetOrderableDoseQuantityNearest(target, side)))


[<Tests>]
let tests =
    testList
        "volume correction"
        [
            test "a dose at twice the maximum of the norm is lowered to at most half the dose" {
                let ord = once.Value
                let full = [| ord |] |> volumeOf (formRoutesOf ord)

                ord
                |> reduced (full / 2N) [| ord |]
                |> inBase
                |> Expect.equal "half the dose" (Some((ord |> doseOf) / 2N, Some(ord |> floorOf)))
            }

            test "the lowered dose has a volume of at most the maximum" {
                let ord = once.Value
                let formRoutes = formRoutesOf ord
                let max = ([| ord |] |> volumeOf formRoutes) * 2N / 3N

                match ord |> reduced max [| ord |] with
                | Some correction ->
                    let lowered = ord |> corrected correction

                    [| lowered |]
                    |> volumeOf formRoutes
                    |> fun volume -> volume <= max
                    |> Expect.isTrue "the volume is at most the maximum"

                    (lowered |> doseOf < (ord |> doseOf)) |> Expect.isTrue "the dose is lower"
                | None -> failtest "no dose"
            }

            test "a volume at the maximum of the norm is not lowered" {
                let ord = once.Value
                let full = [| ord |] |> volumeOf (formRoutesOf ord)

                ord |> reduced full [| ord |] |> Expect.isNone "not above the maximum"
            }

            test "a dose that cannot fit is lowered to the lowest value at least the lowest percentage, and no further" {
                let ord = once.Value
                let max = ([| ord |] |> volumeOf (formRoutesOf ord)) / 100N
                let lowest = ord |> floorOf

                let correction = ord |> reduced max [| ord |]

                correction
                |> inBase
                |> Expect.equal
                    "the dose that fits, with the lowest percentage as floor"
                    (Some((ord |> doseOf) / 100N, Some lowest))

                match correction with
                | Some correction ->
                    let lowered = ord |> corrected correction

                    (lowered |> doseOf >= lowest)
                    |> Expect.isTrue "the dose is at least the lowest percentage"

                    // the floor holds the dose, so lowering again gives the same dose
                    match lowered |> reduced max [| lowered |] with
                    | Some again ->
                        lowered
                        |> corrected again
                        |> doseOf
                        |> Expect.equal "the same dose" (lowered |> doseOf)
                    | None -> ()
                | None -> failtest "no dose"
            }

            test "a dose that is not a single value is not lowered" {
                let ord = composed.Value

                ord |> reduced 1N [| ord |] |> Expect.isNone "no single dose quantity"
            }

            test "a dose at half the orderable quantity is raised to reach the minimum of the norm" {
                let ord = once.Value |> perc 50
                let formRoutes = formRoutesOf ord
                let half = [| ord |] |> volumeOf formRoutes
                let min = half * 3N / 2N

                match ord |> raised min [| ord |] with
                | Some correction ->
                    [| ord |> corrected correction |]
                    |> volumeOf formRoutes
                    |> fun volume -> volume >= min
                    |> Expect.isTrue "the volume is at least the minimum"
                | None -> failtest "no dose"
            }

            test "a dose that cannot reach the minimum of the norm is raised to the whole orderable quantity" {
                let ord = once.Value |> perc 50
                let half = [| ord |] |> volumeOf (formRoutesOf ord)

                ord
                |> raised (half * 10N) [| ord |]
                |> inBase
                |> Expect.equal "the whole" (Some(ord |> orderableOf, None))
            }

            test "a dose of the whole orderable quantity is not raised" {
                let ord = once.Value
                let full = [| ord |] |> volumeOf (formRoutesOf ord)

                ord |> raised (full * 2N) [| ord |] |> Expect.isNone "no room to raise"
            }

            test "a volume at the minimum of the norm is not raised" {
                let ord = once.Value |> perc 50
                let half = [| ord |] |> volumeOf (formRoutesOf ord)

                ord |> raised half [| ord |] |> Expect.isNone "not below the minimum"
            }

            test "the order of a context is corrected for the volume of the orders of the other contexts" {
                let ord = once.Value
                let formRoutes = formRoutesOf ord
                let full = [| ord |] |> volumeOf formRoutes
                let half = Some((ord |> doseOf) / 2N, Some(ord |> floorOf))

                let contextOf id (ord: Order) =
                    { OrderPlanTests.Fixtures.scenario id with Order = { ord with Id = Id id } }
                    |> Array.singleton
                    |> OrderPlanTests.Fixtures.context
                    |> fun ctx -> { ctx with PatientData = PatientData.unknown |> SamplePatients.withWeightInKg 11m }
                    |> PlanContext.create id (OrderCategory.Nutrition NutritionCategory.TPN)

                let correction others max =
                    contextOf "o-tpn" ord
                    |> OrderPlan.volumeCorrection [||] formRoutes [| volumeRow max |] [||] others
                    |> inBase

                // alone, twice the maximum; with another order of the same volume, four times the maximum
                correction [||] (full / 2N) |> Expect.equal "half" half

                correction [| contextOf "o-other" ord |] (full * 3N / 2N)
                |> Expect.equal "half, because the other order takes two thirds of the maximum" half

                correction [||] full |> Expect.isNone "at the maximum"
            }
        ]
