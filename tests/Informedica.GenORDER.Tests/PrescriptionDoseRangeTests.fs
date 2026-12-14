/// Tests that the prescription prints the dose range of the dose rule of a single component, not the dose range
/// of the route and form on the orderable.
module PrescriptionDoseRangeTests

open System
open Expecto
open Expecto.Flip

open Informedica.GenOrder.Lib


/// The xylometazoline nose drops medication and the prescription text of its order.
module Fixture =

    let logger = OrderLogging.noOp


    /// The xylometazoline nose drops medication from an order log: the route and form range 1 - 50 druppel on the
    /// orderable, the dose rule range 2 - 4 druppel on the single component.
    let xyloText =
        """
Id: f4fa7c47-a9cb-405c-bf76-7586138023c5
Name: xylometazoline
Route: NASAAL
OrderType: DiscontinuousOrder
Frequencies:
  Value:
    - "1"
    - "2"
    - "3"
  Unit: x/day
Dose:
  DoseUnit: droplet
  Quantity:
    Min:
      Value:
        - "1"
      Unit: droplet
      Inclusive: true
    Max:
      Value:
        - "50"
      Unit: droplet
      Inclusive: true
DoseCount:
  Min:
    Value:
      - "1"
    Unit: x
    Inclusive: true
  Max:
    Value:
      - "1"
    Unit: x
    Inclusive: true
Components:
  - Name: xylometazoline
    Form: neusdruppels
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "20"
    Dose:
      DoseUnit: droplet
      Quantity:
        Min:
          Value:
            - "2"
          Unit: droplet
          Inclusive: true
        Max:
          Value:
            - "4"
          Unit: droplet
          Inclusive: true
    Products:
      - Id: "18643"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: xylometazoline
            Strength:
              Value:
                - "0.5"
              Unit: mg/ml
    Substances:
      - Name: xylometazoline
        Concentrations:
          Value:
            - "0.5"
          Unit: mg/ml
"""


    /// Runs the min-max and the values on the order of the medication, then picks the largest frequency and the
    /// largest dose quantity, so that the dose per time has a single value.
    let solve med =
        let step cmd ord =
            ord
            |> cmd
            |> OrderProcessor.processPipeline logger
            |> Result.mapError (fun (_, msgs) -> $"%A{msgs}")

        let pick change ord = ChangeProperty(ord, change)

        med
        |> Medication.toOrder (DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc))
        |> Result.mapError (fun e -> $"%A{e}")
        |> Result.bind (step CalcMinMax)
        |> Result.bind (step CalcValues)
        |> Result.bind (step (pick SetMaxScheduleFrequency))
        |> Result.bind (step (pick SetMaxOrderableDoseQuantity))


    /// Reads the xylometazoline medication from its text.
    let xylo () =
        xyloText.Trim()
        |> MedicationText.fromString
        |> Result.mapError (fun e -> $"%A{e}")


    /// The prescription text of the order of the medication.
    let prescription med =
        med
        |> solve
        |> Result.map (Order.Print.printOrderToString false [||] >> fun (pres, _, _) -> pres)


open Fixture


[<Tests>]
let tests =
    testList
        "the dose range of the prescription"
        [
            test "one component with a range prints the range of the dose rule" {
                xylo ()
                |> Result.bind prescription
                |> Expect.wantOk "prints"
                |> Expect.equal "dose rule range" "[3 keer/dag] [4 druppel] = [0,6 mL/dag] (2 - 4 druppel/dosis)"
            }

            test "one component without a range prints the range of the orderable" {
                xylo ()
                |> Result.map (fun med ->
                    { med with Components = med.Components |> List.map (fun c -> { c with Dose = None }) }
                )
                |> Result.bind prescription
                |> Expect.wantOk "prints"
                |> Expect.stringContains "route and form range" "(1 - 50 druppel/dosis)"
            }

            test "an order with more than one component prints the range of the orderable" {
                xylo ()
                |> Result.map (fun med ->
                    { med with
                        Components =
                            med.Components
                            @ (med.Components |> List.map (fun c -> { c with Name = "copy" }))
                    }
                )
                |> Result.bind prescription
                |> Expect.wantOk "prints"
                |> Expect.stringContains "route and form range" "(1 - 50 druppel/dosis)"
            }
        ]
