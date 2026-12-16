/// The state and the severity of a total against the bounds of its Totals row, the units a total shows in, the
/// Dto of the totals, the orders that count in the totals by the Totals column of the FormRoute rows, the text
/// of the norm after a total, and the norms the prescriber sets for a patient.
module TotalsSeverityTests

open MathNet.Numerics
open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenForm.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip


module Fixtures =

    // the morphine continuous infusion solved to its bounds; for a patient of 32 kg its volume is
    // 0.525 to 2.1 mL/kg/day, which is 16.8 to 67.2 mL/day
    let infusion =
        lazy
            (Scenarios.morfCont
             |> Medication.toOrderDto Scenarios.testStart
             |> Order.Dto.fromDto
             |> Result.mapError string
             |> Result.bind (fun o ->
                 OrderProcessor.processPipeline OrderLogging.noOp (CalcMinMax o)
                 |> Result.mapError (fun (_, e) -> $"%A{e}")
             )
             |> function
                 | Ok o -> o
                 | Error e -> failtest $"fixture order could not be solved: %s{e}")


    let weight = ValueUnit.singleWithUnit Units.Weight.kiloGram 32N |> Some


    let routeMapping: Informedica.GenForm.Lib.Types.Data.RouteMapping[] =
        [|
            {
                Long = "INTRAVENEUS"
                Short = "iv"
            }
            {
                Long = "ORAAL"
                Short = "or"
            }
        |]


    // a FormRoute row as the sheet has it, with only the columns the totals read
    let formRoute route form unt totals : FormRoute =
        {
            Route = route
            Form = form
            Unit = unt
            DoseUnit = NoUnit
            MinDoseQty = None
            MaxDoseQty = None
            MinDoseQtyPerKg = None
            MaxDoseQtyPerKg = None
            Divisibility = None
            Timed = false
            Reconstitute = false
            IsSolution = false
            Totals = totals
        }


    // the morphine of the infusion is an injectievloeistof, its diluent an iv fluid
    let formRoutes = [| formRoute "intraveneus" "injectievloeistof" Units.Volume.milliLiter true |]


    let withRoute route = { infusion.Value with Route = route }


    // the infusion with the form for every component, each with a product in the unit u
    let withProductIn u form =
        let product: ComponentProduct =
            {
                Id = "p-1"
                FormQuantities = ValueUnit.singleWithUnit u 1N |> Some
                Strengths = []
                Reconstitution = None
                Predilution = None
            }

        let ord = infusion.Value

        { ord with
            Orderable =
                { ord.Orderable with
                    Components =
                        ord.Orderable.Components
                        |> List.map (fun c ->
                            { c with
                                Form = form
                                Products = [ product ]
                            }
                        )
                }
        }


    let volume: Informedica.GenForm.Lib.Types.Data.TotalsData =
        {
            Name = "volume"
            Item = TotalItem.Volume
            Label = "volume"
            MinAge = None
            MaxAge = None
            MinWeight = None
            MaxWeight = None
            MinGestAge = None
            MaxGestAge = None
            Unit = Some Units.Volume.milliLiter
            Adj = None
            TimeUnit = Some Units.Time.day
            MinPerTime = None
            MaxPerTime = None
            MinPerTimeAdj = None
            MaxPerTimeAdj = None
        }


    /// The volume total of the infusion for a patient of 32 kg, checked against the norm in norms or else the row.
    let volumeWith norms row =
        [| infusion.Value |]
        |> Totals.getTotals routeMapping formRoutes [| row |] norms None weight None
        |> totalOf TotalItem.Volume


    let volumeOf row = row |> volumeWith [||]


    let adj min max =
        { volume with
            MinPerTimeAdj = min
            MaxPerTimeAdj = max
        }


    let perTime min max =
        { volume with
            MinPerTime = min
            MaxPerTime = max
        }


    let isValid (total: IntakeTotal option) =
        match total |> Option.map _.Value with
        | Some(Valid _) -> true
        | _ -> false


    let isWarning (total: IntakeTotal option) =
        match total |> Option.map _.Value with
        | Some(Warning _) -> true
        | _ -> false


    let stateOf row = row |> volumeOf |> Option.map _.State


    /// A total with the value block value and the norm text norm, within its norm for a Valid block and above it
    /// for any other block.
    let intakeTotal value norm : IntakeTotal =
        {
            Item = TotalItem.Volume
            Label = "volume"
            Unit = "mL/kg/dag"
            Norm = Totals.noNorm
            Value = value
            NormText = Valid norm
            State =
                match value with
                | Valid _ -> TotalState.WithinNorm
                | _ -> TotalState.AboveNorm
            Source = NormSource.Standard
        }


    let mlKgPer tu =
        Units.Volume.milliLiter
        |> ValueUnit.per Units.Weight.kiloGram
        |> ValueUnit.per tu


    let mlKgDay = mlKgPer Units.Time.day


    // a total in the unit u from a minimum and a maximum, each None for an open side
    let totalIn u min max =
        let vr =
            match min, max with
            | Some mn, Some mx ->
                Variable.ValueRange.create
                    (Variable.ValueRange.Minimum.create true (ValueUnit.singleWithUnit u mn) |> Some)
                    None
                    (Variable.ValueRange.Maximum.create true (ValueUnit.singleWithUnit u mx) |> Some)
                    None
            | Some mn, None ->
                Variable.ValueRange.create
                    (Variable.ValueRange.Minimum.create true (ValueUnit.singleWithUnit u mn) |> Some)
                    None
                    None
                    None
            | None, Some mx ->
                Variable.ValueRange.create
                    None
                    None
                    (Variable.ValueRange.Maximum.create true (ValueUnit.singleWithUnit u mx) |> Some)
                    None
            | None, None -> Variable.ValueRange.create None None None None

        Name.create [ "total" ] |> Variable.empty |> Variable.setValueRange vr


    // a total in mL/kg/day
    let total = totalIn mlKgDay


    let valueSet (vs: BigRational list) =
        Name.create [ "total" ]
        |> Variable.empty
        |> Variable.setValueRange (
            vs
            |> List.toArray
            |> ValueUnit.withUnit mlKgDay
            |> Variable.ValueRange.ValueSet.create
            |> ValSet
        )


    // a Totals row for carbohydrate in mg/kg/min, without bounds
    let carbohydrate =
        { volume with
            Name = "koolhydraat"
            Item = TotalItem.Carbohydrate
            Label = "koolhydraat"
            Unit = Some Units.Mass.milliGram
            TimeUnit = Some Units.Time.minute
        }


    /// A norm for the Totals row with the name, with the minimum and the maximum per kg per time.
    let norm name min max : TotalNorm =
        {
            Name = name
            Min = min
            Max = max
        }


    /// The state of the volume of the infusion, 0.525 to 2.1 mL/kg/day for a patient of 32 kg, against the
    /// norm in norms or else the row.
    let stateWith norms row = row |> volumeWith norms |> Option.map _.State


open Fixtures


let normStateTests =
    testList
        "normState"
        [
            test "a range within both bounds" {
                total (Some 120N) (Some 150N)
                |> Totals.normState mlKgDay (Some 100N) (Some 160N)
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a range on its bounds is within" {
                total (Some 120N) (Some 150N)
                |> Totals.normState mlKgDay (Some 120N) (Some 150N)
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a range below the minimum" {
                total (Some 50N) (Some 80N)
                |> Totals.normState mlKgDay (Some 100N) None
                |> Expect.equal "below" TotalState.BelowNorm
            }

            test "a range above the maximum" {
                total (Some 170N) (Some 180N)
                |> Totals.normState mlKgDay None (Some 160N)
                |> Expect.equal "above" TotalState.AboveNorm
            }

            test "a range partly above the maximum" {
                total (Some 120N) (Some 160N)
                |> Totals.normState mlKgDay (Some 120N) (Some 150N)
                |> Expect.equal "partly" TotalState.AboveNorm
            }

            test "a range partly below the minimum" {
                total (Some 110N) (Some 130N)
                |> Totals.normState mlKgDay (Some 120N) (Some 150N)
                |> Expect.equal "partly" TotalState.BelowNorm
            }

            test "a range below the minimum and above the maximum is outside" {
                total (Some 110N) (Some 160N)
                |> Totals.normState mlKgDay (Some 120N) (Some 150N)
                |> Expect.equal "outside" TotalState.OutsideNorm
            }

            test "no bounds give no norm" {
                total None None
                |> Totals.normState mlKgDay None None
                |> Expect.equal "no bounds" TotalState.NoNorm
            }

            test "a total without a maximum lies partly above a maximum" {
                total (Some 120N) None
                |> Totals.normState mlKgDay None (Some 150N)
                |> Expect.equal "open upper side" TotalState.AboveNorm
            }

            test "a total without a minimum lies partly below a minimum" {
                total None (Some 130N)
                |> Totals.normState mlKgDay (Some 120N) None
                |> Expect.equal "open lower side" TotalState.BelowNorm
            }

            test "a minimum only, a total above it" {
                total (Some 120N) None
                |> Totals.normState mlKgDay (Some 100N) None
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a maximum only, a total below it" {
                total None (Some 130N)
                |> Totals.normState mlKgDay None (Some 150N)
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a value set within the bounds" {
                valueSet [ 120N; 140N ]
                |> Totals.normState mlKgDay (Some 100N) (Some 150N)
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a value set with one value above the maximum" {
                valueSet [ 120N; 160N ]
                |> Totals.normState mlKgDay (Some 100N) (Some 150N)
                |> Expect.equal "partly" TotalState.AboveNorm
            }

            // 1/10 mL/kg/min is 144 mL/kg/day
            test "a total per minute within bounds per day" {
                totalIn (mlKgPer Units.Time.minute) (Some(1N / 10N)) (Some(1N / 10N))
                |> Totals.normState mlKgDay (Some 120N) (Some 150N)
                |> Expect.equal "within" TotalState.WithinNorm
            }

            test "a total per minute above bounds per day" {
                totalIn (mlKgPer Units.Time.minute) (Some(1N / 10N)) (Some(1N / 10N))
                |> Totals.normState mlKgDay (Some 100N) (Some 140N)
                |> Expect.equal "above" TotalState.AboveNorm
            }
        ]


let combineStatesTests =
    testList
        "combineStates"
        [
            for s1, s2, exp in
                [
                    TotalState.NoNorm, TotalState.NoNorm, TotalState.NoNorm
                    TotalState.NoNorm, TotalState.BelowNorm, TotalState.BelowNorm
                    TotalState.WithinNorm, TotalState.NoNorm, TotalState.WithinNorm
                    TotalState.WithinNorm, TotalState.AboveNorm, TotalState.AboveNorm
                    TotalState.BelowNorm, TotalState.BelowNorm, TotalState.BelowNorm
                    TotalState.BelowNorm, TotalState.AboveNorm, TotalState.OutsideNorm
                    TotalState.AboveNorm, TotalState.BelowNorm, TotalState.OutsideNorm
                    TotalState.OutsideNorm, TotalState.WithinNorm, TotalState.OutsideNorm
                ] do
                test $"%A{s1} and %A{s2} is %A{exp}" {
                    Totals.combineStates s1 s2 |> Expect.equal "the combined state" exp
                }
        ]


let getTotalsTests =
    testList
        "getTotals"
        [
            test "a total without a target range is a Valid block" {
                volume |> volumeOf |> isValid |> Expect.isTrue "valid"
            }

            test "a total without a target range has no norm" {
                volume |> stateOf |> Expect.equal "no norm" (Some TotalState.NoNorm)
            }

            test "a total below its minimum per kg is below the norm" {
                adj (Some 3N) (Some 5N)
                |> stateOf
                |> Expect.equal "below" (Some TotalState.BelowNorm)
            }

            test "a total above its maximum per kg is above the norm" {
                adj None (Some(1N / 10N))
                |> stateOf
                |> Expect.equal "above" (Some TotalState.AboveNorm)
            }

            test "a total within its norm per kg is within the norm" {
                adj (Some(1N / 2N)) (Some 3N)
                |> stateOf
                |> Expect.equal "within" (Some TotalState.WithinNorm)
            }

            test "a total below its minimum per kg and above its maximum per time is outside the norm" {
                { adj (Some 3N) None with MaxPerTime = Some 50N }
                |> stateOf
                |> Expect.equal "outside" (Some TotalState.OutsideNorm)
            }

            test "a total within its target range per kg is a Valid block" {
                adj (Some(1N / 2N)) (Some 3N) |> volumeOf |> isValid |> Expect.isTrue "valid"
            }

            test "a total below its minimum per kg is a Warning block" {
                adj (Some 3N) (Some 5N) |> volumeOf |> isWarning |> Expect.isTrue "warning"
            }

            test "a total above its maximum per kg is a Warning block" {
                adj None (Some(1N / 10N)) |> volumeOf |> isWarning |> Expect.isTrue "warning"
            }

            test "a total partly above its maximum per kg is a Warning block" {
                adj (Some(1N / 2N)) (Some 1N)
                |> volumeOf
                |> isWarning
                |> Expect.isTrue "warning"
            }

            test "a minimum per kg only, a total above it, is a Valid block" {
                adj (Some(1N / 2N)) None |> volumeOf |> isValid |> Expect.isTrue "valid"
            }

            test "a maximum per kg only, a total below it, is a Valid block" {
                adj None (Some 3N) |> volumeOf |> isValid |> Expect.isTrue "valid"
            }

            test "a total within its target range per time is a Valid block" {
                perTime (Some 10N) (Some 100N) |> volumeOf |> isValid |> Expect.isTrue "valid"
            }

            test "a total partly above its maximum per time is a Warning block" {
                perTime None (Some 50N) |> volumeOf |> isWarning |> Expect.isTrue "warning"
            }

            test "a total partly below its minimum per time is a Warning block" {
                perTime (Some 20N) None |> volumeOf |> isWarning |> Expect.isTrue "warning"
            }

            test "a total within per kg and above per time is a Warning block" {
                { adj (Some(1N / 2N)) (Some 3N) with MaxPerTime = Some 50N }
                |> volumeOf
                |> isWarning
                |> Expect.isTrue "warning"
            }

            test "a total above its norm has a Warning value and a Valid norm" {
                adj None (Some(1N / 10N))
                |> volumeOf
                |> Option.map (fun t -> t.Value, t.NormText)
                |> Expect.equal
                    "a warning value and a valid norm"
                    (Some(Warning "#0,52# - #2,1# mL||/kg||/dag||", Valid "(max 0,1)"))
            }

            test "the value of a total is the total per kg and its norm the bounds per kg of its row" {
                let value = "#0,52# - #2,1# mL||/kg||/dag||"

                [
                    volume, ""
                    adj (Some 1N) (Some 3N), "(1 - 3)"
                    adj None (Some 3N), "(max 3)"
                    adj (Some 1N) None, "(min 1)"
                    perTime None (Some 50N), ""
                ]
                |> List.iter (fun (row, norm) ->
                    row
                    |> volumeOf
                    |> Option.map (fun t -> t.Value |> Order.Print.unwrap, t.NormText)
                    |> Expect.equal "the value and the norm" (Some(value, Valid norm))
                )
            }

            test "the value of a total with three significant digits shows in two" {
                volume
                |> volumeOf
                |> Option.map (_.Value >> Order.Print.unwrap)
                |> Expect.equal "0,525 shows as 0,52" (Some "#0,52# - #2,1# mL||/kg||/dag||")
            }

            // the volume total then comes from the carbohydrate row, in mL/kg/min, while the bounds of the
            // volume row are in mL/kg/day
            test "a row per minute before the volume row: a total within its range per day is a Valid block" {
                [| infusion.Value |]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [| carbohydrate; adj (Some(1N / 2N)) (Some 3N) |]
                    [||]
                    None
                    weight
                    None
                |> totalOf TotalItem.Volume
                |> isValid
                |> Expect.isTrue "valid"
            }

            test "a row per minute before the volume row: a total partly below its range per day is a Warning block" {
                [| infusion.Value |]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [| carbohydrate; adj (Some 1N) (Some 3N) |]
                    [||]
                    None
                    weight
                    None
                |> totalOf TotalItem.Volume
                |> isWarning
                |> Expect.isTrue "warning"
            }

            test "a row per minute before the volume row: the volume shows per day, as with the volume row first" {
                let first = adj (Some(1N / 2N)) (Some 3N)

                [| infusion.Value |]
                |> Totals.getTotals routeMapping formRoutes [| carbohydrate; first |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Expect.equal
                    "the same block"
                    ([| infusion.Value |]
                     |> Totals.getTotals routeMapping formRoutes [| first; carbohydrate |] [||] None weight None
                     |> totalOf TotalItem.Volume)
            }

            test "without a volume row, no volume total" {
                [| infusion.Value |]
                |> Totals.getTotals routeMapping formRoutes [| carbohydrate |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Expect.isNone "no volume row"
            }

            test "a volume row in L/day shows the volume in L/kg/day" {
                let liter = { (adj None (Some(3N / 1000N))) with Unit = Some Units.Volume.liter }

                [| infusion.Value |]
                |> Totals.getTotals routeMapping formRoutes [| liter |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Option.map (_.Value >> Order.Print.unwrap)
                |> Option.map (String.contains "#0,00052# - #0,0021# l||/kg||/dag||")
                |> Expect.equal "in L/kg/day" (Some true)
            }

            test "no weight, no totals" {
                [| infusion.Value |]
                |> Totals.getTotals routeMapping formRoutes [| volume |] [||] None None None
                |> Expect.equal "empty" Totals.empty
            }
        ]


let dtoTests =
    testList
        "Dto"
        [
            test "the totals round trip through the Dto with their severity" {
                let t =
                    [
                        intakeTotal (Warning "142 ml/kg/dag") "(120 - 150)"
                        { intakeTotal (Valid "80 kCal/kg/dag") "" with
                            Item = TotalItem.Energy
                            Label = "energie"
                        }
                    ]

                t |> Totals.Dto.toDto |> Totals.Dto.fromDto |> Expect.equal "the same" (Ok t)
            }

            test "the totals round trip through the canonical JSON" {
                let t =
                    [
                        { intakeTotal (Warning "5 mmol/kg/dag") "(max 4)" with
                            Item = TotalItem.Micronutrient "natrium"
                            Label = "natrium"
                        }
                    ]

                t
                |> Totals.Dto.toDto
                |> Canonical.serialize
                |> Canonical.deserialize<Totals.Dto.Dto>
                |> Totals.Dto.fromDto
                |> Expect.equal "the same" (Ok t)
            }

            test "a null Dto is missing" {
                Unchecked.defaultof<Totals.Dto.Dto>
                |> Totals.Dto.fromDto
                |> Expect.equal "missing" (Error [ DtoError.Missing "Totals" ])
            }

            test "a null total is missing with its place in the totals" {
                [| Unchecked.defaultof<Totals.Dto.TotalDto> |]
                |> Totals.Dto.fromDto
                |> Expect.equal "missing" (Error [ DtoError.Missing "Totals[0]" ])
            }

            test "a block with an unknown kind is an error" {
                let dto: Totals.Dto.TotalDto =
                    {
                        Item = "fat"
                        Name = ""
                        Label = "vet"
                        Unit = "g/kg/dag"
                        Norm = Totals.noNorm |> Totals.Dto.normToDto
                        Value =
                            {
                                Kind = "loud"
                                Text = "1"
                            }
                        NormText =
                            {
                                Kind = "valid"
                                Text = ""
                            }
                        State = "withinNorm"
                        Custom = false
                    }

                [| dto |]
                |> Totals.Dto.fromDto
                |> Expect.equal "unknown kind" (Error [ DtoError.UnknownTextKind "loud" ])
            }

            test "a total with an unknown state is an error" {
                let dto: Totals.Dto.TotalDto =
                    {
                        Item = "fat"
                        Name = ""
                        Label = "vet"
                        Unit = "g/kg/dag"
                        Norm = Totals.noNorm |> Totals.Dto.normToDto
                        Value =
                            {
                                Kind = "valid"
                                Text = "1"
                            }
                        NormText =
                            {
                                Kind = "valid"
                                Text = ""
                            }
                        State = "loud"
                        Custom = false
                    }

                [| dto |]
                |> Totals.Dto.fromDto
                |> Expect.equal "unknown state" (Error [ DtoError.UnknownTotalState "loud" ])
            }

            test "every state round trips through the Dto" {
                for state in
                    [
                        TotalState.NoNorm
                        TotalState.WithinNorm
                        TotalState.BelowNorm
                        TotalState.AboveNorm
                        TotalState.OutsideNorm
                    ] do
                    let t =
                        [
                            {
                                Item = TotalItem.Fat
                                Label = "vet"
                                Unit = "g/kg/dag"
                                Norm = Totals.noNorm
                                Value = Valid "1"
                                NormText = Valid ""
                                State = state
                                Source = NormSource.Standard
                            }
                        ]

                    t |> Totals.Dto.toDto |> Totals.Dto.fromDto |> Expect.equal $"%A{state}" (Ok t)
            }
        ]


let isTotalsOrderTests =
    let isTotals formRoutes ord = ord |> Totals.isTotalsOrder routeMapping formRoutes

    testList
        "isTotalsOrder"
        [
            test "a form and route marked Totals count" {
                infusion.Value |> isTotals formRoutes |> Expect.isTrue "counts"
            }

            test "a form and route not marked Totals do not count" {
                infusion.Value
                |> isTotals [| formRoute "intraveneus" "injectievloeistof" Units.Volume.milliLiter false |]
                |> Expect.isFalse "does not count"
            }

            test "a form without a FormRoute row does not count" {
                infusion.Value |> isTotals [||] |> Expect.isFalse "no rows"
            }

            test "a form marked Totals on another route does not count" {
                infusion.Value
                |> isTotals [| formRoute "oraal" "injectievloeistof" Units.Volume.milliLiter true |]
                |> Expect.isFalse "another route"
            }

            test "a reconstituted product in mL fits a row in stuk with DoseUnit mL" {
                withProductIn Units.Volume.milliLiter "poeder voor oplossing voor infusie"
                |> isTotals
                    [|
                        { formRoute
                              "intraveneus"
                              "poeder voor oplossing voor infusie"
                              (Units.General.general "stuk")
                              true with
                            DoseUnit = Units.Volume.milliLiter
                        }
                    |]
                |> Expect.isTrue "counts"
            }

            test "drops in mL fit a row with DoseUnit druppel" {
                withProductIn Units.Volume.milliLiter "druppels voor oraal gebruik"
                |> isTotals
                    [|
                        { formRoute "intraveneus" "druppels voor oraal gebruik" Units.Volume.milliLiter true with
                            DoseUnit = Units.Volume.droplet
                        }
                    |]
                |> Expect.isTrue "counts"
            }

            test "a product in mL fits a row in mL without a DoseUnit" {
                withProductIn Units.Volume.milliLiter "injectievloeistof"
                |> isTotals formRoutes
                |> Expect.isTrue "counts"
            }

            test "a product in mL does not fit a row whose Unit and DoseUnit are a mass" {
                withProductIn Units.Volume.milliLiter "injectievloeistof"
                |> isTotals
                    [|
                        { formRoute "intraveneus" "injectievloeistof" Units.Mass.milliGram true with
                            DoseUnit = Units.Mass.milliGram
                        }
                    |]
                |> Expect.isFalse "another group"
            }

            test "a product in IU does not fit a row with DoseUnit mL" {
                withProductIn Units.InterNational.iu "injectie/infuus"
                |> isTotals
                    [|
                        { formRoute "intraveneus" "injectie/infuus" Units.Mass.milliGram true with
                            DoseUnit = Units.Volume.milliLiter
                        }
                    |]
                |> Expect.isFalse "another group"
            }

            test "a component without a product counts for a row in any unit" {
                infusion.Value
                |> isTotals [| formRoute "intraveneus" "injectievloeistof" Units.Mass.milliGram true |]
                |> Expect.isTrue "any unit"
            }

            test "the short route of the order matches the long route of the sheet" {
                withRoute "iv" |> isTotals formRoutes |> Expect.isTrue "counts"
            }

            test "an order without a route does not count" {
                withRoute "" |> isTotals formRoutes |> Expect.isFalse "no route"
            }

            test "the diluent alone marked Totals counts" {
                infusion.Value
                |> isTotals [| formRoute "intraveneus" "iv fluid" Units.Volume.milliLiter true |]
                |> Expect.isTrue "any component"
            }

            test "the getTotals of an order that does not count have a volume of 0" {
                [| infusion.Value |]
                |> Totals.getTotals routeMapping [||] [| volume |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Option.map _.Value
                |> Expect.equal "a volume of 0" (Some(Valid "#0# mL||/kg||/dag||"))
            }

            test "only the orders that count add to the totals" {
                let excluded = { infusion.Value with Route = "rectaal" }

                [| infusion.Value; excluded |]
                |> Totals.getTotals routeMapping formRoutes [| volume |] [||] None weight None
                |> Expect.equal
                    "as the infusion alone"
                    ([| infusion.Value |]
                     |> Totals.getTotals routeMapping formRoutes [| volume |] [||] None weight None)
            }
        ]


let normTextTests =
    testList
        "normText"
        [
            test "a norm with a fraction has a decimal comma" {
                Totals.normText (Some(1N / 10N)) (Some(3N / 10N))
                |> Expect.equal "should be (0,1 - 0,3)" (Some "(0,1 - 0,3)")
            }

            test "a norm with two significant digits is not rounded" {
                Totals.normText (Some(13N / 20N)) (Some(17N / 20N))
                |> Expect.equal "should be (0,65 - 0,85)" (Some "(0,65 - 0,85)")
            }

            test "a norm with more significant digits is rounded to two" {
                Totals.normText (Some(2N / 3N)) (Some(4N / 3N))
                |> Expect.equal "should be (0,67 - 1,3)" (Some "(0,67 - 1,3)")
            }

            test "a norm with whole numbers has no decimals" {
                Totals.normText (Some 80N) (Some 100N)
                |> Expect.equal "should be (80 - 100)" (Some "(80 - 100)")
            }

            test "a norm of a thousand or more has a narrow no-break space between the thousands" {
                Totals.normText (Some 1000N) (Some 1500N)
                |> Expect.equal "should be (1 000 - 1 500)" (Some "(1\u202F000 - 1\u202F500)")
            }

            test "a norm with only a maximum shows max" {
                Totals.normText None (Some(3N / 2N))
                |> Expect.equal "should be (max 1,5)" (Some "(max 1,5)")
            }

            test "a norm with only a minimum shows min" {
                Totals.normText (Some 2N) None
                |> Expect.equal "should be (min 2)" (Some "(min 2)")
            }

            test "no norm shows no norm" { Totals.normText None None |> Expect.isNone "should be None" }
        ]


let isValidNormTests =
    testList
        "isValidNorm"
        [
            test "a minimum below its maximum is valid" {
                norm "volume" (Some 1N) (Some 2N) |> Totals.isValidNorm |> Expect.isTrue "valid"
            }

            test "a minimum equal to its maximum is valid" {
                norm "volume" (Some 2N) (Some 2N) |> Totals.isValidNorm |> Expect.isTrue "valid"
            }

            test "a minimum above its maximum is not valid" {
                norm "volume" (Some 3N) (Some 2N)
                |> Totals.isValidNorm
                |> Expect.isFalse "not valid"
            }

            test "a negative minimum is not valid" {
                norm "volume" (Some -1N) None
                |> Totals.isValidNorm
                |> Expect.isFalse "not valid"
            }

            test "a negative maximum is not valid" {
                norm "volume" None (Some -1N)
                |> Totals.isValidNorm
                |> Expect.isFalse "not valid"
            }

            test "a bound of zero is valid" {
                norm "volume" (Some 0N) (Some 0N) |> Totals.isValidNorm |> Expect.isTrue "valid"
            }

            test "a norm with only a minimum is valid" {
                norm "volume" (Some 1N) None |> Totals.isValidNorm |> Expect.isTrue "valid"
            }

            test "a norm with only a maximum is valid" {
                norm "volume" None (Some 1N) |> Totals.isValidNorm |> Expect.isTrue "valid"
            }

            test "a norm without bounds is valid" { Totals.noNorm |> Totals.isValidNorm |> Expect.isTrue "valid" }
        ]


let withNormTests =
    testList
        "withNorm"
        [
            test "a norm replaces the bounds per kg per time of the row with its name" {
                [| adj (Some 100N) (Some 120N) |]
                |> Array.map (Totals.withNorm [| norm "volume" (Some 60N) (Some 80N) |])
                |> Array.map (fun row -> row.MinPerTimeAdj, row.MaxPerTimeAdj)
                |> Expect.equal "the norm" [| Some 60N, Some 80N |]
            }

            test "the name of a norm matches the row ignoring case" {
                [| adj (Some 100N) (Some 120N) |]
                |> Array.map (Totals.withNorm [| norm "Volume" (Some 60N) (Some 80N) |])
                |> Array.map _.MinPerTimeAdj
                |> Expect.equal "the norm" [| Some 60N |]
            }

            test "a norm without a bound removes that bound of the row" {
                [| adj (Some 100N) (Some 120N) |]
                |> Array.map (Totals.withNorm [| norm "volume" None (Some 80N) |])
                |> Array.map (fun row -> row.MinPerTimeAdj, row.MaxPerTimeAdj)
                |> Expect.equal "only a maximum" [| None, Some 80N |]
            }

            test "the norm per time of the row stays" {
                [| { (adj (Some 100N) (Some 120N)) with MaxPerTime = Some 1000N } |]
                |> Array.map (Totals.withNorm [| norm "volume" (Some 60N) (Some 80N) |])
                |> Array.map _.MaxPerTime
                |> Expect.equal "per time" [| Some 1000N |]
            }

            test "a row without a norm with its name keeps its bounds" {
                [| adj (Some 100N) (Some 120N); carbohydrate |]
                |> Array.map (Totals.withNorm [| norm "energie" (Some 60N) (Some 80N) |])
                |> Expect.equal "unchanged" [| adj (Some 100N) (Some 120N); carbohydrate |]
            }

            test "an invalid norm leaves its row" {
                [| adj (Some 100N) (Some 120N) |]
                |> Array.map (Totals.withNorm [| norm "volume" (Some 80N) (Some 60N) |])
                |> Expect.equal "unchanged" [| adj (Some 100N) (Some 120N) |]
            }

            test "no norms leave every row" {
                [| adj (Some 100N) (Some 120N); carbohydrate |]
                |> Array.map (Totals.withNorm [||])
                |> Expect.equal "unchanged" [| adj (Some 100N) (Some 120N); carbohydrate |]
            }

            test "a total within the norm of its row is below a higher norm set for the patient" {
                adj (Some(1N / 2N)) (Some 3N)
                |> stateWith [||]
                |> Expect.equal "within the row" (Some TotalState.WithinNorm)

                adj (Some(1N / 2N)) (Some 3N)
                |> stateWith [| norm "volume" (Some 1N) (Some 3N) |]
                |> Expect.equal "below the patient's norm" (Some TotalState.BelowNorm)
            }

            test "a total above the norm of its row is within a higher norm set for the patient" {
                adj None (Some 1N)
                |> stateWith [||]
                |> Expect.equal "above the row" (Some TotalState.AboveNorm)

                adj None (Some 1N)
                |> stateWith [| norm "volume" None (Some 3N) |]
                |> Expect.equal "within the patient's norm" (Some TotalState.WithinNorm)
            }
        ]


let totalNormTests =
    testList
        "the norm of a total"
        [
            test "a total carries the norm per kg per time of its row" {
                adj (Some 1N) (Some 3N)
                |> volumeOf
                |> Option.map _.Norm
                |> Expect.equal "the row's norm" (Some(norm "volume" (Some 1N) (Some 3N)))
            }

            test "a total with a custom norm carries that norm" {
                adj (Some 1N) (Some 3N)
                |> volumeWith [| norm "volume" (Some 2N) None |]
                |> Option.map _.Norm
                |> Expect.equal "the patient's norm" (Some(norm "volume" (Some 2N) None))
            }

            test "the norm text of a total with a custom norm shows that norm" {
                adj (Some 1N) (Some 3N)
                |> volumeWith [| norm "volume" (Some 2N) None |]
                |> Option.map _.NormText
                |> Expect.equal "min 2" (Some(Valid "(min 2)"))
            }
        ]


let normSourceTests =
    testList
        "the source of the norm of a total"
        [
            test "a norm with other bounds than its row gives a custom norm" {
                adj (Some(1N / 2N)) (Some 3N)
                |> volumeWith [| norm "volume" (Some 1N) (Some 3N) |]
                |> Option.map _.Source
                |> Expect.equal "custom" (Some NormSource.Custom)
            }

            test "the name of a norm matches the row ignoring case" {
                adj (Some 1N) (Some 3N)
                |> volumeWith [| norm "Volume" (Some 2N) None |]
                |> Option.map (fun t -> t.Source, t.Norm.Min)
                |> Expect.equal "custom min 2" (Some(NormSource.Custom, Some 2N))
            }

            test "a norm that differs from its row in a single bound is custom" {
                adj (Some 1N) (Some 3N)
                |> volumeWith [| norm "volume" (Some 1N) None |]
                |> Option.map _.Source
                |> Expect.equal "custom" (Some NormSource.Custom)
            }

            test "a total with a norm equal to the bounds of its row has the standard norm" {
                adj (Some(1N / 2N)) (Some 3N)
                |> volumeWith [| norm "volume" (Some(1N / 2N)) (Some 3N) |]
                |> Option.map (fun t -> t.Source, t.State)
                |> Expect.equal "standard, the row's state" (Some(NormSource.Standard, TotalState.WithinNorm))
            }

            test "a total of a row without a norm has the standard norm of its row" {
                let total = adj (Some 1N) (Some 3N) |> volumeWith [| norm "energie" (Some 2N) None |]

                total
                |> Option.map _.Source
                |> Expect.equal "standard" (Some NormSource.Standard)

                total
                |> Option.map _.Norm
                |> Expect.equal "the row's norm" (Some(norm "volume" (Some 1N) (Some 3N)))
            }

            test "a total without norms has the standard norm" {
                adj (Some 1N) (Some 3N)
                |> volumeOf
                |> Option.map _.Source
                |> Expect.equal "standard" (Some NormSource.Standard)
            }

            test "an invalid norm leaves the standard norm" {
                let total = adj None (Some 1N) |> volumeWith [| norm "volume" (Some 80N) (Some 60N) |]

                total
                |> Option.map _.Source
                |> Expect.equal "standard" (Some NormSource.Standard)
                total
                |> Option.map _.State
                |> Expect.equal "above the row" (Some TotalState.AboveNorm)
            }
        ]


let normDtoTests =
    testList
        "the Dto of a norm"
        [
            test "a norm round trips through its Dto" {
                let n = norm "volume" (Some(1N / 10N)) (Some 150N)

                n |> Totals.Dto.normToDto |> Totals.Dto.normFromDto |> Expect.equal "the same" n
            }

            test "a bound that is no decimal round trips through the canonical JSON exactly" {
                let n = norm "volume" (Some(1N / 3N)) (Some(2N / 3N))

                n
                |> Totals.Dto.normToDto
                |> Canonical.serialize
                |> Canonical.deserialize<Totals.Dto.NormDto>
                |> Totals.Dto.normFromDto
                |> Expect.equal "the same" n
            }

            test "a norm without bounds round trips through its Dto" {
                Totals.noNorm
                |> Totals.Dto.normToDto
                |> Totals.Dto.normFromDto
                |> Expect.equal "the same" Totals.noNorm
            }

            test "a norm Dto with a null name reads with the empty name" {
                { Totals.Dto.normToDto (norm "volume" None None) with Name = null }
                |> Totals.Dto.normFromDto
                |> Expect.equal "empty name" Totals.noNorm
            }

            test "a total round trips through its Dto with its norm and the source of its norm" {
                for source in [ NormSource.Custom; NormSource.Standard ] do
                    let t: IntakeTotal =
                        {
                            Item = TotalItem.Volume
                            Label = "volume"
                            Unit = "mL/kg/dag"
                            Norm = norm "volume" (Some 120N) (Some 150N)
                            Value = Warning "142 ml/kg/dag"
                            NormText = Valid "(120 - 150)"
                            State = TotalState.AboveNorm
                            Source = source
                        }

                    t
                    |> Totals.Dto.totalToDto
                    |> Totals.Dto.totalFromDto
                    |> Expect.equal "the same" (Ok t)
            }

            test "a total with a custom norm keeps the source through the canonical JSON" {
                let t: IntakeTotal =
                    {
                        Item = TotalItem.Volume
                        Label = "volume"
                        Unit = "mL/kg/dag"
                        Norm = norm "volume" (Some 1N) None
                        Value = Valid "2 ml/kg/dag"
                        NormText = Valid "(min 1)"
                        State = TotalState.WithinNorm
                        Source = NormSource.Custom
                    }

                t
                |> Totals.Dto.totalToDto
                |> Canonical.serialize
                |> Canonical.deserialize<Totals.Dto.TotalDto>
                |> Totals.Dto.totalFromDto
                |> Expect.equal "the same" (Ok t)
            }
        ]


// the infusion of morphine counts in the totals and holds a volume, but no fat
let fat =
    { volume with
        Name = "vet"
        Item = TotalItem.Fat
        Label = "vet"
        Unit = Some Units.Mass.gram
        MinPerTimeAdj = Some 1N
        MaxPerTimeAdj = Some 3N
    }


let fatOf row =
    [| infusion.Value |]
    |> Totals.getTotals routeMapping formRoutes [| volume; row |] [||] None weight None
    |> totalOf row.Item


/// Returns the fat total of 0 of the infusion with the item; fails the test when there is no fat total.
let fatTotalWith item =
    match fat |> fatOf with
    | Some total -> { total with Item = item }
    | None -> failtest "no fat total"


/// Returns the infusion with every item named morfin renamed to the name.
let infusionWithItem name =
    let ord = infusion.Value

    { ord with
        Orderable =
            { ord.Orderable with
                Components =
                    ord.Orderable.Components
                    |> List.map (fun c ->
                        { c with
                            Items =
                                c.Items
                                |> List.map (fun itm ->
                                    if itm.Name |> Name.toString = "morfin" then
                                        { itm with Name = Name.fromString name }
                                    else
                                        itm
                                )
                        }
                    )
            }
    }


let itemTests =
    testList
        "the item of a total"
        [
            test "a macronutrient total that no order holds is 0" {
                fat
                |> fatOf
                |> Option.map (_.Value >> Order.Print.unwrap)
                |> Expect.equal "a fat total of 0" (Some "#0# g||/kg||/dag||")
            }

            test "a macronutrient total of 0 is below a minimum of its norm and carries the norm" {
                fat
                |> fatOf
                |> Option.map (fun t -> t.State, t.NormText)
                |> Expect.equal "below the norm" (Some(TotalState.BelowNorm, Valid "(1 - 3)"))
            }

            for item in [ TotalItem.Micronutrient "vet"; TotalItem.Excipient "vet" ] do
                test $"a %A{item} total that no order holds is None" {
                    { fat with Item = item } |> fatOf |> Expect.isNone "no fat total"
                }

            test "a macronutrient total that an order holds keeps its calculated value" {
                [| infusion.Value |]
                |> Totals.getTotals routeMapping formRoutes [| volume; fat |] [||] None weight None
                |> totalOf TotalItem.Volume
                |> Option.map (_.Value >> Order.Print.unwrap)
                |> Expect.equal "the volume of the infusion" (Some "#0,52# - #2,1# mL||/kg||/dag||")
            }

            test "a total carries the item and the label of its row" {
                { volume with Label = "Vocht" }
                |> volumeOf
                |> Option.map (fun t -> t.Item, t.Label)
                |> Expect.equal "the item and the label of the row" (Some(TotalItem.Volume, "Vocht"))
            }

            test "a total carries the unit per kg per time of its row" {
                [ volume |> volumeOf; fat |> fatOf ]
                |> List.map (Option.map _.Unit)
                |> Expect.equal "the units" [ Some "mL/kg/dag"; Some "g/kg/dag" ]
            }

            test "a total of a rule with a name the code does not know is returned" {
                let selenium =
                    { volume with
                        Name = "selenium"
                        Item = TotalItem.Micronutrient "selenium"
                        Label = "selenium"
                        Unit = Some Units.Mass.milliGram
                    }

                [| infusionWithItem "selenium" |]
                |> Totals.getTotals routeMapping formRoutes [| volume; selenium |] [||] None weight None
                |> List.map (fun t -> t.Item, t.Label)
                |> Expect.equal
                    "the volume and the selenium totals"
                    [
                        (TotalItem.Volume, "volume")
                        (TotalItem.Micronutrient "selenium", "selenium")
                    ]
            }

            test "the totals are in the order volume, energy, carbohydrate, protein, fat, then by row" {
                let row name item =
                    { volume with
                        Name = name
                        Item = item
                        Label = name
                        Unit = Some Units.Mass.milliGram
                    }

                [| infusion.Value |]
                |> Totals.getTotals
                    routeMapping
                    formRoutes
                    [|
                        row "vet" TotalItem.Fat
                        row "morfin" (TotalItem.Micronutrient "morfin")
                        row "eiwit" TotalItem.Protein
                        row "koolhydraat" TotalItem.Carbohydrate
                        row "energie" TotalItem.Energy
                        volume
                    |]
                    [||]
                    None
                    weight
                    None
                |> List.map _.Label
                |> Expect.equal
                    "the order of the totals"
                    [ "volume"; "energie"; "koolhydraat"; "eiwit"; "vet"; "morfin" ]
            }

            for item in [ TotalItem.Fat; TotalItem.Micronutrient "vet"; TotalItem.Excipient "vet" ] do
                test $"a %A{item} total reads back from its Dto" {
                    let total = fatTotalWith item

                    total
                    |> Totals.Dto.totalToDto
                    |> Totals.Dto.totalFromDto
                    |> Expect.equal "the same total" (Ok total)
                }

            test "a Dto without an item is an error" {
                fat
                |> fatOf
                |> Option.map (fun t ->
                    { (t |> Totals.Dto.totalToDto) with Item = "" }
                    |> Totals.Dto.totalFromDto
                    |> Result.map _.Item
                )
                |> Expect.equal "no item" (Some(Error(DtoError.UnknownTotalItem "")))
            }

            test "a Dto with an unknown item is an error" {
                fat
                |> fatOf
                |> Option.map (fun t ->
                    { (t |> Totals.Dto.totalToDto) with Item = "vitamin" }
                    |> Totals.Dto.totalFromDto
                    |> Result.map _.Item
                )
                |> Expect.equal "unknown item" (Some(Error(DtoError.UnknownTotalItem "vitamin")))
            }

            test "a Dto with a null name, label and unit reads them as the empty text" {
                fat
                |> fatOf
                |> Option.map (fun t ->
                    { (t |> Totals.Dto.totalToDto) with
                        Item = "micronutrient"
                        Name = null
                        Label = null
                        Unit = null
                    }
                    |> Totals.Dto.totalFromDto
                    |> Result.map (fun t -> t.Item, t.Label, t.Unit)
                )
                |> Expect.equal "the empty texts" (Some(Ok(TotalItem.Micronutrient "", "", "")))
            }
        ]


[<Tests>]
let tests =
    testList
        "Totals severity and the orders that count"
        [
            normStateTests
            combineStatesTests
            getTotalsTests
            dtoTests
            isTotalsOrderTests
            normTextTests
            isValidNormTests
            withNormTests
            totalNormTests
            normSourceTests
            normDtoTests
            itemTests
        ]
